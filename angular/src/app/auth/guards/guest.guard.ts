import { inject } from '@angular/core';
import { CanActivateFn, Router, UrlTree } from '@angular/router';
import { AuthService, ConfigStateService } from '@abp/ng.core';
import { OAuthStorage } from 'angular-oauth2-oidc';
import { getDefaultUrlForRoles, getUserRoles } from '../../admin/guards/role-based-redirect.guard';

/**
 * GuestGuard (Unauthenticated Guard):
 * Ngăn chặn người dùng đã đăng nhập truy cập vào trang đăng nhập hoặc các luồng auth của khách.
 * Nếu phát hiện phiên làm việc hợp lệ (token trong OAuthStorage hoặc AuthService.isAuthenticated),
 * Guard sẽ điều hướng người dùng về Trang chính tương ứng với vai trò của họ.
 */
export const guestGuard: CanActivateFn = (): boolean | UrlTree => {
  const authService = inject(AuthService);
  const oAuthStorage = inject(OAuthStorage);
  const configState = inject(ConfigStateService);
  const router = inject(Router);

  // Chỉ chặn khi phiên đăng nhập thực sự còn hiệu lực (không chặn nếu token trong localStorage đã hết hạn)
  if (authService.isAuthenticated) {
    const roles = getUserRoles(oAuthStorage, configState);
    const targetUrl = getDefaultUrlForRoles(roles);
    return router.parseUrl(targetUrl);
  }

  // Dọn dẹp token hết hạn còn sót để tránh làm nhiễu các guard/interceptor khác
  const staleToken =
    oAuthStorage.getItem('access_token') ||
    (typeof localStorage !== 'undefined' ? localStorage.getItem('access_token') : null);
  if (staleToken) {
    oAuthStorage.removeItem('access_token');
    oAuthStorage.removeItem('expires_at');
    if (typeof localStorage !== 'undefined') {
      localStorage.removeItem('access_token');
      localStorage.removeItem('expires_at');
    }
  }

  return true;
};

