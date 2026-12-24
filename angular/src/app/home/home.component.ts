import { ChangeDetectionStrategy, Component, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { Router, RouterModule } from '@angular/router';
import { AuthService, ConfigStateService, LocalizationPipe, LocalizationService } from '@abp/ng.core';
import { OAuthStorage } from 'angular-oauth2-oidc';
import { formatAmenityDisplayLabel } from '../shared/utils/amenity-label.util';
import { formatShortCityName } from '../shared/utils/city-label.util';
import { BhEmptyStateComponent } from '../shared/components/empty-state/bh-empty-state.component';
import { BhHotelSearchBarComponent } from '../public/components/hotel-search-bar/bh-hotel-search-bar.component';
import { PublicHotelService } from '../public/services/public-hotel.service';
import { ListingSearchSessionService } from '../public/services/listing-search-session.service';
import { CustomerWishlistService } from '../public/services/customer-wishlist.service';
import {
  PublicHotelSummaryDto,
  PublicPopularDestinationDto,
  UnifiedHotelSearchCriteria,
} from '../public/models/public-hotel.models';
import {
  CustomerPlatformPromotionService,
  PublicPlatformPromotionDto,
} from '../public/services/customer-platform-promotion.service';
import { isCustomerOnlyRole } from '../admin/guards/role-based-redirect.guard';
import { BhToastrService } from '../shared/components/toastr/bh-toastr.service';
import { BhDatePipe } from '../shared/pipes/bh-date.pipe';

interface TrustPillarItem {
  icon: string;
  titleKey: string;
  descKey: string;
}

@Component({
  selector: 'app-home',
  standalone: true,
  imports: [
    CommonModule,
    RouterModule,
    LocalizationPipe,
    BhEmptyStateComponent,
    BhHotelSearchBarComponent,
    BhDatePipe,
  ],
  templateUrl: './home.component.html',
  styleUrls: ['./home.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class HomeComponent implements OnInit {
  private readonly authService = inject(AuthService);
  private readonly oAuthStorage = inject(OAuthStorage);
  private readonly configState = inject(ConfigStateService);
  private readonly router = inject(Router);
  private readonly localization = inject(LocalizationService);
  private readonly toastr = inject(BhToastrService);
  private readonly publicHotelService = inject(PublicHotelService);
  private readonly listingSearchSession = inject(ListingSearchSessionService);
  private readonly platformDealsService = inject(CustomerPlatformPromotionService);
  readonly wishlist = inject(CustomerWishlistService);

  searchCriteria: UnifiedHotelSearchCriteria = this.listingSearchSession.createDefaultCriteria();

  readonly featuredHotels = signal<PublicHotelSummaryDto[]>([]);
  readonly popularDestinations = signal<PublicPopularDestinationDto[]>([]);
  readonly selectedCityTab = signal<string>('');
  readonly isSwitchingCityTab = signal<boolean>(false);

  readonly platformDeals = signal<PublicPlatformPromotionDto[]>([]);
  readonly claimingDealId = signal<string | null>(null);
  readonly availableCities = signal<string[]>([]);
  readonly totalActiveHotelsCount = signal<number>(0);
  readonly totalCitiesCount = signal<number>(0);
  readonly isLoading = signal<boolean>(true);
  readonly loadFailed = signal<boolean>(false);

  readonly skeletonPlaceholders = [1, 2, 3];

  readonly trustPillars: TrustPillarItem[] = [
    {
      icon: 'bi bi-tag-fill',
      titleKey: '::Home:TrustPriceTitle',
      descKey: '::Home:TrustPriceDesc',
    },
    {
      icon: 'bi bi-shield-lock-fill',
      titleKey: '::Home:TrustLockTitle',
      descKey: '::Home:TrustLockDesc',
    },
    {
      icon: 'bi bi-ticket-perforated-fill',
      titleKey: '::Home:TrustDealsTitle',
      descKey: '::Home:TrustDealsDesc',
    },
    {
      icon: 'bi bi-patch-check-fill',
      titleKey: '::Home:TrustReviewsTitle',
      descKey: '::Home:TrustReviewsDesc',
    },
  ];

  private readonly featuredByCityCache = new Map<string, PublicHotelSummaryDto[]>();
  private cityRequestSeq = 0;

  get hasLoggedIn(): boolean {
    return this.authService.isAuthenticated;
  }

  get isCustomerRoleOnly(): boolean {
    if (!this.hasLoggedIn) return false;
    return isCustomerOnlyRole(this.oAuthStorage, this.configState);
  }

  ngOnInit(): void {
    this.wishlist.ensureLoaded();
    this.loadHomeData();
  }

  loadHomeData(): void {
    this.featuredByCityCache.clear();
    const seq = ++this.cityRequestSeq;
    this.selectedCityTab.set('');
    this.isSwitchingCityTab.set(false);
    this.isLoading.set(true);
    this.loadFailed.set(false);

    this.publicHotelService.getFeatured(6).subscribe({
      next: res => {
        if (seq !== this.cityRequestSeq) return;
        const hotels = res.hotels ?? [];
        this.featuredHotels.set(hotels);
        this.featuredByCityCache.set('', hotels);
        this.popularDestinations.set(res.popularDestinations ?? []);
        this.totalActiveHotelsCount.set(res.totalActiveHotelsCount ?? 0);
        this.totalCitiesCount.set(res.totalCitiesCount ?? 0);
        this.isLoading.set(false);
      },
      error: () => {
        if (seq !== this.cityRequestSeq) return;
        this.featuredHotels.set([]);
        this.popularDestinations.set([]);
        this.loadFailed.set(true);
        this.isLoading.set(false);
      },
    });

    this.publicHotelService.getCities().subscribe({
      next: cities => this.availableCities.set(cities ?? []),
      error: () => this.availableCities.set([]),
    });

    this.platformDealsService.getPublicList(4).subscribe({
      next: deals => this.platformDeals.set(deals ?? []),
      error: () => this.platformDeals.set([]),
    });
  }

  selectCityTab(city: string): void {
    const normalized = (city || '').trim();
    if (normalized === this.selectedCityTab()) {
      return;
    }

    this.selectedCityTab.set(normalized);
    const cacheKey = normalized.toLowerCase();
    const cached = this.featuredByCityCache.get(cacheKey);
    if (cached) {
      this.cityRequestSeq++;
      this.isSwitchingCityTab.set(false);
      this.featuredHotels.set(cached);
      return;
    }

    const seq = ++this.cityRequestSeq;
    this.isSwitchingCityTab.set(true);

    this.publicHotelService.getFeatured(6, normalized || null).subscribe({
      next: res => {
        if (seq !== this.cityRequestSeq) return;
        const hotels = res.hotels ?? [];
        this.featuredByCityCache.set(cacheKey, hotels);
        this.featuredHotels.set(hotels);
        this.isSwitchingCityTab.set(false);
      },
      error: () => {
        if (seq !== this.cityRequestSeq) return;
        this.isSwitchingCityTab.set(false);
        this.toastr.error(
          this.localization.instant('::PublicDiscovery:LoadError'),
          this.localization.instant('::Toastr:Error'),
        );
      },
    });
  }

  exploreDestination(city: string): void {
    const normalized = (city || '').trim();
    const criteria: UnifiedHotelSearchCriteria = {
      ...this.searchCriteria,
      destination: normalized,
    };
    this.searchCriteria = criteria;
    this.listingSearchSession.save(criteria);
    void this.router.navigate(['/hotels']);
  }

  onToggleWishlist(hotel: PublicHotelSummaryDto, event: MouseEvent): void {
    event.stopPropagation();
    event.preventDefault();
    this.wishlist.toggle(hotel.id);
  }

  claimPlatformDeal(deal: PublicPlatformPromotionDto): void {
    if (!this.hasLoggedIn) {
      this.toastr.info('::CustomerDeals:LoginToClaimToast', '::Toastr:Info');
      void this.router.navigate(['/auth/login'], { queryParams: { returnUrl: '/deals' } });
      return;
    }

    if (!this.isCustomerRoleOnly) {
      this.toastr.warning('::BookingHotel:CustomerOnlyDealsAction', '::Toastr:Warning');
      return;
    }

    if (this.claimingDealId() || deal.isClaimed) {
      return;
    }

    this.claimingDealId.set(deal.id);
    this.platformDealsService.claim(deal.id).subscribe({
      next: res => {
        this.claimingDealId.set(null);
        this.platformDeals.update(list =>
          list.map(d =>
            d.id === deal.id
              ? { ...d, isClaimed: true, canClaim: false, claimedAt: res.claimedAt }
              : d
          )
        );
        this.toastr.success(
          this.localization.instant(
            res.alreadyClaimed
              ? '::CustomerDeals:AlreadyClaimedToast'
              : '::CustomerDeals:ClaimSuccessToast',
            res.code
          ),
          '::Toastr:Success'
        );
      },
      error: err => {
        this.claimingDealId.set(null);
        this.toastr.error(
          err?.error?.error?.message || this.localization.instant('::Common:ErrorOccurred'),
          '::Toastr:Error'
        );
      },
    });
  }

  formatAmenityLabel(raw: string): string {
    return formatAmenityDisplayLabel(raw, this.localization);
  }

  formatCityLabel(city: string): string {
    return formatShortCityName(city);
  }

  formatVnd(value: number | null | undefined): string {
    return new Intl.NumberFormat('vi-VN', { maximumFractionDigits: 0 }).format(value ?? 0);
  }

  getReviewRatingLabelKey(score?: number | null): string {
    const val = score ?? 0;
    if (val >= 4.5) return '::Reviews:LabelExcellent';
    if (val >= 4.0) return '::Reviews:LabelVeryGood';
    if (val >= 3.5) return '::Reviews:LabelGood';
    if (val >= 3.0) return '::Reviews:LabelFair';
    return '::Reviews:LabelAverage';
  }

  onSearchSubmit(criteria: UnifiedHotelSearchCriteria): void {
    this.searchCriteria = criteria;
    this.listingSearchSession.save(criteria);
    void this.router.navigate(['/hotels']);
  }

  viewHotelDetail(hotelId: string): void {
    const totalGuests = this.searchCriteria.adults + this.searchCriteria.children;
    const queryParams: Record<string, string | number> = {
      checkIn: this.searchCriteria.checkInDate,
      checkOut: this.searchCriteria.checkOutDate,
      guests: totalGuests,
      adults: this.searchCriteria.adults,
      children: this.searchCriteria.children,
      rooms: this.searchCriteria.rooms,
    };
    if (this.searchCriteria.destination.trim()) {
      queryParams['destination'] = this.searchCriteria.destination.trim();
    }

    void this.router.navigate(['/hotels', hotelId], { queryParams });
  }

  getStarArray(rating: number): number[] {
    const safe = Math.max(0, Math.min(5, Math.round(rating || 0)));
    return Array.from({ length: safe }, (_, i) => i);
  }

  login(): void {
    this.authService.navigateToLogin();
  }
}
