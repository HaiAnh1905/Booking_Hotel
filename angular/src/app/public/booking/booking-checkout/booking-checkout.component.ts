import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  HostListener,
  OnInit,
  computed,
  inject,
  signal,
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormArray, FormBuilder, FormGroup, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterModule } from '@angular/router';
import { LocalizationPipe, LocalizationService, SessionStateService } from '@abp/ng.core';
import { BhLoadingSpinnerComponent } from '../../../shared/components/loading-spinner/bh-loading-spinner.component';
import { BhEmptyStateComponent } from '../../../shared/components/empty-state/bh-empty-state.component';
import { BhSearchableSelectComponent, SelectOption } from '../../../shared/components/searchable-select/bh-searchable-select.component';
import { BhToastrService } from '../../../shared/components/toastr/bh-toastr.service';
import {
  BookingPaymentPolicy,
  CheckoutSelectionState,
  CreateCustomerBookingInput,
  CustomerBookingCheckoutContextDto,
} from '../../models/customer-booking.models';
import { PublicRatePaymentPolicy, PublicRatePlanQuoteDto } from '../../models/public-hotel.models';
import { CustomerBookingService } from '../../services/customer-booking.service';
import { BookingCheckoutSessionService } from '../../services/booking-checkout-session.service';
import { PublicHotelService } from '../../services/public-hotel.service';

interface CheckoutCalendarDayCell {
  dateStr: string;
  dayNumber: number;
  isCurrentMonth: boolean;
  isToday: boolean;
  isDisabled: boolean;
  isSunday: boolean;
}

interface CheckoutCalendarMonthView {
  year: number;
  monthIndex: number;
  label: string;
  weeks: CheckoutCalendarDayCell[][];
}

