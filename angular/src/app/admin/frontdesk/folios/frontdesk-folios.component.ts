import { ChangeDetectionStrategy, Component, HostListener, computed, effect, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute } from '@angular/router';
import { LocalizationPipe, LocalizationService } from '@abp/ng.core';
import {
  FolioLineItemDto,
  FolioLineItemType,
  FolioService,
  FolioStatus,
  FrontdeskFolioDetailDto,
  FrontdeskFolioListItemDto,
  HotelExtraServiceDto,
} from '../../services/folio/folio.service';
import { PropertyContextService } from '../../services/property-context.service';
import { bindRealtimeRefresh } from '../../../shared/services/realtime/realtime-connection.service';
import { RealtimeModules } from '../../../shared/services/realtime/realtime.models';
import { ScrollRestorationService } from '../../../shared/services/scroll-restoration.service';
import { BhToastrService } from '../../../shared/components/toastr/bh-toastr.service';
import { BhModalComponent } from '../../../shared/components/modal/bh-modal.component';
import { BhEmptyStateComponent } from '../../../shared/components/empty-state/bh-empty-state.component';
import { BhLoadingSpinnerComponent } from '../../../shared/components/loading-spinner/bh-loading-spinner.component';
import {
  BhSearchableSelectComponent,
  SelectOption,
} from '../../../shared/components/searchable-select/bh-searchable-select.component';
import { BhDateInputComponent } from '../../../shared/components/date-input/bh-date-input.component';
import { BhDatePipe } from '../../../shared/pipes/bh-date.pipe';
import { FolioInvoicePrintModalComponent } from './folio-invoice-print-modal/folio-invoice-print-modal.component';

