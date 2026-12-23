import { ChangeDetectionStrategy, Component, OnDestroy, OnInit, computed, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ActivatedRoute, Router } from '@angular/router';
import { LocalizationPipe, LocalizationService } from '@abp/ng.core';
import { BookingPaymentService } from '../../services/booking-payment.service';
import { BhToastrService } from '../../../shared/components/toastr/bh-toastr.service';

@Component({
  selector: 'app-simulated-payment-gateway',
  standalone: true,
  imports: [CommonModule, LocalizationPipe],
  templateUrl: './simulated-payment-gateway.component.html',
  styleUrls: ['./simulated-payment-gateway.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SimulatedPaymentGatewayComponent implements OnInit, OnDestroy {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly paymentService = inject(BookingPaymentService);
  private readonly toastr = inject(BhToastrService);
  private readonly localization = inject(LocalizationService);

  readonly transactionCode = signal<string>('');
  readonly bookingId = signal<string>('');
  readonly bookingCode = signal<string>('');
  readonly amount = signal<number>(0);
  readonly signature = signal<string>('');
  readonly selectedBankCode = signal<string>('VNPAYQR');
  readonly isProcessing = signal<boolean>(false);
  readonly isInvalidSession = signal<boolean>(false);
  readonly expiresAtMs = signal<number | null>(null);
  readonly nowMs = signal<number>(Date.now());
  private countdownTimer: ReturnType<typeof setInterval> | null = null;

  readonly remainingSeconds = computed<number | null>(() => {
    const exp = this.expiresAtMs();
    if (exp === null) return null;
    return Math.max(0, Math.floor((exp - this.nowMs()) / 1000));
  });

  readonly isExpired = computed<boolean>(() => {
    const rem = this.remainingSeconds();
    return rem !== null && rem <= 0;
  });

  readonly countdownText = computed<string | null>(() => {
    const rem = this.remainingSeconds();
    if (rem === null) return null;
    const mins = Math.floor(rem / 60);
    const secs = rem % 60;
    return `${String(mins).padStart(2, '0')}:${String(secs).padStart(2, '0')}`;
  });

  readonly methods = [
    { code: 'VNPAYQR', icon: 'bi bi-qr-code-scan', labelKey: '::Payment:SimulatedMethodQr' },
    { code: 'NCB', icon: 'bi bi-bank', labelKey: '::Payment:SimulatedMethodAtm' },
    { code: 'INTCARD', icon: 'bi bi-credit-card-2-front', labelKey: '::Payment:SimulatedMethodCard' },
  ];

  ngOnInit(): void {
    const params = this.route.snapshot.queryParamMap;
    const txnCode = params.get('txnCode') || '';
    const bookingId = params.get('bookingId') || '';
    const bookingCode = params.get('bookingCode') || '';
    const amount = Number(params.get('amount') || '0');
    const sig = params.get('sig') || '';
    const expiresAtParam = params.get('expiresAt');

    if (!txnCode || !sig || amount <= 0) {
      this.isInvalidSession.set(true);
      return;
    }

    this.transactionCode.set(txnCode);
    this.bookingId.set(bookingId);
    this.bookingCode.set(bookingCode);
    this.amount.set(amount);
    this.signature.set(sig);

    if (expiresAtParam) {
      const parsed = new Date(expiresAtParam).getTime();
      if (!Number.isNaN(parsed)) {
        this.expiresAtMs.set(parsed);
        this.countdownTimer = setInterval(() => {
          this.nowMs.set(Date.now());
        }, 1000);
      }
    }
  }

  ngOnDestroy(): void {
    if (this.countdownTimer) {
      clearInterval(this.countdownTimer);
      this.countdownTimer = null;
    }
  }

  submitOutcome(outcome: 'Success' | 'Failed' | 'Cancelled'): void {
    if (this.isProcessing()) return;

    this.isProcessing.set(true);
    this.paymentService
      .completeSimulatedPayment({
        transactionCode: this.transactionCode(),
        signature: this.signature(),
        outcome,
        bankCode: this.selectedBankCode(),
      })
      .subscribe({
        next: res => {
          this.router.navigateByUrl(res.returnUrl);
        },
        error: err => {
          this.isProcessing.set(false);
          this.toastr.error(
            err?.error?.error?.message || this.localization.instant('::Payment:ResultInvalidMessage')
          );
        },
      });
  }

  goBack(): void {
    if (this.bookingId()) {
      this.router.navigate(['/booking/confirmation', this.bookingId()]);
    } else {
      this.router.navigate(['/my-bookings']);
    }
  }
}
