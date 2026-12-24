import { Injectable, inject } from '@angular/core';
import { HttpBackend, HttpClient } from '@angular/common/http';
import { Params, Router } from '@angular/router';
import { Observable, catchError, finalize, firstValueFrom, map, of, shareReplay, tap } from 'rxjs';
import { AbpOAuthService, clearOAuthStorage } from '@abp/ng.oauth';
import { ConfigStateService, SessionStateService } from '@abp/ng.core';
import { OAuthStorage } from 'angular-oauth2-oidc';
import { environment } from '../../../environments/environment';
import { LoginResultDto } from './auth-proxy.service';

export function parseJwtPayload(token: string): Record<string, unknown> | null {
  try {
    const base64Url = token.split('.')[1];
    if (!base64Url) return null;
    const base64 = base64Url.replace(/-/g, '+').replace(/_/g, '/');
    const jsonPayload = decodeURIComponent(
      atob(base64)
        .split('')
        .map(c => '%' + ('00' + c.charCodeAt(0).toString(16)).slice(-2))
        .join('')
    );
    return JSON.parse(jsonPayload) as Record<string, unknown>;
  } catch {
    return null;
  }
}

@Injectable({
  providedIn: 'root',
})
export class CustomAuthService extends AbpOAuthService {
  private readonly router = inject(Router);
  private readonly httpBackend = inject(HttpBackend);
  private readonly rawHttp = new HttpClient(this.httpBackend);
  private proactiveRefreshTimer: ReturnType<typeof setTimeout> | null = null;
  private inFlightRefresh$?: Observable<string | null>;
  private initialRefreshAttempted = false;

  private get apiBaseUrl(): string {
    return (environment.apis?.default?.url || '').replace(/\/+$/, '');
  }

  private get memoryStorage(): OAuthStorage | null {
    return this.injector.get(OAuthStorage, null);
  }

  /**
   * RM-027: Ghi đè init() — xóa sạch mọi token cũ còn sót trong localStorage,
   * sau đó thực hiện 1 lần silent refresh bằng HttpOnly Refresh Token Cookie
   * để khôi phục Access Token vào RAM khi người dùng nhấn F5.
   */
  override async init(): Promise<void> {
    this.purgeLegacyWebStorage();

    try {
      await firstValueFrom(this.trySilentRefresh());
    } catch {
      // Khách vãng lai hoặc Refresh Token hết hạn: im lặng giữ trạng thái chưa đăng nhập
      this.clearMemorySession();
    } finally {
      this.initialRefreshAttempted = true;
    }

    (this as unknown as { isInitialized: boolean }).isInitialized = true;
    const resolveInit = (this as unknown as { resolveInitialized?: () => void }).resolveInitialized;
    if (resolveInit) {
      resolveInit();
    }
  }

  /**
   * Đảm bảo đã chờ xong phiên silent refresh đầu tiên (ví dụ khi mở tab mới từ link email)
   * trước khi Route Guard quyết định điều hướng sang /auth/login.
   */
  ensureSessionRestored(): Observable<boolean> {
    if (this.isAuthenticated) {
      return of(true);
    }

    if (this.initialRefreshAttempted && !this.inFlightRefresh$) {
      return of(false);
    }

    return this.trySilentRefresh().pipe(
      tap(() => {
        this.initialRefreshAttempted = true;
      }),
      map(token => Boolean(token)),
      catchError(() => {
        this.initialRefreshAttempted = true;
        return of(false);
      })
    );
  }

  setAccessToken(token: string, expiresInSeconds?: number): void {
    const storage = this.memoryStorage;
    if (!storage || !token || token === 'undefined' || token === 'null') {
      return;
    }

    const payload = parseJwtPayload(token);
    const expMs = typeof payload?.['exp'] === 'number'
      ? (payload['exp'] as number) * 1000
      : Date.now() + (expiresInSeconds ?? 900) * 1000;

    storage.setItem('access_token', token);
    storage.setItem('expires_at', expMs.toString());

    // Đảm bảo không bao giờ lưu lại token xuống localStorage
    this.purgeLegacyWebStorage();

    // Chủ động gia hạn Access Token trước khi hết hạn 60 giây để tránh bị gián đoạn phiên
    this.scheduleProactiveRefresh(expMs);
  }

  clearMemorySession(): void {
    this.clearProactiveRefreshTimer();
    const storage = this.memoryStorage;
    if (storage) {
      storage.removeItem('access_token');
      storage.removeItem('expires_at');
    }
    this.purgeLegacyWebStorage();
  }

