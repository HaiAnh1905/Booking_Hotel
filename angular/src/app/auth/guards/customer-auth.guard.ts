import { inject } from '@angular/core';
import { CanActivateFn, Router, UrlTree } from '@angular/router';
import { AuthService, ConfigStateService, LocalizationService } from '@abp/ng.core';
import { OAuthStorage } from 'angular-oauth2-oidc';
import { Observable, catchError, map, of, switchMap } from 'rxjs';
import { isCustomerOnlyRole } from '../../admin/guards/role-based-redirect.guard';
import { BhToastrService } from '../../shared/components/toastr/bh-toastr.service';
import { CustomAuthService } from '../services/custom-auth.service';

function ensureCustomerSession(
  authService: AuthService,
  configState: ConfigStateService,
): Observable<boolean> {
  if (authService.isAuthenticated) {
    return of(true);
  }

  if (authService instanceof CustomAuthService) {
    return authService.ensureSessionRestored().pipe(
      switchMap(restored => {
        if (!restored) {
          return of(false);
        }
        return configState.refreshAppState().pipe(
          map(() => true),
          catchError(() => of(true)),
        );
      }),
    );
  }

  return of(false);
}

export const customerAuthGuard: CanActivateFn = (_route, state): Observable<boolean | UrlTree> => {
  const authService = inject(AuthService);
  const configState = inject(ConfigStateService);
  const router = inject(Router);

  return ensureCustomerSession(authService, configState).pipe(
    map(isAuth => {
      if (isAuth) {
        return true;
      }

      return router.createUrlTree(['/auth/login'], {
        queryParams: { returnUrl: state.url },
      });
    }),
  );
};

export const customerOnlyBookingGuard: CanActivateFn = (
  _route,
  state,
): Observable<boolean | UrlTree> => {
  const authService = inject(AuthService);
  const router = inject(Router);
  const oAuthStorage = inject(OAuthStorage);
  const configState = inject(ConfigStateService);
  const toastr = inject(BhToastrService);
  const localization = inject(LocalizationService);

  return ensureCustomerSession(authService, configState).pipe(
    map(isAuth => {
      if (!isAuth) {
        return router.createUrlTree(['/auth/login'], {
          queryParams: { returnUrl: state.url },
        });
      }

      if (!isCustomerOnlyRole(oAuthStorage, configState)) {
        toastr.warning(
          localization.instant('Guard:CustomerOnlyBookingDenied'),
          localization.instant('Common:AccessDenied'),
        );
        return router.createUrlTree(['/hotels']);
      }

      return true;
    }),
  );
};
