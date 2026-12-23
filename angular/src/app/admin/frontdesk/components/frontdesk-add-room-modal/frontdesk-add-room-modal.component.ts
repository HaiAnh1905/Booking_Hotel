import { CommonModule } from '@angular/common';
import {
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
import { FormsModule } from '@angular/forms';
import { CoreModule, LocalizationService } from '@abp/ng.core';
import { BhModalComponent } from '../../../../shared/components/modal/bh-modal.component';
import {
  BhSearchableSelectComponent,
  SelectOption,
} from '../../../../shared/components/searchable-select/bh-searchable-select.component';
import { BhToastrService } from '../../../../shared/components/toastr/bh-toastr.service';
import { BhModalConfig } from '../../../../shared/models/ui-models';
import {
  AddRoomGuestInputDto,
  BookingRoomAdditionMode,
  ConfirmAddRoomResultDto,
  FrontdeskService,
  PreviewAddRoomResultDto,
} from '../../../services/frontdesk/frontdesk.service';

import { BhDatePipe } from '../../../../shared/pipes/bh-date.pipe';
import { BhDateInputComponent } from '../../../../shared/components/date-input/bh-date-input.component';
@Component({
  selector: 'bh-frontdesk-add-room-modal',
  standalone: true,
  imports: [ BhDateInputComponent,  BhDatePipe, CommonModule, FormsModule, CoreModule, BhModalComponent, BhSearchableSelectComponent],
  templateUrl: './frontdesk-add-room-modal.component.html',
  styleUrls: ['./frontdesk-add-room-modal.component.scss'],
})
export class FrontdeskAddRoomModalComponent implements OnChanges {
  private readonly frontdeskService = inject(FrontdeskService);
  private readonly localization = inject(LocalizationService);
  private readonly toastr = inject(BhToastrService);

  @Input() isOpen = false;
  @Input() hotelId: string | null = null;
  @Input() bookingId: string | null = null;
  @Input() bookingCode = '';
  @Input() guestFullName = '';
  @Input() currentCheckOutDate = '';

  @Output() closed = new EventEmitter<void>();
  @Output() added = new EventEmitter<ConfirmAddRoomResultDto>();

  readonly BookingRoomAdditionMode = BookingRoomAdditionMode;

  readonly isLoadingPreview = signal<boolean>(false);
  readonly isSubmitting = signal<boolean>(false);
  readonly preview = signal<PreviewAddRoomResultDto | null>(null);
  readonly previewError = signal<string | null>(null);

  readonly selectedRoomTypeId = signal<string | null>(null);
  readonly selectedRatePlanValue = signal<string | null>(null);
  readonly checkInDate = signal<string>('');
  readonly checkOutDate = signal<string>('');
  readonly roomsCount = signal<number>(1);
  readonly selectedRoomIds = signal<string[]>([]);
  readonly roomGuests = signal<AddRoomGuestInputDto[]>([]);
  readonly guestAgreedToNewCharges = signal<boolean>(false);
  readonly notes = signal<string>('');

  readonly modalConfig: BhModalConfig = {
    titleKey: 'Frontdesk:AddRoomModalTitle',
    confirmTextKey: 'Frontdesk:AddRoomConfirmButton',
    cancelTextKey: 'Common:Cancel',
    confirmVariant: 'primary',
    size: 'lg',
    iconClass: 'fa-solid fa-door-open',
  };

  readonly roomTypeOptions = computed<SelectOption[]>(() => {
    const p = this.preview();
    if (!p) return [];
    return p.roomTypeOptions.map(rt => ({
      value: rt.roomTypeId,
      label: `${rt.roomTypeName} (${rt.availableRoomCount})`,
    }));
  });

  readonly ratePlanOptions = computed<SelectOption[]>(() => {
    const p = this.preview();
    if (!p) return [];
    return p.ratePlanOptions.map(rp => ({
      value: rp.isStandardBaseRate ? '__STANDARD__' : (rp.ratePlanId ?? ''),
      label: `${rp.ratePlanName} (${Math.round(rp.additionalAmount).toLocaleString('vi-VN')} ₫)`,
    }));
  });

  readonly canSubmit = computed<boolean>(() => {
    const p = this.preview();
    if (!p || !p.canAddRoom || this.isLoadingPreview() || this.isSubmitting()) {
      return false;
    }
    if (!this.guestAgreedToNewCharges()) {
      return false;
    }
    const chosen = this.selectedRoomIds().length;
    if (p.requiresPhysicalRoomSelection && chosen !== p.roomsCount) {
      return false;
    }
    if (chosen > p.roomsCount) {
      return false;
    }
    return true;
  });

  ngOnChanges(changes: SimpleChanges): void {
    if (changes['isOpen'] && this.isOpen && this.hotelId && this.bookingId) {
      this.initializeAndLoadPreview();
    }
  }

  private initializeAndLoadPreview(): void {
    const todayIso = this.toIsoDate(new Date());
    const parentOutIso = this.currentCheckOutDate
      ? this.currentCheckOutDate.split('T')[0]
      : this.addDaysIso(todayIso, 1);
    const defaultOut = parentOutIso > todayIso ? parentOutIso : this.addDaysIso(todayIso, 1);

    this.selectedRoomTypeId.set(null);
    this.selectedRatePlanValue.set(null);
    this.checkInDate.set(todayIso);
    this.checkOutDate.set(defaultOut);
    this.roomsCount.set(1);
    this.selectedRoomIds.set([]);
    this.syncGuestRows(1);
    this.guestAgreedToNewCharges.set(false);
    this.notes.set('');
    this.preview.set(null);
    this.previewError.set(null);

    this.loadPreview();
  }

  onRoomTypeChanged(value: string | null): void {
    this.selectedRoomTypeId.set(value);
    this.selectedRatePlanValue.set(null);
    this.selectedRoomIds.set([]);
    this.loadPreview();
  }

  onRatePlanChanged(value: string | null): void {
    this.selectedRatePlanValue.set(value);
    this.loadPreview();
  }

  onDatesOrCountChanged(): void {
    const count = Math.max(1, Math.min(10, Number(this.roomsCount()) || 1));
    this.roomsCount.set(count);
    this.syncGuestRows(count);
    if (this.selectedRoomIds().length > count) {
      this.selectedRoomIds.set(this.selectedRoomIds().slice(0, count));
    }
    this.loadPreview();
  }

  togglePhysicalRoom(roomId: string, isSelectable: boolean): void {
    if (!isSelectable) return;
    const current = [...this.selectedRoomIds()];
    const idx = current.indexOf(roomId);
    if (idx >= 0) {
      current.splice(idx, 1);
      this.selectedRoomIds.set(current);
      return;
    }
    if (current.length >= this.roomsCount()) {
      current.shift();
    }
    current.push(roomId);
    this.selectedRoomIds.set(current);
  }

  isRoomSelected(roomId: string): boolean {
    return this.selectedRoomIds().includes(roomId);
  }

  updateGuestSameAsBooker(index: number, isSame: boolean): void {
    const list = this.roomGuests().map((g, i) =>
      i === index
        ? {
            ...g,
            isSameAsBooker: isSame,
            guestFullName: isSame ? this.guestFullName : g.guestFullName,
          }
        : g
    );
    this.roomGuests.set(list);
  }

  updateGuestField(index: number, field: 'guestFullName' | 'guestContactInfo', value: string): void {
    const list = this.roomGuests().map((g, i) => (i === index ? { ...g, [field]: value } : g));
    this.roomGuests.set(list);
  }

  loadPreview(): void {
    if (!this.hotelId || !this.bookingId || !this.checkInDate() || !this.checkOutDate()) {
      return;
    }

    const rateVal = this.selectedRatePlanValue();
    const useStandard = rateVal === '__STANDARD__';
    const ratePlanId = !useStandard && rateVal ? rateVal : null;

    this.isLoadingPreview.set(true);
    this.previewError.set(null);

    this.frontdeskService
      .previewAddRoom(this.bookingId, {
        hotelId: this.hotelId,
        roomTypeId: this.selectedRoomTypeId(),
        selectedRatePlanId: ratePlanId,
        useStandardBaseRate: useStandard,
        checkInDate: this.checkInDate(),
        checkOutDate: this.checkOutDate(),
        roomsCount: this.roomsCount(),
      })
      .subscribe({
        next: res => {
          this.isLoadingPreview.set(false);
          this.preview.set(res);
          this.selectedRoomTypeId.set(res.selectedRoomTypeId);
          this.selectedRatePlanValue.set(
            res.useStandardBaseRate ? '__STANDARD__' : (res.selectedRatePlanId ?? null)
          );

          const selectableIds = new Set(
            res.physicalRoomOptions.filter(r => r.isSelectable).map(r => r.roomId)
          );
          const validSelected = this.selectedRoomIds().filter(id => selectableIds.has(id));
          if (res.requiresPhysicalRoomSelection && validSelected.length === 0) {
            const autoPicked = res.physicalRoomOptions
              .filter(r => r.isSelectable)
              .slice(0, res.roomsCount)
              .map(r => r.roomId);
            this.selectedRoomIds.set(autoPicked);
          } else {
            this.selectedRoomIds.set(validSelected);
          }
        },
        error: err => {
          this.isLoadingPreview.set(false);
          this.previewError.set(
            err?.error?.error?.message || this.localization.instant('BookingHotel:AddRoomInvalidDateRange')
          );
        },
      });
  }

  onConfirm(): void {
    const p = this.preview();
    if (!p || !this.hotelId || !this.bookingId || !this.canSubmit()) {
      return;
    }

    this.isSubmitting.set(true);
    this.frontdeskService
      .confirmAddRoom(this.bookingId, {
        hotelId: this.hotelId,
        roomTypeId: p.selectedRoomTypeId,
        selectedRatePlanId: p.useStandardBaseRate ? null : p.selectedRatePlanId,
        useStandardBaseRate: p.useStandardBaseRate,
        checkInDate: this.checkInDate(),
        checkOutDate: this.checkOutDate(),
        roomsCount: p.roomsCount,
        selectedRoomIds: this.selectedRoomIds(),
        roomGuests: this.roomGuests(),
        expectedAdditionalAmount: p.additionalAmount,
        guestAgreedToNewCharges: this.guestAgreedToNewCharges(),
        notes: this.notes().trim() || null,
      })
      .subscribe({
        next: res => {
          this.isSubmitting.set(false);
          if (res.mode === BookingRoomAdditionMode.SameBookingMerge) {
            this.toastr.success(
              this.localization.instant(
                'Frontdesk:AddRoomSuccessMerge',
                String(res.additionRecord.addedRoomsCount),
                res.parentBooking.bookingCode
              )
            );
          } else {
            this.toastr.success(
              this.localization.instant(
                'Frontdesk:AddRoomSuccessLinked',
                res.linkedBooking?.bookingCode || res.additionRecord.linkedBookingCode || '',
                res.parentBooking.bookingCode
              )
            );
          }
          this.added.emit(res);
          this.closed.emit();
        },
        error: err => {
          this.isSubmitting.set(false);
          const code = err?.error?.error?.code;
          if (code === 'BookingHotel:AddRoomPriceChanged') {
            this.toastr.warning(this.localization.instant('BookingHotel:AddRoomPriceChanged'));
            this.loadPreview();
          }
        },
      });
  }

  onCancel(): void {
    if (this.isSubmitting()) return;
    this.closed.emit();
  }

  private syncGuestRows(count: number): void {
    const existing = this.roomGuests();
    const next: AddRoomGuestInputDto[] = [];
    for (let i = 0; i < count; i++) {
      next.push(
        existing[i] ?? {
          roomIndex: i + 1,
          guestFullName: this.guestFullName,
          guestContactInfo: '',
          isSameAsBooker: true,
        }
      );
    }
    this.roomGuests.set(next);
  }

  private toIsoDate(d: Date): string {
    const y = d.getFullYear();
    const m = String(d.getMonth() + 1).padStart(2, '0');
    const day = String(d.getDate()).padStart(2, '0');
    return `${y}-${m}-${day}`;
  }

  private addDaysIso(iso: string, days: number): string {
    const dt = new Date(`${iso}T00:00:00`);
    dt.setDate(dt.getDate() + days);
    return this.toIsoDate(dt);
  }
}
