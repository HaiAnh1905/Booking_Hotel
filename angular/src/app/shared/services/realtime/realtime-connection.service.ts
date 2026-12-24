import { DestroyRef, Injectable, effect, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import * as signalR from '@microsoft/signalr';
import { ConfigStateService } from '@abp/ng.core';
import { Observable, Subject, debounceTime, filter, firstValueFrom, merge } from 'rxjs';
import { environment } from '../../../../environments/environment';
import { CustomAuthService } from '../../../auth/services/custom-auth.service';
import { PropertyContextService } from '../../../admin/services/property-context.service';
import {
  RealtimeConnectionState,
  RealtimeEventMessage,
  RealtimeEventType,
  RealtimeModuleName,
} from './realtime.models';

@Injectable({
  providedIn: 'root',
})
export class RealtimeConnectionService {
  private readonly configState = inject(ConfigStateService);
  private readonly authService = inject(CustomAuthService);
  private readonly propertyContext = inject(PropertyContextService);

  private hubConnection: signalR.HubConnection | null = null;
  private activeJoinedHotelId: string | null = null;
  private activePublicHotelId: string | null = null;
  private desiredPublicHotelId: string | null = null;
  private isStarting = false;
  private currentUserId: string | null = null;

  private readonly connectionStateSignal = signal<RealtimeConnectionState>('disconnected');
  readonly connectionState = this.connectionStateSignal.asReadonly();

  private readonly eventsSubject = new Subject<RealtimeEventMessage>();
  readonly events$ = this.eventsSubject.asObservable();

  private readonly reconnectedSubject = new Subject<void>();
  readonly reconnected$ = this.reconnectedSubject.asObservable();

  private readonly connectionLostSubject = new Subject<void>();
  readonly connectionLost$ = this.connectionLostSubject.asObservable();

  private initialized = false;

  constructor() {
    // Automatically synchronize hotel scope group whenever active hotel changes
    effect(() => {
      const targetHotelId = this.propertyContext.currentHotelId();
      void this.syncHotelScope(targetHotelId);
    });
  }

  /**
   * Called once from AppComponent to reactively connect/disconnect with ABP auth state.
   */
  initialize(): void {
    if (this.initialized) {
      return;
    }
    this.initialized = true;

    this.configState.getOne$('currentUser').subscribe((user: { isAuthenticated?: boolean; id?: string } | undefined) => {
      const isAuth = Boolean(user?.isAuthenticated && user?.id);
      const userId = user?.id ?? null;

      if (isAuth && userId) {
        const userChanged = this.currentUserId !== null && this.currentUserId !== userId;
        this.currentUserId = userId;
        if (userChanged) {
          void this.stop().then(() => this.start());
        } else {
          void this.start();
        }
      } else {
        this.currentUserId = null;
        void this.stop();
      }
    });
  }

  onModules$(
    modules: readonly (RealtimeModuleName | string)[],
    debounceMs = 300
  ): Observable<RealtimeEventMessage> {
    const allowed = new Set(modules.map(m => m.toLowerCase()));
    const stream$ = this.events$.pipe(
      filter(evt => allowed.has((evt.module || '').toLowerCase()))
    );
    return debounceMs > 0 ? stream$.pipe(debounceTime(debounceMs)) : stream$;
  }

  onEventTypes$(
    types: readonly RealtimeEventType[],
    debounceMs = 0
  ): Observable<RealtimeEventMessage> {
    const allowed = new Set(types);
    const stream$ = this.events$.pipe(filter(evt => allowed.has(evt.eventType)));
    return debounceMs > 0 ? stream$.pipe(debounceTime(debounceMs)) : stream$;
  }

  /**
   * Exposed primarily for unit testing and internal event forwarding.
   */
  emitForTesting(message: RealtimeEventMessage): void {
    this.eventsSubject.next(message);
  }

  setStateForTesting(state: RealtimeConnectionState): void {
    this.connectionStateSignal.set(state);
  }

  async start(): Promise<void> {
    if (this.isStarting) {
      return;
    }
    if (this.hubConnection && this.hubConnection.state !== signalR.HubConnectionState.Disconnected) {
      return;
    }

    const token = await this.resolveValidAccessToken();
    if (!token) {
      return;
    }

    this.isStarting = true;
    this.connectionStateSignal.set('connecting');

    try {
      const apiBaseUrl = (environment.apis?.default?.url || '').replace(/\/+$/, '');
      const hubUrl = `${apiBaseUrl}/signalr-hubs/realtime`;

      const connection = new signalR.HubConnectionBuilder()
        .withUrl(hubUrl, {
          accessTokenFactory: () => this.resolveValidAccessToken(),
          withCredentials: true,
        })
        .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
        .configureLogging(signalR.LogLevel.Warning)
        .build();

      connection.on('RealtimeEvent', (payload: RealtimeEventMessage) => {
        if (payload) {
          this.eventsSubject.next(payload);
        }
      });

      connection.onreconnecting(() => {
        this.connectionStateSignal.set('reconnecting');
        this.connectionLostSubject.next();
      });

      connection.onreconnected(async () => {
        this.connectionStateSignal.set('connected');
        this.activeJoinedHotelId = null;
        this.activePublicHotelId = null;
        await this.syncHotelScope(this.propertyContext.currentHotelId());
        await this.syncPublicHotelScope(this.desiredPublicHotelId);
        this.reconnectedSubject.next();
      });

      connection.onclose(() => {
        this.activeJoinedHotelId = null;
        this.activePublicHotelId = null;
        this.connectionStateSignal.set('disconnected');
      });

      this.hubConnection = connection;
      await connection.start();
      this.connectionStateSignal.set('connected');
      await this.syncHotelScope(this.propertyContext.currentHotelId());
      await this.syncPublicHotelScope(this.desiredPublicHotelId);
    } catch {
      this.connectionStateSignal.set('disconnected');
    } finally {
      this.isStarting = false;
    }
  }

  async stop(): Promise<void> {
    this.activeJoinedHotelId = null;
    this.activePublicHotelId = null;
    const conn = this.hubConnection;
    this.hubConnection = null;
    if (conn) {
      try {
        await conn.stop();
      } catch {
        // Ignore stop errors
      }
    }
    this.connectionStateSignal.set('disconnected');
  }

  private async resolveValidAccessToken(): Promise<string> {
    const existing = this.authService.getAccessToken();
    const expMs = this.authService.getAccessTokenExpiration();
    if (existing && (!expMs || expMs - Date.now() > 30_000)) {
      return existing;
    }

    try {
      const refreshed = await firstValueFrom(this.authService.trySilentRefresh());
      return refreshed || existing || '';
    } catch {
      return existing || '';
    }
  }

  private async syncHotelScope(nextHotelId: string | null): Promise<void> {
    const conn = this.hubConnection;
    if (!conn || conn.state !== signalR.HubConnectionState.Connected) {
      return;
    }

    const normalizedNext = nextHotelId?.trim() || null;
    if (this.activeJoinedHotelId === normalizedNext) {
      return;
    }

    if (this.activeJoinedHotelId) {
      try {
        await conn.invoke('LeaveHotelScopeAsync', this.activeJoinedHotelId);
      } catch {
        // Non-blocking
      }
      this.activeJoinedHotelId = null;
    }

    if (normalizedNext) {
      try {
        const joined = await conn.invoke<boolean>('JoinHotelScopeAsync', normalizedNext);
        if (joined) {
          this.activeJoinedHotelId = normalizedNext;
        }
      } catch {
        // Non-blocking — user might not have access to this hotel
      }
    }
  }

  async joinPublicHotelAvailability(hotelId: string): Promise<void> {
    this.desiredPublicHotelId = hotelId?.trim() || null;
    await this.syncPublicHotelScope(this.desiredPublicHotelId);
  }

  async leavePublicHotelAvailability(hotelId?: string): Promise<void> {
    const normalized = hotelId?.trim() || null;
    if (!normalized || this.desiredPublicHotelId === normalized) {
      this.desiredPublicHotelId = null;
      await this.syncPublicHotelScope(null);
    }
  }

  private async syncPublicHotelScope(nextHotelId: string | null): Promise<void> {
    const conn = this.hubConnection;
    if (!conn || conn.state !== signalR.HubConnectionState.Connected) {
      return;
    }

    const normalizedNext = nextHotelId?.trim() || null;
    if (this.activePublicHotelId === normalizedNext) {
      return;
    }

    if (this.activePublicHotelId) {
      try {
        await conn.invoke('LeavePublicHotelAvailabilityAsync', this.activePublicHotelId);
      } catch {
        // Non-blocking
      }
      this.activePublicHotelId = null;
    }

    if (normalizedNext) {
      try {
        const joined = await conn.invoke<boolean>(
          'JoinPublicHotelAvailabilityAsync',
          normalizedNext
        );
        if (joined) {
          this.activePublicHotelId = normalizedNext;
        }
      } catch {
        // Non-blocking
      }
    }
  }
}

/**
 * Ergonomic injection-context helper: subscribes to realtime events for the given modules
 * (debounced) + automatic reconnect catch-up, and cleans up via DestroyRef.
 */
export function bindRealtimeRefresh(
  modules: readonly (RealtimeModuleName | string)[],
  onRefresh: () => void,
  debounceMs = 300
): void {
  const realtime = inject(RealtimeConnectionService);
  const destroyRef = inject(DestroyRef);

  merge(realtime.onModules$(modules, debounceMs), realtime.reconnected$)
    .pipe(takeUntilDestroyed(destroyRef))
    .subscribe(() => onRefresh());
}
