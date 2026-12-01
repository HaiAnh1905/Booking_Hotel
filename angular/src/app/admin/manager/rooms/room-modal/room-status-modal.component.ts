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
import { FormsModule, ReactiveFormsModule, FormBuilder, Validators } from '@angular/forms';
import { LocalizationPipe, LocalizationService } from '@abp/ng.core';
import { ManagerRoomService, RoomDto, RoomOperationalStatus } from '../../../services/manager/manager-room.service';
import {
  BhSearchableSelectComponent,
  SelectOption,
} from '../../../../shared/components/searchable-select/bh-searchable-select.component';
import {
  BhDateRangePickerComponent,
  DateRangeChangeEvent,
} from '../../../../shared/components/date-range-picker/bh-date-range-picker.component';

@Component({
  selector: 'bh-room-status-modal',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    ReactiveFormsModule,
    LocalizationPipe,
    BhSearchableSelectComponent,
    BhDateRangePickerComponent,
  ],
  template: `
    <div class="modal-backdrop" *ngIf="isOpen">
      <div class="modal-dialog">
        <div class="modal-content">
          <div class="modal-header">
            <h5 class="modal-title">
              <i class="fa-solid fa-wrench me-2 text-warning"></i>
              {{ 'Manager:Room:ChangeStatusTitle' | abpLocalization }} — {{ room?.roomNumber }}
            </h5>
            <button type="button" class="btn-close" (click)="close()"></button>
          </div>

          <form [formGroup]="form" (ngSubmit)="submit()">
            <div class="modal-body">
              <!-- Cảnh báo lỗi từ Backend nếu có xung đột -->
              <div *ngIf="errorMessage()" class="alert alert-danger d-flex align-items-center mb-3">
                <i class="fa-solid fa-triangle-exclamation me-2"></i>
                <span>{{ errorMessage() }}</span>
              </div>

              <!-- Trạng thái mục tiêu -->
              <div class="mb-3">
                <label class="form-label">
                  {{ 'Manager:Room:TargetOperationalStatus' | abpLocalization }}
                  <span class="text-danger">*</span>
                </label>
                <bh-searchable-select
                  formControlName="targetStatus"
                  [options]="operationalStatusOptions()"
                  [clearable]="false"
                  [searchable]="false"
                  (selectionChange)="onStatusChange()">
                </bh-searchable-select>
              </div>

              <!-- Trường lý do & thời gian nếu bảo trì hoặc ngừng kinh doanh -->
              <ng-container *ngIf="isRestrictedStatus()">
                <div class="mb-3">
                  <label class="form-label">
                    {{ 'Manager:Room:Reason' | abpLocalization }}
                    <span class="text-danger">*</span>
                  </label>
                  <div class="reason-presets-wrap mb-2">
                    <span class="presets-hint">{{ 'Manager:Room:QuickReasonHint' | abpLocalization }}</span>
                    <button
                      *ngFor="let preset of activeReasonPresets()"
                      type="button"
                      class="reason-preset-chip"
                      [class.active]="isPresetSelected(preset)"
                      (click)="toggleReasonPreset(preset)">
                      <i class="fa-solid" [ngClass]="isPresetSelected(preset) ? 'fa-check' : 'fa-plus'"></i>
                      {{ preset }}
                    </button>
                  </div>
                  <textarea
                    class="form-control"
                    rows="3"
                    formControlName="reason"
                    [placeholder]="'Manager:Room:ReasonPlaceholder' | abpLocalization">
                  </textarea>
                  <div *ngIf="form.get('reason')?.touched && form.get('reason')?.errors?.['required']" class="text-danger small mt-1">
                    {{ 'Manager:Room:ReasonRequired' | abpLocalization }}
                  </div>
                </div>

                <div class="mb-3">
                  <bh-date-range-picker
                    [startDate]="form.get('startDate')?.value ?? ''"
                    [endDate]="form.get('expectedEndDate')?.value ?? ''"
                    startLabelKey="Manager:Room:StartDate"
                    endLabelKey="Manager:Room:ExpectedEndDate"
                    [startRequired]="true"
                    [endRequired]="true"
                    [allowSameDay]="true"
                    [disablePast]="true"
                    [showQuickPresets]="true"
                    (rangeChange)="onDateRangeChange($event)">
                  </bh-date-range-picker>
                </div>
              </ng-container>
            </div>

            <div class="modal-footer">
              <button type="button" class="btn btn-outline-secondary" (click)="close()" [disabled]="isSubmitting()">
                {{ 'Common:Cancel' | abpLocalization }}
              </button>
              <button type="submit" class="btn btn-primary" [disabled]="form.invalid || isSubmitting()">
                <i *ngIf="isSubmitting()" class="fa-solid fa-spinner fa-spin me-1"></i>
                {{ 'Common:Save' | abpLocalization }}
              </button>
            </div>
          </form>
        </div>
      </div>
    </div>
  `,
  styles: [`
    .modal-backdrop {
      position: fixed;
      top: 0; left: 0; right: 0; bottom: 0;
      background: rgba(15, 23, 42, 0.6);
      display: flex;
      align-items: center;
      justify-content: center;
      z-index: 1050;
    }
    .modal-dialog {
      width: 100%;
      max-width: 520px;
      margin: 20px;
    }
    .modal-content {
      background: #ffffff;
      border-radius: 12px;
      box-shadow: 0 20px 25px -5px rgba(0, 0, 0, 0.1);
      overflow: visible;
      border: 1px solid #e2e8f0;
    }
    .modal-header {
      padding: 16px 20px;
      border-bottom: 1px solid #f1f5f9;
      border-radius: 12px 12px 0 0;
      display: flex;
      justify-content: space-between;
      align-items: center;
    }
    .modal-body {
      padding: 20px;
    }
    .modal-footer {
      padding: 14px 20px;
      border-top: 1px solid #f1f5f9;
      border-radius: 0 0 12px 12px;
      display: flex;
      justify-content: flex-end;
      gap: 10px;
      background: #f8fafc;
    }
    .reason-presets-wrap {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: 6px;
    }
    .presets-hint {
      font-size: 0.76rem;
      font-weight: 600;
      color: #64748b;
      margin-right: 2px;
    }
    .reason-preset-chip {
      display: inline-flex;
      align-items: center;
      gap: 5px;
      padding: 4px 10px;
      border-radius: 999px;
      border: 1px solid #cbd5e1;
      background: #f8fafc;
      color: #334155;
      font-size: 0.78rem;
      font-weight: 500;
      cursor: pointer;
      transition: all 0.14s ease;

      i {
        font-size: 0.68rem;
        color: #64748b;
      }

      &:hover {
        border-color: #38bdf8;
        background: #f0f9ff;
        color: #0369a1;
        i { color: #0284c7; }
      }

      &.active {
        border-color: #0284c7;
        background: #e0f2fe;
        color: #0369a1;
        font-weight: 600;
        i { color: #0284c7; }
      }
    }
  `],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RoomStatusModalComponent implements OnChanges {
  private fb = inject(FormBuilder);
  private roomService = inject(ManagerRoomService);
  private localization = inject(LocalizationService);

  readonly RoomOperationalStatus = RoomOperationalStatus;

  readonly operationalStatusOptions = computed<SelectOption[]>(() => [
    {
      value: RoomOperationalStatus.Available,
      label: this.localization.instant('Manager:Room:Status_Available'),
      icon: 'fa-solid fa-circle-check text-success',
    },
    {
      value: RoomOperationalStatus.Maintenance,
      label: this.localization.instant('Manager:Room:Status_Maintenance'),
      icon: 'fa-solid fa-wrench text-warning',
    },
    {
      value: RoomOperationalStatus.OutOfService,
      label: this.localization.instant('Manager:Room:Status_OutOfService'),
      icon: 'fa-solid fa-ban text-danger',
    },
  ]);

  @Input() isOpen = false;
  @Input() room: RoomDto | null = null;
  @Input() hotelId = '';

  @Output() closed = new EventEmitter<void>();
  @Output() statusChanged = new EventEmitter<RoomDto>();

  readonly isSubmitting = signal<boolean>(false);
  readonly errorMessage = signal<string | null>(null);
  readonly selectedTargetStatus = signal<RoomOperationalStatus>(RoomOperationalStatus.Available);

  private readonly maintenancePresetKeys = [
    'Manager:Room:ReasonPreset:PeriodicMaintenance',
    'Manager:Room:ReasonPreset:RoomUpgrade',
    'Manager:Room:ReasonPreset:AirConditionerRepair',
    'Manager:Room:ReasonPreset:PlumbingElectrical',
    'Manager:Room:ReasonPreset:DeepCleaning',
    'Manager:Room:ReasonPreset:FurniturePainting',
  ];

  private readonly outOfServicePresetKeys = [
    'Manager:Room:ReasonPreset:MajorRenovation',
    'Manager:Room:ReasonPreset:SevereIncident',
    'Manager:Room:ReasonPreset:RoomUpgrade',
    'Manager:Room:ReasonPreset:InspectionHold',
    'Manager:Room:ReasonPreset:InternalUse',
  ];

  readonly activeReasonPresets = computed<string[]>(() => {
    const keys =
      this.selectedTargetStatus() === RoomOperationalStatus.OutOfService
        ? this.outOfServicePresetKeys
        : this.maintenancePresetKeys;
    return keys.map(k => this.localization.instant(k));
  });

  form = this.fb.group({
    targetStatus: [RoomOperationalStatus.Available, [Validators.required]],
    reason: [''],
    startDate: [this.getLocalIsoDate(0)],
    expectedEndDate: [this.getLocalIsoDate(2)],
  });

  ngOnChanges(changes: SimpleChanges): void {
    if ((changes['isOpen'] || changes['room']) && this.isOpen) {
      this.errorMessage.set(null);
      const initialStatus = this.room?.operationalStatus ?? RoomOperationalStatus.Available;
      this.form.patchValue({
        targetStatus: initialStatus,
        reason: this.room?.maintenanceReason || '',
        startDate: this.getLocalIsoDate(0),
        expectedEndDate: this.getLocalIsoDate(2),
      });
      this.onStatusChange();
    }
  }

  private getLocalIsoDate(offsetDays: number): string {
    const now = new Date();
    const d = new Date(now.getFullYear(), now.getMonth(), now.getDate() + offsetDays);
    return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
  }

  onDateRangeChange(range: DateRangeChangeEvent): void {
    this.form.patchValue({
      startDate: range.startDate,
      expectedEndDate: range.endDate,
    });
    this.form.get('startDate')?.markAsTouched();
    this.form.get('expectedEndDate')?.markAsTouched();
    this.errorMessage.set(null);
  }

  isPresetSelected(preset: string): boolean {
    const raw = (this.form.get('reason')?.value || '').trim();
    if (!raw) return false;
    return raw
      .split(',')
      .map(s => s.trim().toLowerCase())
      .includes(preset.trim().toLowerCase());
  }

  toggleReasonPreset(preset: string): void {
    const ctrl = this.form.get('reason');
    if (!ctrl) return;
    const raw = (ctrl.value || '').trim();
    const parts = raw
      ? raw
          .split(',')
          .map(s => s.trim())
          .filter(Boolean)
      : [];
    const idx = parts.findIndex(p => p.toLowerCase() === preset.trim().toLowerCase());
    if (idx >= 0) {
      parts.splice(idx, 1);
    } else {
      parts.push(preset);
    }
    ctrl.setValue(parts.join(', '));
    ctrl.markAsTouched();
    ctrl.updateValueAndValidity();
  }

  isRestrictedStatus(): boolean {
    const status = Number(this.form.get('targetStatus')?.value);
    return status === RoomOperationalStatus.Maintenance || status === RoomOperationalStatus.OutOfService;
  }

  onStatusChange(): void {
    const status = Number(this.form.get('targetStatus')?.value) as RoomOperationalStatus;
    this.selectedTargetStatus.set(status);
    if (this.isRestrictedStatus()) {
      this.form.get('reason')?.setValidators([Validators.required]);
      this.form.get('startDate')?.setValidators([Validators.required]);
      this.form.get('expectedEndDate')?.setValidators([Validators.required]);
    } else {
      this.form.get('reason')?.clearValidators();
      this.form.get('startDate')?.clearValidators();
      this.form.get('expectedEndDate')?.clearValidators();
    }
    this.form.get('reason')?.updateValueAndValidity();
    this.form.get('startDate')?.updateValueAndValidity();
    this.form.get('expectedEndDate')?.updateValueAndValidity();
  }

  submit(): void {
    if (this.form.invalid || !this.room || !this.hotelId) return;

    const val = this.form.value;
    const targetStatus = Number(val.targetStatus);

    if (this.isRestrictedStatus() && val.startDate && val.expectedEndDate && val.expectedEndDate < val.startDate) {
      this.errorMessage.set(this.localization.instant('DateRangePicker:InvalidRangeError'));
      return;
    }

    this.isSubmitting.set(true);
    this.errorMessage.set(null);

    this.roomService.changeOperationalStatus(this.room.id, {
      hotelId: this.hotelId,
      targetStatus: targetStatus,
      reason: val.reason || undefined,
      startDate: val.startDate || undefined,
      expectedEndDate: val.expectedEndDate || undefined,
    }).subscribe({
      next: updated => {
        this.isSubmitting.set(false);
        this.statusChanged.emit(updated);
        this.close();
      },
      error: err => {
        this.isSubmitting.set(false);
        const msg = err.error?.error?.message || err.message || 'Error changing status';
        this.errorMessage.set(msg);
      },
    });
  }

  close(): void {
    this.errorMessage.set(null);
    this.closed.emit();
  }
}
