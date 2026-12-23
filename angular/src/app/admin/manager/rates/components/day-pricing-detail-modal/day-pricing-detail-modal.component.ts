import {
  ChangeDetectionStrategy,
  Component,
  EventEmitter,
  Input,
  OnChanges,
  Output,
  SimpleChanges,
  inject,
  signal,
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormBuilder, FormsModule, ReactiveFormsModule } from '@angular/forms';
import { LocalizationPipe, LocalizationService } from '@abp/ng.core';
import { BhModalComponent } from '../../../../../shared/components/modal/bh-modal.component';
import { BhModalConfig } from '../../../../../shared/models/ui-models';
import { BhToastrService } from '../../../../../shared/components/toastr/bh-toastr.service';
import {
  BhSearchableSelectComponent,
  SelectOption,
} from '../../../../../shared/components/searchable-select/bh-searchable-select.component';
import {
  DailyPricingCellDto,
  ManagerRateService,
  PriceAdjustmentType,
  RoomRatePlanItemDto,
} from '../../../../services/manager/manager-rate.service';

import { BhDatePipe } from '../../../../../shared/pipes/bh-date.pipe';
@Component({
  selector: 'bh-day-pricing-detail-modal',
  standalone: true,
  imports: [ BhDatePipe, 
    CommonModule,
    FormsModule,
    ReactiveFormsModule,
    LocalizationPipe,
    BhModalComponent,
    BhSearchableSelectComponent,
  ],
  templateUrl: './day-pricing-detail-modal.component.html',
  styleUrls: ['./day-pricing-detail-modal.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DayPricingDetailModalComponent implements OnChanges {
  private readonly fb = inject(FormBuilder);
  private readonly rateService = inject(ManagerRateService);
  private readonly toastr = inject(BhToastrService);
  private readonly localization = inject(LocalizationService);

  get adjustmentModeOptions(): SelectOption[] {
    return [
      {
        value: PriceAdjustmentType.FixedPrice,
        label: this.localization.instant('Manager:Rates:ModeFixedPrice'),
        icon: 'fa-solid fa-tag',
      },
      {
        value: PriceAdjustmentType.Percentage,
        label: this.localization.instant('Manager:Rates:ModePercentage'),
        icon: 'fa-solid fa-percent',
      },
      {
        value: PriceAdjustmentType.RestrictionsOnly,
        label: this.localization.instant('Manager:Rates:ModeRestrictionsOnly'),
        icon: 'fa-solid fa-ban',
      },
    ];
  }

  get ratePlanOptions(): SelectOption[] {
    const activeText = this.localization.instant('Manager:Rates:StatusActiveShort');
    const inactiveText = this.localization.instant('Manager:Rates:StatusInactiveShort');
    return (this.ratePlans || []).map(p => ({
      value: p.ratePlanId,
      label: p.name,
      sublabel: `${p.code} • ${p.isActive ? activeText : inactiveText}`,
      icon: p.isActive ? 'fa-solid fa-tags text-success' : 'fa-solid fa-tags text-secondary',
    }));
  }

  @Input() isOpen = false;
  @Input() hotelId = '';
  @Input() roomTypeId = '';
  @Input() ratePlanId = '';
  @Input() ratePlanName = '';
  @Input() ratePlans: RoomRatePlanItemDto[] = [];
  @Input() dayCell: DailyPricingCellDto | null = null;

  @Output() closed = new EventEmitter<void>();
  @Output() saved = new EventEmitter<void>();
  @Output() ratePlanChange = new EventEmitter<string>();

  readonly PriceAdjustmentType = PriceAdjustmentType;
  readonly isSaving = signal(false);
  readonly isLoadingPlan = signal(false);
  readonly errorKey = signal<string | null>(null);
  readonly activeRatePlanId = signal<string>('');
  readonly activeDayCell = signal<DailyPricingCellDto | null>(null);

  readonly form = this.fb.group({
    adjustmentType: [PriceAdjustmentType.FixedPrice],
    adjustmentValue: [0 as number | null],
    isClosedToArrival: [false],
    isClosedToDeparture: [false],
  });

  get currentRatePlanName(): string {
    const id = this.activeRatePlanId();
    const matched = this.ratePlans.find(p => p.ratePlanId === id);
    return matched?.name || this.ratePlanName;
  }

  get canEdit(): boolean {
    const cell = this.activeDayCell();
    return !!cell && !cell.isPastDate && cell.isOpenForSale && !this.isLoadingPlan();
  }

  get modalConfig(): BhModalConfig {
    return {
      titleKey: 'Manager:Rates:DayDetailTitle',
      confirmTextKey: this.canEdit ? 'Common:Save' : 'Common:Close',
      cancelTextKey: 'Common:Cancel',
      hideCancelButton: !this.canEdit,
      iconClass: 'fa-solid fa-calendar-day',
      size: 'md',
      confirmVariant: 'primary',
    };
  }

  ngOnChanges(changes: SimpleChanges): void {
    if ((changes['isOpen'] || changes['dayCell']) && this.isOpen && this.dayCell) {
      this.errorKey.set(null);
      this.isLoadingPlan.set(false);
      this.activeRatePlanId.set(this.ratePlanId);
      this.applyDayCell(this.dayCell);
    }
  }

  onSwitchRatePlan(newRatePlanId: string): void {
    const currentCell = this.activeDayCell();
    if (!newRatePlanId || newRatePlanId === this.activeRatePlanId() || !currentCell) {
      return;
    }

    this.activeRatePlanId.set(newRatePlanId);
    this.errorKey.set(null);
    this.isLoadingPlan.set(true);
    this.ratePlanChange.emit(newRatePlanId);

    const dateStr = currentCell.applicableDate.substring(0, 10);
    const [yearStr, monthStr] = dateStr.split('-');
    const year = Number(yearStr);
    const month = Number(monthStr);

    this.rateService
      .getMonthlyCalendar(this.hotelId, this.roomTypeId, newRatePlanId, year, month)
      .subscribe({
        next: cal => {
          const matchedDay =
            cal.days?.find(d => d.applicableDate.substring(0, 10) === dateStr) ?? null;
          if (matchedDay) {
            this.applyDayCell(matchedDay);
          }
          this.isLoadingPlan.set(false);
        },
        error: err => {
          this.isLoadingPlan.set(false);
          const code = err?.error?.error?.code;
          this.errorKey.set(code || 'Manager:Rates:ErrorSaveFailed');
        },
      });
  }

  private applyDayCell(cell: DailyPricingCellDto): void {
    this.activeDayCell.set(cell);
    const defaultType = cell.adjustmentType ?? PriceAdjustmentType.FixedPrice;
    const defaultValue =
      defaultType === PriceAdjustmentType.RestrictionsOnly
        ? null
        : (cell.adjustmentValue ?? cell.effectivePrice);

    this.form.reset({
      adjustmentType: defaultType,
      adjustmentValue: defaultValue,
      isClosedToArrival: cell.isClosedToArrival,
      isClosedToDeparture: cell.isClosedToDeparture,
    });
  }

  onCancel(): void {
    this.closed.emit();
  }

  onConfirm(): void {
    const cell = this.activeDayCell();
    if (!this.canEdit || !cell) {
      this.closed.emit();
      return;
    }

    const mode = Number(this.form.value.adjustmentType) as PriceAdjustmentType;
    const rawVal = this.form.value.adjustmentValue;
    const numericVal =
      rawVal !== null && rawVal !== undefined && String(rawVal) !== '' ? Number(rawVal) : null;

    if (mode === PriceAdjustmentType.FixedPrice) {
      if (numericVal === null || !Number.isFinite(numericVal) || numericVal <= 0) {
        this.errorKey.set('Manager:Rates:ValidationPositivePrice');
        return;
      }
    } else if (mode === PriceAdjustmentType.Percentage) {
      if (numericVal === null || !Number.isFinite(numericVal) || numericVal <= -100) {
        this.errorKey.set('Manager:Rates:ValidationPercentResult');
        return;
      }
    }

    this.isSaving.set(true);
    this.errorKey.set(null);

    this.rateService
      .quickEditDailyPricing({
        hotelId: this.hotelId,
        roomTypeId: this.roomTypeId,
        ratePlanId: this.activeRatePlanId() || this.ratePlanId,
        applicableDate: cell.applicableDate.substring(0, 10),
        adjustmentType: mode,
        adjustmentValue: mode === PriceAdjustmentType.RestrictionsOnly ? null : numericVal,
        isClosedToArrival: !!this.form.value.isClosedToArrival,
        isClosedToDeparture: !!this.form.value.isClosedToDeparture,
        clearOverride: false,
      })
      .subscribe({
        next: () => {
          this.isSaving.set(false);
          this.toastr.success('Manager:Rates:QuickEditSaveSuccess');
          this.saved.emit();
        },
        error: err => {
          this.isSaving.set(false);
          const code = err?.error?.error?.code;
          this.errorKey.set(code || 'Manager:Rates:ErrorSaveFailed');
          this.toastr.error(code || 'Manager:Rates:ErrorSaveFailed');
        },
      });
  }

  onClearOverride(): void {
    const cell = this.activeDayCell();
    if (!this.canEdit || !cell) return;
    this.isSaving.set(true);
    this.errorKey.set(null);

    this.rateService
      .quickEditDailyPricing({
        hotelId: this.hotelId,
        roomTypeId: this.roomTypeId,
        ratePlanId: this.activeRatePlanId() || this.ratePlanId,
        applicableDate: cell.applicableDate.substring(0, 10),
        adjustmentType: PriceAdjustmentType.RestrictionsOnly,
        adjustmentValue: null,
        isClosedToArrival: false,
        isClosedToDeparture: false,
        clearOverride: true,
      })
      .subscribe({
        next: () => {
          this.isSaving.set(false);
          this.toastr.success('Manager:Rates:ClearOverrideSuccess');
          this.saved.emit();
        },
        error: err => {
          this.isSaving.set(false);
          const code = err?.error?.error?.code;
          this.errorKey.set(code || 'Manager:Rates:ErrorSaveFailed');
          this.toastr.error(code || 'Manager:Rates:ErrorSaveFailed');
        },
      });
  }
}
