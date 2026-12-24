import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { Router, RouterModule } from '@angular/router';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { LocalizationPipe, LocalizationService, SessionStateService } from '@abp/ng.core';
import { BhLoadingSpinnerComponent } from '../../../shared/components/loading-spinner/bh-loading-spinner.component';
import { BhEmptyStateComponent } from '../../../shared/components/empty-state/bh-empty-state.component';
import { BhToastrService } from '../../../shared/components/toastr/bh-toastr.service';
import { RealtimeConnectionService } from '../../../shared/services/realtime/realtime-connection.service';
import { ScrollRestorationService } from '../../../shared/services/scroll-restoration.service';
import { RealtimeModules } from '../../../shared/services/realtime/realtime.models';
import { formatLocalizedDateValue } from '../../../shared/pipes/bh-date.pipe';
import {
  CustomerNotificationCategory,
  CustomerNotificationDto,
  CustomerNotificationSeverity,
} from '../../models/customer-notification.models';
import { CustomerNotificationService } from '../../services/customer-notification.service';
import { CustomerNotificationsRefreshService } from '../../services/customer-notifications-refresh.service';

@Component({
  selector: 'app-customer-notifications-page',
  standalone: true,
  imports: [
    CommonModule,
    RouterModule,
    LocalizationPipe,
    BhLoadingSpinnerComponent,
    BhEmptyStateComponent,
  ],
  templateUrl: './customer-notifications-page.component.html',
  styleUrls: ['./customer-notifications-page.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CustomerNotificationsPageComponent implements OnInit {
  private readonly notificationService = inject(CustomerNotificationService);
  private readonly refreshBus = inject(CustomerNotificationsRefreshService);
  private readonly localization = inject(LocalizationService);
  private readonly sessionState = inject(SessionStateService);
  private readonly toastr = inject(BhToastrService);
  private readonly realtime = inject(RealtimeConnectionService);
  private readonly scrollRestoration = inject(ScrollRestorationService);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);

  private readonly currentLang = toSignal(this.sessionState.getLanguage$(), { initialValue: 'vi' });

  readonly Category = CustomerNotificationCategory;
  readonly Severity = CustomerNotificationSeverity;

  readonly pageSize = 15;
  readonly currentPage = signal<number>(1);
  readonly totalCount = signal<number>(0);
  readonly unreadCount = signal<number>(0);
  readonly items = signal<CustomerNotificationDto[]>([]);
  readonly isLoading = signal<boolean>(true);
  readonly isMarkingAll = signal<boolean>(false);

  readonly totalPages = computed<number>(() => Math.max(1, Math.ceil(this.totalCount() / this.pageSize)));

  readonly pageRangeStart = computed<number>(() => {
    if (this.totalCount() === 0) return 0;
    return (this.currentPage() - 1) * this.pageSize + 1;
  });

  readonly pageRangeEnd = computed<number>(() => {
    return Math.min(this.totalCount(), this.currentPage() * this.pageSize);
  });

  ngOnInit(): void {
    this.loadNotifications();

    this.realtime
      .onModules$([RealtimeModules.Notifications], 250)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => this.loadNotifications(false));

    this.realtime.reconnected$
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => this.loadNotifications(false));

    // Dynamic VI/EN reload when user switches language on the page (EC-02, FR-010)
    let isInitial = true;
    this.sessionState
      .getLanguage$()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => {
        if (isInitial) {
          isInitial = false;
          return;
        }
        this.loadNotifications(false);
      });
  }

  goToPage(page: number): void {
    const clamped = Math.max(1, Math.min(page, this.totalPages()));
    if (clamped === this.currentPage()) return;
    this.currentPage.set(clamped);
    this.loadNotifications(false);
    this.scrollRestoration.scrollToTop();
  }

  loadNotifications(evaluateReminders = true): void {
    this.isLoading.set(true);
    const skipCount = (this.currentPage() - 1) * this.pageSize;

    this.notificationService
      .getList({
        skipCount,
        maxResultCount: this.pageSize,
        evaluateReminders,
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: res => {
          this.items.set(res.items);
          this.totalCount.set(res.totalCount);
          this.unreadCount.set(res.unreadCount);
          this.isLoading.set(false);
        },
        error: () => {
          this.items.set([]);
          this.isLoading.set(false);
          this.toastr.error(this.localization.instant('::CustomerNotification:LoadError'));
        },
      });
  }

  onOpenNotification(item: CustomerNotificationDto): void {
    const navigate = () => {
      if (item.bookingId) {
        this.router.navigate(['/my-bookings'], {
          queryParams: { bookingId: item.bookingId },
        });
      }
    };

    if (!item.isRead) {
      this.notificationService.markAsRead(item.id).subscribe({
        next: res => {
          this.unreadCount.set(res.unreadCount);
          this.items.update(list =>
            list.map(n => (n.id === item.id ? { ...n, isRead: true, readAt: res.readAt } : n))
          );
          this.refreshBus.triggerRefresh();
          navigate();
        },
        error: () => navigate(),
      });
      return;
    }

    navigate();
  }

  onMarkSingleRead(event: Event, item: CustomerNotificationDto): void {
    event.stopPropagation();
    if (item.isRead) return;

    this.notificationService.markAsRead(item.id).subscribe({
      next: res => {
        this.unreadCount.set(res.unreadCount);
        this.items.update(list =>
          list.map(n => (n.id === item.id ? { ...n, isRead: true, readAt: res.readAt } : n))
        );
        this.refreshBus.triggerRefresh();
      },
    });
  }

  onMarkAllRead(): void {
    if (this.unreadCount() === 0 || this.isMarkingAll()) return;

    this.isMarkingAll.set(true);
    this.notificationService.markAllAsRead().subscribe({
      next: res => {
        this.unreadCount.set(res.unreadCount);
        this.isMarkingAll.set(false);
        this.toastr.success(this.localization.instant('::CustomerNotification:MarkAllReadSuccess'));
        this.refreshBus.triggerRefresh();
        const nowIso = new Date().toISOString();
        this.items.update(list => list.map(n => ({ ...n, isRead: true, readAt: n.readAt ?? nowIso })));
      },
      error: () => {
        this.isMarkingAll.set(false);
      },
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

  getCategoryLabelKey(category: CustomerNotificationCategory): string {
    switch (category) {
      case CustomerNotificationCategory.Booking:
        return '::CustomerNotification:Category:Booking';
      case CustomerNotificationCategory.Payment:
        return '::CustomerNotification:Category:Payment';
      case CustomerNotificationCategory.Stay:
      default:
        return '::CustomerNotification:Category:Stay';
    }
  }

  getSeverityLabelKey(severity: CustomerNotificationSeverity): string {
    switch (severity) {
      case CustomerNotificationSeverity.Critical:
        return '::CustomerNotification:Severity:Critical';
      case CustomerNotificationSeverity.Warning:
        return '::CustomerNotification:Severity:Warning';
      case CustomerNotificationSeverity.Info:
      default:
        return '::CustomerNotification:Severity:Info';
    }
  }

  formatDateTime(isoDate: string): string {
    return formatLocalizedDateValue(isoDate, this.currentLang(), 'datetime');
  }
}
