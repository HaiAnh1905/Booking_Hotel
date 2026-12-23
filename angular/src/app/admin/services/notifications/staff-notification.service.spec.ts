import { TestBed } from '@angular/core/testing';
import { RestService } from '@abp/ng.core';
import { firstValueFrom, of } from 'rxjs';
import {
  StaffNotificationCategory,
  StaffNotificationService,
  StaffNotificationSeverity,
  StaffNotificationTargetRole,
} from './staff-notification.service';

describe('StaffNotificationService (RM-028)', () => {
  let service: StaffNotificationService;
  let restSpy: { request: ReturnType<typeof vi.fn> };

  beforeEach(() => {
    restSpy = {
      request: vi.fn(),
    };

    TestBed.configureTestingModule({
      providers: [
        StaffNotificationService,
        { provide: RestService, useValue: restSpy },
      ],
    });

    service = TestBed.inject(StaffNotificationService);
  });

  it('passes targetRole, hotelId, and filters to GET /api/app/staff-notifications', async () => {
    restSpy.request.mockReturnValue(of({ totalCount: 1, items: [] }));

    await firstValueFrom(
      service.getList({
        targetRole: StaffNotificationTargetRole.HotelManager,
        hotelId: 'hotel-1',
        isRead: false,
        category: StaffNotificationCategory.Approval,
        severity: StaffNotificationSeverity.Urgent,
        keyword: 'BK-001',
        skipCount: 0,
        maxResultCount: 15,
      })
    );

    expect(restSpy.request).toHaveBeenCalledWith(
      {
        method: 'GET',
        url: '/api/app/staff-notifications',
        params: {
          targetRole: StaffNotificationTargetRole.HotelManager,
          hotelId: 'hotel-1',
          isRead: false,
          category: StaffNotificationCategory.Approval,
          severity: StaffNotificationSeverity.Urgent,
          keyword: 'BK-001',
          skipCount: 0,
          maxResultCount: 15,
        },
      },
      { apiName: 'default' }
    );
  });

  it('emits on changed$ when markAsRead or markAllAsRead succeeds', async () => {
    restSpy.request.mockReturnValue(of(void 0));
    const emitted = vi.fn();
    service.changed$.subscribe(emitted);

    await firstValueFrom(service.markAsRead('notif-1'));
    await firstValueFrom(service.markAllAsRead(StaffNotificationTargetRole.Receptionist, 'hotel-1'));

    expect(emitted).toHaveBeenCalledTimes(2);
  });
});
