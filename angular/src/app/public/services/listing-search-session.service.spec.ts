import { TestBed } from '@angular/core/testing';
import { beforeEach, describe, expect, it } from 'vitest';
import { PublicHotelSortBy } from '../models/public-hotel.models';
import { ListingSearchSessionService } from './listing-search-session.service';

describe('ListingSearchSessionService', () => {
  let service: ListingSearchSessionService;

  beforeEach(() => {
    window.sessionStorage.clear();
    TestBed.configureTestingModule({});
    service = TestBed.inject(ListingSearchSessionService);
  });

  it('saves, loads, and clears hotel listing filters across in-place remounts (language switch)', () => {
    service.saveFilters({
      hotelNameKeyword: 'Davue',
      selectedCity: 'Thành phố Đà Nẵng',
      selectedStars: [4, 5],
      selectedAmenities: ['FreeParking', 'Reception24h'],
      freeCancellationOnly: true,
      breakfastIncludedOnly: false,
      payAtHotelOnly: true,
      favoritesOnly: false,
      minPrice: 1_000_000,
      maxPrice: 3_000_000,
      sortBy: PublicHotelSortBy.PriceAsc,
      page: 2,
      openSections: { price: true, city: false, stars: true, policies: true, amenities: true },
      showAllSidebarAmenities: true,
    });

    const loaded = service.loadFilters();
    expect(loaded).not.toBeNull();
    expect(loaded?.hotelNameKeyword).toBe('Davue');
    expect(loaded?.selectedCity).toBe('Thành phố Đà Nẵng');
    expect(loaded?.selectedStars).toEqual([5, 4]);
    expect(loaded?.selectedAmenities).toEqual(['FreeParking', 'Reception24h']);
    expect(loaded?.freeCancellationOnly).toBe(true);
    expect(loaded?.payAtHotelOnly).toBe(true);
    expect(loaded?.minPrice).toBe(1_000_000);
    expect(loaded?.maxPrice).toBe(3_000_000);
    expect(loaded?.sortBy).toBe(PublicHotelSortBy.PriceAsc);
    expect(loaded?.page).toBe(2);
    expect(loaded?.openSections['city']).toBe(false);
    expect(loaded?.showAllSidebarAmenities).toBe(true);

    service.clearFilters();
    expect(service.loadFilters()).toBeNull();
  });

  it('persists and clears wishlist filters across language-switch remounts', () => {
    const defaults = service.createDefaultCriteria();
    service.saveWishlistFilters({
      selectedCity: 'Thành phố Hồ Chí Minh',
      sortMode: 'priceAsc',
      searchCriteria: { ...defaults, adults: 3, rooms: 2 },
    });

    const loaded = service.loadWishlistFilters();
    expect(loaded?.selectedCity).toBe('Thành phố Hồ Chí Minh');
    expect(loaded?.sortMode).toBe('priceAsc');
    expect(loaded?.searchCriteria.adults).toBe(3);
    expect(loaded?.searchCriteria.rooms).toBe(2);

    service.clearWishlistFilters();
    expect(service.loadWishlistFilters()).toBeNull();
  });
});
