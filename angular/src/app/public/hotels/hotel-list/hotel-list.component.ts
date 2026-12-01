import { ChangeDetectionStrategy, Component, OnDestroy, OnInit, computed, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router, RouterModule } from '@angular/router';
import { toSignal } from '@angular/core/rxjs-interop';
import { LocalizationPipe, LocalizationService, SessionStateService } from '@abp/ng.core';
import { BhLoadingSpinnerComponent } from '../../../shared/components/loading-spinner/bh-loading-spinner.component';
import { BhEmptyStateComponent } from '../../../shared/components/empty-state/bh-empty-state.component';
import { BhSearchableSelectComponent, SelectOption } from '../../../shared/components/searchable-select/bh-searchable-select.component';
import { BhToastrService } from '../../../shared/components/toastr/bh-toastr.service';
import { BhHotelSearchBarComponent } from '../../components/hotel-search-bar/bh-hotel-search-bar.component';
import { PublicHotelService } from '../../services/public-hotel.service';
import { ListingSearchSessionService } from '../../services/listing-search-session.service';
import {
  GetPublicHotelsInput,
  PublicHotelSortBy,
  PublicHotelSummaryDto,
  UnifiedHotelSearchCriteria,
} from '../../models/public-hotel.models';

@Component({
  selector: 'app-hotel-list',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    RouterModule,
    LocalizationPipe,
    BhLoadingSpinnerComponent,
    BhEmptyStateComponent,
    BhSearchableSelectComponent,
    BhHotelSearchBarComponent,
  ],
  templateUrl: './hotel-list.component.html',
  styleUrls: ['./hotel-list.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class HotelListComponent implements OnInit, OnDestroy {
  private readonly router = inject(Router);
  private readonly toastr = inject(BhToastrService);
  private readonly publicHotelService = inject(PublicHotelService);
  private readonly listingSearchSession = inject(ListingSearchSessionService);
  private readonly localization = inject(LocalizationService);
  private readonly sessionState = inject(SessionStateService);
  private readonly currentLang = toSignal(this.sessionState.getLanguage$(), { initialValue: 'vi' });

  readonly starOptions = [5, 4, 3, 2, 1];
  readonly sortOptions = [
    { value: PublicHotelSortBy.Default, labelKey: '::PublicDiscovery:SortDefault' },
    { value: PublicHotelSortBy.PriceAsc, labelKey: '::PublicDiscovery:SortPriceAsc' },
    { value: PublicHotelSortBy.PriceDesc, labelKey: '::PublicDiscovery:SortPriceDesc' },
    { value: PublicHotelSortBy.StarRatingDesc, labelKey: '::PublicDiscovery:SortStarDesc' },
  ];
  readonly pageSize = 9;

  // Unified 3-box search criteria (persisted in sessionStorage across F5, cleared on route leave / tab close)
  searchCriteria = signal<UnifiedHotelSearchCriteria>(this.listingSearchSession.createDefaultCriteria());

  // Secondary sidebar filter state
  city = '';
  minStarRating: number | null = null;
  minPrice: number | null = null;
  maxPrice: number | null = null;
  sortBy: PublicHotelSortBy = PublicHotelSortBy.Default;
  page = 1;

  // Data signals
  hotels = signal<PublicHotelSummaryDto[]>([]);
  availableCities = signal<string[]>([]);
  totalCount = signal<number>(0);
  nights = signal<number>(1);
  isLoading = signal<boolean>(true);
  loadFailed = signal<boolean>(false);

  totalPages = computed(() => Math.max(1, Math.ceil(this.totalCount() / this.pageSize)));
  totalGuests = computed(() => this.searchCriteria().adults + this.searchCriteria().children);

  readonly citySelectOptions = computed<SelectOption[]>(() => {
    void this.currentLang();
    return [
      { value: '', label: this.localization.instant('::PublicDiscovery:FilterAllCities') },
      ...this.availableCities().map(c => ({ value: c, label: c })),
    ];
  });

  readonly starSelectOptions = computed<SelectOption[]>(() => {
    void this.currentLang();
    return [
      { value: null, label: this.localization.instant('::PublicDiscovery:FilterAllStars') },
      ...this.starOptions.map(star => ({
        value: star,
        label: this.localization.instant('::PublicDiscovery:FilterStarFrom', star.toString()),
      })),
    ];
  });

  readonly sortSelectOptions = computed<SelectOption[]>(() => {
    void this.currentLang();
    return this.sortOptions.map(opt => ({
      value: opt.value,
      label: this.localization.instant(opt.labelKey),
    }));
  });

  ngOnInit(): void {
    const saved = this.listingSearchSession.load();
    if (saved) {
      this.searchCriteria.set(saved);
    } else {
      this.searchCriteria.set(this.listingSearchSession.createDefaultCriteria());
    }

    this.fetchHotels();
  }

  ngOnDestroy(): void {
    // Runs on in-app route navigation away from /hotels (NEVER on browser F5 reload).
    // Browser tab/window close clears sessionStorage automatically.
    this.listingSearchSession.clear();
  }

  onSearchBarSubmit(updated: UnifiedHotelSearchCriteria): void {
    this.searchCriteria.set(updated);
    this.listingSearchSession.save(updated);
    this.page = 1;
    this.fetchHotels();
  }

  applySidebarFilters(): void {
    if (this.minPrice != null && this.maxPrice != null && this.minPrice > this.maxPrice) {
      this.toastr.error('::PublicDiscovery:InvalidPriceRangeToast', '::Toastr:Error');
      return;
    }

    this.page = 1;
    this.fetchHotels();
  }

  onSortChange(): void {
    this.page = 1;
    this.fetchHotels();
  }

  resetFilters(): void {
    this.listingSearchSession.clear();
    this.searchCriteria.set(this.listingSearchSession.createDefaultCriteria());
    this.city = '';
    this.minStarRating = null;
    this.minPrice = null;
    this.maxPrice = null;
    this.sortBy = PublicHotelSortBy.Default;
    this.page = 1;
    this.fetchHotels();
  }

  goToPage(targetPage: number): void {
    if (targetPage < 1 || targetPage > this.totalPages() || targetPage === this.page) {
      return;
    }

    this.page = targetPage;
    this.fetchHotels();
    if (typeof window !== 'undefined') {
      window.scrollTo({ top: 0, behavior: 'smooth' });
    }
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
      // Clarification Q2: open Hotel Detail in a NEW browser tab (noopener isolates sessionStorage)
      // so the original /hotels tab stays untouched with all 3 search boxes intact.
      window.open(url, '_blank', 'noopener');
    } else {
      this.router.navigateByUrl(urlTree);
    }
  }

  getStarArray(rating: number): number[] {
    const safe = Math.max(0, Math.min(5, Math.round(rating || 0)));
    return Array.from({ length: safe }, (_, i) => i);
  }

  getPageNumbers(): number[] {
    const total = this.totalPages();
    const current = this.page;
    const start = Math.max(1, current - 2);
    const end = Math.min(total, start + 4);
    const adjustedStart = Math.max(1, end - 4);
    return Array.from({ length: end - adjustedStart + 1 }, (_, i) => adjustedStart + i);
  }

  retryLoad(): void {
    this.fetchHotels();
  }

  private fetchHotels(): void {
    this.isLoading.set(true);
    this.loadFailed.set(false);

    const c = this.searchCriteria();
    const guestsCount = c.adults + c.children;

    const input: GetPublicHotelsInput = {
      keyword: c.destination.trim() || undefined,
      city: this.city.trim() || undefined,
      minStarRating: this.minStarRating ?? undefined,
      minPrice: this.minPrice ?? undefined,
      maxPrice: this.maxPrice ?? undefined,
      checkInDate: c.checkInDate,
      checkOutDate: c.checkOutDate,
      guests: guestsCount,
      rooms: c.rooms,
      sortBy: this.sortBy,
      skipCount: (this.page - 1) * this.pageSize,
      maxResultCount: this.pageSize,
    };

    this.publicHotelService.getList(input).subscribe({
      next: res => {
        this.hotels.set(res.items ?? []);
        this.totalCount.set(res.totalCount ?? 0);
        this.nights.set(res.nights ?? 1);
        this.availableCities.set(res.availableCities ?? []);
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
