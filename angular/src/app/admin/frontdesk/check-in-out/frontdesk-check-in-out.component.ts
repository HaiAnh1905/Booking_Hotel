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
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { LocalizationPipe, LocalizationService } from '@abp/ng.core';
import { BhEmptyStateComponent } from '../../../shared/components/empty-state/bh-empty-state.component';
import { BhLoadingSpinnerComponent } from '../../../shared/components/loading-spinner/bh-loading-spinner.component';
import { BhModalComponent } from '../../../shared/components/modal/bh-modal.component';
import {
  BhSearchableSelectComponent,
  SelectOption,
} from '../../../shared/components/searchable-select/bh-searchable-select.component';
import { BhToastrService } from '../../../shared/components/toastr/bh-toastr.service';
import { BhModalConfig } from '../../../shared/models/ui-models';
import { PropertyContextService } from '../../services/property-context.service';
import { bindRealtimeRefresh } from '../../../shared/services/realtime/realtime-connection.service';
import { RealtimeModules } from '../../../shared/services/realtime/realtime.models';
import { ApprovalTicketType } from '../../services/operational-approval.service';
import { FrontdeskApprovalModalComponent } from '../components/frontdesk-approval-modal.component';
import {
  FrontdeskCheckoutModalComponent,
  FrontdeskCheckoutTarget,
} from '../components/frontdesk-checkout-modal/frontdesk-checkout-modal.component';
import {
  BookingStatus,
  CheckInRoomCandidateDto,
  CheckInRoomUnavailabilityReason,
  EarlyCheckInBlockReason,
  FrontdeskAvailableRoomDto,
  FrontdeskReservationListItemDto,
  FrontdeskService,
  PreviewFrontdeskCheckInResultDto,
  RoomAssignmentStatus,
} from '../../services/frontdesk/frontdesk.service';

