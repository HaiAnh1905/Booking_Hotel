import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  HostListener,
  Input,
  OnChanges,
  OnInit,
  SimpleChanges,
  inject,
  signal,
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { Router } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { interval } from 'rxjs';
import { LocalizationPipe } from '@abp/ng.core';
import { BhDatePipe } from '../../pipes/bh-date.pipe';
import {
  StaffNotificationDto,
  StaffNotificationService,
  StaffNotificationSeverity,
  StaffNotificationTargetRole,
} from '../../../admin/services/notifications/staff-notification.service';
import { RealtimeConnectionService } from '../../services/realtime/realtime-connection.service';
import { RealtimeModules } from '../../services/realtime/realtime.models';

@Component({
  selector: 'bh-role-notification-bell',
  standalone: true,
  imports: [CommonModule, LocalizationPipe, BhDatePipe],
  template: `
    <div class="role-bell-wrap" [class.theme-frontdesk]="themeVariant === 'frontdesk'">
      <button
        type="button"
        class="bell-trigger"
        [class.has-urgent]="urgentUnreadCount() > 0"
        [title]="'StaffNotif:BellTooltip' | abpLocalization"
        (click)="toggleDropdown()"
      >
        <i class="fa-solid fa-bell"></i>
        @if (unreadCount() > 0) {
          <span class="bell-badge" [class.is-urgent]="urgentUnreadCount() > 0">
            {{ unreadCount() > 99 ? '99+' : unreadCount() }}
          </span>
        }
      </button>

      @if (isOpen()) {
        <div class="bell-dropdown" (click)="$event.stopPropagation()">
          <div class="dropdown-header">
            <span class="dropdown-title">
              {{ 'StaffNotif:DropdownTitle' | abpLocalization }}
            </span>
            @if (unreadCount() > 0) {
              <button
                type="button"
                class="mark-all-btn"
                [disabled]="isBusy()"
                (click)="markAllRead()"
              >
                <i class="fa-solid fa-check-double me-1"></i>
                {{ 'StaffNotif:MarkAllAsRead' | abpLocalization }}
              </button>
            }
          </div>

          <div class="dropdown-body">
            @if (needsHotelSelection) {
              <div class="empty-box">
                <i class="fa-regular fa-building empty-icon"></i>
                <span>{{ 'StaffNotif:SelectHotelPrompt' | abpLocalization }}</span>
              </div>
            } @else if (isLoading()) {
              <div class="empty-box">
                <i class="fa-solid fa-spinner fa-spin empty-icon"></i>
                <span>{{ 'Common:Loading' | abpLocalization }}</span>
              </div>
            } @else if (recentItems().length === 0) {
              <div class="empty-box">
                <i class="fa-regular fa-bell-slash empty-icon"></i>
                <span>{{ 'StaffNotif:EmptyTitle' | abpLocalization }}</span>
              </div>
            } @else {
              @for (item of recentItems(); track item.id) {
                <button
                  type="button"
                  class="notif-row"
                  [class.is-unread]="!item.isRead"
                  [class.is-urgent]="item.severity === StaffNotificationSeverity.Urgent"
                  (click)="onSelectItem(item)"
                >
                  <div class="notif-dot-col">
                    <span class="sev-dot" [ngClass]="getSeverityClass(item.severity)"></span>
                  </div>
                  <div class="notif-content">
                    <div class="notif-title">{{ item.title }}</div>
                    <div class="notif-msg">{{ item.message }}</div>
                    <div class="notif-time">{{ item.creationTime | bhDate:'datetime' }}</div>
                  </div>
                </button>
              }
            }
          </div>

          <div class="dropdown-footer">
            <button type="button" class="view-all-btn" (click)="openListPage()">
              {{ 'StaffNotif:ViewAll' | abpLocalization }}
              <i class="fa-solid fa-arrow-right ms-1"></i>
            </button>
          </div>
        </div>
      }
    </div>
  `,
  styles: [
    `
      .role-bell-wrap {
        position: relative;
        display: inline-flex;
        align-items: center;
      }

      .bell-trigger {
        position: relative;
        width: 38px;
        height: 38px;
        border-radius: 10px;
        border: 1px solid #e2e8f0;
        background: #ffffff;
        color: #1e293b;
        display: inline-flex;
        align-items: center;
        justify-content: center;
        cursor: pointer;
        font-size: 0.95rem;
        transition: all 0.18s ease;
      }

      .bell-trigger:hover {
        background: #f1f5f9;
        border-color: #0891b2;
        color: #0e7490;
      }

      .theme-frontdesk .bell-trigger:hover {
        background: #f0fdf4;
        border-color: #16a34a;
        color: #15803d;
      }

      .bell-trigger.has-urgent {
        border-color: #fca5a5;
        background: #fef2f2;
        color: #b91c1c;
      }

      .bell-badge {
        position: absolute;
        top: -5px;
        right: -5px;
        min-width: 18px;
        height: 18px;
        padding: 0 5px;
        border-radius: 999px;
        background: #0284c7;
        color: #ffffff;
        font-size: 0.68rem;
        font-weight: 700;
        display: inline-flex;
        align-items: center;
        justify-content: center;
        border: 2px solid #ffffff;
      }

      .theme-frontdesk .bell-badge {
        background: #16a34a;
      }

      .bell-badge.is-urgent {
        background: #dc2626;
      }

      .bell-dropdown {
        position: absolute;
        top: calc(100% + 8px);
        right: 0;
        width: 360px;
        max-width: calc(100vw - 24px);
        background: #ffffff;
        border: 1px solid #e2e8f0;
        border-radius: 12px;
        box-shadow: 0 18px 42px rgba(15, 23, 42, 0.16);
        z-index: 1090;
        overflow: hidden;
      }

      .dropdown-header {
        display: flex;
        align-items: center;
        justify-content: space-between;
        padding: 12px 14px;
        border-bottom: 1px solid #f1f5f9;
        background: #f8fafc;
      }

      .dropdown-title {
        font-size: 0.85rem;
        font-weight: 700;
        color: #0f172a;
      }

      .mark-all-btn {
        border: none;
        background: none;
        color: #0284c7;
        font-size: 0.75rem;
        font-weight: 600;
        cursor: pointer;
        padding: 2px 4px;
      }

      .mark-all-btn:hover:not(:disabled) {
        text-decoration: underline;
      }

      .dropdown-body {
        max-height: 360px;
        overflow-y: auto;
      }

      .empty-box {
        padding: 28px 16px;
        text-align: center;
        color: #64748b;
        font-size: 0.82rem;
        display: flex;
        flex-direction: column;
        align-items: center;
        gap: 8px;
      }

      .empty-icon {
        font-size: 1.4rem;
        color: #94a3b8;
      }

      .notif-row {
        width: 100%;
        border: none;
        border-bottom: 1px solid #f1f5f9;
        background: #ffffff;
        text-align: left;
        padding: 11px 14px;
        display: flex;
        gap: 10px;
        cursor: pointer;
        transition: background-color 0.15s ease;
      }

      .notif-row:hover {
        background: #f8fafc;
      }

      .notif-row.is-unread {
        background: #f0f9ff;
      }

      .theme-frontdesk .notif-row.is-unread {
        background: #f0fdf4;
      }

      .notif-row.is-unread.is-urgent {
        background: #fef2f2;
      }

      .notif-dot-col {
        padding-top: 5px;
        flex-shrink: 0;
      }

      .sev-dot {
        display: block;
        width: 8px;
        height: 8px;
        border-radius: 50%;
      }

      .sev-dot.sev-info { background: #0284c7; }
      .sev-dot.sev-warning { background: #d97706; }
      .sev-dot.sev-urgent { background: #dc2626; }

      .notif-content {
        min-width: 0;
        flex: 1;
      }

      .notif-title {
        font-size: 0.82rem;
        font-weight: 700;
        color: #0f172a;
        line-height: 1.3;
        margin-bottom: 2px;
      }

      .notif-msg {
        font-size: 0.77rem;
        color: #475569;
        line-height: 1.35;
        display: -webkit-box;
        -webkit-line-clamp: 2;
        -webkit-box-orient: vertical;
        overflow: hidden;
      }

      .notif-time {
        margin-top: 4px;
        font-size: 0.7rem;
        color: #94a3b8;
      }

      .dropdown-footer {
        padding: 10px 14px;
        border-top: 1px solid #f1f5f9;
        background: #f8fafc;
        text-align: center;
      }

      .view-all-btn {
        border: none;
        background: none;
        color: #0f172a;
        font-size: 0.8rem;
        font-weight: 700;
        cursor: pointer;
      }

      .view-all-btn:hover {
        color: #0284c7;
      }

      .theme-frontdesk .view-all-btn:hover {
        color: #15803d;
      }
    `,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BhRoleNotificationBellComponent implements OnInit, OnChanges {
  private readonly service = inject(StaffNotificationService);
  private readonly realtime = inject(RealtimeConnectionService);
  private readonly router = inject(Router);
  private readonly elementRef = inject(ElementRef<HTMLElement>);
  private readonly destroyRef = inject(DestroyRef);

  readonly StaffNotificationSeverity = StaffNotificationSeverity;

  @Input({ required: true }) targetRole!: StaffNotificationTargetRole;
  @Input() hotelId?: string | null;
  @Input() listRoute = '/admin/notifications';
  @Input() themeVariant: 'management' | 'frontdesk' = 'management';

  readonly isOpen = signal(false);
  readonly isLoading = signal(false);
  readonly isBusy = signal(false);
  readonly unreadCount = signal(0);
  readonly urgentUnreadCount = signal(0);
  readonly recentItems = signal<StaffNotificationDto[]>([]);

  get requiresHotel(): boolean {
    return (
      this.targetRole === StaffNotificationTargetRole.HotelManager ||
      this.targetRole === StaffNotificationTargetRole.Receptionist
    );
  }

  get needsHotelSelection(): boolean {
    return this.requiresHotel && !this.hotelId;
  }

  ngOnInit(): void {
    this.loadUnreadCount();

    // Q3 Smart Polling: 60s fallback only when SignalR is NOT connected
    interval(60_000)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => {
        if (this.realtime.connectionState() !== 'connected') {
          this.loadUnreadCount();
        }
      });

    // Instant realtime push & reconnect catch-up
    this.realtime
      .onModules$([RealtimeModules.Notifications], 200)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => {
        this.loadUnreadCount();
        if (this.isOpen()) {
          this.loadRecent();
        }
      });

    this.realtime.reconnected$
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => {
        this.loadUnreadCount();
        if (this.isOpen()) {
          this.loadRecent();
        }
      });

    this.service.changed$
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => {
        this.loadUnreadCount();
        if (this.isOpen()) {
          this.loadRecent();
        }
      });
  }

  ngOnChanges(changes: SimpleChanges): void {
    if (changes['hotelId'] || changes['targetRole']) {
      this.loadUnreadCount();
      if (this.isOpen()) {
        this.loadRecent();
      }
    }
  }

  toggleDropdown(): void {
    const next = !this.isOpen();
    this.isOpen.set(next);
    if (next) {
      this.loadUnreadCount();
      this.loadRecent();
    }
  }

  loadUnreadCount(): void {
    if (!this.targetRole || this.needsHotelSelection) {
      this.unreadCount.set(0);
      this.urgentUnreadCount.set(0);
      return;
    }

    this.service.getUnreadCount(this.targetRole, this.hotelId).subscribe({
      next: res => {
        this.unreadCount.set(res.unreadCount || 0);
        this.urgentUnreadCount.set(res.urgentUnreadCount || 0);
      },
      error: () => {
        // Keep silent on background polling
      },
    });
  }

  loadRecent(): void {
    if (!this.targetRole || this.needsHotelSelection) {
      this.recentItems.set([]);
      return;
    }

    this.isLoading.set(true);
    this.service
      .getList({
        targetRole: this.targetRole,
        hotelId: this.hotelId,
        skipCount: 0,
        maxResultCount: 8,
      })
      .subscribe({
        next: res => {
          this.recentItems.set(res.items || []);
          this.isLoading.set(false);
        },
        error: () => {
          this.recentItems.set([]);
          this.isLoading.set(false);
        },
      });
  }

  onSelectItem(item: StaffNotificationDto): void {
    this.isOpen.set(false);
    if (!item.isRead) {
      this.service.markAsRead(item.id).subscribe();
    }
    if (item.actionUrl) {
      const targetUrl =
        item.actionUrl === '/manager/bookings' && item.relatedEntityId
          ? `/manager/bookings?bookingId=${item.relatedEntityId}`
          : item.actionUrl;
      void this.router.navigateByUrl(targetUrl);
    } else {
      this.openListPage();
    }
  }

  markAllRead(): void {
    if (this.needsHotelSelection || this.isBusy()) return;
    this.isBusy.set(true);
    this.service.markAllAsRead(this.targetRole, this.hotelId).subscribe({
      next: () => {
        this.isBusy.set(false);
      },
      error: () => {
        this.isBusy.set(false);
      },
    });
  }

  openListPage(): void {
    this.isOpen.set(false);
    this.router.navigateByUrl(this.listRoute);
  }

  getSeverityClass(sev: StaffNotificationSeverity): string {
    switch (sev) {
      case StaffNotificationSeverity.Urgent:
        return 'sev-urgent';
      case StaffNotificationSeverity.Warning:
        return 'sev-warning';
      default:
        return 'sev-info';
    }
  }

  @HostListener('document:click', ['$event'])
  onDocumentClick(event: MouseEvent): void {
    if (!this.isOpen()) return;
    const target = event.target as Node | null;
    if (target && !this.elementRef.nativeElement.contains(target)) {
      this.isOpen.set(false);
    }
  }

  @HostListener('document:keydown.escape')
  onEscape(): void {
    this.isOpen.set(false);
  }
}
