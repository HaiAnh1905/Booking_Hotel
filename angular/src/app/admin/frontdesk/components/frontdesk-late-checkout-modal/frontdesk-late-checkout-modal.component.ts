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
import { LocalizationPipe, LocalizationService } from '@abp/ng.core';
import { BhLoadingSpinnerComponent } from '../../../../shared/components/loading-spinner/bh-loading-spinner.component';
import { BhToastrService } from '../../../../shared/components/toastr/bh-toastr.service';
import {
  BhSearchableSelectComponent,
  SelectOption,
} from '../../../../shared/components/searchable-select/bh-searchable-select.component';
import {
  FrontdeskLateCheckOutPreviewDto,
  FrontdeskReservationDetailDto,
  FrontdeskService,
  LateCheckOutRoomConflictDto,
} from '../../../services/frontdesk/frontdesk.service';
import { ApprovalTicketStatus, ApprovalTicketType } from '../../../services/operational-approval.service';
import { FrontdeskApprovalModalComponent } from '../frontdesk-approval-modal.component';
import { FrontdeskAlertsRefreshService } from '../../services/frontdesk-alerts-refresh.service';

@Component({
  selector: 'bh-frontdesk-late-checkout-modal',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    LocalizationPipe,
    BhLoadingSpinnerComponent,
    BhSearchableSelectComponent,
    FrontdeskApprovalModalComponent,
  ],
  templateUrl: './frontdesk-late-checkout-modal.component.html',
  styleUrls: ['./frontdesk-late-checkout-modal.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FrontdeskLateCheckoutModalComponent implements OnChanges {
  private readonly frontdeskService = inject(FrontdeskService);
  private readonly toastr = inject(BhToastrService);
  private readonly localization = inject(LocalizationService);
  private readonly alertsRefresh = inject(FrontdeskAlertsRefreshService);

  @Input() isOpen = false;
  @Input() hotelId: string | null = null;
  @Input() bookingId: string | null = null;
  @Input() bookingCode = '';
  @Input() guestFullName = '';
  @Input() roomNumbers = '';

  @Output() closed = new EventEmitter<void>();
  @Output() updated = new EventEmitter<FrontdeskReservationDetailDto>();

  readonly TicketStatus = ApprovalTicketStatus;
  readonly LateCheckOutTicketType = ApprovalTicketType.LateCheckOut;
  readonly Math = Math;

  readonly isLoading = signal<boolean>(false);
  readonly isSubmitting = signal<boolean>(false);
  readonly isReassigningKey = signal<string | null>(null);
  readonly requestedTime = signal<string>('15:00');
  readonly preview = signal<FrontdeskLateCheckOutPreviewDto | null>(null);

  readonly guestConfirmedFee = signal<boolean>(false);
  readonly waiveFee = signal<boolean>(false);
  readonly waiveReason = signal<string>('');
  readonly isApprovalModalOpen = signal<boolean>(false);

  // Selected replacement room ID per conflict key (`roomId::nextBookingId`)
  readonly selectedReplacementMap = signal<Record<string, string>>({});

  readonly timeOptions = computed<SelectOption[]>(() => {
    const p = this.preview();
    const startMin = this.parseHmToMinutes(p?.standardCheckOutTime ?? '12:00') + 30;
    const endMin = this.parseHmToMinutes(p?.latestAllowedCheckOutTime ?? '21:00');
    const opts: SelectOption[] = [];
    for (let m = startMin; m <= endMin; m += 30) {
      const hm = this.formatMinutesToHm(m);
      opts.push({ value: hm, label: hm });
    }
    return opts.length > 0 ? opts : [{ value: '15:00', label: '15:00' }];
  });

  readonly hasApprovedWaiverTicket = computed<boolean>(
    () => this.preview()?.latestApprovalTicket?.status === ApprovalTicketStatus.Approved
  );

  readonly effectiveDeltaFee = computed<number>(() => {
    const p = this.preview();
    if (!p) return 0;
    if (this.waiveFee() || this.hasApprovedWaiverTicket()) return 0;
    return p.calculatedDeltaFee;
  });

  readonly canApprove = computed<boolean>(() => {
    const p = this.preview();
    if (!p || !p.canApprove || this.isLoading() || this.isSubmitting()) return false;
    if (this.waiveFee() && !this.hasApprovedWaiverTicket() && this.waiveReason().trim().length < 5) {
      return false;
    }
    if (this.effectiveDeltaFee() > 0 && !this.guestConfirmedFee()) return false;
    return true;
  });

  ngOnChanges(changes: SimpleChanges): void {
    if ((changes['isOpen'] || changes['bookingId']) && this.isOpen && this.bookingId && this.hotelId) {
      this.requestedTime.set('15:00');
      this.guestConfirmedFee.set(false);
      this.waiveFee.set(false);
      this.waiveReason.set('');
      this.selectedReplacementMap.set({});
      this.loadPreview();
    }
  }

  onTimeChanged(value: string): void {
    if (!value) return;
    this.requestedTime.set(value);
    this.guestConfirmedFee.set(false);
    this.loadPreview();
  }

  loadPreview(): void {
    if (!this.bookingId || !this.hotelId) return;
    this.isLoading.set(true);
    this.frontdeskService
      .previewLateCheckOut(this.bookingId, this.hotelId, this.requestedTime())
      .subscribe({
        next: res => {
          this.preview.set(res);
          this.isLoading.set(false);
        },
        error: () => {
          this.isLoading.set(false);
        },
      });
  }

  conflictKey(c: LateCheckOutRoomConflictDto): string {
    return `${c.roomId}::${c.nextBookingId ?? 'closure'}`;
  }

  replacementOptions(c: LateCheckOutRoomConflictDto): SelectOption[] {
    return c.replacementRooms.map(r => ({
      value: r.roomId,
      label: `${r.roomNumber} (T${r.floor} · ${r.housekeepingStatus})`,
    }));
  }

  setReplacementRoom(c: LateCheckOutRoomConflictDto, roomId: string): void {
    const key = this.conflictKey(c);
    this.selectedReplacementMap.update(map => ({ ...map, [key]: roomId }));
  }

  reassignNextBooking(c: LateCheckOutRoomConflictDto): void {
    if (!this.hotelId || !c.nextBookingId) return;
    const key = this.conflictKey(c);
    const toRoomId = this.selectedReplacementMap()[key];
    if (!toRoomId) return;

    this.isReassigningKey.set(key);
    this.frontdeskService
      .reassignRoom(c.nextBookingId, {
        hotelId: this.hotelId,
        fromRoomId: c.roomId,
        toRoomId,
        reason: `Reassigned to accommodate late check-out for ${this.bookingCode}`,
      })
      .subscribe({
        next: () => {
          this.isReassigningKey.set(null);
          this.toastr.success(
            this.localization.instant('Frontdesk:LateCheckOutReassignSuccess', c.nextBookingCode || '')
          );
          this.loadPreview();
        },
        error: () => {
          this.isReassigningKey.set(null);
        },
      });
  }

  approveLateCheckOut(): void {
    if (!this.bookingId || !this.hotelId || !this.canApprove()) return;
    const isDirectWaive = this.waiveFee() && !this.hasApprovedWaiverTicket();
    this.isSubmitting.set(true);
    this.frontdeskService
      .approveLateCheckOut(this.bookingId, this.hotelId, {
        requestedCheckOutTime: this.requestedTime(),
        expectedDeltaFee: this.effectiveDeltaFee(),
        guestConfirmedFee: this.effectiveDeltaFee() > 0 ? this.guestConfirmedFee() : true,
        waiveFee: isDirectWaive,
        waiveReason: isDirectWaive ? this.waiveReason().trim() : null,
      })
      .subscribe({
        next: detail => {
          this.isSubmitting.set(false);
          this.alertsRefresh.triggerRefresh();
          this.toastr.success(
            this.localization.instant('Frontdesk:LateCheckOutApproveSuccess', this.requestedTime())
          );
          this.updated.emit(detail);
          this.closed.emit();
        },
        error: err => {
          this.isSubmitting.set(false);
          if (err?.error?.error?.code === 'BookingHotel:CheckOutFeeChanged') {
            this.toastr.warning(this.localization.instant('Frontdesk:CheckOutFeeChangedReload'));
            this.loadPreview();
          }
        },
      });
  }

  cancelExistingLateCheckOut(): void {
    if (!this.bookingId || !this.hotelId || this.isSubmitting()) return;
    this.isSubmitting.set(true);
    this.frontdeskService.cancelLateCheckOut(this.bookingId, this.hotelId).subscribe({
      next: detail => {
        this.isSubmitting.set(false);
        this.alertsRefresh.triggerRefresh();
        this.toastr.success(this.localization.instant('Frontdesk:LateCheckOutCancelSuccess'));
        this.updated.emit(detail);
        this.closed.emit();
      },
      error: () => {
        this.isSubmitting.set(false);
      },
    });
  }

  onApprovalTicketSubmitted(): void {
    this.isApprovalModalOpen.set(false);
    this.loadPreview();
  }

  close(): void {
    if (this.isSubmitting()) return;
    this.closed.emit();
  }

  private parseHmToMinutes(hm: string): number {
    const [h, m] = (hm || '12:00').split(':').map(Number);
    return (isNaN(h) ? 12 : h) * 60 + (isNaN(m) ? 0 : m);
  }

  private formatMinutesToHm(total: number): string {
    const h = Math.floor(total / 60);
    const m = total % 60;
    return `${String(h).padStart(2, '0')}:${String(m).padStart(2, '0')}`;
  }
}
