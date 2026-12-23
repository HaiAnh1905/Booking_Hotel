import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, Router, RouterStateSnapshot, UrlTree } from '@angular/router';
import { ConfigStateService, LocalizationService } from '@abp/ng.core';
import { OAuthStorage } from 'angular-oauth2-oidc';
import { describe, it, expect, vi } from 'vitest';
import { hotelManagerGuard, receptionistGuard, systemAdminGuard, tenantAdminGuard } from './role-guards';
import { BhToastrService } from '../../shared/components/toastr/bh-toastr.service';

function setupGuardTest(roles: string[], tenantId: string | null) {
  const toastr = { warning: vi.fn() };
  const router = {
    createUrlTree: vi.fn((commands: string[]) => ({ commands } as unknown as UrlTree)),
  };

  TestBed.configureTestingModule({
    providers: [
      { provide: Router, useValue: router },
      { provide: BhToastrService, useValue: toastr },
      { provide: LocalizationService, useValue: { instant: (k: string) => k } },
      { provide: OAuthStorage, useValue: { getItem: () => null } },
      {
        provide: ConfigStateService,
        useValue: {
          getOne: (key: string) => {
            if (key === 'currentUser') return { roles, tenantId };
            if (key === 'currentTenant') return { id: tenantId };
            return null;
          },
        },
      },
    ],
  });

  return { router, toastr };
}

describe('Role Guards', () => {
  const dummyRoute = {} as ActivatedRouteSnapshot;
  const dummyState = { url: '/test' } as RouterStateSnapshot;

  it('systemAdminGuard allows Host SystemAdmin and blocks TenantAdmin', () => {
    setupGuardTest(['SystemAdmin'], null);
    const allowed = TestBed.runInInjectionContext(() => systemAdminGuard(dummyRoute, dummyState));
    expect(allowed).toBe(true);

    TestBed.resetTestingModule();
    const { router } = setupGuardTest(['TenantAdmin'], 'tenant-1');
    const blocked = TestBed.runInInjectionContext(() => systemAdminGuard(dummyRoute, dummyState));
    expect(blocked).not.toBe(true);
    expect(router.createUrlTree).toHaveBeenCalledWith(['/tenant/dashboard']);
  });

  it('tenantAdminGuard allows TenantAdmin and blocks Receptionist', () => {
    setupGuardTest(['TenantAdmin'], 'tenant-1');
    expect(TestBed.runInInjectionContext(() => tenantAdminGuard(dummyRoute, dummyState))).toBe(true);

    TestBed.resetTestingModule();
    const { router } = setupGuardTest(['Receptionist'], 'tenant-1');
    const blocked = TestBed.runInInjectionContext(() => tenantAdminGuard(dummyRoute, dummyState));
    expect(blocked).not.toBe(true);
    expect(router.createUrlTree).toHaveBeenCalledWith(['/frontdesk/room-rack']);
  });

  it('hotelManagerGuard allows HotelManager and receptionistGuard allows Receptionist', () => {
    setupGuardTest(['HotelManager'], 'tenant-1');
    expect(TestBed.runInInjectionContext(() => hotelManagerGuard(dummyRoute, dummyState))).toBe(true);

    TestBed.resetTestingModule();
    setupGuardTest(['Receptionist'], 'tenant-1');
    expect(TestBed.runInInjectionContext(() => receptionistGuard(dummyRoute, dummyState))).toBe(true);
  });
});
