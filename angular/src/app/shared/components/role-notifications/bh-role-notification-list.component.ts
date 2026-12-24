import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  OnInit,
  computed,
  effect,
  inject,
  signal,
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { LocalizationPipe, LocalizationService } from '@abp/ng.core';
import { BhDatePipe } from '../../pipes/bh-date.pipe';
import {
  BhSearchableSelectComponent,
  SelectOption,
} from '../searchable-select/bh-searchable-select.component';
import { BhToastrService } from '../toastr/bh-toastr.service';
import { PropertyContextService } from '../../../admin/services/property-context.service';
import {
  StaffNotificationCategory,
  StaffNotificationDto,
  StaffNotificationService,
  StaffNotificationSeverity,
  StaffNotificationTargetRole,
} from '../../../admin/services/notifications/staff-notification.service';
import { RealtimeConnectionService } from '../../services/realtime/realtime-connection.service';
import { RealtimeModules } from '../../services/realtime/realtime.models';
import { ScrollRestorationService } from '../../services/scroll-restoration.service';

@Component({
  selector: 'bh-role-notification-list',
  standalone: true,
  imports: [CommonModule, FormsModule, LocalizationPipe, BhDatePipe, BhSearchableSelectComponent],
  template: `
    <div class="notif-page" [class.theme-frontdesk]="themeVariant() === 'frontdesk'">
      <!-- Header -->
      <div class="page-header">
        <div>
          <h2 class="page-title">
            <i class="fa-solid fa-bell me-2 title-icon"></i>
            {{ 'StaffNotif:PageTitle' | abpLocalization }}
          </h2>
          <p class="page-subtitle">{{ subtitleKey() | abpLocalization }}</p>
        </div>

        <div class="header-actions">
          <button
            type="button"
            class="btn btn-outline-secondary btn-sm"
            [disabled]="isLoading()"
            (click)="loadPage(pageIndex())"
          >
            <i class="fa-solid fa-arrows-rotate me-1" [class.fa-spin]="isLoading()"></i>
            {{ 'Common:Refresh' | abpLocalization }}
          </button>

          <button
            type="button"
            class="btn btn-primary btn-sm"
            [disabled]="isMarkingAll() || needsHotelSelection() || unreadCount() === 0"
            (click)="markAllRead()"
          >
            <i class="fa-solid fa-check-double me-1"></i>
            {{ 'StaffNotif:MarkAllAsRead' | abpLocalization }}
          </button>
        </div>
      </div>

      <!-- Filters Card -->
      <div class="filter-card">
        <div class="tab-pills">
          <button
            type="button"
            class="tab-pill"
            [class.active]="readFilter() === 'all'"
            (click)="setReadFilter('all')"
          >
            {{ 'StaffNotif:TabAll' | abpLocalization }}
          </button>
          <button
            type="button"
            class="tab-pill"
            [class.active]="readFilter() === 'unread'"
            (click)="setReadFilter('unread')"
          >
            {{ 'StaffNotif:TabUnread' | abpLocalization }}
            @if (unreadCount() > 0) {
              <span class="pill-count">{{ unreadCount() }}</span>
            }
          </button>
        </div>

        <div class="filter-controls">
          <div class="search-wrap">
            <i class="fa-solid fa-magnifying-glass search-icon"></i>
            <input
              type="text"
              class="form-control form-control-sm search-input"
              [ngModel]="keyword()"
              (ngModelChange)="onKeywordChange($event)"
              [placeholder]="'StaffNotif:SearchPlaceholder' | abpLocalization"
            />
          </div>

          <div class="select-wrap">
            <bh-searchable-select
              [options]="categoryOptions()"
              [ngModel]="selectedCategory()"
              (ngModelChange)="onCategoryChange($event)"
              [searchable]="false"
              [clearable]="false"
              [placeholder]="'StaffNotif:AllCategories' | abpLocalization"
            ></bh-searchable-select>
          </div>

          <div class="select-wrap">
            <bh-searchable-select
              [options]="severityOptions()"
              [ngModel]="selectedSeverity()"
              (ngModelChange)="onSeverityChange($event)"
              [searchable]="false"
              [clearable]="false"
              [placeholder]="'StaffNotif:AllSeverities' | abpLocalization"
            ></bh-searchable-select>
          </div>
        </div>
      </div>

      <!-- Content -->
      <div class="list-card">
        @if (needsHotelSelection()) {
          <div class="empty-state">
            <i class="fa-regular fa-building empty-icon"></i>
            <p class="mb-0">{{ 'StaffNotif:SelectHotelPrompt' | abpLocalization }}</p>
          </div>
        } @else if (isLoading()) {
          <div class="empty-state">
            <i class="fa-solid fa-spinner fa-spin empty-icon"></i>
            <p class="mb-0">{{ 'Common:Loading' | abpLocalization }}</p>
          </div>
        } @else if (items().length === 0) {
          <div class="empty-state">
            <i class="fa-regular fa-bell-slash empty-icon"></i>
            <h5>{{ 'StaffNotif:EmptyTitle' | abpLocalization }}</h5>
            <p class="text-muted mb-0">
              {{
                (readFilter() === 'unread'
                  ? 'StaffNotif:EmptyUnreadDescription'
                  : 'StaffNotif:EmptyDescription') | abpLocalization
              }}
            </p>
          </div>
        } @else {
          <div class="notif-list">
            @for (item of items(); track item.id) {
              <div
                class="notif-item"
                [class.is-unread]="!item.isRead"
                [class.is-urgent]="item.severity === StaffNotificationSeverity.Urgent"
              >
                <div class="item-icon" [ngClass]="getSeverityClass(item.severity)">
                  <i class="fa-solid" [ngClass]="getCategoryIcon(item.category)"></i>
                </div>

                <div class="item-body" (click)="openItem(item)">
                  <div class="item-top-row">
                    <span class="item-title">{{ item.title }}</span>
                    <div class="item-badges">
                      <span class="sev-badge" [ngClass]="getSeverityClass(item.severity)">
                        {{ ('StaffNotif:Sev_' + item.severity) | abpLocalization }}
                      </span>
                      <span class="cat-badge">
                        {{ ('StaffNotif:Cat_' + item.category) | abpLocalization }}
                      </span>
                      @if (!item.isRead) {
                        <span class="unread-badge">{{ 'StaffNotif:UnreadBadge' | abpLocalization }}</span>
                      }
                    </div>
                  </div>
                  <p class="item-message">{{ item.message }}</p>
                  <div class="item-meta">
                    <span>
                      <i class="fa-regular fa-clock me-1"></i>
                      {{ item.creationTime | bhDate:'datetime' }}
                    </span>
                  </div>
                </div>

                <div class="item-actions">
                  @if (!item.isRead) {
                    <button
                      type="button"
                      class="btn btn-sm btn-outline-secondary"
                      [title]="'StaffNotif:MarkAsRead' | abpLocalization"
                      (click)="markRead(item)"
                    >
                      <i class="fa-solid fa-check"></i>
                    </button>
                  }
                  @if (item.actionUrl) {
                    <button
                      type="button"
                      class="btn btn-sm btn-outline-primary"
                      (click)="openItem(item)"
                    >
                      {{ 'StaffNotif:OpenTarget' | abpLocalization }}
                      <i class="fa-solid fa-arrow-up-right-from-square ms-1"></i>
                    </button>
                  }
                </div>
              </div>
            }
          </div>

          <!-- Pagination -->
          @if (totalPages() > 1) {
            <div class="pagination-bar">
              <span class="text-muted small">
                {{ pageIndex() * pageSize + 1 }}–{{ Math.min((pageIndex() + 1) * pageSize, totalCount()) }}
                / {{ totalCount() }}
              </span>
              <div class="btn-group btn-group-sm">
                <button
                  type="button"
                  class="btn btn-outline-secondary"
                  [disabled]="pageIndex() === 0"
                  (click)="goToPage(pageIndex() - 1)"
                >
                  <i class="fa-solid fa-chevron-left"></i>
                </button>
                <button
                  type="button"
                  class="btn btn-outline-secondary"
                  [disabled]="pageIndex() + 1 >= totalPages()"
                  (click)="goToPage(pageIndex() + 1)"
                >
                  <i class="fa-solid fa-chevron-right"></i>
                </button>
              </div>
            </div>
          }
        }
      </div>
    </div>
  `,
  styles: [
    `
      .notif-page {
        padding: 24px;
        display: flex;
        flex-direction: column;
        gap: 18px;
      }

      .page-header {
        display: flex;
        justify-content: space-between;
        align-items: flex-start;
        flex-wrap: wrap;
        gap: 12px;
      }

      .page-title {
        font-size: 1.4rem;
        font-weight: 700;
        color: #0f172a;
        margin: 0;
      }

      .title-icon {
        color: #0891b2;
      }

      .theme-frontdesk .title-icon {
        color: #16a34a;
      }

      .page-subtitle {
        font-size: 0.875rem;
        color: #64748b;
        margin: 4px 0 0 0;
      }

      .header-actions {
        display: flex;
        align-items: center;
        gap: 8px;
      }

      .filter-card {
        background: #ffffff;
        border: 1px solid #e2e8f0;
        border-radius: 12px;
        padding: 14px 16px;
        display: flex;
        justify-content: space-between;
        align-items: center;
        flex-wrap: wrap;
        gap: 12px;
      }

      .tab-pills {
        display: inline-flex;
        background: #f1f5f9;
        border-radius: 9px;
        padding: 3px;
        gap: 4px;
      }

      .tab-pill {
        border: none;
        background: transparent;
        color: #475569;
        font-size: 0.82rem;
        font-weight: 600;
        padding: 6px 14px;
        border-radius: 7px;
        cursor: pointer;
        display: inline-flex;
        align-items: center;
        gap: 6px;
      }

      .tab-pill.active {
        background: #0f172a;
        color: #00ffff;
      }

      .theme-frontdesk .tab-pill.active {
        background: #15803d;
        color: #ffffff;
      }

      .pill-count {
        font-size: 0.7rem;
        font-weight: 700;
        padding: 1px 6px;
        border-radius: 999px;
        background: #dc2626;
        color: #ffffff;
      }

      .filter-controls {
        display: flex;
        align-items: center;
        gap: 10px;
        flex-wrap: wrap;
      }

      .search-wrap {
        position: relative;
        min-width: 220px;
      }

      .search-icon {
        position: absolute;
        left: 10px;
        top: 50%;
        transform: translateY(-50%);
        color: #94a3b8;
        font-size: 0.78rem;
      }

      .search-input {
        padding-left: 30px;
        height: 44px;
        border-radius: 10px;
      }

      .select-wrap {
        min-width: 175px;
      }

      .list-card {
        background: #ffffff;
        border: 1px solid #e2e8f0;
        border-radius: 12px;
        overflow: hidden;
      }

      .empty-state {
        padding: 56px 24px;
        text-align: center;
        color: #64748b;
      }

      .empty-icon {
        font-size: 2.2rem;
        color: #94a3b8;
        margin-bottom: 12px;
        display: block;
      }

      .notif-item {
        display: flex;
        align-items: flex-start;
        gap: 14px;
        padding: 15px 18px;
        border-bottom: 1px solid #f1f5f9;
        transition: background-color 0.15s ease;
      }

      .notif-item:last-child {
        border-bottom: none;
      }

      .notif-item:hover {
        background: #f8fafc;
      }

      .notif-item.is-unread {
        background: #f0f9ff;
        border-left: 3px solid #0284c7;
      }

      .theme-frontdesk .notif-item.is-unread {
        background: #f0fdf4;
        border-left-color: #16a34a;
      }

      .notif-item.is-unread.is-urgent {
        background: #fef2f2;
        border-left-color: #dc2626;
      }

      .item-icon {
        width: 38px;
        height: 38px;
        border-radius: 10px;
        display: flex;
        align-items: center;
        justify-content: center;
        flex-shrink: 0;
        font-size: 0.95rem;
      }

      .item-icon.sev-info { background: #e0f2fe; color: #0369a1; }
      .item-icon.sev-warning { background: #fef3c7; color: #b45309; }
      .item-icon.sev-urgent { background: #fee2e2; color: #b91c1c; }

      .item-body {
        flex: 1;
        min-width: 0;
        cursor: pointer;
      }

      .item-top-row {
        display: flex;
        align-items: center;
        justify-content: space-between;
        flex-wrap: wrap;
        gap: 8px;
        margin-bottom: 4px;
      }

      .item-title {
        font-size: 0.92rem;
        font-weight: 700;
        color: #0f172a;
      }

      .item-badges {
        display: inline-flex;
        align-items: center;
        gap: 6px;
        flex-wrap: wrap;
      }

      .sev-badge,
      .cat-badge,
      .unread-badge {
        font-size: 0.7rem;
        font-weight: 600;
        padding: 2px 8px;
        border-radius: 999px;
        white-space: nowrap;
      }

      .sev-badge.sev-info { background: #e0f2fe; color: #0369a1; }
      .sev-badge.sev-warning { background: #fef3c7; color: #b45309; }
      .sev-badge.sev-urgent { background: #fee2e2; color: #b91c1c; }

      .cat-badge {
        background: #f1f5f9;
        color: #475569;
      }

      .unread-badge {
        background: #0f172a;
        color: #00ffff;
      }

      .theme-frontdesk .unread-badge {
        background: #15803d;
        color: #ffffff;
      }

      .item-message {
        font-size: 0.85rem;
        color: #334155;
        margin: 0 0 6px 0;
        line-height: 1.45;
      }

      .item-meta {
        font-size: 0.75rem;
        color: #94a3b8;
      }

      .item-actions {
        display: flex;
        align-items: center;
        gap: 6px;
        flex-shrink: 0;
      }

      .pagination-bar {
        display: flex;
        justify-content: space-between;
        align-items: center;
        padding: 12px 18px;
        border-top: 1px solid #f1f5f9;
        background: #f8fafc;
      }
    `,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BhRoleNotificationListComponent implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly service = inject(StaffNotificationService);
  private readonly realtime = inject(RealtimeConnectionService);
  private readonly propertyService = inject(PropertyContextService);
  private readonly localization = inject(LocalizationService);
  private readonly toastr = inject(BhToastrService);
  private readonly scrollRestoration = inject(ScrollRestorationService);
  private readonly destroyRef = inject(DestroyRef);

  readonly Math = Math;
  readonly StaffNotificationSeverity = StaffNotificationSeverity;
  readonly pageSize = 15;

  readonly targetRole = signal<StaffNotificationTargetRole>(StaffNotificationTargetRole.SystemAdmin);
  readonly themeVariant = signal<'management' | 'frontdesk'>('management');
  readonly items = signal<StaffNotificationDto[]>([]);
  readonly totalCount = signal(0);
  readonly unreadCount = signal(0);
  readonly pageIndex = signal(0);
  readonly isLoading = signal(false);
  readonly isMarkingAll = signal(false);

  readonly readFilter = signal<'all' | 'unread'>('all');
  readonly selectedCategory = signal<number | ''>('');
  readonly selectedSeverity = signal<number | ''>('');
  readonly keyword = signal('');

  private keywordDebounce: ReturnType<typeof setTimeout> | null = null;
  private requestSeq = 0;

  readonly requiresHotel = computed(
    () =>
      this.targetRole() === StaffNotificationTargetRole.HotelManager ||
      this.targetRole() === StaffNotificationTargetRole.Receptionist
  );

  readonly activeHotelId = computed(() =>
    this.requiresHotel() ? this.propertyService.currentHotelId() : null
  );

  readonly needsHotelSelection = computed(() => this.requiresHotel() && !this.activeHotelId());

  readonly totalPages = computed(() => Math.max(1, Math.ceil(this.totalCount() / this.pageSize)));

  readonly subtitleKey = computed(() => {
    switch (this.targetRole()) {
      case StaffNotificationTargetRole.SystemAdmin:
        return 'StaffNotif:PageSubtitle_SystemAdmin';
      case StaffNotificationTargetRole.TenantAdmin:
        return 'StaffNotif:PageSubtitle_TenantAdmin';
      case StaffNotificationTargetRole.HotelManager:
        return 'StaffNotif:PageSubtitle_HotelManager';
      case StaffNotificationTargetRole.Receptionist:
        return 'StaffNotif:PageSubtitle_Receptionist';
      default:
        return 'StaffNotif:PageSubtitle_SystemAdmin';
    }
  });

  readonly categoryOptions = computed<SelectOption[]>(() => {
    const allOption: SelectOption = {
      value: '',
      label: this.localization.instant('StaffNotif:AllCategories'),
    };
    const roleCats = this.getCategoriesForRole(this.targetRole());
    return [
      allOption,
      ...roleCats.map(c => ({
        value: c,
        label: this.localization.instant(`StaffNotif:Cat_${c}`),
      })),
    ];
  });

  readonly severityOptions = computed<SelectOption[]>(() => [
    { value: '', label: this.localization.instant('StaffNotif:AllSeverities') },
    { value: StaffNotificationSeverity.Urgent, label: this.localization.instant('StaffNotif:Sev_3') },
    { value: StaffNotificationSeverity.Warning, label: this.localization.instant('StaffNotif:Sev_2') },
    { value: StaffNotificationSeverity.Info, label: this.localization.instant('StaffNotif:Sev_1') },
  ]);

  constructor() {
    effect(() => {
      const role = this.targetRole();
      const hotelId = this.activeHotelId();
      if (role && (!this.requiresHotel() || hotelId)) {
        this.loadPage(0);
        this.loadUnreadCount();
      } else {
        this.items.set([]);
        this.totalCount.set(0);
        this.unreadCount.set(0);
      }
    });
  }

  ngOnInit(): void {
    const data = this.route.snapshot.data;
    if (data['targetRole']) {
      this.targetRole.set(data['targetRole'] as StaffNotificationTargetRole);
    }

    this.realtime
      .onModules$([RealtimeModules.Notifications], 250)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => {
        if (this.targetRole() && (!this.requiresHotel() || this.activeHotelId())) {
          this.loadPage(this.pageIndex());
          this.loadUnreadCount();
        }
      });

    this.realtime.reconnected$
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => {
        if (this.targetRole() && (!this.requiresHotel() || this.activeHotelId())) {
          this.loadPage(this.pageIndex());
          this.loadUnreadCount();
        }
      });
    if (data['themeVariant']) {
      this.themeVariant.set(data['themeVariant'] as 'management' | 'frontdesk');
    }

    this.service.changed$
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => {
        this.loadUnreadCount();
      });
  }

  setReadFilter(mode: 'all' | 'unread'): void {
    this.readFilter.set(mode);
    this.loadPage(0);
  }

  onCategoryChange(val: number | ''): void {
    this.selectedCategory.set(val);
    this.loadPage(0);
  }

  onSeverityChange(val: number | ''): void {
    this.selectedSeverity.set(val);
    this.loadPage(0);
  }

  onKeywordChange(val: string): void {
    this.keyword.set(val);
    if (this.keywordDebounce) {
      clearTimeout(this.keywordDebounce);
    }
    this.keywordDebounce = setTimeout(() => this.loadPage(0), 300);
  }

  loadPage(page: number): void {
    if (this.needsHotelSelection()) return;

    const seq = ++this.requestSeq;
    this.pageIndex.set(Math.max(0, page));
    this.isLoading.set(true);

    const cat = this.selectedCategory();
    const sev = this.selectedSeverity();

    this.service
      .getList({
        targetRole: this.targetRole(),
        hotelId: this.activeHotelId(),
        isRead: this.readFilter() === 'unread' ? false : undefined,
        category: cat !== '' ? (cat as StaffNotificationCategory) : undefined,
        severity: sev !== '' ? (sev as StaffNotificationSeverity) : undefined,
        keyword: this.keyword().trim() || undefined,
        skipCount: this.pageIndex() * this.pageSize,
        maxResultCount: this.pageSize,
      })
      .subscribe({
        next: res => {
          if (seq !== this.requestSeq) return;
          this.items.set(res.items || []);
          this.totalCount.set(res.totalCount || 0);
          this.isLoading.set(false);
        },
        error: () => {
          if (seq !== this.requestSeq) return;
          this.items.set([]);
          this.totalCount.set(0);
          this.isLoading.set(false);
        },
      });
  }

  goToPage(page: number): void {
    if (page < 0 || page >= this.totalPages() || page === this.pageIndex()) {
      return;
    }
    this.loadPage(page);
    this.scrollRestoration.scrollToTop();
  }

  loadUnreadCount(): void {
    if (this.needsHotelSelection()) {
      this.unreadCount.set(0);
      return;
    }

    this.service.getUnreadCount(this.targetRole(), this.activeHotelId()).subscribe({
      next: res => this.unreadCount.set(res.unreadCount || 0),
      error: () => {},
    });
  }

  markRead(item: StaffNotificationDto): void {
    if (item.isRead) return;
    this.service.markAsRead(item.id).subscribe({
      next: () => {
        this.items.update(list =>
          list
            .map(x => (x.id === item.id ? { ...x, isRead: true } : x))
            .filter(x => this.readFilter() !== 'unread' || !x.isRead)
        );
      },
    });
  }

  openItem(item: StaffNotificationDto): void {
    if (!item.isRead) {
      this.service.markAsRead(item.id).subscribe();
    }
    if (item.actionUrl) {
      const targetUrl =
        item.actionUrl === '/manager/bookings' && item.relatedEntityId
          ? `/manager/bookings?bookingId=${item.relatedEntityId}`
          : item.actionUrl;
      void this.router.navigateByUrl(targetUrl);
    }
  }

  markAllRead(): void {
    if (this.needsHotelSelection() || this.isMarkingAll()) return;
    this.isMarkingAll.set(true);
    this.service.markAllAsRead(this.targetRole(), this.activeHotelId()).subscribe({
      next: () => {
        this.isMarkingAll.set(false);
        this.toastr.success(this.localization.instant('StaffNotif:MarkedAllReadSuccess'));
        this.loadPage(0);
      },
      error: () => {
        this.isMarkingAll.set(false);
      },
    });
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

  getCategoryIcon(cat: StaffNotificationCategory): string {
    switch (cat) {
      case StaffNotificationCategory.Booking:
        return 'fa-calendar-check';
      case StaffNotificationCategory.Payment:
        return 'fa-credit-card';
      case StaffNotificationCategory.Approval:
        return 'fa-clipboard-check';
      case StaffNotificationCategory.RoomAndStay:
        return 'fa-bed';
      case StaffNotificationCategory.ComplaintAndSla:
        return 'fa-triangle-exclamation';
      case StaffNotificationCategory.HotelOperations:
        return 'fa-hotel';
      case StaffNotificationCategory.StaffAndSecurity:
        return 'fa-shield-halved';
      default:
        return 'fa-server';
    }
  }

  private getCategoriesForRole(role: StaffNotificationTargetRole): StaffNotificationCategory[] {
    switch (role) {
      case StaffNotificationTargetRole.Receptionist:
        return [
          StaffNotificationCategory.Booking,
          StaffNotificationCategory.Payment,
          StaffNotificationCategory.Approval,
          StaffNotificationCategory.RoomAndStay,
        ];
      case StaffNotificationTargetRole.HotelManager:
        return [
          StaffNotificationCategory.Approval,
          StaffNotificationCategory.Booking,
          StaffNotificationCategory.ComplaintAndSla,
          StaffNotificationCategory.RoomAndStay,
        ];
      case StaffNotificationTargetRole.TenantAdmin:
        return [
          StaffNotificationCategory.HotelOperations,
          StaffNotificationCategory.StaffAndSecurity,
        ];
      case StaffNotificationTargetRole.SystemAdmin:
        return [
          StaffNotificationCategory.SystemInfrastructure,
          StaffNotificationCategory.StaffAndSecurity,
        ];
      default:
        return [];
    }
  }
}
