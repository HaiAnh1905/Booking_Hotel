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

export interface ManagerAssignedHotelDto {
  hotelId: string;
  name: string;
  code: string;
  city?: string | null;
  address?: string | null;
  isActive: boolean;
  isPrimary: boolean;
}

export interface ManagerProfileStatsDto {
  assignedHotelsCount: number;
  reviewedApprovalsCount: number;
  handledClosuresCount: number;
}

export interface ManagerProfileDto {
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
  assignedHotels: ManagerAssignedHotelDto[];
  lastProfileUpdatedAt?: string | null;
  lastPasswordChangedAt?: string | null;
  stats: ManagerProfileStatsDto;
}

export interface UpdateManagerProfileDto {
  firstName: string;
  lastName?: string | null;
  phoneNumber?: string | null;
  dateOfBirth?: string | null;
  gender?: string | null;
  address?: string | null;
}

@Injectable({ providedIn: 'root' })
export class ManagerProfileService {
  private readonly rest = inject(RestService);
  private readonly http = inject(HttpClient);
  private readonly apiBase = (environment.apis?.default?.url || '').replace(/\/$/, '');

  readonly profile = signal<ManagerProfileDto | null>(null);

  resolveAvatarUrl(avatarUrl?: string | null): string | null {
    if (!avatarUrl) return null;
    if (/^https?:\/\//i.test(avatarUrl)) return avatarUrl;
    return `${this.apiBase}${avatarUrl.startsWith('/') ? '' : '/'}${avatarUrl}`;
  }

  clear(): void {
    this.profile.set(null);
  }

  getProfile(skipHandleError = false): Observable<ManagerProfileDto> {
    return this.rest
      .request<void, ManagerProfileDto>(
        {
          method: 'GET',
          url: '/api/app/manager/profile',
        },
        { skipHandleError }
      )
      .pipe(tap(res => this.profile.set(res)));
  }

  updateProfile(input: UpdateManagerProfileDto): Observable<ManagerProfileDto> {
    return this.rest
      .request<UpdateManagerProfileDto, ManagerProfileDto>({
        method: 'PUT',
        url: '/api/app/manager/profile',
        body: input,
      })
      .pipe(tap(res => this.profile.set(res)));
  }

  uploadAvatar(file: File): Observable<UploadAvatarResultDto> {
    const formData = new FormData();
    formData.append('file', file, file.name);
    return this.http
      .post<UploadAvatarResultDto>(`${this.apiBase}/api/app/manager/profile/avatar`, formData, {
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
        url: '/api/app/manager/profile/avatar',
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
        url: '/api/app/manager/profile/security/change-password',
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
      url: '/api/app/manager/profile/security/sessions',
    });
  }

  revokeSession(tokenFamilyId: string): Observable<void> {
    return this.rest.request<void, void>({
      method: 'POST',
      url: `/api/app/manager/profile/security/sessions/${tokenFamilyId}/revoke`,
    });
  }

  logoutAllDevices(): Observable<void> {
    return this.rest.request<void, void>({
      method: 'POST',
      url: '/api/app/manager/profile/security/logout-all',
    });
  }
}
