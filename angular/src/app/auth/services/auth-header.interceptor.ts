import { Injectable, inject } from '@angular/core';
import {
  HttpErrorResponse,
  HttpEvent,
  HttpHandler,
  HttpInterceptor,
  HttpRequest,
} from '@angular/common/http';
import { Router } from '@angular/router';
import {
  BehaviorSubject,
  Observable,
  catchError,
  filter,
  finalize,
  switchMap,
  take,
  throwError,
} from 'rxjs';
import { CustomAuthService, parseJwtPayload } from './custom-auth.service';

const RETRY_HEADER = 'X-Bh-Token-Retried';
const AUTH_COOKIE_PATH_SEGMENT = '/api/app/auth/';

@Injectable({
  providedIn: 'root',
})
export class AuthHeaderInterceptor implements HttpInterceptor {
  private readonly customAuth = inject(CustomAuthService);
  private readonly router = inject(Router);

  private isRefreshing = false;
  private readonly refreshTokenSubject = new BehaviorSubject<string | null>(null);

  intercept(req: HttpRequest<unknown>, next: HttpHandler): Observable<HttpEvent<unknown>> {
    const isAuthEndpoint = this.isAuthEndpoint(req.url);
    let clonedReq = req;

    // Bật withCredentials cho mọi endpoint /api/app/auth/* để gửi/nhận HttpOnly Refresh Cookie
    if (isAuthEndpoint && !clonedReq.withCredentials) {
      clonedReq = clonedReq.clone({ withCredentials: true });
    }

    const token = this.customAuth.getAccessToken();
    if (token) {
      clonedReq = this.attachAuthHeaders(clonedReq, token);
    }

    return next.handle(clonedReq).pipe(
      catchError((error: unknown) => {
        if (
          error instanceof HttpErrorResponse &&
          error.status === 401 &&
          !isAuthEndpoint &&
          !req.headers.has(RETRY_HEADER)
        ) {
          return this.handle401Unauthorized(clonedReq, next);
        }

        return throwError(() => error);
      })
    );
  }

  private handle401Unauthorized(
    req: HttpRequest<unknown>,
    next: HttpHandler
  ): Observable<HttpEvent<unknown>> {
    if (!this.isRefreshing) {
      this.isRefreshing = true;
      this.refreshTokenSubject.next(null);

      return this.customAuth.trySilentRefresh().pipe(
        switchMap(newToken => {
          if (newToken) {
            this.refreshTokenSubject.next(newToken);
            return next.handle(this.buildRetriedRequest(req, newToken));
          }

          this.refreshTokenSubject.next('');
          this.handleRefreshFailure();
          return throwError(
            () =>
              new HttpErrorResponse({
                status: 401,
                statusText: 'Unauthorized',
                url: req.url,
              })
          );
        }),
        catchError(err => {
          this.refreshTokenSubject.next('');
          this.handleRefreshFailure();
          return throwError(() => err);
        }),
        finalize(() => {
          this.isRefreshing = false;
        })
      );
    }

    // Xếp hàng các request 401 song song chờ duy nhất 1 lời gọi /refresh hoàn tất
    return this.refreshTokenSubject.pipe(
      filter(token => token !== null),
      take(1),
      switchMap(token => {
        if (token) {
          return next.handle(this.buildRetriedRequest(req, token));
        }

        return throwError(
          () =>
            new HttpErrorResponse({
              status: 401,
              statusText: 'Unauthorized',
              url: req.url,
            })
        );
      })
    );
  }

  private attachAuthHeaders(req: HttpRequest<unknown>, token: string): HttpRequest<unknown> {
    const headers: Record<string, string> = {};

    if (!req.headers.has('Authorization')) {
      headers['Authorization'] = `Bearer ${token}`;
    }

    if (!req.headers.has('__tenant')) {
      const payload = parseJwtPayload(token);
      let tenantId =
        payload?.['tenantid'] ||
        payload?.['http://schemas.xmlsoap.org/ws/2005/05/identity/claims/tenantid'] ||
        payload?.['TenantId'];
      if (Array.isArray(tenantId)) {
        tenantId = tenantId[0];
      }
      if (tenantId) {
        headers['__tenant'] = String(tenantId);
      }
    }

    return Object.keys(headers).length > 0 ? req.clone({ setHeaders: headers }) : req;
  }

  private buildRetriedRequest(req: HttpRequest<unknown>, newToken: string): HttpRequest<unknown> {
    const headers: Record<string, string> = {
      Authorization: `Bearer ${newToken}`,
      [RETRY_HEADER]: '1',
    };

    const payload = parseJwtPayload(newToken);
    let tenantId =
      payload?.['tenantid'] ||
      payload?.['http://schemas.xmlsoap.org/ws/2005/05/identity/claims/tenantid'] ||
      payload?.['TenantId'];
    if (Array.isArray(tenantId)) {
      tenantId = tenantId[0];
    }
    if (tenantId) {
      headers['__tenant'] = String(tenantId);
    }

    return req.clone({ setHeaders: headers });
  }

  private isAuthEndpoint(url: string): boolean {
    return url.toLowerCase().includes(AUTH_COOKIE_PATH_SEGMENT);
  }

  private handleRefreshFailure(): void {
    this.customAuth.clearMemorySession();
    const currentUrl = this.router.url || '';
    const isProtectedRoute =
      currentUrl.startsWith('/frontdesk') ||
      currentUrl.startsWith('/manager') ||
      currentUrl.startsWith('/tenant') ||
      currentUrl.startsWith('/admin') ||
      currentUrl.startsWith('/my-bookings') ||
      currentUrl.startsWith('/notifications') ||
      currentUrl.startsWith('/profile');

    if (isProtectedRoute) {
      this.customAuth.navigateToLogin({ returnUrl: currentUrl });
    }
  }
}
