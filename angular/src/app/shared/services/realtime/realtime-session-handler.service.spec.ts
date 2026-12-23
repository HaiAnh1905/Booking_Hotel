import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Router } from '@angular/router';
import { ConfigStateService } from '@abp/ng.core';
import { of } from 'rxjs';
import { vi, describe, it, expect, beforeEach } from 'vitest';
import { RealtimeSessionHandlerService } from './realtime-session-handler.service';
import { RealtimeConnectionService } from './realtime-connection.service';
import { RealtimeEventType, RealtimeModules } from './realtime.models';
import { CustomAuthService } from '../../../auth/services/custom-auth.service';
import { PropertyContextService } from '../../../admin/services/property-context.service';
import { BhToastrService } from '../../components/toastr/bh-toastr.service';

describe('RealtimeSessionHandlerService', () => {
  let handler: RealtimeSessionHandlerService;
  let realtime: RealtimeConnectionService;
  let authLogoutSpy: ReturnType<typeof vi.fn>;
  let routerNavigateSpy: ReturnType<typeof vi.fn>;
  let toastrErrorSpy: ReturnType<typeof vi.fn>;
  let toastrWarningSpy: ReturnType<typeof vi.fn>;
  let httpMock: HttpTestingController;
  let propertyContext: PropertyContextService;

  const userId = '11111111-1111-1111-1111-111111111111';

  beforeEach(() => {
    authLogoutSpy = vi.fn(() => of(true));
    routerNavigateSpy = vi.fn(() => Promise.resolve(true));
    toastrErrorSpy = vi.fn();
    toastrWarningSpy = vi.fn();

    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        RealtimeSessionHandlerService,
        RealtimeConnectionService,
        PropertyContextService,
        {
          provide: ConfigStateService,
          useValue: {
            getOne$: vi.fn(() => of({ isAuthenticated: true, id: userId })),
            getOne: vi.fn(() => ({ isAuthenticated: true, id: userId })),
            refreshAppState: vi.fn(() => of({})),
          },
        },
        {
          provide: CustomAuthService,
          useValue: {
            getAccessToken: vi.fn(() => ''),
            getAccessTokenExpiration: vi.fn(() => 0),
            trySilentRefresh: vi.fn(() => of('new-token')),
            logout: authLogoutSpy,
          },
        },
        {
          provide: Router,
          useValue: {
            navigate: routerNavigateSpy,
          },
        },
        {
          provide: BhToastrService,
          useValue: {
            error: toastrErrorSpy,
            warning: toastrWarningSpy,
            success: vi.fn(),
            info: vi.fn(),
          },
        },
      ],
    });

    handler = TestBed.inject(RealtimeSessionHandlerService);
    realtime = TestBed.inject(RealtimeConnectionService);
    propertyContext = TestBed.inject(PropertyContextService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  it('should force logout when current user account is locked', async () => {
    await handler.handleStaffSecurityEvent({
      eventType: RealtimeEventType.StaffAccountLockChanged,
      module: RealtimeModules.Staff,
      entityId: userId,
      metadata: { isLocked: 'true' },
      occurredAtUtc: new Date().toISOString(),
    });

    expect(toastrErrorSpy).toHaveBeenCalledWith('Realtime:Toast:AccountLocked', 'Toastr:Error', 6000);
    expect(authLogoutSpy).toHaveBeenCalledTimes(1);
    expect(routerNavigateSpy).toHaveBeenCalledWith(['/auth/login']);
  });

  it('should ignore lock events targeting a different user', async () => {
    await handler.handleStaffSecurityEvent({
      eventType: RealtimeEventType.StaffAccountLockChanged,
      module: RealtimeModules.Staff,
      entityId: '22222222-2222-2222-2222-222222222222',
      metadata: { isLocked: 'true' },
      occurredAtUtc: new Date().toISOString(),
    });

    expect(authLogoutSpy).not.toHaveBeenCalled();
  });

  it('should switch to another assigned hotel when current hotel access is revoked (Q2)', async () => {
    propertyContext.setActiveHotel('aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa');

    const promise = handler.handleStaffSecurityEvent({
      eventType: RealtimeEventType.StaffRolesOrHotelsChanged,
      module: RealtimeModules.Staff,
      entityId: userId,
      occurredAtUtc: new Date().toISOString(),
    });

    // Wait microtasks for refreshToken + refreshAppState
    await Promise.resolve();
    await Promise.resolve();

    const req = httpMock.expectOne(r => r.url.endsWith('/api/app/hotel/lookup'));
    req.flush([{ id: 'bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb', name: 'Branch B', code: 'HTB' }]);

    await promise;

    expect(propertyContext.currentHotelId()).toBe('bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb');
    expect(toastrWarningSpy).toHaveBeenCalledWith('Realtime:Toast:HotelAccessRevoked', 'Toastr:Warning', 5500);
    expect(realtime.connectionState()).toBe('disconnected');
  });
});
