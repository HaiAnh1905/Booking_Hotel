using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using BookingHotel.Bookings;
using BookingHotel.Concurrency;
using BookingHotel.Hotels;
using BookingHotel.Identity;
using BookingHotel.Notifications;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Volo.Abp;
using Volo.Abp.Data;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.MultiTenancy;

namespace BookingHotel.Payments;

[RemoteService(IsEnabled = false)]
public class BookingPaymentAppService : BookingHotelAppService, IBookingPaymentAppService
{
    private readonly IRepository<Booking, Guid> _bookingRepository;
    private readonly IRepository<PaymentTransaction, Guid> _paymentTransactionRepository;
    private readonly IRepository<Hotel, Guid>? _hotelRepository;
    private readonly BookingPaymentDomainService _paymentDomainService;
    private readonly IStayInventoryLockProvider _lockProvider;
    private readonly IDataFilter _dataFilter;
    private readonly VnPayOptions _vnPayOptions;
    private readonly IHostEnvironment? _hostEnvironment;
    private readonly ICustomerNotificationPublisher? _notificationPublisher;

    public BookingPaymentAppService(
        IRepository<Booking, Guid> bookingRepository,
        IRepository<PaymentTransaction, Guid> paymentTransactionRepository,
        BookingPaymentDomainService paymentDomainService,
        IStayInventoryLockProvider lockProvider,
        IDataFilter dataFilter,
        IOptions<VnPayOptions> vnPayOptions,
        IHostEnvironment? hostEnvironment = null,
        IRepository<Hotel, Guid>? hotelRepository = null,
        ICustomerNotificationPublisher? notificationPublisher = null)
    {
        _bookingRepository = bookingRepository;
        _paymentTransactionRepository = paymentTransactionRepository;
        _hotelRepository = hotelRepository;
        _paymentDomainService = paymentDomainService;
        _lockProvider = lockProvider;
        _dataFilter = dataFilter;
        _vnPayOptions = vnPayOptions.Value;
        _hostEnvironment = hostEnvironment;
        _notificationPublisher = notificationPublisher;
    }

    private bool IsDevelopmentSimulationAllowed =>
        !_vnPayOptions.IsVnPayConfigured &&
        _hostEnvironment?.IsDevelopment() == true &&
        !string.IsNullOrWhiteSpace(_vnPayOptions.SimulatedSecret);

    private string? GetEffectiveSigningSecret() =>
        _vnPayOptions.GetEffectiveSigningSecret(IsDevelopmentSimulationAllowed);

    private void EnsureCustomerOnlyForBooking()
    {
        if (!CurrentUser.IsAuthenticated || CurrentUser.TenantId.HasValue)
        {
            throw new BusinessException("BookingHotel:CustomerOnlyBookingAllowed");
        }

        var roles = CurrentUser.Roles ?? Array.Empty<string>();
        var isCustomerOnly = roles.Length > 0 && roles.All(r =>
            string.Equals(r, BookingHotelRoleConsts.Customer, StringComparison.OrdinalIgnoreCase));

        if (!isCustomerOnly)
        {
            throw new BusinessException("BookingHotel:CustomerOnlyBookingAllowed");
        }
    }

