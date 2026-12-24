import { Injectable } from '@angular/core';
import { PublicHotelSortBy, UnifiedHotelSearchCriteria } from '../models/public-hotel.models';

const STORAGE_KEY = 'bh_hotel_listing_search_session_v1';
const FILTERS_STORAGE_KEY = 'bh_hotel_listing_filters_v1';

export interface HotelListingFiltersState {
  hotelNameKeyword: string;
  selectedCity: string;
  selectedStars: number[];
  selectedAmenities: string[];
  freeCancellationOnly: boolean;
  breakfastIncludedOnly: boolean;
  payAtHotelOnly: boolean;
  favoritesOnly: boolean;
  minPrice: number | null;
  maxPrice: number | null;
  sortBy: PublicHotelSortBy;
  page: number;
  openSections: Record<string, boolean>;
  showAllSidebarAmenities: boolean;
}

export interface WishlistFiltersState {
  selectedCity: string;
  sortMode: 'recent' | 'priceAsc' | 'priceDesc' | 'reviewDesc' | 'starDesc';
  searchCriteria: UnifiedHotelSearchCriteria;
}

@Injectable({
  providedIn: 'root',
})
export class ListingSearchSessionService {
  private inMemoryFilters: HotelListingFiltersState | null = null;
  private inMemoryWishlistFilters: WishlistFiltersState | null = null;

  createDefaultCriteria(todayDate: Date = new Date()): UnifiedHotelSearchCriteria {
    const today = this.stripTime(todayDate);
    const tomorrow = this.addDays(today, 1);
    return {
      destination: '',
      checkInDate: this.formatDate(today),
      checkOutDate: this.formatDate(tomorrow),
      adults: 2,
      children: 0,
      rooms: 1,
    };
  }

  save(criteria: UnifiedHotelSearchCriteria): void {
    if (typeof window === 'undefined' || !window.sessionStorage) {
      return;
    }

    const sanitized = this.sanitizeCriteria(criteria);
    try {
      window.sessionStorage.setItem(STORAGE_KEY, JSON.stringify(sanitized));
    } catch {
      // Ignore storage quota / private mode failures gracefully
    }
  }

  load(): UnifiedHotelSearchCriteria | null {
    if (typeof window === 'undefined' || !window.sessionStorage) {
      return null;
    }

    const raw = window.sessionStorage.getItem(STORAGE_KEY);
    if (!raw) {
      return null;
    }

    try {
      const parsed = JSON.parse(raw) as Partial<UnifiedHotelSearchCriteria>;
      return this.sanitizeCriteria(parsed);
    } catch {
      this.clear();
      return null;
    }
  }

  clear(): void {
    if (typeof window === 'undefined' || !window.sessionStorage) {
      return;
    }

    try {
      window.sessionStorage.removeItem(STORAGE_KEY);
    } catch {
      // Ignore storage failures
    }
  }

  saveFilters(filters: HotelListingFiltersState): void {
    const sanitized = this.sanitizeFilters(filters);
    this.inMemoryFilters = sanitized;

    if (typeof window === 'undefined' || !window.sessionStorage) {
      return;
    }

    try {
      window.sessionStorage.setItem(FILTERS_STORAGE_KEY, JSON.stringify(sanitized));
    } catch {
      // Ignore storage quota / private mode failures gracefully
    }
  }

  loadFilters(): HotelListingFiltersState | null {
    if (this.inMemoryFilters) {
      return this.sanitizeFilters(this.inMemoryFilters);
    }

    if (typeof window === 'undefined' || !window.sessionStorage) {
      return null;
    }

    const raw = window.sessionStorage.getItem(FILTERS_STORAGE_KEY);
    if (!raw) {
      return null;
    }

    try {
      const parsed = JSON.parse(raw) as Partial<HotelListingFiltersState>;
      const sanitized = this.sanitizeFilters(parsed);
      this.inMemoryFilters = sanitized;
      return sanitized;
    } catch {
      this.clearFilters();
      return null;
    }
  }

  clearFilters(): void {
    this.inMemoryFilters = null;

    if (typeof window === 'undefined' || !window.sessionStorage) {
      return;
    }

    try {
      window.sessionStorage.removeItem(FILTERS_STORAGE_KEY);
    } catch {
      // Ignore storage failures
    }
  }

  saveWishlistFilters(filters: WishlistFiltersState): void {
    this.inMemoryWishlistFilters = {
      selectedCity: typeof filters.selectedCity === 'string' ? filters.selectedCity : '',
      sortMode: filters.sortMode || 'recent',
      searchCriteria: this.sanitizeCriteria(filters.searchCriteria),
    };
  }

  loadWishlistFilters(): WishlistFiltersState | null {
    return this.inMemoryWishlistFilters ? { ...this.inMemoryWishlistFilters } : null;
  }

