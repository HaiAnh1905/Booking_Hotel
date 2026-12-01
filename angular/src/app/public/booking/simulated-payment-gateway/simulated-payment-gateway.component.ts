import { ChangeDetectionStrategy, Component, OnInit, inject, signal } from '@angular/core';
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
export class SimulatedPaymentGatewayComponent implements OnInit {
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

    if (!txnCode || !sig || amount <= 0) {
      this.isInvalidSession.set(true);
      return;
    }

    this.transactionCode.set(txnCode);
    this.bookingId.set(bookingId);
    this.bookingCode.set(bookingCode);
    this.amount.set(amount);
    this.signature.set(sig);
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