    [Authorize]
    public async Task<InitiateBookingPaymentResultDto> InitiateOnlinePaymentAsync(InitiateBookingPaymentDto input)
    {
        EnsureCustomerOnlyForBooking();

        using (_dataFilter.Disable<IMultiTenant>())
        {
            var booking = await GetOwnedBookingOrThrowAsync(input.BookingId);
            using var bookingLock = await _lockProvider.AcquireBookingLockAsync(booking.Id);

            // Re-read inside lock to avoid race condition and compute latest OutstandingAmount
            booking = await GetOwnedBookingOrThrowAsync(input.BookingId);
            var existingTransactions = await _paymentTransactionRepository.GetListAsync(p => p.BookingId == booking.Id);
            _paymentDomainService.ValidateCanInitiateOnlinePayment(booking, existingTransactions);

            var amount = _paymentDomainService.ResolvePayableAmount(booking, existingTransactions);
            var nowUtc = Clock.Now;
            var transactionCode = _paymentDomainService.GenerateTransactionCode(nowUtc);
            var isVnPay = _vnPayOptions.IsVnPayConfigured;
            if (!isVnPay && !IsDevelopmentSimulationAllowed)
            {
                Logger.LogError("Online payment initiation rejected: VNPay is not configured and simulated mode is disabled outside Development.");
                throw new BusinessException("BookingHotel:PaymentGatewayNotConfigured");
            }

            var tx = new PaymentTransaction(
                id: GuidGenerator.Create(),
                tenantId: booking.TenantId,
                bookingId: booking.Id,
                hotelId: booking.HotelId,
                transactionCode: transactionCode,
                channel: PaymentChannel.OnlineGateway,
                method: isVnPay ? PaymentMethod.VnPay : PaymentMethod.SimulatedOnline,
                amount: amount,
                currency: _vnPayOptions.CurrCode,
                status: PaymentTransactionStatus.Pending)
            {
                GatewayBankCode = string.IsNullOrWhiteSpace(input.BankCode) ? null : input.BankCode.Trim()
            };

            await _paymentTransactionRepository.InsertAsync(tx, autoSave: true);

            string paymentUrl;
            if (isVnPay)
            {
                paymentUrl = BuildVnPayRedirectUrl(tx, booking, input.BankCode, nowUtc);
            }
            else
            {
                var signingSecret = GetEffectiveSigningSecret()
                    ?? throw new BusinessException("BookingHotel:PaymentGatewayNotConfigured");
                var sig = VnPaySignatureHelper.ComputeSimulatedSessionSignature(
                    signingSecret,
                    tx.TransactionCode,
                    tx.Amount,
                    booking.BookingCode);

                var baseReturnUri = new Uri(_vnPayOptions.ReturnUrl);
                var angularOrigin = $"{baseReturnUri.Scheme}://{baseReturnUri.Authority}";
                var expiresAt = booking.BookingStatus == BookingStatus.PendingPayment
                    ? booking.CreationTime.AddMinutes(Math.Max(1, _vnPayOptions.PendingPaymentExpirationMinutes))
                    : nowUtc.AddMinutes(Math.Max(1, _vnPayOptions.PendingPaymentExpirationMinutes));
                paymentUrl =
                    $"{angularOrigin}/booking/payment/simulated" +
                    $"?txnCode={WebUtility.UrlEncode(tx.TransactionCode)}" +
                    $"&bookingId={booking.Id}" +
                    $"&bookingCode={WebUtility.UrlEncode(booking.BookingCode)}" +
                    $"&amount={(long)Math.Round(tx.Amount, 0)}" +
                    $"&expiresAt={WebUtility.UrlEncode(expiresAt.ToString("O", CultureInfo.InvariantCulture))}" +
                    $"&sig={WebUtility.UrlEncode(sig)}";
            }

            return new InitiateBookingPaymentResultDto
            {
                TransactionId = tx.Id,
                TransactionCode = tx.TransactionCode,
                BookingId = booking.Id,
                BookingCode = booking.BookingCode,
                Amount = tx.Amount,
                Currency = tx.Currency,
                ProviderMode = isVnPay ? "VnPay" : "Simulated",
                PaymentUrl = paymentUrl
            };
        }
    }