@Component({
  selector: 'app-booking-checkout',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    ReactiveFormsModule,
    RouterModule,
    LocalizationPipe,
    BhLoadingSpinnerComponent,
    BhEmptyStateComponent,
    BhSearchableSelectComponent,
  ],
  templateUrl: './booking-checkout.component.html',
  styleUrls: ['./booking-checkout.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BookingCheckoutComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly localization = inject(LocalizationService);
  private readonly toastr = inject(BhToastrService);
  private readonly bookingService = inject(CustomerBookingService);
  private readonly checkoutSession = inject(BookingCheckoutSessionService);
  private readonly publicHotelService = inject(PublicHotelService);
  private readonly sessionState = inject(SessionStateService);
  private readonly elementRef = inject(ElementRef);

  readonly PaymentPolicy = BookingPaymentPolicy;
  readonly PublicRatePaymentPolicy = PublicRatePaymentPolicy;

  readonly step = signal<'info' | 'review'>('info');
  readonly isLoading = signal<boolean>(true);
  readonly isSubmitting = signal<boolean>(false);
  readonly invalidSession = signal<boolean>(false);
  readonly errorMessage = signal<string | null>(null);
  readonly priceChangedNotice = signal<boolean>(false);
  readonly context = signal<CustomerBookingCheckoutContextDto | null>(null);
  readonly showDailyBreakdown = signal<boolean>(false);
  readonly availableRatePlans = signal<PublicRatePlanQuoteDto[]>([]);
  readonly isChangingRatePlan = signal<boolean>(false);
  readonly isSwitchingRatePlan = signal<boolean>(false);

  // Inline stay date editing (Custom Dual-Month Calendar)
  readonly isChangingDates = signal<boolean>(false);
  readonly isUpdatingDates = signal<boolean>(false);
  readonly editCheckInDate = signal<string>('');
  readonly editCheckOutDate = signal<string>('');
  readonly dateChangeError = signal<string | null>(null);
  readonly minCheckInDate = this.formatLocalIsoDate(new Date());
  readonly calSelectingStage = signal<'checkIn' | 'checkOut'>('checkIn');
  readonly calHoveredDate = signal<string | null>(null);
  readonly calBaseMonth = signal<{ year: number; monthIndex: number }>({
    year: new Date().getFullYear(),
    monthIndex: new Date().getMonth(),
  });

  readonly calWeekdayHeaders = computed<string[]>(() => {
    const lang = (this.sessionState.getLanguage() || 'vi').toLowerCase();
    return lang.startsWith('vi')
      ? ['Thứ 2', 'Thứ 3', 'Thứ 4', 'Thứ 5', 'Thứ 6', 'Thứ 7', 'CN']
      : ['Mo', 'Tu', 'We', 'Th', 'Fr', 'Sa', 'Su'];
  });

  readonly calCanGoPrev = computed<boolean>(() => {
    const base = this.calBaseMonth();
    const now = new Date();
    return base.year > now.getFullYear() || (base.year === now.getFullYear() && base.monthIndex > now.getMonth());
  });

  readonly calMonths = computed<CheckoutCalendarMonthView[]>(() => {
    const base = this.calBaseMonth();
    const lang = (this.sessionState.getLanguage() || 'vi').toLowerCase();
    const locale = lang.startsWith('vi') ? 'vi-VN' : 'en-US';
    const nextDate = new Date(base.year, base.monthIndex + 1, 1);
    return [
      this.buildCalendarMonthView(base.year, base.monthIndex, locale),
      this.buildCalendarMonthView(nextDate.getFullYear(), nextDate.getMonth(), locale),
    ];
  });

  readonly editSelectedNights = computed<number>(() => {
    const ci = this.editCheckInDate();
    const co = this.editCheckOutDate();
    return ci && co && co > ci ? this.diffDaysIso(ci, co) : 0;
  });

  readonly arrivalTimeOptions: SelectOption[] = this.buildQuarterHourOptions();
  readonly arrivalToOptions = signal<SelectOption[]>(this.arrivalTimeOptions);

  private buildQuarterHourOptions(): SelectOption[] {
    const opts: SelectOption[] = [];
    for (let h = 0; h < 24; h++) {
      for (const m of [0, 15, 30, 45]) {
        const hh = String(h).padStart(2, '0');
        const mm = String(m).padStart(2, '0');
        const val = `${hh}:${mm}`;
        opts.push({ value: val, label: val });
      }
    }
    return opts;
  }

  onArrivalFromChange(fromVal: string): void {
    const from = (fromVal || '').trim();
    if (!from) {
      this.arrivalToOptions.set(this.arrivalTimeOptions);
      return;
    }

    const filtered = this.arrivalTimeOptions.filter(o => o.value > from);
    this.arrivalToOptions.set(filtered);

    const curTo = (this.form.get('estimatedArrivalTo')?.value || '').trim();
    if (curTo && curTo <= from) {
      this.form.get('estimatedArrivalTo')?.setValue('');
    }
  }

  private selection: CheckoutSelectionState | null = null;
  private idempotencyKey = this.createUuid();

  readonly form = this.fb.group({
    bookerFullName: ['', [Validators.required, Validators.maxLength(128)]],
    bookerEmail: ['', [Validators.required, Validators.email, Validators.maxLength(128)]],
    bookerPhone: ['', [Validators.required, Validators.pattern(/^[0-9+\-\s()]{8,20}$/), Validators.maxLength(32)]],
    bookerCountry: ['', [Validators.maxLength(128)]],
    isBookingForSomeoneElse: [false],
    roomGuests: this.fb.array<FormGroup>([]),
    extraBed: [false],
    nonSmokingRoom: [false],
    earlyCheckIn: [false],
    estimatedArrivalFrom: [''],
    estimatedArrivalTo: [''],
    notes: ['', [Validators.maxLength(1500)]],
    acceptedBookingTerms: [false],
    acceptedCancellationAndPaymentPolicy: [false],
  });

  get roomGuestsArray(): FormArray<FormGroup> {
    return this.form.get('roomGuests') as FormArray<FormGroup>;
  }

  get isBookingForSomeoneElse(): boolean {
    return !!this.form.get('isBookingForSomeoneElse')?.value;
  }

  get formattedArrivalRange(): string {
    const from = (this.form.get('estimatedArrivalFrom')?.value || '').trim();
    const to = (this.form.get('estimatedArrivalTo')?.value || '').trim();
    if (from && to) return `${from} - ${to}`;
    return from || to;
  }

  ngOnInit(): void {
    const query = this.route.snapshot.queryParamMap;
    const fromQuery: CheckoutSelectionState | null =
      query.get('hotelId') && query.get('roomTypeId') && query.get('checkIn') && query.get('checkOut')
        ? {
            hotelId: query.get('hotelId')!,
            roomTypeId: query.get('roomTypeId')!,
            ratePlanId: query.get('ratePlanId') || null,
            checkInDate: query.get('checkIn')!,
            checkOutDate: query.get('checkOut')!,
            adults: Math.max(1, Number(query.get('adults')) || 2),
            children: Math.max(0, Number(query.get('children')) || 0),
            rooms: Math.max(1, Number(query.get('rooms')) || 1),
          }
        : null;

    this.selection = fromQuery ?? this.checkoutSession.load();
    if (!this.selection) {
      this.invalidSession.set(true);
      this.isLoading.set(false);
      return;
    }

    this.checkoutSession.save(this.selection);
    this.loadCheckoutContext(this.selection, true);
    this.loadAvailableRatePlans(this.selection);
  }

  private loadAvailableRatePlans(sel: CheckoutSelectionState): void {
    this.publicHotelService
      .getDetail(sel.hotelId, {
        checkInDate: sel.checkInDate,
        checkOutDate: sel.checkOutDate,
        guests: sel.adults + sel.children,
        rooms: sel.rooms,
      })
      .subscribe({
        next: hotel => {
          const roomType = (hotel.roomTypes || []).find(rt => rt.id === sel.roomTypeId);
          const selectable = (roomType?.ratePlans || []).filter(rp => rp.isAvailableForSelection);
          this.availableRatePlans.set(selectable);
        },
        error: () => {
          this.availableRatePlans.set([]);
        },
      });
  }

  isSelectedRatePlan(plan: PublicRatePlanQuoteDto): boolean {
    const curQuote = this.context()?.quote;
    if (!curQuote) return false;
    return (plan.ratePlanId || null) === (curQuote.ratePlanId || null) && plan.ratePlanCode === curQuote.ratePlanCode;
  }

  toggleChangeRatePlan(): void {
    this.isChangingRatePlan.set(!this.isChangingRatePlan());
  }

  @HostListener('document:click', ['$event'])
  onDocumentClick(event: MouseEvent): void {
    if (!this.isChangingDates()) return;
    const target = event.target as HTMLElement | null;
    if (target && !target.closest('.bh-stay-summary-box')) {
      this.isChangingDates.set(false);
      this.calHoveredDate.set(null);
    }
  }

  @HostListener('document:keydown.escape')
  onEscapeKey(): void {
    if (this.isChangingDates()) {
      this.isChangingDates.set(false);
      this.calHoveredDate.set(null);
    }
  }

  toggleChangeDates(): void {
    const next = !this.isChangingDates();
    this.isChangingDates.set(next);
    this.dateChangeError.set(null);
    this.calHoveredDate.set(null);
    if (next && this.selection) {
      const ci = this.selection.checkInDate.split('T')[0];
      const co = this.selection.checkOutDate.split('T')[0];
      this.editCheckInDate.set(ci);
      this.editCheckOutDate.set(co);
      this.calSelectingStage.set('checkIn');
      const parts = ci.split('-').map(Number);
      if (parts.length === 3) {
        this.calBaseMonth.set({ year: parts[0], monthIndex: parts[1] - 1 });
      }
    }
  }

  calPrevMonth(): void {
    if (!this.calCanGoPrev()) return;
    const base = this.calBaseMonth();
    const prev = new Date(base.year, base.monthIndex - 1, 1);
    this.calBaseMonth.set({ year: prev.getFullYear(), monthIndex: prev.getMonth() });
  }

  calNextMonth(): void {
    const base = this.calBaseMonth();
    const next = new Date(base.year, base.monthIndex + 1, 1);
    this.calBaseMonth.set({ year: next.getFullYear(), monthIndex: next.getMonth() });
  }

  onCalDayClick(cell: CheckoutCalendarDayCell): void {
    if (cell.isDisabled || !cell.isCurrentMonth) return;
    this.dateChangeError.set(null);

    if (this.calSelectingStage() === 'checkIn') {
      this.editCheckInDate.set(cell.dateStr);
      const curEnd = this.editCheckOutDate();
      if (!curEnd || curEnd <= cell.dateStr || this.diffDaysIso(cell.dateStr, curEnd) > 30) {
        this.editCheckOutDate.set(this.addDaysIso(cell.dateStr, 1));
      }
      this.calSelectingStage.set('checkOut');
      return;
    }

    const start = this.editCheckInDate();
    if (cell.dateStr <= start) {
      this.editCheckInDate.set(cell.dateStr);
      this.editCheckOutDate.set(this.addDaysIso(cell.dateStr, 1));
      this.calSelectingStage.set('checkOut');
      return;
    }

    if (this.diffDaysIso(start, cell.dateStr) > 30) {
      this.editCheckOutDate.set(this.addDaysIso(start, 30));
    } else {
      this.editCheckOutDate.set(cell.dateStr);
    }

    this.calSelectingStage.set('checkIn');
    this.calHoveredDate.set(null);
  }

  onCalDayHover(cell: CheckoutCalendarDayCell): void {
    if (this.calSelectingStage() === 'checkOut' && !cell.isDisabled && cell.isCurrentMonth) {
      this.calHoveredDate.set(cell.dateStr);
    }
  }

  isCalRangeStart(dateStr: string): boolean {
    return dateStr === this.editCheckInDate();
  }

  isCalRangeEnd(dateStr: string): boolean {
    if (this.calSelectingStage() === 'checkOut') {
      const hovered = this.calHoveredDate();
      if (hovered && hovered > this.editCheckInDate()) {
        return dateStr === hovered;
      }
    }
    return dateStr === this.editCheckOutDate();
  }

  isCalInRange(dateStr: string): boolean {
    const start = this.editCheckInDate();
    let end = this.editCheckOutDate();
    if (this.calSelectingStage() === 'checkOut') {
      const hovered = this.calHoveredDate();
      if (hovered && hovered > start) {
        end = hovered;
      }
    }
    return dateStr > start && dateStr < end;
  }

  private buildCalendarMonthView(year: number, monthIndex: number, locale: string): CheckoutCalendarMonthView {
    const firstOfMonth = new Date(year, monthIndex, 1);
    const lastOfMonth = new Date(year, monthIndex + 1, 0);
    const label = new Intl.DateTimeFormat(locale, { month: 'long', year: 'numeric' }).format(firstOfMonth);

    const startOffset = (firstOfMonth.getDay() + 6) % 7;
    const totalCells = Math.ceil((startOffset + lastOfMonth.getDate()) / 7) * 7;

    const weeks: CheckoutCalendarDayCell[][] = [];
    let currentWeek: CheckoutCalendarDayCell[] = [];

    for (let i = 0; i < totalCells; i++) {
      const dayOffset = i - startOffset;
      const cellDate = new Date(year, monthIndex, 1 + dayOffset);
      const isCurrentMonth = cellDate.getMonth() === monthIndex;
      const dateStr = this.formatLocalIsoDate(cellDate);
      const isPast = dateStr < this.minCheckInDate;

      currentWeek.push({
        dateStr,
        dayNumber: cellDate.getDate(),
        isCurrentMonth,
        isToday: dateStr === this.minCheckInDate,
        isDisabled: !isCurrentMonth || isPast,
        isSunday: cellDate.getDay() === 0,
      });

      if (currentWeek.length === 7) {
        weeks.push(currentWeek);
        currentWeek = [];
      }
    }

    return { year, monthIndex, label, weeks };
  }

  onEditCheckInChange(newCheckIn: string): void {
    this.editCheckInDate.set(newCheckIn);
    this.dateChangeError.set(null);
    if (newCheckIn && (!this.editCheckOutDate() || this.editCheckOutDate() <= newCheckIn)) {
      const nextDay = this.addDaysIso(newCheckIn, 1);
      this.editCheckOutDate.set(nextDay);
    }
  }

  get minEditCheckOutDate(): string {
    const ci = this.editCheckInDate();
    return ci ? this.addDaysIso(ci, 1) : this.addDaysIso(this.minCheckInDate, 1);
  }

  applyNewDates(): void {
    if (!this.selection || this.isUpdatingDates()) return;

    const ci = (this.editCheckInDate() || '').trim();
    const co = (this.editCheckOutDate() || '').trim();

    if (!ci || !co || ci < this.minCheckInDate || co <= ci) {
      this.dateChangeError.set(this.localization.instant('::CustomerBooking:InvalidDateRangeError'));
      return;
    }

    const nights = this.diffDaysIso(ci, co);
    if (nights < 1 || nights > 30) {
      this.dateChangeError.set(this.localization.instant('::CustomerBooking:InvalidDateRangeError'));
      return;
    }

    if (
      ci === this.selection.checkInDate.split('T')[0] &&
      co === this.selection.checkOutDate.split('T')[0]
    ) {
      this.isChangingDates.set(false);
      return;
    }

    const candidateSelection: CheckoutSelectionState = {
      ...this.selection,
      checkInDate: ci,
      checkOutDate: co,
    };

    this.isUpdatingDates.set(true);
    this.dateChangeError.set(null);
    this.errorMessage.set(null);
    this.priceChangedNotice.set(false);

    this.bookingService
      .prepare({
        hotelId: candidateSelection.hotelId,
        roomTypeId: candidateSelection.roomTypeId,
        ratePlanId: candidateSelection.ratePlanId ?? undefined,
        checkInDate: candidateSelection.checkInDate,
        checkOutDate: candidateSelection.checkOutDate,
        adults: candidateSelection.adults,
        children: candidateSelection.children,
        rooms: candidateSelection.rooms,
      })
      .subscribe({
        next: ctx => {
          this.isUpdatingDates.set(false);
          if (!ctx.isAvailable || !ctx.quote) {
            this.dateChangeError.set(
              this.localization.instant('::CustomerBooking:DateUnavailableKeepOld')
            );
            return;
          }

          this.selection = candidateSelection;
          this.checkoutSession.save(candidateSelection);
          this.idempotencyKey = this.createUuid();
          this.context.set(ctx);
          this.isChangingDates.set(false);
          this.form.patchValue({ acceptedCancellationAndPaymentPolicy: false });

          this.router.navigate([], {
            relativeTo: this.route,
            queryParams: {
              checkIn: candidateSelection.checkInDate,
              checkOut: candidateSelection.checkOutDate,
            },
            queryParamsHandling: 'merge',
            replaceUrl: true,
          });

          this.loadAvailableRatePlans(candidateSelection);
          this.toastr.success(
            this.localization.instant('::CustomerBooking:DatesUpdatedSuccess', ctx.nights.toString())
          );
        },
        error: err => {
          this.isUpdatingDates.set(false);
          this.dateChangeError.set(
            err?.error?.error?.message ||
              this.localization.instant('::CustomerBooking:DateUnavailableKeepOld')
          );
        },
      });
  }

  private formatLocalIsoDate(date: Date): string {
    const y = date.getFullYear();
    const m = String(date.getMonth() + 1).padStart(2, '0');
    const d = String(date.getDate()).padStart(2, '0');
    return `${y}-${m}-${d}`;
  }

  private addDaysIso(isoDate: string, days: number): string {
    const parts = isoDate.split('-').map(Number);
    if (parts.length !== 3) return isoDate;
    const dt = new Date(parts[0], parts[1] - 1, parts[2] + days);
    return this.formatLocalIsoDate(dt);
  }

  private diffDaysIso(fromIso: string, toIso: string): number {
    const a = fromIso.split('-').map(Number);
    const b = toIso.split('-').map(Number);
    if (a.length !== 3 || b.length !== 3) return 0;
    const utcA = Date.UTC(a[0], a[1] - 1, a[2]);
    const utcB = Date.UTC(b[0], b[1] - 1, b[2]);
    return Math.round((utcB - utcA) / 86400000);
  }

  switchRatePlan(plan: PublicRatePlanQuoteDto): void {
    if (!this.selection || this.isSwitchingRatePlan() || this.isSelectedRatePlan(plan)) {
      this.isChangingRatePlan.set(false);
      return;
    }

    const updatedSelection: CheckoutSelectionState = {
      ...this.selection,
      ratePlanId: plan.ratePlanId ?? null,
    };

    this.isSwitchingRatePlan.set(true);
    this.errorMessage.set(null);
    this.priceChangedNotice.set(false);

    this.bookingService
      .prepare({
        hotelId: updatedSelection.hotelId,
        roomTypeId: updatedSelection.roomTypeId,
        ratePlanId: updatedSelection.ratePlanId ?? undefined,
        checkInDate: updatedSelection.checkInDate,
        checkOutDate: updatedSelection.checkOutDate,
        adults: updatedSelection.adults,
        children: updatedSelection.children,
        rooms: updatedSelection.rooms,
      })
      .subscribe({
        next: ctx => {
          this.selection = updatedSelection;
          this.checkoutSession.save(updatedSelection);
          this.idempotencyKey = this.createUuid();
          this.context.set(ctx);
          this.isChangingRatePlan.set(false);
          this.isSwitchingRatePlan.set(false);
          this.form.patchValue({ acceptedCancellationAndPaymentPolicy: false });

          this.router.navigate([], {
            relativeTo: this.route,
            queryParams: { ratePlanId: updatedSelection.ratePlanId || null },
            queryParamsHandling: 'merge',
            replaceUrl: true,
          });

          this.toastr.success(
            this.localization.instant('::CustomerBooking:RatePlanSwitched', plan.ratePlanName)
          );
        },
        error: err => {
          this.isSwitchingRatePlan.set(false);
          this.toastr.error(
            err?.error?.error?.message || this.localization.instant('::PublicDiscovery:LoadError')
          );
        },
      });
  }

  private loadCheckoutContext(sel: CheckoutSelectionState, prefillForm: boolean): void {
    this.isLoading.set(true);
    this.errorMessage.set(null);

    this.bookingService
      .prepare({
        hotelId: sel.hotelId,
        roomTypeId: sel.roomTypeId,
        ratePlanId: sel.ratePlanId ?? undefined,
        checkInDate: sel.checkInDate,
        checkOutDate: sel.checkOutDate,
        adults: sel.adults,
        children: sel.children,
        rooms: sel.rooms,
      })
      .subscribe({
        next: ctx => {
          this.context.set(ctx);
          if (!ctx.isAvailable || !ctx.quote) {
            this.errorMessage.set(this.localization.instant('::BookingHotel:RoomNoLongerAvailable'));
          }

          if (prefillForm) {
            this.form.patchValue({
              bookerFullName: ctx.prefillBooker?.fullName || '',
              bookerEmail: ctx.prefillBooker?.email || '',
              bookerPhone: ctx.prefillBooker?.phone || '',
            });
            this.rebuildRoomGuestsFormArray(ctx.rooms);
          }

          this.isLoading.set(false);
        },
        error: err => {
          this.isLoading.set(false);
          const msg = err?.error?.error?.message;
          if (err?.status === 404) {
            this.invalidSession.set(true);
          } else {
            this.errorMessage.set(msg || this.localization.instant('::PublicDiscovery:LoadError'));
          }
        },
      });
  }

  private rebuildRoomGuestsFormArray(roomsCount: number): void {
    const arr = this.roomGuestsArray;
    arr.clear();
    const count = Math.max(1, Math.min(10, roomsCount));
    for (let i = 1; i <= count; i++) {
      arr.push(
        this.fb.group({
          roomIndex: [i],
          guestFullName: ['', [Validators.maxLength(128)]],
          guestNationality: ['', [Validators.maxLength(128)]],
          guestContactInfo: ['', [Validators.maxLength(128)]],
        })
      );
    }
    this.updateGuestValidators();
  }

  onBookingForChange(forSomeoneElse: boolean): void {
    this.form.get('isBookingForSomeoneElse')?.setValue(forSomeoneElse);
    this.updateGuestValidators();
  }

  private updateGuestValidators(): void {
    const forOther = this.isBookingForSomeoneElse;
    const room1 = this.roomGuestsArray.at(0);
    if (!room1) return;
    const nameCtrl = room1.get('guestFullName');
    if (forOther) {
      nameCtrl?.setValidators([Validators.required, Validators.maxLength(128)]);
    } else {
      nameCtrl?.setValidators([Validators.maxLength(128)]);
    }
    nameCtrl?.updateValueAndValidity();
  }

  continueToReview(): void {
    this.errorMessage.set(null);
    this.priceChangedNotice.set(false);
    this.updateGuestValidators();

    // Validate Step 5 fields
    const step5Controls = ['bookerFullName', 'bookerEmail', 'bookerPhone', 'bookerCountry', 'roomGuests'];
    let hasError = false;
    for (const key of step5Controls) {
      const ctrl = this.form.get(key);
      ctrl?.markAllAsTouched();
      if (ctrl?.invalid) {
        hasError = true;
      }
    }

    if (hasError) {
      this.toastr.warning('::Common:FieldRequired', '::Toastr:Warning');
      return;
    }

    const ctx = this.context();
    if (!ctx || !ctx.isAvailable || !ctx.quote) {
      this.errorMessage.set(this.localization.instant('::BookingHotel:RoomNoLongerAvailable'));
      return;
    }

    this.step.set('review');
    if (typeof window !== 'undefined') {
      window.scrollTo({ top: 0, behavior: 'smooth' });
    }
  }

  backToInformation(): void {
    this.errorMessage.set(null);
    this.priceChangedNotice.set(false);
    this.step.set('info');
    if (typeof window !== 'undefined') {
      window.scrollTo({ top: 0, behavior: 'smooth' });
    }
  }

  confirmBooking(): void {
    const ctx = this.context();
    if (!ctx || !ctx.quote || !this.selection || this.isSubmitting()) return;

    const val = this.form.getRawValue();
    if (!val.acceptedBookingTerms || !val.acceptedCancellationAndPaymentPolicy) {
      this.errorMessage.set(this.localization.instant('::CustomerBooking:TermsRequiredError'));
      return;
    }

    this.isSubmitting.set(true);
    this.errorMessage.set(null);
    this.priceChangedNotice.set(false);

    const payload: CreateCustomerBookingInput = {
      idempotencyKey: this.idempotencyKey,
      hotelId: ctx.hotelId,
      roomTypeId: ctx.roomTypeId,
      ratePlanId: ctx.quote.ratePlanId ?? null,
      checkInDate: this.selection.checkInDate,
      checkOutDate: this.selection.checkOutDate,
      adults: ctx.adults,
      children: ctx.children,
      rooms: ctx.rooms,
      expectedTotalAmount: ctx.quote.totalPayableAmount,
      booker: {
        fullName: (val.bookerFullName || '').trim(),
        email: (val.bookerEmail || '').trim(),
        phone: (val.bookerPhone || '').trim(),
        country: val.bookerCountry?.trim() || null,
      },
      isBookingForSomeoneElse: !!val.isBookingForSomeoneElse,
      roomGuests: (val.roomGuests || []).map((g: any, idx: number) => ({
        roomIndex: idx + 1,
        guestFullName: g.guestFullName?.trim() || null,
        guestNationality: g.guestNationality?.trim() || null,
        guestContactInfo: g.guestContactInfo?.trim() || null,
        isSameAsBooker: !val.isBookingForSomeoneElse && !g.guestFullName?.trim(),
      })),
      specialRequests: {
        extraBed: !!val.extraBed,
        nonSmokingRoom: !!val.nonSmokingRoom,
        earlyCheckIn: !!val.earlyCheckIn,
        estimatedArrivalTime: this.formattedArrivalRange || null,
        notes: val.notes?.trim() || null,
      },
      acceptedBookingTerms: true,
      acceptedCancellationAndPaymentPolicy: true,
    };

    this.bookingService.create(payload).subscribe({
      next: created => {
        this.isSubmitting.set(false);
        this.checkoutSession.clear();
        this.toastr.success('::CustomerBooking:ConfirmationTitle', '::Toastr:Success');
        this.router.navigate(['/booking/confirmation', created.id]);
      },
      error: err => {
        this.isSubmitting.set(false);
        const code = err?.error?.error?.code as string | undefined;
        const msg = err?.error?.error?.message as string | undefined;

        if (code === 'BookingHotel:PriceChangedDuringCheckout' && this.selection) {
          this.priceChangedNotice.set(true);
          this.idempotencyKey = this.createUuid();
          this.loadCheckoutContext(this.selection, false);
          return;
        }

        const localized = code ? this.localization.instant(`::${code}`) : null;
        const displayMsg = localized && localized !== `::${code}` ? localized : msg || this.localization.instant('::Common:Error');
        this.errorMessage.set(displayMsg);
        this.toastr.error(displayMsg);
      },
    });
  }

  getResolvedRoomGuestDisplay(index: number): string {
    const val = this.form.getRawValue();
    const row = val.roomGuests?.[index] as any;
    const typed = row?.guestFullName?.trim();
    if (typed) return typed;
    if (val.isBookingForSomeoneElse) {
      const room1 = (val.roomGuests?.[0] as any)?.guestFullName?.trim();
      return room1 || '—';
    }
    return val.bookerFullName?.trim() || '—';
  }

  getPaymentPolicyKey(policy: BookingPaymentPolicy): string {
    switch (policy) {
      case BookingPaymentPolicy.PayOnline:
        return '::CustomerBooking:PaymentPolicy:PayOnline';
      case BookingPaymentPolicy.PayDeposit:
        return '::CustomerBooking:PaymentPolicy:PayDeposit';
      case BookingPaymentPolicy.PayFullAmount:
        return '::CustomerBooking:PaymentPolicy:PayFullAmount';
      default:
        return '::CustomerBooking:PaymentPolicy:PayAtHotel';
    }
  }

  getStarArray(rating: number): number[] {
    const safe = Math.max(0, Math.min(5, Math.round(rating || 0)));
    return Array.from({ length: safe }, (_, i) => i);
  }

  formatIsoDateShort(isoDate: string): string {
    if (!isoDate) return '';
    const parts = isoDate.split('T')[0].split('-');
    return parts.length === 3 ? `${parts[2]}/${parts[1]}/${parts[0]}` : isoDate;
  }

  backToHotel(): void {
    if (this.selection?.hotelId) {
      this.router.navigate(['/hotels', this.selection.hotelId], {
        queryParams: {
          checkIn: this.selection.checkInDate,
          checkOut: this.selection.checkOutDate,
          adults: this.selection.adults,
          children: this.selection.children,
          rooms: this.selection.rooms,
        },
      });
    } else {
      this.router.navigate(['/hotels']);
    }
  }

  goToHotels(): void {
    this.router.navigate(['/hotels']);
  }

  private createUuid(): string {
    if (typeof crypto !== 'undefined' && crypto.randomUUID) {
      return crypto.randomUUID();
    }
    return 'xxxxxxxx-xxxx-4xxx-yxxx-xxxxxxxxxxxx'.replace(/[xy]/g, c => {
      const r = (Math.random() * 16) | 0;
      const v = c === 'x' ? r : (r & 0x3) | 0x8;
      return v.toString(16);
    });
  }
}
