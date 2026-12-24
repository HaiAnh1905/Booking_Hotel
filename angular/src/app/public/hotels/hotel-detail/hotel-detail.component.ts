import { ChangeDetectionStrategy, Component, OnDestroy, OnInit, computed, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterModule } from '@angular/router';
import { AuthService, ConfigStateService, LocalizationPipe, LocalizationService, SessionStateService } from '@abp/ng.core';
import { OAuthStorage } from 'angular-oauth2-oidc';
import { isCustomerOnlyRole } from '../../../admin/guards/role-based-redirect.guard';
import { toSignal } from '@angular/core/rxjs-interop';
import { Subject, combineLatest, takeUntil } from 'rxjs';
import { BhLoadingSpinnerComponent } from '../../../shared/components/loading-spinner/bh-loading-spinner.component';
import { BhEmptyStateComponent } from '../../../shared/components/empty-state/bh-empty-state.component';
import { BhModalComponent } from '../../../shared/components/modal/bh-modal.component';
import {
  BhSearchableSelectComponent,
  SelectOption,
} from '../../../shared/components/searchable-select/bh-searchable-select.component';
import { BhDatePipe } from '../../../shared/pipes/bh-date.pipe';
import { BhToastrService } from '../../../shared/components/toastr/bh-toastr.service';
import { BhModalConfig } from '../../../shared/models/ui-models';
import { BhHotelSearchBarComponent } from '../../components/hotel-search-bar/bh-hotel-search-bar.component';
import { PublicHotelService } from '../../services/public-hotel.service';
import { CustomerWishlistService } from '../../services/customer-wishlist.service';
import { ListingSearchSessionService } from '../../services/listing-search-session.service';
import { BookingCheckoutSessionService } from '../../services/booking-checkout-session.service';
import { CustomerBreadcrumbService } from '../../services/customer-breadcrumb.service';
import { RealtimeConnectionService } from '../../../shared/services/realtime/realtime-connection.service';
import { ScrollRestorationService } from '../../../shared/services/scroll-restoration.service';
import { RealtimeEventType } from '../../../shared/services/realtime/realtime.models';
import {
  PublicHotelReviewItemDto,
  PublicHotelReviewsResultDto,
  PublicReviewSortBy,
  ReviewService,
} from '../../services/review.service';
import {
  PublicHotelDetailDto,
  PublicRatePaymentPolicy,
  PublicRatePlanQuoteDto,
  PublicRateUnavailableReason,
  PublicRoomTypeDetailDto,
  StaySelectionSummary,
  UnifiedHotelSearchCriteria,
} from '../../models/public-hotel.models';

const AMENITY_LOCALIZATION_MAP: Record<string, string> = {
  infinitypool: '::Manager:Amenity:InfinityPool',
  spamassage: '::Manager:Amenity:SpaMassage',
  fitnessgym: '::Manager:Amenity:FitnessGym',
  restaurant: '::Manager:Amenity:Restaurant',
  airportshuttle: '::Manager:Amenity:AirportShuttle',
  rooftopbar: '::Manager:Amenity:RooftopBar',
  freeparking: '::Manager:Amenity:FreeParking',
  conferenceroom: '::Manager:Amenity:ConferenceRoom',
  frontdesk247: '::Manager:Amenity:FrontDesk247',
  expresslaundry: '::Manager:Amenity:ExpressLaundry',
  highspeedwifi: '::PublicDiscovery:Amenity:HighSpeedWifi',
  wifi: '::PublicDiscovery:Amenity:HighSpeedWifi',
  freewifi: '::Manager:RoomAmenity:FreeWifi',
  standingshower: '::Manager:RoomAmenity:StandingShower',
  seatingarea: '::Manager:RoomAmenity:SeatingArea',
  hotwater: '::Manager:RoomAmenity:HotWater',
  kitchenette: '::Manager:RoomAmenity:Kitchenette',
  privatepool: '::Manager:RoomAmenity:PrivatePool',
  balconyterrace: '::Manager:RoomAmenity:BalconyTerrace',
  separatediningarea: '::Manager:RoomAmenity:SeparateDiningArea',
  refrigerator: '::Manager:RoomAmenity:Refrigerator',
  smarttv55: '::Manager:RoomAmenity:SmartTv55',
  lakebalcony: '::Manager:RoomAmenity:LakeBalcony',
  electronicsafe: '::Manager:RoomAmenity:ElectronicSafe',
  jacuzzi: '::Manager:RoomAmenity:Jacuzzi',
  privatelivingroom: '::Manager:RoomAmenity:PrivateLivingRoom',
  minifridge: '::PublicDiscovery:Amenity:MiniFridge',
  workdesk: '::PublicDiscovery:Amenity:WorkDesk',
  desk: '::PublicDiscovery:Amenity:WorkDesk',
  airconditioner: '::PublicDiscovery:Amenity:AirConditioner',
  airconditioning: '::PublicDiscovery:Amenity:AirConditioner',
  ac: '::PublicDiscovery:Amenity:AirConditioner',
  bathtub: '::PublicDiscovery:Amenity:Bathtub',
  smarttv: '::PublicDiscovery:Amenity:SmartTv',
  flatscreentv: '::PublicDiscovery:Amenity:SmartTv',
  tv: '::PublicDiscovery:Amenity:SmartTv',
  balcony: '::PublicDiscovery:Amenity:Balcony',
  safebox: '::PublicDiscovery:Amenity:SafeBox',
  inroomsafe: '::PublicDiscovery:Amenity:SafeBox',
  minibar: '::PublicDiscovery:Amenity:Minibar',
  coffeemaker: '::PublicDiscovery:Amenity:CoffeeMaker',
  hairdryer: '::PublicDiscovery:Amenity:HairDryer',
  cityview: '::PublicDiscovery:Amenity:CityView',
  seaview: '::PublicDiscovery:Amenity:SeaView',
  oceanview: '::PublicDiscovery:Amenity:SeaView',
};

