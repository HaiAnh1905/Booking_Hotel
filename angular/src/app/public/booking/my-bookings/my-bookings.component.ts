import { ChangeDetectionStrategy, Component, DestroyRef, OnDestroy, OnInit, computed, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterModule } from '@angular/router';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { LocalizationPipe, LocalizationService, SessionStateService } from '@abp/ng.core';
import { BhLoadingSpinnerComponent } from '../../../shared/components/loading-spinner/bh-loading-spinner.component';
import { BhEmptyStateComponent } from '../../../shared/components/empty-state/bh-empty-state.component';
import { BhModalComponent } from '../../../shared/components/modal/bh-modal.component';
import { BhSearchableSelectComponent, SelectOption } from '../../../shared/components/searchable-select/bh-searchable-select.component';
import { BhToastrService } from '../../../shared/components/toastr/bh-toastr.service';
import { bindRealtimeRefresh } from '../../../shared/services/realtime/realtime-connection.service';
import { RealtimeModules } from '../../../shared/services/realtime/realtime.models';
import { BhModalConfig } from '../../../shared/models/ui-models';
import {
  BookingPaymentPolicy,
  BookingStatus,
  CustomerBookingDetailDto,
  CustomerBookingSummaryDto,
  PaymentMethod,
  PaymentStatus,
  PaymentTransactionStatus,
} from '../../models/customer-booking.models';
import { CustomerBookingService } from '../../services/customer-booking.service';
import { BookingPaymentService } from '../../services/booking-payment.service';
import { CustomerNotificationsRefreshService } from '../../services/customer-notifications-refresh.service';
import { CustomerReviewDto, ReviewService } from '../../services/review.service';