import { BhDatePipe } from '../../../shared/pipes/bh-date.pipe';
@Component({
  selector: 'bh-frontdesk-check-in-out',
  standalone: true,
  imports: [
    BhDatePipe,
    CommonModule,
    FormsModule,
    LocalizationPipe,
    BhEmptyStateComponent,
    BhLoadingSpinnerComponent,
    BhModalComponent,
    BhSearchableSelectComponent,
    FrontdeskCheckoutModalComponent,
    FrontdeskApprovalModalComponent,
  ],
  templateUrl: './frontdesk-check-in-out.component.html',
  styleUrls: ['./frontdesk-check-in-out.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FrontdeskCheckInOutComponent implements OnInit {
  readonly propertyService = inject(PropertyContextService);
  private frontdeskService = inject(FrontdeskService);
  private toastr = inject(BhToastrService);
  private localization = inject(LocalizationService);
  private route = inject(ActivatedRoute);
  private destroyRef = inject(DestroyRef);
  private router = inject(Router);

  readonly RoomAssignmentStatus = RoomAssignmentStatus;
  readonly EarlyCheckInBlockReason = EarlyCheckInBlockReason;
  readonly CheckInRoomUnavailabilityReason = CheckInRoomUnavailabilityReason;
  readonly ApprovalTicketType = ApprovalTicketType;
  readonly activeTab = signal<'checkin' | 'checkout'>('checkin');
  readonly searchQuery = signal<string>('');
  readonly isLoading = signal<boolean>(false);
  readonly isBusy = signal<boolean>(false);

  readonly checkInList = signal<FrontdeskReservationListItemDto[]>([]);
  readonly checkOutList = signal<FrontdeskReservationListItemDto[]>([]);

  // Check-in Modal State
  readonly isCheckInModalOpen = signal<boolean>(false);
  readonly activeBooking = signal<FrontdeskReservationListItemDto | null>(null);
  readonly availableRooms = signal<FrontdeskAvailableRoomDto[]>([]);
  readonly checkInPreview = signal<PreviewFrontdeskCheckInResultDto | null>(null);
  readonly isPreviewLoading = signal<boolean>(false);
  readonly checkInRoomId = signal<string>('');
  readonly checkInRoomIds = signal<string[]>([]);
  readonly checkInGuestName = signal<string>('');
  readonly checkInGuestPhone = signal<string>('');
  readonly checkInGuestEmail = signal<string>('');
  readonly checkInIdentityNumber = signal<string>('');
  readonly checkInNotes = signal<string>('');

  // RM-019 Early Check-in Consent & Hybrid Waiver State
  readonly guestAgreedToEarlyFee = signal<boolean>(false);
  readonly waiveEarlyFee = signal<boolean>(false);
  readonly waiveEarlyFeeReason = signal<string>('');
  readonly isApprovalModalOpen = signal<boolean>(false);

  readonly requiredRoomsCount = computed(() => Math.max(1, this.activeBooking()?.roomsCount ?? 1));
  readonly isMultiRoomCheckIn = computed(() => this.requiredRoomsCount() > 1);

  readonly assignedUnavailableRooms = computed<CheckInRoomCandidateDto[]>(() =>
    (this.checkInPreview()?.roomCandidates || []).filter(
      r => r.isAssignedToThisBooking && !r.isEligibleForCheckIn,
    ),
  );

  readonly effectiveFeeForSubmission = computed<number>(() => {
    const p = this.checkInPreview();
    if (!p || !p.isEarlyCheckIn || !p.canProceed) return 0;
    if (p.hasApprovedWaiverTicket) return 0;
    if (p.canWaiveEarlyCheckInFee && this.waiveEarlyFee()) return 0;
    return p.calculatedEarlyCheckInFee ?? 0;
  });

  readonly projectedTotalForDisplay = computed<number>(() => {
    const p = this.checkInPreview();
    if (!p) return 0;
    return p.currentTotalAmount + this.effectiveFeeForSubmission();
  });

  readonly projectedOutstandingForDisplay = computed<number>(() => {
    const p = this.checkInPreview();
    if (!p) return 0;
    return Math.max(0, this.projectedTotalForDisplay() - p.totalPaidAmount);
  });

  readonly isCheckInConfirmDisabled = computed<boolean>(() => {
    if (this.isPreviewLoading()) return true;
    const p = this.checkInPreview();
    if (!p || !p.canProceed) return true;
    return false;
  });

  // Check-out Modal State (RM-017 Shared Checkout Modal)
  readonly isCheckOutModalOpen = signal<boolean>(false);
  readonly checkOutTarget = signal<FrontdeskCheckoutTarget | null>(null);

  private pendingBookingId: string | null = null;

  readonly roomOptions = computed<SelectOption[]>(() =>
    this.availableRooms().map(r => ({
      value: r.roomId,
      label: `${r.roomNumber} (${r.roomTypeName})`,
      sublabel: this.localization.instant('RoomRack:FloorX', String(r.floor)),
    })),
  );

  readonly checkInModalConfig: BhModalConfig = {
    titleKey: 'Frontdesk:CheckInModalTitle',
    confirmTextKey: 'Frontdesk:CheckInButton',
    cancelTextKey: 'Common:Cancel',
    confirmVariant: 'primary',
    size: 'lg',
    iconClass: 'fa-solid fa-user-check',
  };

  readonly checkOutModalConfig: BhModalConfig = {
    titleKey: 'Frontdesk:CheckOutModalTitle',
    confirmTextKey: 'Frontdesk:CheckOutButton',
    cancelTextKey: 'Common:Cancel',
    confirmVariant: 'danger',
    size: 'md',
    iconClass: 'fa-solid fa-door-open',
  };

  constructor() {
    effect(() => {
      const hotelId = this.propertyService.currentHotelId();
      if (hotelId) {
        this.loadData(hotelId);
      } else {
        this.checkInList.set([]);
        this.checkOutList.set([]);
      }
    });

    bindRealtimeRefresh([RealtimeModules.Bookings, RealtimeModules.StayOperations, RealtimeModules.Rooms], () => {
      const hotelId = this.propertyService.currentHotelId();
      if (hotelId) {
        this.loadData(hotelId);
      }
    });
  }

  ngOnInit(): void {
    const initialTab = this.route.snapshot.data['initialTab'];
    if (initialTab === 'checkin' || initialTab === 'checkout') {
      this.activeTab.set(initialTab);
    }

    this.route.queryParams.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(params => {
      if (params['tab'] === 'checkin' || params['tab'] === 'checkout') {
        this.activeTab.set(params['tab']);
      }
      if (params['bookingId']) {
        this.pendingBookingId = params['bookingId'];
        this.tryOpenPendingBooking();
      }
    });
  }

  switchTab(tab: 'checkin' | 'checkout'): void {
    this.activeTab.set(tab);
    this.loadData();
  }

  loadData(hotelId?: string | null): void {
    const targetHotelId = hotelId ?? this.propertyService.currentHotelId();
    if (!targetHotelId) return;

    this.isLoading.set(true);
    const status =
      this.activeTab() === 'checkin' ? BookingStatus.Confirmed : BookingStatus.CheckedIn;

    this.frontdeskService
      .getReservations({
        hotelId: targetHotelId,
        keyword: this.searchQuery(),
        bookingStatus: status,
        skipCount: 0,
        maxResultCount: 50,
      })
      .subscribe({
        next: res => {
          if (this.activeTab() === 'checkin') {
            this.checkInList.set(res.items || []);
          } else {
            this.checkOutList.set(res.items || []);
          }
          this.isLoading.set(false);
          this.tryOpenPendingBooking();
        },
        error: err => {
          this.isLoading.set(false);
          this.toastr.error(
            err?.error?.error?.message || this.localization.instant('Frontdesk:LoadError'),
          );
        },
      });
  }

  private tryOpenPendingBooking(): void {
    if (!this.pendingBookingId) return;
    const list = this.activeTab() === 'checkin' ? this.checkInList() : this.checkOutList();
    const match = list.find(b => b.id === this.pendingBookingId);
    if (match) {
      this.pendingBookingId = null;
      if (this.activeTab() === 'checkin') {
        this.openCheckInModal(match);
      } else {
        this.openCheckOutModal(match);
      }
    }
  }

  isDateDifferentFromToday(dateStr: string): boolean {
    const d = new Date(dateStr);
    const now = new Date();
    return (
      d.getFullYear() !== now.getFullYear() ||
      d.getMonth() !== now.getMonth() ||
      d.getDate() !== now.getDate()
    );
  }

  private getTodayIso(): string {
    const now = new Date();
    return `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}-${String(now.getDate()).padStart(2, '0')}`;
  }

  private extractIsoDate(dateStr: string): string {
    if (!dateStr) return '';
    return dateStr.split('T')[0];
  }

  isBeforeCheckInDate(checkInDate: string): boolean {
    const ci = this.extractIsoDate(checkInDate);
    return !!ci && this.getTodayIso() < ci;
  }

  isPastCheckOutDate(checkOutDate: string): boolean {
    const co = this.extractIsoDate(checkOutDate);
    return !!co && this.getTodayIso() >= co;
  }

  canCheckInNow(item: FrontdeskReservationListItemDto): boolean {
    return (
      !this.isBeforeCheckInDate(item.checkInDate) && !this.isPastCheckOutDate(item.checkOutDate)
    );
  }

  formatDateShort(dateStr: string): string {
    const parts = this.extractIsoDate(dateStr).split('-');
    return parts.length === 3 ? `${parts[2]}/${parts[1]}/${parts[0]}` : dateStr;
  }

  openCheckInModal(item: FrontdeskReservationListItemDto): void {
    if (this.isBeforeCheckInDate(item.checkInDate)) {
      this.toastr.warning(
        this.localization.instant(
          'Frontdesk:CheckInNotYetAvailable',
          this.formatDateShort(item.checkInDate),
        ),
      );
      return;
    }
    if (this.isPastCheckOutDate(item.checkOutDate)) {
      this.toastr.warning(
        this.localization.instant(
          'Frontdesk:CheckInExpired',
          this.formatDateShort(item.checkOutDate),
        ),
      );
      return;
    }

    const hotelId = this.propertyService.currentHotelId();
    if (!hotelId) return;

    this.activeBooking.set(item);
    this.checkInGuestName.set(item.guestFullName);
    this.checkInGuestPhone.set(item.guestPhone);
    this.checkInGuestEmail.set(item.guestEmail || '');
    this.checkInIdentityNumber.set(item.guestIdentityNumberMasked || '');
    this.checkInNotes.set('');
    this.guestAgreedToEarlyFee.set(false);
    this.waiveEarlyFee.set(false);
    this.waiveEarlyFeeReason.set('');
    this.checkInPreview.set(null);

    const preReadyIds =
      item.assignedRooms && item.assignedRooms.length > 0
        ? item.assignedRooms.filter(r => r.isReadyForCheckIn).map(r => r.roomId)
        : item.assignedRoomIsReady && item.assignedRoomId
          ? [item.assignedRoomId]
          : [];
    this.checkInRoomIds.set(preReadyIds);
    this.checkInRoomId.set(preReadyIds[0] || '');
    this.availableRooms.set([]);
    this.isCheckInModalOpen.set(true);

    this.loadCheckInPreview(item.id, hotelId);
  }

  loadCheckInPreview(bookingId?: string, hotelIdArg?: string | null): void {
    const targetBookingId = bookingId ?? this.activeBooking()?.id;
    const hotelId = hotelIdArg ?? this.propertyService.currentHotelId();
    if (!targetBookingId || !hotelId) return;

    this.isPreviewLoading.set(true);
    const neededCount = this.requiredRoomsCount();

    this.frontdeskService.previewCheckIn(targetBookingId, { hotelId }).subscribe({
      next: preview => {
        this.checkInPreview.set(preview);
        const cleanRooms: FrontdeskAvailableRoomDto[] = (preview.roomCandidates || [])
          .filter(r => r.isEligibleForCheckIn)
          .map(r => ({
            roomId: r.roomId,
            roomNumber: r.roomNumber,
            floor: r.floor,
            building: r.building,
            roomTypeId: r.roomTypeId,
            roomTypeName: r.roomTypeName,
            occupancyStatus: r.occupancyStatus,
            housekeepingStatus: r.housekeepingStatus,
            isReadyForImmediateCheckIn: true,
            isCurrentlyAssignedToThisBooking: r.isAssignedToThisBooking,
          }));

        this.availableRooms.set(cleanRooms);
        const validSet = new Set(cleanRooms.map(r => r.roomId));
        const selected = this.checkInRoomIds().filter(id => validSet.has(id));
        for (const r of cleanRooms) {
          if (selected.length >= neededCount) break;
          if (!selected.includes(r.roomId)) {
            selected.push(r.roomId);
          }
        }
        this.checkInRoomIds.set(selected);
        this.checkInRoomId.set(selected[0] || '');
        this.isPreviewLoading.set(false);
      },
      error: err => {
        this.isPreviewLoading.set(false);
        this.toastr.error(
          err?.error?.error?.message || this.localization.instant('Frontdesk:LoadError'),
        );
      },
    });
  }

  formatHotelClock(isoDateTime: string): string {
    if (!isoDateTime) return '';
    const timePart = isoDateTime.split('T')[1];
    return timePart ? timePart.substring(0, 5) : isoDateTime;
  }

  getBlockReasonText(p: PreviewFrontdeskCheckInResultDto): string {
    switch (p.blockReason) {
      case EarlyCheckInBlockReason.PolicyDisabled:
        return this.localization.instant('Frontdesk:EarlyCheckInBlock_4', p.standardCheckInTime);
      case EarlyCheckInBlockReason.BeforeEarliestAllowedTime:
        return this.localization.instant(
          'Frontdesk:EarlyCheckInBlock_5',
          p.earliestAllowedCheckInTime,
        );
      case EarlyCheckInBlockReason.InsufficientCleanRooms:
        return this.localization.instant('Frontdesk:EarlyCheckInBlock_7', String(p.roomsCount));
      default:
        return this.localization.instant(`Frontdesk:EarlyCheckInBlock_${p.blockReason}`);
    }
  }

  getRoomUnavailabilityText(r: CheckInRoomCandidateDto): string {
    if (r.unavailabilityReason === CheckInRoomUnavailabilityReason.SameDayBookingConflict) {
      return this.localization.instant(
        'Frontdesk:EarlyCheckInRoomReason_5',
        r.conflictingBookingCode || '—',
        r.conflictingGuestName || '—',
      );
    }
    return this.localization.instant(`Frontdesk:EarlyCheckInRoomReason_${r.unavailabilityReason}`);
  }

  openEarlyCheckInApprovalModal(): void {
    this.isApprovalModalOpen.set(true);
  }

  onApprovalTicketSubmitted(): void {
    this.isApprovalModalOpen.set(false);
    this.loadCheckInPreview();
  }

  isCheckInRoomSelected(roomId: string): boolean {
    return this.checkInRoomIds().includes(roomId);
  }

  toggleCheckInRoom(roomId: string): void {
    const current = this.checkInRoomIds();
    if (current.includes(roomId)) {
      const next = current.filter(id => id !== roomId);
      this.checkInRoomIds.set(next);
      this.checkInRoomId.set(next[0] || '');
      return;
    }
    const maxRooms = this.requiredRoomsCount();
    if (current.length >= maxRooms) {
      this.toastr.warning(
        this.localization.instant('Frontdesk:MultiRoomMaxReached', String(maxRooms)),
      );
      return;
    }
    const next = [...current, roomId];
    this.checkInRoomIds.set(next);
    this.checkInRoomId.set(next[0] || '');
  }

  submitCheckIn(): void {
    const booking = this.activeBooking();
    const hotelId = this.propertyService.currentHotelId();
    const preview = this.checkInPreview();
    if (!booking || !hotelId || !preview) return;

    if (!preview.canProceed) {
      this.toastr.warning(this.getBlockReasonText(preview));
      return;
    }

    const neededCount = this.requiredRoomsCount();
    const selectedRoomIds = this.isMultiRoomCheckIn()
      ? this.checkInRoomIds()
      : this.checkInRoomId()
        ? [this.checkInRoomId()]
        : [];

    if (selectedRoomIds.length < neededCount) {
      this.toastr.warning(
        neededCount > 1
          ? this.localization.instant(
              'Frontdesk:CheckInIncompleteRoomsWarning',
              String(neededCount),
            )
          : this.localization.instant('Frontdesk:NoAvailableRooms'),
      );
      return;
    }
    if (this.checkInIdentityNumber().trim().length < 6) {
      this.toastr.warning(this.localization.instant('BookingHotel:FrontdeskIdentityRequired'));
      return;
    }

    const usingDirectWaive =
      preview.isEarlyCheckIn &&
      preview.calculatedEarlyCheckInFee > 0 &&
      !preview.hasApprovedWaiverTicket &&
      preview.canWaiveEarlyCheckInFee &&
      this.waiveEarlyFee();

    if (usingDirectWaive && this.waiveEarlyFeeReason().trim().length < 5) {
      this.toastr.warning(
        this.localization.instant('BookingHotel:EarlyCheckInWaiveReasonRequired'),
      );
      return;
    }

    const effectiveFee = this.effectiveFeeForSubmission();
    if (effectiveFee > 0 && !this.guestAgreedToEarlyFee()) {
      this.toastr.warning(
        this.localization.instant('BookingHotel:EarlyCheckInGuestAgreementRequired'),
      );
      return;
    }

    this.isBusy.set(true);
    this.frontdeskService
      .checkIn(booking.id, {
        hotelId,
        roomId: selectedRoomIds[0],
        roomIds: selectedRoomIds,
        guestFullName: this.checkInGuestName().trim(),
        guestPhone: this.checkInGuestPhone().trim(),
        guestEmail: this.checkInGuestEmail().trim() || null,
        identityNumber: this.checkInIdentityNumber().trim(),
        frontdeskNotes: this.checkInNotes().trim() || null,
        expectedEarlyCheckInFee: preview.isEarlyCheckIn ? preview.calculatedEarlyCheckInFee : null,
        guestAgreedToEarlyCheckInFee: effectiveFee > 0 ? this.guestAgreedToEarlyFee() : false,
        waiveEarlyCheckInFee: usingDirectWaive,
        earlyCheckInWaiveReason: usingDirectWaive ? this.waiveEarlyFeeReason().trim() : null,
        approvalTicketId: preview.hasApprovedWaiverTicket
          ? (preview.approvalTicket?.id ?? null)
          : null,
      })
      .subscribe({
        next: () => {
          this.isBusy.set(false);
          this.isCheckInModalOpen.set(false);
          this.toastr.success(
            this.localization.instant('Frontdesk:CheckInSuccess', booking.bookingCode),
          );
          this.loadData(hotelId);
        },
        error: err => {
          this.isBusy.set(false);
          const errCode = err?.error?.error?.code;
          if (errCode === 'BookingHotel:EarlyCheckInFeeChanged') {
            this.toastr.warning(
              this.localization.instant('Frontdesk:EarlyCheckInFeeChangedReload'),
            );
            this.guestAgreedToEarlyFee.set(false);
            this.loadCheckInPreview(booking.id, hotelId);
            return;
          }
          this.toastr.error(
            err?.error?.error?.message || this.localization.instant('Frontdesk:LoadError'),
          );
        },
      });
  }

  openCheckOutModal(item: FrontdeskReservationListItemDto): void {
    this.activeBooking.set(item);
    this.checkOutTarget.set({
      id: item.id,
      bookingCode: item.bookingCode,
      guestFullName: item.guestFullName,
      assignedRoomNumber: item.assignedRoomNumber,
      checkOutDate: item.checkOutDate,
      totalAmount: item.totalAmount,
      totalPaidAmount: item.totalPaidAmount ?? 0,
      outstandingAmount: item.outstandingAmount ?? 0,
      paymentStatus: item.paymentStatus,
    });
    this.isCheckOutModalOpen.set(true);
  }

  onCheckedOut(): void {
    this.isCheckOutModalOpen.set(false);
    this.loadData();
  }

  onCollectPaymentFromCheckout(bookingId: string): void {
    this.isCheckOutModalOpen.set(false);
    this.router.navigate(['/frontdesk/reservations'], {
      queryParams: { bookingId, collectPayment: '1' },
    });
  }
}
