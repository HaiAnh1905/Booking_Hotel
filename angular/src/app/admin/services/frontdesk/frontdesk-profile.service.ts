import { Injectable, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { RestService } from '@abp/ng.core';
import { Observable, tap } from 'rxjs';
import { environment } from '../../../../environments/environment';
import {
  ActiveSessionDto,
  ChangePasswordResultDto,
  CustomerChangePasswordDto,
  UploadAvatarResultDto,
} from '../../../public/services/customer-profile.service';

export interface FrontdeskAssignedHotelDto {
  hotelId: string;
  name: string;
  code: string;
  city?: string | null;
  address?: string | null;
  isOperating: boolean;
  isPrimary: boolean;
}

export interface FrontdeskProfileStatsDto {
  handledStayOperationsCount: number;
  submittedApprovalsCount: number;
  recordedPaymentsCount: number;
}

export interface FrontdeskProfileDto {
  userId: string;
  userName: string;
  avatarUrl?: string | null;
  firstName: string;
  lastName: string;
  fullName: string;
  email: string;
  phoneNumber?: string | null;
  dateOfBirth?: string | null;
  gender?: string | null;
  address?: string | null;
  creationTime: string;
  isActive: boolean;
  hasPassword: boolean;
  tenantName?: string | null;
  roles: string[];
  assignedHotel?: FrontdeskAssignedHotelDto | null;
  lastProfileUpdatedAt?: string | null;
  lastPasswordChangedAt?: string | null;
  stats: FrontdeskProfileStatsDto;
}

export interface UpdateFrontdeskProfileDto {
  firstName: string;
  lastName?: string | null;
  phoneNumber?: string | null;
  dateOfBirth?: string | null;
  gender?: string | null;
  address?: string | null;
}

@Injectable({ providedIn: 'root' })
export class FrontdeskProfileService {
  private readonly rest = inject(RestService);
  private readonly http = inject(HttpClient);
  private readonly apiBase = (environment.apis?.default?.url || '').replace(/\/$/, '');

  readonly profile = signal<FrontdeskProfileDto | null>(null);

  resolveAvatarUrl(avatarUrl?: string | null): string | null {
    if (!avatarUrl) return null;
    if (/^https?:\/\//i.test(avatarUrl)) return avatarUrl;
    return `${this.apiBase}${avatarUrl.startsWith('/') ? '' : '/'}${avatarUrl}`;
  }

  clear(): void {
    this.profile.set(null);
  }

  loadProfile(): void {
    this.getProfile(true).subscribe({ error: () => {} });
  }

  getProfile(skipHandleError = false): Observable<FrontdeskProfileDto> {
    return this.rest
      .request<void, FrontdeskProfileDto>(
        {
          method: 'GET',
          url: '/api/app/frontdesk/profile',
        },
        { skipHandleError }
      )
      .pipe(tap(res => this.profile.set(res)));
  }

  updateProfile(input: UpdateFrontdeskProfileDto): Observable<FrontdeskProfileDto> {
    return this.rest
      .request<UpdateFrontdeskProfileDto, FrontdeskProfileDto>({
        method: 'PUT',
        url: '/api/app/frontdesk/profile',
        body: input,
      })
      .pipe(tap(res => this.profile.set(res)));
  }

  uploadAvatar(file: File): Observable<UploadAvatarResultDto> {
    const formData = new FormData();
    formData.append('file', file, file.name);
    return this.http
      .post<UploadAvatarResultDto>(`${this.apiBase}/api/app/frontdesk/profile/avatar`, formData, {
        withCredentials: true,
      })
      .pipe(
        tap(res => {
          this.profile.update(curr => (curr ? { ...curr, avatarUrl: res.avatarUrl } : curr));
        })
      );
  }

  deleteAvatar(): Observable<void> {
    return this.rest
      .request<void, void>({
        method: 'DELETE',
        url: '/api/app/frontdesk/profile/avatar',
      })
      .pipe(
        tap(() => {
          this.profile.update(curr => (curr ? { ...curr, avatarUrl: null } : curr));
        })
      );
  }

  changePassword(input: CustomerChangePasswordDto): Observable<ChangePasswordResultDto> {
    return this.rest
      .request<CustomerChangePasswordDto, ChangePasswordResultDto>({
        method: 'POST',
        url: '/api/app/frontdesk/profile/security/change-password',
        body: input,
      })
      .pipe(
        tap(() => {
          const nowIso = new Date().toISOString();
          this.profile.update(curr =>
            curr ? { ...curr, hasPassword: true, lastPasswordChangedAt: nowIso } : curr
          );
        })
      );
  }

  getActiveSessions(): Observable<ActiveSessionDto[]> {
    return this.rest.request<void, ActiveSessionDto[]>({
      method: 'GET',
      url: '/api/app/frontdesk/profile/security/sessions',
    });
  }

  revokeSession(tokenFamilyId: string): Observable<void> {
    return this.rest.request<void, void>({
      method: 'POST',
      url: `/api/app/frontdesk/profile/security/sessions/${tokenFamilyId}/revoke`,
    });
  }

  logoutAllDevices(): Observable<void> {
    return this.rest.request<void, void>({
      method: 'POST',
      url: '/api/app/frontdesk/profile/security/logout-all',
    });
  }
}
