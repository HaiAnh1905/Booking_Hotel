import { TestBed } from '@angular/core/testing';
import { RestService } from '@abp/ng.core';
import { of } from 'rxjs';
import { describe, it, expect, vi, beforeEach } from 'vitest';
import { FrontdeskService } from './frontdesk.service';

describe('FrontdeskService (No-Show & Reservations)', () => {
  let service: FrontdeskService;
  let restSpy: { request: ReturnType<typeof vi.fn> };

  beforeEach(() => {
    restSpy = { request: vi.fn().mockReturnValue(of({})) };
    TestBed.configureTestingModule({
      providers: [
        FrontdeskService,
        { provide: RestService, useValue: restSpy },
      ],
    });
    service = TestBed.inject(FrontdeskService);
  });

  it('calls GET noshow-preview and POST mark-no-show with expected payloads', () => {
    service.previewNoShow('b1', 'h1').subscribe();
    expect(restSpy.request).toHaveBeenCalledWith({
      method: 'GET',
      url: '/api/app/frontdesk/reservations/b1/noshow-preview',
      params: { hotelId: 'h1' },
    });

    service.markNoShow('b1', 'h1', 'Guest did not arrive').subscribe();
    expect(restSpy.request).toHaveBeenCalledWith({
      method: 'POST',
      url: '/api/app/frontdesk/reservations/b1/mark-no-show',
      body: { hotelId: 'h1', reason: 'Guest did not arrive' },
    });
  });

  it('calls late-arrival-hold, reinstate-preview and reinstate-noshow endpoints', () => {
    service.setLateArrivalHold('b1', {
      hotelId: 'h1',
      isLateArrivalGuaranteed: true,
      holdUntil: '2026-12-10T02:00:00',
      notes: 'Flight delayed',
    }).subscribe();
    expect(restSpy.request).toHaveBeenCalledWith({
      method: 'POST',
      url: '/api/app/frontdesk/reservations/b1/late-arrival-hold',
      body: {
        hotelId: 'h1',
        isLateArrivalGuaranteed: true,
        holdUntil: '2026-12-10T02:00:00',
        notes: 'Flight delayed',
      },
    });

    service.previewReinstateNoShow('b1', 'h1').subscribe();
    expect(restSpy.request).toHaveBeenCalledWith({
      method: 'GET',
      url: '/api/app/frontdesk/reservations/b1/reinstate-preview',
      params: { hotelId: 'h1' },
    });

    service.reinstateNoShow('b1', 'h1', 'Guest arrived next morning').subscribe();
    expect(restSpy.request).toHaveBeenCalledWith({
      method: 'POST',
      url: '/api/app/frontdesk/reservations/b1/reinstate-noshow',
      body: { hotelId: 'h1', reason: 'Guest arrived next morning' },
    });
  });
});
