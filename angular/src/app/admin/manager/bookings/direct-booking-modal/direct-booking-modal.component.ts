import { ChangeDetectionStrategy, Component, EventEmitter, Input, Output, OnChanges, SimpleChanges, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule, ReactiveFormsModule, FormBuilder, Validators } from '@angular/forms';
import { LocalizationPipe } from '@abp/ng.core';
import { ManagerBookingService, CreateDirectBookingDto, DirectBookingAvailabilityDto, ManagerBookingDto } from '../../../services/manager/manager-booking.service';
import { RoomTypeDto } from '../../../services/manager/manager-room.service';
import {
  BhSearchableSelectComponent,
  SelectOption,
} from '../../../../shared/components/searchable-select/bh-searchable-select.component';
import { BhDateInputComponent } from '../../../../shared/components/date-input/bh-date-input.component';

@Component({
  selector: 'bh-direct-booking-modal',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    ReactiveFormsModule,
    LocalizationPipe,
    BhSearchableSelectComponent,
    BhDateInputComponent,
  ],
  template: `
    <div class="modal-backdrop" *ngIf="isOpen">
      <div class="modal-dialog">
        <div class="modal-content">
          <div class="modal-header">
            <h5 class="modal-title">
              <i class="fa-solid fa-plus-circle me-2 text-primary"></i>
              {{ 'Manager:Booking:CreateDirectTitle' | abpLocalization }}
            </h5>
            <button type="button" class="btn-close" (click)="close()"></button>
          </div>

          <form [formGroup]="form" (ngSubmit)="submit()">
            <div class="modal-body">
              <div *ngIf="errorMessage()" class="alert alert-danger mb-3">
                {{ errorMessage() }}
              </div>

              <!-- Thông tin khách / doanh nghiệp -->
              <div class="row g-2 mb-3">
                <div class="col-md-6">
                  <label class="form-label">
                    {{ 'Manager:Guest:Name' | abpLocalization }}
                    <span class="text-danger">*</span>
                  </label>
                  <input type="text" class="form-control" formControlName="guestFullName" placeholder="Họ và tên khách / Đại diện đoàn" />
                </div>
                <div class="col-md-6">
                  <label class="form-label">
                    {{ 'Manager:Guest:Phone' | abpLocalization }}
                    <span class="text-danger">*</span>
                  </label>
                  <input type="text" class="form-control" formControlName="guestPhone" placeholder="Số điện thoại liên hệ" />
                </div>
                <div class="col-md-6">
                  <label class="form-label">{{ 'Manager:Guest:Email' | abpLocalization }}</label>
                  <input type="email" class="form-control" formControlName="guestEmail" placeholder="Email nhận hóa đơn/xác nhận" />
                </div>
                <div class="col-md-6">
                  <label class="form-label">{{ 'Manager:Guest:CCCD' | abpLocalization }} / Passport</label>
                  <input type="text" class="form-control" formControlName="guestIdentityNumber" placeholder="Số giấy tờ tùy thân" />
                </div>
              </div>

              <!-- Chi tiết phòng & Lịch lưu trú -->
              <div class="row g-2 mb-3">
                <div class="col-md-9">
                  <label class="form-label">
                    {{ 'Manager:Room:Type' | abpLocalization }}
                    <span class="text-danger">*</span>
                  </label>
                  <bh-searchable-select
                    formControlName="roomTypeId"
                    [options]="roomTypeOptions"
                    [placeholder]="roomTypes.length === 0 ? ('Manager:Room:NoRoomTypesAvailable' | abpLocalization) : ('Manager:Room:SelectRoomType' | abpLocalization)"
                    [emptyText]="'Manager:Room:NoRoomTypesAvailable' | abpLocalization"
                    [clearable]="false"
                    [searchable]="roomTypes.length > 5"
                    (selectionChange)="onRoomTypeSelect()"
                  ></bh-searchable-select>
                </div>
                <div class="col-md-3">
                  <label class="form-label">
                    {{ 'Manager:Booking:NumberOfRooms' | abpLocalization }}
                    <span class="text-danger">*</span>
                  </label>
                  <input
                    type="number"
                    class="form-control"
                    formControlName="numberOfRooms"
                    min="1"
                    [max]="maxSelectableRooms"
                    [class.is-invalid]="isRoomCountExceedingAvailability"
                  />
                </div>
                <div class="col-12" *ngIf="availability() || isCheckingAvailability()">
                  <div class="availability-status-bar" [class.is-sold-out]="isSoldOut || isRoomCountExceedingAvailability">
                    <ng-container *ngIf="isCheckingAvailability(); else availabilityResult">
                      <i class="fa-solid fa-spinner fa-spin me-1"></i>
                      <span>{{ 'Common:Loading' | abpLocalization }}</span>
                    </ng-container>
                    <ng-template #availabilityResult>
                      <ng-container *ngIf="availability() as avail">
                        <i
                          class="fa-solid me-1"
                          [ngClass]="avail.availableRooms > 0 && !isRoomCountExceedingAvailability ? 'fa-circle-check text-success' : 'fa-triangle-exclamation text-danger'"
                        ></i>
                        <span *ngIf="avail.availableRooms > 0 && !isRoomCountExceedingAvailability">
                          {{ 'Manager:Booking:AvailableRoomsCount' | abpLocalization: (avail.availableRooms + '') : (avail.totalActiveRooms + '') }}
                        </span>
                        <span *ngIf="avail.availableRooms === 0">
                          {{ 'Manager:Booking:NoRoomsAvailable' | abpLocalization: (avail.totalActiveRooms + '') }}
                        </span>
                        <span *ngIf="avail.availableRooms > 0 && isRoomCountExceedingAvailability">
                          {{ 'Manager:Booking:InsufficientRoomsAvailable' | abpLocalization: (avail.availableRooms + '') : (avail.totalActiveRooms + '') }}
                        </span>
                      </ng-container>
                    </ng-template>
                  </div>
                </div>
                <div class="col-md-6">
                  <label class="form-label">
                    {{ 'Manager:Booking:CheckInDate' | abpLocalization }}
                    <span class="text-danger">*</span>
                  </label>
                  <bh-date-input
                    formControlName="checkInDate"
                    [min]="todayIso"
                    [clearable]="false"
                    (valueChange)="onCheckInDateChange($event)"
                  ></bh-date-input>
                </div>
                <div class="col-md-6">
                  <label class="form-label">
                    {{ 'Manager:Booking:CheckOutDate' | abpLocalization }}
                    <span class="text-danger">*</span>
                  </label>
                  <bh-date-input
                    formControlName="checkOutDate"
                    [min]="minCheckOutDate"
                    [clearable]="false"
                    (valueChange)="refreshAvailability()"
                  ></bh-date-input>
                </div>
              </div>

              <!-- Giá thỏa thuận & Tiền cọc thu trước -->
              <div class="row g-2 mb-2">
                <div class="col-md-6">
                  <label class="form-label">
                    {{ 'Manager:Booking:AgreedRatePerNight' | abpLocalization }} (VNĐ)
                    <span class="text-danger">*</span>
                  </label>
                  <input type="number" class="form-control" formControlName="agreedRatePerNight" min="0" step="50000" />
                </div>
                <div class="col-md-6">
                  <label class="form-label">
                    {{ 'Manager:Booking:DepositAmountReceived' | abpLocalization }} (VNĐ)
                    <span class="text-danger">*</span>
                  </label>
                  <input
                    type="number"
                    class="form-control"
                    formControlName="depositAmountReceived"
                    min="0"
                    [max]="estimatedTotalAmount"
                    step="50000"
                    [class.is-invalid]="isDepositExceedingTotal"
                  />
                  <div class="deposit-quick-chips mt-1">
                    <button type="button" class="deposit-chip" (click)="applyDepositPercent(0)">0%</button>
                    <button type="button" class="deposit-chip" (click)="applyDepositPercent(30)">30%</button>
                    <button type="button" class="deposit-chip" (click)="applyDepositPercent(50)">50%</button>
                    <button type="button" class="deposit-chip" (click)="applyDepositPercent(100)">100%</button>
                  </div>
                  <div *ngIf="isDepositExceedingTotal" class="text-danger small mt-1">
                    <i class="fa-solid fa-circle-exclamation me-1"></i>
                    {{ 'Manager:Booking:DepositExceedsTotal' | abpLocalization }}
                  </div>
                </div>
              </div>

              <!-- Tạm tính tổng tiền -->
              <div class="total-summary-box mb-3">
                <div class="summary-left">
                  <span class="summary-label">{{ 'Manager:Booking:EstimatedTotal' | abpLocalization }}</span>
                  <span class="summary-formula">
                    {{ form.get('numberOfRooms')?.value || 1 }} × {{ nightsCount }} đêm × {{ (form.get('agreedRatePerNight')?.value || 0) | number:'1.0-0' }} VNĐ
                  </span>
                </div>
                <div class="summary-right">
                  <div class="summary-total">{{ estimatedTotalAmount | number:'1.0-0' }} VNĐ</div>
                  <div class="summary-remaining">
                    {{ 'Manager:Booking:RemainingAtCheckIn' | abpLocalization }}:
                    <strong>{{ remainingBalance | number:'1.0-0' }} VNĐ</strong>
                  </div>
                </div>
              </div>

              <!-- Ghi chú hợp đồng & Yêu cầu đặc biệt -->
              <div class="mb-3">
                <label class="form-label">{{ 'Manager:Booking:ContractNotes' | abpLocalization }}</label>
                <textarea class="form-control" rows="2" formControlName="contractNotes" placeholder="Ghi chú xuất hóa đơn GTGT, thanh toán chuyển khoản doanh nghiệp..."></textarea>
              </div>

              <div class="mb-3">
                <label class="form-label">{{ 'Manager:Booking:SpecialRequests' | abpLocalization }}</label>
                <input type="text" class="form-control" formControlName="specialRequests" placeholder="Yêu cầu phòng liền kề, tầng cao, đồ uống chào đón..." />
              </div>
            </div>

            <div class="modal-footer">
              <button type="button" class="btn btn-outline-secondary" (click)="close()" [disabled]="isSubmitting()">
                {{ 'Common:Cancel' | abpLocalization }}
              </button>
              <button
                type="submit"
                class="btn btn-primary"
                [disabled]="form.invalid || isDepositExceedingTotal || isRoomCountExceedingAvailability || isSoldOut || isCheckingAvailability() || isSubmitting()"
              >
                <i *ngIf="isSubmitting()" class="fa-solid fa-spinner fa-spin me-1"></i>
                {{ 'Manager:Booking:CreateBookingButton' | abpLocalization }}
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
      max-width: 720px;
      margin: 20px;
    }
    .modal-content {
      background: #ffffff;
      border-radius: 12px;
      overflow: hidden;
      border: 1px solid #e2e8f0;
    }
    .modal-header {
      padding: 16px 20px;
      border-bottom: 1px solid #f1f5f9;
      display: flex;
      justify-content: space-between;
      align-items: center;
    }
    .modal-body {
      padding: 20px;
      max-height: 75vh;
      overflow-y: auto;
    }
    .modal-footer {
      padding: 14px 20px;
      border-top: 1px solid #f1f5f9;
      display: flex;
      justify-content: flex-end;
      gap: 10px;
      background: #f8fafc;
    }
    .deposit-quick-chips {
      display: flex;
      align-items: center;
      gap: 6px;
      flex-wrap: wrap;
    }
    .deposit-chip {
      border: 1px solid #cbd5e1;
      background: #ffffff;
      color: #334155;
      font-size: 0.72rem;
      font-weight: 600;
      padding: 2px 8px;
      border-radius: 999px;
      cursor: pointer;
      transition: all 0.15s ease;
    }
    .deposit-chip:hover {
      border-color: #2563eb;
      color: #2563eb;
      background: #eff6ff;
    }
    .total-summary-box {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 12px;
      padding: 10px 14px;
      border-radius: 10px;
      background: #f8fafc;
      border: 1px solid #e2e8f0;
    }
    .summary-left {
      display: flex;
      flex-direction: column;
      gap: 2px;
    }
    .summary-label {
      font-size: 0.8rem;
      font-weight: 600;
      color: #334155;
    }
    .summary-formula {
      font-size: 0.75rem;
      color: #64748b;
    }
    .summary-right {
      text-align: right;
    }
    .summary-total {
      font-size: 1rem;
      font-weight: 700;
      color: #0f172a;
    }
    .summary-remaining {
      font-size: 0.75rem;
      color: #64748b;
    }
    .availability-status-bar {
      display: flex;
      align-items: center;
      padding: 6px 12px;
      border-radius: 8px;
      font-size: 0.8rem;
      font-weight: 500;
      background: #f0fdf4;
      border: 1px solid #bbf7d0;
      color: #166534;
    }
    .availability-status-bar.is-sold-out {
      background: #fef2f2;
      border-color: #fecaca;
      color: #991b1b;
    }
  `],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DirectBookingModalComponent implements OnChanges {
  private fb = inject(FormBuilder);
  private bookingService = inject(ManagerBookingService);

  @Input() isOpen = false;
  @Input() hotelId = '';
  @Input() roomTypes: RoomTypeDto[] = [];

  @Output() closed = new EventEmitter<void>();
  @Output() created = new EventEmitter<ManagerBookingDto>();

  readonly isSubmitting = signal<boolean>(false);
  readonly errorMessage = signal<string | null>(null);
  readonly availability = signal<DirectBookingAvailabilityDto | null>(null);
  readonly isCheckingAvailability = signal<boolean>(false);

  get maxSelectableRooms(): number {
    const avail = this.availability();
    return avail ? Math.max(1, avail.availableRooms) : 50;
  }

  get isSoldOut(): boolean {
    const avail = this.availability();
    return !!avail && avail.availableRooms <= 0;
  }

  get isRoomCountExceedingAvailability(): boolean {
    const avail = this.availability();
    if (!avail) return false;
    const requested = Number(this.form.get('numberOfRooms')?.value) || 0;
    return requested > avail.availableRooms;
  }

  get roomTypeOptions(): SelectOption[] {
    if (!this.roomTypes || this.roomTypes.length === 0) {
      return [
        {
          value: '',
          label: 'Chưa có hạng phòng nào',
          sublabel: 'Vui lòng tạo hạng phòng trước',
          icon: 'fa-solid fa-circle-exclamation text-warning',
          disabled: true,
        },
      ];
    }
    return this.roomTypes.map(t => ({
      value: t.id,
      label: t.name,
      sublabel: `Niêm yết: ${Number(t.basePrice).toLocaleString()} VNĐ`,
      icon: 'fa-solid fa-door-open',
    }));
  }

  readonly todayIso = this.toLocalIsoDate(new Date());

  get minCheckOutDate(): string {
    const checkIn = this.form.get('checkInDate')?.value || this.todayIso;
    return this.addDaysIso(checkIn, 1);
  }

  form = this.fb.group({
    guestFullName: ['', [Validators.required, Validators.maxLength(128)]],
    guestPhone: ['', [Validators.required, Validators.maxLength(32)]],
    guestEmail: [''],
    guestIdentityNumber: [''],
    roomTypeId: ['', [Validators.required]],
    checkInDate: [this.todayIso, [Validators.required]],
    checkOutDate: [this.addDaysIso(this.todayIso, 1), [Validators.required]],
    numberOfRooms: [1, [Validators.required, Validators.min(1), Validators.max(50)]],
    agreedRatePerNight: [0, [Validators.required, Validators.min(0)]],
    depositAmountReceived: [0, [Validators.required, Validators.min(0)]],
    contractNotes: [''],
    specialRequests: [''],
  });

  get nightsCount(): number {
    const checkIn = this.form.get('checkInDate')?.value;
    const checkOut = this.form.get('checkOutDate')?.value;
    if (!checkIn || !checkOut) return 1;
    const start = this.parseIsoDate(checkIn);
    const end = this.parseIsoDate(checkOut);
    if (!start || !end) return 1;
    const diffDays = Math.round((end.getTime() - start.getTime()) / 86400000);
    return Math.max(1, diffDays);
  }

  get estimatedTotalAmount(): number {
    const rooms = Math.max(1, Number(this.form.get('numberOfRooms')?.value) || 0);
    const rate = Math.max(0, Number(this.form.get('agreedRatePerNight')?.value) || 0);
    return rooms * rate * this.nightsCount;
  }

  get remainingBalance(): number {
    const deposit = Math.max(0, Number(this.form.get('depositAmountReceived')?.value) || 0);
    return Math.max(0, this.estimatedTotalAmount - deposit);
  }

  get isDepositExceedingTotal(): boolean {
    const deposit = Number(this.form.get('depositAmountReceived')?.value) || 0;
    return deposit > this.estimatedTotalAmount;
  }

  applyDepositPercent(percent: number): void {
    const raw = (this.estimatedTotalAmount * percent) / 100;
    const rounded = percent === 100 ? this.estimatedTotalAmount : Math.round(raw / 1000) * 1000;
    this.form.patchValue({ depositAmountReceived: Math.min(rounded, this.estimatedTotalAmount) });
  }

  private parseIsoDate(iso: string): Date | null {
    const parts = iso.split('-').map(Number);
    if (parts.length !== 3 || parts.some(n => Number.isNaN(n))) return null;
    return new Date(parts[0], parts[1] - 1, parts[2]);
  }

  onCheckInDateChange(newCheckIn: string): void {
    if (!newCheckIn) return;
    const currentCheckOut = this.form.get('checkOutDate')?.value || '';
    if (!currentCheckOut || currentCheckOut <= newCheckIn) {
      this.form.patchValue({ checkOutDate: this.addDaysIso(newCheckIn, 1) });
    }
    this.refreshAvailability();
  }

  private toLocalIsoDate(dt: Date): string {
    const y = dt.getFullYear();
    const m = String(dt.getMonth() + 1).padStart(2, '0');
    const d = String(dt.getDate()).padStart(2, '0');
    return `${y}-${m}-${d}`;
  }

  private addDaysIso(iso: string, days: number): string {
    const parts = iso.split('-').map(Number);
    if (parts.length !== 3 || parts.some(n => Number.isNaN(n))) {
      const dt = new Date();
      dt.setDate(dt.getDate() + days);
      return this.toLocalIsoDate(dt);
    }
    const dt = new Date(parts[0], parts[1] - 1, parts[2] + days);
    return this.toLocalIsoDate(dt);
  }

  ngOnChanges(changes: SimpleChanges): void {
    if (changes['roomTypes'] && this.roomTypes.length > 0) {
      if (!this.form.get('roomTypeId')?.value) {
        this.form.patchValue({
          roomTypeId: this.roomTypes[0].id,
          agreedRatePerNight: this.roomTypes[0].basePrice,
        });
      }
    }

    if ((changes['isOpen'] && this.isOpen) || changes['hotelId'] || changes['roomTypes']) {
      if (this.isOpen) {
        this.refreshAvailability();
      }
    }
  }

  onRoomTypeSelect(): void {
    const selectedId = this.form.get('roomTypeId')?.value;
    const rt = this.roomTypes.find(t => t.id === selectedId);
    if (rt) {
      this.form.patchValue({ agreedRatePerNight: rt.basePrice });
    }
    this.refreshAvailability();
  }

  refreshAvailability(): void {
    const roomTypeId = this.form.get('roomTypeId')?.value;
    const checkIn = this.form.get('checkInDate')?.value;
    const checkOut = this.form.get('checkOutDate')?.value;

    if (!this.hotelId || !roomTypeId || !checkIn || !checkOut || checkOut <= checkIn) {
      this.availability.set(null);
      return;
    }

    this.isCheckingAvailability.set(true);
    this.bookingService
      .getDirectBookingAvailability(this.hotelId, roomTypeId, checkIn, checkOut)
      .subscribe({
        next: res => {
          this.availability.set(res);
          this.isCheckingAvailability.set(false);
        },
        error: () => {
          this.availability.set(null);
          this.isCheckingAvailability.set(false);
        },
      });
  }

  submit(): void {
    if (
      this.form.invalid ||
      this.isDepositExceedingTotal ||
      this.isRoomCountExceedingAvailability ||
      this.isSoldOut ||
      !this.hotelId
    ) {
      return;
    }

    this.isSubmitting.set(true);
    this.errorMessage.set(null);

    const val = this.form.value;
    const input: CreateDirectBookingDto = {
      hotelId: this.hotelId,
      guestFullName: val.guestFullName!,
      guestPhone: val.guestPhone!,
      guestEmail: val.guestEmail || undefined,
      guestIdentityNumber: val.guestIdentityNumber || undefined,
      roomTypeId: val.roomTypeId!,
      checkInDate: new Date(val.checkInDate!).toISOString(),
      checkOutDate: new Date(val.checkOutDate!).toISOString(),
      numberOfRooms: Number(val.numberOfRooms),
      agreedRatePerNight: Number(val.agreedRatePerNight),
      depositAmountReceived: Number(val.depositAmountReceived),
      contractNotes: val.contractNotes || undefined,
      specialRequests: val.specialRequests || undefined,
    };

    this.bookingService.createDirectBooking(input).subscribe({
      next: res => {
        this.isSubmitting.set(false);
        this.created.emit(res);
        this.close();
      },
      error: err => {
        this.isSubmitting.set(false);
        this.errorMessage.set(err.error?.error?.message || err.message || 'Lỗi tạo đặt phòng trực tiếp');
      },
    });
  }

  close(): void {
    this.errorMessage.set(null);
    this.closed.emit();
  }
}