  clearWishlistFilters(): void {
    this.inMemoryWishlistFilters = null;
  }

  private sanitizeFilters(raw: Partial<HotelListingFiltersState>): HotelListingFiltersState {
    const validStars = Array.isArray(raw.selectedStars)
      ? raw.selectedStars
          .map(s => Number(s))
          .filter(s => Number.isInteger(s) && s >= 1 && s <= 5)
          .sort((a, b) => b - a)
      : [];

    const validAmenities = Array.isArray(raw.selectedAmenities)
      ? raw.selectedAmenities.filter((a): a is string => typeof a === 'string' && a.trim().length > 0)
      : [];

    const minPrice =
      raw.minPrice != null && !Number.isNaN(Number(raw.minPrice)) && Number(raw.minPrice) >= 0
        ? Number(raw.minPrice)
        : null;
    const maxPrice =
      raw.maxPrice != null && !Number.isNaN(Number(raw.maxPrice)) && Number(raw.maxPrice) >= 0
        ? Number(raw.maxPrice)
        : null;

    const validSortValues = new Set<number>([
      PublicHotelSortBy.Default,
      PublicHotelSortBy.PriceAsc,
      PublicHotelSortBy.PriceDesc,
      PublicHotelSortBy.StarRatingDesc,
      PublicHotelSortBy.ReviewScoreDesc,
    ]);
    const sortNum = Number(raw.sortBy);
    const sortBy = validSortValues.has(sortNum) ? (sortNum as PublicHotelSortBy) : PublicHotelSortBy.Default;

    const pageNum = Number(raw.page);
    const page = Number.isInteger(pageNum) && pageNum >= 1 ? pageNum : 1;

    const defaultOpenSections: Record<string, boolean> = {
      price: true,
      city: true,
      stars: true,
      policies: true,
      amenities: true,
    };
    const openSections: Record<string, boolean> = {
      ...defaultOpenSections,
      ...(raw.openSections && typeof raw.openSections === 'object' ? raw.openSections : {}),
    };

    return {
      hotelNameKeyword: typeof raw.hotelNameKeyword === 'string' ? raw.hotelNameKeyword.slice(0, 120) : '',
      selectedCity: typeof raw.selectedCity === 'string' ? raw.selectedCity : '',
      selectedStars: Array.from(new Set(validStars)),
      selectedAmenities: Array.from(new Set(validAmenities)),
      freeCancellationOnly: Boolean(raw.freeCancellationOnly),
      breakfastIncludedOnly: Boolean(raw.breakfastIncludedOnly),
      payAtHotelOnly: Boolean(raw.payAtHotelOnly),
      favoritesOnly: Boolean(raw.favoritesOnly),
      minPrice,
      maxPrice,
      sortBy,
      page,
      openSections,
      showAllSidebarAmenities: Boolean(raw.showAllSidebarAmenities),
    };
  }

  sanitizeCriteria(raw: Partial<UnifiedHotelSearchCriteria>): UnifiedHotelSearchCriteria {
    const today = this.stripTime(new Date());
    const defaults = this.createDefaultCriteria(today);

    const destination = typeof raw.destination === 'string' ? raw.destination.trim().slice(0, 100) : '';

    const parsedIn = this.parseDate(raw.checkInDate ?? '');
    const parsedOut = this.parseDate(raw.checkOutDate ?? '');
    let checkInDate = defaults.checkInDate;
    let checkOutDate = defaults.checkOutDate;

    if (parsedIn && parsedIn >= today && parsedOut && parsedOut > parsedIn) {
      const nights = Math.round((parsedOut.getTime() - parsedIn.getTime()) / 86400000);
      if (nights >= 1 && nights <= 60) {
        checkInDate = this.formatDate(parsedIn);
        checkOutDate = this.formatDate(parsedOut);
      }
    }

    const adultsRaw = Number(raw.adults);
    const adults = !Number.isNaN(adultsRaw) ? Math.max(1, Math.min(20, Math.floor(adultsRaw))) : 2;

    const childrenRaw = Number(raw.children);
    const maxChildren = Math.min(10, Math.max(0, 20 - adults));
    const children = !Number.isNaN(childrenRaw) ? Math.max(0, Math.min(maxChildren, Math.floor(childrenRaw))) : 0;

    const roomsRaw = Number(raw.rooms);
    const maxRooms = Math.min(10, adults);
    const rooms = !Number.isNaN(roomsRaw) ? Math.max(1, Math.min(maxRooms, Math.floor(roomsRaw))) : 1;

    return {
      destination,
      checkInDate,
      checkOutDate,
      adults,
      children,
      rooms,
    };
  }

  private stripTime(d: Date): Date {
    return new Date(d.getFullYear(), d.getMonth(), d.getDate());
  }

  private addDays(base: Date, days: number): Date {
    const copy = this.stripTime(base);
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