    [Authorize]
    public async Task<CompleteSimulatedPaymentResultDto> CompleteSimulatedPaymentAsync(CompleteSimulatedPaymentDto input)
    {
        EnsureCustomerOnlyForBooking();

        if (!IsDevelopmentSimulationAllowed)
        {
            throw new BusinessException("BookingHotel:PaymentMethodInvalid");
        }

        var signingSecret = GetEffectiveSigningSecret()
            ?? throw new BusinessException("BookingHotel:PaymentGatewayNotConfigured");

        using (_dataFilter.Disable<IMultiTenant>())
        {
            var tx = await _paymentTransactionRepository.FirstOrDefaultAsync(x => x.TransactionCode == input.TransactionCode.Trim());
            if (tx == null)
            {
                throw new BusinessException("BookingHotel:PaymentTransactionNotFound");
            }

            var booking = await GetOwnedBookingOrThrowAsync(tx.BookingId);

            if (!VnPaySignatureHelper.VerifySimulatedSessionSignature(
                    signingSecret,
                    tx.TransactionCode,
                    tx.Amount,
                    booking.BookingCode,
                    input.Signature))
            {
                throw new BusinessException("BookingHotel:PaymentSignatureInvalid");
            }

            var responseCode = input.Outcome?.Trim().ToLowerInvariant() switch
            {
                "success" => "00",
                "cancelled" => "24",
                _ => "99"
            };

            var nowUtc = Clock.Now;
            var gatewayTxNo = $"SIM{nowUtc:yyyyMMddHHmmss}";
            var parameters = new Dictionary<string, string>
            {
                ["vnp_TmnCode"] = "SIMULATED",
                ["vnp_Amount"] = ((long)Math.Round(tx.Amount * 100m, 0)).ToString(CultureInfo.InvariantCulture),
                ["vnp_BankCode"] = string.IsNullOrWhiteSpace(input.BankCode) ? "VNPAYQR" : input.BankCode.Trim(),
                ["vnp_OrderInfo"] = $"Booking {booking.BookingCode}",
                ["vnp_PayDate"] = nowUtc.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture),
                ["vnp_ResponseCode"] = responseCode,
                ["vnp_TransactionNo"] = gatewayTxNo,
                ["vnp_TransactionStatus"] = responseCode,
                ["vnp_TxnRef"] = tx.TransactionCode
            };

            var signedQuery = VnPaySignatureHelper.BuildSignedQueryString(parameters, signingSecret);
            return new CompleteSimulatedPaymentResultDto
            {
                ReturnUrl = $"/booking/payment/return?{signedQuery}"
            };
        }
    }

    [AllowAnonymous]
    public async Task<VerifyPaymentReturnResultDto> VerifyReturnAsync(VerifyPaymentReturnDto input)
    {
        var query = input.QueryParameters ?? new Dictionary<string, string>();
        var signingSecret = GetEffectiveSigningSecret();
        var isSignatureValid = !string.IsNullOrWhiteSpace(signingSecret) &&
            VnPaySignatureHelper.VerifySignedParameters(query, signingSecret);

        query.TryGetValue("vnp_TxnRef", out var txnRef);
        query.TryGetValue("vnp_ResponseCode", out var responseCode);
        query.TryGetValue("vnp_TransactionStatus", out var txStatusCode);
        query.TryGetValue("vnp_TransactionNo", out var gatewayTxNo);
        query.TryGetValue("vnp_BankCode", out var bankCode);
        query.TryGetValue("vnp_Amount", out var rawAmount);

        if (!isSignatureValid || string.IsNullOrWhiteSpace(txnRef))
        {
            Logger.LogWarning("Rejected payment return with invalid HMAC signature. TxnRef={TxnRef}", txnRef);
            return new VerifyPaymentReturnResultDto
            {
                IsSuccess = false,
                IsSignatureValid = false,
                TransactionCode = txnRef ?? string.Empty,
                ResponseCode = responseCode ?? "97",
                TransactionStatus = PaymentTransactionStatus.Failed,
                MessageKey = "Payment:ResultInvalidMessage"
            };
        }

        using (_dataFilter.Disable<IMultiTenant>())
        {
            var tx = await _paymentTransactionRepository.FirstOrDefaultAsync(x => x.TransactionCode == txnRef.Trim());
            if (tx == null)
            {
                return new VerifyPaymentReturnResultDto
                {
                    IsSuccess = false,
                    IsSignatureValid = true,
                    TransactionCode = txnRef.Trim(),
                    ResponseCode = "01",
                    TransactionStatus = PaymentTransactionStatus.Failed,
                    MessageKey = "BookingHotel:PaymentTransactionNotFound"
                };
            }

            using var bookingLock = await _lockProvider.AcquireBookingLockAsync(tx.BookingId);
            tx = await _paymentTransactionRepository.GetAsync(tx.Id);
            var booking = await _bookingRepository.GetAsync(tx.BookingId);

            var verifiedAmount = ParseVnPayAmount(rawAmount);
            var isGatewaySuccess =
                string.Equals(responseCode, "00", StringComparison.Ordinal) &&
                (string.IsNullOrWhiteSpace(txStatusCode) || string.Equals(txStatusCode, "00", StringComparison.Ordinal));

            if (tx.Status == PaymentTransactionStatus.Succeeded)
            {
                return BuildReturnResult(tx, booking, isSuccess: true, isSignatureValid: true, "Payment:ResultSuccessMessage");
            }

            if (isGatewaySuccess)
            {
                try
                {
                    var allBookingTransactions = await _paymentTransactionRepository.GetListAsync(x =>
                        x.BookingId == booking.Id);
                    var pendingIdsBefore = allBookingTransactions
                        .Where(x => x.Id != tx.Id && x.Status == PaymentTransactionStatus.Pending)
                        .Select(x => x.Id)
                        .ToHashSet();

                    _paymentDomainService.ApplyOnlinePaymentSuccess(
                        booking: booking,
                        transaction: tx,
                        verifiedAmount: verifiedAmount,
                        paidAtUtc: Clock.Now,
                        gatewayTransactionNo: gatewayTxNo,
                        responseCode: responseCode,
                        bankCode: bankCode,
                        allBookingTransactions: allBookingTransactions);

                    await _paymentTransactionRepository.UpdateAsync(tx);
                    foreach (var other in allBookingTransactions.Where(x => pendingIdsBefore.Contains(x.Id) && x.Status == PaymentTransactionStatus.Cancelled))
                    {
                        await _paymentTransactionRepository.UpdateAsync(other);
                    }
                    await _bookingRepository.UpdateAsync(booking, autoSave: true);

                    if (_notificationPublisher != null && booking.GuestId.HasValue)
                    {
                        var hotelName = _hotelRepository != null
                            ? (await _hotelRepository.FindAsync(booking.HotelId))?.Name ?? "Booking Hotel"
                            : "Booking Hotel";
                        var paymentSummary = _paymentDomainService.CalculatePaymentSummary(booking.TotalAmount, allBookingTransactions);
                        var outstanding = paymentSummary.OutstandingAmount;
                        await _notificationPublisher.PublishSafeAsync(new CustomerNotificationPublishRequest
                        {
                            CustomerUserId = booking.GuestId,
                            EventType = CustomerNotificationEventType.OnlinePaymentSucceeded,
                            BookingId = booking.Id,
                            BookingCode = booking.BookingCode,
                            HotelTenantId = booking.TenantId,
                            HotelId = booking.HotelId,
                            DeduplicationKey = CustomerNotificationDomainService.BuildPaymentTxDedupKey(
                                CustomerNotificationEventType.OnlinePaymentSucceeded, tx.Id),
                            Parameters = new Dictionary<string, string>
                            {
                                ["bookingCode"] = booking.BookingCode,
                                ["hotelName"] = hotelName,
                                ["amount"] = CustomerNotificationDomainService.FormatVnd(verifiedAmount),
                                ["outstandingAmount"] = CustomerNotificationDomainService.FormatVnd(outstanding)
                            }
                        });
                    }

                    return BuildReturnResult(tx, booking, isSuccess: true, isSignatureValid: true, "Payment:ResultSuccessMessage");
                }
                catch (BusinessException ex) when (ex.Code == "BookingHotel:PaymentAmountMismatch")
                {
                    await _paymentTransactionRepository.UpdateAsync(tx, autoSave: true);
                    Logger.LogWarning("Payment amount mismatch for TxnRef={TxnRef}. Expected={Expected}, Received={Received}",
                        tx.TransactionCode, tx.Amount, verifiedAmount);
                    return BuildReturnResult(tx, booking, isSuccess: false, isSignatureValid: true, "BookingHotel:PaymentAmountMismatch");
                }
            }

            var isCancelled = string.Equals(responseCode, "24", StringComparison.Ordinal);
            _paymentDomainService.ApplyOnlinePaymentFailure(tx, responseCode, isCancelled);
            await _paymentTransactionRepository.UpdateAsync(tx, autoSave: true);

            if (_notificationPublisher != null && booking.GuestId.HasValue)
            {
                var hotelName = _hotelRepository != null
                    ? (await _hotelRepository.FindAsync(booking.HotelId))?.Name ?? "Booking Hotel"
                    : "Booking Hotel";
                await _notificationPublisher.PublishSafeAsync(new CustomerNotificationPublishRequest
                {
                    CustomerUserId = booking.GuestId,
                    EventType = CustomerNotificationEventType.OnlinePaymentFailed,
                    BookingId = booking.Id,
                    BookingCode = booking.BookingCode,
                    HotelTenantId = booking.TenantId,
                    HotelId = booking.HotelId,
                    DeduplicationKey = CustomerNotificationDomainService.BuildPaymentTxDedupKey(
                        CustomerNotificationEventType.OnlinePaymentFailed, tx.Id),
                    Parameters = new Dictionary<string, string>
                    {
                        ["bookingCode"] = booking.BookingCode,
                        ["hotelName"] = hotelName,
                        ["amount"] = CustomerNotificationDomainService.FormatVnd(tx.Amount)
                    }
                });
            }

            var msgKey = isCancelled ? "Payment:ResultCancelledMessage" : "Payment:ResultFailedMessage";
            return BuildReturnResult(tx, booking, isSuccess: false, isSignatureValid: true, msgKey);
        }
    }

    [AllowAnonymous]
    public async Task<VnPayIpnResponseDto> HandleVnPayIpnAsync(Dictionary<string, string> queryParameters)
    {
        var signingSecret = GetEffectiveSigningSecret();
        if (string.IsNullOrWhiteSpace(signingSecret) ||
            !VnPaySignatureHelper.VerifySignedParameters(queryParameters, signingSecret))
        {
            return new VnPayIpnResponseDto { RspCode = "97", Message = "Invalid signature" };
        }

        if (!queryParameters.TryGetValue("vnp_TxnRef", out var txnRef) || string.IsNullOrWhiteSpace(txnRef))
        {
            return new VnPayIpnResponseDto { RspCode = "01", Message = "Order not found" };
        }

        using (_dataFilter.Disable<IMultiTenant>())
        {
            var tx = await _paymentTransactionRepository.FirstOrDefaultAsync(x => x.TransactionCode == txnRef.Trim());
            if (tx == null)
            {
                return new VnPayIpnResponseDto { RspCode = "01", Message = "Order not found" };
            }

            if (tx.Status == PaymentTransactionStatus.Succeeded)
            {
                return new VnPayIpnResponseDto { RspCode = "02", Message = "Order already confirmed" };
            }

            queryParameters.TryGetValue("vnp_Amount", out var rawAmount);
            var verifiedAmount = ParseVnPayAmount(rawAmount);
            if (Math.Abs(tx.Amount - verifiedAmount) > 0.01m)
            {
                return new VnPayIpnResponseDto { RspCode = "04", Message = "Invalid amount" };
            }
        }

        var result = await VerifyReturnAsync(new VerifyPaymentReturnDto { QueryParameters = queryParameters });
        return result.IsSignatureValid
            ? new VnPayIpnResponseDto { RspCode = "00", Message = "Confirm Success" }
            : new VnPayIpnResponseDto { RspCode = "97", Message = "Invalid signature" };
    }

    [Authorize]
    public async Task<List<BookingPaymentTransactionDto>> GetByBookingAsync(Guid bookingId)
    {
        using (_dataFilter.Disable<IMultiTenant>())
        {
            await GetOwnedBookingOrThrowAsync(bookingId);
            var list = await _paymentTransactionRepository.GetListAsync(x => x.BookingId == bookingId);
            return list
                .OrderByDescending(x => x.CreationTime)
                .Select(MapToDto)
                .ToList();
        }
    }

    private async Task<Booking> GetOwnedBookingOrThrowAsync(Guid bookingId)
    {
        var booking = await _bookingRepository.FindAsync(bookingId);
        if (booking == null)
        {
            throw new BusinessException("BookingHotel:CustomerBookingNotFound");
        }

        var currentUserId = CurrentUser.Id;
        var currentEmail = CurrentUser.Email;

        var isOwner =
            (currentUserId.HasValue && booking.GuestId == currentUserId.Value) ||
            (!string.IsNullOrWhiteSpace(currentEmail) &&
             string.Equals(booking.GuestEmail, currentEmail, StringComparison.OrdinalIgnoreCase));

        if (!isOwner)
        {
            throw new BusinessException("BookingHotel:CustomerBookingNotFound");
        }

        return booking;
    }

    private string BuildVnPayRedirectUrl(PaymentTransaction tx, Booking booking, string? bankCode, DateTime nowUtc)
    {
        var vnTime = TimeZoneInfo.ConvertTimeFromUtc(
            DateTime.SpecifyKind(nowUtc.ToUniversalTime(), DateTimeKind.Utc),
            TimeZoneInfo.CreateCustomTimeZone("VN", TimeSpan.FromHours(7), "Vietnam", "Vietnam"));

        var parameters = new Dictionary<string, string>
        {
            ["vnp_Version"] = _vnPayOptions.Version,
            ["vnp_Command"] = _vnPayOptions.Command,
            ["vnp_TmnCode"] = _vnPayOptions.TmnCode.Trim(),
            ["vnp_Amount"] = ((long)Math.Round(tx.Amount * 100m, 0)).ToString(CultureInfo.InvariantCulture),
            ["vnp_CreateDate"] = vnTime.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture),
            ["vnp_ExpireDate"] = vnTime.AddMinutes(15).ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture),
            ["vnp_CurrCode"] = _vnPayOptions.CurrCode,
            ["vnp_IpAddr"] = "127.0.0.1",
            ["vnp_Locale"] = _vnPayOptions.Locale,
            ["vnp_OrderInfo"] = $"Thanh toan dat phong {booking.BookingCode}",
            ["vnp_OrderType"] = "other",
            ["vnp_ReturnUrl"] = _vnPayOptions.ReturnUrl,
            ["vnp_TxnRef"] = tx.TransactionCode
        };

        if (!string.IsNullOrWhiteSpace(bankCode))
        {
            parameters["vnp_BankCode"] = bankCode.Trim();
        }

        var signedQuery = VnPaySignatureHelper.BuildSignedQueryString(parameters, _vnPayOptions.HashSecret.Trim());
        return $"{_vnPayOptions.PaymentUrl}?{signedQuery}";
    }

    private static decimal ParseVnPayAmount(string? rawAmount)
    {
        if (long.TryParse(rawAmount, NumberStyles.Integer, CultureInfo.InvariantCulture, out var minorUnits))
        {
            return minorUnits / 100m;
        }
        return -1m;
    }

    private static VerifyPaymentReturnResultDto BuildReturnResult(
        PaymentTransaction tx,
        Booking booking,
        bool isSuccess,
        bool isSignatureValid,
        string messageKey)
    {
        return new VerifyPaymentReturnResultDto
        {
            IsSuccess = isSuccess,
            IsSignatureValid = isSignatureValid,
            TransactionCode = tx.TransactionCode,
            BookingId = booking.Id,
            BookingCode = booking.BookingCode,
            Amount = tx.Amount,
            Currency = tx.Currency,
            TransactionStatus = tx.Status,
            BookingStatus = (int)booking.BookingStatus,
            PaymentStatus = (int)booking.PaymentStatus,
            ResponseCode = tx.GatewayResponseCode,
            GatewayTransactionNo = tx.GatewayTransactionNo,
            BankCode = tx.GatewayBankCode,
            PaidAt = tx.PaidAt,
            MessageKey = messageKey
        };
    }

    internal static BookingPaymentTransactionDto MapToDto(PaymentTransaction tx)
    {
        return new BookingPaymentTransactionDto
        {
            Id = tx.Id,
            BookingId = tx.BookingId,
            TransactionCode = tx.TransactionCode,
            Channel = tx.Channel,
            Method = tx.Method,
            Amount = tx.Amount,
            Currency = tx.Currency,
            Status = tx.Status,
            GatewayTransactionNo = tx.GatewayTransactionNo,
            GatewayResponseCode = tx.GatewayResponseCode,
            GatewayBankCode = tx.GatewayBankCode,
            ReferenceCode = tx.ReferenceCode,
            Notes = tx.Notes,
            PaidAt = tx.PaidAt,
            ProcessedByUserName = tx.ProcessedByUserName,
            CreationTime = tx.CreationTime
        };
    }
}
