namespace BookingHotel.Payments;

public enum PaymentChannel
{
    OnlineGateway = 1,
    FrontdeskManual = 2
}

public enum PaymentMethod
{
    VnPay = 1,
    SimulatedOnline = 2,
    Cash = 3,
    BankTransfer = 4,
    CardPos = 5
}

public enum PaymentTransactionStatus
{
    Pending = 1,
    Succeeded = 2,
    Failed = 3,
    Cancelled = 4,
    Refunded = 5
}
