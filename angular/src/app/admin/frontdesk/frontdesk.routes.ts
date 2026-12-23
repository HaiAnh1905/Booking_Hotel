import { Routes } from '@angular/router';
import { ReceptionistLayoutComponent } from './receptionist-layout/receptionist-layout.component';
import { receptionistGuard } from '../guards/role-guards';
import { firstLoginPasswordChangeGuard } from '../../auth/guards/first-login-password-change.guard';
import { StaffNotificationTargetRole } from '../services/notifications/staff-notification.service';

export const FRONTDESK_ROUTES: Routes = [
  {
    path: '',
    component: ReceptionistLayoutComponent,
    canActivateChild: [receptionistGuard, firstLoginPasswordChangeGuard],
    children: [
      {
        path: '',
        pathMatch: 'full',
        redirectTo: 'dashboard',
      },
      {
        path: 'dashboard',
        loadComponent: () =>
          import('./dashboard/frontdesk-dashboard.component').then(c => c.FrontdeskDashboardComponent),
      },
      {
        path: 'room-rack',
        loadComponent: () =>
          import('./room-rack/room-rack.component').then(c => c.RoomRackComponent),
      },
      {
        path: 'room-timeline',
        loadComponent: () =>
          import('./room-timeline/room-timeline.component').then(c => c.RoomTimelineComponent),
        data: { portalMode: 'frontdesk' },
      },
      {
        path: 'reservations',
        loadComponent: () =>
          import('./reservations/frontdesk-reservations.component').then(c => c.FrontdeskReservationsComponent),
      },
      {
        path: 'guests',
        loadComponent: () =>
          import('./guests/frontdesk-guests.component').then(c => c.FrontdeskGuestsComponent),
      },
      {
        path: 'check-in-out',
        loadComponent: () =>
          import('./check-in-out/frontdesk-check-in-out.component').then(c => c.FrontdeskCheckInOutComponent),
      },
      // Alias tương thích cho các đường dẫn Check-in / Check-out
      {
        path: 'check-in',
        loadComponent: () =>
          import('./check-in-out/frontdesk-check-in-out.component').then(c => c.FrontdeskCheckInOutComponent),
        data: { initialTab: 'checkin' },
      },
      {
        path: 'check-out',
        loadComponent: () =>
          import('./check-in-out/frontdesk-check-in-out.component').then(c => c.FrontdeskCheckInOutComponent),
        data: { initialTab: 'checkout' },
      },
      {
        path: 'folios',
        loadComponent: () =>
          import('./folios/frontdesk-folios.component').then(c => c.FrontdeskFoliosComponent),
      },
      {
        path: 'notifications',
        loadComponent: () =>
          import('../../shared/components/role-notifications/bh-role-notification-list.component').then(
            c => c.BhRoleNotificationListComponent
          ),
        data: { targetRole: StaffNotificationTargetRole.Receptionist, themeVariant: 'frontdesk' },
      },
      {
        path: 'profile',
        loadComponent: () =>
          import('./profile/frontdesk-profile.component').then(c => c.FrontdeskProfileComponent),
      },
      { path: 'frontdesk/folios', redirectTo: 'folios', pathMatch: 'full' },
      { path: 'frontdesk/dashboard', redirectTo: 'dashboard', pathMatch: 'full' },
      { path: 'frontdesk/room-rack', redirectTo: 'room-rack', pathMatch: 'full' },
      { path: 'frontdesk/room-timeline', redirectTo: 'room-timeline', pathMatch: 'full' },
      { path: 'frontdesk/reservations', redirectTo: 'reservations', pathMatch: 'full' },
      { path: 'frontdesk/guests', redirectTo: 'guests', pathMatch: 'full' },
      { path: 'frontdesk/check-in-out', redirectTo: 'check-in-out', pathMatch: 'full' },
      { path: 'frontdesk/check-in', redirectTo: 'check-in', pathMatch: 'full' },
      { path: 'frontdesk/check-out', redirectTo: 'check-out', pathMatch: 'full' },
      { path: 'frontdesk/profile', redirectTo: 'profile', pathMatch: 'full' },
    ],
  },
];
