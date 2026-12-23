import { Injectable, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { RestService } from '@abp/ng.core';
import { Observable, tap } from 'rxjs';
import { environment } from '../../../environments/environment';

export interface CustomerProfileStatsDto {
  totalBookings: number;
  completedBookings: number;
  activeBookings: number;
  totalStayedNights: number;
}

export interface CustomerProfileDto {
  customerId: string;
  avatarUrl?: string | null;
  firstName: string;
  lastName: string;
  fullName: string;
  email: string;
  emailConfirmed: boolean;
  phoneNumber?: string | null;
  phoneNumberConfirmed: boolean;
  dateOfBirth?: string | null;
  gender?: string | null;
  nationality?: string | null;
  address?: string | null;
  creationTime: string;
  isActive: boolean;
  hasPassword: boolean;
  isGoogleLinked: boolean;
  googleEmail?: string | null;
  loginMethods: string[];
  lastProfileUpdatedAt?: string | null;
  nextProfileUpdateAllowedAt?: string | null;
  lastPasswordChangedAt?: string | null;
  nextPasswordChangeAllowedAt?: string | null;
  stats: CustomerProfileStatsDto;
}

export interface UpdateCustomerProfileDto {
  firstName: string;
  lastName?: string | null;
  dateOfBirth?: string | null;
  gender?: string | null;
  nationality?: string | null;
  address?: string | null;
}

export interface UploadAvatarResultDto {
  avatarUrl: string;
}

export interface RequestOtpResultDto {
  expiresInSeconds: number;
  cooldownSeconds: number;
  deliveryChannel: string;
  maskedDestination: string;
}

export interface CustomerChangePasswordDto {
  currentPassword?: string | null;
  newPassword: string;
  confirmPassword: string;
}

export interface ChangePasswordResultDto {
  revokedOtherSessionsCount: number;
}

export interface ActiveSessionDto {
  tokenFamilyId: string;
  deviceName: string;
  userAgent?: string | null;
  ipAddress?: string | null;
  createdAt: string;
  expiresAt: string;
  isCurrentSession: boolean;
}

@Injectable({ providedIn: 'root' })
export class CustomerProfileService {
  private readonly rest = inject(RestService);
  private readonly http = inject(HttpClient);
  private readonly apiBase = (environment.apis?.default?.url || '').replace(/\/$/, '');

  readonly profile = signal<CustomerProfileDto | null>(null);

  resolveAvatarUrl(avatarUrl?: string | null): string | null {
    if (!avatarUrl) return null;
    if (/^https?:\/\//i.test(avatarUrl)) return avatarUrl;
    return `${this.apiBase}${avatarUrl.startsWith('/') ? '' : '/'}${avatarUrl}`;
  }

  clear(): void {
    this.profile.set(null);
  }

  getProfile(skipHandleError = false): Observable<CustomerProfileDto> {
    return this.rest
      .request<void, CustomerProfileDto>(
        {
          method: 'GET',
          url: '/api/app/customer/profile',
        },
        { skipHandleError }
      )
      .pipe(tap(res => this.profile.set(res)));
  }

  updateProfile(input: UpdateCustomerProfileDto): Observable<CustomerProfileDto> {
    return this.rest
      .request<UpdateCustomerProfileDto, CustomerProfileDto>({
        method: 'PUT',
        url: '/api/app/customer/profile',
        body: input,
      })
      .pipe(tap(res => this.profile.set(res)));
  }

  uploadAvatar(file: File): Observable<UploadAvatarResultDto> {
    const formData = new FormData();
    formData.append('file', file);
    return this.http
      .post<UploadAvatarResultDto>(`${this.apiBase}/api/app/customer/profile/avatar`, formData)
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
        url: '/api/app/customer/profile/avatar',
      })
      .pipe(
        tap(() => {
          this.profile.update(curr => (curr ? { ...curr, avatarUrl: null } : curr));
        })
      );
  }

  requestEmailChange(newEmail: string): Observable<RequestOtpResultDto> {
    return this.rest.request<{ newEmail: string }, RequestOtpResultDto>({
      method: 'POST',
      url: '/api/app/customer/profile/email/request-change',
      body: { newEmail },
    });
  }

  confirmEmailChange(newEmail: string, otpCode: string): Observable<CustomerProfileDto> {
    return this.rest
      .request<{ newEmail: string; otpCode: string }, CustomerProfileDto>({
        method: 'POST',
        url: '/api/app/customer/profile/email/confirm-change',
        body: { newEmail, otpCode },
      })
      .pipe(tap(res => this.profile.set(res)));
  }

  requestPhoneChange(newPhoneNumber: string): Observable<RequestOtpResultDto> {
    return this.rest.request<{ newPhoneNumber: string }, RequestOtpResultDto>({
      method: 'POST',
      url: '/api/app/customer/profile/phone/request-change',
      body: { newPhoneNumber },
    });
  }

  confirmPhoneChange(newPhoneNumber: string, otpCode: string): Observable<CustomerProfileDto> {
    return this.rest
      .request<{ newPhoneNumber: string; otpCode: string }, CustomerProfileDto>({
        method: 'POST',
        url: '/api/app/customer/profile/phone/confirm-change',
        body: { newPhoneNumber, otpCode },
      })
      .pipe(tap(res => this.profile.set(res)));
  }

  changePassword(input: CustomerChangePasswordDto): Observable<ChangePasswordResultDto> {
    return this.rest
      .request<CustomerChangePasswordDto, ChangePasswordResultDto>({
        method: 'POST',
        url: '/api/app/customer/profile/security/change-password',
        body: input,
      })
      .pipe(
        tap(() => {
          this.profile.update(curr => {
            if (!curr) return curr;
            const methods = curr.loginMethods.includes('Password')
              ? curr.loginMethods
              : ['Password', ...curr.loginMethods];
            const now = new Date();
            const nextAllowed = new Date(now.getTime() + 30 * 24 * 60 * 60 * 1000);
            return {
              ...curr,
              hasPassword: true,
              loginMethods: methods,
              lastPasswordChangedAt: now.toISOString(),
              nextPasswordChangeAllowedAt: nextAllowed.toISOString(),
            };
          });
        })
      );
  }

  getActiveSessions(): Observable<ActiveSessionDto[]> {
    return this.rest.request<void, ActiveSessionDto[]>({
      method: 'GET',
      url: '/api/app/customer/profile/security/sessions',
    });
  }

  revokeSession(tokenFamilyId: string): Observable<void> {
    return this.rest.request<void, void>({
      method: 'POST',
      url: `/api/app/customer/profile/security/sessions/${tokenFamilyId}/revoke`,
    });
  }

  logoutAllDevices(): Observable<void> {
    return this.rest.request<void, void>({
      method: 'POST',
      url: '/api/app/customer/profile/security/logout-all',
    });
  }

  linkGoogle(idToken: string): Observable<CustomerProfileDto> {
    return this.rest
      .request<{ idToken: string }, CustomerProfileDto>({
        method: 'POST',
        url: '/api/app/customer/profile/security/google/link',
        body: { idToken },
      })
      .pipe(tap(res => this.profile.set(res)));
  }

  unlinkGoogle(): Observable<CustomerProfileDto> {
    return this.rest
      .request<void, CustomerProfileDto>({
        method: 'POST',
        url: '/api/app/customer/profile/security/google/unlink',
      })
      .pipe(tap(res => this.profile.set(res)));
  }
}
