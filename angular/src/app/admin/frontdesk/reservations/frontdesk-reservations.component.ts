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
import { LocalizationPipe, LocalizationService, PermissionService } from '@abp/ng.core';
import { BhDataTableComponent } from '../../../shared/components/data-table/bh-data-table.component';
import { BhEmptyStateComponent } from '../../../shared/components/empty-state/bh-empty-state.component';
import { BhLoadingSpinnerComponent } from '../../../shared/components/loading-spinner/bh-loading-spinner.component';
import { BhModalComponent } from '../../../shared/components/modal/bh-modal.component';
import {
  BhSearchableSelectComponent,
  SelectOption,
} from '../../../shared/components/searchable-select/bh-searchable-select.component';
import { BhStatusBadgeComponent } from '../../../shared/components/status-badge/bh-status-badge.component';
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
import { FrontdeskLateCheckoutModalComponent } from '../components/frontdesk-late-checkout-modal/frontdesk-late-checkout-modal.component';
import { FrontdeskAddRoomModalComponent } from '../components/frontdesk-add-room-modal/frontdesk-add-room-modal.component';
import { FrontdeskAlertsRefreshService } from '../services/frontdesk-alerts-refresh.service';
import {
  FrontdeskMultiRoomAssignModalComponent,
  MultiRoomModalMode,
} from '../components/frontdesk-multi-room-assign-modal/frontdesk-multi-room-assign-modal.component';
import {
  BookingRefundStatus,
  BookingStatus,
  FrontdeskNoShowPreviewDto,
  FrontdeskPaymentMethod,
  FrontdeskPaymentTxStatus,
  FrontdeskReservationDetailDto,
  FrontdeskReservationListItemDto,
  FrontdeskService,
  PaymentStatus,
  ReinstateNoShowPreviewDto,
  RoomAssignmentStatus,
} from '../../services/frontdesk/frontdesk.service';

