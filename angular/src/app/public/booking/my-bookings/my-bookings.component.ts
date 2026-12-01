import { ChangeDetectionStrategy, Component, OnInit, computed, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router, RouterModule } from '@angular/router';
import { toSignal } from '@angular/core/rxjs-interop';
import { LocalizationPipe, LocalizationService, SessionStateService } from '@abp/ng.core';
import { BhLoadingSpinnerComponent } from '../../../shared/components/loading-spinner/bh-loading-spinner.component';
import { BhEmptyStateComponent } from '../../../shared/components/empty-state/bh-empty-state.component';
import { BhModalComponent } from '../../../shared/components/modal/bh-modal.component';
import { BhSearchableSelectComponent, SelectOption } from '../../../shared/components/searchable-select/bh-searchable-select.component';
import { BhToastrService } from '../../../shared/components/toastr/bh-toastr.service';
import { BhModalConfig } from '../../../shared/models/ui-models';
import {
  BookingPaymentPolicy,
  BookingStatus,
  CustomerBookingDetailDto,
  CustomerBookingSummaryDto,
  PaymentMethod,
  PaymentStatus,
  PaymentTransactionStatus,
} from '../../models/customer-booking.models';
import { CustomerBookingService } from '../../services/customer-booking.service';
import { BookingPaymentService } from '../../services/booking-payment.service';

