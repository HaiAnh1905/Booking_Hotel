import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, computed, inject, signal, effect } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { CommonModule } from '@angular/common';
import { FormsModule, ReactiveFormsModule, FormBuilder, Validators } from '@angular/forms';
import { LocalizationPipe, LocalizationService } from '@abp/ng.core';
import {
  BhSearchableSelectComponent,
  SelectOption,
} from '../../../shared/components/searchable-select/bh-searchable-select.component';
import { VietnamProvincesService } from '../../../shared/services/vietnam-provinces.service';
import {
  EarlyCheckInFeeTierDto,
  EarlyCheckInFeeType,
  EarlyCheckOutPenaltyType,
  LateCheckOutFeeType,
} from '../../services/frontdesk/frontdesk.service';
import { PropertyContextService } from '../../services/property-context.service';
import {
  ManagerHotelProfileService,
  ManagerHotelProfileDto,
  UpdateManagerHotelProfileDto,
  HotelImageDto,
  LateCheckOutFeeTierDto,
} from '../../services/manager/manager-hotel-profile.service';

export interface AmenityItem {
  id: string;
  key: string;
  legacyVi: string;
}

export const STANDARD_HOTEL_AMENITIES: AmenityItem[] = [
  { id: 'InfinityPool', key: 'Manager:Amenity:InfinityPool', legacyVi: 'Hồ bơi vô cực' },
  { id: 'SpaMassage', key: 'Manager:Amenity:SpaMassage', legacyVi: 'Trung tâm Spa & Massage' },
  { id: 'FitnessGym', key: 'Manager:Amenity:FitnessGym', legacyVi: 'Phòng tập thể hình Gym' },
  { id: 'Restaurant', key: 'Manager:Amenity:Restaurant', legacyVi: 'Nhà hàng ẩm thực Á-Âu' },
  { id: 'AirportShuttle', key: 'Manager:Amenity:AirportShuttle', legacyVi: 'Dịch vụ đưa đón sân bay' },
  { id: 'RooftopBar', key: 'Manager:Amenity:RooftopBar', legacyVi: 'Quầy bar & Lounge tầng thượng' },
  { id: 'FreeParking', key: 'Manager:Amenity:FreeParking', legacyVi: 'Bãi đậu xe miễn phí' },
  { id: 'ConferenceRoom', key: 'Manager:Amenity:ConferenceRoom', legacyVi: 'Phòng hội nghị & Sự kiện' },
  { id: 'FrontDesk247', key: 'Manager:Amenity:FrontDesk247', legacyVi: 'Lễ tân phục vụ 24/7' },
  { id: 'ExpressLaundry', key: 'Manager:Amenity:ExpressLaundry', legacyVi: 'Dịch vụ giặt là lấy nhanh' },
];

const MAX_IMAGE_SIZE_BYTES = 10 * 1024 * 1024; // 10MB
const ALLOWED_MIME_TYPES = ['image/jpeg', 'image/png', 'image/webp', 'image/gif'];