@Component({
  selector: 'bh-frontdesk-folios',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    LocalizationPipe,
    BhModalComponent,
    BhEmptyStateComponent,
    BhLoadingSpinnerComponent,
    BhSearchableSelectComponent,
    BhDateInputComponent,
    BhDatePipe,
    FolioInvoicePrintModalComponent,
  ],
  templateUrl: './frontdesk-folios.component.html',
  styleUrls: ['./frontdesk-folios.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FrontdeskFoliosComponent {
  private readonly folioService = inject(FolioService);
  private readonly propertyService = inject(PropertyContextService);
  private readonly toastr = inject(BhToastrService);
  private readonly localization = inject(LocalizationService);
  private readonly scrollRestoration = inject(ScrollRestorationService);
  private readonly route = inject(ActivatedRoute);

  readonly FolioStatus = FolioStatus;
  readonly FolioLineItemType = FolioLineItemType;

  // List state
  readonly folios = signal<FrontdeskFolioListItemDto[]>([]);
  readonly totalCount = signal<number>(0);
  readonly isLoading = signal<boolean>(false);
  readonly pageSize = 20;
  readonly currentPage = signal<number>(0);

  // Filters
  readonly selectedStatus = signal<FolioStatus | null>(null);
  readonly onlyWithBalance = signal<boolean>(false);
  readonly keyword = signal<string>('');

  // Detail state
  readonly selectedFolio = signal<FrontdeskFolioDetailDto | null>(null);
  readonly isDetailLoading = signal<boolean>(false);
  readonly activeServices = signal<HotelExtraServiceDto[]>([]);
  readonly isSubmitting = signal<boolean>(false);

  // Modals
  readonly isAddServiceModalOpen = signal<boolean>(false);
  readonly isVoidModalOpen = signal<boolean>(false);
  readonly isAdjustmentModalOpen = signal<boolean>(false);
  readonly isSettleModalOpen = signal<boolean>(false);
  readonly isRefundModalOpen = signal<boolean>(false);
  readonly isPrintModalOpen = signal<boolean>(false);

  // Add Service Form
  selectedExtraServiceId = '';
  addServiceQuantity = 1;
  addServiceDate = '';
  addServiceNotes = '';

  // Void Line Form
  readonly voidTargetLine = signal<FolioLineItemDto | null>(null);
  voidReason = '';

  // Adjustment Form
  adjustmentAmount = 0;
  adjustmentReason = '';

  // Settle Payment Form
  settleMethod = 3; // Cash
  settleAmount = 0;
  settleReference = '';
  settleNotes = '';

  // Refund Form
  refundMethod = 3; // Cash
  refundAmount = 0;
  refundReference = '';
  refundReason = '';

  readonly isVietnamese = computed(() => {
    const lang = (this.localization.currentLang || 'vi').toLowerCase();
    return lang.startsWith('vi');
  });

  readonly statusFilterOptions = computed<SelectOption[]>(() => [
    { value: null, label: this.localization.instant('Folio:FilterAllStatuses') },
    { value: FolioStatus.Open, label: this.localization.instant('Folio:Status:Open') },
    { value: FolioStatus.Settled, label: this.localization.instant('Folio:Status:Settled') },
    { value: FolioStatus.Void, label: this.localization.instant('Folio:Status:Void') },
  ]);

  readonly activeServiceOptions = computed<SelectOption[]>(() => {
    const isVi = this.isVietnamese();
    return this.activeServices().map(s => ({
      value: s.id,
      label: `${isVi ? s.nameVi : s.nameEn} (${s.unitPrice.toLocaleString('vi-VN')} ₫ / ${isVi ? s.unitVi : s.unitEn})`,
    }));
  });

  readonly paymentMethodOptions = computed<SelectOption[]>(() => [
    { value: 3, label: this.localization.instant('Payment:Method:Cash') },
    { value: 4, label: this.localization.instant('Payment:Method:BankTransfer') },
    { value: 5, label: this.localization.instant('Payment:Method:CardPos') },
  ]);

  readonly totalPages = computed(() => Math.max(1, Math.ceil(this.totalCount() / this.pageSize)));

  constructor() {
    effect(() => {
      const hotelId = this.propertyService.currentHotelId();
      if (hotelId) {
        this.currentPage.set(0);
        this.loadFolios();
        this.loadActiveServices(hotelId);
        const bookingIdParam = this.route.snapshot.queryParamMap.get('bookingId');
        if (bookingIdParam) {
          this.openFolioByBooking(bookingIdParam);
        }
      } else {
        this.folios.set([]);
        this.selectedFolio.set(null);
      }
    });

    bindRealtimeRefresh([RealtimeModules.Bookings, RealtimeModules.StayOperations], () => {
      if (this.propertyService.currentHotelId()) {
        this.loadFolios();
      }
    });
  }

  loadFolios(): void {
    const hotelId = this.propertyService.currentHotelId();
    if (!hotelId) return;

    this.isLoading.set(true);
    this.folioService
      .getFrontdeskFolios({
        hotelId,
        status: this.selectedStatus(),
        onlyWithBalance: this.onlyWithBalance(),
        keyword: this.keyword(),
        skipCount: this.currentPage() * this.pageSize,
        maxResultCount: this.pageSize,
      })
      .subscribe({
        next: res => {
          this.folios.set(res.items || []);
          this.totalCount.set(res.totalCount || 0);
          this.isLoading.set(false);
        },
        error: err => {
          this.toastr.error(
            err?.error?.error?.message || this.localization.instant('Common:Error'),
            this.localization.instant('Common:Error')
          );
          this.folios.set([]);
          this.isLoading.set(false);
        },
      });
  }

  private loadActiveServices(hotelId: string): void {
    this.folioService.getActiveServicesForFrontdesk(hotelId).subscribe({
      next: list => this.activeServices.set(list || []),
      error: () => this.activeServices.set([]),
    });
  }

  onStatusFilterChange(val: FolioStatus | null): void {
    this.selectedStatus.set(val);
    this.currentPage.set(0);
    this.loadFolios();
  }

  onOnlyBalanceToggle(val: boolean): void {
    this.onlyWithBalance.set(val);
    this.currentPage.set(0);
    this.loadFolios();
  }

  onSearch(): void {
    this.currentPage.set(0);
    this.loadFolios();
  }

  goToPage(page: number): void {
    if (page < 0 || page >= this.totalPages() || page === this.currentPage()) return;
    this.currentPage.set(page);
    this.loadFolios();
    this.scrollRestoration.scrollToTop();
  }

  openFolioDetail(item: FrontdeskFolioListItemDto): void {
    const hotelId = this.propertyService.currentHotelId();
    if (!hotelId) return;

    this.isDetailLoading.set(true);
    this.folioService.getFolioDetail(item.id, hotelId).subscribe({
      next: detail => {
        this.selectedFolio.set(detail);
        this.isDetailLoading.set(false);
      },
      error: err => {
        this.toastr.error(
          err?.error?.error?.message || this.localization.instant('Common:Error'),
          this.localization.instant('Common:Error')
        );
        this.isDetailLoading.set(false);
      },
    });
  }

  openFolioByBooking(bookingId: string): void {
    const hotelId = this.propertyService.currentHotelId();
    if (!hotelId) return;

    this.isDetailLoading.set(true);
    this.folioService.getFolioByBooking(bookingId, hotelId).subscribe({
      next: detail => {
        this.selectedFolio.set(detail);
        this.isDetailLoading.set(false);
      },
      error: () => {
        this.isDetailLoading.set(false);
      },
    });
  }

  closeDetail(): void {
    this.selectedFolio.set(null);
  }

  @HostListener('document:keydown.escape')
  onEscapeKey(): void {
    if (
      this.isPrintModalOpen() ||
      this.isAddServiceModalOpen() ||
      this.isVoidModalOpen() ||
      this.isAdjustmentModalOpen() ||
      this.isSettleModalOpen() ||
      this.isRefundModalOpen()
    ) {
      return;
    }
    if (this.selectedFolio()) {
      this.closeDetail();
    }
  }

  // Add Service Charge
  openAddServiceModal(): void {
    const first = this.activeServices()[0];
    this.selectedExtraServiceId = first ? first.id : '';
    this.addServiceQuantity = 1;
    this.addServiceDate = new Date().toISOString().slice(0, 10);
    this.addServiceNotes = '';
    this.isAddServiceModalOpen.set(true);
  }

  getEstimatedServiceAmount(): number {
    const svc = this.activeServices().find(s => s.id === this.selectedExtraServiceId);
    if (!svc) return 0;
    const qty = Math.max(1, Math.min(99, Number(this.addServiceQuantity) || 1));
    return svc.unitPrice * qty;
  }

  submitAddService(): void {
    const folio = this.selectedFolio();
    const hotelId = this.propertyService.currentHotelId();
    if (!folio || !hotelId || !this.selectedExtraServiceId) return;

    this.isSubmitting.set(true);
    this.folioService
      .addServiceCharge(folio.id, {
        hotelId,
        extraServiceId: this.selectedExtraServiceId,
        quantity: Math.max(1, Math.min(99, Number(this.addServiceQuantity) || 1)),
        serviceDate: this.addServiceDate || undefined,
        internalNotes: this.addServiceNotes.trim() || undefined,
      })
      .subscribe({
        next: updated => {
          this.selectedFolio.set(updated);
          this.isSubmitting.set(false);
          this.isAddServiceModalOpen.set(false);
          this.toastr.success(
            this.localization.instant('Folio:AddServiceSuccess'),
            this.localization.instant('Common:Success')
          );
          this.loadFolios();
        },
        error: err => {
          this.isSubmitting.set(false);
          this.toastr.error(
            err?.error?.error?.message || this.localization.instant('Common:Error'),
            this.localization.instant('Common:Error')
          );
        },
      });
  }

  // Void Line Item
  openVoidModal(line: FolioLineItemDto): void {
    this.voidTargetLine.set(line);
    this.voidReason = '';
    this.isVoidModalOpen.set(true);
  }

  submitVoidLine(): void {
    const folio = this.selectedFolio();
    const line = this.voidTargetLine();
    const hotelId = this.propertyService.currentHotelId();
    if (!folio || !line || !hotelId) return;

    if (this.voidReason.trim().length < 5) {
      this.toastr.warning(
        this.localization.instant('Folio:ReasonLabel'),
        this.localization.instant('Common:Warning')
      );
      return;
    }

    this.isSubmitting.set(true);
    this.folioService
      .voidLineItem(folio.id, line.id, {
        hotelId,
        reason: this.voidReason.trim(),
      })
      .subscribe({
        next: res => {
          this.selectedFolio.set(res.folio);
          this.isSubmitting.set(false);
          this.isVoidModalOpen.set(false);
          const msgKey = res.requiresApproval ? 'Folio:ApprovalTicketSubmitted' : 'Folio:VoidDirectSuccess';
          this.toastr.success(
            this.localization.instant(msgKey),
            this.localization.instant('Common:Success')
          );
          this.loadFolios();
        },
        error: err => {
          this.isSubmitting.set(false);
          this.toastr.error(
            err?.error?.error?.message || this.localization.instant('Common:Error'),
            this.localization.instant('Common:Error')
          );
        },
      });
  }

  // Request Adjustment
  openAdjustmentModal(): void {
    this.adjustmentAmount = 0;
    this.adjustmentReason = '';
    this.isAdjustmentModalOpen.set(true);
  }

  submitAdjustment(): void {
    const folio = this.selectedFolio();
    const hotelId = this.propertyService.currentHotelId();
    if (!folio || !hotelId) return;

    if (this.adjustmentAmount < 1000 || this.adjustmentReason.trim().length < 5) {
      this.toastr.warning(
        this.localization.instant('Common:RequiredFieldsMissing'),
        this.localization.instant('Common:Warning')
      );
      return;
    }

    this.isSubmitting.set(true);
    this.folioService
      .requestAdjustment(folio.id, {
        hotelId,
        amount: Number(this.adjustmentAmount),
        reason: this.adjustmentReason.trim(),
      })
      .subscribe({
        next: res => {
          this.selectedFolio.set(res.folio);
          this.isSubmitting.set(false);
          this.isAdjustmentModalOpen.set(false);
          const msgKey = res.requiresApproval ? 'Folio:ApprovalTicketSubmitted' : 'Common:Success';
          this.toastr.success(
            this.localization.instant(msgKey),
            this.localization.instant('Common:Success')
          );
          this.loadFolios();
        },
        error: err => {
          this.isSubmitting.set(false);
          this.toastr.error(
            err?.error?.error?.message || this.localization.instant('Common:Error'),
            this.localization.instant('Common:Error')
          );
        },
      });
  }

  // Settle Payment
  openSettleModal(): void {
    const folio = this.selectedFolio();
    if (!folio) return;
    this.settleMethod = 3;
    this.settleAmount = folio.balanceDue;
    this.settleReference = '';
    this.settleNotes = '';
    this.isSettleModalOpen.set(true);
  }

  submitSettlePayment(): void {
    const folio = this.selectedFolio();
    const hotelId = this.propertyService.currentHotelId();
    if (!folio || !hotelId) return;

    this.isSubmitting.set(true);
    this.folioService
      .settlePayment(folio.id, {
        hotelId,
        method: this.settleMethod,
        amount: this.settleAmount > 0 ? Number(this.settleAmount) : undefined,
        referenceCode: this.settleReference.trim() || undefined,
        notes: this.settleNotes.trim() || undefined,
      })
      .subscribe({
        next: updated => {
          this.selectedFolio.set(updated);
          this.isSubmitting.set(false);
          this.isSettleModalOpen.set(false);
          this.toastr.success(
            this.localization.instant('Folio:SettleSuccess'),
            this.localization.instant('Common:Success')
          );
          this.loadFolios();
        },
        error: err => {
          this.isSubmitting.set(false);
          this.toastr.error(
            err?.error?.error?.message || this.localization.instant('Common:Error'),
            this.localization.instant('Common:Error')
          );
        },
      });
  }

  // Record Refund
  openRefundModal(): void {
    const folio = this.selectedFolio();
    if (!folio) return;
    this.refundMethod = 3;
    this.refundAmount = folio.overpaidAmount;
    this.refundReference = '';
    this.refundReason = '';
    this.isRefundModalOpen.set(true);
  }

  submitRefund(): void {
    const folio = this.selectedFolio();
    const hotelId = this.propertyService.currentHotelId();
    if (!folio || !hotelId) return;

    if (this.refundAmount < 1000 || this.refundReason.trim().length < 5) {
      this.toastr.warning(
        this.localization.instant('Common:RequiredFieldsMissing'),
        this.localization.instant('Common:Warning')
      );
      return;
    }

    this.isSubmitting.set(true);
    this.folioService
      .recordRefund(folio.id, {
        hotelId,
        method: this.refundMethod,
        amount: Number(this.refundAmount),
        referenceCode: this.refundReference.trim() || undefined,
        reason: this.refundReason.trim(),
      })
      .subscribe({
        next: updated => {
          this.selectedFolio.set(updated);
          this.isSubmitting.set(false);
          this.isRefundModalOpen.set(false);
          this.toastr.success(
            this.localization.instant('Folio:RefundSuccess'),
            this.localization.instant('Common:Success')
          );
          this.loadFolios();
        },
        error: err => {
          this.isSubmitting.set(false);
          this.toastr.error(
            err?.error?.error?.message || this.localization.instant('Common:Error'),
            this.localization.instant('Common:Error')
          );
        },
      });
  }

  getFolioStatusKey(status: FolioStatus): string {
    switch (status) {
      case FolioStatus.Settled:
        return 'Folio:Status:Settled';
      case FolioStatus.Void:
        return 'Folio:Status:Void';
      default:
        return 'Folio:Status:Open';
    }
  }

  getLineTypeKey(itemType: FolioLineItemType): string {
    switch (itemType) {
      case FolioLineItemType.RoomCharge:
        return 'Folio:LineType:RoomCharge';
      case FolioLineItemType.StayExtension:
        return 'Folio:LineType:StayExtension';
      case FolioLineItemType.AddedRoom:
        return 'Folio:LineType:AddedRoom';
      case FolioLineItemType.EarlyCheckInFee:
        return 'Folio:LineType:EarlyCheckInFee';
      case FolioLineItemType.LateCheckOutFee:
        return 'Folio:LineType:LateCheckOutFee';
      case FolioLineItemType.EarlyCheckOutPenalty:
        return 'Folio:LineType:EarlyCheckOutPenalty';
      case FolioLineItemType.ServiceCharge:
        return 'Folio:LineType:ServiceCharge';
      default:
        return 'Folio:LineType:ManualAdjustment';
    }
  }

  getLineDescription(item: FolioLineItemDto): string {
    return this.isVietnamese() ? item.descriptionVi : item.descriptionEn;
  }

  getPaymentMethodKey(method: number): string {
    switch (method) {
      case 1:
        return 'Payment:Method:VnPay';
      case 2:
        return 'Payment:Method:SimulatedOnline';
      case 3:
        return 'Payment:Method:Cash';
      case 4:
        return 'Payment:Method:BankTransfer';
      case 5:
        return 'Payment:Method:CardPos';
      default:
        return 'Payment:Method:Cash';
    }
  }
}
