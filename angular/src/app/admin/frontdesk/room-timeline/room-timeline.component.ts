import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  effect,
  inject,
  signal,
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterModule } from '@angular/router';
import { toSignal } from '@angular/core/rxjs-interop';
import { LocalizationPipe, LocalizationService, SessionStateService } from '@abp/ng.core';
import { BhLoadingSpinnerComponent } from '../../../shared/components/loading-spinner/bh-loading-spinner.component';
import { BhEmptyStateComponent } from '../../../shared/components/empty-state/bh-empty-state.component';
import {
  BhSearchableSelectComponent,
  SelectOption,
} from '../../../shared/components/searchable-select/bh-searchable-select.component';
import { BhToastrService } from '../../../shared/components/toastr/bh-toastr.service';
import { PropertyContextService } from '../../services/property-context.service';
import { bindRealtimeRefresh } from '../../../shared/services/realtime/realtime-connection.service';
import { RealtimeModules } from '../../../shared/services/realtime/realtime.models';
import {
  BookingStatus,
  FrontdeskRoomRackStatus,
  PaymentStatus,
  RoomAssignmentStatus,
} from '../../services/frontdesk/frontdesk.service';
import {
  FrontdeskTimelineService,
  RoomTimelineAssignmentBarDto,
  RoomTimelineClosureBlockDto,
  RoomTimelineDto,
  RoomTimelineRowDto,
  RoomTimelineTurnoverGapDto,
  RoomTimelineUnassignedBookingDto,
  TimelineTurnoverStatus,
} from '../../services/frontdesk/frontdesk-timeline.service';
import {
  FrontdeskMultiRoomAssignModalComponent,
  MultiRoomModalMode,
} from '../components/frontdesk-multi-room-assign-modal/frontdesk-multi-room-assign-modal.component';
import {
  FrontdeskTimeConflictModalComponent,
  ReassignConflictRequest,
} from '../components/frontdesk-time-conflict-modal/frontdesk-time-conflict-modal.component';
import { FrontdeskAddRoomModalComponent } from '../components/frontdesk-add-room-modal/frontdesk-add-room-modal.component';
import { FrontdeskAlertsRefreshService } from '../services/frontdesk-alerts-refresh.service';

import { BhDatePipe } from '../../../shared/pipes/bh-date.pipe';
export interface TimelineDayColumn {
  isoDate: string;
  dayOfMonth: number;
  monthNumber: number;
  weekdayShort: string;
  isToday: boolean;
  isWeekend: boolean;
}

export interface TimelineBarLayout {
  leftPercent: number;
  widthPercent: number;
  clippedLeft: boolean;
  clippedRight: boolean;
}

export type TimelineKpiHighlightMode = 'rooms' | 'bookings' | 'unassigned' | 'partial' | 'warnings' | 'closures';

export interface TimelinePositionedBar {
  bar: RoomTimelineAssignmentBarDto;
  layout: TimelineBarLayout;
  lane: number;
}

