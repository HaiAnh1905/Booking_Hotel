import { TestBed } from '@angular/core/testing';
import { RestService } from '@abp/ng.core';
import { of } from 'rxjs';
import { vi, describe, it, expect, beforeEach } from 'vitest';
import { ManagerRateService } from './manager-rate.service';

describe('ManagerRateService (RM-030 Mapping APIs)', () => {
  let service: ManagerRateService;
  let restRequestSpy: ReturnType<typeof vi.fn>;

  beforeEach(() => {
    restRequestSpy = vi.fn(() => of({}));
    TestBed.configureTestingModule({
      providers: [
        ManagerRateService,
        {
          provide: RestService,
          useValue: { request: restRequestSpy },
        },
      ],
    });
    service = TestBed.inject(ManagerRateService);
  });

  it('should call GET /mappings with hotelId', () => {
    service.getMappingMatrix('h-1').subscribe();
    expect(restRequestSpy).toHaveBeenCalledWith({
      method: 'GET',
      url: '/api/app/manager/rooms/pricing/mappings',
      params: { hotelId: 'h-1' },
    });
  });

  it('should call PUT /mappings/cell with cell payload', () => {
    const body = {
      hotelId: 'h-1',
      roomTypeId: 'rt-1',
      ratePlanId: 'rp-1',
      isActive: true,
      useAutoPrice: true,
      minNights: 2,
      maxNights: 7,
    };
    service.upsertMappingCell(body).subscribe();
    expect(restRequestSpy).toHaveBeenCalledWith({
      method: 'PUT',
      url: '/api/app/manager/rooms/pricing/mappings/cell',
      body,
    });
  });

  it('should call DELETE /mappings/cell with composite query params', () => {
    service.deleteMappingCell('h-1', 'rt-1', 'rp-1').subscribe();
    expect(restRequestSpy).toHaveBeenCalledWith({
      method: 'DELETE',
      url: '/api/app/manager/rooms/pricing/mappings/cell',
      params: { hotelId: 'h-1', roomTypeId: 'rt-1', ratePlanId: 'rp-1' },
    });
  });

  it('should call POST /mappings/bulk-upsert and /mappings/bulk-toggle', () => {
    const bulkBody = {
      hotelId: 'h-1',
      roomTypeIds: ['rt-1', 'rt-2'],
      ratePlanIds: ['rp-1'],
      isActive: true,
      useAutoPrice: true,
      overwriteExisting: false,
    };
    service.bulkUpsertMappings(bulkBody).subscribe();
    expect(restRequestSpy).toHaveBeenCalledWith({
      method: 'POST',
      url: '/api/app/manager/rooms/pricing/mappings/bulk-upsert',
      body: bulkBody,
    });

    const toggleBody = { hotelId: 'h-1', ratePlanId: 'rp-1', isActive: false };
    service.bulkToggleMappings(toggleBody).subscribe();
    expect(restRequestSpy).toHaveBeenCalledWith({
      method: 'POST',
      url: '/api/app/manager/rooms/pricing/mappings/bulk-toggle',
      body: toggleBody,
    });
  });
});