@Component({
  selector: 'app-my-bookings',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    RouterModule,
    LocalizationPipe,
    BhLoadingSpinnerComponent,
    BhEmptyStateComponent,
    BhModalComponent,
    BhSearchableSelectComponent,
  ],
  templateUrl: './my-bookings.component.html',
  styleUrls: ['./my-bookings.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MyBookingsComponent implements OnInit {
  private readonly router = inject(Router);
  private readonly bookingService = inject(CustomerBookingService);
  private readonly paymentService = inject(BookingPaymentService);
  private readonly toastr = inject(BhToastrService);
  private readonly localization = inject(LocalizationService);
  private readonly sessionState = inject(SessionStateService);
  private readonly currentLang = toSignal(this.sessionState.getLanguage$(), { initialValue: 'vi' });

  readonly BookingStatus = BookingStatus;
  readonly PaymentStatus = PaymentStatus;
  readonly PaymentMethod = PaymentMethod;
  readonly PaymentTransactionStatus = PaymentTransactionStatus;
  readonly payingBookingId = signal<string | null>(null);

  readonly bookings = signal<CustomerBookingSummaryDto[]>([]);
  readonly totalCount = signal<number>(0);
  readonly isLoading = signal<boolean>(true);
  readonly selectedStatus = signal<BookingStatus | ''>('');

  readonly detailModalOpen = signal<boolean>(false);
  readonly isLoadingDetail = signal<boolean>(false);
  readonly selectedDetail = signal<CustomerBookingDetailDto | null>(null);

  // Customer Self-Cancellation Modal
  readonly cancelModalOpen = signal<boolean>(false);
  readonly cancelTarget = signal<CustomerBookingSummaryDto | CustomerBookingDetailDto | null>(null);
  readonly cancelReason = signal<string>('');
  readonly isCancelling = signal<boolean>(false);

  readonly cancelModalConfig: BhModalConfig = {
    titleKey: '::CustomerBooking:CancelModalTitle',
    iconClass: 'bi bi-x-octagon-fill text-danger',
    confirmTextKey: '::CustomerBooking:CancelConfirmButton',
    cancelTextKey: '::Common:Cancel',
    confirmVariant: 'danger',
    size: 'md',
  };

  private readonly cancelPresetKeys = [
    '::CustomerBooking:CancelPreset:ChangePlans',
    '::CustomerBooking:CancelPreset:WrongDates',
    '::CustomerBooking:CancelPreset:BetterOption',
    '::CustomerBooking:CancelPreset:Personal',
  ];

  readonly cancelReasonPresets = computed<string[]>(() => {
    void this.currentLang();
    return this.cancelPresetKeys.map(k => this.localization.instant(k));
  });

  readonly detailModalConfig: BhModalConfig = {
    titleKey: '::CustomerBooking:DetailModalTitle',
    iconClass: 'bi bi-journal-text text-danger',
    confirmTextKey: '::PublicDiscovery:SummaryCloseButton',
    confirmVariant: 'primary',
    hideCancelButton: true,
    size: 'lg',
  };

  readonly statusFilterOptions: { value: BookingStatus | ''; labelKey: string }[] = [
    { value: '', labelKey: '::CustomerBooking:FilterAllStatuses' },
    { value: BookingStatus.PendingConfirmation, labelKey: '::CustomerBooking:BookingStatus:PendingConfirmation' },
    { value: BookingStatus.PendingPayment, labelKey: '::CustomerBooking:BookingStatus:PendingPayment' },
    { value: BookingStatus.Confirmed, labelKey: '::CustomerBooking:BookingStatus:Confirmed' },
    { value: BookingStatus.CheckedIn, labelKey: '::CustomerBooking:BookingStatus:CheckedIn' },
    { value: BookingStatus.Completed, labelKey: '::CustomerBooking:BookingStatus:Completed' },
    { value: BookingStatus.Cancelled, labelKey: '::CustomerBooking:BookingStatus:Cancelled' },
  ];

  readonly statusSelectOptions = computed<SelectOption[]>(() => {
    void this.currentLang();
    return this.statusFilterOptions.map(opt => ({
      value: opt.value,
      label: this.localization.instant(opt.labelKey),
    }));
  });

  ngOnInit(): void {
    this.loadBookings();
  }

  onStatusFilterChange(value: BookingStatus | '' | null): void {
    this.selectedStatus.set(value === null || value === undefined ? '' : value);
    this.loadBookings();
  }

  loadBookings(): void {
    this.isLoading.set(true);
    const status = this.selectedStatus();
    this.bookingService
      .getMyBookings({
        bookingStatus: status === '' ? undefined : status,
        skipCount: 0,
        maxResultCount: 30,
      })
      .subscribe({
        next: res => {
          this.bookings.set(res.items || []);
          this.totalCount.set(res.totalCount || 0);
          this.isLoading.set(false);
        },
        error: () => {
          this.bookings.set([]);
          this.isLoading.set(false);
        },
      });
  }

  openDetail(item: CustomerBookingSummaryDto): void {
    this.detailModalOpen.set(true);
    this.isLoadingDetail.set(true);
    this.selectedDetail.set(null);

    this.bookingService.getDetail(item.id).subscribe({
      next: detail => {
        this.selectedDetail.set(detail);
        this.isLoadingDetail.set(false);
      },
      error: () => {
        this.isLoadingDetail.set(false);
        this.detailModalOpen.set(false);
      },
    });
  }

  closeDetail(): void {
    this.detailModalOpen.set(false);
  }

  canCancelBooking(item: CustomerBookingSummaryDto): boolean {
    if (item.canCancel !== undefined) {
      return item.canCancel;
    }
    return (
      item.bookingStatus === BookingStatus.PendingConfirmation ||
      item.bookingStatus === BookingStatus.PendingPayment ||
      item.bookingStatus === BookingStatus.Confirmed
    );
  }

  openCancelModal(item: CustomerBookingSummaryDto | CustomerBookingDetailDto): void {
    this.cancelTarget.set(item);
    this.cancelReason.set('');
    this.cancelModalOpen.set(true);
  }

  closeCancelModal(): void {
    if (this.isCancelling()) return;
    this.cancelModalOpen.set(false);
    this.cancelTarget.set(null);
    this.cancelReason.set('');
  }

  selectCancelPreset(preset: string): void {
    this.cancelReason.set(preset);
  }

  isCancelPresetActive(preset: string): boolean {
    return this.cancelReason().trim().toLowerCase() === preset.trim().toLowerCase();
  }

  getCancelPolicyType(
    target: CustomerBookingSummaryDto | CustomerBookingDetailDto
  ): 'free' | 'refundable' | 'pastCutoff' | 'nonRefundable' {
    switch (target.cancellationPolicyOutcome) {
      case 'FreeUnpaid':
        return 'free';
      case 'Refundable':
        return 'refundable';
      case 'PastCutoff':
        return 'pastCutoff';
      case 'NonRefundable':
        return 'nonRefundable';
      default:
        return (target.totalPaidAmount ?? 0) <= 0 ? 'free' : 'nonRefundable';
    }
  }

  getCancelCutoffHours(target: CustomerBookingSummaryDto | CustomerBookingDetailDto): string {
    return String(target.cancellationCutoffHours ?? 0);
  }

  getCancelRefundAmount(target: CustomerBookingSummaryDto | CustomerBookingDetailDto): number {
    return target.estimatedCancellationRefundAmount ?? 0;
  }

  formatAmountVnd(amount?: number | null): string {
    return Math.round(amount ?? 0).toLocaleString('vi-VN');
  }

  submitCancel(): void {
    const target = this.cancelTarget();
    if (!target || this.isCancelling()) return;

    const reason = this.cancelReason().trim();
    if (reason.length < 3) {
      this.toastr.warning(this.localization.instant('::BookingHotel:CustomerCancelReasonRequired'));
      return;
    }

    this.isCancelling.set(true);
    this.bookingService.cancel(target.id, { reason }).subscribe({
      next: updated => {
        this.isCancelling.set(false);
        this.cancelModalOpen.set(false);
        this.cancelTarget.set(null);
        this.cancelReason.set('');

        if (this.selectedDetail()?.id === updated.id) {
          this.selectedDetail.set(updated);
        }

        this.toastr.success(
          this.localization.instant('::CustomerBooking:CancelSuccess', updated.bookingCode)
        );
        this.loadBookings();
      },
      error: err => {
        this.isCancelling.set(false);
        this.toastr.error(
          err?.error?.error?.message || this.localization.instant('::BookingHotel:CustomerCancelNotAllowed')
        );
      },
    });
  }

  canPayOnline(item: CustomerBookingSummaryDto): boolean {
    const eligibleStatus =
      item.bookingStatus === BookingStatus.PendingPayment ||
      item.bookingStatus === BookingStatus.Confirmed ||
      item.bookingStatus === BookingStatus.CheckedIn ||
      item.bookingStatus === BookingStatus.Completed;
    if (!eligibleStatus) return false;

    const outstanding =
      item.outstandingAmount !== undefined
        ? item.outstandingAmount
        : (item.paymentStatus === PaymentStatus.Paid ? 0 : item.totalAmount);
    return outstanding > 0;
  }

  getPayButtonKey(item: CustomerBookingSummaryDto): string {
    if (this.payingBookingId() === item.id) {
      return '::Payment:InitiatingPayment';
    }
    return (item.totalPaidAmount ?? 0) > 0
      ? '::Payment:PayOutstandingButton'
      : '::Payment:PayNowButton';
  }

  payNow(bookingId: string): void {
    if (this.payingBookingId()) return;
    this.payingBookingId.set(bookingId);
    this.paymentService.initiateOnlinePayment({ bookingId }).subscribe({
      next: init => {
        if (init.providerMode === 'Simulated') {
          const url = new URL(init.paymentUrl);
          this.router.navigateByUrl(url.pathname + url.search);
        } else {
          window.location.href = init.paymentUrl;
        }
      },
      error: err => {
        this.payingBookingId.set(null);
        this.toastr.error(
          err?.error?.error?.message || this.localization.instant('::Payment:ResultFailedMessage')
        );
      },
    });
  }

  getPaymentMethodKey(method: PaymentMethod): string {
    return `::Payment:Method:${PaymentMethod[method]}`;
  }

  getTxStatusKey(status: PaymentTransactionStatus): string {
    return `::Payment:TxStatus:${PaymentTransactionStatus[status]}`;
  }

  getBookingStatusKey(status: BookingStatus): string {
    return `::CustomerBooking:BookingStatus:${BookingStatus[status]}`;
  }

  getPaymentStatusKey(status: PaymentStatus): string {
    return `::CustomerBooking:PaymentStatus:${PaymentStatus[status]}`;
  }

  getPaymentPolicyKey(policy: BookingPaymentPolicy): string {
    return `::CustomerBooking:PaymentPolicy:${BookingPaymentPolicy[policy]}`;
  }

  getStatusBadgeClass(status: BookingStatus): string {
    switch (status) {
      case BookingStatus.Confirmed:
      case BookingStatus.CheckedIn:
      case BookingStatus.Completed:
        return 'bg-success';
      case BookingStatus.PendingConfirmation:
      case BookingStatus.PendingPayment:
        return 'bg-warning text-dark';
      case BookingStatus.Cancelled:
      case BookingStatus.Rejected:
      case BookingStatus.NoShow:
        return 'bg-danger';
      default:
        return 'bg-secondary';
    }
  }

  formatIsoDateShort(isoDate: string): string {
    if (!isoDate) return '';
    const parts = isoDate.split('T')[0].split('-');
    return parts.length === 3 ? `${parts[2]}/${parts[1]}/${parts[0]}` : isoDate;
  }

  formatWeekday(isoDate: string): string {
    if (!isoDate) return '';
    const parts = isoDate.split('T')[0].split('-').map(Number);
    if (parts.length !== 3 || parts.some(n => Number.isNaN(n))) return '';
    const dt = new Date(parts[0], parts[1] - 1, parts[2]);
    const locale = this.currentLang()?.startsWith('en') ? 'en-US' : 'vi-VN';
    return new Intl.DateTimeFormat(locale, { weekday: 'long' }).format(dt);
  }

  exploreHotels(): void {
    this.router.navigate(['/hotels']);
  }
}