@Component({
  selector: 'bh-hotel-profile',
  standalone: true,
  imports: [CommonModule, FormsModule, ReactiveFormsModule, LocalizationPipe, BhSearchableSelectComponent],
  templateUrl: './hotel-profile.component.html',
  styleUrls: ['./hotel-profile.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class HotelProfileComponent implements OnInit {
  readonly propertyService = inject(PropertyContextService);
  private profileService = inject(ManagerHotelProfileService);
  private provincesService = inject(VietnamProvincesService);
  private localization = inject(LocalizationService);
  private fb = inject(FormBuilder);
  private destroyRef = inject(DestroyRef);

  readonly provinceOptions = signal<SelectOption[]>([]);

  readonly EarlyCheckInFeeType = EarlyCheckInFeeType;
  readonly EarlyCheckOutPenaltyType = EarlyCheckOutPenaltyType;
  readonly LateCheckOutFeeType = LateCheckOutFeeType;
  readonly confirmExceedStandardGap = signal<boolean>(false);

  // RM-020: Early & Late Check-out Policy state
  readonly checkOutGraceMinutes = signal<number>(15);
  readonly checkOutAlertLeadMinutes = signal<number>(60);
  readonly allowLateCheckOut = signal<boolean>(true);
  readonly latestAllowedCheckOutTime = signal<string>('21:00');
  readonly standardCheckOutTimeValue = signal<string>('12:00');
  readonly lateCheckOutTiers = signal<LateCheckOutFeeTierDto[]>([]);
  readonly earlyCheckOutPenaltyType = signal<EarlyCheckOutPenaltyType>(EarlyCheckOutPenaltyType.Free);
  readonly earlyCheckOutPenaltyValue = signal<number>(0);
  readonly isSavingCheckOutPolicy = signal<boolean>(false);

  readonly earlyPenaltyTypeOptions = computed<SelectOption[]>(() => [
    { value: EarlyCheckOutPenaltyType.Free, label: this.localization.instant('Manager:HotelProfile:EarlyCheckOutPenaltyFree') },
    { value: EarlyCheckOutPenaltyType.PercentageOfUnusedNights, label: this.localization.instant('Manager:HotelProfile:EarlyCheckOutPenaltyPercent') },
    { value: EarlyCheckOutPenaltyType.OneUnusedNight, label: this.localization.instant('Manager:HotelProfile:EarlyCheckOutPenaltyOneNight') },
  ]);

  readonly lateFeeTypeOptions = computed<SelectOption[]>(() => [
    { value: LateCheckOutFeeType.Free, label: this.localization.instant('Manager:HotelProfile:LateCheckOutFeeTypeFree') },
    { value: LateCheckOutFeeType.PercentageOfLastNight, label: this.localization.instant('Manager:HotelProfile:LateCheckOutFeeTypePercent') },
    { value: LateCheckOutFeeType.FixedPerRoom, label: this.localization.instant('Manager:HotelProfile:LateCheckOutFeeTypeFixed') },
  ]);

  readonly latestAllowedTimeOptions = computed<SelectOption[]>(() => {
    const stdMins = this.toMinutes(this.standardCheckOutTimeValue() || '12:00');
    return this.timeSlotOptions.filter(opt => this.toMinutes(opt.value) > stdMins);
  });

  // RM-019: Early Check-in Multi-Tier Policy state
  readonly allowEarlyCheckIn = signal<boolean>(true);
  readonly earliestAllowedCheckInTime = signal<string>('06:00');
  readonly standardCheckInTimeValue = signal<string>('14:00');
  readonly earlyCheckInTiers = signal<EarlyCheckInFeeTierDto[]>([]);

  // RM-025: Auto No-Show Cut-off Policy state
  readonly autoNoShowEnabled = signal<boolean>(true);
  readonly noShowCutoffTime = signal<string>('23:59');
  readonly noShowCutoffNextDay = signal<boolean>(false);

  readonly noShowCutoffDayOptions = computed<SelectOption[]>(() => [
    { value: false, label: this.localization.instant('NoShow:CutoffSameDay') },
    { value: true, label: this.localization.instant('NoShow:CutoffNextDay') },
  ]);

  readonly noShowCutoffTimeOptions = computed<SelectOption[]>(() => [
    ...this.timeSlotOptions,
    { value: '23:59', label: '23:59', icon: 'fa-regular fa-clock' },
  ]);

  readonly timeSlotOptions: SelectOption[] = Array.from({ length: 24 * 4 }, (_, idx) => {
    const mins = idx * 15;
    const h = Math.floor(mins / 60);
    const m = mins % 60;
    const hm = `${String(h).padStart(2, '0')}:${String(m).padStart(2, '0')}`;
    return { value: hm, label: hm, icon: 'fa-regular fa-clock' };
  });

  readonly earliestTimeOptions = computed<SelectOption[]>(() => {
    const checkInMins = this.toMinutes(this.standardCheckInTimeValue() || '14:00');
    const current = this.earliestAllowedCheckInTime();
    const list = this.timeSlotOptions.filter(opt => this.toMinutes(opt.value) < checkInMins);
    if (current && !list.some(opt => opt.value === current)) {
      return [{ value: current, label: current, icon: 'fa-regular fa-clock' }, ...list];
    }
    return list;
  });

  readonly feeTypeOptions = computed<SelectOption[]>(() => [
    {
      value: EarlyCheckInFeeType.Free,
      label: this.localization.instant('Manager:HotelProfile:TierFeeType_0'),
    },
    {
      value: EarlyCheckInFeeType.PercentageOfFirstNight,
      label: this.localization.instant('Manager:HotelProfile:TierFeeType_1'),
    },
    {
      value: EarlyCheckInFeeType.FixedPerRoom,
      label: this.localization.instant('Manager:HotelProfile:TierFeeType_2'),
    },
  ]);

  readonly profile = signal<ManagerHotelProfileDto | null>(null);
  readonly images = signal<HotelImageDto[]>([]);
  readonly isLoading = signal<boolean>(false);
  readonly isSaving = signal<boolean>(false);
  readonly isImageBusy = signal<boolean>(false);
  readonly successMessage = signal<string | null>(null);
  readonly errorMessage = signal<string | null>(null);

  // Add / Edit Image Modal state
  readonly isImageModalOpen = signal<boolean>(false);
  readonly editingImage = signal<HotelImageDto | null>(null);
  readonly selectedFile = signal<File | null>(null);
  readonly previewUrl = signal<string | null>(null);
  readonly modalError = signal<string | null>(null);
  readonly isDraggingOver = signal<boolean>(false);
  imageCaption = '';
  imageIsPrimary = false;

  // Delete confirmation modal state
  readonly deletingImage = signal<HotelImageDto | null>(null);

  // Lightbox preview state
  readonly lightboxImage = signal<HotelImageDto | null>(null);

  readonly standardAmenities = STANDARD_HOTEL_AMENITIES;

  selectedAmenities = new Set<string>();

  form = this.fb.group({
    name: [{ value: '', disabled: true }],
    code: [{ value: '', disabled: true }],
    starRating: [{ value: 5, disabled: true }],
    roomCount: [{ value: 0, disabled: true }],
    managerName: [{ value: '', disabled: true }],
    address: ['', [Validators.required, Validators.maxLength(512)]],
    city: ['', [Validators.required, Validators.maxLength(128)]],
    phone: ['', [Validators.required, Validators.maxLength(32)]],
    email: ['', [Validators.required, Validators.email, Validators.maxLength(256)]],
    checkInTime: ['14:00', [Validators.required]],
    checkOutTime: ['12:00', [Validators.required]],
    turnoverBufferMinutes: [60, [Validators.required, Validators.min(0), Validators.max(240)]],
    description: [''],
    houseRules: [''],
  });

  constructor() {
    effect(() => {
      const hotelId = this.propertyService.currentHotelId();
      if (hotelId) {
        this.loadProfile(hotelId);
        this.loadCheckOutPolicy(hotelId);
      }
    });
  }

  ngOnInit(): void {
    this.provincesService
      .getLocationOptions()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(options => this.provinceOptions.set(options));

    this.form.get('checkInTime')?.valueChanges.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(val => {
      if (val) {
        this.standardCheckInTimeValue.set(String(val).substring(0, 5));
        this.onStandardCheckInTimeChanged();
      }
    });
  }

  loadProfile(hotelId: string): void {
    this.isLoading.set(true);
    this.successMessage.set(null);
    this.errorMessage.set(null);

    this.profileService.get(hotelId).subscribe({
      next: p => {
        this.profile.set(p);
        this.images.set(p.images || []);
        this.selectedAmenities.clear();

        if (p.amenitiesJson) {
          try {
            const list: string[] = JSON.parse(p.amenitiesJson);
            list.forEach(a => {
              const matched = this.standardAmenities.find(item => item.id === a || item.legacyVi === a);
              if (matched) {
                this.selectedAmenities.add(matched.id);
              } else {
                this.selectedAmenities.add(a);
              }
            });
          } catch {}
        }

        const checkIn = p.standardCheckInTime ? p.standardCheckInTime.substring(0, 5) : '14:00';
        const checkOut = p.standardCheckOutTime ? p.standardCheckOutTime.substring(0, 5) : '12:00';
        this.standardCheckInTimeValue.set(checkIn);

        this.form.patchValue({
          name: p.name,
          code: p.code,
          starRating: p.starRating,
          roomCount: p.roomCount,
          managerName: p.managerName,
          address: p.address,
          city: p.city,
          phone: p.phone,
          email: p.email,
          checkInTime: checkIn,
          checkOutTime: checkOut,
          turnoverBufferMinutes: p.turnoverBufferMinutes ?? 60,
          description: p.description || '',
          houseRules: p.houseRules || '',
        });
        this.confirmExceedStandardGap.set(false);

        const earliest = p.earliestAllowedCheckInTime ? p.earliestAllowedCheckInTime.substring(0, 5) : '06:00';
        this.allowEarlyCheckIn.set(p.allowEarlyCheckIn ?? true);
        this.earliestAllowedCheckInTime.set(earliest);
        const loadedTiers = (p.earlyCheckInTiers || []).map(t => ({
          fromTime: (t.fromTime || '06:00').substring(0, 5),
          toTime: (t.toTime || checkIn).substring(0, 5),
          feeType: Number(t.feeType) as EarlyCheckInFeeType,
          feeValue: Number(t.feeValue ?? 0),
        }));
        this.earlyCheckInTiers.set(
          loadedTiers.length > 0 ? loadedTiers : this.buildFallbackTiers(earliest, checkIn)
        );

        this.autoNoShowEnabled.set(p.autoNoShowEnabled ?? true);
        this.noShowCutoffTime.set(p.noShowCutoffTime ? p.noShowCutoffTime.substring(0, 5) : '23:59');
        this.noShowCutoffNextDay.set(p.noShowCutoffNextDay ?? false);

        this.isLoading.set(false);
      },
      error: err => {
        this.errorMessage.set(err.error?.error?.message || 'Error loading hotel profile');
        this.isLoading.set(false);
      },
    });
  }

  isAmenitySelected(am: AmenityItem): boolean {
    return this.selectedAmenities.has(am.id) || this.selectedAmenities.has(am.legacyVi);
  }

  toggleAmenity(am: AmenityItem): void {
    if (this.isAmenitySelected(am)) {
      this.selectedAmenities.delete(am.id);
      this.selectedAmenities.delete(am.legacyVi);
    } else {
      this.selectedAmenities.add(am.id);
    }
  }

  getStandardGapMinutes(): number {
    const ci = this.form.get('checkInTime')?.value || '14:00';
    const co = this.form.get('checkOutTime')?.value || '12:00';
    const [ciH, ciM] = ci.split(':').map(Number);
    const [coH, coM] = co.split(':').map(Number);
    if ([ciH, ciM, coH, coM].some(n => Number.isNaN(n))) return 120;
    return Math.max(0, ciH * 60 + ciM - (coH * 60 + coM));
  }

  getTurnoverBufferValue(): number {
    return Number(this.form.get('turnoverBufferMinutes')?.value ?? 60);
  }

  doesBufferExceedStandardGap(): boolean {
    return this.getTurnoverBufferValue() > this.getStandardGapMinutes();
  }

  onStandardCheckInTimeChanged(): void {
    const checkIn = this.form.get('checkInTime')?.value || '14:00';
    const tiers = this.earlyCheckInTiers().map(t => ({ ...t }));
    if (tiers.length > 0) {
      tiers[tiers.length - 1].toTime = checkIn;
      this.earlyCheckInTiers.set(tiers);
    }
  }

  onAllowEarlyCheckInChanged(enabled: boolean): void {
    this.allowEarlyCheckIn.set(enabled);
    if (enabled && this.earlyCheckInTiers().length === 0) {
      const checkIn = this.form.get('checkInTime')?.value || '14:00';
      const earliest = this.earliestAllowedCheckInTime() || '06:00';
      this.earlyCheckInTiers.set(this.buildFallbackTiers(earliest, checkIn));
    }
  }

  onEarliestTimeChanged(newTime: string): void {
    const normalized = (newTime || '06:00').substring(0, 5);
    this.earliestAllowedCheckInTime.set(normalized);
    const tiers = this.earlyCheckInTiers().map(t => ({ ...t }));
    if (tiers.length > 0) {
      tiers[0].fromTime = normalized;
      this.earlyCheckInTiers.set(tiers);
    }
  }

  getTierToTimeOptions(index: number): SelectOption[] {
    const tiers = this.earlyCheckInTiers();
    const tier = tiers[index];
    if (!tier) return this.timeSlotOptions;

    const minMins = this.toMinutes(tier.fromTime);
    const maxMins =
      index + 1 < tiers.length
        ? this.toMinutes(tiers[index + 1].toTime)
        : this.toMinutes(this.standardCheckInTimeValue() || '14:00');

    const filtered = this.timeSlotOptions.filter(opt => {
      const m = this.toMinutes(opt.value);
      return m > minMins && m < maxMins;
    });

    const current = tier.toTime;
    if (current && !filtered.some(opt => opt.value === current)) {
      return [{ value: current, label: current, icon: 'fa-regular fa-clock' }, ...filtered];
    }
    return filtered.length > 0 ? filtered : this.timeSlotOptions;
  }

  onTierToTimeChanged(index: number, newToTime: string): void {
    const normalized = (newToTime || '').substring(0, 5);
    const tiers = this.earlyCheckInTiers().map(t => ({ ...t }));
    if (!tiers[index]) return;
    tiers[index].toTime = normalized;
    if (index + 1 < tiers.length) {
      tiers[index + 1].fromTime = normalized;
    }
    this.earlyCheckInTiers.set(tiers);
  }

  onTierFeeTypeChanged(index: number, feeTypeVal: unknown): void {
    const feeType = Number(feeTypeVal) as EarlyCheckInFeeType;
    const tiers = this.earlyCheckInTiers().map(t => ({ ...t }));
    if (!tiers[index]) return;
    tiers[index].feeType = feeType;
    if (feeType === EarlyCheckInFeeType.Free) {
      tiers[index].feeValue = 0;
    } else if (feeType === EarlyCheckInFeeType.PercentageOfFirstNight && tiers[index].feeValue > 100) {
      tiers[index].feeValue = 25;
    }
    this.earlyCheckInTiers.set(tiers);
  }

  trackByTierIndex(index: number): number {
    return index;
  }

  onTierFeeValueChanged(index: number, rawVal: unknown): void {
    const num = Number(rawVal);
    const tiers = this.earlyCheckInTiers().map(t => ({ ...t }));
    if (!tiers[index]) return;
    tiers[index].feeValue = Number.isFinite(num) ? num : 0;
    this.earlyCheckInTiers.set(tiers);
  }

  addEarlyCheckInTier(): void {
    const tiers = this.earlyCheckInTiers().map(t => ({ ...t }));
    const checkIn = this.form.get('checkInTime')?.value || '14:00';
    const earliest = this.earliestAllowedCheckInTime() || '06:00';
    if (tiers.length === 0) {
      this.earlyCheckInTiers.set(this.buildFallbackTiers(earliest, checkIn));
      return;
    }
    if (tiers.length >= 12) return;

    const last = tiers[tiers.length - 1];
    const startMins = this.toMinutes(last.fromTime);
    const endMins = this.toMinutes(last.toTime);
    const midMins = endMins - startMins >= 60 ? Math.floor((startMins + endMins) / 2) : Math.min(endMins - 15, startMins + 30);
    const splitHm = midMins > startMins && midMins < endMins ? this.fromMinutes(midMins) : last.toTime;

    last.toTime = splitHm;
    tiers.push({
      fromTime: splitHm,
      toTime: checkIn,
      feeType: EarlyCheckInFeeType.PercentageOfFirstNight,
      feeValue: 15,
    });
    this.earlyCheckInTiers.set(tiers);
  }

  removeEarlyCheckInTier(index: number): void {
    const tiers = this.earlyCheckInTiers().map(t => ({ ...t }));
    if (tiers.length <= 1) return;
    const checkIn = this.form.get('checkInTime')?.value || '14:00';
    const earliest = this.earliestAllowedCheckInTime() || '06:00';
    tiers.splice(index, 1);
    tiers[0].fromTime = earliest;
    for (let i = 1; i < tiers.length; i++) {
      tiers[i].fromTime = tiers[i - 1].toTime;
    }
    tiers[tiers.length - 1].toTime = checkIn;
    this.earlyCheckInTiers.set(tiers);
  }

  hasEarlyCheckInValidationError(): boolean {
    if (!this.allowEarlyCheckIn()) return false;
    const checkIn = this.form.get('checkInTime')?.value || '14:00';
    const earliest = this.earliestAllowedCheckInTime() || '06:00';
    const tiers = this.earlyCheckInTiers();
    if (this.toMinutes(earliest) >= this.toMinutes(checkIn) || tiers.length === 0) {
      return true;
    }
    if (tiers[0].fromTime !== earliest || tiers[tiers.length - 1].toTime !== checkIn) {
      return true;
    }
    for (let i = 0; i < tiers.length; i++) {
      const t = tiers[i];
      if (this.toMinutes(t.fromTime) >= this.toMinutes(t.toTime)) return true;
      if (i > 0 && tiers[i - 1].toTime !== t.fromTime) return true;
      if (t.feeType === EarlyCheckInFeeType.Free && t.feeValue !== 0) return true;
      if (t.feeType === EarlyCheckInFeeType.PercentageOfFirstNight && (t.feeValue < 0 || t.feeValue > 100)) return true;
      if (t.feeType === EarlyCheckInFeeType.FixedPerRoom && t.feeValue < 0) return true;
    }
    return false;
  }

  getEarlyCheckInTimelineSummary(): string {
    return this.earlyCheckInTiers()
      .map(t => {
        const feeText =
          t.feeType === EarlyCheckInFeeType.Free
            ? '0 ₫'
            : t.feeType === EarlyCheckInFeeType.PercentageOfFirstNight
              ? `${t.feeValue}%`
              : `${t.feeValue.toLocaleString('vi-VN')} ₫`;
        return `${t.fromTime}–${t.toTime} (${feeText})`;
      })
      .join('  →  ');
  }

  private buildFallbackTiers(earliest: string, checkIn: string): EarlyCheckInFeeTierDto[] {
    const startM = this.toMinutes(earliest);
    const endM = this.toMinutes(checkIn);
    if (endM <= startM) return [];
    const splitM = this.toMinutes('10:00');
    if (startM < splitM && splitM < endM) {
      return [
        { fromTime: earliest, toTime: '10:00', feeType: EarlyCheckInFeeType.PercentageOfFirstNight, feeValue: 50 },
        { fromTime: '10:00', toTime: checkIn, feeType: EarlyCheckInFeeType.PercentageOfFirstNight, feeValue: 25 },
      ];
    }
    return [
      { fromTime: earliest, toTime: checkIn, feeType: EarlyCheckInFeeType.PercentageOfFirstNight, feeValue: 25 },
    ];
  }

  private toMinutes(hm: string): number {
    const parts = (hm || '00:00').split(':').map(Number);
    if (parts.length < 2 || parts.some(n => Number.isNaN(n))) return 0;
    return parts[0] * 60 + parts[1];
  }

  private fromMinutes(total: number): string {
    const clamped = Math.max(0, Math.min(23 * 60 + 59, total));
    const h = Math.floor(clamped / 60);
    const m = clamped % 60;
    return `${String(h).padStart(2, '0')}:${String(m).padStart(2, '0')}`;
  }

  saveProfile(): void {
    const hotelId = this.propertyService.currentHotelId();
    if (this.form.invalid || !hotelId) return;

    if (this.doesBufferExceedStandardGap() && !this.confirmExceedStandardGap()) {
      this.errorMessage.set(
        this.localization.instant(
          'Frontdesk:BufferExceedWarningDesc',
          String(this.getTurnoverBufferValue()),
          String(this.getStandardGapMinutes())
        )
      );
      return;
    }

    if (this.hasEarlyCheckInValidationError()) {
      const checkInLabel = this.form.get('checkInTime')?.value || '14:00';
      this.errorMessage.set(
        this.localization.instant('Manager:HotelProfile:TierValidationError', checkInLabel)
      );
      return;
    }

    this.isSaving.set(true);
    this.successMessage.set(null);
    this.errorMessage.set(null);

    const val = this.form.getRawValue();
    const rawCheckIn = val.checkInTime || '14:00';
    const rawCheckOut = val.checkOutTime || '12:00';
    const checkIn = rawCheckIn.length === 5 ? `${rawCheckIn}:00` : rawCheckIn;
    const checkOut = rawCheckOut.length === 5 ? `${rawCheckOut}:00` : rawCheckOut;
    const rawEarliest = this.earliestAllowedCheckInTime() || '06:00';
    const earliest = rawEarliest.length === 5 ? `${rawEarliest}:00` : rawEarliest;

    const input: UpdateManagerHotelProfileDto = {
      hotelId,
      address: val.address || '',
      city: val.city || '',
      phone: val.phone || '',
      email: val.email || '',
      standardCheckInTime: checkIn,
      standardCheckOutTime: checkOut,
      turnoverBufferMinutes: Number(val.turnoverBufferMinutes ?? 60),
      confirmExceedStandardGap: this.confirmExceedStandardGap(),
      allowEarlyCheckIn: this.allowEarlyCheckIn(),
      earliestAllowedCheckInTime: earliest,
      earlyCheckInTiers: this.earlyCheckInTiers().map(t => ({
        fromTime: t.fromTime.substring(0, 5),
        toTime: t.toTime.substring(0, 5),
        feeType: Number(t.feeType) as EarlyCheckInFeeType,
        feeValue: t.feeType === EarlyCheckInFeeType.Free ? 0 : Number(t.feeValue ?? 0),
      })),
      autoNoShowEnabled: this.autoNoShowEnabled(),
      noShowCutoffTime: `${(this.noShowCutoffTime() || '23:59').substring(0, 5)}:00`,
      noShowCutoffNextDay: this.noShowCutoffNextDay(),
      description: val.description || undefined,
      amenitiesJson: JSON.stringify(Array.from(this.selectedAmenities)),
      houseRules: val.houseRules || undefined,
    };

    this.profileService.update(input).subscribe({
      next: updated => {
        this.profile.set(updated);
        if (updated.images) {
          this.images.set(updated.images);
        }
        if (updated.earlyCheckInTiers) {
          this.earlyCheckInTiers.set(updated.earlyCheckInTiers);
        }
        if (updated.allowEarlyCheckIn !== undefined) {
          this.allowEarlyCheckIn.set(updated.allowEarlyCheckIn);
        }
        if (updated.earliestAllowedCheckInTime) {
          this.earliestAllowedCheckInTime.set(updated.earliestAllowedCheckInTime.substring(0, 5));
        }
        if (updated.autoNoShowEnabled !== undefined) {
          this.autoNoShowEnabled.set(updated.autoNoShowEnabled);
        }
        if (updated.noShowCutoffTime) {
          this.noShowCutoffTime.set(updated.noShowCutoffTime.substring(0, 5));
        }
        if (updated.noShowCutoffNextDay !== undefined) {
          this.noShowCutoffNextDay.set(updated.noShowCutoffNextDay);
        }
        this.loadCheckOutPolicy(hotelId);
        this.isSaving.set(false);
        this.showSuccess(this.localization.instant('Toastr:OperationSuccessful'));
      },
      error: err => {
        this.isSaving.set(false);
        this.errorMessage.set(err.error?.error?.message || this.localization.instant('Toastr:OperationFailed'));
      },
    });
  }

  // ==================== HOTEL IMAGES (CLOUDINARY) ====================

  openAddImageModal(): void {
    this.editingImage.set(null);
    this.selectedFile.set(null);
    this.previewUrl.set(null);
    this.modalError.set(null);
    this.imageCaption = '';
    this.imageIsPrimary = this.images().length === 0;
    this.isImageModalOpen.set(true);
  }

  openEditImageModal(img: HotelImageDto): void {
    this.editingImage.set(img);
    this.selectedFile.set(null);
    this.previewUrl.set(img.url);
    this.modalError.set(null);
    this.imageCaption = img.caption || '';
    this.imageIsPrimary = img.isPrimary;
    this.isImageModalOpen.set(true);
  }

  closeImageModal(): void {
    if (this.isImageBusy()) return;
    this.revokeObjectPreview();
    this.isImageModalOpen.set(false);
    this.editingImage.set(null);
    this.selectedFile.set(null);
    this.previewUrl.set(null);
    this.modalError.set(null);
  }

  onFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    if (file) {
      this.handlePickedFile(file);
    }
    input.value = '';
  }

  onDragOver(event: DragEvent): void {
    event.preventDefault();
    event.stopPropagation();
    this.isDraggingOver.set(true);
  }

  onDragLeave(event: DragEvent): void {
    event.preventDefault();
    event.stopPropagation();
    this.isDraggingOver.set(false);
  }

  onDropFile(event: DragEvent): void {
    event.preventDefault();
    event.stopPropagation();
    this.isDraggingOver.set(false);
    const file = event.dataTransfer?.files?.[0];
    if (file) {
      this.handlePickedFile(file);
    }
  }

  private handlePickedFile(file: File): void {
    this.modalError.set(null);

    if (!ALLOWED_MIME_TYPES.includes(file.type)) {
      this.modalError.set('Chỉ hỗ trợ định dạng ảnh JPG, PNG, WEBP hoặc GIF.');
      return;
    }

    if (file.size > MAX_IMAGE_SIZE_BYTES) {
      this.modalError.set('Dung lượng ảnh tối đa là 10MB.');
      return;
    }

    this.revokeObjectPreview();
    this.selectedFile.set(file);
    this.previewUrl.set(URL.createObjectURL(file));
  }

  private revokeObjectPreview(): void {
    const current = this.previewUrl();
    if (current && current.startsWith('blob:')) {
      URL.revokeObjectURL(current);
    }
  }

  submitImageModal(): void {
    const hotelId = this.propertyService.currentHotelId();
    if (!hotelId || this.isImageBusy()) return;

    const editing = this.editingImage();
    const file = this.selectedFile();

    if (!editing && !file) {
      this.modalError.set('Vui lòng chọn tệp ảnh để tải lên.');
      return;
    }

    this.isImageBusy.set(true);
    this.modalError.set(null);
    this.errorMessage.set(null);

    if (!editing && file) {
      this.profileService.uploadImage(hotelId, file, this.imageCaption, this.imageIsPrimary).subscribe({
        next: () => {
          this.isImageBusy.set(false);
          this.closeImageModal();
          this.refreshImages(hotelId, 'Đã tải ảnh lên Cloudinary thành công!');
        },
        error: err => {
          this.isImageBusy.set(false);
          this.modalError.set(err.error?.error?.message || 'Không thể tải ảnh lên Cloudinary.');
        },
      });
      return;
    }

    if (editing && file) {
      // Replace existing Cloudinary image file + update metadata
      this.profileService
        .replaceImage(hotelId, editing.id, file, this.imageCaption, this.imageIsPrimary)
        .subscribe({
          next: () => {
            this.isImageBusy.set(false);
            this.closeImageModal();
            this.refreshImages(hotelId, 'Đã cập nhật ảnh thành công!');
          },
          error: err => {
            this.isImageBusy.set(false);
            this.modalError.set(err.error?.error?.message || 'Không thể thay thế ảnh.');
          },
        });
      return;
    }

    if (editing) {
      // Update caption / primary flag only
      this.profileService
        .updateImage(hotelId, editing.id, {
          caption: this.imageCaption,
          isPrimary: this.imageIsPrimary,
          sortOrder: editing.sortOrder,
        })
        .subscribe({
          next: () => {
            this.isImageBusy.set(false);
            this.closeImageModal();
            this.refreshImages(hotelId, 'Đã cập nhật thông tin ảnh thành công!');
          },
          error: err => {
            this.isImageBusy.set(false);
            this.modalError.set(err.error?.error?.message || 'Không thể cập nhật thông tin ảnh.');
          },
        });
    }
  }

  setPrimaryImage(img: HotelImageDto): void {
    const hotelId = this.propertyService.currentHotelId();
    if (!hotelId || img.isPrimary || this.isImageBusy()) return;

    this.isImageBusy.set(true);
    this.errorMessage.set(null);

    this.profileService
      .updateImage(hotelId, img.id, {
        caption: img.caption || undefined,
        isPrimary: true,
        sortOrder: img.sortOrder,
      })
      .subscribe({
        next: () => {
          this.isImageBusy.set(false);
          this.refreshImages(hotelId, 'Đã đặt làm ảnh đại diện khách sạn!');
        },
        error: err => {
          this.isImageBusy.set(false);
          this.errorMessage.set(err.error?.error?.message || 'Không thể đặt ảnh đại diện.');
        },
      });
  }

  moveImage(index: number, direction: -1 | 1): void {
    const hotelId = this.propertyService.currentHotelId();
    const list = [...this.images()];
    const targetIndex = index + direction;
    if (!hotelId || targetIndex < 0 || targetIndex >= list.length || this.isImageBusy()) return;

    const [moved] = list.splice(index, 1);
    list.splice(targetIndex, 0, moved);
    this.images.set(list);

    this.isImageBusy.set(true);
    this.profileService
      .reorderImages({
        hotelId,
        imageIds: list.map(i => i.id),
      })
      .subscribe({
        next: ordered => {
          this.images.set(ordered);
          this.isImageBusy.set(false);
        },
        error: err => {
          this.isImageBusy.set(false);
          this.errorMessage.set(err.error?.error?.message || 'Không thể sắp xếp thứ tự ảnh.');
          this.refreshImages(hotelId);
        },
      });
  }

  confirmDeleteImage(img: HotelImageDto): void {
    this.deletingImage.set(img);
  }

  cancelDeleteImage(): void {
    if (this.isImageBusy()) return;
    this.deletingImage.set(null);
  }

  executeDeleteImage(): void {
    const hotelId = this.propertyService.currentHotelId();
    const target = this.deletingImage();
    if (!hotelId || !target || this.isImageBusy()) return;

    this.isImageBusy.set(true);
    this.errorMessage.set(null);

    this.profileService.deleteImage(hotelId, target.id).subscribe({
      next: () => {
        this.isImageBusy.set(false);
        this.deletingImage.set(null);
        this.refreshImages(hotelId, 'Đã xóa ảnh thành công!');
      },
      error: err => {
        this.isImageBusy.set(false);
        this.deletingImage.set(null);
        this.errorMessage.set(err.error?.error?.message || 'Không thể xóa ảnh.');
      },
    });
  }

  openLightbox(img: HotelImageDto): void {
    this.lightboxImage.set(img);
  }

  closeLightbox(): void {
    this.lightboxImage.set(null);
  }

  private refreshImages(hotelId: string, toastMessage?: string): void {
    this.profileService.get(hotelId).subscribe({
      next: p => {
        this.profile.set(p);
        this.images.set(p.images || []);
        if (toastMessage) {
          this.showSuccess(toastMessage);
        }
      },
    });
  }

  loadCheckOutPolicy(hotelId: string): void {
    this.profileService.getCheckOutPolicy(hotelId).subscribe({
      next: p => {
        this.standardCheckOutTimeValue.set(p.standardCheckOutTime || '12:00');
        this.checkOutGraceMinutes.set(p.checkOutGraceMinutes ?? 15);
        this.checkOutAlertLeadMinutes.set(p.checkOutAlertLeadMinutes ?? 60);
        this.allowLateCheckOut.set(p.allowLateCheckOut ?? true);
        this.latestAllowedCheckOutTime.set(p.latestAllowedCheckOutTime || '21:00');
        this.lateCheckOutTiers.set(p.lateCheckOutTiers || []);
        this.earlyCheckOutPenaltyType.set(p.earlyCheckOutPenaltyType ?? EarlyCheckOutPenaltyType.Free);
        this.earlyCheckOutPenaltyValue.set(p.earlyCheckOutPenaltyValue ?? 0);
      },
    });
  }

  onLatestCheckOutTimeChanged(val: string): void {
    if (!val) return;
    this.latestAllowedCheckOutTime.set(val);
    const stdMins = this.toMinutes(this.standardCheckOutTimeValue() || '12:00');
    const latestMins = this.toMinutes(val);
    const tiers = this.lateCheckOutTiers()
      .map(t => ({ ...t }))
      .filter(t => this.toMinutes(t.fromTime) < latestMins);

    if (tiers.length === 0 && latestMins > stdMins) {
      tiers.push({
        fromTime: this.standardCheckOutTimeValue() || '12:00',
        toTime: val,
        feeType: LateCheckOutFeeType.PercentageOfLastNight,
        feeValue: 50,
      });
    } else if (tiers.length > 0) {
      tiers[0].fromTime = this.standardCheckOutTimeValue() || '12:00';
      tiers[tiers.length - 1].toTime = val;
    }
    this.lateCheckOutTiers.set(tiers);
  }

  getLateTierToTimeOptions(idx: number): SelectOption[] {
    const tiers = this.lateCheckOutTiers();
    const current = tiers[idx];
    if (!current) return [];
    const minMins = this.toMinutes(current.fromTime) + 15;
    const maxMins =
      idx < tiers.length - 1
        ? this.toMinutes(tiers[idx + 1].toTime) - 15
        : this.toMinutes(this.latestAllowedCheckOutTime() || '21:00');
    return this.timeSlotOptions.filter(opt => {
      const m = this.toMinutes(opt.value);
      return m >= minMins && m <= maxMins;
    });
  }

  addLateCheckOutTier(): void {
    const tiers = this.lateCheckOutTiers().map(t => ({ ...t }));
    if (tiers.length >= 12) return;
    const std = this.standardCheckOutTimeValue() || '12:00';
    const latest = this.latestAllowedCheckOutTime() || '21:00';
    if (tiers.length === 0) {
      this.lateCheckOutTiers.set([
        { fromTime: std, toTime: latest, feeType: LateCheckOutFeeType.PercentageOfLastNight, feeValue: 50 },
      ]);
      return;
    }

    const last = tiers[tiers.length - 1];
    const fromM = this.toMinutes(last.fromTime);
    const toM = this.toMinutes(last.toTime);
    if (toM - fromM < 30) return;

    const midM = Math.floor((fromM + toM) / 30) * 15;
    const midHm = `${String(Math.floor(midM / 60)).padStart(2, '0')}:${String(midM % 60).padStart(2, '0')}`;
    const prevEnd = last.toTime;
    last.toTime = midHm;
    tiers.push({
      fromTime: midHm,
      toTime: prevEnd,
      feeType: LateCheckOutFeeType.PercentageOfLastNight,
      feeValue: 100,
    });
    this.lateCheckOutTiers.set(tiers);
  }

  removeLateCheckOutTier(idx: number): void {
    const tiers = this.lateCheckOutTiers().map(t => ({ ...t }));
    if (tiers.length <= 1 || idx < 0 || idx >= tiers.length) return;
    tiers.splice(idx, 1);
    const std = this.standardCheckOutTimeValue() || '12:00';
    const latest = this.latestAllowedCheckOutTime() || '21:00';
    tiers[0].fromTime = std;
    for (let i = 1; i < tiers.length; i++) {
      tiers[i].fromTime = tiers[i - 1].toTime;
    }
    tiers[tiers.length - 1].toTime = latest;
    this.lateCheckOutTiers.set(tiers);
  }

  getLateCheckOutTimelineSummary(): string {
    return this.lateCheckOutTiers()
      .map(t => {
        const val =
          t.feeType === LateCheckOutFeeType.Free
            ? this.localization.instant('Manager:HotelProfile:LateCheckOutFeeTypeFree')
            : t.feeType === LateCheckOutFeeType.PercentageOfLastNight
            ? `${t.feeValue}%`
            : `${Number(t.feeValue || 0).toLocaleString('vi-VN')} ₫`;
        return `${t.fromTime}–${t.toTime}: ${val}`;
      })
      .join('  |  ');
  }

  updateLateTier(idx: number, patch: Partial<LateCheckOutFeeTierDto>): void {
    const tiers = this.lateCheckOutTiers().map(t => ({ ...t }));
    if (!tiers[idx]) return;
    tiers[idx] = { ...tiers[idx], ...patch };
    if (patch.feeType === LateCheckOutFeeType.Free) {
      tiers[idx].feeValue = 0;
    }
    if (patch.toTime && idx < tiers.length - 1) {
      tiers[idx + 1].fromTime = patch.toTime;
    }
    this.lateCheckOutTiers.set(tiers);
  }

  saveCheckOutPolicy(): void {
    const hotelId = this.propertyService.currentHotelId();
    if (!hotelId || this.isSavingCheckOutPolicy()) return;

    const std = this.standardCheckOutTimeValue() || '12:00';
    const latest = this.latestAllowedCheckOutTime() || '21:00';
    const normalizedTiers = this.lateCheckOutTiers().map(t => ({ ...t }));
    if (normalizedTiers.length > 0) {
      normalizedTiers[0].fromTime = std;
      normalizedTiers[normalizedTiers.length - 1].toTime = latest;
    }

    this.isSavingCheckOutPolicy.set(true);
    this.errorMessage.set(null);
    this.profileService
      .updateCheckOutPolicy(hotelId, {
        checkOutGraceMinutes: Number(this.checkOutGraceMinutes()),
        checkOutAlertLeadMinutes: Number(this.checkOutAlertLeadMinutes()),
        allowLateCheckOut: this.allowLateCheckOut(),
        latestAllowedCheckOutTime: latest,
        lateCheckOutTiers: normalizedTiers,
        earlyCheckOutPenaltyType: this.earlyCheckOutPenaltyType(),
        earlyCheckOutPenaltyValue:
          this.earlyCheckOutPenaltyType() === EarlyCheckOutPenaltyType.PercentageOfUnusedNights
            ? Number(this.earlyCheckOutPenaltyValue())
            : 0,
      })
      .subscribe({
        next: res => {
          this.isSavingCheckOutPolicy.set(false);
          this.lateCheckOutTiers.set(res.lateCheckOutTiers || []);
          this.showSuccess(this.localization.instant('Manager:HotelProfile:SaveCheckOutPolicySuccess'));
        },
        error: err => {
          this.isSavingCheckOutPolicy.set(false);
          this.errorMessage.set(err?.error?.error?.message || this.localization.instant('Common:Error'));
        },
      });
  }

  private showSuccess(message: string): void {
    this.successMessage.set(message);
    setTimeout(() => {
      if (this.successMessage() === message) {
        this.successMessage.set(null);
      }
    }, 4000);
  }
}
