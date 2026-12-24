import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  OnInit,
  computed,
  inject,
  signal,
  effect,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router } from '@angular/router';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { LocalizationPipe, LocalizationService } from '@abp/ng.core';
import { PropertyContextService } from '../../../services/property-context.service';
import { bindRealtimeRefresh } from '../../../../shared/services/realtime/realtime-connection.service';
import { RealtimeModules } from '../../../../shared/services/realtime/realtime.models';
import { ScrollRestorationService } from '../../../../shared/services/scroll-restoration.service';
import {
  ManagerBookingService,
  ManagerBookingDto,
  ManagerAvailableRoomDto,
  BookingStatus,
  PaymentStatus,
  RoomAssignmentStatus,
  NoShowResultDto,
} from '../../../services/manager/manager-booking.service';
import { ManagerRoomService, RoomTypeDto } from '../../../services/manager/manager-room.service';
import { BookingDetailModalComponent } from '../booking-detail-modal/booking-detail-modal.component';
import { DirectBookingModalComponent } from '../direct-booking-modal/direct-booking-modal.component';
import { NoShowModalComponent } from '../no-show-modal/no-show-modal.component';
import { BhModalComponent } from '../../../../shared/components/modal/bh-modal.component';
import { BhToastrService } from '../../../../shared/components/toastr/bh-toastr.service';
import { BhModalConfig } from '../../../../shared/models/ui-models';
import {
  BhSearchableSelectComponent,
  SelectOption,
} from '../../../../shared/components/searchable-select/bh-searchable-select.component';

