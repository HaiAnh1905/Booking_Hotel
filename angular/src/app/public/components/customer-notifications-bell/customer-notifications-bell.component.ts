import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  EventEmitter,
  HostListener,
  OnInit,
  Output,
  inject,
  signal,
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { Router, RouterModule } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { LocalizationPipe, LocalizationService, SessionStateService } from '@abp/ng.core';
import { merge, of, timer } from 'rxjs';
import { catchError, filter, switchMap } from 'rxjs/operators';
import {
  CustomerNotificationCategory,
  CustomerNotificationDto,
  CustomerNotificationSeverity,
} from '../../models/customer-notification.models';
import { CustomerNotificationService } from '../../services/customer-notification.service';
import { CustomerNotificationsRefreshService } from '../../services/customer-notifications-refresh.service';
import { BhEmptyStateComponent } from '../../../shared/components/empty-state/bh-empty-state.component';
import { RealtimeConnectionService } from '../../../shared/services/realtime/realtime-connection.service';
import { RealtimeModules } from '../../../shared/services/realtime/realtime.models';

@Component({
  selector: 'bh-customer-notifications-bell',
  standalone: true,
  imports: [CommonModule, RouterModule, LocalizationPipe, BhEmptyStateComponent],
  templateUrl: './customer-notifications-bell.component.html',
  styleUrls: ['./customer-notifications-bell.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CustomerNotificationsBellComponent implements OnInit {
  private readonly notificationService = inject(CustomerNotificationService);
  private readonly refreshBus = inject(CustomerNotificationsRefreshService);
  private readonly realtime = inject(RealtimeConnectionService);
  private readonly localization = inject(LocalizationService);
  private readonly sessionState = inject(SessionStateService);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  private readonly elementRef = inject(ElementRef<HTMLElement>);

  @Output() openChange = new EventEmitter<boolean>();

  readonly isOpen = signal<boolean>(false);
  readonly isLoading = signal<boolean>(false);
  readonly isMarkingAll = signal<boolean>(false);
  readonly unreadCount = signal<number>(0);
  readonly items = signal<CustomerNotificationDto[]>([]);

  readonly Category = CustomerNotificationCategory;
  readonly Severity = CustomerNotificationSeverity;

  ngOnInit(): void {
    // Q3 Smart Polling: 60s fallback only when SignalR is not connected; instant push + reconnect catch-up
    merge(
      timer(0, 60000).pipe(
        filter(tick => {
          if (typeof document !== 'undefined' && document.visibilityState !== 'visible') {
            return false;
          }
          return tick === 0 || this.realtime.connectionState() !== 'connected';
        })
      ),
      this.refreshBus.refresh$,
      this.realtime.onModules$([RealtimeModules.Notifications], 200),
      this.realtime.reconnected$
    )
      .pipe(
        switchMap(() =>
          this.notificationService.getUnreadCount().pipe(catchError(() => of(null)))
        ),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe(res => {
        if (res) {
          this.unreadCount.set(res.unreadCount);
          if (this.isOpen()) {
            this.loadRecent();
          }
        }
      });

    // Reload localized titles/messages immediately when user switches language while dropdown is open (EC-02)
    this.sessionState
      .getLanguage$()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => {
        if (this.isOpen()) {
          this.loadRecent();
        }
      });
  }

  get badgeText(): string {
    const count = this.unreadCount();
    return count > 99 ? '99+' : String(count);
  }

  toggleDropdown(): void {
    const next = !this.isOpen();
    this.setOpen(next);
    if (next) {
      this.loadRecent();
    }
  }

  closeDropdown(): void {
    if (this.isOpen()) {
      this.setOpen(false);
    }
  }

  loadRecent(): void {
    this.isLoading.set(true);
    this.notificationService
      .getList({ skipCount: 0, maxResultCount: 10, evaluateReminders: true })
      .pipe(
        catchError(() => of(null)),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe(res => {
        if (res) {
          this.items.set(res.items);
          this.unreadCount.set(res.unreadCount);
        }
        this.isLoading.set(false);
      });
  }

  onNotificationClick(item: CustomerNotificationDto): void {
    this.setOpen(false);

    const navigateToBooking = () => {
      if (item.bookingId) {
        this.router.navigate(['/my-bookings'], {
          queryParams: { bookingId: item.bookingId },
        });
      } else {
        this.router.navigate(['/notifications']);
      }
    };

    if (!item.isRead) {
      this.notificationService
        .markAsRead(item.id)
        .pipe(catchError(() => of(null)))
        .subscribe(res => {
          if (res) {
            this.unreadCount.set(res.unreadCount);
            this.items.update(list =>
              list.map(n => (n.id === item.id ? { ...n, isRead: true, readAt: res.readAt } : n))
            );
          }
          navigateToBooking();
        });
      return;
    }

    navigateToBooking();
  }

  markAllRead(event: Event): void {
    event.stopPropagation();
    if (this.unreadCount() === 0 || this.isMarkingAll()) {
      return;
    }

    this.isMarkingAll.set(true);
    this.notificationService
      .markAllAsRead()
      .pipe(catchError(() => of(null)))
      .subscribe(res => {
        if (res) {
          this.unreadCount.set(res.unreadCount);
          const nowIso = new Date().toISOString();
          this.items.update(list => list.map(n => ({ ...n, isRead: true, readAt: n.readAt ?? nowIso })));
        }
        this.isMarkingAll.set(false);
      });
  }

  getCategoryIcon(category: CustomerNotificationCategory): string {
    switch (category) {
      case CustomerNotificationCategory.Booking:
        return 'fa-solid fa-calendar-check';
      case CustomerNotificationCategory.Payment:
        return 'fa-solid fa-credit-card';
      case CustomerNotificationCategory.Stay:
      default:
        return 'fa-solid fa-bell-concierge';
    }
  }

  formatRelativeTime(isoDate: string): string {
    const ms = new Date(isoDate).getTime();
    if (Number.isNaN(ms)) return '';
    const diffMin = Math.max(0, Math.floor((Date.now() - ms) / 60000));
    if (diffMin < 1) {
      return this.localization.instant('::CustomerNotification:JustNow');
    }
    if (diffMin < 60) {
      return this.localization.instant('::CustomerNotification:MinutesAgo', String(diffMin));
    }
    const diffHr = Math.floor(diffMin / 60);
    if (diffHr < 24) {
      return this.localization.instant('::CustomerNotification:HoursAgo', String(diffHr));
    }
    const diffDays = Math.floor(diffHr / 24);
    return this.localization.instant('::CustomerNotification:DaysAgo', String(diffDays));
  }

  @HostListener('document:click', ['$event'])
  onDocumentClick(event: MouseEvent): void {
    if (!this.isOpen()) return;
    if (!this.elementRef.nativeElement.contains(event.target as Node)) {
      this.setOpen(false);
    }
  }

  @HostListener('document:keydown.escape')
  onEscapeKey(): void {
    this.closeDropdown();
  }

  private setOpen(open: boolean): void {
    this.isOpen.set(open);
    this.openChange.emit(open);
  }
}
