import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Router } from '@angular/router';
import { ConfigStateService } from '@abp/ng.core';
import { firstValueFrom } from 'rxjs';
import { environment } from '../../../../environments/environment';
import { CustomAuthService } from '../../../auth/services/custom-auth.service';
import { HotelItemDto, PropertyContextService } from '../../../admin/services/property-context.service';
import { BhToastrService } from '../../components/toastr/bh-toastr.service';
import { RealtimeConnectionService } from './realtime-connection.service';
import { RealtimeEventMessage, RealtimeEventType } from './realtime.models';

@Injectable({
  providedIn: 'root',
})
export class RealtimeSessionHandlerService {
  private readonly realtime = inject(RealtimeConnectionService);
  private readonly authService = inject(CustomAuthService);
  private readonly configState = inject(ConfigStateService);
  private readonly propertyContext = inject(PropertyContextService);
  private readonly toastr = inject(BhToastrService);
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);

  private initialized = false;
  private handlingLockout = false;

  initialize(): void {
    if (this.initialized) {
      return;
    }
    this.initialized = true;

    this.realtime.initialize();

    // Q1: Only show lightweight toasts for connection lost/restored and critical security events
    this.realtime.connectionLost$.subscribe(() => {
      this.toastr.warning('Realtime:Toast:ConnectionLost');
    });

    this.realtime.reconnected$.subscribe(() => {
      this.toastr.success('Realtime:Toast:ConnectionRestored');
    });

    this.realtime
      .onEventTypes$([
        RealtimeEventType.StaffAccountLockChanged,
        RealtimeEventType.StaffRolesOrHotelsChanged,
      ])
      .subscribe(event => {
        void this.handleStaffSecurityEvent(event);
      });
  }

  async handleStaffSecurityEvent(event: RealtimeEventMessage): Promise<void> {
    const currentUser = this.configState.getOne('currentUser') as { id?: string } | undefined;
    const currentUserId = currentUser?.id;
    if (!currentUserId || !event.entityId) {
      return;
    }

    if (currentUserId.toLowerCase() !== event.entityId.toLowerCase()) {
      return;
    }

    if (event.eventType === RealtimeEventType.StaffAccountLockChanged) {
      const isLocked = (event.metadata?.['isLocked'] || '').toLowerCase() === 'true';
      if (isLocked && !this.handlingLockout) {
        this.handlingLockout = true;
        this.toastr.error('Realtime:Toast:AccountLocked', 'Toastr:Error', 6000);
        await this.realtime.stop();
        this.authService.logout().subscribe({
          next: () => {
            this.handlingLockout = false;
            void this.router.navigate(['/auth/login']);
          },
          error: () => {
            this.handlingLockout = false;
            void this.router.navigate(['/auth/login']);
          },
        });
      }
      return;
    }

    // Q2: StaffRolesOrHotelsChanged — refresh token/permissions & assigned hotels silently in background
    if (event.eventType === RealtimeEventType.StaffRolesOrHotelsChanged) {
      try {
        await firstValueFrom(this.authService.trySilentRefresh());
        await firstValueFrom(this.configState.refreshAppState());

        const apiBaseUrl = (environment.apis?.default?.url || '').replace(/\/+$/, '');
        const previousHotelId = this.propertyContext.currentHotelId();
        const hotels = await firstValueFrom(
          this.http.get<HotelItemDto[]>(`${apiBaseUrl}/api/app/hotel/lookup`)
        );

        const stillHasPrevious =
          !previousHotelId ||
          (hotels || []).some(h => h.id.toLowerCase() === previousHotelId.toLowerCase());

        this.propertyContext.setAssignedHotels(hotels || []);

        if (!stillHasPrevious) {
          if (hotels && hotels.length > 0) {
            this.toastr.warning('Realtime:Toast:HotelAccessRevoked', 'Toastr:Warning', 5500);
          } else {
            this.toastr.error('Realtime:Toast:AccountLocked', 'Toastr:Error', 5500);
            await this.realtime.stop();
            this.authService.logout().subscribe(() => {
              void this.router.navigate(['/auth/login']);
            });
          }
        } else {
          this.toastr.info('Realtime:Toast:PermissionsUpdated');
        }
      } catch {
        // Non-blocking fallback
      }
    }
  }
}