import { BhDatePipe } from '../../../shared/pipes/bh-date.pipe';
import { BhDateInputComponent } from '../../../shared/components/date-input/bh-date-input.component';
@Component({
  selector: 'bh-frontdesk-reservations',
  standalone: true,
  imports: [
    BhDateInputComponent,
    BhDatePipe,
    CommonModule,
    FormsModule,
    LocalizationPipe,
    BhDataTableComponent,
    BhEmptyStateComponent,
    BhLoadingSpinnerComponent,
    BhModalComponent,
    BhSearchableSelectComponent,
    BhStatusBadgeComponent,
    FrontdeskExtendStayModalComponent,
    FrontdeskCheckoutModalComponent,
    FrontdeskLateCheckoutModalComponent,
    FrontdeskAddRoomModalComponent,
    FrontdeskMultiRoomAssignModalComponent,
  ],
  templateUrl: './frontdesk-reservations.component.html',
  styleUrls: ['./frontdesk-reservations.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FrontdeskReservationsComponent implements OnInit {
  readonly propertyService = inject(PropertyContextService);
  private frontdeskService = inject(FrontdeskService);
  private permissionService = inject(PermissionService);
  private toastr = inject(BhToastrService);
  private localization = inject(LocalizationService);
  private route = inject(ActivatedRoute);
  private router = inject(Router);
  private alertsRefresh = inject(FrontdeskAlertsRefreshService);
  private destroyRef = inject(DestroyRef);

  readonly BookingStatus = BookingStatus;
  readonly BookingRefundStatus = BookingRefundStatus;
  readonly PaymentStatus = PaymentStatus;
  readonly RoomAssignmentStatus = RoomAssignmentStatus;
  readonly PaymentMethod = FrontdeskPaymentMethod;
  readonly PaymentTxStatus = FrontdeskPaymentTxStatus;

  readonly isLoading = signal<boolean>(false);
  readonly isBusy = signal<boolean>(false);
  readonly items = signal<FrontdeskReservationListItemDto[]>([]);
  readonly totalCount = signal<number>(0);

  // Filters
  readonly keyword = signal<string>('');
  readonly selectedStatus = signal<BookingStatus | null>(null);
  readonly selectedAssignmentStatus = signal<RoomAssignmentStatus | null>(null);
  readonly fromDate = signal<string>('');
  readonly toDate = signal<string>('');
  readonly currentPage = signal<number>(1);
  readonly pageSize = signal<number>(15);

  // Detail Drawer
  readonly selectedDetail = signal<FrontdeskReservationDetailDto | null>(null);
  readonly isLoadingDetail = signal<boolean>(false);

  // Multi-Room Assign / Reassign Modal (RM-018)
  readonly isMultiRoomModalOpen = signal<boolean>(false);
  readonly multiRoomModalMode = signal<MultiRoomModalMode>('assign-rooms');
  readonly reassignFromRoomId = signal<string | null>(null);
  readonly reassignFromRoomNumber = signal<string | null>(null);

  readonly isEditModalOpen = signal<boolean>(false);
  readonly editGuestFullName = signal<string>('');
  readonly editGuestPhone = signal<string>('');
  readonly editGuestEmail = signal<string>('');
  readonly editSpecialRequests = signal<string>('');
  readonly editFrontdeskNotes = signal<string>('');

  readonly isCancelModalOpen = signal<boolean>(false);
  readonly cancelReason = signal<string>('');

  readonly isMarkPaidModalOpen = signal<boolean>(false);
  readonly markPaidMethod = signal<FrontdeskPaymentMethod>(FrontdeskPaymentMethod.Cash);
  readonly markPaidAmount = signal<number | null>(null);
  readonly markPaidReference = signal<string>('');
  readonly markPaidNotes = signal<string>('');

  // Extend Stay Modal
  readonly isExtendStayModalOpen = signal<boolean>(false);
  readonly extendStayTarget = signal<{
    id: string;
    bookingCode: string;
    guestFullName: string;
    checkOutDate: string;
  } | null>(null);

  // Check-out Modal (Shared with Debt Warning & Exception)
  readonly isCheckOutModalOpen = signal<boolean>(false);
  readonly checkOutTarget = signal<FrontdeskCheckoutTarget | null>(null);

  readonly isConfirmModalOpen = signal<boolean>(false);
  private pendingDeepLinkBookingId: string | null = null;
  private pendingOpenCollectPayment = false;

  readonly tableColumns: BhDataTableColumn<FrontdeskReservationListItemDto>[] = [
    { field: 'bookingCode', headerKey: 'Frontdesk:ColBookingCode', width: '168px' },
    { field: 'guest', headerKey: 'Frontdesk:ColGuest' },
    { field: 'room', headerKey: 'Frontdesk:ColRoom' },
    { field: 'dates', headerKey: 'Frontdesk:ColDates', width: '150px' },
    { field: 'status', headerKey: 'Frontdesk:ColStatus', width: '132px' },
    { field: 'payment', headerKey: 'Frontdesk:ColPayment', align: 'right', width: '175px' },
    { field: 'actions', headerKey: 'Common:Actions', align: 'right', width: '124px' },
  ];

  readonly statusOptions = computed<SelectOption[]>(() => [
    { value: null, label: this.localization.instant('Frontdesk:AllStatuses') },
    {
      value: BookingStatus.PendingPayment,
      label: this.localization.instant('Frontdesk:BookingStatus_8'),
    },
    {
      value: BookingStatus.PendingConfirmation,
      label: this.localization.instant('Frontdesk:BookingStatus_1'),
    },
    {
      value: BookingStatus.Confirmed,
      label: this.localization.instant('Frontdesk:BookingStatus_2'),
    },
    {
      value: BookingStatus.CheckedIn,
      label: this.localization.instant('Frontdesk:BookingStatus_3'),
    },
    {
      value: BookingStatus.Completed,
      label: this.localization.instant('Frontdesk:BookingStatus_4'),
    },
    {
      value: BookingStatus.Cancelled,
      label: this.localization.instant('Frontdesk:BookingStatus_6'),
    },
  ]);

  readonly markPaidMethodOptions = computed<SelectOption[]>(() => [
    { value: FrontdeskPaymentMethod.Cash, label: this.localization.instant('Payment:Method:Cash') },
    {
      value: FrontdeskPaymentMethod.BankTransfer,
      label: this.localization.instant('Payment:Method:BankTransfer'),
    },
    {
      value: FrontdeskPaymentMethod.CardPos,
      label: this.localization.instant('Payment:Method:CardPos'),
    },
  ]);

  readonly assignmentOptions = computed<SelectOption[]>(() => [
    { value: null, label: this.localization.instant('Frontdesk:AllAssignmentStatuses') },
    {
      value: RoomAssignmentStatus.Assigned,
      label: this.localization.instant('Frontdesk:Assigned'),
    },
    {
      value: RoomAssignmentStatus.PartiallyAssigned,
      label: this.localization.instant('Frontdesk:PartiallyAssigned'),
    },
    {
      value: RoomAssignmentStatus.Unassigned,
      label: this.localization.instant('Frontdesk:Unassigned'),
    },
  ]);

  readonly pagination = computed<BhPaginationState>(() => ({
    currentPage: this.currentPage(),
    pageSize: this.pageSize(),
    totalCount: this.totalCount(),
  }));

  readonly editModalConfig: BhModalConfig = {
    titleKey: 'Frontdesk:EditBookingModalTitle',
    confirmTextKey: 'Common:Save',
    cancelTextKey: 'Common:Cancel',
    confirmVariant: 'primary',
    size: 'md',
    iconClass: 'fa-solid fa-pen-to-square',
  };

  readonly cancelModalConfig: BhModalConfig = {
    titleKey: 'Frontdesk:CancelBookingModalTitle',
    confirmTextKey: 'Frontdesk:ActionCancel',
    cancelTextKey: 'Common:Cancel',
    confirmVariant: 'danger',
    size: 'md',
    iconClass: 'fa-solid fa-ban',
  };

  readonly confirmModalConfig: BhModalConfig = {
    titleKey: 'Frontdesk:ActionConfirm',
    confirmTextKey: 'Frontdesk:ActionConfirm',
    cancelTextKey: 'Common:Cancel',
    confirmVariant: 'primary',
    size: 'sm',
    iconClass: 'fa-solid fa-circle-check',
  };

  readonly markPaidModalConfig: BhModalConfig = {
    titleKey: 'Frontdesk:MarkPaidModalTitle',
    confirmTextKey: 'Frontdesk:ActionMarkPaid',
    cancelTextKey: 'Common:Cancel',
    confirmVariant: 'primary',
    size: 'md',
    iconClass: 'fa-solid fa-money-bill-wave',
  };

  constructor() {
    effect(() => {
      const hotelId = this.propertyService.currentHotelId();
      if (hotelId) {
        this.loadList(hotelId);
        if (this.pendingDeepLinkBookingId) {
          const targetId = this.pendingDeepLinkBookingId;
          this.pendingDeepLinkBookingId = null;
          this.openDetail(targetId);
        }
      } else {
        this.items.set([]);
        this.totalCount.set(0);
        this.selectedDetail.set(null);
      }
    });

    bindRealtimeRefresh(
      [RealtimeModules.Bookings, RealtimeModules.StayOperations, RealtimeModules.Guests],
      () => {
        const hotelId = this.propertyService.currentHotelId();
        if (hotelId) {
          this.loadList(hotelId);
        }
      }
    );
  }

  ngOnInit(): void {
    this.route.queryParams.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(params => {
      if (params['status']) {
        this.selectedStatus.set(Number(params['status']) as BookingStatus);
      }
      if (params['collectPayment'] === '1' || params['collectPayment'] === 'true') {
        this.pendingOpenCollectPayment = true;
      }
      if (params['bookingId']) {
        const targetBookingId = params['bookingId'];
        const hotelId = this.propertyService.currentHotelId();
        if (hotelId) {
          this.openDetail(targetBookingId);
        } else {
          this.pendingDeepLinkBookingId = targetBookingId;
        }
        // Clear bookingId from URL so clicking the same booking notification again always re-triggers opening the modal
        void this.router.navigate([], {
          relativeTo: this.route,
          queryParams: { bookingId: null },
          queryParamsHandling: 'merge',
          replaceUrl: true,
        });
      }
    });
  }

  loadList(hotelId?: string | null): void {
    const targetHotelId = hotelId ?? this.propertyService.currentHotelId();
    if (!targetHotelId) return;

    this.isLoading.set(true);
    this.frontdeskService
      .getReservations({
        hotelId: targetHotelId,
        keyword: this.keyword(),
        bookingStatus: this.selectedStatus(),
        roomAssignmentStatus: this.selectedAssignmentStatus(),
        fromDate: this.fromDate() || null,
        toDate: this.toDate() || null,
        skipCount: (this.currentPage() - 1) * this.pageSize(),
        maxResultCount: this.pageSize(),
      })
      .subscribe({
        next: res => {
          this.items.set(res.items || []);
          this.totalCount.set(res.totalCount || 0);
          this.isLoading.set(false);
        },
        error: err => {
          this.items.set([]);
          this.totalCount.set(0);
          this.isLoading.set(false);
          this.toastr.error(
            err?.error?.error?.message || this.localization.instant('Frontdesk:LoadError'),
            this.localization.instant('Toastr:Error'),
          );
        },
      });
  }

  applyFilters(): void {
    this.currentPage.set(1);
    this.loadList();
  }

  resetFilters(): void {
    this.keyword.set('');
    this.selectedStatus.set(null);
    this.selectedAssignmentStatus.set(null);
    this.fromDate.set('');
    this.toDate.set('');
    this.currentPage.set(1);
    this.loadList();
  }

  onPageChange(event: BhPageChangeEvent): void {
    this.currentPage.set(event.page);
    this.pageSize.set(event.pageSize);
    this.loadList();
  }

  openDetail(bookingId: string): void {
    const hotelId = this.propertyService.currentHotelId();
    if (!hotelId) return;

    this.isLoadingDetail.set(true);
    this.frontdeskService.getReservation(bookingId, hotelId).subscribe({
      next: detail => {
        this.selectedDetail.set(detail);
        this.isLoadingDetail.set(false);
        if (this.pendingOpenCollectPayment) {
          this.pendingOpenCollectPayment = false;
          if (this.canMarkPaid(detail)) {
            this.openMarkPaidModal();
          }
        }
      },
      error: err => {
        this.isLoadingDetail.set(false);
        this.toastr.error(
          err?.error?.error?.message || this.localization.instant('Frontdesk:LoadError'),
          this.localization.instant('Toastr:Error'),
        );
      },
    });
  }

  closeDetail(): void {
    this.selectedDetail.set(null);
  }

  // Confirm
  openConfirmModal(): void {
    this.isConfirmModalOpen.set(true);
  }

  submitConfirm(): void {
    const detail = this.selectedDetail();
    const hotelId = this.propertyService.currentHotelId();
    if (!detail || !hotelId) return;

    this.isBusy.set(true);
    this.frontdeskService.confirmReservation(detail.id, hotelId).subscribe({
      next: updated => {
        this.isBusy.set(false);
        this.isConfirmModalOpen.set(false);
        this.selectedDetail.set(updated);
        this.toastr.success(this.localization.instant('Frontdesk:ConfirmSuccess'));
        this.loadList(hotelId);
      },
      error: err => {
        this.isBusy.set(false);
        this.toastr.error(
          err?.error?.error?.message || this.localization.instant('Frontdesk:LoadError'),
        );
      },
    });
  }

  // Assign / Manage Multi-Room & Reassign Room (RM-018)
  openAssignRoomModal(): void {
    const detail = this.selectedDetail();
    if (!detail) return;

    if (detail.bookingStatus === BookingStatus.CheckedIn) {
      const firstRoomId = detail.assignedRooms?.[0]?.roomId || detail.assignedRoomId;
      const firstRoomNumber = detail.assignedRooms?.[0]?.roomNumber || detail.assignedRoomNumber;
      if (firstRoomId) {
        this.openReassignSpecificRoomModal(firstRoomId, firstRoomNumber || '');
      }
      return;
    }

    this.multiRoomModalMode.set('assign-rooms');
    this.reassignFromRoomId.set(null);
    this.reassignFromRoomNumber.set(null);
    this.isMultiRoomModalOpen.set(true);
  }

  openReassignSpecificRoomModal(roomId: string, roomNumber: string): void {
    this.multiRoomModalMode.set('reassign-room');
    this.reassignFromRoomId.set(roomId);
    this.reassignFromRoomNumber.set(roomNumber);
    this.isMultiRoomModalOpen.set(true);
  }

  onRoomsAssigned(updated: FrontdeskReservationDetailDto): void {
    this.isMultiRoomModalOpen.set(false);
    this.selectedDetail.set(updated);
    this.loadList();
  }

  getAssignedRoomIds(d: FrontdeskReservationDetailDto): string[] {
    if (d.assignedRoomIds && d.assignedRoomIds.length > 0) return d.assignedRoomIds;
    if (d.assignedRooms && d.assignedRooms.length > 0) return d.assignedRooms.map(r => r.roomId);
    return d.assignedRoomId ? [d.assignedRoomId] : [];
  }

  // Edit operational info
  openEditModal(): void {
    const detail = this.selectedDetail();
    if (!detail) return;

    this.editGuestFullName.set(detail.guestFullName);
    this.editGuestPhone.set(detail.guestPhone);
    this.editGuestEmail.set(detail.guestEmail || '');
    this.editSpecialRequests.set(detail.specialRequests || '');
    this.editFrontdeskNotes.set(detail.frontdeskNotes || '');
    this.isEditModalOpen.set(true);
  }

  submitEdit(): void {
    const detail = this.selectedDetail();
    const hotelId = this.propertyService.currentHotelId();
    if (!detail || !hotelId) return;

    if (!this.editGuestFullName().trim() || !this.editGuestPhone().trim()) {
      return;
    }

    this.isBusy.set(true);
    this.frontdeskService
      .updateReservation(detail.id, {
        hotelId,
        guestFullName: this.editGuestFullName().trim(),
        guestPhone: this.editGuestPhone().trim(),
        guestEmail: this.editGuestEmail().trim() || null,
        specialRequests: this.editSpecialRequests().trim() || null,
        frontdeskNotes: this.editFrontdeskNotes().trim() || null,
      })
      .subscribe({
        next: updated => {
          this.isBusy.set(false);
          this.isEditModalOpen.set(false);
          this.selectedDetail.set(updated);
          this.toastr.success(this.localization.instant('Frontdesk:UpdateBookingSuccess'));
          this.loadList(hotelId);
        },
        error: err => {
          this.isBusy.set(false);
          this.toastr.error(
            err?.error?.error?.message || this.localization.instant('Frontdesk:LoadError'),
          );
        },
      });
  }

  // Cancel
  openCancelModal(): void {
    this.cancelReason.set('');
    this.isCancelModalOpen.set(true);
  }

  submitCancel(): void {
    const detail = this.selectedDetail();
    const hotelId = this.propertyService.currentHotelId();
    const reason = this.cancelReason().trim();
    if (!detail || !hotelId) return;

    if (reason.length < 5) {
      this.toastr.warning(this.localization.instant('BookingHotel:FrontdeskCancelReasonRequired'));
      return;
    }

    this.isBusy.set(true);
    this.frontdeskService.cancelReservation(detail.id, hotelId, reason).subscribe({
      next: updated => {
        this.isBusy.set(false);
        this.isCancelModalOpen.set(false);
        this.selectedDetail.set(updated);
        this.toastr.success(this.localization.instant('Frontdesk:CancelBookingSuccess'));
        this.loadList(hotelId);
      },
      error: err => {
        this.isBusy.set(false);
        this.toastr.error(
          err?.error?.error?.message || this.localization.instant('Frontdesk:LoadError'),
        );
      },
    });
  }

  canCheckInNow(checkInDate: string, checkOutDate: string): boolean {
    const now = new Date();
    const todayIso = `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}-${String(now.getDate()).padStart(2, '0')}`;
    const ci = (checkInDate || '').split('T')[0];
    const co = (checkOutDate || '').split('T')[0];
    if (!ci || !co) return false;
    return todayIso >= ci && todayIso < co;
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
    const detail = this.selectedDetail();
    const listItem = this.items().find(x => x.id === bookingId);
    const source = detail && detail.id === bookingId ? detail : listItem;
    if (source) {
      this.checkOutTarget.set({
        id: source.id,
        bookingCode: source.bookingCode,
        guestFullName: source.guestFullName,
        assignedRoomNumber: source.assignedRoomNumber,
        checkOutDate: source.checkOutDate,
        totalAmount: source.totalAmount,
        totalPaidAmount: source.totalPaidAmount ?? 0,
        outstandingAmount: source.outstandingAmount ?? 0,
        paymentStatus: source.paymentStatus,
      });
      this.isCheckOutModalOpen.set(true);
      return;
    }

    this.router.navigate(['/frontdesk/check-in-out'], {
      queryParams: { tab: 'checkout', bookingId },
    });
  }

  onCheckedOut(updated: FrontdeskReservationDetailDto): void {
    this.isCheckOutModalOpen.set(false);
    if (this.selectedDetail()?.id === updated.id) {
      this.selectedDetail.set(updated);
    }
    this.loadList();
  }

  onCollectPaymentFromCheckout(bookingId: string): void {
    this.isCheckOutModalOpen.set(false);
    const cur = this.selectedDetail();
    if (cur && cur.id === bookingId) {
      this.openMarkPaidModal();
    } else {
      this.pendingOpenCollectPayment = true;
      this.openDetail(bookingId);
    }
  }

  onPaymentCollectedFromCheckout(updated: FrontdeskReservationDetailDto): void {
    if (this.selectedDetail()?.id === updated.id) {
      this.selectedDetail.set(updated);
    }
    const hotelId = this.propertyService.currentHotelId();
    if (hotelId) {
      this.loadList(hotelId);
    }
  }

  // Extend Stay (RM-017)
  canExtendStay(b: FrontdeskReservationListItemDto | FrontdeskReservationDetailDto): boolean {
    if (b.bookingStatus !== BookingStatus.CheckedIn) return false;
    const hasAssignedRoom = !!b.assignedRoomId || (b.assignedRoomNumbers?.length ?? 0) > 0;
    if (!hasAssignedRoom) return false;
    return this.permissionService.getGrantedPolicy('BookingHotel.Bookings.ExtendStay');
  }

  openExtendStayModal(b: FrontdeskReservationListItemDto | FrontdeskReservationDetailDto): void {
    this.extendStayTarget.set({
      id: b.id,
      bookingCode: b.bookingCode,
      guestFullName: b.guestFullName,
      checkOutDate: b.checkOutDate,
    });
    this.isExtendStayModalOpen.set(true);
  }

  onStayExtended(updated: FrontdeskReservationDetailDto): void {
    this.isExtendStayModalOpen.set(false);
    if (this.selectedDetail()?.id === updated.id) {
      this.selectedDetail.set(updated);
    }
    this.loadList();
  }

  onOpenConflictBooking(conflictBookingId: string): void {
    this.isExtendStayModalOpen.set(false);
    this.openDetail(conflictBookingId);
  }

  // Mark Paid (Frontdesk Manual Settlement — supports partial payments & post-checkout debt)
  canMarkPaid(d: FrontdeskReservationDetailDto): boolean {
    const outstanding =
      d.outstandingAmount ?? Math.max(0, d.totalAmount - (d.totalPaidAmount ?? 0));
    if (outstanding <= 0) return false;
    return (
      d.bookingStatus === BookingStatus.PendingPayment ||
      d.bookingStatus === BookingStatus.Confirmed ||
      d.bookingStatus === BookingStatus.CheckedIn ||
      d.bookingStatus === BookingStatus.Completed
    );
  }

  openMarkPaidModal(): void {
    const detail = this.selectedDetail();
    const outstanding = detail
      ? (detail.outstandingAmount ??
        Math.max(0, detail.totalAmount - (detail.totalPaidAmount ?? 0)))
      : 0;
    this.markPaidMethod.set(FrontdeskPaymentMethod.Cash);
    this.markPaidAmount.set(outstanding > 0 ? outstanding : null);
    this.markPaidReference.set('');
    this.markPaidNotes.set('');
    this.isMarkPaidModalOpen.set(true);
  }

  setMarkPaidQuickRatio(ratio: number): void {
    const detail = this.selectedDetail();
    if (!detail) return;
    const outstanding =
      detail.outstandingAmount ?? Math.max(0, detail.totalAmount - (detail.totalPaidAmount ?? 0));
    const computedAmount =
      ratio >= 1 ? outstanding : Math.round((outstanding * ratio) / 1000) * 1000;
    this.markPaidAmount.set(Math.max(1000, Math.min(outstanding, computedAmount)));
  }

  submitMarkPaid(): void {
    const detail = this.selectedDetail();
    const hotelId = this.propertyService.currentHotelId();
    if (!detail || !hotelId) return;

    const outstanding =
      detail.outstandingAmount ?? Math.max(0, detail.totalAmount - (detail.totalPaidAmount ?? 0));
    const entered = this.markPaidAmount();
    if (
      entered === null ||
      entered === undefined ||
      Number.isNaN(entered) ||
      entered <= 0 ||
      entered > outstanding + 0.01
    ) {
      this.toastr.warning(this.localization.instant('Frontdesk:MarkPaidAmountInvalidError'));
      return;
    }

    this.isBusy.set(true);
    this.frontdeskService
      .markPaid(detail.id, {
        hotelId,
        method: this.markPaidMethod(),
        amount: entered,
        referenceCode: this.markPaidReference().trim() || null,
        notes: this.markPaidNotes().trim() || null,
      })
      .subscribe({
        next: updated => {
          this.isBusy.set(false);
          this.isMarkPaidModalOpen.set(false);
          this.selectedDetail.set(updated);
          this.toastr.success(
            this.localization.instant('Frontdesk:MarkPaidSuccess', detail.bookingCode),
          );
          this.loadList(hotelId);
        },
        error: err => {
          this.isBusy.set(false);
          this.toastr.error(
            err?.error?.error?.message || this.localization.instant('Frontdesk:LoadError'),
          );
        },
      });
  }

  getPaymentMethodKey(method: FrontdeskPaymentMethod): string {
    return `Payment:Method:${FrontdeskPaymentMethod[method]}`;
  }

  getTxStatusKey(status: FrontdeskPaymentTxStatus): string {
    return `Payment:TxStatus:${FrontdeskPaymentTxStatus[status]}`;
  }

  // Late Check-out Modal & Manual Refund Modal (RM-020)
  readonly isLateCheckOutModalOpen = signal<boolean>(false);
  readonly isAddRoomModalOpen = signal<boolean>(false);
  readonly isConfirmRefundModalOpen = signal<boolean>(false);
  readonly refundModalMode = signal<'earlyCheckOut' | 'cancellation'>('earlyCheckOut');
  readonly refundMethod = signal<string>('Cash');
  readonly refundNotes = signal<string>('');
  readonly refundMethodOptions = computed<SelectOption[]>(() => [
    { value: 'Cash', label: this.localization.instant('Frontdesk:EarlyCheckOutRefundMethodCash') },
    {
      value: 'BankTransfer',
      label: this.localization.instant('Frontdesk:EarlyCheckOutRefundMethodBankTransfer'),
    },
    { value: 'Card', label: this.localization.instant('Frontdesk:EarlyCheckOutRefundMethodCard') },
  ]);
  readonly confirmRefundModalConfig: BhModalConfig = {
    titleKey: 'Frontdesk:EarlyCheckOutConfirmRefundTitle',
    confirmTextKey: 'Frontdesk:EarlyCheckOutConfirmRefundButton',
    cancelTextKey: 'Common:Cancel',
    confirmVariant: 'primary',
    size: 'md',
    iconClass: 'fa-solid fa-hand-holding-dollar',
  };

  openLateCheckOutModal(): void {
    if (!this.selectedDetail()) return;
    this.isLateCheckOutModalOpen.set(true);
  }

  openAddRoomModal(): void {
    if (!this.selectedDetail()) return;
    this.isAddRoomModalOpen.set(true);
  }

  onRoomAdded(result: {
    parentBooking: FrontdeskReservationDetailDto;
    linkedBooking?: FrontdeskReservationDetailDto | null;
  }): void {
    this.isAddRoomModalOpen.set(false);
    this.selectedDetail.set(result.parentBooking);
    const hotelId = this.propertyService.currentHotelId();
    if (hotelId) {
      this.loadList(hotelId);
    }
    this.alertsRefresh.triggerRefresh();
  }

  openLinkedBooking(bookingId: string): void {
    const hotelId = this.propertyService.currentHotelId();
    if (!hotelId || !bookingId) return;
    this.isBusy.set(true);
    this.frontdeskService.getReservation(bookingId, hotelId).subscribe({
      next: detail => {
        this.isBusy.set(false);
        this.selectedDetail.set(detail);
      },
      error: () => {
        this.isBusy.set(false);
      },
    });
  }

  onLateCheckOutUpdated(updated: FrontdeskReservationDetailDto): void {
    this.selectedDetail.set(updated);
    const hotelId = this.propertyService.currentHotelId();
    if (hotelId) {
      this.loadList(hotelId);
    }
    this.alertsRefresh.triggerRefresh();
  }

  openConfirmRefundModal(mode: 'earlyCheckOut' | 'cancellation' = 'earlyCheckOut'): void {
    this.refundModalMode.set(mode);
    this.refundMethod.set('Cash');
    this.refundNotes.set('');
    this.isConfirmRefundModalOpen.set(true);
  }

  formatAmountVnd(amount?: number | null): string {
    return Math.round(amount ?? 0).toLocaleString('vi-VN');
  }

  submitConfirmRefund(): void {
    const detail = this.selectedDetail();
    const hotelId = this.propertyService.currentHotelId();
    if (!detail || !hotelId || !this.refundMethod()) return;

    this.isBusy.set(true);
    const payload = {
      refundMethod: this.refundMethod(),
      notes: this.refundNotes().trim() || null,
    };
    const request$ =
      this.refundModalMode() === 'cancellation'
        ? this.frontdeskService.confirmCancellationRefund(detail.id, hotelId, payload)
        : this.frontdeskService.confirmEarlyCheckOutRefund(detail.id, hotelId, payload);

    request$.subscribe({
      next: updated => {
        this.isBusy.set(false);
        this.isConfirmRefundModalOpen.set(false);
        this.selectedDetail.set(updated);
        this.toastr.success(
          this.localization.instant(
            this.refundModalMode() === 'cancellation'
              ? 'Frontdesk:CancellationRefundSuccess'
              : 'Frontdesk:EarlyCheckOutRefundSuccess',
          ),
        );
        this.loadList(hotelId);
      },
      error: () => {
        this.isBusy.set(false);
      },
    });
  }

  // RM-025: No-Show, Late Arrival Hold & Reinstate state
  readonly isNoShowModalOpen = signal<boolean>(false);
  readonly isNoShowPreviewLoading = signal<boolean>(false);
  readonly noShowPreview = signal<FrontdeskNoShowPreviewDto | null>(null);
  readonly noShowReason = signal<string>('');

  readonly isLateArrivalModalOpen = signal<boolean>(false);
  readonly lateArrivalGuaranteed = signal<boolean>(true);
  readonly lateArrivalDate = signal<string>('');
  readonly lateArrivalTime = signal<string>('02:00');
  readonly lateArrivalNotes = signal<string>('');

  readonly isReinstateModalOpen = signal<boolean>(false);
  readonly isReinstatePreviewLoading = signal<boolean>(false);
  readonly reinstatePreview = signal<ReinstateNoShowPreviewDto | null>(null);
  readonly reinstateReason = signal<string>('');

  readonly lateArrivalTimeOptions: SelectOption[] = Array.from({ length: 24 * 2 }, (_, i) => {
    const h = Math.floor(i / 2);
    const m = (i % 2) * 30;
    const hm = `${String(h).padStart(2, '0')}:${String(m).padStart(2, '0')}`;
    return { value: hm, label: hm };
  });

  readonly noShowModalConfig: BhModalConfig = {
    titleKey: 'NoShow:MarkModalTitle',
    size: 'md',
    confirmTextKey: 'Common:Confirm',
    cancelTextKey: 'Common:Cancel',
    confirmVariant: 'danger',
  };

  readonly lateArrivalModalConfig: BhModalConfig = {
    titleKey: 'NoShow:LateArrivalModalTitle',
    size: 'md',
    confirmTextKey: 'Common:Save',
    cancelTextKey: 'Common:Cancel',
  };

  readonly reinstateModalConfig: BhModalConfig = {
    titleKey: 'NoShow:ReinstateModalTitle',
    size: 'md',
    confirmTextKey: 'Common:Confirm',
    cancelTextKey: 'Common:Cancel',
  };

  canMarkNoShowNow(d: FrontdeskReservationDetailDto | null | undefined): boolean {
    if (!d || d.bookingStatus !== BookingStatus.Confirmed || !d.checkInDate) {
      return false;
    }
    const datePart = String(d.checkInDate).split('T')[0];
    const [y, m, day] = datePart.split('-').map(Number);
    if (!y || !m || !day) return false;

    const checkInStart = new Date(y, m - 1, day, 14, 0, 0);
    return new Date() >= checkInStart;
  }

  openNoShowModal(): void {
    const d = this.selectedDetail();
    const hotelId = this.propertyService.currentHotelId();
    if (!d || !hotelId) return;

    this.noShowReason.set('');
    this.noShowPreview.set(null);
    this.isNoShowModalOpen.set(true);
    this.isNoShowPreviewLoading.set(true);

    this.frontdeskService.previewNoShow(d.id, hotelId).subscribe({
      next: preview => {
        this.noShowPreview.set(preview);
        this.isNoShowPreviewLoading.set(false);
      },
      error: err => {
        this.isNoShowPreviewLoading.set(false);
        this.isNoShowModalOpen.set(false);
        this.toastr.error(err?.error?.error?.message || this.localization.instant('Common:Error'));
      },
    });
  }

  submitMarkNoShow(): void {
    const d = this.selectedDetail();
    const hotelId = this.propertyService.currentHotelId();
    const preview = this.noShowPreview();
    if (!d || !hotelId || !preview?.canMarkNoShow) return;

    if (this.noShowReason().trim().length < 5) {
      this.toastr.warning(this.localization.instant('BookingHotel:NoShowReasonRequired'));
      return;
    }

    this.isBusy.set(true);
    this.frontdeskService.markNoShow(d.id, hotelId, this.noShowReason().trim()).subscribe({
      next: updated => {
        this.selectedDetail.set(updated);
        this.isBusy.set(false);
        this.isNoShowModalOpen.set(false);
        this.toastr.success(this.localization.instant('NoShow:MarkSuccess'));
        this.loadList(hotelId);
      },
      error: err => {
        this.isBusy.set(false);
        this.toastr.error(err?.error?.error?.message || this.localization.instant('Common:Error'));
      },
    });
  }

  openLateArrivalModal(): void {
    const d = this.selectedDetail();
    if (!d) return;

    this.lateArrivalGuaranteed.set(true);
    const checkInDate = new Date(d.checkInDate);
    checkInDate.setDate(checkInDate.getDate() + 1);
    const nextDayIso = checkInDate.toISOString().slice(0, 10);
    const checkOutIso = String(d.checkOutDate).slice(0, 10);
    this.lateArrivalDate.set(nextDayIso <= checkOutIso ? nextDayIso : checkOutIso);
    this.lateArrivalTime.set('02:00');
    this.lateArrivalNotes.set('');
    this.isLateArrivalModalOpen.set(true);
  }

  submitLateArrivalHold(): void {
    const d = this.selectedDetail();
    const hotelId = this.propertyService.currentHotelId();
    if (!d || !hotelId) return;

    const holdUntil = this.lateArrivalGuaranteed()
      ? `${this.lateArrivalDate()}T${this.lateArrivalTime() || '02:00'}:00`
      : undefined;

    this.isBusy.set(true);
    this.frontdeskService
      .setLateArrivalHold(d.id, {
        hotelId,
        isLateArrivalGuaranteed: this.lateArrivalGuaranteed(),
        holdUntil,
        notes: this.lateArrivalNotes().trim() || undefined,
      })
      .subscribe({
        next: updated => {
          this.selectedDetail.set(updated);
          this.isBusy.set(false);
          this.isLateArrivalModalOpen.set(false);
          this.toastr.success(this.localization.instant('NoShow:LateArrivalSaved'));
          this.loadList(hotelId);
        },
        error: err => {
          this.isBusy.set(false);
          this.toastr.error(
            err?.error?.error?.message || this.localization.instant('Common:Error'),
          );
        },
      });
  }

  openReinstateModal(): void {
    const d = this.selectedDetail();
    const hotelId = this.propertyService.currentHotelId();
    if (!d || !hotelId) return;

    this.reinstateReason.set('');
    this.reinstatePreview.set(null);
    this.isReinstateModalOpen.set(true);
    this.isReinstatePreviewLoading.set(true);

    this.frontdeskService.previewReinstateNoShow(d.id, hotelId).subscribe({
      next: preview => {
        this.reinstatePreview.set(preview);
        this.isReinstatePreviewLoading.set(false);
      },
      error: err => {
        this.isReinstatePreviewLoading.set(false);
        this.isReinstateModalOpen.set(false);
        this.toastr.error(err?.error?.error?.message || this.localization.instant('Common:Error'));
      },
    });
  }

  submitReinstateNoShow(): void {
    const d = this.selectedDetail();
    const hotelId = this.propertyService.currentHotelId();
    const preview = this.reinstatePreview();
    if (!d || !hotelId || !preview?.isAvailable || preview.hasPendingApprovalTicket) return;

    if (this.reinstateReason().trim().length < 5) {
      this.toastr.warning(this.localization.instant('BookingHotel:NoShowReasonRequired'));
      return;
    }

    this.isBusy.set(true);
    this.frontdeskService.reinstateNoShow(d.id, hotelId, this.reinstateReason().trim()).subscribe({
      next: res => {
        this.isBusy.set(false);
        this.isReinstateModalOpen.set(false);
        const msgKey = res.requiresApproval
          ? 'NoShow:ReinstateApprovalSubmitted'
          : 'NoShow:ReinstateDirectSuccess';
        this.toastr.success(this.localization.instant(msgKey));
        this.openDetail(d.id);
        this.loadList(hotelId);
      },
      error: err => {
        this.isBusy.set(false);
        this.toastr.error(err?.error?.error?.message || this.localization.instant('Common:Error'));
      },
    });
  }

  getStatusVariant(status: BookingStatus): StatusBadgeVariant {
    switch (status) {
      case BookingStatus.PendingPayment:
      case BookingStatus.PendingConfirmation:
        return 'pending';
      case BookingStatus.Confirmed:
        return 'available';
      case BookingStatus.CheckedIn:
        return 'occupied';
      case BookingStatus.Completed:
        return 'active';
      case BookingStatus.Cancelled:
      case BookingStatus.Rejected:
      case BookingStatus.NoShow:
        return 'locked';
      default:
        return 'inactive';
    }
  }
}
