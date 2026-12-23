import { Injectable, inject } from '@angular/core';
import { RestService } from '@abp/ng.core';
import { Observable } from 'rxjs';
import {
  CustomerNotificationCategory,
  CustomerNotificationListResultDto,
  CustomerNotificationUnreadCountDto,
  GetCustomerNotificationsInput,
  MarkAllNotificationsReadResultDto,
  MarkNotificationReadResultDto,
} from '../models/customer-notification.models';

@Injectable({
  providedIn: 'root',
})
export class CustomerNotificationService {
  private readonly restService = inject(RestService);
  private readonly apiName = 'Default';

  getList(input: GetCustomerNotificationsInput = {}): Observable<CustomerNotificationListResultDto> {
    const params: Record<string, string | number | boolean> = {
      skipCount: input.skipCount ?? 0,
      maxResultCount: input.maxResultCount ?? 10,
      evaluateReminders: input.evaluateReminders ?? true,
    };

    if (input.category !== null && input.category !== undefined) {
      params['category'] = input.category;
    }

    if (input.isRead !== null && input.isRead !== undefined) {
      params['isRead'] = input.isRead;
    }

    return this.restService.request<void, CustomerNotificationListResultDto>(
      {
        method: 'GET',
        url: '/api/app/customer-notifications',
        params,
      },
      { apiName: this.apiName }
    );
  }

  getUnreadCount(): Observable<CustomerNotificationUnreadCountDto> {
    return this.restService.request<void, CustomerNotificationUnreadCountDto>(
      {
        method: 'GET',
        url: '/api/app/customer-notifications/unread-count',
      },
      { apiName: this.apiName }
    );
  }

  markAsRead(id: string): Observable<MarkNotificationReadResultDto> {
    return this.restService.request<void, MarkNotificationReadResultDto>(
      {
        method: 'POST',
        url: `/api/app/customer-notifications/${encodeURIComponent(id)}/read`,
      },
      { apiName: this.apiName }
    );
  }

  markAllAsRead(category?: CustomerNotificationCategory | null): Observable<MarkAllNotificationsReadResultDto> {
    return this.restService.request<
      { category?: CustomerNotificationCategory | null },
      MarkAllNotificationsReadResultDto
    >(
      {
        method: 'POST',
        url: '/api/app/customer-notifications/read-all',
        body: { category: category ?? null },
      },
      { apiName: this.apiName }
    );
  }
}
