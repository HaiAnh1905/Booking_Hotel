import { Injectable, inject } from '@angular/core';
import { PagedResultDto, RestService } from '@abp/ng.core';
import { Observable, Subject, tap } from 'rxjs';

export enum StaffNotificationTargetRole {
  SystemAdmin = 1,
  TenantAdmin = 2,
  HotelManager = 3,
  Receptionist = 4,
}

export enum StaffNotificationCategory {
  Booking = 1,
  Payment = 2,
  Approval = 3,
  RoomAndStay = 4,
  ComplaintAndSla = 5,
  HotelOperations = 6,
  StaffAndSecurity = 7,
  SystemInfrastructure = 8,
}

export enum StaffNotificationSeverity {
  Info = 1,
  Warning = 2,
  Urgent = 3,
}

export interface StaffNotificationDto {
  id: string;
  tenantId?: string | null;
  hotelId?: string | null;
  targetRole: StaffNotificationTargetRole;
  category: StaffNotificationCategory;
  eventType: number;
  severity: StaffNotificationSeverity;
  title: string;
  message: string;
  actionUrl?: string | null;
  relatedEntityId?: string | null;
  isRead: boolean;
  readAt?: string | null;
  creationTime: string;
}

export interface GetStaffNotificationsInputDto {
  targetRole: StaffNotificationTargetRole;
  hotelId?: string | null;
  isRead?: boolean;
  category?: StaffNotificationCategory;
  severity?: StaffNotificationSeverity;
  keyword?: string;
  skipCount?: number;
  maxResultCount?: number;
}

export interface StaffNotificationUnreadCountDto {
  unreadCount: number;
  urgentUnreadCount: number;
}

@Injectable({
  providedIn: 'root',
})
export class StaffNotificationService {
  private readonly rest = inject(RestService);
  private readonly changedSubject = new Subject<void>();

  readonly changed$ = this.changedSubject.asObservable();

  getList(input: GetStaffNotificationsInputDto): Observable<PagedResultDto<StaffNotificationDto>> {
    const params: Record<string, string | number | boolean> = {
      targetRole: input.targetRole,
      skipCount: input.skipCount ?? 0,
      maxResultCount: input.maxResultCount ?? 15,
    };

    if (input.hotelId) {
      params['hotelId'] = input.hotelId;
    }
    if (input.isRead !== undefined) {
      params['isRead'] = input.isRead;
    }
    if (input.category !== undefined) {
      params['category'] = input.category;
    }
    if (input.severity !== undefined) {
      params['severity'] = input.severity;
    }
    if (input.keyword && input.keyword.trim()) {
      params['keyword'] = input.keyword.trim();
    }

    return this.rest.request<void, PagedResultDto<StaffNotificationDto>>(
      {
        method: 'GET',
        url: '/api/app/staff-notifications',
        params,
      },
      { apiName: 'default' }
    );
  }

  getUnreadCount(
    targetRole: StaffNotificationTargetRole,
    hotelId?: string | null
  ): Observable<StaffNotificationUnreadCountDto> {
    const params: Record<string, string | number> = { targetRole };
    if (hotelId) {
      params['hotelId'] = hotelId;
    }

    return this.rest.request<void, StaffNotificationUnreadCountDto>(
      {
        method: 'GET',
        url: '/api/app/staff-notifications/unread-count',
        params,
      },
      { apiName: 'default', skipHandleError: true }
    );
  }

  markAsRead(id: string): Observable<void> {
    return this.rest
      .request<void, void>(
        {
          method: 'POST',
          url: `/api/app/staff-notifications/${id}/mark-as-read`,
        },
        { apiName: 'default', skipHandleError: true }
      )
      .pipe(tap(() => this.changedSubject.next()));
  }

  markAllAsRead(targetRole: StaffNotificationTargetRole, hotelId?: string | null): Observable<number> {
    return this.rest
      .request<{ targetRole: StaffNotificationTargetRole; hotelId?: string | null }, number>(
        {
          method: 'POST',
          url: '/api/app/staff-notifications/mark-all-as-read',
          body: { targetRole, hotelId: hotelId || null },
        },
        { apiName: 'default' }
      )
      .pipe(tap(() => this.changedSubject.next()));
  }
}