import { BhDatePipe } from '../../../../shared/pipes/bh-date.pipe';
@Component({
  selector: 'bh-booking-list',
  standalone: true,
  imports: [
    BhDatePipe,
    CommonModule,
    FormsModule,
    LocalizationPipe,
    BookingDetailModalComponent,
    DirectBookingModalComponent,
    NoShowModalComponent,
    BhModalComponent,
    BhSearchableSelectComponent,
  ],
  templateUrl: './booking-list.component.html',
  styleUrls: ['./booking-list.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BookingListComponent implements OnInit {
  readonly propertyService = inject(PropertyContextService);
  private bookingService = inject(ManagerBookingService);
  private roomService = inject(ManagerRoomService);
  private toastr = inject(BhToastrService);
  private localization = inject(LocalizationService);
  private route = inject(ActivatedRoute);
  private router = inject(Router);
  private scrollRestoration = inject(ScrollRestorationService);
  private destroyRef = inject(DestroyRef);
  private pendingDeepLinkBookingId: string | null = null;

  readonly BookingStatus = BookingStatus;
  readonly PaymentStatus = PaymentStatus;
  readonly RoomAssignmentStatus = RoomAssignmentStatus;

  readonly bookingStatusOptions = computed<SelectOption[]>(() => [
    { value: null, label: this.localization.instant('Manager:Booking:AllBookingStatuses') },
    {
      value: BookingStatus.PendingConfirmation,
      label: this.localization.instant('Manager:Booking:Status_Pending'),
    },
    {
      value: BookingStatus.Confirmed,
      label: this.localization.instant('Manager:Booking:Status_Confirmed'),
    },
    {
      value: BookingStatus.CheckedIn,
      label: this.localization.instant('Manager:Booking:Status_CheckedIn'),
    },
    {
      value: BookingStatus.Completed,
      label: this.localization.instant('Manager:Booking:Status_Completed'),
    },
    {
      value: BookingStatus.NoShow,
      label: this.localization.instant('Manager:Booking:Status_NoShow'),
    },
    {
      value: BookingStatus.Cancelled,
      label: this.localization.instant('Manager:Booking:Status_Cancelled'),
    },
    {
      value: BookingStatus.Rejected,
      label: this.localization.instant('Manager:Booking:Status_Rejected'),
    },
  ]);

  readonly paymentStatusOptions = computed<SelectOption[]>(() => [
    { value: null, label: this.localization.instant('Manager:Booking:AllPaymentStatuses') },
    {
      value: PaymentStatus.Paid,
      label: this.localization.instant('Manager:Booking:PaymentStatus_Paid'),
    },
    {
      value: PaymentStatus.PartiallyPaid,
      label: this.localization.instant('Manager:Booking:PaymentStatus_PartiallyPaid'),
    },
    {
      value: PaymentStatus.Unpaid,
      label: this.localization.instant('Manager:Booking:PaymentStatus_Unpaid'),
    },
    {
      value: PaymentStatus.Refunded,
      label: this.localization.instant('Manager:Booking:PaymentStatus_Refunded'),
    },
  ]);

  readonly bookings = signal<ManagerBookingDto[]>([]);
  readonly roomTypes = signal<RoomTypeDto[]>([]);
  readonly totalCount = signal<number>(0);
  readonly isLoading = signal<boolean>(false);

  // Pagination (max 25 bookings per page)
  readonly pageSize = 25;
  readonly currentPage = signal<number>(1);
  readonly totalPages = computed(() => Math.max(1, Math.ceil(this.totalCount() / this.pageSize)));
  readonly rangeStart = computed(() =>
    this.totalCount() === 0 ? 0 : (this.currentPage() - 1) * this.pageSize + 1,
  );
  readonly rangeEnd = computed(() =>
    Math.min(this.currentPage() * this.pageSize, this.totalCount()),
  );
  readonly visiblePages = computed<number[]>(() => {
    const total = this.totalPages();
    const current = this.currentPage();
    const maxButtons = 5;
    let start = Math.max(1, current - Math.floor(maxButtons / 2));
    let end = Math.min(total, start + maxButtons - 1);
    start = Math.max(1, end - maxButtons + 1);
    const pages: number[] = [];
    for (let p = start; p <= end; p++) {
      pages.push(p);
    }
    return pages;
  });

  // Filters
  searchTerm = signal<string>('');
  selectedBookingStatus = signal<BookingStatus | null>(null);
  selectedPaymentStatus = signal<PaymentStatus | null>(null);

  // Modals state
  isDetailModalOpen = signal<boolean>(false);
  selectedBookingForDetail = signal<ManagerBookingDto | null>(null);

  isDirectModalOpen = signal<boolean>(false);

  isNoShowModalOpen = signal<boolean>(false);
  selectedBookingForNoShow = signal<ManagerBookingDto | null>(null);

  // Reassign Room Modal
  isReassignModalOpen = signal<boolean>(false);
  selectedBookingForReassign = signal<ManagerBookingDto | null>(null);
  availableRoomsForReassign = signal<ManagerAvailableRoomDto[]>([]);
  isLoadingReassignRooms = signal<boolean>(false);
  isSubmittingReassign = signal<boolean>(false);
  selectedReassignRoomId = signal<string>('');
  reassignReason = signal<string>('');

  readonly reassignModalConfig: BhModalConfig = {
    titleKey: 'Đổi phòng cho khách',
    confirmTextKey: 'Xác nhận đổi phòng',
    cancelTextKey: 'Common:Cancel',
    confirmVariant: 'primary',
    size: 'md',
    iconClass: 'fa-solid fa-right-left',
  };

  readonly reassignRoomOptions = computed<SelectOption[]>(() =>
    this.availableRoomsForReassign().map(r => {
      const tag = r.isSameRoomType ? 'Cùng hạng' : r.isUpgrade ? '⭐ Nâng hạng' : 'Khác hạng';
      return {
        value: r.roomId,
        label: `Phòng ${r.roomNumber} — ${r.roomTypeName} (${tag})`,
        sublabel: `Tầng ${r.floor} • ${r.basePrice.toLocaleString('vi-VN')} VNĐ/đêm`,
      };
    }),
  );

  constructor() {
    bindRealtimeRefresh(
      [RealtimeModules.Bookings, RealtimeModules.StayOperations, RealtimeModules.Guests],
      () => {
        const hotelId = this.propertyService.currentHotelId();
        if (hotelId) {
          this.loadBookings(hotelId);
        }
      },
    );
    effect(() => {
      const hotelId = this.propertyService.currentHotelId();
      if (hotelId) {
        this.currentPage.set(1);
        this.loadBookings(hotelId);
        this.loadRoomTypes(hotelId);
      }
    });
  }

  ngOnInit(): void {
    this.route.queryParams.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(params => {
      if (params['status']) {
        const statusVal = Number(params['status']);
        if (!Number.isNaN(statusVal) && this.selectedBookingStatus() !== (statusVal as BookingStatus)) {
          this.selectedBookingStatus.set(statusVal as BookingStatus);
          this.currentPage.set(1);
          const hotelId = this.propertyService.currentHotelId();
          if (hotelId) {
            this.loadBookings(hotelId);
          }
        }
      }

      const bookingId = params['bookingId'];
      if (!bookingId) return;

      const hotelId = this.propertyService.currentHotelId();
      if (hotelId) {
        this.openDeepLinkBooking(bookingId, hotelId);
      } else {
        this.pendingDeepLinkBookingId = bookingId;
      }

      void this.router.navigate([], {
        relativeTo: this.route,
        queryParams: { bookingId: null },
        queryParamsHandling: 'merge',
        replaceUrl: true,
      });
    });
  }

  private openDeepLinkBooking(bookingId: string, hotelId: string): void {
    const existing = this.bookings().find(b => b.id.toLowerCase() === bookingId.toLowerCase());
    if (existing) {
      this.openDetailModal(existing);
      return;
    }
    this.bookingService.get(bookingId, hotelId).subscribe({
      next: detail => this.openDetailModal(detail),
    });
  }

  loadRoomTypes(hotelId: string): void {
    this.roomService.getRoomTypes(hotelId).subscribe({
      next: types => this.roomTypes.set(types),
    });
  }

  loadBookings(hotelId: string): void {
    this.isLoading.set(true);

    this.bookingService
      .getList({
        hotelId,
        guestKeyword: this.searchTerm() || undefined,
        bookingStatus: this.selectedBookingStatus() || undefined,
        paymentStatus: this.selectedPaymentStatus() || undefined,
        maxResultCount: this.pageSize,
        skipCount: (this.currentPage() - 1) * this.pageSize,
      })
      .subscribe({
        next: res => {
          this.bookings.set(res.items || []);
          this.totalCount.set(res.totalCount || 0);
          this.isLoading.set(false);
          if (this.pendingDeepLinkBookingId) {
            const targetId = this.pendingDeepLinkBookingId;
            this.pendingDeepLinkBookingId = null;
            this.openDeepLinkBooking(targetId, hotelId);
          }
        },
        error: () => {
          this.bookings.set([]);
          this.totalCount.set(0);
          this.isLoading.set(false);
        },
      });
  }

  onFilterChange(): void {
    this.currentPage.set(1);
    const hotelId = this.propertyService.currentHotelId();
    if (hotelId) {
      this.loadBookings(hotelId);
    }
  }

  goToPage(page: number): void {
    const target = Math.max(1, Math.min(page, this.totalPages()));
    if (target === this.currentPage()) return;
    this.currentPage.set(target);
    const hotelId = this.propertyService.currentHotelId();
    if (hotelId) {
      this.loadBookings(hotelId);
    }
    this.scrollRestoration.scrollToTop();
  }

  openDetailModal(b: ManagerBookingDto): void {
    this.selectedBookingForDetail.set(b);
    this.isDetailModalOpen.set(true);
  }

  openDirectModal(): void {
    this.isDirectModalOpen.set(true);
  }

  openNoShowModal(b: ManagerBookingDto): void {
    this.selectedBookingForNoShow.set(b);
    this.isNoShowModalOpen.set(true);
  }

  canReassignRoom(b: ManagerBookingDto): boolean {
    return (
      b.bookingStatus === BookingStatus.Confirmed ||
      b.bookingStatus === BookingStatus.CheckedIn
    );
  }

  openReassignModal(b: ManagerBookingDto): void {
    const hotelId = this.propertyService.currentHotelId();
    if (!hotelId || !this.canReassignRoom(b)) return;

    this.selectedBookingForReassign.set(b);
    this.selectedReassignRoomId.set('');
    this.reassignReason.set('');
    this.availableRoomsForReassign.set([]);
    this.isReassignModalOpen.set(true);
    this.isLoadingReassignRooms.set(true);

    this.bookingService.getAvailableRooms(b.id, hotelId).subscribe({
      next: rooms => {
        this.availableRoomsForReassign.set(rooms);
        if (rooms.length > 0) {
          this.selectedReassignRoomId.set(rooms[0].roomId);
        }
        this.isLoadingReassignRooms.set(false);
      },
      error: err => {
        this.isLoadingReassignRooms.set(false);
        this.toastr.error(
          err?.error?.error?.message || 'Không thể tải danh sách phòng trống.',
          this.localization.instant('Toastr:Error'),
        );
      },
    });
  }

  submitReassignRoom(): void {
    const booking = this.selectedBookingForReassign();
    const hotelId = this.propertyService.currentHotelId();
    const newRoomId = this.selectedReassignRoomId();
    if (!booking || !hotelId || this.isSubmittingReassign()) return;

    if (!newRoomId) {
      this.toastr.warning('Vui lòng chọn phòng mới cần chuyển.', this.localization.instant('Toastr:Warning'));
      return;
    }

    this.isSubmittingReassign.set(true);
    this.bookingService
      .reassignRoom(booking.id, {
        hotelId,
        newRoomId,
        reason: this.reassignReason().trim() || undefined,
      })
      .subscribe({
        next: updated => {
          this.isSubmittingReassign.set(false);
          this.isReassignModalOpen.set(false);
          this.onBookingUpdated(updated);
          this.toastr.success(
            `Đã chuyển đơn ${updated.bookingCode} sang phòng ${updated.assignedRoomNumber || ''}.`,
            this.localization.instant('Toastr:Success'),
          );
        },
        error: err => {
          this.isSubmittingReassign.set(false);
          this.toastr.error(
            err?.error?.error?.message || 'Không thể đổi phòng cho đơn này.',
            this.localization.instant('Toastr:Error'),
          );
        },
      });
  }

  onBookingUpdated(updated: ManagerBookingDto): void {
    this.bookings.update(list => list.map(b => (b.id === updated.id ? updated : b)));
  }

  onDirectBookingCreated(created: ManagerBookingDto): void {
    this.bookings.update(list => [created, ...list]);
    this.totalCount.update(c => c + 1);
  }

  onNoShowProcessed(res: NoShowResultDto): void {
    this.bookings.update(list =>
      list.map(b =>
        b.id === res.bookingId
          ? {
              ...b,
              bookingStatus: res.bookingStatus,
              paymentStatus: res.paymentStatus,
              penaltyAmount: res.penaltyAmountApplied,
              assignedRoomNumber: undefined,
              roomAssignmentStatus: RoomAssignmentStatus.Unassigned,
            }
          : b,
      ),
    );
  }

  quickConfirm(b: ManagerBookingDto): void {
    const hotelId = this.propertyService.currentHotelId();
    if (!hotelId) return;

    this.bookingService.confirm(b.id, hotelId).subscribe({
      next: updated => this.onBookingUpdated(updated),
    });
  }

  getBookingBadgeClass(status: BookingStatus): string {
    switch (status) {
      case BookingStatus.Confirmed:
        return 'badge-bk-confirmed';
      case BookingStatus.CheckedIn:
        return 'badge-bk-checkedin';
      case BookingStatus.Completed:
        return 'badge-bk-completed';
      case BookingStatus.PendingPayment:
      case BookingStatus.PendingConfirmation:
        return 'badge-bk-pending';
      case BookingStatus.Rejected:
      case BookingStatus.Cancelled:
      case BookingStatus.NoShow:
        return 'badge-bk-danger';
      default:
        return '';
    }
  }

  getBookingStatusKey(status: BookingStatus): string {
    switch (status) {
      case BookingStatus.Confirmed:
        return 'Manager:Booking:Status_Confirmed';
      case BookingStatus.CheckedIn:
        return 'Manager:Booking:Status_CheckedIn';
      case BookingStatus.Completed:
        return 'Manager:Booking:Status_Completed';
      case BookingStatus.PendingPayment:
        return 'Manager:Booking:Status_PendingPayment';
      case BookingStatus.PendingConfirmation:
        return 'Manager:Booking:Status_Pending';
      case BookingStatus.Rejected:
        return 'Manager:Booking:Status_Rejected';
      case BookingStatus.Cancelled:
        return 'Manager:Booking:Status_Cancelled';
      case BookingStatus.NoShow:
        return 'Manager:Booking:Status_NoShow';
      default:
        return '';
    }
  }

  getPaymentBadgeClass(status: PaymentStatus): string {
    switch (status) {
      case PaymentStatus.Paid:
        return 'badge-pay-paid';
      case PaymentStatus.PartiallyPaid:
        return 'badge-pay-partially';
      case PaymentStatus.Refunded:
        return 'badge-pay-refunded';
      default:
        return 'badge-pay-unpaid';
    }
  }

  getAssignedRoomCount(b: ManagerBookingDto): number {
    if (!b.assignedRoomNumber) return 0;
    return b.assignedRoomNumber.split(',').filter(s => s.trim().length > 0).length;
  }

  getPaymentStatusKey(status: PaymentStatus): string {
    switch (status) {
      case PaymentStatus.Paid:
        return 'Manager:Booking:PaymentStatus_Paid';
      case PaymentStatus.PartiallyPaid:
        return 'Manager:Booking:PaymentStatus_PartiallyPaid';
      case PaymentStatus.Refunded:
        return 'Manager:Booking:PaymentStatus_Refunded';
      default:
        return 'Manager:Booking:PaymentStatus_Unpaid';
    }
  }
}
