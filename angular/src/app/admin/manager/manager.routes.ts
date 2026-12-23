import { Routes } from '@angular/router';
import { HotelManagerLayoutComponent } from './hotel-manager-layout/hotel-manager-layout.component';
import { hotelManagerGuard } from '../guards/role-guards';
import { firstLoginPasswordChangeGuard } from '../../auth/guards/first-login-password-change.guard';
import { StaffNotificationTargetRole } from '../services/notifications/staff-notification.service';

export const MANAGER_ROUTES: Routes = [
  {
    path: '',
    component: HotelManagerLayoutComponent,
    canActivateChild: [hotelManagerGuard, firstLoginPasswordChangeGuard],
    children: [
      {
        path: '',
        pathMatch: 'full',
        redirectTo: 'dashboard',
      },
      {
        path: 'dashboard',
        loadComponent: () =>
          import('./manager-dashboard/manager-dashboard.component').then(c => c.ManagerDashboardComponent),
      },
      {
        path: 'hotel-profile',
        loadComponent: () =>
          import('./hotel-profile/hotel-profile.component').then(c => c.HotelProfileComponent),
      },
      {
        path: 'rooms',
        loadComponent: () =>
          import('./rooms/room-list/room-list.component').then(c => c.RoomListComponent),
      },
      {
        path: 'room-timeline',
        loadComponent: () =>
          import('../frontdesk/room-timeline/room-timeline.component').then(c => c.RoomTimelineComponent),
        data: { portalMode: 'manager' },
      },
      {
        path: 'rates',
        loadComponent: () =>
          import('./rates/rates-management.component').then(c => c.RatesManagementComponent),
      },
      {
        path: 'promotions',
        loadComponent: () =>
          import('./promotions/promotion-list.component').then(c => c.PromotionListComponent),
      },
      {
        path: 'services',
        loadComponent: () =>
          import('./services/manager-extra-services.component').then(c => c.ManagerExtraServicesComponent),
      },
      {
        path: 'bookings',
        loadComponent: () =>
          import('./bookings/booking-list/booking-list.component').then(c => c.BookingListComponent),
      },
      {
        path: 'guests',
        loadComponent: () =>
          import('./guests/guest-list/guest-list.component').then(c => c.GuestListComponent),
      },
      {
        path: 'reports',
        loadComponent: () =>
          import('./reports/manager-reports.component').then(c => c.ManagerReportsComponent),
      },
      {
        path: 'feedback',
        loadComponent: () =>
          import('./feedback/review-list/review-list.component').then(c => c.ReviewListComponent),
      },
      {
        path: 'complaints',
        loadComponent: () =>
          import('./feedback/complaint-list/complaint-list.component').then(c => c.ComplaintListComponent),
      },
      {
        path: 'approvals',
        loadComponent: () =>
          import('./manager-approvals/manager-approvals.component').then(c => c.ManagerApprovalsComponent),
      },
      {
        path: 'notifications',
        loadComponent: () =>
          import('../../shared/components/role-notifications/bh-role-notification-list.component').then(
            c => c.BhRoleNotificationListComponent
          ),
        data: { targetRole: StaffNotificationTargetRole.HotelManager, themeVariant: 'management' },
      },
      {
        path: 'profile',
        loadComponent: () =>
          import('./profile/manager-profile.component').then(c => c.ManagerProfileComponent),
      },
      // Hỗ trợ alias tương thích
      { path: 'manager/dashboard', redirectTo: 'dashboard', pathMatch: 'full' },
      { path: 'manager/hotel-profile', redirectTo: 'hotel-profile', pathMatch: 'full' },
      { path: 'manager/rooms', redirectTo: 'rooms', pathMatch: 'full' },
      { path: 'manager/room-timeline', redirectTo: 'room-timeline', pathMatch: 'full' },
      { path: 'manager/rates', redirectTo: 'rates', pathMatch: 'full' },
      { path: 'manager/promotions', redirectTo: 'promotions', pathMatch: 'full' },
      { path: 'manager/services', redirectTo: 'services', pathMatch: 'full' },
      { path: 'manager/bookings', redirectTo: 'bookings', pathMatch: 'full' },
      { path: 'manager/guests', redirectTo: 'guests', pathMatch: 'full' },
      { path: 'manager/reports', redirectTo: 'reports', pathMatch: 'full' },
      { path: 'manager/feedback', redirectTo: 'feedback', pathMatch: 'full' },
      { path: 'manager/complaints', redirectTo: 'complaints', pathMatch: 'full' },
      { path: 'manager/approvals', redirectTo: 'approvals', pathMatch: 'full' },
      { path: 'manager/profile', redirectTo: 'profile', pathMatch: 'full' },
    ],
  },
];
