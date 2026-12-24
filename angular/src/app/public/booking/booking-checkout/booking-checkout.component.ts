import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  HostListener,
  OnDestroy,
  OnInit,
  computed,
  inject,
  signal,
} from '@angular/core';
import { CommonModule } from '@angular/common';
import {
  FormArray,
  FormBuilder,
  FormGroup,
  FormsModule,
  ReactiveFormsModule,
  Validators,
} from '@angular/forms';
import { ActivatedRoute, Router, RouterModule } from '@angular/router';
import { LocalizationPipe, LocalizationService, SessionStateService } from '@abp/ng.core';
import { BhLoadingSpinnerComponent } from '../../../shared/components/loading-spinner/bh-loading-spinner.component';
import { BhEmptyStateComponent } from '../../../shared/components/empty-state/bh-empty-state.component';
import { BhModalComponent } from '../../../shared/components/modal/bh-modal.component';
import {
  BhSearchableSelectComponent,
  SelectOption,
} from '../../../shared/components/searchable-select/bh-searchable-select.component';
import { BhToastrService } from '../../../shared/components/toastr/bh-toastr.service';
import { BhModalConfig } from '../../../shared/models/ui-models';
import {
  BookingPaymentPolicy,
  CheckoutSelectionState,
  CreateCustomerBookingInput,
  CustomerAvailablePromotionDto,
  CustomerBookingCheckoutContextDto,
  CustomerClaimedCheckoutPromotionDto,
  CustomerPromotionPreviewDto,
} from '../../models/customer-booking.models';
import { PublicRatePaymentPolicy, PublicRatePlanQuoteDto } from '../../models/public-hotel.models';
import { CustomerBookingService } from '../../services/customer-booking.service';
import { BookingCheckoutSessionService } from '../../services/booking-checkout-session.service';
import { PublicHotelService } from '../../services/public-hotel.service';
import { CustomerNotificationsRefreshService } from '../../services/customer-notifications-refresh.service';
import { CustomerProfileService } from '../../services/customer-profile.service';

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
    BhModalComponent,
    BhSearchableSelectComponent,
  ],
  templateUrl: './booking-checkout.component.html',
  styleUrls: ['./booking-checkout.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BookingCheckoutComponent implements OnInit, OnDestroy {
  private readonly fb = inject(FormBuilder);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly localization = inject(LocalizationService);
  private readonly toastr = inject(BhToastrService);
  private readonly bookingService = inject(CustomerBookingService);
  private readonly checkoutSession = inject(BookingCheckoutSessionService);
  private readonly notificationsRefresh = inject(CustomerNotificationsRefreshService);
  private readonly customerProfileService = inject(CustomerProfileService);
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
  readonly mobileSummaryExpanded = signal<boolean>(false);

  toggleMobileSummary(): void {
    this.mobileSummaryExpanded.set(!this.mobileSummaryExpanded());
  }

  // Promotion Code Application (RM-039 Hotel Promo + RM-041 Claimed Platform Voucher Stacking)
  readonly promoCodeInput = signal<string>('');
  readonly isApplyingPromo = signal<boolean>(false);
  readonly appliedPromo = signal<CustomerPromotionPreviewDto | null>(null);
  readonly promoErrorMessage = signal<string | null>(null);
  readonly isPromoPickerOpen = signal<boolean>(false);
  readonly isApplyingPlatformPromo = signal<boolean>(false);
  readonly platformPromoErrorMessage = signal<string | null>(null);
  private readonly hotelPromoDynamicReasons = signal<Record<string, string>>({});
  private readonly platformPromoDynamicReasons = signal<Record<string, string>>({});

  // RM-042: Checkout Room Soft Hold (10m TTL countdown synced to server UTC clock)
  private holdTimer: ReturnType<typeof setInterval> | null = null;
  private holdServerOffsetMs = 0;
  readonly hasHadHold = signal<boolean>(false);
  readonly holdRemainingSeconds = signal<number | null>(null);
  readonly isReacquiringHold = signal<boolean>(false);
  readonly activeHold = computed(() => this.context()?.activeHold ?? null);
  readonly isHoldExpired = computed<boolean>(
    () => this.hasHadHold() && (this.holdRemainingSeconds() ?? 0) <= 0,
  );
  readonly isHoldWarning = computed<boolean>(() => {
    const sec = this.holdRemainingSeconds();
    return sec !== null && sec > 0 && sec <= 120;
  });
  readonly holdCountdownFormatted = computed<string>(() => {
    const sec = Math.max(0, this.holdRemainingSeconds() ?? 0);
    const mins = Math.floor(sec / 60);
    const rem = sec % 60;
    return `${String(mins).padStart(2, '0')}:${String(rem).padStart(2, '0')}`;
  });

  readonly promoPickerModalConfig: BhModalConfig = {
    titleKey: '::CustomerBooking:PromoPickerModalTitle',
    iconClass: 'bi bi-ticket-perforated-fill text-danger',
    confirmTextKey: '::Common:Close',
    confirmVariant: 'secondary',
    hideCancelButton: true,
    size: 'md',
  };

  readonly inlinePromotions = computed<CustomerAvailablePromotionDto[]>(() =>
    (this.context()?.availablePromotions ?? []).slice(0, 3),
  );

  readonly claimedPlatformPromotions = computed<CustomerClaimedCheckoutPromotionDto[]>(
    () => this.context()?.claimedPlatformPromotions ?? [],
  );

  readonly effectiveOriginalTotalAmount = computed<number>(() => {
    const applied = this.appliedPromo();
    if (applied) return applied.originalTotalAmount;
    return this.context()?.quote?.totalPayableAmount ?? 0;
  });

  readonly effectiveDiscountAmount = computed<number>(
    () => this.appliedPromo()?.discountAmount ?? 0,
  );

  readonly effectiveAfterHotelAmount = computed<number>(() => {
    const applied = this.appliedPromo();
    if (applied && applied.afterHotelAmount !== undefined) {
      return applied.afterHotelAmount;
    }
    return Math.max(0, this.effectiveOriginalTotalAmount() - this.effectiveDiscountAmount());
  });

  readonly effectivePlatformDiscountAmount = computed<number>(
    () => this.appliedPromo()?.platformDiscountAmount ?? 0,
  );

  readonly effectiveFinalTotalAmount = computed<number>(() => {
    const applied = this.appliedPromo();
    if (applied) return applied.finalTotalAmount;
    return this.context()?.quote?.totalPayableAmount ?? 0;
  });

  readonly effectiveExpectedPaymentAmount = computed<number>(() => {
    const applied = this.appliedPromo();
    if (applied) return applied.expectedPaymentAmount;
    return this.context()?.expectedPaymentAmount ?? 0;
  });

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
    return (
      base.year > now.getFullYear() ||
      (base.year === now.getFullYear() && base.monthIndex > now.getMonth())
    );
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
    bookerPhone: [
      '',
      [Validators.required, Validators.pattern(/^[0-9+\-\s()]{8,20}$/), Validators.maxLength(32)],
    ],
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
      query.get('hotelId') &&
      query.get('roomTypeId') &&
      query.get('checkIn') &&
      query.get('checkOut')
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

  ngOnDestroy(): void {
    this.stopHoldTimer();
  }

  private syncHoldTimerFromContext(ctx: CustomerBookingCheckoutContextDto | null): void {
    this.stopHoldTimer();
    const hold = ctx?.activeHold;
    if (!hold) {
      if (!ctx?.isAvailable) {
        this.holdRemainingSeconds.set(null);
      }
      return;
    }

    this.hasHadHold.set(true);
    const serverNowMs = ctx?.serverNowUtc ? Date.parse(ctx.serverNowUtc) : NaN;
    this.holdServerOffsetMs = Number.isFinite(serverNowMs) ? serverNowMs - Date.now() : 0;
    const expiresAtMs = Date.parse(hold.expiresAtUtc);

    const updateRemaining = () => {
      if (!Number.isFinite(expiresAtMs)) {
        this.holdRemainingSeconds.set(Math.max(0, hold.remainingSeconds ?? 0));
        return;
      }
      const approxServerNow = Date.now() + this.holdServerOffsetMs;
      const secs = Math.max(0, Math.floor((expiresAtMs - approxServerNow) / 1000));
      this.holdRemainingSeconds.set(secs);
      if (secs <= 0) {
        this.stopHoldTimer();
      }
    };

    updateRemaining();
    if ((this.holdRemainingSeconds() ?? 0) > 0) {
      this.holdTimer = setInterval(updateRemaining, 1000);
    }
  }

  private stopHoldTimer(): void {
    if (this.holdTimer) {
      clearInterval(this.holdTimer);
      this.holdTimer = null;
    }
  }

  reacquireRoomHold(): void {
    if (!this.selection || this.isReacquiringHold()) return;
    this.isReacquiringHold.set(true);
    this.errorMessage.set(null);
    this.priceChangedNotice.set(false);

    this.bookingService
      .reacquireHold({
        hotelId: this.selection.hotelId,
        roomTypeId: this.selection.roomTypeId,
        ratePlanId: this.selection.ratePlanId ?? undefined,
        checkInDate: this.selection.checkInDate,
        checkOutDate: this.selection.checkOutDate,
        adults: this.selection.adults,
        children: this.selection.children,
        rooms: this.selection.rooms,
      })
      .subscribe({
        next: ctx => {
          this.isReacquiringHold.set(false);
          this.hotelPromoDynamicReasons.set({});
          this.platformPromoDynamicReasons.set({});
          this.context.set(ctx);
          this.syncHoldTimerFromContext(ctx);
          if (ctx.isAvailable && ctx.activeHold) {
            this.idempotencyKey = this.createUuid();
            this.revalidateAppliedPromo();
            this.toastr.success(
              this.localization.instant('::CustomerBooking:HoldReacquiredToast'),
              '::Toastr:Success',
            );
          } else {
            this.errorMessage.set(
              this.localization.instant('::BookingHotel:RoomNoLongerAvailable'),
            );
          }
        },
        error: err => {
          this.isReacquiringHold.set(false);
          const msg =
            err?.error?.error?.message ||
            this.localization.instant('::BookingHotel:RoomNoLongerAvailable');
          this.errorMessage.set(msg);
          this.toastr.error(msg);
        },
      });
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
    return (
      (plan.ratePlanId || null) === (curQuote.ratePlanId || null) &&
      plan.ratePlanCode === curQuote.ratePlanCode
    );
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

  private buildCalendarMonthView(
    year: number,
    monthIndex: number,
    locale: string,
  ): CheckoutCalendarMonthView {
    const firstOfMonth = new Date(year, monthIndex, 1);
    const lastOfMonth = new Date(year, monthIndex + 1, 0);
    const label = new Intl.DateTimeFormat(locale, { month: 'long', year: 'numeric' }).format(
      firstOfMonth,
    );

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
      this.dateChangeError.set(
        this.localization.instant('::CustomerBooking:InvalidDateRangeError'),
      );
      return;
    }

    const nights = this.diffDaysIso(ci, co);
    if (nights < 1 || nights > 30) {
      this.dateChangeError.set(
        this.localization.instant('::CustomerBooking:InvalidDateRangeError'),
      );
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
        existingHoldId: this.activeHold()?.holdId ?? null,
        preserveExistingHoldOnFailure: true,
      })
      .subscribe({
        next: ctx => {
          this.isUpdatingDates.set(false);
          if (!ctx.isAvailable || !ctx.quote) {
            this.dateChangeError.set(
              this.localization.instant('::CustomerBooking:DateUnavailableKeepOld'),
            );
            return;
          }

          this.selection = candidateSelection;
          this.checkoutSession.save(candidateSelection);
          this.idempotencyKey = this.createUuid();
          this.hotelPromoDynamicReasons.set({});
          this.platformPromoDynamicReasons.set({});
          this.context.set(ctx);
          this.syncHoldTimerFromContext(ctx);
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
          this.revalidateAppliedPromo();
          this.toastr.success(
            this.localization.instant(
              '::CustomerBooking:DatesUpdatedSuccess',
              ctx.nights.toString(),
            ),
          );
        },
        error: err => {
          this.isUpdatingDates.set(false);
          this.dateChangeError.set(
            err?.error?.error?.message ||
              this.localization.instant('::CustomerBooking:DateUnavailableKeepOld'),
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
        existingHoldId: this.activeHold()?.holdId ?? null,
      })
      .subscribe({
        next: ctx => {
          this.selection = updatedSelection;
          this.checkoutSession.save(updatedSelection);
          this.idempotencyKey = this.createUuid();
          this.hotelPromoDynamicReasons.set({});
          this.platformPromoDynamicReasons.set({});
          this.context.set(ctx);
          this.syncHoldTimerFromContext(ctx);
          this.isChangingRatePlan.set(false);
          this.isSwitchingRatePlan.set(false);
          this.form.patchValue({ acceptedCancellationAndPaymentPolicy: false });

          this.router.navigate([], {
            relativeTo: this.route,
            queryParams: { ratePlanId: updatedSelection.ratePlanId || null },
            queryParamsHandling: 'merge',
            replaceUrl: true,
          });

          this.revalidateAppliedPromo();
          this.toastr.success(
            this.localization.instant('::CustomerBooking:RatePlanSwitched', plan.ratePlanName),
          );
        },
        error: err => {
          this.isSwitchingRatePlan.set(false);
          this.toastr.error(
            err?.error?.error?.message || this.localization.instant('::PublicDiscovery:LoadError'),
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
        existingHoldId: this.activeHold()?.holdId ?? null,
      })
      .subscribe({
        next: ctx => {
          this.hotelPromoDynamicReasons.set({});
          this.platformPromoDynamicReasons.set({});
          this.context.set(ctx);
          this.syncHoldTimerFromContext(ctx);
          if (!ctx.isAvailable || !ctx.quote) {
            this.errorMessage.set(
              this.localization.instant('::BookingHotel:RoomNoLongerAvailable'),
            );
          }

          if (prefillForm) {
            const prof = this.customerProfileService.profile();
            this.form.patchValue({
              bookerFullName: ctx.prefillBooker?.fullName || prof?.fullName || '',
              bookerEmail: ctx.prefillBooker?.email || prof?.email || '',
              bookerPhone: ctx.prefillBooker?.phone || prof?.phoneNumber || '',
            });
            this.rebuildRoomGuestsFormArray(ctx.rooms);
            if (prof?.nationality && this.roomGuestsArray.length > 0) {
              this.roomGuestsArray.at(0).patchValue({ guestNationality: prof.nationality });
            }
          } else {
            this.revalidateAppliedPromo();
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
        }),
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
    const step5Controls = [
      'bookerFullName',
      'bookerEmail',
      'bookerPhone',
      'bookerCountry',
      'roomGuests',
    ];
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
      holdId: this.activeHold()?.holdId ?? null,
      hotelId: ctx.hotelId,
      roomTypeId: ctx.roomTypeId,
      ratePlanId: ctx.quote.ratePlanId ?? null,
      checkInDate: this.selection.checkInDate,
      checkOutDate: this.selection.checkOutDate,
      adults: ctx.adults,
      children: ctx.children,
      rooms: ctx.rooms,
      expectedTotalAmount: this.effectiveFinalTotalAmount(),
      promotionCode: this.appliedPromo()?.code || null,
      platformPromotionCode: this.appliedPromo()?.platformCode || null,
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
        this.notificationsRefresh.triggerRefresh();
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

        if (code === 'BookingHotel:RoomHoldExpired') {
          this.stopHoldTimer();
          this.hasHadHold.set(true);
          this.holdRemainingSeconds.set(0);
        }

        const localized = code ? this.localization.instant(`::${code}`) : null;
        const displayMsg =
          localized && localized !== `::${code}`
            ? localized
            : msg || this.localization.instant('::Common:Error');
        this.errorMessage.set(displayMsg);
        this.toastr.error(displayMsg);

        // Nếu rule khuyến mãi thay đổi bất ngờ trước khi bấm xác nhận đặt phòng -> đồng bộ lại & disable thẻ không còn hợp lệ
        if (
          code &&
          code !== 'BookingHotel:PromotionStackFinalAmountBelowMinimum' &&
          (code.startsWith('BookingHotel:Promotion') ||
            code.startsWith('BookingHotel:PlatformPromotion'))
        ) {
          this.handleStalePromoOnConfirmError(code, displayMsg);
        }
      },
    });
  }

  applyPromoCode(explicitCode?: string): void {
    const ctx = this.context();
    if (
      !ctx ||
      !ctx.quote ||
      !this.selection ||
      this.isApplyingPromo() ||
      this.isApplyingPlatformPromo()
    ) {
      return;
    }

    const code = (explicitCode ?? this.promoCodeInput()).trim().toUpperCase();
    if (!code) {
      this.promoErrorMessage.set(
        this.localization.instant('::CustomerBooking:PromoEnterCodeError'),
      );
      return;
    }

    const currentPlatformCode = this.appliedPromo()?.platformCode || null;
    this.promoCodeInput.set(code);
    this.promoErrorMessage.set(null);
    this.platformPromoErrorMessage.set(null);
    this.isApplyingPromo.set(true);

    this.bookingService
      .previewPromotion({
        hotelId: ctx.hotelId,
        roomTypeId: ctx.roomTypeId,
        ratePlanId: ctx.quote.ratePlanId ?? undefined,
        checkInDate: this.selection.checkInDate,
        checkOutDate: this.selection.checkOutDate,
        adults: ctx.adults,
        children: ctx.children,
        rooms: ctx.rooms,
        promotionCode: code,
        platformPromotionCode: currentPlatformCode,
      })
      .subscribe({
        next: preview => {
          this.isApplyingPromo.set(false);
          this.appliedPromo.set(preview);
          this.promoErrorMessage.set(null);
          this.idempotencyKey = this.createUuid();
          this.toastr.success(
            this.localization.instant(
              '::CustomerBooking:PromoAppliedToast',
              preview.code,
              this.formatVnd(preview.discountAmount),
            ),
            '::Toastr:Success',
          );
        },
        error: err => {
          this.isApplyingPromo.set(false);
          const errorCode = err?.error?.error?.code as string | undefined;
          const msg = this.extractPromoErrorMessage(err);
          this.promoErrorMessage.set(msg);
          this.toastr.warning(msg, '::Toastr:Warning');

          if (errorCode !== 'BookingHotel:PromotionStackFinalAmountBelowMinimum') {
            this.markHotelPromoIneligibleAndSync(code, errorCode, msg);
          }
        },
      });
  }

  selectPlatformPromo(item: CustomerClaimedCheckoutPromotionDto): void {
    const ctx = this.context();
    if (
      !item.isEligible ||
      !ctx ||
      !ctx.quote ||
      !this.selection ||
      this.isApplyingPlatformPromo() ||
      this.isApplyingPromo()
    ) {
      return;
    }

    const currentHotelCode = this.appliedPromo()?.code || null;
    this.platformPromoErrorMessage.set(null);
    this.promoErrorMessage.set(null);
    this.isApplyingPlatformPromo.set(true);

    this.bookingService
      .previewPromotion({
        hotelId: ctx.hotelId,
        roomTypeId: ctx.roomTypeId,
        ratePlanId: ctx.quote.ratePlanId ?? undefined,
        checkInDate: this.selection.checkInDate,
        checkOutDate: this.selection.checkOutDate,
        adults: ctx.adults,
        children: ctx.children,
        rooms: ctx.rooms,
        promotionCode: currentHotelCode,
        platformPromotionCode: item.code,
      })
      .subscribe({
        next: preview => {
          this.isApplyingPlatformPromo.set(false);
          this.appliedPromo.set(preview);
          this.platformPromoErrorMessage.set(null);
          this.idempotencyKey = this.createUuid();
          this.toastr.success(
            this.localization.instant(
              '::CustomerBooking:PlatformPromoAppliedToast',
              preview.platformCode || item.code,
              this.formatVnd(preview.platformDiscountAmount),
            ),
            '::Toastr:Success',
          );
        },
        error: err => {
          this.isApplyingPlatformPromo.set(false);
          const errorCode = err?.error?.error?.code as string | undefined;
          const msg = this.extractPromoErrorMessage(err);
          this.platformPromoErrorMessage.set(msg);
          this.toastr.warning(msg, '::Toastr:Warning');

          if (errorCode !== 'BookingHotel:PromotionStackFinalAmountBelowMinimum') {
            this.markPlatformPromoIneligibleAndSync(item.code, errorCode, msg);
          }
        },
      });
  }

  private markHotelPromoIneligibleAndSync(
    code: string,
    errorCode: string | undefined,
    fallbackMsg: string,
  ): void {
    const normalized = code.trim().toUpperCase();
    if (!normalized) return;

    this.hotelPromoDynamicReasons.update(prev => ({ ...prev, [normalized]: fallbackMsg }));

    this.context.update(cur => {
      if (!cur || !cur.availablePromotions?.length) return cur;
      let matched = false;
      const updated = cur.availablePromotions.map(p => {
        if (p.code.toUpperCase() !== normalized) return p;
        matched = true;
        return {
          ...p,
          isEligible: false,
          estimatedDiscountAmount: 0,
          ineligibleReasonCode: errorCode ?? p.ineligibleReasonCode ?? 'BookingHotel:PromotionNotEligible',
        };
      });
      return matched ? { ...cur, availablePromotions: updated } : cur;
    });

    this.syncPromotionsSilently('hotel', normalized, errorCode, fallbackMsg);
  }

  private markPlatformPromoIneligibleAndSync(
    code: string,
    errorCode: string | undefined,
    fallbackMsg: string,
  ): void {
    const normalized = code.trim().toUpperCase();
    if (!normalized) return;

    this.platformPromoDynamicReasons.update(prev => ({ ...prev, [normalized]: fallbackMsg }));

    this.context.update(cur => {
      if (!cur || !cur.claimedPlatformPromotions?.length) return cur;
      let matched = false;
      const updated = cur.claimedPlatformPromotions.map(p => {
        if (p.code.toUpperCase() !== normalized) return p;
        matched = true;
        return {
          ...p,
          isEligible: false,
          estimatedDiscountAmount: 0,
          ineligibleReasonCode: errorCode ?? p.ineligibleReasonCode ?? 'BookingHotel:PromotionNotEligible',
        };
      });
      return matched ? { ...cur, claimedPlatformPromotions: updated } : cur;
    });

    this.syncPromotionsSilently('platform', normalized, errorCode, fallbackMsg);
  }

  private handleStalePromoOnConfirmError(errorCode: string, displayMsg: string): void {
    const applied = this.appliedPromo();
    const isPlatformErr = errorCode.startsWith('BookingHotel:PlatformPromotion');

    if (isPlatformErr && applied?.platformCode) {
      this.platformPromoErrorMessage.set(displayMsg);
      this.markPlatformPromoIneligibleAndSync(applied.platformCode, errorCode, displayMsg);
    } else if (applied?.code) {
      this.promoErrorMessage.set(displayMsg);
      this.markHotelPromoIneligibleAndSync(applied.code, errorCode, displayMsg);
    } else if (applied?.platformCode) {
      this.platformPromoErrorMessage.set(displayMsg);
      this.markPlatformPromoIneligibleAndSync(applied.platformCode, errorCode, displayMsg);
    }

    this.revalidateAppliedPromo();
  }

  private syncPromotionsSilently(
    target: 'hotel' | 'platform',
    failedCode: string,
    errorCode: string | undefined,
    fallbackMsg: string,
  ): void {
    const sel = this.selection;
    if (!sel) return;

    const prevCtx = this.context();
    const prevHotelCard = prevCtx?.availablePromotions?.find(
      p => p.code.toUpperCase() === failedCode,
    );
    const prevPlatformCard = prevCtx?.claimedPlatformPromotions?.find(
      p => p.code.toUpperCase() === failedCode,
    );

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
        existingHoldId: this.activeHold()?.holdId ?? null,
        skipHoldMutation: true,
      })
      .subscribe({
        next: freshCtx => {
          let nextHotelPromos = [...(freshCtx.availablePromotions ?? [])];
          let nextPlatformPromos = [...(freshCtx.claimedPlatformPromotions ?? [])];

          if (target === 'hotel') {
            const idx = nextHotelPromos.findIndex(p => p.code.toUpperCase() === failedCode);
            const appliedPlatCode = this.appliedPromo()?.platformCode?.toUpperCase();
            const appliedPlatInvalid =
              !!appliedPlatCode &&
              (!nextPlatformPromos.some(p => p.code.toUpperCase() === appliedPlatCode) ||
                nextPlatformPromos.some(
                  p => p.code.toUpperCase() === appliedPlatCode && !p.isEligible,
                ));

            if (idx >= 0) {
              if (!nextHotelPromos[idx].isEligible) {
                this.hotelPromoDynamicReasons.update(prev => {
                  const copy = { ...prev };
                  delete copy[failedCode];
                  return copy;
                });
              } else if (appliedPlatInvalid) {
                // Lỗi thực sự phát sinh từ mã nền tảng đang áp dụng bị đổi rule -> giữ thẻ khách sạn hợp lệ
                this.hotelPromoDynamicReasons.update(prev => {
                  const copy = { ...prev };
                  delete copy[failedCode];
                  return copy;
                });
              } else {
                // Giữ trạng thái disable nếu vừa áp dụng thất bại do tranh chấp tức thời
                nextHotelPromos[idx] = {
                  ...nextHotelPromos[idx],
                  isEligible: false,
                  estimatedDiscountAmount: 0,
                  ineligibleReasonCode: errorCode ?? 'BookingHotel:PromotionNotEligible',
                };
              }
            } else if (prevHotelCard) {
              // Khách sạn vừa tắt/xóa/hết hạn mã: giữ lại thẻ ở trạng thái disabled kèm lý do rõ ràng
              nextHotelPromos.push({
                ...prevHotelCard,
                isEligible: false,
                estimatedDiscountAmount: 0,
                ineligibleReasonCode:
                  errorCode ??
                  prevHotelCard.ineligibleReasonCode ??
                  'BookingHotel:PromotionNotActive',
              });
            }
          } else {
            const idx = nextPlatformPromos.findIndex(p => p.code.toUpperCase() === failedCode);
            const appliedHotelCode = this.appliedPromo()?.code?.toUpperCase();
            const appliedHotelInvalid =
              !!appliedHotelCode &&
              (!nextHotelPromos.some(p => p.code.toUpperCase() === appliedHotelCode) ||
                nextHotelPromos.some(
                  p => p.code.toUpperCase() === appliedHotelCode && !p.isEligible,
                ));

            if (idx >= 0) {
              if (!nextPlatformPromos[idx].isEligible) {
                this.platformPromoDynamicReasons.update(prev => {
                  const copy = { ...prev };
                  delete copy[failedCode];
                  return copy;
                });
              } else if (appliedHotelInvalid) {
                // Lỗi thực sự phát sinh từ mã khách sạn đang áp dụng bị đổi rule -> giữ thẻ nền tảng hợp lệ
                this.platformPromoDynamicReasons.update(prev => {
                  const copy = { ...prev };
                  delete copy[failedCode];
                  return copy;
                });
              } else {
                nextPlatformPromos[idx] = {
                  ...nextPlatformPromos[idx],
                  isEligible: false,
                  estimatedDiscountAmount: 0,
                  ineligibleReasonCode: errorCode ?? 'BookingHotel:PromotionNotEligible',
                };
              }
            } else if (prevPlatformCard) {
              // Voucher nền tảng vừa hết lượt / bị tắt: giữ lại thẻ ở trạng thái disabled kèm lý do
              nextPlatformPromos.push({
                ...prevPlatformCard,
                isEligible: false,
                estimatedDiscountAmount: 0,
                ineligibleReasonCode:
                  errorCode ??
                  prevPlatformCard.ineligibleReasonCode ??
                  'BookingHotel:PromotionNotActive',
              });
            }
          }

          this.context.update(cur =>
            cur
              ? {
                  ...cur,
                  availablePromotions: nextHotelPromos,
                  claimedPlatformPromotions: nextPlatformPromos,
                }
              : cur,
          );
        },
        error: () => {
          // Đã disable cục bộ kèm fallbackMsg nên giữ nguyên trạng thái an toàn
          void fallbackMsg;
        },
      });
  }

  removePlatformPromo(): void {
    const ctx = this.context();
    const currentHotelCode = this.appliedPromo()?.code || null;
    this.platformPromoErrorMessage.set(null);
    this.idempotencyKey = this.createUuid();

    if (!currentHotelCode || !ctx || !ctx.quote || !this.selection) {
      this.appliedPromo.set(null);
      this.toastr.info('::CustomerBooking:PlatformPromoRemovedToast', '::Toastr:Info');
      return;
    }

    this.isApplyingPlatformPromo.set(true);
    this.bookingService
      .previewPromotion({
        hotelId: ctx.hotelId,
        roomTypeId: ctx.roomTypeId,
        ratePlanId: ctx.quote.ratePlanId ?? undefined,
        checkInDate: this.selection.checkInDate,
        checkOutDate: this.selection.checkOutDate,
        adults: ctx.adults,
        children: ctx.children,
        rooms: ctx.rooms,
        promotionCode: currentHotelCode,
        platformPromotionCode: null,
      })
      .subscribe({
        next: preview => {
          this.isApplyingPlatformPromo.set(false);
          this.appliedPromo.set(preview);
          this.toastr.info('::CustomerBooking:PlatformPromoRemovedToast', '::Toastr:Info');
        },
        error: () => {
          this.isApplyingPlatformPromo.set(false);
          this.appliedPromo.set(null);
          this.toastr.info('::CustomerBooking:PlatformPromoRemovedToast', '::Toastr:Info');
        },
      });
  }

  /**
   * F3: Hiển thị ước tính tiết kiệm tham khảo của thẻ Ưu đãi Nền tảng theo afterHotelAmount hiện hành (Q2 Custom).
   * Giá trị chốt chính thức luôn lấy từ Backend previewPromotion / CreateAsync.
   */
  getPlatformEstimatedDisplay(item: CustomerClaimedCheckoutPromotionDto): number {
    const afterHotel = this.effectiveAfterHotelAmount();
    if (afterHotel <= 0) return 0;
    if (item.discountType === 1) {
      let disc = Math.round(afterHotel * (item.discountValue / 100));
      if (item.maxDiscountAmount && disc > item.maxDiscountAmount) {
        disc = Math.round(item.maxDiscountAmount);
      }
      return disc;
    }
    return Math.round(item.discountValue);
  }

  getPlatformDiscountSummary(item: CustomerClaimedCheckoutPromotionDto): string {
    if (item.discountType === 1) {
      const cap = item.maxDiscountAmount
        ? ` (${this.localization.instant('::Promotions:MaxDiscountCap', this.formatVnd(item.maxDiscountAmount))})`
        : '';
      return `-${item.discountValue}%${cap}`;
    }
    return `-${this.formatVnd(item.discountValue)} ₫`;
  }

  getPlatformIneligibleText(item: CustomerClaimedCheckoutPromotionDto): string {
    const dynamicMsg = this.platformPromoDynamicReasons()[item.code.toUpperCase()];
    if (dynamicMsg) {
      return dynamicMsg;
    }
    switch (item.ineligibleReasonCode) {
      case 'BookingHotel:PromotionNotStarted':
        return this.localization.instant(
          '::CustomerBooking:PromoReasonStartsOn',
          this.formatIsoDateShort(item.startDate),
        );
      case 'BookingHotel:PromotionStayDateOutOfRange':
        return this.localization.instant(
          '::CustomerBooking:PromoReasonStayRange',
          this.formatIsoDateShort(item.startDate),
          this.formatIsoDateShort(item.endDate),
        );
      case 'BookingHotel:PromotionMinNightsNotMet':
        return this.localization.instant(
          '::CustomerBooking:PromoReasonMinNights',
          String(item.minNights ?? 1),
        );
      case 'BookingHotel:PromotionMinOrderNotMet':
        return this.localization.instant(
          '::CustomerBooking:PromoReasonMinOrder',
          this.formatVnd(item.minOrderAmount),
        );
      default: {
        if (item.ineligibleReasonCode) {
          const key = `::${item.ineligibleReasonCode}`;
          const translated = this.localization.instant(key);
          if (translated && translated !== key) return translated;
        }
        return this.localization.instant('::CustomerBooking:PromoNotEligibleDefault');
      }
    }
  }

  selectAvailablePromo(item: CustomerAvailablePromotionDto): void {
    if (!item.isEligible) {
      return;
    }
    this.isPromoPickerOpen.set(false);
    this.applyPromoCode(item.code);
  }

  getPromoDiscountSummary(item: CustomerAvailablePromotionDto): string {
    if (item.discountType === 1) {
      const cap = item.maxDiscountAmount
        ? ` (${this.localization.instant('::Promotions:MaxDiscountCap', this.formatVnd(item.maxDiscountAmount))})`
        : '';
      return `-${item.discountValue}%${cap}`;
    }
    return `-${this.formatVnd(item.discountValue)} ₫`;
  }

  getPromoScopeText(item: CustomerAvailablePromotionDto): string {
    if (item.scopeType === 2) {
      const names = (item.targetNames ?? []).filter(Boolean);
      return names.length > 0
        ? names.join(', ')
        : this.localization.instant('::Promotions:ScopeType:SpecificRoomTypes');
    }
    if (item.scopeType === 3) {
      const names = (item.targetNames ?? []).filter(Boolean);
      return names.length > 0
        ? names.join(', ')
        : this.localization.instant('::Promotions:ScopeType:SpecificRatePlans');
    }
    return this.localization.instant('::Promotions:ScopeType:AllRooms');
  }

  getPromoRemainingUses(item: CustomerAvailablePromotionDto): number {
    if (!item.maxUsageCount) return 0;
    return Math.max(0, item.maxUsageCount - (item.usedCount ?? 0));
  }

  getPromoIneligibleText(item: CustomerAvailablePromotionDto): string {
    const dynamicMsg = this.hotelPromoDynamicReasons()[item.code.toUpperCase()];
    if (dynamicMsg) {
      return dynamicMsg;
    }
    switch (item.ineligibleReasonCode) {
      case 'BookingHotel:PromotionNotStarted':
        return this.localization.instant(
          '::CustomerBooking:PromoReasonStartsOn',
          this.formatIsoDateShort(item.startDate),
        );
      case 'BookingHotel:PromotionStayDateOutOfRange':
        return this.localization.instant(
          '::CustomerBooking:PromoReasonStayRange',
          this.formatIsoDateShort(item.startDate),
          this.formatIsoDateShort(item.endDate),
        );
      case 'BookingHotel:PromotionMinNightsNotMet':
        return this.localization.instant(
          '::CustomerBooking:PromoReasonMinNights',
          String(item.minNights ?? 1),
        );
      case 'BookingHotel:PromotionMinOrderNotMet':
        return this.localization.instant(
          '::CustomerBooking:PromoReasonMinOrder',
          this.formatVnd(item.minOrderAmount),
        );
      default: {
        if (item.ineligibleReasonCode) {
          const key = `::${item.ineligibleReasonCode}`;
          const translated = this.localization.instant(key);
          if (translated && translated !== key) return translated;
        }
        return this.localization.instant('::CustomerBooking:PromoNotEligibleDefault');
      }
    }
  }

  removePromoCode(): void {
    const ctx = this.context();
    const currentPlatformCode = this.appliedPromo()?.platformCode || null;
    this.promoCodeInput.set('');
    this.promoErrorMessage.set(null);
    this.idempotencyKey = this.createUuid();

    if (!currentPlatformCode || !ctx || !ctx.quote || !this.selection) {
      this.appliedPromo.set(null);
      this.toastr.info('::CustomerBooking:PromoRemovedToast', '::Toastr:Info');
      return;
    }

    // Gỡ mã Khách sạn nhưng giữ mã Nền tảng → tính lại mã Nền tảng trên OriginalPrice
    this.isApplyingPromo.set(true);
    this.bookingService
      .previewPromotion({
        hotelId: ctx.hotelId,
        roomTypeId: ctx.roomTypeId,
        ratePlanId: ctx.quote.ratePlanId ?? undefined,
        checkInDate: this.selection.checkInDate,
        checkOutDate: this.selection.checkOutDate,
        adults: ctx.adults,
        children: ctx.children,
        rooms: ctx.rooms,
        promotionCode: null,
        platformPromotionCode: currentPlatformCode,
      })
      .subscribe({
        next: preview => {
          this.isApplyingPromo.set(false);
          this.appliedPromo.set(preview);
          this.toastr.info('::CustomerBooking:PromoRemovedToast', '::Toastr:Info');
        },
        error: () => {
          this.isApplyingPromo.set(false);
          this.appliedPromo.set(null);
          this.toastr.info('::CustomerBooking:PromoRemovedToast', '::Toastr:Info');
        },
      });
  }

  private revalidateAppliedPromo(): void {
    const current = this.appliedPromo();
    const ctx = this.context();
    if (!current || !ctx || !ctx.quote || !this.selection) {
      return;
    }

    const hotelCode = current.code || null;
    const platformCode = current.platformCode || null;
    if (!hotelCode && !platformCode) {
      return;
    }

    this.isApplyingPromo.set(true);
    this.bookingService
      .previewPromotion({
        hotelId: ctx.hotelId,
        roomTypeId: ctx.roomTypeId,
        ratePlanId: ctx.quote.ratePlanId ?? undefined,
        checkInDate: this.selection.checkInDate,
        checkOutDate: this.selection.checkOutDate,
        adults: ctx.adults,
        children: ctx.children,
        rooms: ctx.rooms,
        promotionCode: hotelCode,
        platformPromotionCode: platformCode,
      })
      .subscribe({
        next: updated => {
          this.isApplyingPromo.set(false);
          this.appliedPromo.set(updated);
          this.promoErrorMessage.set(null);
          this.platformPromoErrorMessage.set(null);
        },
        error: err => {
          this.isApplyingPromo.set(false);
          this.appliedPromo.set(null);
          const reason = this.extractPromoErrorMessage(err);
          if (platformCode && !hotelCode) {
            this.platformPromoErrorMessage.set(reason);
            this.toastr.warning(
              this.localization.instant('::CustomerBooking:PlatformPromoRevalidatedRemovedToast'),
              '::Toastr:Warning',
            );
          } else {
            this.promoErrorMessage.set(reason);
            this.toastr.warning(
              this.localization.instant('::CustomerBooking:PromoRevalidatedRemovedToast'),
              '::Toastr:Warning',
            );
          }
        },
      });
  }

  private extractPromoErrorMessage(err: any): string {
    const apiErr = err?.error?.error;
    if (apiErr?.message) {
      return apiErr.message;
    }
    if (apiErr?.code) {
      const translated = this.localization.instant(`::${apiErr.code}`);
      if (translated && translated !== `::${apiErr.code}`) {
        return translated;
      }
    }
    return this.localization.instant('::Common:ErrorOccurred');
  }

  formatVnd(value: number | null | undefined): string {
    return new Intl.NumberFormat('vi-VN', { maximumFractionDigits: 0 }).format(value ?? 0);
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
    const holdId = this.activeHold()?.holdId;
    if (holdId && !this.isHoldExpired()) {
      this.bookingService.releaseHold({ holdId, reason: 'CustomerLeftCheckout' }).subscribe({
        error: () => {
          // Best-effort release
        },
      });
    }
    this.stopHoldTimer();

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
