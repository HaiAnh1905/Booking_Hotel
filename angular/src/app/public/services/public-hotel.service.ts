import { Injectable, inject } from '@angular/core';
import { RestService } from '@abp/ng.core';
import { Observable } from 'rxjs';
import {
  GetPublicHotelDetailInput,
  GetPublicHotelsInput,
  PublicFeaturedHotelsDto,
  PublicHotelDetailDto,
  PublicHotelListResultDto,
  PublicRateSelectionVerificationDto,
  VerifyPublicRateSelectionInput,
} from '../models/public-hotel.models';

@Injectable({
  providedIn: 'root',
})
export class PublicHotelService {
  private readonly restService = inject(RestService);
  private readonly apiName = 'Default';

  getFeatured(maxCount = 6, city?: string | null): Observable<PublicFeaturedHotelsDto> {
    const params: Record<string, string | number> = { maxCount };
    if (city && city.trim()) {
      params['city'] = city.trim();
    }

    return this.restService.request<void, PublicFeaturedHotelsDto>(
      {
        method: 'GET',
        url: '/api/app/public/hotels/featured',
        params,
      },
      { apiName: this.apiName }
    );
  }

  getCities(): Observable<string[]> {
    return this.restService.request<void, string[]>(
      {
        method: 'GET',
        url: '/api/app/public/hotels/cities',
      },
      { apiName: this.apiName }
    );
  }

  getList(input: GetPublicHotelsInput): Observable<PublicHotelListResultDto> {
    const params: Record<string, string | number | boolean | (string | number)[]> = {};
    if (input.keyword) params['keyword'] = input.keyword;
    if (input.city) params['city'] = input.city;
    if (input.minStarRating != null) params['minStarRating'] = input.minStarRating;
    if (input.maxStarRating != null) params['maxStarRating'] = input.maxStarRating;
    if (input.starRatings && input.starRatings.length > 0) params['starRatings'] = input.starRatings;
    if (input.amenities && input.amenities.length > 0) params['amenities'] = input.amenities;
    if (input.freeCancellationOnly) params['freeCancellationOnly'] = true;
    if (input.breakfastIncludedOnly) params['breakfastIncludedOnly'] = true;
    if (input.payAtHotelOnly) params['payAtHotelOnly'] = true;
    if (input.hotelIds !== undefined) params['hotelIds'] = input.hotelIds;
    if (input.minPrice != null) params['minPrice'] = input.minPrice;
    if (input.maxPrice != null) params['maxPrice'] = input.maxPrice;
    if (input.checkInDate) params['checkInDate'] = input.checkInDate;
    if (input.checkOutDate) params['checkOutDate'] = input.checkOutDate;
    if (input.guests != null) params['guests'] = input.guests;
    if (input.rooms != null) params['rooms'] = input.rooms;
    if (input.sortBy != null) params['sortBy'] = input.sortBy;
    if (input.skipCount != null) params['skipCount'] = input.skipCount;
    if (input.maxResultCount != null) params['maxResultCount'] = input.maxResultCount;

    return this.restService.request<void, PublicHotelListResultDto>(
      {
        method: 'GET',
        url: '/api/app/public/hotels',
        params: params as Record<string, any>,
      },
      { apiName: this.apiName }
    );
  }

  getDetail(id: string, input: GetPublicHotelDetailInput): Observable<PublicHotelDetailDto> {
    const params: Record<string, string | number> = {};
    if (input.checkInDate) params['checkInDate'] = input.checkInDate;
    if (input.checkOutDate) params['checkOutDate'] = input.checkOutDate;
    if (input.guests != null) params['guests'] = input.guests;
    if (input.rooms != null) params['rooms'] = input.rooms;

    return this.restService.request<void, PublicHotelDetailDto>(
      {
        method: 'GET',
        url: `/api/app/public/hotels/${id}`,
        params,
      },
      { apiName: this.apiName, skipHandleError: true }
    );
  }

  verifySelection(
    id: string,
    input: VerifyPublicRateSelectionInput
  ): Observable<PublicRateSelectionVerificationDto> {
    const params: Record<string, string | number> = {
      roomTypeId: input.roomTypeId,
    };
    if (input.ratePlanId) params['ratePlanId'] = input.ratePlanId;
    if (input.checkInDate) params['checkInDate'] = input.checkInDate;
    if (input.checkOutDate) params['checkOutDate'] = input.checkOutDate;
    if (input.guests != null) params['guests'] = input.guests;
    if (input.rooms != null) params['rooms'] = input.rooms;

    return this.restService.request<void, PublicRateSelectionVerificationDto>(
      {
        method: 'GET',
        url: `/api/app/public/hotels/${id}/verify-selection`,
        params,
      },
      { apiName: this.apiName, skipHandleError: true }
    );
  }
}