  /**
   * Gọi trực tiếp POST /api/app/auth/refresh qua HttpBackend (không đi qua AuthHeaderInterceptor)
   * với withCredentials: true để trình duyệt tự đính kèm HttpOnly Refresh Token Cookie.
   * Chia sẻ duy nhất 1 request in-flight để tránh race condition với Refresh Token Rotation.
   */
  trySilentRefresh(): Observable<string | null> {
    if (this.inFlightRefresh$) {
      return this.inFlightRefresh$;
    }

    const url = `${this.apiBaseUrl}/api/app/auth/refresh`;
    this.inFlightRefresh$ = this.rawHttp
      .post<LoginResultDto>(url, {}, { withCredentials: true })
      .pipe(
        map(res => {
          if (res?.isSuccess && res.accessToken) {
            this.setAccessToken(res.accessToken, res.expiresIn);
            return res.accessToken;
          }
          this.clearMemorySession();
          return null;
        }),
        catchError(() => {
          this.clearMemorySession();
          return of(null);
        }),
        finalize(() => {
          this.inFlightRefresh$ = undefined;
        }),
        shareReplay(1)
      );

    return this.inFlightRefresh$;
  }

  override get isAuthenticated(): boolean {
    const token = this.getAccessToken();
    if (!token) {
      return false;
    }

    const storage = this.memoryStorage;
    const expiresAt = storage?.getItem('expires_at');
    if (expiresAt && parseInt(expiresAt, 10) <= Date.now()) {
      return false;
    }

    const payload = parseJwtPayload(token);
    if (typeof payload?.['exp'] === 'number' && (payload['exp'] as number) * 1000 <= Date.now()) {
      return false;
    }

    return true;
  }

  override getAccessToken(): string {
    const storage = this.memoryStorage;
    const token = storage?.getItem('access_token');
    if (token && token !== 'undefined' && token !== 'null') {
      return token;
    }
    return '';
  }

  override getRefreshToken(): string {
    // Refresh Token nằm trong HttpOnly Cookie — JavaScript không bao giờ truy cập được
    return '';
  }

  override getAccessTokenExpiration(): number {
    const storage = this.memoryStorage;
    const expiresAt = storage?.getItem('expires_at');
    if (expiresAt) {
      return parseInt(expiresAt, 10);
    }
    return 0;
  }

  override async refreshToken(): Promise<void> {
    await firstValueFrom(this.trySilentRefresh());
  }

  override navigateToLogin(queryParams?: Params): void {
    const isAuthRoute =
      (typeof window !== 'undefined' && window.location.pathname.startsWith('/auth')) ||
      this.router.url.startsWith('/auth');

    if (isAuthRoute) {
      return;
    }
    this.router.navigate(['/auth/login'], { queryParams });
  }

  /**
   * RM-027: Gọi POST /api/app/auth/logout (withCredentials: true) để thu hồi Refresh Token
   * và xóa HttpOnly Cookie ở Backend, đồng thời dọn sạch bộ nhớ RAM và điều hướng về Trang chủ.
   */
  override logout(queryParams?: Params): Observable<unknown> {
    const url = `${this.apiBaseUrl}/api/app/auth/logout`;
    const revokeAll = Boolean(queryParams?.['revokeAllSessions']);

    return this.rawHttp
      .post<void>(url, { revokeAllSessions: revokeAll }, { withCredentials: true })
      .pipe(
        catchError(() => of(undefined)),
        tap(() => {
          clearOAuthStorage(this.injector);
          this.clearMemorySession();

          if (typeof document !== 'undefined') {
            document.cookie = '__tenant=; expires=Thu, 01 Jan 1970 00:00:00 GMT; path=/';
          }

          const sessionState = this.injector.get(SessionStateService);
          sessionState.setTenant(null);
          const configState = this.injector.get(ConfigStateService);
          configState.refreshAppState().subscribe();
          this.router.navigate(['/']);
        }),
        map(() => true)
      );
  }

  private scheduleProactiveRefresh(expMs: number): void {
    this.clearProactiveRefreshTimer();

    const remainingMs = expMs - Date.now();
    // Chỉ lên lịch khi token còn hơn 90 giây để tránh vòng lặp chặt
    if (remainingMs <= 90_000) {
      return;
    }

    const delayMs = Math.max(10_000, remainingMs - 60_000);
    this.proactiveRefreshTimer = setTimeout(() => {
      this.proactiveRefreshTimer = null;
      if (!this.getAccessToken()) {
        return;
      }
      this.trySilentRefresh().subscribe();
    }, delayMs);
  }

  private clearProactiveRefreshTimer(): void {
    if (this.proactiveRefreshTimer !== null) {
      clearTimeout(this.proactiveRefreshTimer);
      this.proactiveRefreshTimer = null;
    }
  }

  private purgeLegacyWebStorage(): void {
    if (typeof localStorage !== 'undefined') {
      localStorage.removeItem('access_token');
      localStorage.removeItem('expires_at');
      localStorage.removeItem('refresh_token');
    }
    if (typeof sessionStorage !== 'undefined') {
      sessionStorage.removeItem('access_token');
      sessionStorage.removeItem('expires_at');
      sessionStorage.removeItem('refresh_token');
    }
  }
}
