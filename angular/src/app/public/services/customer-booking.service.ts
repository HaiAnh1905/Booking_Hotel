import { Injectable, inject } from '@angular/core';
import { PagedResultDto, RestService } from '@abp/ng.core';
import { Observable } from 'rxjs';
import {
  CancelCustomerBookingInput,
  CreateCustomerBookingInput,
  CustomerBookingCheckoutContextDto,
  CustomerBookingDetailDto,
  CustomerBookingSummaryDto,
  CustomerPromotionPreviewDto,
  GetMyBookingsInput,
  PrepareCustomerBookingInput,
  PreviewCustomerPromotionInput,
  ReleaseRoomHoldInput,
} from '../models/customer-booking.models';

@Injectable({
  providedIn: 'root',
})
export class CustomerBookingService {
  private readonly rest = inject(RestService);

  prepare(input: PrepareCustomerBookingInput): Observable<CustomerBookingCheckoutContextDto> {
    return this.rest.request<PrepareCustomerBookingInput, CustomerBookingCheckoutContextDto>(
      {
        method: 'POST',
        url: '/api/app/customer-bookings/prepare',
        body: input,
      },
      { skipHandleError: true }
    );
  }

  reacquireHold(input: PrepareCustomerBookingInput): Observable<CustomerBookingCheckoutContextDto> {
    return this.rest.request<PrepareCustomerBookingInput, CustomerBookingCheckoutContextDto>(
      {
        method: 'POST',
        url: '/api/app/customer-bookings/holds/reacquire',
        body: input,
      },
      { skipHandleError: true }
    );
  }

  releaseHold(input: ReleaseRoomHoldInput): Observable<void> {
    return this.rest.request<ReleaseRoomHoldInput, void>(
      {
        method: 'POST',
        url: '/api/app/customer-bookings/holds/release',
        body: input,
      },
      { skipHandleError: true }
    );
  }

  previewPromotion(input: PreviewCustomerPromotionInput): Observable<CustomerPromotionPreviewDto> {
    return this.rest.request<PreviewCustomerPromotionInput, CustomerPromotionPreviewDto>(
      {
        method: 'POST',
        url: '/api/app/customer-bookings/preview-promotion',
        body: input,
      },
      { skipHandleError: true }
    );
  }

  create(input: CreateCustomerBookingInput): Observable<CustomerBookingDetailDto> {
    return this.rest.request<CreateCustomerBookingInput, CustomerBookingDetailDto>(
      {
        method: 'POST',
        url: '/api/app/customer-bookings',
        body: input,
      },
      { skipHandleError: true }
    );
  }

  getMyBookings(input?: GetMyBookingsInput): Observable<PagedResultDto<CustomerBookingSummaryDto>> {
    const params: Record<string, string | number> = {};
    if (input?.bookingStatus !== undefined && input?.bookingStatus !== null) {
      params['bookingStatus'] = input.bookingStatus;
    }
    if (input?.skipCount !== undefined) {
      params['skipCount'] = input.skipCount;
    }
    if (input?.maxResultCount !== undefined) {
      params['maxResultCount'] = input.maxResultCount;
    }

    return this.rest.request<void, PagedResultDto<CustomerBookingSummaryDto>>(
      {
        method: 'GET',
        url: '/api/app/customer-bookings/my',
        params,
      },
      { skipHandleError: true }
    );
  }

  getDetail(id: string): Observable<CustomerBookingDetailDto> {
    return this.rest.request<void, CustomerBookingDetailDto>(
      {
        method: 'GET',
        url: `/api/app/customer-bookings/${id}`,
      },
      { skipHandleError: true }
    );
  }

  cancel(id: string, input: CancelCustomerBookingInput): Observable<CustomerBookingDetailDto> {
    return this.rest.request<CancelCustomerBookingInput, CustomerBookingDetailDto>(
      {
        method: 'POST',
        url: `/api/app/customer-bookings/${id}/cancel`,
        body: input,
      },
      { skipHandleError: true }
    );
  }
}
