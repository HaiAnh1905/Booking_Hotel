import { TestBed } from '@angular/core/testing';
import { RestService } from '@abp/ng.core';
import { of } from 'rxjs';
import { describe, it, expect, vi, beforeEach } from 'vitest';
import { CustomerBookingService } from './customer-booking.service';

describe('CustomerBookingService', () => {
  let service: CustomerBookingService;
  let restSpy: { request: ReturnType<typeof vi.fn> };

  beforeEach(() => {
    restSpy = { request: vi.fn().mockReturnValue(of({})) };
    TestBed.configureTestingModule({
      providers: [
        CustomerBookingService,
        { provide: RestService, useValue: restSpy },
      ],
    });
    service = TestBed.inject(CustomerBookingService);
  });

  it('fetches customer bookings list with query params', () => {
    service.getMyBookings({ skipCount: 0, maxResultCount: 10 }).subscribe();

    expect(restSpy.request).toHaveBeenCalledWith(
      {
        method: 'GET',
        url: '/api/app/customer-bookings/my',
        params: { skipCount: 0, maxResultCount: 10 },
      },
      { skipHandleError: true }
    );
  });

  it('cancels a booking via POST /api/app/customer-bookings/{id}/cancel', () => {
    service.cancel('bk-1', { reason: 'Schedule changed' }).subscribe();

    expect(restSpy.request).toHaveBeenCalledWith(
      {
        method: 'POST',
        url: '/api/app/customer-bookings/bk-1/cancel',
        body: { reason: 'Schedule changed' },
      },
      { skipHandleError: true }
    );
  });
});