@Component({
  selector: 'app-hotel-detail',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    RouterModule,
    LocalizationPipe,
    BhDatePipe,
    BhLoadingSpinnerComponent,
    BhEmptyStateComponent,
    BhModalComponent,
    BhSearchableSelectComponent,
    BhHotelSearchBarComponent,
  ],
  templateUrl: './hotel-detail.component.html',
  styleUrls: ['./hotel-detail.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class HotelDetailComponent implements OnInit, OnDestroy {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly authService = inject(AuthService);
  private readonly oAuthStorage = inject(OAuthStorage);
  private readonly configState = inject(ConfigStateService);
  private readonly localization = inject(LocalizationService);
  private readonly toastr = inject(BhToastrService);
  private readonly publicHotelService = inject(PublicHotelService);
  readonly wishlist = inject(CustomerWishlistService);
  private readonly reviewService = inject(ReviewService);
  private readonly sessionState = inject(SessionStateService);
  private readonly currentLang = toSignal(this.sessionState.getLanguage$(), { initialValue: 'vi' });
  private readonly listingSearchSession = inject(ListingSearchSessionService);
  private readonly checkoutSession = inject(BookingCheckoutSessionService);
  private readonly breadcrumbService = inject(CustomerBreadcrumbService);
  private readonly realtime = inject(RealtimeConnectionService);
  private readonly scrollRestoration = inject(ScrollRestorationService);
  private readonly destroy$ = new Subject<void>();

  readonly todayStr = this.formatDate(new Date());
  readonly guestOptions = [1, 2, 3, 4, 5, 6, 8, 10, 12, 16, 20];
  readonly roomOptions = [1, 2, 3, 4, 5, 6, 8, 10];
  readonly UnavailableReason = PublicRateUnavailableReason;
  readonly PaymentPolicy = PublicRatePaymentPolicy;

  readonly summaryModalConfig: BhModalConfig = {
    titleKey: '::PublicDiscovery:SummaryModalTitle',
    iconClass: 'bi bi-suitcase-lg text-danger',
    confirmTextKey: '::PublicDiscovery:ProceedToBookingButton',
    cancelTextKey: '::PublicDiscovery:SummaryCloseButton',
    confirmVariant: 'primary',
    hideCancelButton: false,
    size: 'lg',
  };

  // Public Reviews (RM-033)
  private lastLoadedReviewsHotelId = '';
  readonly starBuckets = [5, 4, 3, 2, 1];
  readonly reviewPageSize = 6;
  readonly reviewsResult = signal<PublicHotelReviewsResultDto | null>(null);
  readonly isLoadingReviews = signal<boolean>(false);
  readonly selectedRatingBucket = signal<number | null>(null);
  readonly reviewSortBy = signal<PublicReviewSortBy>(PublicReviewSortBy.Newest);
  readonly reviewPageIndex = signal<number>(0);

  // Report Review Modal (RM-033)
  readonly reportModalOpen = signal<boolean>(false);
  readonly reportTargetReview = signal<PublicHotelReviewItemDto | null>(null);
  readonly reportReason = signal<string>('');
  readonly isReportingReview = signal<boolean>(false);
  readonly reportModalConfig: BhModalConfig = {
    titleKey: '::Reviews:ReportModalTitle',
    iconClass: 'bi bi-flag-fill text-danger',
    confirmTextKey: '::Reviews:ReportConfirmBtn',
    cancelTextKey: '::Common:Cancel',
    confirmVariant: 'danger',
    size: 'md',
  };
  readonly reportPresetKeys = [
    '::Reviews:ReportPresetSpam',
    '::Reviews:ReportPresetOffensive',
    '::Reviews:ReportPresetFake',
  ];

  readonly reviewSortOptions = computed<SelectOption[]>(() => {
    void this.currentLang();
    return [
      { value: PublicReviewSortBy.Newest, label: this.localization.instant('::Reviews:SortNewest') },
      { value: PublicReviewSortBy.HighestScore, label: this.localization.instant('::Reviews:SortHighest') },
      { value: PublicReviewSortBy.LowestScore, label: this.localization.instant('::Reviews:SortLowest') },
    ];
  });

  readonly reviewTotalPages = computed<number>(() =>
    Math.max(1, Math.ceil((this.reviewsResult()?.totalCount ?? 0) / this.reviewPageSize))
  );

  hotelId = '';
  searchDestination = '';
  checkInDate = this.todayStr;
  checkOutDate = this.formatDate(this.addDays(new Date(), 1));
  guests = 2;
  adults = 2;
  children = 0;
  rooms = 1;

  hotel = signal<PublicHotelDetailDto | null>(null);
  availableCities = signal<string[]>([]);
  topSearchCriteria = signal<UnifiedHotelSearchCriteria>(this.listingSearchSession.createDefaultCriteria());
  isLoading = signal<boolean>(true);
  notFound = signal<boolean>(false);
  loadFailed = signal<boolean>(false);

  verifyingQuoteKey = signal<string | null>(null);
  expandedBreakdownKey = signal<string | null>(null);
  isSummaryModalOpen = signal<boolean>(false);
  selectedSummary = signal<StaySelectionSummary | null>(null);
  selectedGalleryIndex = signal<number>(0);
  isDescriptionExpanded = signal<boolean>(false);

  readonly isDescriptionLong = computed<boolean>(() => {
    const desc = (this.hotel()?.description || '').trim();
    return desc.length > 380 || desc.split(/\r?\n/).length > 4;
  });
  isGalleryLightboxOpen = signal<boolean>(false);

  /**
   * Chỉ hiển thị các hạng phòng đáp ứng đúng điều kiện tìm kiếm (đủ sức chứa, đủ số phòng trống và có ít nhất 1 gói giá khả dụng)
   * để tập trung trải nghiệm và tăng tỷ lệ đặt phòng.
   */
  matchingRoomTypes = computed<PublicRoomTypeDetailDto[]>(() => {
    const h = this.hotel();
    if (!h) return [];
    const requiredRooms = Math.max(1, h.rooms || 1);
    return (h.roomTypes ?? []).filter(
      rt =>
        rt.isCapacitySufficient &&
        rt.availableRoomCount >= requiredRooms &&
        rt.ratePlans.some(q => q.isAvailableForSelection)
    );
  });

  get isAuthenticated(): boolean {
    return this.authService.isAuthenticated;
  }

  get isNonCustomerAuthenticated(): boolean {
    return this.isAuthenticated && !isCustomerOnlyRole(this.oAuthStorage, this.configState);
  }

  get minCheckOutDate(): string {
    const checkIn = this.parseDate(this.checkInDate) ?? new Date();
    return this.formatDate(this.addDays(checkIn, 1));
  }

  get availableRoomOptions(): number[] {
    return this.roomOptions.filter(r => r <= this.guests);
  }

  ngOnInit(): void {
    this.wishlist.ensureLoaded();
    this.publicHotelService.getCities().subscribe({
      next: cities => this.availableCities.set(cities ?? []),
      error: () => this.availableCities.set([]),
    });

    combineLatest([this.route.paramMap, this.route.queryParamMap])
      .pipe(takeUntil(this.destroy$))
      .subscribe(([paramMap, queryParamMap]) => {
        const id = paramMap.get('id') ?? '';
        this.hotelId = id;
        this.hydrateStayParams(queryParamMap);

        if (!id || !this.isValidGuid(id)) {
          this.hotel.set(null);
          this.notFound.set(true);
          this.isLoading.set(false);
          return;
        }

        this.fetchHotelDetail();
        void this.realtime.joinPublicHotelAvailability(id);
        if (this.lastLoadedReviewsHotelId !== id) {
          this.lastLoadedReviewsHotelId = id;
          this.selectedRatingBucket.set(null);
          this.reviewSortBy.set(PublicReviewSortBy.Newest);
          this.reviewPageIndex.set(0);
          this.fetchHotelReviews();
        }
      });

    // RM-042 (F1): Đồng bộ tồn kho thời gian thực khi có Hold mới / nhả / hết hạn / chốt đơn
    this.realtime
      .onEventTypes$([RealtimeEventType.RoomInventoryHoldChanged], 350)
      .pipe(takeUntil(this.destroy$))
      .subscribe(evt => {
        if (
          this.hotelId &&
          evt.hotelId &&
          evt.hotelId.toLowerCase() === this.hotelId.toLowerCase()
        ) {
          this.fetchHotelDetail();
        }
      });
  }

  ngOnDestroy(): void {
    void this.realtime.leavePublicHotelAvailability(this.hotelId);
    this.breadcrumbService.clear();
    this.destroy$.next();
    this.destroy$.complete();
  }

  onCheckInChange(): void {
    const checkIn = this.parseDate(this.checkInDate);
    const checkOut = this.parseDate(this.checkOutDate);
    if (checkIn && (!checkOut || checkOut <= checkIn)) {
      this.checkOutDate = this.formatDate(this.addDays(checkIn, 1));
    }
  }

  onGuestsChange(): void {
    this.adults = Math.max(1, this.guests - this.children);
    if (this.adults + this.children !== this.guests) {
      this.children = Math.max(0, this.guests - this.adults);
    }
    if (this.rooms > this.guests) {
      this.rooms = Math.max(1, this.guests);
    }
  }

  onTopSearchSubmit(updated: UnifiedHotelSearchCriteria): void {
    const trimmedDest = updated.destination.trim();
    const currentDest = this.topSearchCriteria().destination.trim();
    const isSameDestination =
      trimmedDest.toLowerCase() === currentDest.toLowerCase();

    if (!isSameDestination) {
      // User searched a different destination -> save to Listing session & jump to /hotels
      this.listingSearchSession.save(updated);
      this.router.navigate(['/hotels']);
      return;
    }

    // Same destination -> update stay dates, guests & rooms directly on this Detail page
    this.searchDestination = trimmedDest;
    this.checkInDate = updated.checkInDate;
    this.checkOutDate = updated.checkOutDate;
    this.adults = updated.adults;
    this.children = updated.children;
    this.guests = updated.adults + updated.children;
    this.rooms = updated.rooms;
    this.updateStayCriteria();
  }

  updateStayCriteria(): void {
    const today = this.parseDate(this.todayStr)!;
    const checkIn = this.parseDate(this.checkInDate);
    const checkOut = this.parseDate(this.checkOutDate);

    if (!checkIn || !checkOut || checkIn < today || checkOut <= checkIn) {
      this.toastr.error('::PublicDiscovery:InvalidStayDatesToast', '::Toastr:Error');
      return;
    }

    if (this.rooms > this.guests) {
      this.rooms = Math.max(1, this.guests);
    }

    this.router.navigate([], {
      relativeTo: this.route,
      queryParams: {
        checkIn: this.checkInDate,
        checkOut: this.checkOutDate,
        guests: this.guests,
        adults: this.adults,
        children: this.children,
        rooms: this.rooms,
      },
      queryParamsHandling: 'merge',
    });
  }

  getQuoteTrackKey(roomTypeId: string, quote: PublicRatePlanQuoteDto): string {
    return `${roomTypeId}:${quote.ratePlanId || 'std'}:${quote.ratePlanCode}`;
  }

  toggleDailyBreakdown(key: string): void {
    this.expandedBreakdownKey.set(this.expandedBreakdownKey() === key ? null : key);
  }

  selectRatePlan(roomType: PublicRoomTypeDetailDto, quote: PublicRatePlanQuoteDto): void {
    if (this.isNonCustomerAuthenticated) {
      this.toastr.warning('::Guard:CustomerOnlyBookingDenied', '::Common:AccessDenied');
      return;
    }

    const currentHotel = this.hotel();
    if (!currentHotel || !quote.isAvailableForSelection || this.verifyingQuoteKey()) {
      return;
    }

    const key = this.getQuoteTrackKey(roomType.id, quote);
    this.verifyingQuoteKey.set(key);

    // Step 1-4: Server-authoritative live verification of availability, capacity, price & policies
    this.publicHotelService
      .verifySelection(currentHotel.id, {
        roomTypeId: roomType.id,
        ratePlanId: quote.ratePlanId ?? undefined,
        checkInDate: this.checkInDate,
        checkOutDate: this.checkOutDate,
        guests: this.guests,
        rooms: this.rooms,
      })
      .subscribe({
        next: verified => {
          this.verifyingQuoteKey.set(null);

          if (!verified.isValid || !verified.verifiedQuote) {
            this.toastr.warning('::PublicDiscovery:SelectionNoLongerAvailable', '::Toastr:Warning');
            this.fetchHotelDetail();
            return;
          }

          this.selectedSummary.set({
            hotelId: verified.hotelId,
            hotelName: verified.hotelName,
            hotelStarRating: verified.hotelStarRating,
            hotelAddress: verified.hotelAddress,
            hotelCity: verified.hotelCity,
            roomTypeId: verified.roomTypeId,
            roomTypeName: verified.roomTypeName,
            sizeSquareMeters: verified.sizeSquareMeters,
            maxOccupancy: verified.maxOccupancy,
            quote: verified.verifiedQuote,
            checkInDate: this.checkInDate,
            checkOutDate: this.checkOutDate,
            nights: verified.nights,
            guests: verified.guests,
            rooms: verified.rooms,
          });
          this.isSummaryModalOpen.set(true);
        },
        error: () => {
          this.verifyingQuoteKey.set(null);
          this.toastr.error('::PublicDiscovery:LoadError', '::Toastr:Error');
        },
      });
  }

  closeSelectionSummary(): void {
    this.isSummaryModalOpen.set(false);
  }

  proceedToBooking(): void {
    if (this.isNonCustomerAuthenticated) {
      this.closeSelectionSummary();
      this.toastr.warning('::Guard:CustomerOnlyBookingDenied', '::Common:AccessDenied');
      return;
    }

    const s = this.selectedSummary();
    if (!s) {
      this.closeSelectionSummary();
      return;
    }

    this.checkoutSession.save({
      hotelId: s.hotelId,
      roomTypeId: s.roomTypeId,
      ratePlanId: s.quote.ratePlanId ?? null,
      checkInDate: s.checkInDate,
      checkOutDate: s.checkOutDate,
      adults: this.adults,
      children: this.children,
      rooms: s.rooms,
    });

    this.closeSelectionSummary();
    this.router.navigate(['/booking'], {
      queryParams: {
        hotelId: s.hotelId,
        roomTypeId: s.roomTypeId,
        ratePlanId: s.quote.ratePlanId ?? undefined,
        checkIn: s.checkInDate,
        checkOut: s.checkOutDate,
        adults: this.adults,
        children: this.children,
        rooms: s.rooms,
      },
    });
  }

  onSummaryModalOpenChange(open: boolean): void {
    this.isSummaryModalOpen.set(open);
  }

  backToList(): void {
    this.router.navigate(['/hotels']);
  }

  scrollToRooms(): void {
    if (typeof document !== 'undefined') {
      document.getElementById('rooms-section')?.scrollIntoView({ behavior: 'smooth', block: 'start' });
    }
  }

  goToLogin(): void {
    this.closeSelectionSummary();
    this.router.navigate(['/auth/login']);
  }

  goToRegister(): void {
    this.closeSelectionSummary();
    this.router.navigate(['/auth/register']);
  }

  getStarArray(rating: number): number[] {
    const safe = Math.max(0, Math.min(5, Math.round(rating || 0)));
    return Array.from({ length: safe }, (_, i) => i);
  }

  formatAmenityLabel(raw: string): string {
    if (!raw) return '';
    const compactKey = raw.replace(/[\s_-]+/g, '').toLowerCase();
    const locKey = AMENITY_LOCALIZATION_MAP[compactKey];
    if (locKey) {
      const translated = this.localization.instant(locKey);
      if (translated && translated !== locKey) {
        return translated;
      }
    }

    // Humanize PascalCase / camelCase / snake_case strings (e.g. "HighSpeedWifi" -> "High Speed Wifi")
    if (!raw.includes(' ')) {
      return raw
        .replace(/[_-]+/g, ' ')
        .replace(/([a-z0-9])([A-Z])/g, '$1 $2')
        .replace(/([A-Z]+)([A-Z][a-z])/g, '$1 $2')
        .trim();
    }

    return raw.trim();
  }

  getPaymentPolicyKey(policy: PublicRatePaymentPolicy): string {
    return policy === PublicRatePaymentPolicy.PrepayBeforeCheckIn
      ? '::PublicDiscovery:PaymentPrepayBeforeCheckIn'
      : '::PublicDiscovery:PaymentPayAtHotel';
  }

  getUnavailableReasonKey(reason: PublicRateUnavailableReason): string {
    switch (reason) {
      case PublicRateUnavailableReason.SoldOut:
        return '::PublicDiscovery:ReasonSoldOut';
      case PublicRateUnavailableReason.ExceedsMaxOccupancy:
        return '::PublicDiscovery:ReasonExceedsCapacity';
      case PublicRateUnavailableReason.ClosedToArrival:
        return '::PublicDiscovery:ReasonCta';
      case PublicRateUnavailableReason.ClosedToDeparture:
        return '::PublicDiscovery:ReasonCtd';
      case PublicRateUnavailableReason.ClosedToArrivalAndDeparture:
        return '::PublicDiscovery:ReasonCtaCtd';
      case PublicRateUnavailableReason.InsufficientRooms:
        return '::PublicDiscovery:ReasonInsufficientRooms';
      default:
        return '::PublicDiscovery:UnavailableButton';
    }
  }

  formatIsoDateShort(isoDate: string): string {
    if (!isoDate) return '';
    const datePart = isoDate.split('T')[0];
    const parts = datePart.split('-');
    if (parts.length === 3) {
      return `${parts[2]}/${parts[1]}/${parts[0]}`;
    }
    return datePart;
  }

  formatCurrencyNumber(value: number): string {
    return new Intl.NumberFormat('vi-VN', { maximumFractionDigits: 0 }).format(value || 0);
  }

  retryLoad(): void {
    this.fetchHotelDetail();
  }

  selectGalleryImage(index: number): void {
    this.selectedGalleryIndex.set(index);
  }

  openGalleryLightbox(index?: number): void {
    if (index !== undefined) {
      this.selectedGalleryIndex.set(index);
    }
    this.isGalleryLightboxOpen.set(true);
  }

  closeGalleryLightbox(): void {
    this.isGalleryLightboxOpen.set(false);
  }

  stepGalleryLightbox(delta: -1 | 1): void {
    const imgs = this.hotel()?.images ?? [];
    if (imgs.length <= 1) return;
    const next = (this.selectedGalleryIndex() + delta + imgs.length) % imgs.length;
    this.selectedGalleryIndex.set(next);
  }

  getBentoGridClass(count: number): string {
    const clamped = Math.max(1, Math.min(7, count));
    return `bh-bento-${clamped}`;
  }

  getVisibleSubImages(images: { id: string; url: string; caption?: string | null }[]): { id: string; url: string; caption?: string | null }[] {
    return images.slice(1, 7);
  }

  private hydrateStayParams(params: import('@angular/router').ParamMap): void {
    const today = this.parseDate(this.todayStr)!;
    const paramCheckIn = this.parseDate(params.get('checkIn') ?? '');
    const paramCheckOut = this.parseDate(params.get('checkOut') ?? '');

    if (paramCheckIn && paramCheckIn >= today && paramCheckOut && paramCheckOut > paramCheckIn) {
      this.checkInDate = this.formatDate(paramCheckIn);
      this.checkOutDate = this.formatDate(paramCheckOut);
    } else {
      this.checkInDate = this.todayStr;
      this.checkOutDate = this.formatDate(this.addDays(today, 1));
    }

    const guestsRaw = params.get('guests');
    const parsedGuests = guestsRaw ? Number(guestsRaw) : NaN;
    const adultsRaw = params.get('adults');
    const parsedAdults = adultsRaw ? Number(adultsRaw) : NaN;
    const childrenRaw = params.get('children');
    const parsedChildren = childrenRaw ? Number(childrenRaw) : NaN;

    if (!Number.isNaN(parsedAdults) && parsedAdults >= 1 && parsedAdults <= 20) {
      this.adults = Math.floor(parsedAdults);
      const maxChildren = Math.min(10, 20 - this.adults);
      this.children =
        !Number.isNaN(parsedChildren) && parsedChildren >= 0
          ? Math.min(maxChildren, Math.floor(parsedChildren))
          : 0;
      this.guests = this.adults + this.children;
    } else {
      this.guests = !Number.isNaN(parsedGuests) && parsedGuests >= 1 && parsedGuests <= 20 ? Math.floor(parsedGuests) : 2;
      this.adults = this.guests;
      this.children = 0;
    }

    this.searchDestination = (params.get('destination') ?? '').trim();

    const roomsRaw = params.get('rooms');
    const parsedRooms = roomsRaw ? Number(roomsRaw) : NaN;
    const maxRooms = Math.min(10, this.adults);
    this.rooms = !Number.isNaN(parsedRooms) && parsedRooms >= 1 && parsedRooms <= maxRooms ? Math.floor(parsedRooms) : 1;

    this.syncTopSearchCriteria(this.searchDestination || this.hotel()?.city || '');
  }

  private syncTopSearchCriteria(destinationText: string): void {
    this.topSearchCriteria.set({
      destination: destinationText,
      checkInDate: this.checkInDate,
      checkOutDate: this.checkOutDate,
      adults: this.adults,
      children: this.children,
      rooms: this.rooms,
    });
  }

  private fetchHotelDetail(): void {
    this.isLoading.set(true);
    this.notFound.set(false);
    this.loadFailed.set(false);

    this.publicHotelService
      .getDetail(this.hotelId, {
        checkInDate: this.checkInDate,
        checkOutDate: this.checkOutDate,
        guests: this.guests,
        rooms: this.rooms,
      })
      .subscribe({
        next: res => {
          this.hotel.set(res);
          this.isDescriptionExpanded.set(false);
          this.breadcrumbService.setDynamicTitle(res?.name);
          this.selectedGalleryIndex.set(0);
          this.syncTopSearchCriteria(this.searchDestination || res.city || '');
          this.isLoading.set(false);
        },
        error: err => {
          this.hotel.set(null);
          this.breadcrumbService.clear();
          if (err?.status === 404) {
            this.notFound.set(true);
          } else {
            this.loadFailed.set(true);
          }
          this.isLoading.set(false);
        },
      });
  }

  // Public Hotel Reviews Helpers (RM-033)
  fetchHotelReviews(): void {
    if (!this.hotelId || !this.isValidGuid(this.hotelId)) return;
    this.isLoadingReviews.set(true);

    this.reviewService
      .getPublicHotelReviews(this.hotelId, {
        ratingBucket: this.selectedRatingBucket(),
        sortBy: this.reviewSortBy(),
        skipCount: this.reviewPageIndex() * this.reviewPageSize,
        maxResultCount: this.reviewPageSize,
      })
      .subscribe({
        next: res => {
          this.reviewsResult.set(res);
          this.isLoadingReviews.set(false);
        },
        error: () => {
          this.isLoadingReviews.set(false);
        },
      });
  }

  selectRatingBucket(bucket: number | null): void {
    const next = this.selectedRatingBucket() === bucket ? null : bucket;
    this.selectedRatingBucket.set(next);
    this.reviewPageIndex.set(0);
    this.fetchHotelReviews();
  }

  onReviewSortChange(value: PublicReviewSortBy | null): void {
    this.reviewSortBy.set(value ?? PublicReviewSortBy.Newest);
    this.reviewPageIndex.set(0);
    this.fetchHotelReviews();
  }

  goToReviewPage(pageIndex: number): void {
    if (pageIndex < 0 || pageIndex >= this.reviewTotalPages() || pageIndex === this.reviewPageIndex()) {
      return;
    }
    this.reviewPageIndex.set(pageIndex);
    this.fetchHotelReviews();
    this.scrollRestoration.scrollToTop({ target: '#hotel-reviews-section' });
  }

  scrollToReviews(): void {
    const el = document.getElementById('hotel-reviews-section');
    if (el) {
      el.scrollIntoView({ behavior: 'smooth', block: 'start' });
    }
  }

  getReviewRatingLabelKey(score?: number | null): string {
    const val = score ?? 0;
    if (val >= 4.5) return '::Reviews:LabelExcellent';
    if (val >= 4.0) return '::Reviews:LabelVeryGood';
    if (val >= 3.5) return '::Reviews:LabelGood';
    if (val >= 3.0) return '::Reviews:LabelFair';
    return '::Reviews:LabelAverage';
  }

  getDistributionCount(star: number): number {
    const dist = this.reviewsResult()?.summary?.starDistribution;
    if (!dist) return 0;
    return Number(dist[star] ?? (dist as Record<string, number>)[String(star)] ?? 0);
  }

  getDistributionPercent(star: number): number {
    const total = this.reviewsResult()?.summary?.totalCount ?? 0;
    if (total <= 0) return 0;
    return Math.round((this.getDistributionCount(star) / total) * 100);
  }

  getCriterionPercent(score?: number | null): number {
    if (!score || score <= 0) return 0;
    return Math.min(100, Math.round((score / 5) * 100));
  }

  resolveReviewAvatarUrl(avatarUrl?: string | null): string | null {
    return this.reviewService.resolveAvatarUrl(avatarUrl);
  }

  resolveReviewPhotoUrl(photoUrl?: string | null): string {
    return this.reviewService.resolveAssetUrl(photoUrl) || '';
  }

  openReportModal(review: PublicHotelReviewItemDto): void {
    if (!this.isAuthenticated) {
      this.toastr.warning(this.localization.instant('::Reviews:ReportLoginRequired'));
      return;
    }
    if (review.isCurrentUserAuthor || review.hasCurrentUserReported) return;
    this.reportTargetReview.set(review);
    this.reportReason.set('');
    this.reportModalOpen.set(true);
  }

  closeReportModal(): void {
    if (this.isReportingReview()) return;
    this.reportModalOpen.set(false);
    this.reportTargetReview.set(null);
    this.reportReason.set('');
  }

  selectReportPreset(key: string): void {
    this.reportReason.set(this.localization.instant(key));
  }

  submitReviewReport(): void {
    const target = this.reportTargetReview();
    if (!target || this.isReportingReview()) return;

    const reason = this.reportReason().trim();
    if (reason.length < 5) {
      this.toastr.warning(this.localization.instant('::Reviews:ReportReasonPlaceholder'));
      return;
    }

    this.isReportingReview.set(true);
    this.reviewService.reportReview(target.id, { reason }).subscribe({
      next: () => {
        this.isReportingReview.set(false);
        this.reportModalOpen.set(false);
        this.reportTargetReview.set(null);
        this.reportReason.set('');
        this.reviewsResult.update(res => {
          if (!res) return res;
          return {
            ...res,
            items: res.items.map(it =>
              it.id === target.id ? { ...it, hasCurrentUserReported: true } : it
            ),
          };
        });
        this.toastr.success(this.localization.instant('::Reviews:ReportSuccess'));
      },
      error: err => {
        this.isReportingReview.set(false);
        this.toastr.error(
          err?.error?.error?.message || this.localization.instant('::Common:Error')
        );
      },
    });
  }

  getGuestInitials(name: string): string {
    const parts = (name || '').trim().split(/\s+/).filter(Boolean);
    if (parts.length === 0) return 'G';
    if (parts.length === 1) return parts[0].slice(0, 2).toUpperCase();
    return (parts[0][0] + parts[parts.length - 1][0]).toUpperCase();
  }

  onToggleHotelWishlist(): void {
    const h = this.hotel();
    if (!h) return;
    const added = this.wishlist.toggle(h.id);
    this.toastr.success(
      this.localization.instant(
        added ? '::PublicDiscovery:WishlistAddedToast' : '::PublicDiscovery:WishlistRemovedToast'
      )
    );
  }

  private isValidGuid(value: string): boolean {
    return /^[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}$/.test(value);
  }

  private addDays(base: Date, days: number): Date {
    const copy = new Date(base.getFullYear(), base.getMonth(), base.getDate());
    copy.setDate(copy.getDate() + days);
    return copy;
  }

  private parseDate(value: string): Date | null {
    if (!value) return null;
    const parts = value.split('-').map(Number);
    if (parts.length !== 3 || parts.some(Number.isNaN)) return null;
    return new Date(parts[0], parts[1] - 1, parts[2]);
  }

  private formatDate(d: Date): string {
    const year = d.getFullYear();
    const month = String(d.getMonth() + 1).padStart(2, '0');
    const day = String(d.getDate()).padStart(2, '0');
    return `${year}-${month}-${day}`;
  }
}
