import { ChangeDetectionStrategy, Component, OnDestroy, OnInit, computed, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterModule } from '@angular/router';
import { AuthService, LocalizationPipe, LocalizationService } from '@abp/ng.core';
import { Subject, combineLatest, takeUntil } from 'rxjs';
import { BhLoadingSpinnerComponent } from '../../../shared/components/loading-spinner/bh-loading-spinner.component';
import { BhEmptyStateComponent } from '../../../shared/components/empty-state/bh-empty-state.component';
import { BhModalComponent } from '../../../shared/components/modal/bh-modal.component';
import { BhToastrService } from '../../../shared/components/toastr/bh-toastr.service';
import { BhModalConfig } from '../../../shared/models/ui-models';
import { BhHotelSearchBarComponent } from '../../components/hotel-search-bar/bh-hotel-search-bar.component';
import { PublicHotelService } from '../../services/public-hotel.service';
import { ListingSearchSessionService } from '../../services/listing-search-session.service';
import { BookingCheckoutSessionService } from '../../services/booking-checkout-session.service';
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
  highspeedwifi: '::PublicDiscovery:Amenity:HighSpeedWifi',
  wifi: '::PublicDiscovery:Amenity:HighSpeedWifi',
  freewifi: '::PublicDiscovery:Amenity:HighSpeedWifi',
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
    BhLoadingSpinnerComponent,
    BhEmptyStateComponent,
    BhModalComponent,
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
  private readonly localization = inject(LocalizationService);
  private readonly toastr = inject(BhToastrService);
  private readonly publicHotelService = inject(PublicHotelService);
  private readonly listingSearchSession = inject(ListingSearchSessionService);
  private readonly checkoutSession = inject(BookingCheckoutSessionService);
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

  get minCheckOutDate(): string {
    const checkIn = this.parseDate(this.checkInDate) ?? new Date();
    return this.formatDate(this.addDays(checkIn, 1));
  }

  get availableRoomOptions(): number[] {
    return this.roomOptions.filter(r => r <= this.guests);
  }

  ngOnInit(): void {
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
      });
  }

  ngOnDestroy(): void {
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
          this.selectedGalleryIndex.set(0);
          this.syncTopSearchCriteria(this.searchDestination || res.city || '');
          this.isLoading.set(false);
        },
        error: err => {
          this.hotel.set(null);
          if (err?.status === 404) {
            this.notFound.set(true);
          } else {
            this.loadFailed.set(true);
          }
          this.isLoading.set(false);
        },
      });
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