import { BhDatePipe } from '../../../shared/pipes/bh-date.pipe';
@Component({
  selector: 'app-my-bookings',
  standalone: true,
  imports: [ BhDatePipe, 
    CommonModule,
    FormsModule,
    RouterModule,
    LocalizationPipe,
    BhLoadingSpinnerComponent,
    BhEmptyStateComponent,
    BhModalComponent,
    BhSearchableSelectComponent,
  ],
  templateUrl: './my-bookings.component.html',
  styleUrls: ['./my-bookings.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MyBookingsComponent implements OnInit, OnDestroy {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  private readonly bookingService = inject(CustomerBookingService);
  private readonly paymentService = inject(BookingPaymentService);
  private readonly reviewService = inject(ReviewService);
  private readonly notificationsRefresh = inject(CustomerNotificationsRefreshService);
  private readonly toastr = inject(BhToastrService);
  private readonly localization = inject(LocalizationService);
  private readonly sessionState = inject(SessionStateService);
  private readonly currentLang = toSignal(this.sessionState.getLanguage$(), { initialValue: 'vi' });

  readonly BookingStatus = BookingStatus;
  readonly PaymentStatus = PaymentStatus;
  readonly PaymentMethod = PaymentMethod;
  readonly PaymentTransactionStatus = PaymentTransactionStatus;
  readonly payingBookingId = signal<string | null>(null);
  readonly nowMs = signal<number>(Date.now());
  private countdownTimer: ReturnType<typeof setInterval> | null = null;

  readonly bookings = signal<CustomerBookingSummaryDto[]>([]);
  readonly totalCount = signal<number>(0);
  readonly isLoading = signal<boolean>(true);
  readonly selectedStatus = signal<BookingStatus | ''>('');

  readonly detailModalOpen = signal<boolean>(false);
  readonly isLoadingDetail = signal<boolean>(false);
  readonly selectedDetail = signal<CustomerBookingDetailDto | null>(null);
  private lastAutoOpenedBookingId: string | null = null;

  // Customer Reviews (RM-033)
  readonly starValues = [1, 2, 3, 4, 5];
  readonly myReviews = signal<CustomerReviewDto[]>([]);
  readonly reviewsByBookingId = computed<Map<string, CustomerReviewDto>>(() => {
    const map = new Map<string, CustomerReviewDto>();
    for (const r of this.myReviews()) {
      map.set(r.bookingId, r);
    }
    return map;
  });

  readonly reviewModalOpen = signal<boolean>(false);
  readonly reviewModalMode = signal<'create' | 'edit' | 'view'>('create');
  readonly reviewTargetBooking = signal<CustomerBookingSummaryDto | CustomerBookingDetailDto | null>(null);
  readonly activeReview = signal<CustomerReviewDto | null>(null);
  readonly isSubmittingReview = signal<boolean>(false);
  readonly reviewCleanliness = signal<number>(0);
  readonly reviewStaff = signal<number>(0);
  readonly reviewAmenities = signal<number>(0);
  readonly reviewLocation = signal<number>(0);
  readonly reviewComment = signal<string>('');
  readonly reviewAnonymous = signal<boolean>(false);
  readonly reviewPhotoUrls = signal<string[]>([]);
  readonly isUploadingReviewPhoto = signal<boolean>(false);
  readonly maxReviewPhotos = 5;
  readonly hoverCriterion = signal<'cleanliness' | 'staff' | 'amenities' | 'location' | null>(null);
  readonly hoverStar = signal<number>(0);

  // Delete Review Confirmation Modal
  readonly deleteReviewModalOpen = signal<boolean>(false);
  readonly isDeletingReview = signal<boolean>(false);
  readonly deleteReviewModalConfig: BhModalConfig = {
    titleKey: '::Reviews:DeleteModalTitle',
    iconClass: 'bi bi-trash3-fill text-danger',
    confirmTextKey: '::Reviews:DeleteConfirmBtn',
    cancelTextKey: '::Common:Cancel',
    confirmVariant: 'danger',
    size: 'sm',
  };

  readonly ratedCriteriaCount = computed<number>(() => {
    const scores = [
      this.reviewCleanliness(),
      this.reviewStaff(),
      this.reviewAmenities(),
      this.reviewLocation(),
    ];
    return scores.filter(s => s >= 1 && s <= 5).length;
  });

  readonly computedReviewOverall = computed<number | null>(() => {
    const scores = [
      this.reviewCleanliness(),
      this.reviewStaff(),
      this.reviewAmenities(),
      this.reviewLocation(),
    ].filter(s => s >= 1 && s <= 5);
    if (scores.length === 0) return null;
    const avg = scores.reduce((a, b) => a + b, 0) / scores.length;
    return Math.round(avg * 10) / 10;
  });

  readonly reviewModalConfig = computed<BhModalConfig>(() => {
    const mode = this.reviewModalMode();
    if (mode === 'view') {
      return {
        titleKey: '::Reviews:ModalViewTitle',
        iconClass: 'bi bi-star-fill text-warning',
        confirmTextKey: '::PublicDiscovery:SummaryCloseButton',
        confirmVariant: 'primary',
        hideCancelButton: true,
        size: 'lg',
      };
    }
    if (mode === 'edit') {
      return {
        titleKey: '::Reviews:ModalEditTitle',
        iconClass: 'bi bi-pencil-square text-warning',
        confirmTextKey: '::Reviews:SaveEditBtn',
        cancelTextKey: '::Common:Cancel',
        confirmVariant: 'primary',
        size: 'lg',
      };
    }
    return {
      titleKey: '::Reviews:ModalCreateTitle',
      iconClass: 'bi bi-star-fill text-warning',
      confirmTextKey: '::Reviews:SubmitBtn',
      cancelTextKey: '::Common:Cancel',
      confirmVariant: 'primary',
      size: 'lg',
    };
  });

  // Customer Self-Cancellation Modal
  readonly cancelModalOpen = signal<boolean>(false);
  readonly cancelTarget = signal<CustomerBookingSummaryDto | CustomerBookingDetailDto | null>(null);
  readonly cancelReason = signal<string>('');
  readonly isCancelling = signal<boolean>(false);

  readonly cancelModalConfig: BhModalConfig = {
    titleKey: '::CustomerBooking:CancelModalTitle',
    iconClass: 'bi bi-x-octagon-fill text-danger',
    confirmTextKey: '::CustomerBooking:CancelConfirmButton',
    cancelTextKey: '::Common:Cancel',
    confirmVariant: 'danger',
    size: 'md',
  };

  private readonly cancelPresetKeys = [
    '::CustomerBooking:CancelPreset:ChangePlans',
    '::CustomerBooking:CancelPreset:WrongDates',
    '::CustomerBooking:CancelPreset:BetterOption',
    '::CustomerBooking:CancelPreset:Personal',
  ];

  readonly cancelReasonPresets = computed<string[]>(() => {
    void this.currentLang();
    return this.cancelPresetKeys.map(k => this.localization.instant(k));
  });

  readonly detailModalConfig: BhModalConfig = {
    titleKey: '::CustomerBooking:DetailModalTitle',
    iconClass: 'bi bi-journal-text text-danger',
    confirmTextKey: '::PublicDiscovery:SummaryCloseButton',
    confirmVariant: 'primary',
    hideCancelButton: true,
    size: 'lg',
  };

  readonly statusFilterOptions: { value: BookingStatus | ''; labelKey: string }[] = [
    { value: '', labelKey: '::CustomerBooking:FilterAllStatuses' },
    { value: BookingStatus.PendingConfirmation, labelKey: '::CustomerBooking:BookingStatus:PendingConfirmation' },
    { value: BookingStatus.PendingPayment, labelKey: '::CustomerBooking:BookingStatus:PendingPayment' },
    { value: BookingStatus.Confirmed, labelKey: '::CustomerBooking:BookingStatus:Confirmed' },
    { value: BookingStatus.CheckedIn, labelKey: '::CustomerBooking:BookingStatus:CheckedIn' },
    { value: BookingStatus.Completed, labelKey: '::CustomerBooking:BookingStatus:Completed' },
    { value: BookingStatus.Cancelled, labelKey: '::CustomerBooking:BookingStatus:Cancelled' },
  ];

  readonly statusSelectOptions = computed<SelectOption[]>(() => {
    void this.currentLang();
    return this.statusFilterOptions.map(opt => ({
      value: opt.value,
      label: this.localization.instant(opt.labelKey),
    }));
  });

  constructor() {
    bindRealtimeRefresh([RealtimeModules.Bookings, RealtimeModules.StayOperations], () => {
      this.loadBookings();
      this.loadMyReviews();
    });
  }

  ngOnInit(): void {
    this.loadBookings();
    this.loadMyReviews();
    this.route.queryParamMap.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(params => {
      const bookingId = (params.get('bookingId') || '').trim();
      if (bookingId && bookingId !== this.lastAutoOpenedBookingId) {
        this.lastAutoOpenedBookingId = bookingId;
        this.openDetailById(bookingId, true);
      }
    });
    this.countdownTimer = setInterval(() => {
      this.nowMs.set(Date.now());
    }, 1000);
  }

  ngOnDestroy(): void {
    if (this.countdownTimer) {
      clearInterval(this.countdownTimer);
      this.countdownTimer = null;
    }
  }

  getPaymentRemainingSeconds(item: CustomerBookingSummaryDto): number | null {
    if (item.bookingStatus !== BookingStatus.PendingPayment || !item.paymentExpiresAt) {
      return null;
    }
    const expiresMs = new Date(item.paymentExpiresAt).getTime();
    if (Number.isNaN(expiresMs)) return null;
    return Math.max(0, Math.floor((expiresMs - this.nowMs()) / 1000));
  }

  isPaymentExpired(item: CustomerBookingSummaryDto): boolean {
    const remaining = this.getPaymentRemainingSeconds(item);
    return remaining !== null && remaining <= 0;
  }

  formatCountdown(totalSeconds: number): string {
    const mins = Math.floor(totalSeconds / 60);
    const secs = totalSeconds % 60;
    return `${String(mins).padStart(2, '0')}:${String(secs).padStart(2, '0')}`;
  }

  onStatusFilterChange(value: BookingStatus | '' | null): void {
    this.selectedStatus.set(value === null || value === undefined ? '' : value);
    this.loadBookings();
  }

  loadBookings(): void {
    this.isLoading.set(true);
    const status = this.selectedStatus();
    this.bookingService
      .getMyBookings({
        bookingStatus: status === '' ? undefined : status,
        skipCount: 0,
        maxResultCount: 30,
      })
      .subscribe({
        next: res => {
          this.bookings.set(res.items || []);
          this.totalCount.set(res.totalCount || 0);
          this.isLoading.set(false);
        },
        error: () => {
          this.bookings.set([]);
          this.isLoading.set(false);
        },
      });
  }

  openDetail(item: CustomerBookingSummaryDto): void {
    this.openDetailById(item.id);
  }

  openDetailById(bookingId: string, clearQueryParamAfterLoad = false): void {
    this.detailModalOpen.set(true);
    this.isLoadingDetail.set(true);
    this.selectedDetail.set(null);

    const clearBookingIdQueryParam = () => {
      if (!clearQueryParamAfterLoad) return;
      void this.router.navigate([], {
        relativeTo: this.route,
        queryParams: { bookingId: null },
        queryParamsHandling: 'merge',
        replaceUrl: true,
      });
    };

    this.bookingService.getDetail(bookingId).subscribe({
      next: detail => {
        this.selectedDetail.set(detail);
        this.isLoadingDetail.set(false);
        clearBookingIdQueryParam();
      },
      error: err => {
        this.isLoadingDetail.set(false);
        this.detailModalOpen.set(false);
        this.lastAutoOpenedBookingId = null;
        clearBookingIdQueryParam();
        const status = err?.status;
        const message =
          status === 404 || status === 403
            ? this.localization.instant('::CustomerBooking:DetailNotFoundOrWrongAccount')
            : err?.error?.error?.message ||
              this.localization.instant('::PublicDiscovery:LoadError');
        this.toastr.error(message);
      },
    });
  }

  closeDetail(): void {
    this.detailModalOpen.set(false);
    this.lastAutoOpenedBookingId = null;
  }

  canCancelBooking(item: CustomerBookingSummaryDto): boolean {
    if (item.canCancel !== undefined) {
      return item.canCancel;
    }
    return (
      item.bookingStatus === BookingStatus.PendingConfirmation ||
      item.bookingStatus === BookingStatus.PendingPayment ||
      item.bookingStatus === BookingStatus.Confirmed
    );
  }

  openCancelModal(item: CustomerBookingSummaryDto | CustomerBookingDetailDto): void {
    this.cancelTarget.set(item);
    this.cancelReason.set('');
    this.cancelModalOpen.set(true);
  }

  closeCancelModal(): void {
    if (this.isCancelling()) return;
    this.cancelModalOpen.set(false);
    this.cancelTarget.set(null);
    this.cancelReason.set('');
  }

  selectCancelPreset(preset: string): void {
    this.cancelReason.set(preset);
  }

  isCancelPresetActive(preset: string): boolean {
    return this.cancelReason().trim().toLowerCase() === preset.trim().toLowerCase();
  }

  getCancelPolicyType(
    target: CustomerBookingSummaryDto | CustomerBookingDetailDto
  ): 'free' | 'refundable' | 'pastCutoff' | 'nonRefundable' {
    switch (target.cancellationPolicyOutcome) {
      case 'FreeUnpaid':
        return 'free';
      case 'Refundable':
        return 'refundable';
      case 'PastCutoff':
        return 'pastCutoff';
      case 'NonRefundable':
        return 'nonRefundable';
      default:
        return (target.totalPaidAmount ?? 0) <= 0 ? 'free' : 'nonRefundable';
    }
  }

  getCancelCutoffHours(target: CustomerBookingSummaryDto | CustomerBookingDetailDto): string {
    return String(target.cancellationCutoffHours ?? 0);
  }

  getCancelRefundAmount(target: CustomerBookingSummaryDto | CustomerBookingDetailDto): number {
    return target.estimatedCancellationRefundAmount ?? 0;
  }

  formatAmountVnd(amount?: number | null): string {
    return Math.round(amount ?? 0).toLocaleString('vi-VN');
  }

  submitCancel(): void {
    const target = this.cancelTarget();
    if (!target || this.isCancelling()) return;

    const reason = this.cancelReason().trim();
    if (reason.length < 3) {
      this.toastr.warning(this.localization.instant('::BookingHotel:CustomerCancelReasonRequired'));
      return;
    }

    this.isCancelling.set(true);
    this.bookingService.cancel(target.id, { reason }).subscribe({
      next: updated => {
        this.isCancelling.set(false);
        this.cancelModalOpen.set(false);
        this.cancelTarget.set(null);
        this.notificationsRefresh.triggerRefresh();
        this.cancelReason.set('');

        if (this.selectedDetail()?.id === updated.id) {
          this.selectedDetail.set(updated);
        }

        this.toastr.success(
          this.localization.instant('::CustomerBooking:CancelSuccess', updated.bookingCode)
        );
        this.loadBookings();
      },
      error: err => {
        this.isCancelling.set(false);
        this.toastr.error(
          err?.error?.error?.message || this.localization.instant('::BookingHotel:CustomerCancelNotAllowed')
        );
      },
    });
  }

  canPayOnline(item: CustomerBookingSummaryDto): boolean {
    const eligibleStatus =
      item.bookingStatus === BookingStatus.PendingPayment ||
      item.bookingStatus === BookingStatus.Confirmed ||
      item.bookingStatus === BookingStatus.CheckedIn ||
      item.bookingStatus === BookingStatus.Completed;
    if (!eligibleStatus) return false;

    const outstanding =
      item.outstandingAmount !== undefined
        ? item.outstandingAmount
        : (item.paymentStatus === PaymentStatus.Paid ? 0 : item.totalAmount);
    return outstanding > 0;
  }

  getPayButtonKey(item: CustomerBookingSummaryDto): string {
    if (this.payingBookingId() === item.id) {
      return '::Payment:InitiatingPayment';
    }
    return (item.totalPaidAmount ?? 0) > 0
      ? '::Payment:PayOutstandingButton'
      : '::Payment:PayNowButton';
  }

  payNow(bookingId: string): void {
    if (this.payingBookingId()) return;
    this.payingBookingId.set(bookingId);
    this.paymentService.initiateOnlinePayment({ bookingId }).subscribe({
      next: init => {
        if (init.providerMode === 'Simulated') {
          const url = new URL(init.paymentUrl);
          this.router.navigateByUrl(url.pathname + url.search);
        } else {
          window.location.href = init.paymentUrl;
        }
      },
      error: err => {
        this.payingBookingId.set(null);
        this.toastr.error(
          err?.error?.error?.message || this.localization.instant('::Payment:ResultFailedMessage')
        );
      },
    });
  }

  getPaymentMethodKey(method: PaymentMethod): string {
    return `::Payment:Method:${PaymentMethod[method]}`;
  }

  getTxStatusKey(status: PaymentTransactionStatus): string {
    return `::Payment:TxStatus:${PaymentTransactionStatus[status]}`;
  }

  getBookingStatusKey(status: BookingStatus): string {
    return `::CustomerBooking:BookingStatus:${BookingStatus[status]}`;
  }

  getPaymentStatusKey(status: PaymentStatus): string {
    return `::CustomerBooking:PaymentStatus:${PaymentStatus[status]}`;
  }

  getPaymentPolicyKey(policy: BookingPaymentPolicy): string {
    return `::CustomerBooking:PaymentPolicy:${BookingPaymentPolicy[policy]}`;
  }

  getStatusBadgeClass(status: BookingStatus): string {
    switch (status) {
      case BookingStatus.Confirmed:
      case BookingStatus.CheckedIn:
      case BookingStatus.Completed:
        return 'bg-success';
      case BookingStatus.PendingConfirmation:
      case BookingStatus.PendingPayment:
        return 'bg-warning text-dark';
      case BookingStatus.Cancelled:
      case BookingStatus.Rejected:
      case BookingStatus.NoShow:
        return 'bg-danger';
      default:
        return 'bg-secondary';
    }
  }

  getCardStatusTone(status: BookingStatus): string {
    switch (status) {
      case BookingStatus.Confirmed:
      case BookingStatus.CheckedIn:
      case BookingStatus.Completed:
        return 'is-success';
      case BookingStatus.PendingConfirmation:
      case BookingStatus.PendingPayment:
        return 'is-warning';
      case BookingStatus.Cancelled:
      case BookingStatus.Rejected:
      case BookingStatus.NoShow:
        return 'is-danger';
      default:
        return 'is-neutral';
    }
  }

  getCardPaymentTone(status: PaymentStatus): string {
    switch (status) {
      case PaymentStatus.Paid:
        return 'is-paid';
      case PaymentStatus.PartiallyPaid:
        return 'is-partial';
      case PaymentStatus.Refunded:
        return 'is-refunded';
      default:
        return 'is-unpaid';
    }
  }

  formatIsoDateShort(isoDate: string): string {
    if (!isoDate) return '';
    const parts = isoDate.split('T')[0].split('-');
    return parts.length === 3 ? `${parts[2]}/${parts[1]}/${parts[0]}` : isoDate;
  }

  formatWeekday(isoDate: string): string {
    if (!isoDate) return '';
    const parts = isoDate.split('T')[0].split('-').map(Number);
    if (parts.length !== 3 || parts.some(n => Number.isNaN(n))) return '';
    const dt = new Date(parts[0], parts[1] - 1, parts[2]);
    const locale = this.currentLang()?.startsWith('en') ? 'en-US' : 'vi-VN';
    return new Intl.DateTimeFormat(locale, { weekday: 'long' }).format(dt);
  }

  getServiceChargeDescription(sc: { descriptionVi: string; descriptionEn: string }): string {
    return this.currentLang()?.startsWith('en') ? sc.descriptionEn : sc.descriptionVi;
  }

  loadMyReviews(): void {
    this.reviewService.getMyReviews().subscribe({
      next: reviews => this.myReviews.set(reviews || []),
      error: () => {
        // Keep existing reviews if background refresh fails
      },
    });
  }

  getReviewForBooking(bookingId: string): CustomerReviewDto | undefined {
    return this.reviewsByBookingId().get(bookingId);
  }

  canWriteReview(item: CustomerBookingSummaryDto | CustomerBookingDetailDto): boolean {
    if (item.bookingStatus !== BookingStatus.Completed) return false;
    if (this.getReviewForBooking(item.id)) return false;
    const rawAnchor = (item as CustomerBookingDetailDto).actualCheckOutTime || item.checkOutDate;
    if (!rawAnchor) return true;
    const anchorMs = new Date(rawAnchor).getTime();
    if (Number.isNaN(anchorMs)) return true;
    const daysSinceCheckout = (Date.now() - anchorMs) / (1000 * 60 * 60 * 24);
    return daysSinceCheckout <= 31;
  }

  isReviewWindowExpired(item: CustomerBookingSummaryDto | CustomerBookingDetailDto): boolean {
    return (
      item.bookingStatus === BookingStatus.Completed &&
      !this.getReviewForBooking(item.id) &&
      !this.canWriteReview(item)
    );
  }

  openCreateReviewModal(item: CustomerBookingSummaryDto | CustomerBookingDetailDto): void {
    this.reviewTargetBooking.set(item);
    this.activeReview.set(null);
    this.reviewModalMode.set('create');
    this.reviewCleanliness.set(0);
    this.reviewStaff.set(0);
    this.reviewAmenities.set(0);
    this.reviewLocation.set(0);
    this.reviewComment.set('');
    this.reviewAnonymous.set(false);
    this.reviewPhotoUrls.set([]);
    this.hoverCriterion.set(null);
    this.hoverStar.set(0);
    this.reviewModalOpen.set(true);
  }

  openReviewModal(
    item: CustomerBookingSummaryDto | CustomerBookingDetailDto,
    review: CustomerReviewDto,
    mode: 'view' | 'edit' = 'view'
  ): void {
    this.reviewTargetBooking.set(item);
    this.activeReview.set(review);
    this.reviewModalMode.set(mode === 'edit' && review.canEdit ? 'edit' : 'view');
    this.reviewCleanliness.set(review.cleanlinessScore);
    this.reviewStaff.set(review.staffScore);
    this.reviewAmenities.set(review.amenitiesScore);
    this.reviewLocation.set(review.locationScore);
    this.reviewComment.set(review.comment);
    this.reviewAnonymous.set(review.isAnonymous);
    this.reviewPhotoUrls.set([...(review.photoUrls || [])]);
    this.hoverCriterion.set(null);
    this.hoverStar.set(0);
    this.reviewModalOpen.set(true);
  }

  switchToEditReview(): void {
    const rev = this.activeReview();
    if (!rev || !rev.canEdit) return;
    this.reviewCleanliness.set(rev.cleanlinessScore);
    this.reviewStaff.set(rev.staffScore);
    this.reviewAmenities.set(rev.amenitiesScore);
    this.reviewLocation.set(rev.locationScore);
    this.reviewComment.set(rev.comment);
    this.reviewAnonymous.set(rev.isAnonymous);
    this.reviewPhotoUrls.set([...(rev.photoUrls || [])]);
    this.reviewModalMode.set('edit');
  }

  openDeleteReviewConfirm(): void {
    const rev = this.activeReview();
    if (!rev || !rev.canDelete) return;
    this.deleteReviewModalOpen.set(true);
  }

  closeDeleteReviewConfirm(): void {
    if (this.isDeletingReview()) return;
    this.deleteReviewModalOpen.set(false);
  }

  confirmDeleteReview(): void {
    const rev = this.activeReview();
    if (!rev || this.isDeletingReview()) return;
    this.isDeletingReview.set(true);
    this.reviewService.deleteReview(rev.id).subscribe({
      next: () => {
        this.isDeletingReview.set(false);
        this.deleteReviewModalOpen.set(false);
        this.reviewModalOpen.set(false);
        this.myReviews.update(list => list.filter(r => r.id !== rev.id));
        this.activeReview.set(null);
        this.reviewTargetBooking.set(null);
        this.toastr.success(this.localization.instant('::Reviews:DeleteSuccess'));
      },
      error: err => {
        this.isDeletingReview.set(false);
        this.toastr.error(
          err?.error?.error?.message || this.localization.instant('::Common:Error')
        );
      },
    });
  }

  onReviewPhotoFilesSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    const files = Array.from(input?.files || []);
    if (input) {
      input.value = '';
    }
    if (files.length === 0) return;

    const remainingSlots = this.maxReviewPhotos - this.reviewPhotoUrls().length;
    if (remainingSlots <= 0) {
      this.toastr.warning(this.localization.instant('::Reviews:PhotoLimitReached'));
      return;
    }

    const toUpload = files.slice(0, remainingSlots);
    if (files.length > remainingSlots) {
      this.toastr.warning(this.localization.instant('::Reviews:PhotoLimitReached'));
    }

    this.uploadReviewPhotosSequentially(toUpload, 0);
  }

  private uploadReviewPhotosSequentially(files: File[], idx: number): void {
    if (idx >= files.length) {
      this.isUploadingReviewPhoto.set(false);
      return;
    }

    const file = files[idx];
    if (!['image/jpeg', 'image/jpg', 'image/png', 'image/webp'].includes(file.type)) {
      this.toastr.warning(this.localization.instant('::Reviews:PhotoInvalidFormat'));
      this.uploadReviewPhotosSequentially(files, idx + 1);
      return;
    }
    if (file.size > 5 * 1024 * 1024) {
      this.toastr.warning(this.localization.instant('::Reviews:PhotoTooLarge'));
      this.uploadReviewPhotosSequentially(files, idx + 1);
      return;
    }

    this.isUploadingReviewPhoto.set(true);
    this.reviewService.uploadPhoto(file).subscribe({
      next: res => {
        if (res?.photoUrl) {
          this.reviewPhotoUrls.update(list =>
            list.length < this.maxReviewPhotos ? [...list, res.photoUrl] : list
          );
        }
        this.uploadReviewPhotosSequentially(files, idx + 1);
      },
      error: err => {
        this.toastr.error(
          err?.error?.error?.message || this.localization.instant('::Reviews:PhotoUploadFailed')
        );
        this.uploadReviewPhotosSequentially(files, idx + 1);
      },
    });
  }

  removeReviewPhoto(url: string): void {
    this.reviewPhotoUrls.update(list => list.filter(u => u !== url));
  }

  resolveReviewAssetUrl(url?: string | null): string {
    return this.reviewService.resolveAssetUrl(url) || '';
  }

  getStarDescriptionKey(score: number): string {
    switch (score) {
      case 1:
        return '::Reviews:StarDesc1';
      case 2:
        return '::Reviews:StarDesc2';
      case 3:
        return '::Reviews:StarDesc3';
      case 4:
        return '::Reviews:StarDesc4';
      case 5:
        return '::Reviews:StarDesc5';
      default:
        return '::Reviews:NotSelectedStar';
    }
  }

  closeReviewModal(): void {
    if (this.isSubmittingReview()) return;
    this.reviewModalOpen.set(false);
    this.reviewTargetBooking.set(null);
    this.activeReview.set(null);
  }

  onReviewModalConfirm(): void {
    const mode = this.reviewModalMode();
    if (mode === 'view') {
      this.closeReviewModal();
      return;
    }

    if (this.isSubmittingReview() || this.isUploadingReviewPhoto()) return;

    if (
      this.reviewCleanliness() < 1 ||
      this.reviewStaff() < 1 ||
      this.reviewAmenities() < 1 ||
      this.reviewLocation() < 1
    ) {
      this.toastr.warning(
        this.localization.instant('::Reviews:SelectAllCriteriaWarning')
      );
      return;
    }

    const trimmed = this.reviewComment().trim();
    if (trimmed.length < 10 || trimmed.length > 4000) {
      this.toastr.warning(
        this.localization.instant('::Reviews:CommentInvalidLength', '10', '4000')
      );
      return;
    }

    if (mode === 'create') {
      const booking = this.reviewTargetBooking();
      if (!booking) return;
      this.isSubmittingReview.set(true);
      this.reviewService
        .createReview({
          bookingId: booking.id,
          cleanlinessScore: this.reviewCleanliness(),
          staffScore: this.reviewStaff(),
          amenitiesScore: this.reviewAmenities(),
          locationScore: this.reviewLocation(),
          comment: trimmed,
          isAnonymous: this.reviewAnonymous(),
          photoUrls: this.reviewPhotoUrls(),
        })
        .subscribe({
          next: created => {
            this.isSubmittingReview.set(false);
            this.myReviews.update(list => [created, ...list.filter(r => r.bookingId !== created.bookingId)]);
            this.reviewModalOpen.set(false);
            this.reviewTargetBooking.set(null);
            this.activeReview.set(null);
            this.toastr.success(this.localization.instant('::Reviews:CreateSuccess'));
          },
          error: err => {
            this.isSubmittingReview.set(false);
            this.toastr.error(
              err?.error?.error?.message || this.localization.instant('::Common:Error')
            );
          },
        });
      return;
    }

    const rev = this.activeReview();
    if (!rev) return;
    this.isSubmittingReview.set(true);
    this.reviewService
      .updateReview(rev.id, {
        cleanlinessScore: this.reviewCleanliness(),
        staffScore: this.reviewStaff(),
        amenitiesScore: this.reviewAmenities(),
        locationScore: this.reviewLocation(),
        comment: trimmed,
        isAnonymous: this.reviewAnonymous(),
        photoUrls: this.reviewPhotoUrls(),
      })
      .subscribe({
        next: updated => {
          this.isSubmittingReview.set(false);
          this.myReviews.update(list => list.map(r => (r.id === updated.id ? updated : r)));
          this.reviewModalOpen.set(false);
          this.reviewTargetBooking.set(null);
          this.activeReview.set(null);
          this.toastr.success(this.localization.instant('::Reviews:UpdateSuccess'));
        },
        error: err => {
          this.isSubmittingReview.set(false);
          this.toastr.error(
            err?.error?.error?.message || this.localization.instant('::Common:Error')
          );
        },
      });
  }

  getRatingLabelKey(score: number): string {
    if (score >= 4.5) return '::Reviews:LabelExcellent';
    if (score >= 4.0) return '::Reviews:LabelVeryGood';
    if (score >= 3.5) return '::Reviews:LabelGood';
    if (score >= 3.0) return '::Reviews:LabelFair';
    return '::Reviews:LabelAverage';
  }

  formatReviewScore(score: number): string {
    return (Number.isFinite(score) ? score : 0).toFixed(1);
  }

  getDisplayedCriterionScore(criterion: 'cleanliness' | 'staff' | 'amenities' | 'location'): number {
    if (this.hoverCriterion() === criterion && this.hoverStar() > 0) {
      return this.hoverStar();
    }
    switch (criterion) {
      case 'cleanliness':
        return this.reviewCleanliness();
      case 'staff':
        return this.reviewStaff();
      case 'amenities':
        return this.reviewAmenities();
      case 'location':
        return this.reviewLocation();
    }
  }

  setCriterionHover(criterion: 'cleanliness' | 'staff' | 'amenities' | 'location' | null, star = 0): void {
    this.hoverCriterion.set(criterion);
    this.hoverStar.set(star);
  }

  exploreHotels(): void {
    this.router.navigate(['/hotels']);
  }
}
