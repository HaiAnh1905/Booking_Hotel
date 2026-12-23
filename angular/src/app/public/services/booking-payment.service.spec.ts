import { TestBed } from '@angular/core/testing';
import { RestService } from '@abp/ng.core';
import { of } from 'rxjs';
import { describe, it, expect, vi, beforeEach } from 'vitest';
import { BookingPaymentService } from './booking-payment.service';

describe('BookingPaymentService', () => {
  let service: BookingPaymentService;
  let restSpy: { request: ReturnType<typeof vi.fn> };

  beforeEach(() => {
    restSpy = { request: vi.fn().mockReturnValue(of({})) };
    TestBed.configureTestingModule({
      providers: [
        BookingPaymentService,
        { provide: RestService, useValue: restSpy },
      ],
    });
    service = TestBed.inject(BookingPaymentService);
  });

  it('initiates online payment via POST /api/app/booking-payments/initiate', () => {
    const input = { bookingId: 'b-100', bankCode: 'NCB' };
    service.initiateOnlinePayment(input).subscribe();

    expect(restSpy.request).toHaveBeenCalledWith(
      {
        method: 'POST',
        url: '/api/app/booking-payments/initiate',
        body: input,
      },
      { apiName: 'Default', skipHandleError: true }
    );
  });

  it('completes simulated payment via POST /api/app/booking-payments/simulated/complete', () => {
    const input = {
      transactionCode: 'PAY-123',
      signature: 'hmac-sig',
      outcome: 'Success' as const,
      bankCode: 'NCB',
    };
    service.completeSimulatedPayment(input).subscribe();

    expect(restSpy.request).toHaveBeenCalledWith(
      {
        method: 'POST',
        url: '/api/app/booking-payments/simulated-complete',
        body: input,
      },
      { apiName: 'Default', skipHandleError: true }
    );
  });
});
