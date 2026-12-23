import { ChangeDetectionStrategy, Component, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { Router, RouterModule } from '@angular/router';
import { AuthService, ConfigStateService, LocalizationPipe, LocalizationService } from '@abp/ng.core';
import { OAuthStorage } from 'angular-oauth2-oidc';
import { formatAmenityDisplayLabel } from '../shared/utils/amenity-label.util';
import { BhLoadingSpinnerComponent } from '../shared/components/loading-spinner/bh-loading-spinner.component';
import { BhEmptyStateComponent } from '../shared/components/empty-state/bh-empty-state.component';
import { BhHotelSearchBarComponent } from '../public/components/hotel-search-bar/bh-hotel-search-bar.component';
import { PublicHotelService } from '../public/services/public-hotel.service';
import { ListingSearchSessionService } from '../public/services/listing-search-session.service';
import { PublicHotelSummaryDto, UnifiedHotelSearchCriteria } from '../public/models/public-hotel.models';
import {
  CustomerPlatformPromotionService,
  PublicPlatformPromotionDto,
} from '../public/services/customer-platform-promotion.service';
import { isCustomerOnlyRole } from '../admin/guards/role-based-redirect.guard';
import { BhToastrService } from '../shared/components/toastr/bh-toastr.service';
import { BhDatePipe } from '../shared/pipes/bh-date.pipe';

interface AmenityItem {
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
    BhLoadingSpinnerComponent,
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

  searchCriteria: UnifiedHotelSearchCriteria = this.listingSearchSession.createDefaultCriteria();

  featuredHotels = signal<PublicHotelSummaryDto[]>([]);
  platformDeals = signal<PublicPlatformPromotionDto[]>([]);
  claimingDealId = signal<string | null>(null);
  availableCities = signal<string[]>([]);
  totalActiveHotelsCount = signal<number>(0);
  totalCitiesCount = signal<number>(0);
  isLoading = signal<boolean>(true);
  loadFailed = signal<boolean>(false);

  readonly amenities: AmenityItem[] = [
    {
      icon: 'bi bi-bell',
      titleKey: '::Landing:AmenityRoomService',
      descKey: '::Landing:AmenityRoomServiceDesc',
    },
    {
      icon: 'bi bi-water',
      titleKey: '::Landing:AmenityInfinityPool',
      descKey: '::Landing:AmenityInfinityPoolDesc',
    },
    {
      icon: 'bi bi-cup-hot',
      titleKey: '::Landing:AmenityFineDining',
      descKey: '::Landing:AmenityFineDiningDesc',
    },
    {
      icon: 'bi bi-car-front',
      titleKey: '::Landing:AmenityAirportShuttle',
      descKey: '::Landing:AmenityAirportShuttleDesc',
    },
  ];

  get hasLoggedIn(): boolean {
    return this.authService.isAuthenticated;
  }

  formatAmenityLabel(raw: string): string {
    return formatAmenityDisplayLabel(raw, this.localization);
  }

  ngOnInit(): void {
    this.loadHomeData();
  }

  loadHomeData(): void {
    this.isLoading.set(true);
    this.loadFailed.set(false);

    this.publicHotelService.getFeatured(6).subscribe({
      next: res => {
        this.featuredHotels.set(res.hotels ?? []);
        this.totalActiveHotelsCount.set(res.totalActiveHotelsCount ?? 0);
        this.totalCitiesCount.set(res.totalCitiesCount ?? 0);
        this.isLoading.set(false);
      },
      error: () => {
        this.featuredHotels.set([]);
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

  get isCustomerRoleOnly(): boolean {
    if (!this.hasLoggedIn) return false;
    return isCustomerOnlyRole(this.oAuthStorage, this.configState);
  }

  claimPlatformDeal(deal: PublicPlatformPromotionDto): void {
    if (!this.hasLoggedIn) {
      this.toastr.info('::CustomerDeals:LoginToClaimToast', '::Toastr:Info');
      this.router.navigate(['/auth/login'], { queryParams: { returnUrl: '/deals' } });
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

  formatDealVnd(value: number | null | undefined): string {
    return new Intl.NumberFormat('vi-VN', { maximumFractionDigits: 0 }).format(value ?? 0);
  }

  onSearchSubmit(criteria: UnifiedHotelSearchCriteria): void {
    this.searchCriteria = criteria;
    this.listingSearchSession.save(criteria);
    this.router.navigate(['/hotels']);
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

    this.router.navigate(['/hotels', hotelId], { queryParams });
  }

  getStarArray(rating: number): number[] {
    const safe = Math.max(0, Math.min(5, Math.round(rating || 0)));
    return Array.from({ length: safe }, (_, i) => i);
  }

  login(): void {
    this.authService.navigateToLogin();
  }
}
