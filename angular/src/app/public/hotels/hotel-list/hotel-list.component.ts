import { ChangeDetectionStrategy, Component, OnDestroy, OnInit, computed, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { DomSanitizer, SafeResourceUrl } from '@angular/platform-browser';
import { Router, RouterModule } from '@angular/router';
import { toSignal } from '@angular/core/rxjs-interop';
import { LocalizationPipe, LocalizationService, SessionStateService } from '@abp/ng.core';
import { formatAmenityDisplayLabel } from '../../../shared/utils/amenity-label.util';
import { formatShortCityName } from '../../../shared/utils/city-label.util';
import { BhEmptyStateComponent } from '../../../shared/components/empty-state/bh-empty-state.component';
import { BhModalComponent } from '../../../shared/components/modal/bh-modal.component';
import {
  BhSearchableSelectComponent,
  SelectOption,
} from '../../../shared/components/searchable-select/bh-searchable-select.component';
import { BhToastrService } from '../../../shared/components/toastr/bh-toastr.service';
import { ScrollRestorationService } from '../../../shared/services/scroll-restoration.service';
import { BhModalConfig } from '../../../shared/models/ui-models';
import { BhHotelSearchBarComponent } from '../../components/hotel-search-bar/bh-hotel-search-bar.component';
import { PublicHotelService } from '../../services/public-hotel.service';
import { ListingSearchSessionService } from '../../services/listing-search-session.service';
import { CustomerWishlistService } from '../../services/customer-wishlist.service';
import {
  GetPublicHotelsInput,
  PublicHotelSortBy,
  PublicHotelSummaryDto,
  UnifiedHotelSearchCriteria,
} from '../../models/public-hotel.models';

export interface ActiveFilterChip {
  id: string;
  label: string;
  onRemove: () => void;
}

interface QuickPricePreset {
  id: string;
  labelKey: string;
  min: number | null;
  max: number | null;
}

@Component({
  selector: 'app-hotel-list',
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
  templateUrl: './hotel-list.component.html',
  styleUrls: ['./hotel-list.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class HotelListComponent implements OnInit, OnDestroy {
  private readonly router = inject(Router);
  private readonly sanitizer = inject(DomSanitizer);
  private readonly toastr = inject(BhToastrService);
  private readonly scrollRestoration = inject(ScrollRestorationService);
  private readonly publicHotelService = inject(PublicHotelService);
  private readonly listingSearchSession = inject(ListingSearchSessionService);
  private readonly localization = inject(LocalizationService);
  private readonly sessionState = inject(SessionStateService);
  readonly wishlist = inject(CustomerWishlistService);

  private readonly currentLang = toSignal(this.sessionState.getLanguage$(), { initialValue: 'vi' });

  readonly starOptions = [5, 4, 3, 2, 1];
  readonly skeletonItems = [1, 2, 3];
  readonly pageSize = 9;

  readonly sortOptions = [
    { value: PublicHotelSortBy.Default, labelKey: '::PublicDiscovery:SortDefault' },
    { value: PublicHotelSortBy.PriceAsc, labelKey: '::PublicDiscovery:SortPriceAsc' },
    { value: PublicHotelSortBy.PriceDesc, labelKey: '::PublicDiscovery:SortPriceDesc' },
    { value: PublicHotelSortBy.ReviewScoreDesc, labelKey: '::PublicDiscovery:SortReviewScoreDesc' },
    { value: PublicHotelSortBy.StarRatingDesc, labelKey: '::PublicDiscovery:SortStarDesc' },
  ];

  readonly pricePresets: QuickPricePreset[] = [
    { id: 'u1m', labelKey: '::PublicDiscovery:QuickPriceUnder1M', min: null, max: 1_000_000 },
    { id: '1m2m', labelKey: '::PublicDiscovery:QuickPrice1MTo2M', min: 1_000_000, max: 2_000_000 },
    { id: '2m4m', labelKey: '::PublicDiscovery:QuickPrice2MTo4M', min: 2_000_000, max: 4_000_000 },
    { id: 'o4m', labelKey: '::PublicDiscovery:QuickPriceOver4M', min: 4_000_000, max: null },
  ];

  // Unified 3-box search criteria
  readonly searchCriteria = signal<UnifiedHotelSearchCriteria>(
    this.listingSearchSession.createDefaultCriteria()
  );

  // Filter signals
  readonly hotelNameKeyword = signal<string>('');
  readonly selectedCity = signal<string>('');
  readonly selectedStars = signal<number[]>([]);
  readonly selectedAmenities = signal<string[]>([]);
  readonly freeCancellationOnly = signal<boolean>(false);
  readonly breakfastIncludedOnly = signal<boolean>(false);
  readonly payAtHotelOnly = signal<boolean>(false);
  readonly favoritesOnly = signal<boolean>(false);
  readonly minPrice = signal<number | null>(null);
  readonly maxPrice = signal<number | null>(null);
  readonly sortBy = signal<PublicHotelSortBy>(PublicHotelSortBy.Default);
  readonly page = signal<number>(1);

  // Collapsible sidebar sections & mobile drawer
  readonly mobileFilterDrawerOpen = signal<boolean>(false);
  readonly showAllSidebarAmenities = signal<boolean>(false);
  readonly openSections = signal<Record<string, boolean>>({
    price: true,
    city: true,
    stars: true,
    policies: true,
    amenities: true,
  });

  // Data signals
  readonly hotels = signal<PublicHotelSummaryDto[]>([]);
  readonly availableCities = signal<string[]>([]);
  readonly availableAmenities = signal<string[]>([]);
  readonly starFacetCounts = signal<Record<number, number>>({});
  readonly totalCount = signal<number>(0);
  readonly nights = signal<number>(1);
  readonly isLoading = signal<boolean>(true);
  readonly loadFailed = signal<boolean>(false);

  // Map Modal (Q2)
  readonly mapModalOpen = signal<boolean>(false);
  readonly mapTargetHotel = signal<PublicHotelSummaryDto | null>(null);
  readonly mapModalConfig: BhModalConfig = {
    titleKey: '::PublicDiscovery:MapModalTitle',
    iconClass: 'bi bi-geo-alt-fill text-danger',
    confirmTextKey: '::PublicDiscovery:SummaryCloseButton',
    confirmVariant: 'primary',
    hideCancelButton: true,
    size: 'lg',
  };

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

  readonly totalPages = computed(() => Math.max(1, Math.ceil(this.totalCount() / this.pageSize)));
  readonly totalGuests = computed(() => this.searchCriteria().adults + this.searchCriteria().children);

  readonly visibleSidebarAmenities = computed(() => {
    const all = this.availableAmenities();
    return this.showAllSidebarAmenities() ? all : all.slice(0, 8);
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
    return this.sortOptions.map(opt => ({
      value: opt.value,
      label: this.localization.instant(opt.labelKey),
    }));
  });

  readonly activeFilterChips = computed<ActiveFilterChip[]>(() => {
    void this.currentLang();
    const chips: ActiveFilterChip[] = [];

    if (this.favoritesOnly()) {
      chips.push({
        id: 'fav',
        label: this.localization.instant('::PublicDiscovery:WishlistFilterLabel'),
        onRemove: () => {
          this.favoritesOnly.set(false);
          this.applyFiltersAndFetch();
        },
      });
    }

    const kw = this.hotelNameKeyword().trim();
    if (kw) {
      chips.push({
        id: 'kw',
        label: `"${kw}"`,
        onRemove: () => {
          this.hotelNameKeyword.set('');
          this.applyFiltersAndFetch();
        },
      });
    }

    const city = this.selectedCity();
    if (city) {
      chips.push({
        id: 'city',
        label: formatShortCityName(city),
        onRemove: () => {
          this.selectedCity.set('');
          this.applyFiltersAndFetch();
        },
      });
    }

    const minP = this.minPrice();
    const maxP = this.maxPrice();
    if (minP != null || maxP != null) {
      const fromText = minP != null ? `${Math.round(minP).toLocaleString('vi-VN')} ₫` : '0 ₫';
      const toText = maxP != null ? `${Math.round(maxP).toLocaleString('vi-VN')} ₫` : '∞';
      chips.push({
        id: 'price',
        label: `${fromText} – ${toText}`,
        onRemove: () => {
          this.minPrice.set(null);
          this.maxPrice.set(null);
          this.applyFiltersAndFetch();
        },
      });
    }

    for (const s of this.selectedStars()) {
      chips.push({
        id: `star-${s}`,
        label: this.localization.instant('::PublicDiscovery:StarRatingCount', s.toString()),
        onRemove: () => this.toggleStar(s),
      });
    }

    if (this.freeCancellationOnly()) {
      chips.push({
        id: 'pol-cancel',
        label: this.localization.instant('::PublicDiscovery:PolicyFreeCancellation'),
        onRemove: () => {
          this.freeCancellationOnly.set(false);
          this.applyFiltersAndFetch();
        },
      });
    }

    if (this.breakfastIncludedOnly()) {
      chips.push({
        id: 'pol-bf',
        label: this.localization.instant('::PublicDiscovery:PolicyBreakfastIncluded'),
        onRemove: () => {
          this.breakfastIncludedOnly.set(false);
          this.applyFiltersAndFetch();
        },
      });
    }

    if (this.payAtHotelOnly()) {
      chips.push({
        id: 'pol-pah',
        label: this.localization.instant('::PublicDiscovery:PolicyPayAtHotel'),
        onRemove: () => {
          this.payAtHotelOnly.set(false);
          this.applyFiltersAndFetch();
        },
      });
    }

    for (const am of this.selectedAmenities()) {
      chips.push({
        id: `am-${am}`,
        label: this.getAmenityLabel(am),
        onRemove: () => this.toggleAmenity(am),
      });
    }

    return chips;
  });

  readonly activeFilterCount = computed(() => this.activeFilterChips().length);

  ngOnInit(): void {
    this.wishlist.ensureLoaded();
    const saved = this.listingSearchSession.load();
    if (saved) {
      this.searchCriteria.set(saved);
    } else {
      this.searchCriteria.set(this.listingSearchSession.createDefaultCriteria());
    }

    const savedFilters = this.listingSearchSession.loadFilters();
    if (savedFilters) {
      this.hotelNameKeyword.set(savedFilters.hotelNameKeyword);
      this.selectedCity.set(savedFilters.selectedCity);
      this.selectedStars.set(savedFilters.selectedStars);
      this.selectedAmenities.set(savedFilters.selectedAmenities);
      this.freeCancellationOnly.set(savedFilters.freeCancellationOnly);
      this.breakfastIncludedOnly.set(savedFilters.breakfastIncludedOnly);
      this.payAtHotelOnly.set(savedFilters.payAtHotelOnly);
      this.favoritesOnly.set(savedFilters.favoritesOnly);
      this.minPrice.set(savedFilters.minPrice);
      this.maxPrice.set(savedFilters.maxPrice);
      this.sortBy.set(savedFilters.sortBy);
      this.page.set(savedFilters.page);
      this.openSections.set(savedFilters.openSections);
      this.showAllSidebarAmenities.set(savedFilters.showAllSidebarAmenities);
    }

    this.fetchHotels();
  }

  ngOnDestroy(): void {
    if (this.isStayingOnListingRoute()) {
      // Preserve search criteria & all sidebar/toolbar filters during in-place remounts (e.g. ABP language switch)
      this.listingSearchSession.save(this.searchCriteria());
      this.persistFilters();
      return;
    }

    this.listingSearchSession.clear();
    this.listingSearchSession.clearFilters();
  }

  toggleSection(key: string): void {
    this.openSections.update(map => ({ ...map, [key]: !map[key] }));
    this.persistFilters();
  }

  isSectionOpen(key: string): boolean {
    return this.openSections()[key] !== false;
  }

  onSearchBarSubmit(updated: UnifiedHotelSearchCriteria): void {
    this.searchCriteria.set(updated);
    this.listingSearchSession.save(updated);
    this.page.set(1);
    this.persistFilters();
    this.fetchHotels();
  }

  onCityChange(value: string | null): void {
    this.selectedCity.set(value || '');
    this.applyFiltersAndFetch();
  }

  onSortChange(value: PublicHotelSortBy | null): void {
    this.sortBy.set(value ?? PublicHotelSortBy.Default);
    this.page.set(1);
    this.persistFilters();
    this.fetchHotels();
  }

  toggleStar(star: number): void {
    const current = this.selectedStars();
    const next = current.includes(star)
      ? current.filter(s => s !== star)
      : [...current, star].sort((a, b) => b - a);
    this.selectedStars.set(next);
    this.applyFiltersAndFetch();
  }

  isStarSelected(star: number): boolean {
    return this.selectedStars().includes(star);
  }

  getStarFacetCount(star: number): number {
    const facets = this.starFacetCounts();
    return Number(facets[star] ?? (facets as Record<string, number>)[String(star)] ?? 0);
  }

  toggleAmenity(amenity: string): void {
    const current = this.selectedAmenities();
    const exists = current.some(a => a.toLowerCase() === amenity.toLowerCase());
    const next = exists
      ? current.filter(a => a.toLowerCase() !== amenity.toLowerCase())
      : [...current, amenity];
    this.selectedAmenities.set(next);
    this.applyFiltersAndFetch();
  }

  isAmenitySelected(amenity: string): boolean {
    return this.selectedAmenities().some(a => a.toLowerCase() === amenity.toLowerCase());
  }

  togglePolicy(policy: 'cancel' | 'breakfast' | 'payAtHotel'): void {
    if (policy === 'cancel') this.freeCancellationOnly.update(v => !v);
    if (policy === 'breakfast') this.breakfastIncludedOnly.update(v => !v);
    if (policy === 'payAtHotel') this.payAtHotelOnly.update(v => !v);
    this.applyFiltersAndFetch();
  }

  toggleFavoritesOnly(): void {
    this.favoritesOnly.update(v => !v);
    this.applyFiltersAndFetch();
  }

  selectPricePreset(preset: QuickPricePreset): void {
    if (this.isPricePresetActive(preset)) {
      this.minPrice.set(null);
      this.maxPrice.set(null);
    } else {
      this.minPrice.set(preset.min);
      this.maxPrice.set(preset.max);
    }
    this.applyFiltersAndFetch();
  }

  isPricePresetActive(preset: QuickPricePreset): boolean {
    return this.minPrice() === preset.min && this.maxPrice() === preset.max;
  }

  applyPriceInputFilter(): void {
    const minP = this.minPrice();
    const maxP = this.maxPrice();
    if (minP != null && maxP != null && minP > maxP) {
      this.toastr.error('::PublicDiscovery:InvalidPriceRangeToast', '::Toastr:Error');
      return;
    }
    this.applyFiltersAndFetch();
  }

  applyFiltersAndFetch(): void {
    this.page.set(1);
    this.persistFilters();
    this.fetchHotels();
  }

  resetFilters(): void {
    this.listingSearchSession.clear();
    this.listingSearchSession.clearFilters();
    this.searchCriteria.set(this.listingSearchSession.createDefaultCriteria());
    this.hotelNameKeyword.set('');
    this.selectedCity.set('');
    this.selectedStars.set([]);
    this.selectedAmenities.set([]);
    this.freeCancellationOnly.set(false);
    this.breakfastIncludedOnly.set(false);
    this.payAtHotelOnly.set(false);
    this.favoritesOnly.set(false);
    this.minPrice.set(null);
    this.maxPrice.set(null);
    this.sortBy.set(PublicHotelSortBy.Default);
    this.page.set(1);
    this.mobileFilterDrawerOpen.set(false);
    this.fetchHotels();
  }

  onToggleWishlist(hotel: PublicHotelSummaryDto, event: MouseEvent): void {
    event.stopPropagation();
    event.preventDefault();
    const added = this.wishlist.toggle(hotel.id);
    this.toastr.success(
      this.localization.instant(
        added ? '::PublicDiscovery:WishlistAddedToast' : '::PublicDiscovery:WishlistRemovedToast'
      )
    );
    if (!added && this.favoritesOnly()) {
      this.fetchHotels();
    }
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

  goToPage(targetPage: number): void {
    if (targetPage < 1 || targetPage > this.totalPages() || targetPage === this.page()) {
      return;
    }

    this.page.set(targetPage);
    this.persistFilters();
    this.fetchHotels();
    this.scrollRestoration.scrollToTop();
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
    if (c.destination.trim()) {
      queryParams['destination'] = c.destination.trim();
    }

    const urlTree = this.router.createUrlTree(['/hotels', hotelId], { queryParams });
    const url = this.router.serializeUrl(urlTree);

    if (typeof window !== 'undefined') {
      window.open(url, '_blank', 'noopener');
    } else {
      this.router.navigateByUrl(urlTree);
    }
  }

  formatCity(city?: string | null): string {
    return formatShortCityName(city);
  }

  getStarArray(rating: number): number[] {
    const safe = Math.max(0, Math.min(5, Math.round(rating || 0)));
    return Array.from({ length: safe }, (_, i) => i);
  }

  getPageNumbers(): number[] {
    const total = this.totalPages();
    const current = this.page();
    const start = Math.max(1, current - 2);
    const end = Math.min(total, start + 4);
    const pages: number[] = [];
    for (let p = start; p <= end; p++) {
      pages.push(p);
    }
    return pages;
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

  formatShortDate(isoDate: string): string {
    if (!isoDate) return '';
    const parts = isoDate.split('T')[0].split('-');
    return parts.length === 3 ? `${parts[2]}/${parts[1]}/${parts[0]}` : isoDate;
  }

  retryLoad(): void {
    this.fetchHotels();
  }

  private persistFilters(): void {
    this.listingSearchSession.saveFilters({
      hotelNameKeyword: this.hotelNameKeyword(),
      selectedCity: this.selectedCity(),
      selectedStars: this.selectedStars(),
      selectedAmenities: this.selectedAmenities(),
      freeCancellationOnly: this.freeCancellationOnly(),
      breakfastIncludedOnly: this.breakfastIncludedOnly(),
      payAtHotelOnly: this.payAtHotelOnly(),
      favoritesOnly: this.favoritesOnly(),
      minPrice: this.minPrice(),
      maxPrice: this.maxPrice(),
      sortBy: this.sortBy(),
      page: this.page(),
      openSections: this.openSections(),
      showAllSidebarAmenities: this.showAllSidebarAmenities(),
    });
  }

  private isStayingOnListingRoute(): boolean {
    const currentNav = this.router.getCurrentNavigation();
    const targetUrl =
      currentNav?.finalUrl?.toString() ??
      currentNav?.extractedUrl?.toString() ??
      this.router.url;
    const path = targetUrl.split('?')[0].split('#')[0].replace(/\/+$/, '') || '/';
    return path === '/hotels';
  }

  private fetchHotels(): void {
    const criteria = this.searchCriteria();

    if (this.favoritesOnly()) {
      const favIds = this.wishlist.favoriteIds();
      if (favIds.length === 0) {
        this.hotels.set([]);
        this.totalCount.set(0);
        this.isLoading.set(false);
        this.loadFailed.set(false);
        return;
      }
    }

    this.isLoading.set(true);
    this.loadFailed.set(false);

    const trimmedNameKw = this.hotelNameKeyword().trim();
    const trimmedDest = criteria.destination.trim();
    const effectiveKeyword = trimmedNameKw || trimmedDest || undefined;

    const input: GetPublicHotelsInput = {
      keyword: effectiveKeyword,
      city: this.selectedCity() || undefined,
      starRatings: this.selectedStars().length > 0 ? this.selectedStars() : undefined,
      amenities: this.selectedAmenities().length > 0 ? this.selectedAmenities() : undefined,
      freeCancellationOnly: this.freeCancellationOnly() || undefined,
      breakfastIncludedOnly: this.breakfastIncludedOnly() || undefined,
      payAtHotelOnly: this.payAtHotelOnly() || undefined,
      hotelIds: this.favoritesOnly() ? this.wishlist.favoriteIds() : undefined,
      minPrice: this.minPrice() ?? undefined,
      maxPrice: this.maxPrice() ?? undefined,
      checkInDate: criteria.checkInDate,
      checkOutDate: criteria.checkOutDate,
      guests: criteria.adults + criteria.children,
      rooms: criteria.rooms,
      sortBy: this.sortBy(),
      skipCount: (this.page() - 1) * this.pageSize,
      maxResultCount: this.pageSize,
    };

    this.publicHotelService.getList(input).subscribe({
      next: res => {
        this.hotels.set(res.items ?? []);
        this.totalCount.set(res.totalCount ?? 0);
        this.nights.set(res.nights ?? 1);
        this.availableCities.set(res.availableCities ?? []);
        this.availableAmenities.set(res.availableAmenities ?? []);
        this.starFacetCounts.set(res.starFacetCounts ?? {});
        this.isLoading.set(false);
      },
      error: () => {
        this.hotels.set([]);
        this.totalCount.set(0);
        this.loadFailed.set(true);
        this.isLoading.set(false);
      },
    });
  }
}
