import { ChangeDetectionStrategy, Component, OnDestroy, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ActivatedRoute, Router, RouterModule } from '@angular/router';
import { toSignal } from '@angular/core/rxjs-interop';
import { LocalizationPipe, LocalizationService, SessionStateService } from '@abp/ng.core';
import { BhLoadingSpinnerComponent } from '../../../shared/components/loading-spinner/bh-loading-spinner.component';
import { BhEmptyStateComponent } from '../../../shared/components/empty-state/bh-empty-state.component';
import { BhToastrService } from '../../../shared/components/toastr/bh-toastr.service';
import {
  BookingPaymentPolicy,
  BookingStatus,
  CustomerBookingDetailDto,
  PaymentMethod,
  PaymentStatus,
  PaymentTransactionStatus,
} from '../../models/customer-booking.models';
import { CustomerBookingService } from '../../services/customer-booking.service';
import { BookingPaymentService } from '../../services/booking-payment.service';

import { BhDatePipe } from '../../../shared/pipes/bh-date.pipe';
@Component({
  selector: 'app-booking-confirmation',
  standalone: true,
  imports: [ BhDatePipe, 
    CommonModule,
    RouterModule,
    LocalizationPipe,
    BhLoadingSpinnerComponent,
    BhEmptyStateComponent,
  ],
  templateUrl: './booking-confirmation.component.html',
  styleUrls: ['./booking-confirmation.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BookingConfirmationComponent implements OnInit, OnDestroy {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly bookingService = inject(CustomerBookingService);
  private readonly paymentService = inject(BookingPaymentService);
  private readonly toastr = inject(BhToastrService);
  private readonly localization = inject(LocalizationService);
  private readonly sessionState = inject(SessionStateService);
  private readonly currentLang = toSignal(this.sessionState.getLanguage$(), { initialValue: 'vi' });

  readonly BookingStatus = BookingStatus;
  readonly PaymentStatus = PaymentStatus;
  readonly PaymentPolicy = BookingPaymentPolicy;
  readonly PaymentMethod = PaymentMethod;
  readonly PaymentTransactionStatus = PaymentTransactionStatus;

  readonly booking = signal<CustomerBookingDetailDto | null>(null);
  readonly isLoading = signal<boolean>(true);
  readonly isInitiatingPayment = signal<boolean>(false);
  readonly notFound = signal<boolean>(false);
  readonly copiedCode = signal<boolean>(false);
  readonly nowMs = signal<number>(Date.now());
  private countdownTimer: ReturnType<typeof setInterval> | null = null;

  ngOnInit(): void {
    this.countdownTimer = setInterval(() => {
      this.nowMs.set(Date.now());
    }, 1000);
    const id = this.route.snapshot.paramMap.get('id');
    if (!id) {
      this.notFound.set(true);
      this.isLoading.set(false);
      return;
    }

    this.bookingService.getDetail(id).subscribe({
      next: res => {
        this.booking.set(res);
        this.isLoading.set(false);
      },
      error: () => {
        this.notFound.set(true);
        this.isLoading.set(false);
      },
    });
  }

  ngOnDestroy(): void {
    if (this.countdownTimer) {
      clearInterval(this.countdownTimer);
      this.countdownTimer = null;
    }
  }

  getPaymentRemainingSeconds(item: CustomerBookingDetailDto): number | null {
    if (item.bookingStatus !== BookingStatus.PendingPayment || !item.paymentExpiresAt) {
      return null;
    }
    const expiresMs = new Date(item.paymentExpiresAt).getTime();
    if (Number.isNaN(expiresMs)) return null;
    return Math.max(0, Math.floor((expiresMs - this.nowMs()) / 1000));
  }

  isPaymentExpired(item: CustomerBookingDetailDto): boolean {
    const remaining = this.getPaymentRemainingSeconds(item);
    return remaining !== null && remaining <= 0;
  }

  formatCountdown(totalSeconds: number): string {
    const mins = Math.floor(totalSeconds / 60);
    const secs = totalSeconds % 60;
    return `${String(mins).padStart(2, '0')}:${String(secs).padStart(2, '0')}`;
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

  getPaymentMethodKey(method: PaymentMethod): string {
    return `::Payment:Method:${PaymentMethod[method]}`;
  }

  getTxStatusKey(status: PaymentTransactionStatus): string {
    return `::Payment:TxStatus:${PaymentTransactionStatus[status]}`;
  }

  getBookingBadgeClass(status: BookingStatus): string {
    switch (status) {
      case BookingStatus.Confirmed:
        return 'bg-primary text-white';
      case BookingStatus.CheckedIn:
      case BookingStatus.Completed:
        return 'bg-success text-white';
      case BookingStatus.Cancelled:
      case BookingStatus.Rejected:
      case BookingStatus.NoShow:
        return 'bg-danger text-white';
      default:
        return 'bg-warning text-dark';
    }
  }

  getPaymentBadgeClass(status: PaymentStatus): string {
    switch (status) {
      case PaymentStatus.Paid:
        return 'bg-success text-white';
      case PaymentStatus.PartiallyPaid:
        return 'bg-info text-dark';
      case PaymentStatus.Refunded:
        return 'bg-dark text-white';
      default:
        return 'bg-secondary text-white';
    }
  }

  payNow(): void {
    const b = this.booking();
    if (!b || this.isInitiatingPayment()) return;

    this.isInitiatingPayment.set(true);
    this.paymentService.initiateOnlinePayment({ bookingId: b.id }).subscribe({
      next: init => {
        if (init.providerMode === 'Simulated') {
          const url = new URL(init.paymentUrl);
          this.router.navigateByUrl(url.pathname + url.search);
        } else {
          window.location.href = init.paymentUrl;
        }
      },
      error: err => {
        this.isInitiatingPayment.set(false);
        this.toastr.error(
          err?.error?.error?.message || this.localization.instant('::Payment:ResultFailedMessage')
        );
      },
    });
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

  getStarArray(rating?: number | null): number[] {
    const count = Math.max(0, Math.min(5, Math.round(rating ?? 0)));
    return Array.from({ length: count }, (_, idx) => idx);
  }

  canPayOnline(b: CustomerBookingDetailDto): boolean {
    const eligibleStatus =
      b.bookingStatus === BookingStatus.PendingPayment ||
      b.bookingStatus === BookingStatus.Confirmed ||
      b.bookingStatus === BookingStatus.CheckedIn ||
      b.bookingStatus === BookingStatus.Completed;
    if (!eligibleStatus) return false;

    const outstanding =
      b.outstandingAmount !== undefined
        ? b.outstandingAmount
        : (b.paymentStatus === PaymentStatus.Paid ? 0 : b.totalAmount);
    return outstanding > 0;
  }

  getPayButtonKey(b: CustomerBookingDetailDto): string {
    if (this.isInitiatingPayment()) {
      return '::Payment:InitiatingPayment';
    }
    return (b.totalPaidAmount ?? 0) > 0
      ? '::Payment:PayOutstandingButton'
      : '::Payment:PayNowButton';
  }

  copyBookingCode(code: string): void {
    if (!code || typeof navigator === 'undefined' || !navigator.clipboard) return;
    navigator.clipboard.writeText(code).then(() => {
      this.copiedCode.set(true);
      setTimeout(() => this.copiedCode.set(false), 1800);
    });
  }

  goToMyBookings(): void {
    this.router.navigate(['/my-bookings']);
  }

  goHome(): void {
    this.router.navigate(['/']);
  }
}
