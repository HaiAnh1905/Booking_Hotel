import { ChangeDetectionStrategy, Component, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ActivatedRoute, Router } from '@angular/router';
import { LocalizationPipe, LocalizationService } from '@abp/ng.core';
import { BhLoadingSpinnerComponent } from '../../../shared/components/loading-spinner/bh-loading-spinner.component';
import {
  BookingPaymentService,
  VerifyPaymentReturnResultDto,
} from '../../services/booking-payment.service';
import { CustomerNotificationsRefreshService } from '../../services/customer-notifications-refresh.service';
import { BhToastrService } from '../../../shared/components/toastr/bh-toastr.service';

import { BhDatePipe } from '../../../shared/pipes/bh-date.pipe';
@Component({
  selector: 'app-booking-payment-return',
  standalone: true,
  imports: [ BhDatePipe, CommonModule, LocalizationPipe, BhLoadingSpinnerComponent],
  templateUrl: './booking-payment-return.component.html',
  styleUrls: ['./booking-payment-return.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BookingPaymentReturnComponent implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly paymentService = inject(BookingPaymentService);
  private readonly notificationsRefresh = inject(CustomerNotificationsRefreshService);
  private readonly toastr = inject(BhToastrService);
  private readonly localization = inject(LocalizationService);

  readonly isVerifying = signal<boolean>(true);
  readonly isRetrying = signal<boolean>(false);
  readonly result = signal<VerifyPaymentReturnResultDto | null>(null);

  ngOnInit(): void {
    const queryMap: Record<string, string> = {};
    const paramMap = this.route.snapshot.queryParamMap;
    for (const key of paramMap.keys) {
      const value = paramMap.get(key);
      if (value !== null) {
        queryMap[key] = value;
      }
    }

    this.paymentService.verifyReturn(queryMap).subscribe({
      next: res => {
        this.result.set(res);
        this.isVerifying.set(false);
        this.notificationsRefresh.triggerRefresh();
      },
      error: () => {
        this.result.set({
          isSuccess: false,
          isSignatureValid: false,
          transactionCode: queryMap['vnp_TxnRef'] || '',
          bookingCode: '',
          amount: 0,
          currency: 'VND',
          transactionStatus: 3,
          bookingStatus: 8,
          paymentStatus: 1,
          messageKey: 'Payment:ResultInvalidMessage',
        });
        this.isVerifying.set(false);
      },
    });
  }

  getTitleKey(r: VerifyPaymentReturnResultDto): string {
    if (!r.isSignatureValid) return '::Payment:ResultInvalidTitle';
    if (r.isSuccess) return '::Payment:ResultSuccessTitle';
    if (r.responseCode === '24') return '::Payment:ResultCancelledTitle';
    return '::Payment:ResultFailedTitle';
  }

  getMessageKey(r: VerifyPaymentReturnResultDto): string {
    if (!r.messageKey) return '::Payment:ResultFailedMessage';
    return r.messageKey.startsWith('::') ? r.messageKey : `::${r.messageKey}`;
  }

  retryPayment(): void {
    const bookingId = this.result()?.bookingId;
    if (!bookingId || this.isRetrying()) return;

    this.isRetrying.set(true);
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
        this.isRetrying.set(false);
        this.toastr.error(
          err?.error?.error?.message || this.localization.instant('::Payment:ResultFailedMessage')
        );
      },
    });
  }

  goToConfirmation(): void {
    const bookingId = this.result()?.bookingId;
    if (bookingId) {
      this.router.navigate(['/booking/confirmation', bookingId]);
    } else {
      this.router.navigate(['/my-bookings']);
    }
  }

  goToMyBookings(): void {
    this.router.navigate(['/my-bookings']);
  }
}
