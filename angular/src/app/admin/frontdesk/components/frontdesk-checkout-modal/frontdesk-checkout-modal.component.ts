import {
  ChangeDetectionStrategy,
  Component,
  EventEmitter,
  Input,
  OnChanges,
  Output,
  SimpleChanges,
  computed,
  inject,
  signal,
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { LocalizationPipe, LocalizationService, PermissionService } from '@abp/ng.core';
import { forkJoin, of } from 'rxjs';
import { catchError } from 'rxjs/operators';
import { BhLoadingSpinnerComponent } from '../../../../shared/components/loading-spinner/bh-loading-spinner.component';
import { BhToastrService } from '../../../../shared/components/toastr/bh-toastr.service';
import {
  FrontdeskCheckOutMode,
  FrontdeskCheckOutPreviewDto,
  FrontdeskReservationDetailDto,
  FrontdeskService,
  PaymentStatus,
} from '../../../services/frontdesk/frontdesk.service';
import { ApprovalTicketStatus, ApprovalTicketType } from '../../../services/operational-approval.service';
import { FrontdeskApprovalModalComponent } from '../frontdesk-approval-modal.component';
import { FrontdeskAlertsRefreshService } from '../../services/frontdesk-alerts-refresh.service';

export interface FrontdeskCheckoutTarget {
  id: string;
  bookingCode: string;
  guestFullName: string;
  assignedRoomNumber?: string | null;
  checkOutDate: string;
  totalAmount: number;
  totalPaidAmount: number;
  outstandingAmount: number;
  paymentStatus: PaymentStatus;
}

@Component({
  selector: 'bh-frontdesk-checkout-modal',
  standalone: true,
  imports: [CommonModule, FormsModule, LocalizationPipe, BhLoadingSpinnerComponent, FrontdeskApprovalModalComponent],
  templateUrl: './frontdesk-checkout-modal.component.html',
  styleUrls: ['./frontdesk-checkout-modal.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FrontdeskCheckoutModalComponent implements OnChanges {
  private readonly frontdeskService = inject(FrontdeskService);
  private readonly permissionService = inject(PermissionService);
  private readonly toastr = inject(BhToastrService);
  private readonly localization = inject(LocalizationService);
  private readonly alertsRefresh = inject(FrontdeskAlertsRefreshService);

  @Input() isOpen = false;
  @Input() hotelId: string | null = null;
  @Input() target: FrontdeskCheckoutTarget | null = null;

  @Output() closed = new EventEmitter<void>();
  @Output() checkedOut = new EventEmitter<FrontdeskReservationDetailDto>();
  @Output() collectPaymentRequested = new EventEmitter<string>();

  readonly CheckOutMode = FrontdeskCheckOutMode;
  readonly TicketStatus = ApprovalTicketStatus;

  readonly isLoadingLive = signal<boolean>(false);
  readonly isSubmitting = signal<boolean>(false);
  readonly liveDetail = signal<FrontdeskReservationDetailDto | null>(null);
  readonly preview = signal<FrontdeskCheckOutPreviewDto | null>(null);

  readonly frontdeskNotes = signal<string>('');
  readonly allowWithOutstanding = signal<boolean>(false);
  readonly outstandingReason = signal<string>('');
  readonly guestConfirmedFee = signal<boolean>(false);
  readonly waiveFeeOrPenalty = signal<boolean>(false);
  readonly waiveReason = signal<string>('');
  readonly isApprovalModalOpen = signal<boolean>(false);

  readonly hasExceptionPermission = computed<boolean>(() => {
    const p = this.preview();
    if (p) return p.canCheckoutWithOutstandingBalance;
    const detail = this.liveDetail();
    if (detail && detail.canCheckoutWithOutstandingBalance !== undefined) {
      return detail.canCheckoutWithOutstandingBalance;
    }
    return this.permissionService.getGrantedPolicy('BookingHotel.Bookings.AllowCheckoutWithOutstandingBalance');
  });

  readonly hasApprovedWaiverTicket = computed<boolean>(
    () => this.preview()?.latestApprovalTicket?.status === ApprovalTicketStatus.Approved
  );

  readonly activeFeeOrPenalty = computed<number>(() => {
    const p = this.preview();
    if (!p) return 0;
    if (p.mode === FrontdeskCheckOutMode.EarlyCheckOut) {
      return this.waiveFeeOrPenalty() || this.hasApprovedWaiverTicket() ? 0 : p.calculatedEarlyCheckOutPenalty;
    }
    if (p.mode === FrontdeskCheckOutMode.LateCheckOut) {
      return this.waiveFeeOrPenalty() || this.hasApprovedWaiverTicket() ? 0 : p.calculatedLateCheckOutDeltaFee;
    }
    return 0;
  });

  readonly rawFeeOrPenalty = computed<number>(() => {
    const p = this.preview();
    if (!p) return 0;
    if (p.mode === FrontdeskCheckOutMode.EarlyCheckOut) return p.calculatedEarlyCheckOutPenalty;
    if (p.mode === FrontdeskCheckOutMode.LateCheckOut) return p.calculatedLateCheckOutDeltaFee;
    return 0;
  });

  readonly effectiveTotalAmount = computed<number>(() => {
    const p = this.preview();
    if (!p) return this.liveDetail()?.totalAmount ?? this.target?.totalAmount ?? 0;
    if (this.waiveFeeOrPenalty() && !this.hasApprovedWaiverTicket()) {
      return Math.max(0, p.projectedTotalAmount - this.rawFeeOrPenalty());
    }
    return p.projectedTotalAmount;
  });

  readonly effectiveTotalPaid = computed<number>(
    () => this.preview()?.totalPaidAmount ?? this.liveDetail()?.totalPaidAmount ?? this.target?.totalPaidAmount ?? 0
  );

  readonly effectiveOutstanding = computed<number>(() =>
    Math.max(0, this.effectiveTotalAmount() - this.effectiveTotalPaid())
  );

  readonly effectiveRefundDue = computed<number>(() =>
    Math.max(0, this.effectiveTotalPaid() - this.effectiveTotalAmount())
  );

  readonly effectivePaymentStatus = computed<PaymentStatus>(
    () => this.liveDetail()?.paymentStatus ?? this.target?.paymentStatus ?? PaymentStatus.Unpaid
  );

  readonly effectiveCheckOutDate = computed<string>(
    () => this.liveDetail()?.checkOutDate ?? this.target?.checkOutDate ?? ''
  );

  readonly hasDebt = computed<boolean>(() => this.effectiveOutstanding() > 0);

  readonly approvalTicketTypeForMode = computed<ApprovalTicketType>(() =>
    this.preview()?.mode === FrontdeskCheckOutMode.EarlyCheckOut
      ? ApprovalTicketType.EarlyCheckOut
      : ApprovalTicketType.LateCheckOut
  );

  readonly canConfirm = computed<boolean>(() => {
    if (this.isLoadingLive() || this.isSubmitting() || !this.target) return false;
    if (this.waiveFeeOrPenalty() && !this.hasApprovedWaiverTicket()) {
      if (this.waiveReason().trim().length < 5) return false;
    }
    if (this.activeFeeOrPenalty() > 0 && !this.guestConfirmedFee()) return false;
    if (!this.hasDebt()) return true;
    if (!this.hasExceptionPermission()) return false;
    return this.allowWithOutstanding() && this.outstandingReason().trim().length >= 5;
  });

  ngOnChanges(changes: SimpleChanges): void {
    if ((changes['isOpen'] || changes['target']) && this.isOpen && this.target && this.hotelId) {
      this.frontdeskNotes.set('');
      this.allowWithOutstanding.set(false);
      this.outstandingReason.set('');
      this.guestConfirmedFee.set(false);
      this.waiveFeeOrPenalty.set(false);
      this.waiveReason.set('');
      this.loadLivePreview(this.target.id, this.hotelId);
    }
  }

  loadLivePreview(bookingId: string, hotelId: string): void {
    this.isLoadingLive.set(true);
    this.liveDetail.set(null);
    this.preview.set(null);
    forkJoin({
      detail: this.frontdeskService.getReservation(bookingId, hotelId).pipe(catchError(() => of(null))),
      preview: this.frontdeskService.previewCheckOut(bookingId, hotelId).pipe(catchError(() => of(null))),
    }).subscribe({
      next: ({ detail, preview }) => {
        this.liveDetail.set(detail);
        this.preview.set(preview);
        this.isLoadingLive.set(false);
      },
      error: () => {
        this.isLoadingLive.set(false);
      },
    });
  }

  onApprovalTicketSubmitted(): void {
    this.isApprovalModalOpen.set(false);
    if (this.target && this.hotelId) {
      this.loadLivePreview(this.target.id, this.hotelId);
    }
  }

  onCollectPayment(): void {
    if (!this.target) return;
    this.collectPaymentRequested.emit(this.target.id);
  }

  submitCheckOut(): void {
    if (!this.target || !this.hotelId || !this.canConfirm()) return;

    const p = this.preview();
    const isDirectWaive = this.waiveFeeOrPenalty() && !this.hasApprovedWaiverTicket();
    this.isSubmitting.set(true);
    this.frontdeskService
      .checkOut(this.target.id, {
        hotelId: this.hotelId,
        frontdeskNotes: this.frontdeskNotes().trim() || null,
        allowWithOutstandingBalance: this.hasDebt() ? this.allowWithOutstanding() : false,
        outstandingBalanceReason:
          this.hasDebt() && this.allowWithOutstanding() ? this.outstandingReason().trim() : null,
        expectedFeeOrPenaltyAmount: p && p.mode !== FrontdeskCheckOutMode.Standard ? this.activeFeeOrPenalty() : null,
        expectedProjectedTotalAmount:
          p && p.mode === FrontdeskCheckOutMode.EarlyCheckOut ? this.effectiveTotalAmount() : null,
        guestConfirmedFeeOrPenalty: this.activeFeeOrPenalty() > 0 ? this.guestConfirmedFee() : true,
        waiveFeeOrPenalty: isDirectWaive,
        waiveReason: isDirectWaive ? this.waiveReason().trim() : null,
        approvalTicketId: this.hasApprovedWaiverTicket() ? p?.latestApprovalTicket?.ticketId ?? null : null,
      })
      .subscribe({
        next: updated => {
          this.isSubmitting.set(false);
          this.alertsRefresh.triggerRefresh();
          this.toastr.success(
            this.localization.instant('Frontdesk:CheckOutSuccess', updated.bookingCode)
          );
          this.checkedOut.emit(updated);
          this.closed.emit();
        },
        error: err => {
          this.isSubmitting.set(false);
          const code = err?.error?.error?.code;
          if (code === 'BookingHotel:CheckOutFeeChanged' && this.target && this.hotelId) {
            this.toastr.warning(this.localization.instant('Frontdesk:CheckOutFeeChangedReload'));
            this.loadLivePreview(this.target.id, this.hotelId);
          }
        },
      });
  }

  close(): void {
    if (this.isSubmitting()) return;
    this.closed.emit();
  }
}
