import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  inject,
  signal,
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router, RouterModule } from '@angular/router';
import { LocalizationPipe, LocalizationService, PermissionService } from '@abp/ng.core';
import { BhDataTableComponent } from '../../../shared/components/data-table/bh-data-table.component';
import { BhStatusBadgeComponent } from '../../../shared/components/status-badge/bh-status-badge.component';
import { BhEmptyStateComponent } from '../../../shared/components/empty-state/bh-empty-state.component';
import { BhLoadingSpinnerComponent } from '../../../shared/components/loading-spinner/bh-loading-spinner.component';
import { BhModalComponent } from '../../../shared/components/modal/bh-modal.component';
import {
  BhSearchableSelectComponent,
  SelectOption,
} from '../../../shared/components/searchable-select/bh-searchable-select.component';
import { BhDateInputComponent } from '../../../shared/components/date-input/bh-date-input.component';
import { BhToastrService } from '../../../shared/components/toastr/bh-toastr.service';
import {
  BhDataTableColumn,
  BhModalConfig,
  BhPageChangeEvent,
  BhPaginationState,
  StatusBadgeVariant,
} from '../../../shared/models/ui-models';
import { PropertyContextService } from '../../services/property-context.service';
import { bindRealtimeRefresh } from '../../../shared/services/realtime/realtime-connection.service';
import { RealtimeModules } from '../../../shared/services/realtime/realtime.models';
import { FrontdeskExtendStayModalComponent } from '../components/frontdesk-extend-stay-modal/frontdesk-extend-stay-modal.component';
import {
  FrontdeskCheckoutModalComponent,
  FrontdeskCheckoutTarget,
} from '../components/frontdesk-checkout-modal/frontdesk-checkout-modal.component';
import { FrontdeskAddRoomModalComponent } from '../components/frontdesk-add-room-modal/frontdesk-add-room-modal.component';
import { FrontdeskAlertsRefreshService } from '../services/frontdesk-alerts-refresh.service';
import {
  BookingStatus,
  FrontdeskAvailableRoomDto,
  FrontdeskReservationListItemDto,
  FrontdeskRoomRackDto,
  FrontdeskRoomRackItemDto,
  FrontdeskRoomRackStatus,
  FrontdeskService,
  RoomAssignmentStatus,
} from '../../services/frontdesk/frontdesk.service';

