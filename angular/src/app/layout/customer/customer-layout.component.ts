import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, HostListener, OnInit, ViewChild, inject, signal } from '@angular/core';
import { CommonModule, Location } from '@angular/common';
import { NavigationEnd, Router, RouterModule } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { AuthService, ConfigStateService, LocalizationPipe, RestService } from '@abp/ng.core';
import { OAuthStorage } from 'angular-oauth2-oidc';
import { of } from 'rxjs';
import { catchError, filter } from 'rxjs/operators';
import { getDefaultUrlForRoles, getUserRoles, isCustomerOnlyRole } from '../../admin/guards/role-based-redirect.guard';
import { BhLanguageSwitcherComponent } from '../../shared/components/language-switcher/bh-language-switcher.component';
import { CustomerNotificationsBellComponent } from '../../public/components/customer-notifications-bell/customer-notifications-bell.component';
import { FrontdeskStayAlertsBellComponent } from '../../admin/frontdesk/components/frontdesk-stay-alerts-bell/frontdesk-stay-alerts-bell.component';
import { BhRoleNotificationBellComponent } from '../../shared/components/role-notifications/bh-role-notification-bell.component';
import { StaffNotificationTargetRole } from '../../admin/services/notifications/staff-notification.service';
import { PropertyContextService } from '../../admin/services/property-context.service';
import { CustomerProfileService } from '../../public/services/customer-profile.service';
import { CustomerBreadcrumbService } from '../../public/services/customer-breadcrumb.service';
import { CustomerWishlistService } from '../../public/services/customer-wishlist.service';

