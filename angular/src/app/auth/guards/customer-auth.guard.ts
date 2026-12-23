import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService, ConfigStateService, LocalizationService } from '@abp/ng.core';
import { OAuthStorage } from 'angular-oauth2-oidc';
import { isCustomerOnlyRole } from '../../admin/guards/role-based-redirect.guard';
import { BhToastrService } from '../../shared/components/toastr/bh-toastr.service';

export const customerAuthGuard: CanActivateFn = (_route, state) => {
  const authService = inject(AuthService);
  const router = inject(Router);

  if (authService.isAuthenticated) {
    return true;
  }

  return router.createUrlTree(['/auth/login'], {
    queryParams: { returnUrl: state.url },
  });
};

export const customerOnlyBookingGuard: CanActivateFn = (_route, state) => {
  const authService = inject(AuthService);
  const router = inject(Router);
  const oAuthStorage = inject(OAuthStorage);
  const configState = inject(ConfigStateService);
  const toastr = inject(BhToastrService);
  const localization = inject(LocalizationService);

  if (!authService.isAuthenticated) {
    return router.createUrlTree(['/auth/login'], {
      queryParams: { returnUrl: state.url },
    });
  }

  if (!isCustomerOnlyRole(oAuthStorage, configState)) {
    toastr.warning(
      localization.instant('Guard:CustomerOnlyBookingDenied'),
      localization.instant('Common:AccessDenied')
    );
    return router.createUrlTree(['/hotels']);
  }

  return true;
};