@Component({
  selector: 'bh-room-timeline',
  standalone: true,
  imports: [ BhDatePipe, 
    CommonModule,
    FormsModule,
    RouterModule,
    LocalizationPipe,
    BhLoadingSpinnerComponent,
    BhEmptyStateComponent,
    BhSearchableSelectComponent,
    FrontdeskMultiRoomAssignModalComponent,
    FrontdeskTimeConflictModalComponent,
    FrontdeskAddRoomModalComponent,
  ],
  templateUrl: './room-timeline.component.html',
  styleUrls: ['./room-timeline.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RoomTimelineComponent {
  private readonly route = inject(ActivatedRoute);
  private readonly timelineService = inject(FrontdeskTimelineService);
  private readonly propertyService = inject(PropertyContextService);
  private readonly localization = inject(LocalizationService);
  private readonly sessionState = inject(SessionStateService);
  private readonly toastr = inject(BhToastrService);
  private readonly alertsRefresh = inject(FrontdeskAlertsRefreshService);
  private readonly destroyRef = inject(DestroyRef);
  private kpiHighlightTimer: ReturnType<typeof setTimeout> | null = null;
  readonly addRoomModalOpen = signal<boolean>(false);

  openAddRoomFromDrawer(): void {
    const sel = this.selectedBar();
    if (!sel || sel.bar.bookingStatus !== BookingStatus.CheckedIn) return;
    this.addRoomModalOpen.set(true);
  }

  onRoomAddedFromTimeline(): void {
    this.addRoomModalOpen.set(false);
    this.loadTimeline();
    this.alertsRefresh.triggerRefresh();
  }
  private readonly currentLang = toSignal(this.sessionState.getLanguage$(), { initialValue: 'vi' });

  readonly BookingStatus = BookingStatus;
  readonly PaymentStatus = PaymentStatus;
  readonly RoomAssignmentStatus = RoomAssignmentStatus;
  readonly FrontdeskRoomRackStatus = FrontdeskRoomRackStatus;
  readonly TimelineTurnoverStatus = TimelineTurnoverStatus;

  readonly portalMode: 'frontdesk' | 'manager' =
    this.route.snapshot.data['portalMode'] === 'manager' ? 'manager' : 'frontdesk';

  readonly currentHotelId = this.propertyService.currentHotelId;
  readonly isLoading = signal<boolean>(false);
  readonly timeline = signal<RoomTimelineDto | null>(null);

  // Date window & filter signals
  readonly rangeDays = signal<7 | 14 | 30>(14);
  readonly zoomPercent = signal<number>(100);
  readonly zoomSteps = [100, 150, 200, 250, 300, 400];
  readonly dayColWidthPx = computed<number>(() => Math.round((72 * this.zoomPercent()) / 100));
  readonly startDateIso = signal<string>(this.toIsoDate(this.addDays(new Date(), -1)));
  readonly selectedRoomTypeId = signal<string>('');
  readonly selectedFloor = signal<string>('');
  readonly keyword = signal<string>('');
  readonly includeCompleted = signal<boolean>(true);
  readonly includePendingUnassigned = signal<boolean>(false);
  readonly activeKpiHighlight = signal<TimelineKpiHighlightMode | null>(null);

  toggleKpiHighlight(mode: TimelineKpiHighlightMode): void {
    if (this.kpiHighlightTimer) {
      clearTimeout(this.kpiHighlightTimer);
      this.kpiHighlightTimer = null;
    }

    this.activeKpiHighlight.set(mode);
    this.kpiHighlightTimer = setTimeout(() => {
      this.activeKpiHighlight.set(null);
      this.kpiHighlightTimer = null;
    }, 3500);

    if (typeof document === 'undefined') {
      return;
    }

    const targetId = mode === 'unassigned' ? 'timeline-unassigned-panel' : 'timeline-board-section';
    const el = document.getElementById(targetId);
    el?.scrollIntoView({ behavior: 'smooth', block: 'nearest' });
  }

  isRowHighlighted(row: RoomTimelineRowDto): boolean {
    const mode = this.activeKpiHighlight();
    if (!mode) return false;
    if (mode === 'rooms') return true;
    if (mode === 'bookings') return row.assignments.length > 0;
    if (mode === 'partial') return row.assignments.some(b => b.assignedRoomsCount < b.roomsCount);
    if (mode === 'warnings') {
      return (
        row.turnoverGaps.some(g => g.status !== TimelineTurnoverStatus.Valid) ||
        row.assignments.some(b => b.hasClosureConflict)
      );
    }
    if (mode === 'closures') return row.closures.length > 0;
    return false;
  }

  isBarHighlighted(row: RoomTimelineRowDto, bar: RoomTimelineAssignmentBarDto): boolean {
    const mode = this.activeKpiHighlight();
    if (!mode) return false;
    if (mode === 'bookings') return true;
    if (mode === 'partial') return bar.assignedRoomsCount < bar.roomsCount;
    if (mode === 'warnings') {
      if (bar.hasClosureConflict) return true;
      return row.turnoverGaps.some(
        g =>
          g.status !== TimelineTurnoverStatus.Valid &&
          (g.previousBookingId === bar.bookingId || g.nextBookingId === bar.bookingId)
      );
    }
    return false;
  }

  isBarDimmed(row: RoomTimelineRowDto, bar: RoomTimelineAssignmentBarDto): boolean {
    const mode = this.activeKpiHighlight();
    if (!mode || mode === 'rooms' || mode === 'unassigned') return false;
    return !this.isBarHighlighted(row, bar);
  }

  isClosureHighlighted(): boolean {
    return this.activeKpiHighlight() === 'closures';
  }

  isClosureDimmed(): boolean {
    const mode = this.activeKpiHighlight();
    return mode === 'bookings' || mode === 'partial' || mode === 'warnings';
  }

  isGapHighlighted(gap: RoomTimelineTurnoverGapDto): boolean {
    return this.activeKpiHighlight() === 'warnings' && gap.status !== TimelineTurnoverStatus.Valid;
  }

  isUnassignedCardHighlighted(u: RoomTimelineUnassignedBookingDto): boolean {
    const mode = this.activeKpiHighlight();
    if (mode === 'unassigned') {
      return u.roomAssignmentStatus === RoomAssignmentStatus.Unassigned || u.assignedRoomsCount === 0;
    }
    if (mode === 'partial') {
      return u.roomAssignmentStatus === RoomAssignmentStatus.PartiallyAssigned;
    }
    return false;
  }

  // Drawer selected bar
  readonly selectedBar = signal<{ row: RoomTimelineRowDto; bar: RoomTimelineAssignmentBarDto } | null>(null);

  // Multi-room assign / Reassign modal state
  readonly assignModalOpen = signal<boolean>(false);
  readonly assignModalMode = signal<MultiRoomModalMode>('assign-rooms');
  readonly assignModalBookingId = signal<string>('');
  readonly assignModalBookingCode = signal<string>('');
  readonly assignModalGuestName = signal<string>('');
  readonly assignModalRoomTypeName = signal<string>('');
  readonly assignModalBookingStatus = signal<BookingStatus>(BookingStatus.Confirmed);
  readonly assignModalRoomsCount = signal<number>(1);
  readonly assignModalCurrentRoomIds = signal<string[]>([]);
  readonly assignModalFromRoomId = signal<string | null>(null);
  readonly assignModalFromRoomNumber = signal<string | null>(null);
  readonly assignModalInitialTargetRoomId = signal<string | null>(null);

  // Time conflict simulation modal state
  readonly conflictModalOpen = signal<boolean>(false);
  readonly conflictModalRefreshTick = signal<number>(0);

  // Turnover buffer configuration modal state (Hotel Manager)
  readonly bufferModalOpen = signal<boolean>(false);
  readonly bufferInputMinutes = signal<number>(60);
  readonly bufferConfirmExceed = signal<boolean>(false);
  readonly isSavingBuffer = signal<boolean>(false);

  readonly endDateIso = computed(() => {
    const start = this.parseIsoDate(this.startDateIso());
    return this.toIsoDate(this.addDays(start, this.rangeDays() - 1));
  });

  readonly dayColumns = computed<TimelineDayColumn[]>(() => {
    const lang = this.currentLang() || 'vi';
    const start = this.parseIsoDate(this.startDateIso());
    const days = this.rangeDays();
    const hotelTodayStr = this.timeline()?.hotelToday?.slice(0, 10) || this.toIsoDate(new Date());
    const cols: TimelineDayColumn[] = [];

    const viWeekdays = ['CN', 'T2', 'T3', 'T4', 'T5', 'T6', 'T7'];
    const enWeekdays = ['Sun', 'Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat'];
    const labels = lang.startsWith('en') ? enWeekdays : viWeekdays;

    for (let i = 0; i < days; i++) {
      const d = this.addDays(start, i);
      const iso = this.toIsoDate(d);
      const dow = d.getDay();
      cols.push({
        isoDate: iso,
        dayOfMonth: d.getDate(),
        monthNumber: d.getMonth() + 1,
        weekdayShort: labels[dow],
        isToday: iso === hotelTodayStr,
        isWeekend: dow === 0 || dow === 6,
      });
    }
    return cols;
  });

  readonly roomTypeOptions = computed<SelectOption[]>(() => {
    void this.currentLang();
    const list = this.timeline()?.roomTypes || [];
    return [
      { value: '', label: this.localization.instant('Frontdesk:TimelineFilterAllRoomTypes') },
      ...list.map(rt => ({ value: rt.id, label: rt.name })),
    ];
  });

  readonly floorOptions = computed<SelectOption[]>(() => {
    void this.currentLang();
    const list = this.timeline()?.floors || [];
    return [
      { value: '', label: this.localization.instant('Frontdesk:TimelineFilterAllFloors') },
      ...list.map(f => ({
        value: String(f),
        label: this.localization.instant('Frontdesk:TimelineFloorLabel', String(f)),
      })),
    ];
  });

  readonly bufferExceedsStandardGap = computed(() => {
    const tl = this.timeline();
    if (!tl) return false;
    return this.bufferInputMinutes() > tl.standardGapMinutes;
  });

  constructor() {
    effect(() => {
      const hotelId = this.currentHotelId();
      if (hotelId) {
        this.loadTimeline();
      }
    });

    bindRealtimeRefresh([RealtimeModules.Bookings, RealtimeModules.Rooms, RealtimeModules.StayOperations], () => {
      if (this.currentHotelId()) {
        this.loadTimeline();
      }
    });

    this.destroyRef.onDestroy(() => {
      if (this.kpiHighlightTimer) {
        clearTimeout(this.kpiHighlightTimer);
        this.kpiHighlightTimer = null;
      }
    });
  }

  loadTimeline(): void {
    const hotelId = this.currentHotelId();
    if (!hotelId) return;

    this.isLoading.set(true);
    const floorStr = this.selectedFloor();

    this.timelineService
      .getTimeline({
        hotelId,
        fromDate: this.startDateIso(),
        toDate: this.endDateIso(),
        roomTypeId: this.selectedRoomTypeId() || undefined,
        floor: floorStr !== '' ? Number(floorStr) : undefined,
        keyword: this.keyword().trim() || undefined,
        includeCompleted: this.includeCompleted(),
        includePendingUnassigned: this.includePendingUnassigned(),
      })
      .subscribe({
        next: data => {
          this.timeline.set(data);
          this.isLoading.set(false);
          // Sync open drawer if still present
          const open = this.selectedBar();
          if (open) {
            const matchedRow = data.rooms.find(r => r.roomId === open.row.roomId);
            const matchedBar = matchedRow?.assignments.find(a => a.bookingId === open.bar.bookingId);
            if (matchedRow && matchedBar) {
              this.selectedBar.set({ row: matchedRow, bar: matchedBar });
            } else {
              this.selectedBar.set(null);
            }
          }
        },
        error: err => {
          this.isLoading.set(false);
          this.toastr.error(this.extractErrorMessage(err));
        },
      });
  }

  zoomIn(): void {
    const cur = this.zoomPercent();
    const next = this.zoomSteps.find(s => s > cur);
    if (next) this.zoomPercent.set(next);
  }

  zoomOut(): void {
    const cur = this.zoomPercent();
    const prev = [...this.zoomSteps].reverse().find(s => s < cur);
    if (prev) this.zoomPercent.set(prev);
  }

  resetZoom(): void {
    this.zoomPercent.set(100);
  }

  onTimelineWheel(event: WheelEvent): void {
    if (!event.ctrlKey) return;
    event.preventDefault();
    if (event.deltaY < 0) {
      this.zoomIn();
    } else if (event.deltaY > 0) {
      this.zoomOut();
    }
  }

  setRangeDays(days: 7 | 14 | 30): void {
    this.rangeDays.set(days);
    this.loadTimeline();
  }

  shiftRange(deltaDays: number): void {
    const current = this.parseIsoDate(this.startDateIso());
    this.startDateIso.set(this.toIsoDate(this.addDays(current, deltaDays)));
    this.loadTimeline();
  }

  jumpToToday(): void {
    const todayStr = this.timeline()?.hotelToday?.slice(0, 10) || this.toIsoDate(new Date());
    const today = this.parseIsoDate(todayStr);
    this.startDateIso.set(this.toIsoDate(this.addDays(today, -1)));
    this.loadTimeline();
  }

  onFilterChanged(): void {
    this.loadTimeline();
  }

  resetFilters(): void {
    this.selectedRoomTypeId.set('');
    this.selectedFloor.set('');
    this.keyword.set('');
    this.includeCompleted.set(true);
    this.loadTimeline();
  }

  computeBarLayout(startIso: string, endIso: string): TimelineBarLayout {
    const winStartMs = this.parseIsoDate(this.startDateIso()).getTime();
    const totalMs = this.rangeDays() * 24 * 60 * 60 * 1000;
    const winEndMs = winStartMs + totalMs;

    const rawStartMs = this.parseLocalDateTime(startIso).getTime();
    const rawEndMs = this.parseLocalDateTime(endIso).getTime();

    const clippedLeft = rawStartMs < winStartMs;
    const clippedRight = rawEndMs > winEndMs;

    const clampedStart = Math.max(winStartMs, Math.min(winEndMs, rawStartMs));
    const clampedEnd = Math.max(clampedStart, Math.min(winEndMs, rawEndMs));

    const leftPercent = ((clampedStart - winStartMs) / totalMs) * 100;
    const widthPercent = Math.max(1.2, ((clampedEnd - clampedStart) / totalMs) * 100);

    return { leftPercent, widthPercent, clippedLeft, clippedRight };
  }

  getPositionedBars(row: RoomTimelineRowDto): TimelinePositionedBar[] {
    const items: { bar: RoomTimelineAssignmentBarDto; layout: TimelineBarLayout }[] = [];
    for (const bar of row.assignments) {
      const layout = this.computeBarLayout(bar.plannedCheckInDateTime, bar.plannedCheckOutDateTime);
      if (layout) {
        items.push({ bar, layout });
      }
    }

    items.sort((a, b) => a.layout.leftPercent - b.layout.leftPercent);

    // Minimum visual width in % corresponding to ~56px so short same-day bars never overlap next bar
    const totalTrackPx = Math.max(715, this.dayColumns().length * this.dayColWidthPx());
    const minVisualPercent = (60 / totalTrackPx) * 100;

    const laneEnds: number[] = [];
    const positioned: TimelinePositionedBar[] = [];

    for (const item of items) {
      const start = item.layout.leftPercent;
      const visualEnd = start + Math.max(item.layout.widthPercent, minVisualPercent);
      let assignedLane = laneEnds.findIndex(end => start >= end - 0.05);
      if (assignedLane === -1) {
        assignedLane = laneEnds.length;
        laneEnds.push(visualEnd);
      } else {
        laneEnds[assignedLane] = visualEnd;
      }
      positioned.push({ bar: item.bar, layout: item.layout, lane: assignedLane });
    }

    return positioned;
  }

  getRowTrackMinHeightPx(row: RoomTimelineRowDto): number {
    const bars = this.getPositionedBars(row);
    const maxLane = bars.reduce((max, b) => Math.max(max, b.lane), 0);
    return Math.max(56, (maxLane + 1) * 44 + 14);
  }

  computeClosureLayout(closure: RoomTimelineClosureBlockDto): TimelineBarLayout {
    const endIso = closure.endDate || this.toIsoDate(this.addDays(this.parseIsoDate(this.endDateIso()), 2)) + 'T00:00:00';
    return this.computeBarLayout(closure.startDate, endIso);
  }

  computeGapLeftPercent(gap: RoomTimelineTurnoverGapDto): number {
    const winStartMs = this.parseIsoDate(this.startDateIso()).getTime();
    const totalMs = this.rangeDays() * 24 * 60 * 60 * 1000;
    const midMs =
      (this.parseLocalDateTime(gap.previousCheckOutDateTime).getTime() +
        this.parseLocalDateTime(gap.nextCheckInDateTime).getTime()) /
      2;
    const pct = ((midMs - winStartMs) / totalMs) * 100;
    return Math.max(1, Math.min(99, pct));
  }

  isGapVisibleInWindow(gap: RoomTimelineTurnoverGapDto): boolean {
    const winStartMs = this.parseIsoDate(this.startDateIso()).getTime();
    const totalMs = this.rangeDays() * 24 * 60 * 60 * 1000;
    const midMs =
      (this.parseLocalDateTime(gap.previousCheckOutDateTime).getTime() +
        this.parseLocalDateTime(gap.nextCheckInDateTime).getTime()) /
      2;
    return midMs >= winStartMs && midMs <= winStartMs + totalMs;
  }

  getGapTooltip(gap: RoomTimelineTurnoverGapDto): string {
    if (gap.status === TimelineTurnoverStatus.DirectOverlap) {
      return this.localization.instant('Frontdesk:TimelineTurnoverOverlapTitle', String(Math.abs(gap.gapMinutes)));
    }
    if (gap.status === TimelineTurnoverStatus.InsufficientBuffer) {
      return this.localization.instant(
        'Frontdesk:TimelineTurnoverWarningTitle',
        String(gap.gapMinutes),
        String(gap.requiredBufferMinutes)
      );
    }
    return this.localization.instant(
      'Frontdesk:TimelineTurnoverValidTitle',
      String(gap.gapMinutes),
      String(gap.requiredBufferMinutes)
    );
  }

  getBarStatusClass(bar: RoomTimelineAssignmentBarDto): string {
    if (bar.isHistoricalCompleted) return 'bar-completed';
    switch (bar.bookingStatus) {
      case BookingStatus.CheckedIn:
        return 'bar-checkedin';
      case BookingStatus.Confirmed:
        return 'bar-confirmed';
      default:
        return 'bar-pending';
    }
  }

  getRoomDotClass(rackStatus: FrontdeskRoomRackStatus): string {
    switch (rackStatus) {
      case FrontdeskRoomRackStatus.Ready:
        return 'dot-ready';
      case FrontdeskRoomRackStatus.Reserved:
        return 'dot-reserved';
      case FrontdeskRoomRackStatus.Occupied:
        return 'dot-occupied';
      case FrontdeskRoomRackStatus.NotReady:
        return 'dot-notready';
      default:
        return 'dot-unavailable';
    }
  }

  formatTimeSpan(ts?: string | null): string {
    if (!ts) return '--:--';
    return ts.slice(0, 5);
  }

  openBarDrawer(row: RoomTimelineRowDto, bar: RoomTimelineAssignmentBarDto): void {
    this.selectedBar.set({ row, bar });
  }

  closeDrawer(): void {
    this.selectedBar.set(null);
  }

  openAssignFromQueue(u: RoomTimelineUnassignedBookingDto): void {
    this.assignModalMode.set('assign-rooms');
    this.assignModalBookingId.set(u.bookingId);
    this.assignModalBookingCode.set(u.bookingCode);
    this.assignModalGuestName.set(u.guestFullName);
    this.assignModalRoomTypeName.set(u.roomTypeName);
    this.assignModalBookingStatus.set(u.bookingStatus);
    this.assignModalRoomsCount.set(u.roomsCount);
    this.assignModalCurrentRoomIds.set([...u.assignedRoomIds]);
    this.assignModalFromRoomId.set(null);
    this.assignModalFromRoomNumber.set(null);
    this.assignModalInitialTargetRoomId.set(null);
    this.assignModalOpen.set(true);
  }

  openManageRoomsFromDrawer(): void {
    const sel = this.selectedBar();
    if (!sel) return;
    this.assignModalMode.set('assign-rooms');
    this.assignModalBookingId.set(sel.bar.bookingId);
    this.assignModalBookingCode.set(sel.bar.bookingCode);
    this.assignModalGuestName.set(sel.bar.guestFullName);
    this.assignModalRoomTypeName.set(sel.bar.roomTypeName);
    this.assignModalBookingStatus.set(sel.bar.bookingStatus);
    this.assignModalRoomsCount.set(sel.bar.roomsCount);
    this.assignModalCurrentRoomIds.set([...sel.bar.assignedRoomIds]);
    this.assignModalFromRoomId.set(null);
    this.assignModalFromRoomNumber.set(null);
    this.assignModalInitialTargetRoomId.set(null);
    this.assignModalOpen.set(true);
  }

  openReassignFromDrawer(roomId: string, roomNumber: string): void {
    const sel = this.selectedBar();
    if (!sel) return;
    this.assignModalMode.set('reassign-room');
    this.assignModalBookingId.set(sel.bar.bookingId);
    this.assignModalBookingCode.set(sel.bar.bookingCode);
    this.assignModalGuestName.set(sel.bar.guestFullName);
    this.assignModalRoomTypeName.set(sel.bar.roomTypeName);
    this.assignModalBookingStatus.set(sel.bar.bookingStatus);
    this.assignModalRoomsCount.set(sel.bar.roomsCount);
    this.assignModalCurrentRoomIds.set([...sel.bar.assignedRoomIds]);
    this.assignModalFromRoomId.set(roomId);
    this.assignModalFromRoomNumber.set(roomNumber);
    this.assignModalInitialTargetRoomId.set(null);
    this.assignModalOpen.set(true);
  }

  openTimeConflictModal(): void {
    if (!this.selectedBar()) return;
    this.conflictModalOpen.set(true);
  }

  onReassignConflictBooking(req: ReassignConflictRequest): void {
    this.assignModalMode.set('reassign-room');
    this.assignModalBookingId.set(req.bookingId);
    this.assignModalBookingCode.set(req.bookingCode);
    this.assignModalGuestName.set(req.guestName);
    this.assignModalRoomTypeName.set(this.selectedBar()?.bar.roomTypeName || '');
    this.assignModalBookingStatus.set(req.bookingStatus as BookingStatus);
    this.assignModalRoomsCount.set(1);
    this.assignModalCurrentRoomIds.set([req.fromRoomId]);
    this.assignModalFromRoomId.set(req.fromRoomId);
    this.assignModalFromRoomNumber.set(req.fromRoomNumber);
    this.assignModalInitialTargetRoomId.set(req.suggestedRoomId || null);
    this.assignModalOpen.set(true);
  }

  onAssignModalSaved(): void {
    this.assignModalOpen.set(false);
    this.loadTimeline();
    if (this.conflictModalOpen()) {
      this.conflictModalRefreshTick.update(v => v + 1);
    }
  }

  // Turnover Buffer configuration modal (Hotel Manager)
  openBufferModal(): void {
    const tl = this.timeline();
    if (!tl || !tl.canEditTurnoverBuffer) return;
    this.bufferInputMinutes.set(tl.turnoverBufferMinutes);
    this.bufferConfirmExceed.set(false);
    this.bufferModalOpen.set(true);
  }

  saveTurnoverBuffer(): void {
    const hotelId = this.currentHotelId();
    if (!hotelId || this.isSavingBuffer()) return;
    const mins = Number(this.bufferInputMinutes());
    if (isNaN(mins) || mins < 0 || mins > 240) {
      this.toastr.error(this.localization.instant('BookingHotel:TurnoverBufferOutOfRange'));
      return;
    }
    if (this.bufferExceedsStandardGap() && !this.bufferConfirmExceed()) {
      return;
    }

    this.isSavingBuffer.set(true);
    this.timelineService
      .updateTurnoverBuffer({
        hotelId,
        turnoverBufferMinutes: mins,
        confirmExceedStandardGap: this.bufferConfirmExceed(),
      })
      .subscribe({
        next: res => {
          this.isSavingBuffer.set(false);
          this.bufferModalOpen.set(false);
          this.toastr.success(
            this.localization.instant('Frontdesk:BufferSaveSuccess', String(res.turnoverBufferMinutes))
          );
          this.loadTimeline();
        },
        error: err => {
          this.isSavingBuffer.set(false);
          this.toastr.error(this.extractErrorMessage(err));
        },
      });
  }

  private parseIsoDate(iso: string): Date {
    const [y, m, d] = iso.slice(0, 10).split('-').map(Number);
    return new Date(y, m - 1, d, 0, 0, 0);
  }

  private parseLocalDateTime(iso: string): Date {
    const match = iso.match(/^(\d{4})-(\d{2})-(\d{2})(?:T(\d{2}):(\d{2})(?::(\d{2}))?)?/);
    if (match) {
      return new Date(
        Number(match[1]),
        Number(match[2]) - 1,
        Number(match[3]),
        Number(match[4] || 0),
        Number(match[5] || 0),
        Number(match[6] || 0)
      );
    }
    return new Date(iso);
  }

  private addDays(d: Date, delta: number): Date {
    const copy = new Date(d.getFullYear(), d.getMonth(), d.getDate());
    copy.setDate(copy.getDate() + delta);
    return copy;
  }

  private toIsoDate(d: Date): string {
    const pad = (n: number) => String(n).padStart(2, '0');
    return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`;
  }

  private extractErrorMessage(err: any): string {
    const code = err?.error?.error?.code;
    if (code) {
      const translated = this.localization.instant(code);
      if (translated && translated !== code) {
        return translated;
      }
    }
    return (
      err?.error?.error?.message ||
      err?.message ||
      this.localization.instant('Frontdesk:LoadError')
    );
  }
}
