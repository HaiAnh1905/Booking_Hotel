import { ChangeDetectionStrategy, Component, EventEmitter, Input, OnChanges, Output, SimpleChanges, computed, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { LocalizationPipe, LocalizationService } from '@abp/ng.core';
import {
  ApprovalTicketType,
  OperationalApprovalService,
} from '../../services/operational-approval.service';
import { BhToastrService } from '../../../shared/components/toastr/bh-toastr.service';
import { BhModalComponent } from '../../../shared/components/modal/bh-modal.component';
import {
  BhSearchableSelectComponent,
  SelectOption,
} from '../../../shared/components/searchable-select/bh-searchable-select.component';

@Component({
  selector: 'bh-frontdesk-approval-modal',
  standalone: true,
  imports: [CommonModule, FormsModule, LocalizationPipe, BhModalComponent, BhSearchableSelectComponent],
  templateUrl: './frontdesk-approval-modal.component.html',
  styleUrls: ['./frontdesk-approval-modal.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FrontdeskApprovalModalComponent implements OnChanges {
  @Input() isOpen = false;
  @Input() hotelId = '';
  @Input() roomNumber = '';
  @Input() bookingId?: string | null;
  @Input() presetTicketType?: ApprovalTicketType;
  @Input() presetAmount?: number | null;
  @Input() lockTicketType = false;
  @Output() close = new EventEmitter<void>();
  @Output() submitted = new EventEmitter<void>();

  private approvalService = inject(OperationalApprovalService);
  private toastr = inject(BhToastrService);
  private localization = inject(LocalizationService);

  readonly ticketType = signal<ApprovalTicketType>(ApprovalTicketType.DiscountOverride);
  readonly amount = signal<number | null>(null);
  readonly discountPercent = signal<number | null>(10);
  readonly reason = signal<string>('');
  readonly isSubmitting = signal<boolean>(false);

  readonly ticketTypes = [
    { value: ApprovalTicketType.DiscountOverride, labelKey: 'ApprovalTicketType:DiscountOverride' },
    { value: ApprovalTicketType.PenaltyWaiver, labelKey: 'ApprovalTicketType:PenaltyWaiver' },
    { value: ApprovalTicketType.EarlyCheckIn, labelKey: 'ApprovalTicketType:EarlyCheckIn' },
    { value: ApprovalTicketType.LateCheckOut, labelKey: 'ApprovalTicketType:LateCheckOut' },
    { value: ApprovalTicketType.EarlyCheckOut, labelKey: 'ApprovalTicketType:EarlyCheckOut' },
    { value: ApprovalTicketType.RoomUpgrade, labelKey: 'ApprovalTicketType:RoomUpgrade' },
  ];

  readonly ticketTypeOptions = computed<SelectOption[]>(() =>
    this.ticketTypes.map(t => ({
      value: t.value,
      label: this.localization.instant(t.labelKey),
    }))
  );

  ngOnChanges(changes: SimpleChanges): void {
    if ((changes['isOpen'] && this.isOpen) || changes['presetTicketType'] || changes['presetAmount']) {
      if (this.presetTicketType !== undefined) {
        this.ticketType.set(this.presetTicketType);
      }
      if (this.presetAmount !== undefined) {
        this.amount.set(this.presetAmount);
      }
    }
  }

  onSubmit(): void {
    if (!this.reason().trim() || this.reason().trim().length < 5) {
      this.toastr.warning(this.localization.instant('BookingHotel:ApprovalTicketReasonRequired'));
      return;
    }

    this.isSubmitting.set(true);

    this.approvalService
      .create({
        hotelId: this.hotelId,
        bookingId: this.bookingId || undefined,
        ticketType: Number(this.ticketType()),
        roomNumber: this.roomNumber || undefined,
        amount: this.amount() ?? undefined,
        discountPercent:
          this.ticketType() === ApprovalTicketType.DiscountOverride
            ? this.discountPercent() || undefined
            : undefined,
        reason: this.reason().trim(),
      })
      .subscribe({
        next: () => {
          this.isSubmitting.set(false);
          this.toastr.success(this.localization.instant('Approvals:CreateSuccess'));
          this.submitted.emit();
          this.onCancel();
        },
        error: (err) => {
          this.isSubmitting.set(false);
          this.toastr.error(err?.error?.error?.message || this.localization.instant('Common:NoData'));
        },
      });
  }

  onCancel(): void {
    this.reason.set('');
    this.amount.set(this.presetAmount ?? null);
    this.discountPercent.set(10);
    this.close.emit();
  }
}
