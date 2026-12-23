import { TestBed } from '@angular/core/testing';
import { RestService } from '@abp/ng.core';
import { of } from 'rxjs';
import { describe, it, expect, vi, beforeEach } from 'vitest';
import { ExtraServiceCategory, FolioService, FolioStatus } from './folio.service';

describe('FolioService', () => {
  let service: FolioService;
  let restSpy: { request: ReturnType<typeof vi.fn> };

  beforeEach(() => {
    restSpy = { request: vi.fn().mockReturnValue(of({})) };
    TestBed.configureTestingModule({
      providers: [
        FolioService,
        { provide: RestService, useValue: restSpy },
      ],
    });
    service = TestBed.inject(FolioService);
  });

  it('calls GET /api/app/frontdesk/folios with status and onlyWithBalance params', () => {
    service.getFrontdeskFolios({
      hotelId: 'h1',
      status: FolioStatus.Open,
      onlyWithBalance: true,
      keyword: 'FL-2026',
    }).subscribe();

    expect(restSpy.request).toHaveBeenCalledWith({
      method: 'GET',
      url: '/api/app/frontdesk/folios',
      params: {
        hotelId: 'h1',
        status: FolioStatus.Open,
        onlyWithBalance: true,
        keyword: 'FL-2026',
        skipCount: 0,
        maxResultCount: 20,
      },
    });
  });

  it('calls POST /api/app/frontdesk/folios/{id}/charges when adding extra service', () => {
    const body = { hotelId: 'h1', extraServiceId: 'svc-1', quantity: 2 };
    service.addServiceCharge('folio-1', body).subscribe();

    expect(restSpy.request).toHaveBeenCalledWith({
      method: 'POST',
      url: '/api/app/frontdesk/folios/folio-1/charges',
      body,
    });
  });

  it('calls POST /api/app/manager/extra-services when creating a catalog item', () => {
    const body = {
      hotelId: 'h1',
      nameVi: 'Nước suối',
      nameEn: 'Mineral Water',
      category: ExtraServiceCategory.Minibar,
      unitVi: 'Chai',
      unitEn: 'Bottle',
      unitPrice: 25000,
      isActive: true,
    };
    service.createExtraService(body).subscribe();

    expect(restSpy.request).toHaveBeenCalledWith({
      method: 'POST',
      url: '/api/app/manager/extra-services',
      body,
    });
  });
});