import { BhDatePipe } from '../../../shared/pipes/bh-date.pipe';
@Component({
  selector: 'bh-room-rack',
  standalone: true,
  imports: [
    BhDatePipe,
    CommonModule,
    FormsModule,
    RouterModule,
    LocalizationPipe,
    BhDataTableComponent,
    BhStatusBadgeComponent,
    BhEmptyStateComponent,
    BhLoadingSpinnerComponent,
    BhModalComponent,
    BhSearchableSelectComponent,
    BhDateInputComponent,
    FrontdeskExtendStayModalComponent,
    FrontdeskCheckoutModalComponent,
    FrontdeskAddRoomModalComponent,
  ],
  templateUrl: './room-rack.component.html',
  styleUrls: ['./room-rack.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RoomRackComponent {
  readonly propertyService = inject(PropertyContextService);
  private frontdeskService = inject(FrontdeskService);
  private permissionService = inject(PermissionService);
  private toastr = inject(BhToastrService);
  private localization = inject(LocalizationService);
  private router = inject(Router);
  private alertsRefresh = inject(FrontdeskAlertsRefreshService);

  readonly isAddRoomModalOpen = signal<boolean>(false);
  readonly addRoomTarget = signal<{
    id: string;
    bookingCode: string;
    guestFullName: string;
    checkOutDate: string;
  } | null>(null);

  openAddRoomModal(room: FrontdeskRoomRackItemDto): void {
    const b = room.currentBooking;
    if (!b || b.bookingStatus !== BookingStatus.CheckedIn) return;
    this.addRoomTarget.set({
      id: b.bookingId,
      bookingCode: b.bookingCode,
      guestFullName: b.guestFullName,
      checkOutDate: b.checkOutDate,
    });
    this.isAddRoomModalOpen.set(true);
  }

  onRoomAdded(): void {
    this.isAddRoomModalOpen.set(false);
    const hotelId = this.propertyService.currentHotelId();
    if (hotelId) {
      this.loadRooms(hotelId);
    }
    this.alertsRefresh.triggerRefresh();
  }

  readonly RackStatus = FrontdeskRoomRackStatus;
  readonly BookingStatus = BookingStatus;

  readonly viewMode = signal<'grid' | 'table'>('grid');
  readonly groupBy = signal<'floor' | 'roomType'>('floor');
  readonly selectedFloor = signal<number | null>(null);
  readonly selectedStatus = signal<FrontdeskRoomRackStatus | null>(null);
  readonly searchQuery = signal<string>('');
  readonly isLoading = signal<boolean>(false);

  readonly currentPage = signal<number>(1);
  readonly pageSize = signal<number>(12);

  readonly rackData = signal<FrontdeskRoomRackDto | null>(null);
  readonly selectedRoom = signal<FrontdeskRoomRackItemDto | null>(null);
  readonly unassignedBookings = signal<FrontdeskReservationListItemDto[]>([]);
  readonly isLoadingUnassigned = signal<boolean>(false);
  readonly assigningBookingId = signal<string | null>(null);

  // Change Room Modal (for a room with an active booking)
  readonly isChangeRoomModalOpen = signal<boolean>(false);
  readonly isChangingRoom = signal<boolean>(false);
  readonly isLoadingAvailableRooms = signal<boolean>(false);
  readonly availableRoomsForChange = signal<FrontdeskAvailableRoomDto[]>([]);
  readonly selectedNewRoomId = signal<string>('');

  // Extend Stay Modal (RM-017)
  readonly isExtendStayModalOpen = signal<boolean>(false);
  readonly extendStayTarget = signal<{
    id: string;
    bookingCode: string;
    guestFullName: string;
    checkOutDate: string;
  } | null>(null);

  // Check-out Modal (RM-017)
  readonly isCheckOutModalOpen = signal<boolean>(false);
  readonly checkOutTarget = signal<FrontdeskCheckoutTarget | null>(null);

  // Mark No-Show Modal
  readonly isNoShowModalOpen = signal<boolean>(false);
  readonly isMarkingNoShow = signal<boolean>(false);
  readonly noShowReason = signal<string>('');

  // Emergency Room Closure Modal (Receptionist)
  readonly isEmergencyModalOpen = signal<boolean>(false);
  readonly isSubmittingEmergency = signal<boolean>(false);
  readonly emergencyReason = signal<string>('');
  readonly emergencyDescription = signal<string>('');
  readonly emergencyEstimatedDate = signal<string>('');
  readonly emergencyAlternativeRoomId = signal<string>('');
  readonly isLoadingEmergencyRooms = signal<boolean>(false);
  readonly emergencyAvailableRooms = signal<FrontdeskAvailableRoomDto[]>([]);

  readonly emergencyReasonPresets = [
    'Vỡ đường ống nước / rò rỉ',
    'Sự cố điện / chập cháy',
    'Hỏng điều hòa nghiêm trọng',
    'Hư hại nội thất / kính vỡ',
    'Sự cố an toàn khẩn cấp',
  ];

  readonly emergencyModalConfig: BhModalConfig = {
    titleKey: 'Dừng phòng khẩn cấp',
    confirmTextKey: 'Xác nhận dừng phòng',
    cancelTextKey: 'Common:Cancel',
    confirmVariant: 'danger',
    size: 'lg',
    iconClass: 'fa-solid fa-triangle-exclamation',
  };

  // Reopen Room Modal (Receptionist)
  readonly isReopenModalOpen = signal<boolean>(false);
  readonly isReopeningRoom = signal<boolean>(false);
  readonly reopenTarget = signal<FrontdeskRoomRackItemDto | null>(null);
  readonly reopenNote = signal<string>('');

  readonly reopenModalConfig: BhModalConfig = {
    titleKey: 'Frontdesk:ReopenRoomModalTitle',
    confirmTextKey: 'Frontdesk:ReopenRoomConfirmBtn',
    cancelTextKey: 'Common:Cancel',
    confirmVariant: 'primary',
    size: 'md',
    iconClass: 'fa-solid fa-rotate-left',
  };

  readonly emergencyRoomOptions = computed<SelectOption[]>(() => [
    {
      value: '',
      label: 'Chưa chuyển phòng ngay (Quản lý xử lý sau)',
      sublabel: 'Phòng vẫn được dừng ngay lập tức và gửi cảnh báo cho Quản lý',
    },
    ...this.emergencyAvailableRooms().map(r => ({
      value: r.roomId,
      label: `Phòng ${r.roomNumber} (${r.roomTypeName})`,
      sublabel: this.localization.instant('RoomRack:FloorX', String(r.floor)),
    })),
  ]);

  readonly todayIso = (() => {
    const now = new Date();
    return `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}-${String(now.getDate()).padStart(2, '0')}`;
  })();

  readonly noShowModalConfig: BhModalConfig = {
    titleKey: 'Frontdesk:MarkNoShowTitle',
    confirmTextKey: 'Frontdesk:ActionMarkNoShow',
    cancelTextKey: 'Common:Cancel',
    confirmVariant: 'danger',
    size: 'md',
    iconClass: 'fa-solid fa-user-slash',
  };

  readonly changeRoomModalConfig: BhModalConfig = {
    titleKey: 'Frontdesk:AssignRoomModalTitle',
    confirmTextKey: 'Common:Save',
    cancelTextKey: 'Common:Cancel',
    confirmVariant: 'primary',
    size: 'md',
    iconClass: 'fa-solid fa-key',
  };

  readonly changeRoomOptions = computed<SelectOption[]>(() =>
    this.availableRoomsForChange().map(r => ({
      value: r.roomId,
      label: `${r.roomNumber} (${r.roomTypeName})`,
      sublabel: this.localization.instant('RoomRack:FloorX', String(r.floor)),
    })),
  );

  readonly tableColumns: BhDataTableColumn<FrontdeskRoomRackItemDto>[] = [
    { field: 'roomNumber', headerKey: 'Approvals:RoomNumber', sortable: true },
    { field: 'roomTypeName', headerKey: 'RoomRack:ColRoomType', sortable: true },
    { field: 'floor', headerKey: 'RoomRack:Floor', sortable: true },
    { field: 'rackStatus', headerKey: 'Common:Status', sortable: true },
    { field: 'guestName', headerKey: 'RoomRack:Guest' },
    { field: 'actions', headerKey: 'Common:Actions', align: 'right' },
  ];

  readonly floors = computed<number[]>(() => this.rackData()?.floors ?? []);
  readonly allRooms = computed<FrontdeskRoomRackItemDto[]>(() => this.rackData()?.rooms ?? []);

  readonly filteredRooms = computed(() => {
    let list = this.allRooms();
    const floor = this.selectedFloor();
    const status = this.selectedStatus();
    const q = this.searchQuery().trim().toLowerCase();

    if (floor !== null) {
      list = list.filter(r => r.floor === floor);
    }
    if (status !== null) {
      list = list.filter(r => r.rackStatus === status);
    }
    if (q) {
      list = list.filter(
        r =>
          r.roomNumber.toLowerCase().includes(q) ||
          r.roomTypeName.toLowerCase().includes(q) ||
          (r.currentBooking?.guestFullName?.toLowerCase().includes(q) ?? false) ||
          (r.currentBooking?.bookingCode?.toLowerCase().includes(q) ?? false),
      );
    }
    return list;
  });

  readonly paginatedRooms = computed(() => {
    const list = this.filteredRooms();
    const start = (this.currentPage() - 1) * this.pageSize();
    return list.slice(start, start + this.pageSize());
  });

  readonly groupedRooms = computed(() => {
    const list = this.filteredRooms();
    const mode = this.groupBy();
    const map = new Map<
      string,
      {
        key: string;
        title: string;
        rooms: FrontdeskRoomRackItemDto[];
        readyCount: number;
        occupiedCount: number;
      }
    >();

    for (const room of list) {
      const key =
        mode === 'floor' ? `floor_${room.floor}` : `rt_${room.roomTypeId || room.roomTypeName}`;
      const title =
        mode === 'floor'
          ? this.localization.instant('RoomRack:FloorX', String(room.floor))
          : room.roomTypeName || '—';

      let group = map.get(key);
      if (!group) {
        group = { key, title, rooms: [], readyCount: 0, occupiedCount: 0 };
        map.set(key, group);
      }
      group.rooms.push(room);
      if (room.rackStatus === FrontdeskRoomRackStatus.Ready) group.readyCount++;
      if (room.rackStatus === FrontdeskRoomRackStatus.Occupied) group.occupiedCount++;
    }

    const groups = Array.from(map.values());
    if (mode === 'floor') {
      groups.sort((a, b) => (a.rooms[0]?.floor ?? 0) - (b.rooms[0]?.floor ?? 0));
    } else {
      groups.sort((a, b) => a.title.localeCompare(b.title));
    }
    return groups;
  });

  readonly pagination = computed<BhPaginationState>(() => ({
    currentPage: this.currentPage(),
    pageSize: this.pageSize(),
    totalCount: this.filteredRooms().length,
  }));

  readonly hasActiveFilters = computed(
    () =>
      this.selectedFloor() !== null ||
      this.selectedStatus() !== null ||
      this.searchQuery().trim().length > 0,
  );

  readonly counts = computed(() => {
    const d = this.rackData();
    return {
      total: d?.totalRooms ?? 0,
      ready: d?.readyCount ?? 0,
      reserved: d?.reservedCount ?? 0,
      occupied: d?.occupiedCount ?? 0,
      notReady: d?.notReadyCount ?? 0,
      unavailable: d?.unavailableCount ?? 0,
    };
  });

  constructor() {
    bindRealtimeRefresh(
      [RealtimeModules.Rooms, RealtimeModules.StayOperations, RealtimeModules.Bookings],
      () => {
        const hotelId = this.propertyService.currentHotelId();
        if (hotelId) {
          this.loadRooms(hotelId);
        }
      },
    );
    effect(() => {
      const hotelId = this.propertyService.currentHotelId();
      if (hotelId) {
        this.loadRooms(hotelId);
      } else {
        this.rackData.set(null);
      }
    });
  }

  loadRooms(hotelId?: string | null): void {
    const targetHotelId = hotelId ?? this.propertyService.currentHotelId();
    if (!targetHotelId) {
      this.rackData.set(null);
      return;
    }

    this.isLoading.set(true);
    this.frontdeskService.getRoomRack({ hotelId: targetHotelId }).subscribe({
      next: res => {
        this.rackData.set(res);
        this.currentPage.set(1);
        this.isLoading.set(false);
        const cur = this.selectedRoom();
        if (cur) {
          this.selectedRoom.set(res.rooms.find(r => r.roomId === cur.roomId) ?? null);
        }
      },
      error: err => {
        this.rackData.set(null);
        this.isLoading.set(false);
        this.toastr.error(
          err?.error?.error?.message || this.localization.instant('RoomRack:LoadError'),
          this.localization.instant('Toastr:Error'),
        );
      },
    });
  }

  toggleViewMode(mode: 'grid' | 'table'): void {
    this.viewMode.set(mode);
  }

  setGroupBy(mode: 'roomType' | 'floor'): void {
    this.groupBy.set(mode);
  }

  setFloorFilter(floor: number | null): void {
    this.selectedFloor.set(floor);
    this.currentPage.set(1);
  }

  setStatusFilter(status: FrontdeskRoomRackStatus | null): void {
    this.selectedStatus.set(this.selectedStatus() === status ? null : status);
    this.currentPage.set(1);
  }

  onSearchChange(query: string): void {
    this.searchQuery.set(query);
    this.currentPage.set(1);
  }

  resetFilters(): void {
    this.selectedFloor.set(null);
    this.selectedStatus.set(null);
    this.searchQuery.set('');
    this.currentPage.set(1);
  }

  onPageChange(event: BhPageChangeEvent): void {
    this.currentPage.set(event.page);
    this.pageSize.set(event.pageSize);
  }

  openRoomDetail(room: FrontdeskRoomRackItemDto): void {
    this.selectedRoom.set(room);
    this.unassignedBookings.set([]);

    const hotelId = this.propertyService.currentHotelId();
    if (hotelId && room.rackStatus === FrontdeskRoomRackStatus.Ready) {
      this.loadUnassignedBookingsForRoom(hotelId, room);
    }
  }

  private loadUnassignedBookingsForRoom(hotelId: string, room: FrontdeskRoomRackItemDto): void {
    this.isLoadingUnassigned.set(true);
    this.frontdeskService
      .getReservations({
        hotelId,
        roomAssignmentStatus: RoomAssignmentStatus.Unassigned,
        skipCount: 0,
        maxResultCount: 30,
      })
      .subscribe({
        next: res => {
          const matching = (res.items || []).filter(
            b =>
              (b.bookingStatus === BookingStatus.Confirmed ||
                b.bookingStatus === BookingStatus.PendingConfirmation) &&
              (!b.roomTypeId || b.roomTypeId === room.roomTypeId),
          );
          this.unassignedBookings.set(matching);
          this.isLoadingUnassigned.set(false);
        },
        error: () => {
          this.unassignedBookings.set([]);
          this.isLoadingUnassigned.set(false);
        },
      });
  }

  assignBookingToSelectedRoom(booking: FrontdeskReservationListItemDto): void {
    const room = this.selectedRoom();
    const hotelId = this.propertyService.currentHotelId();
    if (!room || !hotelId || this.assigningBookingId()) return;

    this.assigningBookingId.set(booking.id);
    this.frontdeskService.assignRoom(booking.id, hotelId, room.roomId).subscribe({
      next: () => {
        this.assigningBookingId.set(null);
        this.toastr.success(this.localization.instant('Frontdesk:AssignRoomSuccess'));
        this.loadRooms(hotelId);
      },
      error: err => {
        this.assigningBookingId.set(null);
        this.toastr.error(
          err?.error?.error?.message || this.localization.instant('Frontdesk:LoadError'),
          this.localization.instant('Toastr:Error'),
        );
      },
    });
  }

  closeRoomDetail(): void {
    this.selectedRoom.set(null);
    this.unassignedBookings.set([]);
  }

  canChangeRoom(bookingStatus: BookingStatus): boolean {
    return (
      bookingStatus === BookingStatus.PendingConfirmation ||
      bookingStatus === BookingStatus.Confirmed ||
      bookingStatus === BookingStatus.CheckedIn
    );
  }

  canExtendStay(room: FrontdeskRoomRackItemDto): boolean {
    if (room.currentBooking?.bookingStatus !== BookingStatus.CheckedIn) return false;
    return this.permissionService.getGrantedPolicy('BookingHotel.Bookings.ExtendStay');
  }

  openExtendStayModal(targetRoom?: FrontdeskRoomRackItemDto): void {
    const room = targetRoom ?? this.selectedRoom();
    const booking = room?.currentBooking;
    if (!room || !booking) return;

    this.extendStayTarget.set({
      id: booking.bookingId,
      bookingCode: booking.bookingCode,
      guestFullName: booking.guestFullName,
      checkOutDate: booking.checkOutDate,
    });
    this.isExtendStayModalOpen.set(true);
  }

  onStayExtended(): void {
    this.isExtendStayModalOpen.set(false);
    this.loadRooms();
  }

  onOpenConflictBooking(conflictBookingId: string): void {
    this.isExtendStayModalOpen.set(false);
    this.goToReservation(conflictBookingId);
  }

  openCheckOutModal(targetRoom?: FrontdeskRoomRackItemDto): void {
    const room = targetRoom ?? this.selectedRoom();
    const booking = room?.currentBooking;
    if (!room || !booking) return;

    this.checkOutTarget.set({
      id: booking.bookingId,
      bookingCode: booking.bookingCode,
      guestFullName: booking.guestFullName,
      assignedRoomNumber: room.roomNumber,
      checkOutDate: booking.checkOutDate,
      totalAmount: booking.totalAmount,
      totalPaidAmount: booking.totalPaidAmount ?? 0,
      outstandingAmount: booking.outstandingAmount ?? 0,
      paymentStatus: booking.paymentStatus,
    });
    this.isCheckOutModalOpen.set(true);
  }

  onCheckedOut(): void {
    this.isCheckOutModalOpen.set(false);
    this.selectedRoom.set(null);
    this.loadRooms();
  }

  onCollectPaymentFromCheckout(bookingId: string): void {
    this.isCheckOutModalOpen.set(false);
    this.router.navigate(['/frontdesk/reservations'], {
      queryParams: { bookingId, collectPayment: '1' },
    });
  }

  openChangeRoomModal(targetRoom?: FrontdeskRoomRackItemDto): void {
    const room = targetRoom ?? this.selectedRoom();
    const booking = room?.currentBooking;
    const hotelId = this.propertyService.currentHotelId();
    if (!room || !booking || !hotelId) return;

    if (targetRoom) {
      this.selectedRoom.set(targetRoom);
    }

    this.availableRoomsForChange.set([]);
    this.selectedNewRoomId.set('');
    this.isLoadingAvailableRooms.set(true);
    this.isChangeRoomModalOpen.set(true);

    this.frontdeskService
      .getAvailableRooms(
        booking.bookingId,
        hotelId,
        booking.bookingStatus === BookingStatus.CheckedIn,
        room.roomId,
      )
      .subscribe({
        next: rooms => {
          const filtered = (rooms || []).filter(r => r.roomId !== room.roomId);
          this.availableRoomsForChange.set(filtered);
          if (filtered.length > 0) {
            this.selectedNewRoomId.set(filtered[0].roomId);
          }
          this.isLoadingAvailableRooms.set(false);
        },
        error: err => {
          this.isLoadingAvailableRooms.set(false);
          this.toastr.error(
            err?.error?.error?.message || this.localization.instant('Frontdesk:LoadError'),
            this.localization.instant('Toastr:Error'),
          );
        },
      });
  }

  submitChangeRoom(): void {
    const room = this.selectedRoom();
    const booking = room?.currentBooking;
    const hotelId = this.propertyService.currentHotelId();
    const newRoomId = this.selectedNewRoomId();
    if (!room || !booking || !hotelId || !newRoomId || this.isChangingRoom()) return;

    this.isChangingRoom.set(true);
    this.frontdeskService
      .reassignRoom(booking.bookingId, {
        hotelId,
        fromRoomId: room.roomId,
        toRoomId: newRoomId,
      })
      .subscribe({
        next: () => {
          this.isChangingRoom.set(false);
          this.isChangeRoomModalOpen.set(false);
          this.toastr.success(this.localization.instant('Frontdesk:AssignRoomSuccess'));
          this.selectedRoom.set(null);
          this.loadRooms(hotelId);
        },
        error: err => {
          this.isChangingRoom.set(false);
          this.toastr.error(
            err?.error?.error?.message || this.localization.instant('Frontdesk:LoadError'),
            this.localization.instant('Toastr:Error'),
          );
        },
      });
  }

  goToReservationsList(): void {
    this.router.navigate(['/frontdesk/reservations']);
  }

  canCheckInNow(checkInDate: string, checkOutDate: string): boolean {
    const now = new Date();
    const todayIso = `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}-${String(now.getDate()).padStart(2, '0')}`;
    const ci = (checkInDate || '').split('T')[0];
    const co = (checkOutDate || '').split('T')[0];
    if (!ci || !co) return false;
    return todayIso >= ci && todayIso < co;
  }

  isCheckInExpired(checkOutDate: string): boolean {
    const now = new Date();
    const todayIso = `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}-${String(now.getDate()).padStart(2, '0')}`;
    const co = (checkOutDate || '').split('T')[0];
    if (!co) return false;
    return todayIso >= co;
  }

  canMarkNoShow(bookingStatus: BookingStatus, checkInDate: string): boolean {
    if (bookingStatus !== BookingStatus.Confirmed) return false;
    const now = new Date();
    const todayIso = `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}-${String(now.getDate()).padStart(2, '0')}`;
    const ci = (checkInDate || '').split('T')[0];
    if (!ci) return false;
    return todayIso >= ci;
  }

  openNoShowModal(): void {
    this.noShowReason.set('');
    this.isNoShowModalOpen.set(true);
  }

  canTriggerEmergencyClosure(room: FrontdeskRoomRackItemDto | null): boolean {
    return !!room && room.operationalStatus !== 3; // 3 = OutOfService
  }

  canReopenRoom(room: FrontdeskRoomRackItemDto | null): boolean {
    return (
      !!room &&
      (room.operationalStatus === 2 || room.operationalStatus === 3 || room.occupancyStatus === 4)
    );
  }

  openReopenRoomModal(room: FrontdeskRoomRackItemDto): void {
    if (!this.canReopenRoom(room)) return;
    this.reopenTarget.set(room);
    this.reopenNote.set('');
    this.isReopenModalOpen.set(true);
  }

  submitReopenRoom(): void {
    const room = this.reopenTarget();
    const hotelId = this.propertyService.currentHotelId();
    if (!room || !hotelId || this.isReopeningRoom()) return;

    this.isReopeningRoom.set(true);
    this.frontdeskService
      .reopenRoom({
        hotelId,
        roomId: room.roomId,
        recoveryNote: this.reopenNote().trim() || null,
      })
      .subscribe({
        next: res => {
          this.isReopeningRoom.set(false);
          this.isReopenModalOpen.set(false);
          this.reopenTarget.set(null);
          if (this.selectedRoom()?.roomId === room.roomId) {
            this.selectedRoom.set(null);
          }
          this.toastr.success(
            this.localization.instant('Frontdesk:ReopenRoomSuccess', res.roomNumber),
            this.localization.instant('Toastr:Success'),
          );
          this.loadRooms(hotelId);
          this.alertsRefresh.triggerRefresh();
        },
        error: err => {
          this.isReopeningRoom.set(false);
          this.toastr.error(
            err?.error?.error?.message || this.localization.instant('Frontdesk:ReopenRoomFailed'),
            this.localization.instant('Toastr:Error'),
          );
        },
      });
  }

  openEmergencyClosureModal(room: FrontdeskRoomRackItemDto): void {
    if (!this.canTriggerEmergencyClosure(room)) return;
    this.emergencyReason.set('');
    this.emergencyDescription.set('');
    this.emergencyEstimatedDate.set('');
    this.emergencyAlternativeRoomId.set('');
    this.emergencyAvailableRooms.set([]);
    this.isEmergencyModalOpen.set(true);

    const booking = room.currentBooking;
    const hotelId = this.propertyService.currentHotelId();
    if (booking && hotelId) {
      this.isLoadingEmergencyRooms.set(true);
      this.frontdeskService
        .getAvailableRooms(
          booking.bookingId,
          hotelId,
          booking.bookingStatus === BookingStatus.CheckedIn,
          room.roomId,
        )
        .subscribe({
          next: rooms => {
            this.emergencyAvailableRooms.set(rooms);
            this.isLoadingEmergencyRooms.set(false);
          },
          error: () => {
            this.emergencyAvailableRooms.set([]);
            this.isLoadingEmergencyRooms.set(false);
          },
        });
    }
  }

  selectEmergencyPreset(preset: string): void {
    this.emergencyReason.set(preset);
  }

  submitEmergencyClosure(): void {
    const room = this.selectedRoom();
    const hotelId = this.propertyService.currentHotelId();
    if (!room || !hotelId || this.isSubmittingEmergency()) return;

    const reason = this.emergencyReason().trim();
    const description = this.emergencyDescription().trim();
    if (!reason) {
      this.toastr.warning('Vui lòng nhập hoặc chọn lý do sự cố khẩn cấp.', this.localization.instant('Toastr:Warning'));
      return;
    }
    if (!description) {
      this.toastr.warning('Vui lòng mô tả chi tiết sự cố để Quản lý nắm thông tin.', this.localization.instant('Toastr:Warning'));
      return;
    }

    const estDate = this.emergencyEstimatedDate().trim();
    const altRoomId = this.emergencyAlternativeRoomId().trim();

    this.isSubmittingEmergency.set(true);
    this.frontdeskService
      .emergencyCloseRoom({
        hotelId,
        roomId: room.roomId,
        reason,
        incidentDescription: description,
        estimatedRecoveryTime: estDate ? `${estDate}T18:00:00` : null,
        alternativeRoomId: altRoomId || null,
      })
      .subscribe({
        next: res => {
          this.isSubmittingEmergency.set(false);
          this.isEmergencyModalOpen.set(false);
          this.selectedRoom.set(null);

          let msg = `Đã dừng phòng ${res.roomNumber} khẩn cấp và gửi cảnh báo cho Quản lý.`;
          if (res.reassignedImmediately && res.reassignedToRoomNumber) {
            msg = `Đã dừng phòng ${res.roomNumber} và chuyển khách (${res.reassignedBookingCode}) sang phòng ${res.reassignedToRoomNumber}.`;
          }
          this.toastr.success(msg, this.localization.instant('Toastr:Success'));
          this.loadRooms(hotelId);
          this.alertsRefresh.triggerRefresh();
        },
        error: err => {
          this.isSubmittingEmergency.set(false);
          this.toastr.error(
            err?.error?.error?.message || 'Không thể thực hiện dừng phòng khẩn cấp.',
            this.localization.instant('Toastr:Error'),
          );
        },
      });
  }

  submitMarkNoShow(): void {
    const room = this.selectedRoom();
    const booking = room?.currentBooking;
    const hotelId = this.propertyService.currentHotelId();
    if (!room || !booking || !hotelId || this.isMarkingNoShow()) return;

    this.isMarkingNoShow.set(true);
    this.frontdeskService
      .markNoShow(booking.bookingId, hotelId, this.noShowReason().trim() || undefined)
      .subscribe({
        next: () => {
          this.isMarkingNoShow.set(false);
          this.isNoShowModalOpen.set(false);
          this.selectedRoom.set(null);
          this.toastr.success(
            this.localization.instant('Frontdesk:MarkNoShowSuccess'),
            this.localization.instant('Toastr:Success'),
          );
          this.loadRooms(hotelId);
        },
        error: err => {
          this.isMarkingNoShow.set(false);
          this.toastr.error(
            err?.error?.error?.message || this.localization.instant('Frontdesk:LoadError'),
            this.localization.instant('Toastr:Error'),
          );
        },
      });
  }

  formatDateShort(dateStr: string): string {
    const parts = (dateStr || '').split('T')[0].split('-');
    return parts.length === 3 ? `${parts[2]}/${parts[1]}/${parts[0]}` : dateStr;
  }

  goToCheckIn(bookingId: string): void {
    this.router.navigate(['/frontdesk/check-in-out'], {
      queryParams: { tab: 'checkin', bookingId },
    });
  }

  goToCheckOut(bookingId: string): void {
    this.router.navigate(['/frontdesk/check-in-out'], {
      queryParams: { tab: 'checkout', bookingId },
    });
  }

  goToReservation(bookingId: string): void {
    this.router.navigate(['/frontdesk/reservations'], {
      queryParams: { bookingId },
    });
  }

  getStatusCssClass(status: FrontdeskRoomRackStatus): string {
    switch (status) {
      case FrontdeskRoomRackStatus.Ready:
        return 'status-available';
      case FrontdeskRoomRackStatus.Reserved:
        return 'status-reserved';
      case FrontdeskRoomRackStatus.Occupied:
        return 'status-occupied';
      case FrontdeskRoomRackStatus.NotReady:
        return 'status-dirty';
      default:
        return 'status-unavailable';
    }
  }

  getBadgeVariant(status: FrontdeskRoomRackStatus): StatusBadgeVariant {
    switch (status) {
      case FrontdeskRoomRackStatus.Ready:
        return 'available';
      case FrontdeskRoomRackStatus.Reserved:
        return 'pending';
      case FrontdeskRoomRackStatus.Occupied:
        return 'occupied';
      case FrontdeskRoomRackStatus.NotReady:
        return 'dirty';
      default:
        return 'maintenance';
    }
  }

  getStatusText(status: FrontdeskRoomRackStatus): string {
    switch (status) {
      case FrontdeskRoomRackStatus.Ready:
        return this.localization.instant('Frontdesk:RackStatusReady');
      case FrontdeskRoomRackStatus.Reserved:
        return this.localization.instant('Frontdesk:RackStatusReserved');
      case FrontdeskRoomRackStatus.Occupied:
        return this.localization.instant('Frontdesk:RackStatusOccupied');
      case FrontdeskRoomRackStatus.NotReady:
        return this.localization.instant('Frontdesk:RackStatusNotReady');
      default:
        return this.localization.instant('Frontdesk:RackStatusUnavailable');
    }
  }
}
