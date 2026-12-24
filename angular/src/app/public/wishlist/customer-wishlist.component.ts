import {
  ChangeDetectionStrategy,
  Component,
  OnDestroy,
  OnInit,
  computed,
  effect,
  inject,
  signal,
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { DomSanitizer, SafeResourceUrl } from '@angular/platform-browser';
import { Router, RouterModule } from '@angular/router';
import { toSignal } from '@angular/core/rxjs-interop';
import { AuthService, LocalizationPipe, LocalizationService, SessionStateService } from '@abp/ng.core';
import { formatAmenityDisplayLabel } from '../../shared/utils/amenity-label.util';
import { formatShortCityName } from '../../shared/utils/city-label.util';
import { BhEmptyStateComponent } from '../../shared/components/empty-state/bh-empty-state.component';
import { BhModalComponent } from '../../shared/components/modal/bh-modal.component';
import {
  BhSearchableSelectComponent,
  SelectOption,
} from '../../shared/components/searchable-select/bh-searchable-select.component';
import { BhToastrService } from '../../shared/components/toastr/bh-toastr.service';
import { BhModalConfig } from '../../shared/models/ui-models';
import { BhHotelSearchBarComponent } from '../components/hotel-search-bar/bh-hotel-search-bar.component';
import { PublicHotelService } from '../services/public-hotel.service';
import { ListingSearchSessionService } from '../services/listing-search-session.service';
import { CustomerWishlistService } from '../services/customer-wishlist.service';
import {
  PublicHotelSummaryDto,
  UnifiedHotelSearchCriteria,
} from '../models/public-hotel.models';

type WishlistSortMode = 'recent' | 'priceAsc' | 'priceDesc' | 'reviewDesc' | 'starDesc';

@Component({
  selector: 'app-customer-wishlist',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    RouterModule,
    LocalizationPipe,
    BhEmptyStateComponent,
    BhModalComponent,
    BhSearchableSelectComponent,
    BhHotelSearchBarComponent,
  ],
  templateUrl: './customer-wishlist.component.html',
  styleUrls: ['./customer-wishlist.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CustomerWishlistComponent implements OnInit, OnDestroy {
  private readonly router = inject(Router);
  private readonly sanitizer = inject(DomSanitizer);
  private readonly authService = inject(AuthService);
  private readonly toastr = inject(BhToastrService);
  private readonly publicHotelService = inject(PublicHotelService);
  private readonly listingSearchSession = inject(ListingSearchSessionService);
  private readonly localization = inject(LocalizationService);
  private readonly sessionState = inject(SessionStateService);
  readonly wishlist = inject(CustomerWishlistService);

  private readonly currentLang = toSignal(this.sessionState.getLanguage$(), { initialValue: 'vi' });
  readonly skeletonItems = [1, 2, 3];
  readonly maxCompareCount = 3;

  readonly searchCriteria = signal<UnifiedHotelSearchCriteria>(
    this.listingSearchSession.createDefaultCriteria()
  );

  // Loaded hotel summaries from Backend for saved IDs
  readonly loadedHotels = signal<PublicHotelSummaryDto[]>([]);
  readonly isLoadingHotels = signal<boolean>(true);
  readonly loadFailed = signal<boolean>(false);
  readonly nights = signal<number>(1);

  // Instant client-side city filter & 5-mode sorting (F2)
  readonly selectedCity = signal<string>('');
  readonly sortMode = signal<WishlistSortMode>('recent');

  // Side-by-side comparison state (Q2)
  readonly compareIds = signal<string[]>([]);
  readonly compareModalOpen = signal<boolean>(false);

  // Clear All confirmation modal
  readonly clearAllModalOpen = signal<boolean>(false);

  // Map modal (Q2 from RM-036)
  readonly mapModalOpen = signal<boolean>(false);
  readonly mapTargetHotel = signal<PublicHotelSummaryDto | null>(null);

  private lastFetchKey = '';

  readonly clearAllModalConfig: BhModalConfig = {
    titleKey: '::Wishlist:ClearAllModalTitle',
    iconClass: 'bi bi-trash3-fill text-danger',
    confirmTextKey: '::Wishlist:ClearAllConfirmBtn',
    cancelTextKey: '::Common:Cancel',
    confirmVariant: 'danger',
    size: 'sm',
  };

  readonly compareModalConfig: BhModalConfig = {
    titleKey: '::Wishlist:CompareModalTitle',
    iconClass: 'bi bi-layout-split text-danger',
    confirmTextKey: '::PublicDiscovery:SummaryCloseButton',
    confirmVariant: 'primary',
    hideCancelButton: true,
    size: 'xl',
  };

  readonly mapModalConfig: BhModalConfig = {
    titleKey: '::PublicDiscovery:MapModalTitle',
    iconClass: 'bi bi-geo-alt-fill text-danger',
    confirmTextKey: '::PublicDiscovery:SummaryCloseButton',
    confirmVariant: 'primary',
    hideCancelButton: true,
    size: 'lg',
  };

  get isAuthenticated(): boolean {
    return this.authService.isAuthenticated;
  }

  readonly availableCities = computed<string[]>(() => {
    const cities = Array.from(
      new Set(
        this.loadedHotels()
          .map(h => (h.city || '').trim())
          .filter(Boolean)
      )
    );
    return cities.sort((a, b) => a.localeCompare(b));
  });

  readonly citySelectOptions = computed<SelectOption[]>(() => {
    void this.currentLang();
    return [
      { value: '', label: this.localization.instant('::PublicDiscovery:FilterAllCities') },
      ...this.availableCities().map(c => ({ value: c, label: formatShortCityName(c) })),
    ];
  });

  readonly sortSelectOptions = computed<SelectOption[]>(() => {
    void this.currentLang();
    return [
      { value: 'recent', label: this.localization.instant('::Wishlist:SortRecentlySaved') },
      { value: 'priceAsc', label: this.localization.instant('::PublicDiscovery:SortPriceAsc') },
      { value: 'priceDesc', label: this.localization.instant('::PublicDiscovery:SortPriceDesc') },
      { value: 'reviewDesc', label: this.localization.instant('::PublicDiscovery:SortReviewScoreDesc') },
      { value: 'starDesc', label: this.localization.instant('::PublicDiscovery:SortStarDesc') },
    ];
  });

  // F2 + Q3: Count of saved hotels hidden because they are currently unavailable or unpriced
  readonly hiddenUnavailableCount = computed<number>(() => {
    if (!this.wishlist.isLoaded() || this.isLoadingHotels() || this.loadFailed()) return 0;
    return Math.max(0, this.wishlist.count() - this.loadedHotels().length);
  });

  readonly displayedHotels = computed<PublicHotelSummaryDto[]>(() => {
    const cityFilter = this.selectedCity().trim().toLowerCase();
    const keyword = this.searchCriteria().destination.trim().toLowerCase();
    const orderLookup = new Map<string, number>();
    this.wishlist.favoriteIds().forEach((id, index) => orderLookup.set(id, index));

    let list = this.loadedHotels().filter(h => {
      if (cityFilter && (h.city || '').trim().toLowerCase() !== cityFilter) {
        return false;
      }
      if (keyword) {
        const hay = `${h.name} ${h.city} ${formatShortCityName(h.city)} ${h.address}`.toLowerCase();
        if (!hay.includes(keyword)) return false;
      }
      return true;
    });

    const mode = this.sortMode();
    list = [...list].sort((a, b) => {
      switch (mode) {
        case 'priceAsc':
          return (a.startingNightlyPrice ?? Number.MAX_SAFE_INTEGER) -
            (b.startingNightlyPrice ?? Number.MAX_SAFE_INTEGER);
        case 'priceDesc':
          return (b.startingNightlyPrice ?? 0) - (a.startingNightlyPrice ?? 0);
        case 'reviewDesc': {
          const hasA = (a.reviewCount ?? 0) > 0 ? 1 : 0;
          const hasB = (b.reviewCount ?? 0) > 0 ? 1 : 0;
          if (hasA !== hasB) return hasB - hasA;
          const scoreDiff = (b.reviewScore ?? 0) - (a.reviewScore ?? 0);
          if (scoreDiff !== 0) return scoreDiff;
          return (b.reviewCount ?? 0) - (a.reviewCount ?? 0);
        }
        case 'starDesc':
          return (b.starRating ?? 0) - (a.starRating ?? 0);
        case 'recent':
        default:
          return (orderLookup.get(a.id) ?? 9999) - (orderLookup.get(b.id) ?? 9999);
      }
    });

    return list;
  });

  readonly comparedHotels = computed<PublicHotelSummaryDto[]>(() => {
    const map = new Map(this.loadedHotels().map(h => [h.id, h]));
    return this.compareIds()
      .map(id => map.get(id))
      .filter((h): h is PublicHotelSummaryDto => !!h);
  });

  readonly bestComparePrice = computed<number | null>(() => {
    const prices = this.comparedHotels()
      .map(h => h.startingNightlyPrice)
      .filter((p): p is number => p != null && p > 0);
    if (prices.length === 0) return null;
    return Math.min(...prices);
  });

  readonly mapEmbedUrl = computed<SafeResourceUrl | null>(() => {
    const h = this.mapTargetHotel();
    if (!h) return null;
    const q = encodeURIComponent(`${h.address}, ${h.city}`);
    return this.sanitizer.bypassSecurityTrustResourceUrl(
      `https://maps.google.com/maps?q=${q}&t=&z=15&ie=UTF8&iwloc=&output=embed`
    );
  });

  readonly mapExternalUrl = computed<string>(() => {
    const h = this.mapTargetHotel();
    if (!h) return 'https://www.google.com/maps';
    const q = encodeURIComponent(`${h.name}, ${h.address}, ${h.city}`);
    return `https://www.google.com/maps/search/?api=1&query=${q}`;
  });

  constructor() {
    // F1: Wait until CustomerWishlistService finishes async DB load/sync before fetching hotel cards
    effect(() => {
      const loaded = this.wishlist.isLoaded();
      const favIds = this.wishlist.favoriteIds();
      const criteria = this.searchCriteria();

      if (!loaded) {
        this.isLoadingHotels.set(true);
        return;
      }

      if (favIds.length === 0) {
        this.lastFetchKey = '';
        this.loadedHotels.set([]);
        this.compareIds.set([]);
        this.isLoadingHotels.set(false);
        this.loadFailed.set(false);
        return;
      }

      // Prune compareIds if any hotel was unfavorited elsewhere
      const favSet = new Set(favIds);
      const currentCompare = this.compareIds();
      if (currentCompare.some(id => !favSet.has(id))) {
        this.compareIds.set(currentCompare.filter(id => favSet.has(id)));
      }

      const sortedIdsKey = [...favIds].sort().join(',');
      const fetchKey = `${sortedIdsKey}|${criteria.checkInDate}|${criteria.checkOutDate}|${criteria.adults}|${criteria.children}|${criteria.rooms}`;
      if (fetchKey === this.lastFetchKey) {
        return;
      }
      this.lastFetchKey = fetchKey;
      this.fetchSavedHotels(favIds, criteria);
    });
  }

  ngOnInit(): void {
    const savedWishlistFilters = this.listingSearchSession.loadWishlistFilters();
    if (savedWishlistFilters) {
      this.selectedCity.set(savedWishlistFilters.selectedCity);
      this.sortMode.set(savedWishlistFilters.sortMode);
      this.searchCriteria.set({ ...savedWishlistFilters.searchCriteria, destination: '' });
    } else {
      const savedSearch = this.listingSearchSession.load();
      if (savedSearch) {
        this.searchCriteria.set({ ...savedSearch, destination: '' });
      }
    }
    this.wishlist.ensureLoaded();
  }

  ngOnDestroy(): void {
    const currentNav = this.router.getCurrentNavigation();
    const targetUrl =
      currentNav?.finalUrl?.toString() ??
      currentNav?.extractedUrl?.toString() ??
      this.router.url;
    const path = targetUrl.split('?')[0].split('#')[0].replace(/\/+$/, '') || '/';
    if (path === '/wishlist') {
      this.listingSearchSession.saveWishlistFilters({
        selectedCity: this.selectedCity(),
        sortMode: this.sortMode(),
        searchCriteria: this.searchCriteria(),
      });
      return;
    }
    this.listingSearchSession.clearWishlistFilters();
  }

  onSearchBarSubmit(updated: UnifiedHotelSearchCriteria): void {
    this.searchCriteria.set(updated);
  }

  onCityChange(value: string | null): void {
    this.selectedCity.set(value || '');
  }

  onSortChange(value: string | null): void {
    this.sortMode.set((value as WishlistSortMode) || 'recent');
  }

  removeFavorite(hotel: PublicHotelSummaryDto, event: MouseEvent): void {
    event.stopPropagation();
    event.preventDefault();
    this.wishlist.toggle(hotel.id);
    this.loadedHotels.update(list => list.filter(h => h.id !== hotel.id));
    this.compareIds.update(ids => ids.filter(id => id !== hotel.id));
    this.toastr.success(this.localization.instant('::PublicDiscovery:WishlistRemovedToast'));
  }

  openClearAllModal(): void {
    if (this.wishlist.count() === 0) return;
    this.clearAllModalOpen.set(true);
  }

  confirmClearAll(): void {
    this.wishlist.clearAll();
    this.loadedHotels.set([]);
    this.compareIds.set([]);
    this.selectedCity.set('');
    this.clearAllModalOpen.set(false);
    this.toastr.success(this.localization.instant('::Wishlist:ClearAllSuccess'));
  }

  toggleCompare(hotel: PublicHotelSummaryDto, event: MouseEvent): void {
    event.stopPropagation();
    event.preventDefault();
    const current = this.compareIds();
    if (current.includes(hotel.id)) {
      this.compareIds.set(current.filter(id => id !== hotel.id));
      return;
    }
    if (current.length >= this.maxCompareCount) {
      this.toastr.warning(this.localization.instant('::Wishlist:CompareLimitWarning'));
      return;
    }
    this.compareIds.set([...current, hotel.id]);
  }

  isComparing(hotelId: string): boolean {
    return this.compareIds().includes(hotelId);
  }

  removeFromCompare(hotelId: string): void {
    this.compareIds.update(ids => ids.filter(id => id !== hotelId));
    if (this.compareIds().length < 2 && this.compareModalOpen()) {
      this.compareModalOpen.set(false);
    }
  }

  clearCompareSelection(): void {
    this.compareIds.set([]);
    this.compareModalOpen.set(false);
  }

  openCompareModal(): void {
    if (this.comparedHotels().length < 2) {
      this.toastr.warning(this.localization.instant('::Wishlist:CompareNeedTwoHint'));
      return;
    }
    this.compareModalOpen.set(true);
  }

  openMapModal(hotel: PublicHotelSummaryDto, event: MouseEvent): void {
    event.stopPropagation();
    event.preventDefault();
    this.mapTargetHotel.set(hotel);
    this.mapModalOpen.set(true);
  }

  closeMapModal(): void {
    this.mapModalOpen.set(false);
    this.mapTargetHotel.set(null);
  }

  viewHotelDetail(hotelId: string): void {
    const c = this.searchCriteria();
    const totalGuests = c.adults + c.children;
    const queryParams: Record<string, string | number> = {
      checkIn: c.checkInDate,
      checkOut: c.checkOutDate,
      guests: totalGuests,
      adults: c.adults,
      children: c.children,
      rooms: c.rooms,
    };

    const urlTree = this.router.createUrlTree(['/hotels', hotelId], { queryParams });
    const url = this.router.serializeUrl(urlTree);

    if (typeof window !== 'undefined') {
      window.open(url, '_blank', 'noopener');
    } else {
      this.router.navigateByUrl(urlTree);
    }
  }

  exploreHotels(): void {
    this.router.navigate(['/hotels']);
  }

  clearCityFilter(): void {
    this.selectedCity.set('');
    this.searchCriteria.update(c => ({ ...c, destination: '' }));
  }

  retryLoad(): void {
    this.lastFetchKey = '';
    const favIds = this.wishlist.favoriteIds();
    if (favIds.length > 0) {
      this.fetchSavedHotels(favIds, this.searchCriteria());
    }
  }

  formatCity(city?: string | null): string {
    return formatShortCityName(city);
  }

  getStarArray(rating: number): number[] {
    const safe = Math.max(0, Math.min(5, Math.round(rating || 0)));
    return Array.from({ length: safe }, (_, i) => i);
  }

  getAmenityLabel(rawAmenity: string): string {
    return formatAmenityDisplayLabel(rawAmenity, this.localization);
  }

  getVisibleCardAmenities(amenities: string[]): string[] {
    return (amenities || []).slice(0, 3);
  }

  getHiddenCardAmenitiesTooltip(amenities: string[]): string {
    return (amenities || [])
      .slice(3)
      .map(a => this.getAmenityLabel(a))
      .join(', ');
  }

  getReviewRatingLabelKey(score?: number | null): string {
    const val = score ?? 0;
    if (val >= 4.5) return '::Reviews:LabelExcellent';
    if (val >= 4.0) return '::Reviews:LabelVeryGood';
    if (val >= 3.5) return '::Reviews:LabelGood';
    if (val >= 3.0) return '::Reviews:LabelFair';
    return '::Reviews:LabelAverage';
  }

  formatAmountVnd(amount?: number | null): string {
    return Math.round(amount ?? 0).toLocaleString('vi-VN');
  }

  isBestComparePrice(hotel: PublicHotelSummaryDto): boolean {
    const best = this.bestComparePrice();
    return best != null && hotel.startingNightlyPrice != null && hotel.startingNightlyPrice === best;
  }

  private fetchSavedHotels(hotelIds: string[], criteria: UnifiedHotelSearchCriteria): void {
    this.isLoadingHotels.set(true);
    this.loadFailed.set(false);

    this.publicHotelService
      .getList({
        hotelIds,
        checkInDate: criteria.checkInDate,
        checkOutDate: criteria.checkOutDate,
        guests: criteria.adults + criteria.children,
        rooms: criteria.rooms,
        skipCount: 0,
        maxResultCount: 50,
      })
      .subscribe({
        next: res => {
          this.loadedHotels.set(res.items ?? []);
          this.nights.set(res.nights ?? 1);
          this.isLoadingHotels.set(false);
        },
        error: () => {
          this.loadedHotels.set([]);
          this.loadFailed.set(true);
          this.isLoadingHotels.set(false);
        },
      });
  }
}
