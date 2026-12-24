import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { AuthService, ConfigStateService, LocalizationService, SessionStateService } from '@abp/ng.core';
import { OAuthStorage } from 'angular-oauth2-oidc';
import { BehaviorSubject, Observable, of, Subject, throwError } from 'rxjs';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { HomeComponent } from './home.component';
import { PublicHotelService } from '../public/services/public-hotel.service';
import { ListingSearchSessionService } from '../public/services/listing-search-session.service';
import { CustomerWishlistService } from '../public/services/customer-wishlist.service';
import { CustomerPlatformPromotionService } from '../public/services/customer-platform-promotion.service';
import { BhToastrService } from '../shared/components/toastr/bh-toastr.service';
import { PublicFeaturedHotelsDto, PublicHotelSummaryDto } from '../public/models/public-hotel.models';

describe('HomeComponent (RM-044)', () => {
  let getFeaturedSpy: ReturnType<typeof vi.fn>;
  let getCitiesSpy: ReturnType<typeof vi.fn>;
  let getDealsSpy: ReturnType<typeof vi.fn>;
  let wishlistEnsureSpy: ReturnType<typeof vi.fn>;
  let wishlistToggleSpy: ReturnType<typeof vi.fn>;
  let wishlistIsFavSpy: ReturnType<typeof vi.fn>;
  let saveCriteriaSpy: ReturnType<typeof vi.fn>;
  let toastrErrorSpy: ReturnType<typeof vi.fn>;
  let router: Router;

  const hotelDanang: PublicHotelSummaryDto = {
    id: 'h-dn-1',
    name: 'Davue Da Nang Hotel',
    code: 'DN-01',
    city: 'Thành phố Đà Nẵng',
    address: '57 Do Bi, My An',
    starRating: 4,
    thumbnailUrl: '/img/dn.jpg',
    amenities: ['FreeWifi'],
    roomTypeCount: 3,
    availableRoomCount: 4,
    startingNightlyPrice: 750000,
    hasBookableRooms: true,
    hasFreeCancellation: true,
    hasBreakfastIncluded: true,
    hasPayAtHotel: true,
    reviewScore: 4.8,
    reviewCount: 14,
  };

  const hotelSaigon: PublicHotelSummaryDto = {
    id: 'h-sg-1',
    name: 'Red Sun Airport Saigon',
    code: 'SG-01',
    city: 'Thành phố Hồ Chí Minh',
    address: '8 Tran Quoc Hoan',
    starRating: 3,
    thumbnailUrl: '/img/sg.jpg',
    amenities: ['FreeParking'],
    roomTypeCount: 2,
    availableRoomCount: 5,
    startingNightlyPrice: 400000,
    hasBookableRooms: true,
    reviewScore: null,
    reviewCount: 0,
  };

  const initialFeaturedResponse: PublicFeaturedHotelsDto = {
    hotels: [hotelDanang, hotelSaigon],
    popularDestinations: [
      { city: 'Thành phố Đà Nẵng', hotelCount: 3, startingNightlyPrice: 750000, thumbnailUrl: '/img/dn.jpg' },
      { city: 'Thành phố Hồ Chí Minh', hotelCount: 2, startingNightlyPrice: 400000, thumbnailUrl: '/img/sg.jpg' },
    ],
    totalActiveHotelsCount: 5,
    totalCitiesCount: 2,
    checkInDate: '2026-12-24',
    checkOutDate: '2026-12-25',
    nights: 1,
  };

  beforeEach(async () => {
    getFeaturedSpy = vi.fn((_max?: number, city?: string | null): Observable<PublicFeaturedHotelsDto> => {
      if (city === 'Thành phố Đà Nẵng') {
        return of({ ...initialFeaturedResponse, hotels: [hotelDanang] });
      }
      if (city === 'Thành phố Hồ Chí Minh') {
        return of({ ...initialFeaturedResponse, hotels: [hotelSaigon] });
      }
      return of(initialFeaturedResponse);
    });
    getCitiesSpy = vi.fn(() => of(['Thành phố Đà Nẵng', 'Thành phố Hồ Chí Minh']));
    getDealsSpy = vi.fn(() => of([]));
    wishlistEnsureSpy = vi.fn();
    wishlistToggleSpy = vi.fn();
    wishlistIsFavSpy = vi.fn(() => false);
    saveCriteriaSpy = vi.fn();
    toastrErrorSpy = vi.fn();

    await TestBed.configureTestingModule({
      imports: [HomeComponent],
      providers: [
        provideRouter([]),
        { provide: PublicHotelService, useValue: { getFeatured: getFeaturedSpy, getCities: getCitiesSpy } },
        { provide: CustomerPlatformPromotionService, useValue: { getPublicList: getDealsSpy, claim: vi.fn() } },
        {
          provide: CustomerWishlistService,
          useValue: {
            ensureLoaded: wishlistEnsureSpy,
            toggle: wishlistToggleSpy,
            isFavorite: wishlistIsFavSpy,
          },
        },
        {
          provide: ListingSearchSessionService,
          useValue: {
            createDefaultCriteria: () => ({
              destination: '',
              checkInDate: '2026-12-24',
              checkOutDate: '2026-12-25',
              adults: 2,
              children: 0,
              rooms: 1,
            }),
            save: saveCriteriaSpy,
          },
        },
        { provide: AuthService, useValue: { isAuthenticated: false, navigateToLogin: vi.fn() } },
        { provide: OAuthStorage, useValue: { getItem: () => null } },
        { provide: ConfigStateService, useValue: { getOne: () => null } },
        {
          provide: LocalizationService,
          useValue: {
            get: (k: string) => of(k),
            instant: (k: string) => k,
            currentLang: 'vi',
            languageChange$: new BehaviorSubject('vi').asObservable(),
          },
        },
        {
          provide: SessionStateService,
          useValue: { getLanguage$: () => new BehaviorSubject('vi').asObservable(), getLanguage: () => 'vi' },
        },
        {
          provide: BhToastrService,
          useValue: { error: toastrErrorSpy, info: vi.fn(), success: vi.fn(), warning: vi.fn() },
        },
      ],
    }).compileComponents();

    router = TestBed.inject(Router);
  });

  it('loads featured hotels, popular destinations, ensures wishlist, and hides review badge when reviewCount is 0', () => {
    const fixture = TestBed.createComponent(HomeComponent);
    fixture.detectChanges();

    const comp = fixture.componentInstance;
    expect(wishlistEnsureSpy).toHaveBeenCalledTimes(1);
    expect(comp.popularDestinations().length).toBe(2);
    expect(comp.featuredHotels().length).toBe(2);

    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelectorAll('.bh-dest-card').length).toBe(2);
    expect(el.querySelectorAll('.bh-ota-hotel-card').length).toBe(2);
    // Only hotelDanang has reviewCount > 0, so only 1 review badge renders
    expect(el.querySelectorAll('.bh-ota-review-badge').length).toBe(1);
    // Section 5 commitment pillars render 4 cards
    expect(el.querySelectorAll('.bh-trust-card').length).toBe(4);
  });

  it('switches city quick-filter tabs with in-memory caching and guards against stale rapid responses (Q3: A / F3)', () => {
    const slowSubject = new Subject<PublicFeaturedHotelsDto>();
    getFeaturedSpy.mockImplementation((_max?: number, city?: string | null) => {
      if (city === 'Thành phố Đà Nẵng') return slowSubject.asObservable();
      if (city === 'Thành phố Hồ Chí Minh') return of({ ...initialFeaturedResponse, hotels: [hotelSaigon] });
      return of(initialFeaturedResponse);
    });

    const fixture = TestBed.createComponent(HomeComponent);
    fixture.detectChanges();
    const comp = fixture.componentInstance;

    // Rapid switch: Danang (slow) -> Saigon (fast)
    comp.selectCityTab('Thành phố Đà Nẵng');
    expect(comp.isSwitchingCityTab()).toBe(true);

    comp.selectCityTab('Thành phố Hồ Chí Minh');
    expect(comp.isSwitchingCityTab()).toBe(false);
    expect(comp.featuredHotels().map(h => h.id)).toEqual(['h-sg-1']);

    // Stale Danang response arrives late -> must NOT overwrite Saigon
    slowSubject.next({ ...initialFeaturedResponse, hotels: [hotelDanang] });
    slowSubject.complete();
    expect(comp.selectedCityTab()).toBe('Thành phố Hồ Chí Minh');
    expect(comp.featuredHotels().map(h => h.id)).toEqual(['h-sg-1']);

    // Switching back to '' (All) hits cache without extra HTTP call
    const callsBefore = getFeaturedSpy.mock.calls.length;
    comp.selectCityTab('');
    expect(getFeaturedSpy.mock.calls.length).toBe(callsBefore);
    expect(comp.featuredHotels().length).toBe(2);
  });

  it('navigates to /hotels when clicking a destination and toggles wishlist without navigating', () => {
    const navigateSpy = vi.spyOn(router, 'navigate').mockResolvedValue(true);
    const fixture = TestBed.createComponent(HomeComponent);
    fixture.detectChanges();
    const comp = fixture.componentInstance;

    // Wishlist click stops propagation
    const mockEvent = { stopPropagation: vi.fn(), preventDefault: vi.fn() } as unknown as MouseEvent;
    comp.onToggleWishlist(hotelDanang, mockEvent);
    expect(mockEvent.stopPropagation).toHaveBeenCalled();
    expect(wishlistToggleSpy).toHaveBeenCalledWith('h-dn-1');
    expect(navigateSpy).not.toHaveBeenCalled();

    // Explore destination saves session and routes to /hotels
    comp.exploreDestination('Thành phố Đà Nẵng');
    expect(saveCriteriaSpy).toHaveBeenCalledWith(
      expect.objectContaining({ destination: 'Thành phố Đà Nẵng' }),
    );
    expect(navigateSpy).toHaveBeenCalledWith(['/hotels']);
  });

  it('handles city tab fetch errors gracefully without clearing destinations (F1)', () => {
    const fixture = TestBed.createComponent(HomeComponent);
    fixture.detectChanges();
    const comp = fixture.componentInstance;

    getFeaturedSpy.mockReturnValueOnce(throwError(() => new Error('network error')));
    comp.selectCityTab('Thành phố Đà Nẵng');

    expect(comp.isSwitchingCityTab()).toBe(false);
    expect(comp.popularDestinations().length).toBe(2);
    expect(toastrErrorSpy).toHaveBeenCalled();
  });
});
