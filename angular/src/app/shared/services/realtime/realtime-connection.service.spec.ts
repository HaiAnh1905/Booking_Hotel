import { TestBed } from '@angular/core/testing';
import { ConfigStateService } from '@abp/ng.core';
import { of } from 'rxjs';
import { vi, describe, it, expect, beforeEach } from 'vitest';
import { RealtimeConnectionService } from './realtime-connection.service';
import { RealtimeEventType, RealtimeModules } from './realtime.models';
import { CustomAuthService } from '../../../auth/services/custom-auth.service';
import { PropertyContextService } from '../../../admin/services/property-context.service';

describe('RealtimeConnectionService', () => {
  let service: RealtimeConnectionService;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        RealtimeConnectionService,
        PropertyContextService,
        {
          provide: ConfigStateService,
          useValue: {
            getOne$: vi.fn(() => of({ isAuthenticated: false })),
          },
        },
        {
          provide: CustomAuthService,
          useValue: {
            getAccessToken: vi.fn(() => ''),
            getAccessTokenExpiration: vi.fn(() => 0),
            trySilentRefresh: vi.fn(() => of(null)),
          },
        },
      ],
    });

    service = TestBed.inject(RealtimeConnectionService);
  });

  it('should filter events by module name case-insensitively', () => {
    const received: number[] = [];
    const sub = service.onModules$([RealtimeModules.Bookings, RealtimeModules.Rooms], 0).subscribe(evt => {
      received.push(evt.eventType);
    });

    service.emitForTesting({
      eventType: RealtimeEventType.BookingCreated,
      module: RealtimeModules.Bookings,
      occurredAtUtc: new Date().toISOString(),
    });
    service.emitForTesting({
      eventType: RealtimeEventType.RoomPriceUpdated,
      module: RealtimeModules.Pricing,
      occurredAtUtc: new Date().toISOString(),
    });
    service.emitForTesting({
      eventType: RealtimeEventType.RoomStatusChanged,
      module: 'rooms',
      occurredAtUtc: new Date().toISOString(),
    });

    expect(received).toEqual([RealtimeEventType.BookingCreated, RealtimeEventType.RoomStatusChanged]);
    sub.unsubscribe();
  });

  it('should debounce burst events within window', async () => {
    vi.useFakeTimers();
    const received: number[] = [];
    const sub = service.onModules$([RealtimeModules.Pricing], 300).subscribe(evt => {
      received.push(evt.eventType);
    });

    service.emitForTesting({
      eventType: RealtimeEventType.RoomPriceUpdated,
      module: RealtimeModules.Pricing,
      occurredAtUtc: new Date().toISOString(),
    });
    service.emitForTesting({
      eventType: RealtimeEventType.RatePlanUpdated,
      module: RealtimeModules.Pricing,
      occurredAtUtc: new Date().toISOString(),
    });

    expect(received.length).toBe(0);
    vi.advanceTimersByTime(310);
    expect(received).toEqual([RealtimeEventType.RatePlanUpdated]);

    sub.unsubscribe();
    vi.useRealTimers();
  });

  it('should filter by specific event types', () => {
    const received: number[] = [];
    const sub = service.onEventTypes$([RealtimeEventType.StaffAccountLockChanged]).subscribe(evt => {
      received.push(evt.eventType);
    });

    service.emitForTesting({
      eventType: RealtimeEventType.StaffRolesOrHotelsChanged,
      module: RealtimeModules.Staff,
      occurredAtUtc: new Date().toISOString(),
    });
    service.emitForTesting({
      eventType: RealtimeEventType.StaffAccountLockChanged,
      module: RealtimeModules.Staff,
      occurredAtUtc: new Date().toISOString(),
    });

    expect(received).toEqual([RealtimeEventType.StaffAccountLockChanged]);
    sub.unsubscribe();
  });
});