@Component({
  selector: 'bh-customer-layout',
  standalone: true,
  imports: [
    CommonModule,
    RouterModule,
    LocalizationPipe,
    BhLanguageSwitcherComponent,
    CustomerNotificationsBellComponent,
    FrontdeskStayAlertsBellComponent,
    BhRoleNotificationBellComponent,
  ],
  templateUrl: './customer-layout.component.html',
  styleUrls: ['./customer-layout.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CustomerLayoutComponent implements OnInit {
  private authService = inject(AuthService);
  private oAuthStorage = inject(OAuthStorage);
  private configState = inject(ConfigStateService);
  private rest = inject(RestService);
  private router = inject(Router);
  private location = inject(Location);
  private propertyContext = inject(PropertyContextService);
  private customerProfileService = inject(CustomerProfileService);
  private breadcrumbService = inject(CustomerBreadcrumbService);
  readonly wishlist = inject(CustomerWishlistService);
  private destroyRef = inject(DestroyRef);

  @ViewChild('userMenuContainer') userMenuContainer?: ElementRef<HTMLElement>;
  @ViewChild('headerContainer') headerContainer?: ElementRef<HTMLElement>;

  currentYear = new Date().getFullYear();
  readonly StaffNotificationTargetRole = StaffNotificationTargetRole;
  isMobileMenuOpen = signal<boolean>(false);
  isUserMenuOpen = signal<boolean>(false);
  isLangMenuOpen = signal<boolean>(false);
  isNotifMenuOpen = signal<boolean>(false);
  receptionistHotelId = signal<string | null>(null);
  breadcrumbs = signal<Array<{ labelKey: string; route?: string; isHome?: boolean; useDynamicTitle?: boolean }>>([]);
  readonly dynamicBreadcrumbTitle = this.breadcrumbService.dynamicTitle;

  ngOnInit(): void {
    this.wishlist.ensureLoaded();
    this.updateBreadcrumbs(this.router.url);
    this.router.events
      .pipe(
        filter((e): e is NavigationEnd => e instanceof NavigationEnd),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe(e => {
        this.updateBreadcrumbs(e.urlAfterRedirects || e.url);
        this.isMobileMenuOpen.set(false);
        this.isUserMenuOpen.set(false);
      });

    if (this.isAuthenticated) {
      this.customerProfileService
        .getProfile(true)
        .pipe(
          catchError(() => of(null)),
          takeUntilDestroyed(this.destroyRef)
        )
        .subscribe();
    }
    if (this.isReceptionist) {
      this.resolveReceptionistHotelId();
    }
  }

  @HostListener('document:click', ['$event'])
  onDocumentClick(event: MouseEvent): void {
    const target = event.target as Node | null;
    if (!target) {
      return;
    }

    if (this.isUserMenuOpen() && !this.userMenuContainer?.nativeElement.contains(target)) {
      this.isUserMenuOpen.set(false);
    }

    if (this.isMobileMenuOpen() && !this.headerContainer?.nativeElement.contains(target)) {
      this.isMobileMenuOpen.set(false);
    }
  }

  @HostListener('document:keydown.escape')
  onEscapeKey(): void {
    if (this.isUserMenuOpen()) {
      this.isUserMenuOpen.set(false);
    }
    if (this.isMobileMenuOpen()) {
      this.isMobileMenuOpen.set(false);
    }
  }

  get isAuthenticated(): boolean {
    return this.authService.isAuthenticated;
  }

  get currentUser(): any {
    return this.configState.getOne('currentUser');
  }

  get userDisplayName(): string {
    const prof = this.customerProfileService.profile();
    if (prof?.fullName) return prof.fullName;
    const user = this.currentUser;
    return user?.name || user?.userName || user?.email || '';
  }

  get userEmail(): string {
    return this.customerProfileService.profile()?.email || this.currentUser?.email || '';
  }

  get userAvatarUrl(): string | null {
    return this.customerProfileService.resolveAvatarUrl(
      this.customerProfileService.profile()?.avatarUrl
    );
  }

  get userRoles(): string[] {
    if (!this.isAuthenticated) return [];
    return getUserRoles(this.oAuthStorage, this.configState);
  }

  /**
   * Chỉ cho phép truy cập mục Quản trị khi người dùng đăng nhập và có vai trò quản lý (không phải Customer thuần túy)
   */
  get hasManagementRole(): boolean {
    if (!this.isAuthenticated) return false;
    const roles = this.userRoles;
    return roles.some(r =>
      ['SystemAdmin', 'admin', 'TenantAdmin', 'HotelManager', 'Receptionist'].includes(r)
    );
  }

  /**
   * Tài khoản khách hàng thuần (không mang vai trò nhân sự/quản trị) -> hiển thị Chuông Thông báo Khách hàng (RM-022)
   */
  get isCustomerRoleOnly(): boolean {
    return this.isAuthenticated && isCustomerOnlyRole(this.oAuthStorage, this.configState);
  }

  /**
   * Tài khoản Lễ tân -> ẩn chuông khách hàng, hiển thị Chuông Cảnh báo Lưu trú Quầy Lễ tân (RM-020)
   */
  get isReceptionist(): boolean {
    if (!this.isAuthenticated) return false;
    return this.userRoles.includes('Receptionist');
  }

  /**
   * Phân luồng chính xác về Dashboard phù hợp với vai trò của nhân sự
   */
  get managementPortalUrl(): string {
    return getDefaultUrlForRoles(this.userRoles);
  }

  toggleMobileMenu() {
    const next = !this.isMobileMenuOpen();
    this.isMobileMenuOpen.set(next);
    if (next) {
      this.isUserMenuOpen.set(false);
    }
  }

  toggleUserMenu() {
    const next = !this.isUserMenuOpen();
    this.isUserMenuOpen.set(next);
    if (next) {
      this.isMobileMenuOpen.set(false);
    }
  }

  onLangMenuOpenChange(open: boolean) {
    this.isLangMenuOpen.set(open);
    if (open) {
      this.isUserMenuOpen.set(false);
      this.isMobileMenuOpen.set(false);
    }
  }

  onNotifMenuOpenChange(open: boolean) {
    this.isNotifMenuOpen.set(open);
    if (open) {
      this.isUserMenuOpen.set(false);
      this.isMobileMenuOpen.set(false);
    }
  }

  private resolveReceptionistHotelId(): void {
    const activeFromContext = this.propertyContext.currentHotelId();
    if (activeFromContext) {
      this.receptionistHotelId.set(activeFromContext);
      return;
    }

    const userId = this.currentUser?.id;
    if (!userId) {
      return;
    }

    this.rest
      .request<void, string[]>(
        {
          method: 'GET',
          url: `/api/app/user-hotel-assignment/assigned-hotel-ids/${userId}`,
        },
        { skipHandleError: true }
      )
      .pipe(
        catchError(() => of([] as string[])),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe(hotelIds => {
        if (hotelIds && hotelIds.length > 0) {
          this.receptionistHotelId.set(hotelIds[0]);
          this.propertyContext.setActiveHotel(hotelIds[0]);
        }
      });
  }

  private updateBreadcrumbs(rawUrl: string): void {
    const path = (rawUrl || '/').split('?')[0].split('#')[0].replace(/\/+$/, '') || '/';
    if (!path.startsWith('/hotels/')) {
      this.breadcrumbService.clear();
    }
    if (path === '/') {
      this.breadcrumbs.set([]);
      return;
    }

    const home = { labelKey: '::Menu:Home', route: '/', isHome: true };

    if (path === '/hotels') {
      this.breadcrumbs.set([home, { labelKey: '::Menu:Hotels' }]);
      return;
    }
    if (path.startsWith('/hotels/')) {
      this.breadcrumbs.set([
        home,
        { labelKey: '::Menu:Hotels', route: '/hotels' },
        { labelKey: 'Breadcrumb:HotelDetail', useDynamicTitle: true },
      ]);
      return;
    }
    if (path === '/booking') {
      this.breadcrumbs.set([
        home,
        { labelKey: '::Menu:Hotels', route: '/hotels' },
        { labelKey: 'Breadcrumb:BookingCheckout' },
      ]);
      return;
    }
    if (path.startsWith('/booking/confirmation')) {
      this.breadcrumbs.set([
        home,
        { labelKey: '::Menu:MyBookings', route: '/my-bookings' },
        { labelKey: 'Breadcrumb:BookingConfirmation' },
      ]);
      return;
    }
    if (path.startsWith('/booking/payment/return')) {
      this.breadcrumbs.set([
        home,
        { labelKey: '::Menu:MyBookings', route: '/my-bookings' },
        { labelKey: 'Breadcrumb:PaymentResult' },
      ]);
      return;
    }
    if (path.startsWith('/booking/payment')) {
      this.breadcrumbs.set([
        home,
        { labelKey: '::Menu:MyBookings', route: '/my-bookings' },
        { labelKey: 'Breadcrumb:OnlinePayment' },
      ]);
      return;
    }
    if (path.startsWith('/my-bookings')) {
      this.breadcrumbs.set([home, { labelKey: '::Menu:MyBookings' }]);
      return;
    }
    if (path.startsWith('/notifications')) {
      this.breadcrumbs.set([home, { labelKey: '::Menu:Notifications' }]);
      return;
    }
    if (path.startsWith('/profile')) {
      this.breadcrumbs.set([home, { labelKey: 'Profile:MenuLink' }]);
      return;
    }
    if (path.startsWith('/wishlist')) {
      this.breadcrumbs.set([home, { labelKey: '::Menu:Wishlist' }]);
      return;
    }
    if (path.startsWith('/deals')) {
      this.breadcrumbs.set([home, { labelKey: '::Customer:NavDeals' }]);
      return;
    }

    this.breadcrumbs.set([]);
  }

  goBack(): void {
    if (typeof window !== 'undefined' && window.history.length > 1) {
      this.location.back();
      return;
    }
    const items = this.breadcrumbs();
    const parent = items.length >= 2 ? items[items.length - 2] : null;
    void this.router.navigateByUrl(parent?.route || '/');
  }

  login() {
    this.authService.navigateToLogin();
  }

  logout() {
    this.propertyContext.clear();
    this.customerProfileService.clear();
    this.wishlist.clearInMemoryOnLogout();
    this.isUserMenuOpen.set(false);
    this.authService.logout().subscribe();
  }
}
