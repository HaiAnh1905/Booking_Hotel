import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  inject,
  signal,
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { LocalizationPipe, LocalizationService, SessionStateService } from '@abp/ng.core';
import { toSignal } from '@angular/core/rxjs-interop';
import {
  CreateUpdatePromotionDto,
  ManagerPromotionDto,
  ManagerPromotionService,
  ManagerPromotionSummaryDto,
  PromotionDiscountType,
  PromotionScopeOptionsDto,
  PromotionScopeType,
  PromotionStatus,
} from '../../services/manager/manager-promotion.service';
import { PropertyContextService } from '../../services/property-context.service';
import { BhToastrService } from '../../../shared/components/toastr/bh-toastr.service';
import { ScrollRestorationService } from '../../../shared/services/scroll-restoration.service';
import { BhModalComponent } from '../../../shared/components/modal/bh-modal.component';
import { BhEmptyStateComponent } from '../../../shared/components/empty-state/bh-empty-state.component';
import { BhLoadingSpinnerComponent } from '../../../shared/components/loading-spinner/bh-loading-spinner.component';
import {
  BhSearchableSelectComponent,
  SelectOption,
} from '../../../shared/components/searchable-select/bh-searchable-select.component';
import { BhDateInputComponent } from '../../../shared/components/date-input/bh-date-input.component';
import { BhDatePipe } from '../../../shared/pipes/bh-date.pipe';
import { BhModalConfig } from '../../../shared/models/ui-models';

const CODE_PATTERN = /^[A-Za-z0-9_-]{3,32}$/;

@Component({
  selector: 'bh-manager-promotion-list',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    ReactiveFormsModule,
    LocalizationPipe,
    BhModalComponent,
    BhEmptyStateComponent,
    BhLoadingSpinnerComponent,
    BhSearchableSelectComponent,
    BhDateInputComponent,
    BhDatePipe,
  ],
  templateUrl: './promotion-list.component.html',
  styleUrls: ['./promotion-list.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PromotionListComponent {
  private readonly fb = inject(FormBuilder);
  private readonly promotionService = inject(ManagerPromotionService);
  readonly propertyService = inject(PropertyContextService);
  private readonly toastr = inject(BhToastrService);
  private readonly scrollRestoration = inject(ScrollRestorationService);
  private readonly localization = inject(LocalizationService);
  private readonly sessionState = inject(SessionStateService);
  private readonly currentLang = toSignal(this.sessionState.getLanguage$(), { initialValue: 'vi' });

  readonly PromotionDiscountType = PromotionDiscountType;
  readonly PromotionScopeType = PromotionScopeType;
  readonly PromotionStatus = PromotionStatus;

  readonly isLoading = signal<boolean>(false);
  readonly isSaving = signal<boolean>(false);
  readonly togglingId = signal<string | null>(null);

  readonly summary = signal<ManagerPromotionSummaryDto>({
    totalCount: 0,
    activeCount: 0,
    scheduledCount: 0,
    inactiveOrExpiredCount: 0,
  });
  readonly promotions = signal<ManagerPromotionDto[]>([]);
  readonly totalCount = signal<number>(0);
  readonly scopeOptions = signal<PromotionScopeOptionsDto>({ roomTypes: [], ratePlans: [] });

  // Filters & Pagination
  readonly searchKeyword = signal<string>('');
  readonly selectedStatus = signal<PromotionStatus | null>(null);
  readonly selectedDiscountType = signal<PromotionDiscountType | null>(null);
  readonly pageIndex = signal<number>(0);
  readonly pageSize = 10;

  // Create / Edit Modal State
  readonly isFormModalOpen = signal<boolean>(false);
  readonly editingPromotion = signal<ManagerPromotionDto | null>(null);
  readonly selectedTargetIds = signal<string[]>([]);
  readonly formErrorMessage = signal<string | null>(null);

  // Delete Confirm Modal State
  readonly isDeleteModalOpen = signal<boolean>(false);
  readonly deletingPromotion = signal<ManagerPromotionDto | null>(null);
  readonly isDeleting = signal<boolean>(false);

  readonly form = this.fb.group({
    code: ['', [Validators.required, Validators.pattern(CODE_PATTERN)]],
    name: ['', [Validators.required, Validators.maxLength(150)]],
    description: ['', [Validators.maxLength(1000)]],
    discountType: [PromotionDiscountType.Percentage as PromotionDiscountType, [Validators.required]],
    discountValue: [10 as number | null, [Validators.required, Validators.min(0.01)]],
    maxDiscountAmount: [null as number | null],
    startDate: [this.toIsoDate(new Date()), [Validators.required]],
    endDate: [this.toIsoDate(this.addDays(new Date(), 30)), [Validators.required]],
    minOrderAmount: [null as number | null],
    minNights: [null as number | null],
    maxUsageCount: [null as number | null],
    maxUsagePerCustomer: [null as number | null],
    scopeType: [PromotionScopeType.AllRooms as PromotionScopeType, [Validators.required]],
    isActive: [true],
  });

  readonly activeDiscountType = signal<PromotionDiscountType>(PromotionDiscountType.Percentage);
  readonly activeScopeType = signal<PromotionScopeType>(PromotionScopeType.AllRooms);
  readonly currentStartDate = signal<string>(this.toIsoDate(new Date()));

  readonly statusFilterOptions = computed<SelectOption[]>(() => {
    void this.currentLang();
    return [
      { value: null, label: this.localization.instant('::Promotions:FilterAllStatuses') },
      { value: PromotionStatus.Active, label: this.localization.instant('::Promotions:Status:Active') },
      { value: PromotionStatus.Scheduled, label: this.localization.instant('::Promotions:Status:Scheduled') },
      { value: PromotionStatus.Paused, label: this.localization.instant('::Promotions:Status:Paused') },
      { value: PromotionStatus.Expired, label: this.localization.instant('::Promotions:Status:Expired') },
      { value: PromotionStatus.Exhausted, label: this.localization.instant('::Promotions:Status:Exhausted') },
    ];
  });

  readonly discountTypeFilterOptions = computed<SelectOption[]>(() => {
    void this.currentLang();
    return [
      { value: null, label: this.localization.instant('::Promotions:FilterAllDiscountTypes') },
      {
        value: PromotionDiscountType.Percentage,
        label: this.localization.instant('::Promotions:DiscountType:Percentage'),
      },
      {
        value: PromotionDiscountType.FixedAmount,
        label: this.localization.instant('::Promotions:DiscountType:FixedAmount'),
      },
    ];
  });

  readonly discountTypeFormOptions = computed<SelectOption[]>(() => {
    void this.currentLang();
    return [
      {
        value: PromotionDiscountType.Percentage,
        label: this.localization.instant('::Promotions:DiscountType:Percentage'),
      },
      {
        value: PromotionDiscountType.FixedAmount,
        label: this.localization.instant('::Promotions:DiscountType:FixedAmount'),
      },
    ];
  });

  readonly scopeTypeFormOptions = computed<SelectOption[]>(() => {
    void this.currentLang();
    return [
      { value: PromotionScopeType.AllRooms, label: this.localization.instant('::Promotions:ScopeType:AllRooms') },
      {
        value: PromotionScopeType.SpecificRoomTypes,
        label: this.localization.instant('::Promotions:ScopeType:SpecificRoomTypes'),
      },
      {
        value: PromotionScopeType.SpecificRatePlans,
        label: this.localization.instant('::Promotions:ScopeType:SpecificRatePlans'),
      },
    ];
  });

  readonly formModalConfig = computed<BhModalConfig>(() => ({
    titleKey: this.editingPromotion() ? '::Promotions:ModalEditTitle' : '::Promotions:ModalCreateTitle',
    iconClass: 'fa-solid fa-percent text-info',
    confirmTextKey: '::Promotions:SaveButton',
    cancelTextKey: '::Common:Cancel',
    confirmVariant: 'primary',
    size: 'lg',
  }));

  readonly deleteModalConfig: BhModalConfig = {
    titleKey: '::Promotions:DeleteModalTitle',
    iconClass: 'fa-solid fa-trash-can text-danger',
    confirmTextKey: '::Promotions:DeleteConfirmButton',
    cancelTextKey: '::Common:Cancel',
    confirmVariant: 'danger',
    size: 'md',
  };

  readonly hasActiveFilters = computed<boolean>(
    () =>
      this.searchKeyword().trim().length > 0 ||
      this.selectedStatus() !== null ||
      this.selectedDiscountType() !== null
  );

  readonly totalPages = computed<number>(() => Math.max(1, Math.ceil(this.totalCount() / this.pageSize)));

  readonly paginationRange = computed<{ from: number; to: number }>(() => {
    const total = this.totalCount();
    if (total === 0) return { from: 0, to: 0 };
    const from = this.pageIndex() * this.pageSize + 1;
    const to = Math.min(total, from + this.promotions().length - 1);
    return { from, to };
  });

  private lastLoadedHotelId: string | null = null;

  constructor() {
    this.form.get('discountType')?.valueChanges.subscribe(val => {
      const next = (val ?? PromotionDiscountType.Percentage) as PromotionDiscountType;
      this.activeDiscountType.set(next);
      if (next === PromotionDiscountType.FixedAmount) {
        this.form.get('maxDiscountAmount')?.setValue(null, { emitEvent: false });
      }
    });

    this.form.get('scopeType')?.valueChanges.subscribe(val => {
      const next = (val ?? PromotionScopeType.AllRooms) as PromotionScopeType;
      if (next !== this.activeScopeType()) {
        this.activeScopeType.set(next);
        this.selectedTargetIds.set([]);
      }
    });

    this.form.get('startDate')?.valueChanges.subscribe(val => {
      const iso = (val || '').trim();
      this.currentStartDate.set(iso);
      const endVal = (this.form.get('endDate')?.value || '').trim();
      if (iso && endVal && endVal < iso) {
        this.form.get('endDate')?.setValue(iso, { emitEvent: false });
      }
    });

    effect(() => {
      const hotelId = this.propertyService.currentHotelId();
      if (hotelId && hotelId !== this.lastLoadedHotelId) {
        this.lastLoadedHotelId = hotelId;
        this.pageIndex.set(0);
        this.loadScopeOptions(hotelId);
        this.loadPromotions();
      } else if (!hotelId) {
        this.lastLoadedHotelId = null;
        this.promotions.set([]);
        this.totalCount.set(0);
        this.summary.set({
          totalCount: 0,
          activeCount: 0,
          scheduledCount: 0,
          inactiveOrExpiredCount: 0,
        });
      }
    });
  }

  loadPromotions(): void {
    const hotelId = this.propertyService.currentHotelId();
    if (!hotelId) {
      return;
    }

    this.isLoading.set(true);
    this.promotionService
      .getList({
        hotelId,
        filter: this.searchKeyword(),
        status: this.selectedStatus(),
        discountType: this.selectedDiscountType(),
        skipCount: this.pageIndex() * this.pageSize,
        maxResultCount: this.pageSize,
      })
      .subscribe({
        next: res => {
          this.summary.set(
            res?.summary ?? {
              totalCount: 0,
              activeCount: 0,
              scheduledCount: 0,
              inactiveOrExpiredCount: 0,
            }
          );
          this.promotions.set(res?.items ?? []);
          this.totalCount.set(res?.totalCount ?? 0);
          this.isLoading.set(false);
        },
        error: () => {
          this.isLoading.set(false);
          this.toastr.error('::Common:ErrorOccurred', '::Toastr:Error');
        },
      });
  }

  private loadScopeOptions(hotelId: string): void {
    this.promotionService.getScopeOptions(hotelId).subscribe({
      next: opts => {
        this.scopeOptions.set(opts ?? { roomTypes: [], ratePlans: [] });
      },
      error: () => {
        this.scopeOptions.set({ roomTypes: [], ratePlans: [] });
      },
    });
  }

  onSearchSubmit(): void {
    this.pageIndex.set(0);
    this.loadPromotions();
  }

  onStatusFilterChange(status: PromotionStatus | null): void {
    this.selectedStatus.set(status ?? null);
    this.pageIndex.set(0);
    this.loadPromotions();
  }

  onDiscountTypeFilterChange(type: PromotionDiscountType | null): void {
    this.selectedDiscountType.set(type ?? null);
    this.pageIndex.set(0);
    this.loadPromotions();
  }

  clearFilters(): void {
    this.searchKeyword.set('');
    this.selectedStatus.set(null);
    this.selectedDiscountType.set(null);
    this.pageIndex.set(0);
    this.loadPromotions();
  }

  goToPage(index: number): void {
    if (index < 0 || index >= this.totalPages() || index === this.pageIndex()) {
      return;
    }
    this.pageIndex.set(index);
    this.loadPromotions();
    this.scrollRestoration.scrollToTop();
  }

  openCreateModal(): void {
    const hotelId = this.propertyService.currentHotelId();
    if (!hotelId) {
      return;
    }

    const today = this.toIsoDate(new Date());
    const nextMonth = this.toIsoDate(this.addDays(new Date(), 30));

    this.editingPromotion.set(null);
    this.formErrorMessage.set(null);
    this.selectedTargetIds.set([]);
    this.activeDiscountType.set(PromotionDiscountType.Percentage);
    this.activeScopeType.set(PromotionScopeType.AllRooms);
    this.currentStartDate.set(today);

    this.form.enable({ emitEvent: false });
    this.form.reset(
      {
        code: '',
        name: '',
        description: '',
        discountType: PromotionDiscountType.Percentage,
        discountValue: 10,
        maxDiscountAmount: null,
        startDate: today,
        endDate: nextMonth,
        minOrderAmount: null,
        minNights: null,
        maxUsageCount: null,
        maxUsagePerCustomer: null,
        scopeType: PromotionScopeType.AllRooms,
        isActive: true,
      },
      { emitEvent: false }
    );
    this.form.markAsUntouched();
    this.isFormModalOpen.set(true);
  }

  openEditModal(item: ManagerPromotionDto): void {
    const startIso = this.extractIsoDate(item.startDate);
    const endIso = this.extractIsoDate(item.endDate);

    this.editingPromotion.set(item);
    this.formErrorMessage.set(null);
    this.activeDiscountType.set(item.discountType);
    this.activeScopeType.set(item.scopeType);
    this.currentStartDate.set(startIso);
    this.selectedTargetIds.set([...(item.targetIds ?? [])]);

    this.form.enable({ emitEvent: false });
    this.form.reset(
      {
        code: item.code,
        name: item.name,
        description: item.description ?? '',
        discountType: item.discountType,
        discountValue: item.discountValue,
        maxDiscountAmount: item.maxDiscountAmount ?? null,
        startDate: startIso,
        endDate: endIso,
        minOrderAmount: item.minOrderAmount ?? null,
        minNights: item.minNights ?? null,
        maxUsageCount: item.maxUsageCount ?? null,
        maxUsagePerCustomer: item.maxUsagePerCustomer ?? null,
        scopeType: item.scopeType,
        isActive: item.isActive,
      },
      { emitEvent: false }
    );

    // Q3: lock Code and DiscountType when UsedCount > 0
    if (item.isCodeAndTypeLocked) {
      this.form.get('code')?.disable({ emitEvent: false });
      this.form.get('discountType')?.disable({ emitEvent: false });
    }

    this.form.markAsUntouched();
    this.isFormModalOpen.set(true);
  }

  closeFormModal(): void {
    this.isFormModalOpen.set(false);
    this.formErrorMessage.set(null);
  }

  generateRandomCode(): void {
    if (this.editingPromotion()?.isCodeAndTypeLocked) {
      return;
    }
    const chars = 'ABCDEFGHJKLMNPQRSTUVWXYZ23456789';
    let suffix = '';
    for (let i = 0; i < 6; i++) {
      suffix += chars.charAt(Math.floor(Math.random() * chars.length));
    }
    this.form.get('code')?.setValue(`PROMO-${suffix}`);
    this.form.get('code')?.markAsDirty();
  }

  onCodeBlur(): void {
    const ctrl = this.form.get('code');
    if (ctrl && !ctrl.disabled) {
      const normalized = String(ctrl.value ?? '').trim().toUpperCase();
      ctrl.setValue(normalized, { emitEvent: false });
    }
  }

  isTargetSelected(id: string): boolean {
    return this.selectedTargetIds().includes(id);
  }

  toggleTargetId(id: string): void {
    const current = this.selectedTargetIds();
    if (current.includes(id)) {
      this.selectedTargetIds.set(current.filter(x => x !== id));
    } else {
      this.selectedTargetIds.set([...current, id]);
    }
  }

  savePromotion(): void {
    const hotelId = this.propertyService.currentHotelId();
    if (!hotelId || this.isSaving()) {
      return;
    }

    this.formErrorMessage.set(null);
    this.form.markAllAsTouched();

    const raw = this.form.getRawValue();
    const code = String(raw.code ?? '').trim().toUpperCase();
    const name = String(raw.name ?? '').trim();
    const discountType = raw.discountType ?? PromotionDiscountType.Percentage;
    const discountValue = Number(raw.discountValue);
    const startDate = String(raw.startDate ?? '').trim();
    const endDate = String(raw.endDate ?? '').trim();
    const scopeType = raw.scopeType ?? PromotionScopeType.AllRooms;

    if (!code || !CODE_PATTERN.test(code)) {
      this.formErrorMessage.set(this.localization.instant('::Promotions:ValidationCodePattern'));
      return;
    }

    if (!name || this.form.get('name')?.invalid) {
      this.formErrorMessage.set(this.localization.instant('::Promotions:ValidationRequiredFields'));
      return;
    }

    if (
      !Number.isFinite(discountValue) ||
      discountValue <= 0 ||
      (discountType === PromotionDiscountType.Percentage && discountValue > 100)
    ) {
      this.formErrorMessage.set(this.localization.instant('::Promotions:ValidationDiscountRange'));
      return;
    }

    if (!startDate || !endDate || endDate < startDate) {
      this.formErrorMessage.set(this.localization.instant('::Promotions:ValidationDateRange'));
      return;
    }

    if (scopeType !== PromotionScopeType.AllRooms && this.selectedTargetIds().length === 0) {
      this.formErrorMessage.set(this.localization.instant('::Promotions:ValidationScopeTargets'));
      return;
    }

    const payload: CreateUpdatePromotionDto = {
      hotelId,
      code,
      name,
      description: raw.description ? String(raw.description).trim() : null,
      discountType,
      discountValue,
      maxDiscountAmount:
        discountType === PromotionDiscountType.Percentage ? this.parseOptionalPositiveNumber(raw.maxDiscountAmount) : null,
      startDate,
      endDate,
      minOrderAmount: this.parseOptionalNonNegativeNumber(raw.minOrderAmount),
      minNights: this.parseOptionalInteger(raw.minNights),
      maxUsageCount: this.parseOptionalInteger(raw.maxUsageCount),
      maxUsagePerCustomer: this.parseOptionalInteger(raw.maxUsagePerCustomer),
      scopeType,
      targetIds: scopeType === PromotionScopeType.AllRooms ? [] : [...this.selectedTargetIds()],
      isActive: !!raw.isActive,
    };

    const editing = this.editingPromotion();
    this.isSaving.set(true);

    const request$ = editing
      ? this.promotionService.update(editing.id, payload)
      : this.promotionService.create(payload);

    request$.subscribe({
      next: () => {
        this.isSaving.set(false);
        this.isFormModalOpen.set(false);
        this.toastr.success(
          editing ? '::Promotions:UpdateSuccessToast' : '::Promotions:CreateSuccessToast',
          '::Toastr:Success'
        );
        if (!editing) {
          this.pageIndex.set(0);
        }
        this.loadPromotions();
      },
      error: err => {
        this.isSaving.set(false);
        const msg = this.extractApiErrorMessage(err);
        this.formErrorMessage.set(msg);
        this.toastr.error(msg, '::Toastr:Error');
      },
    });
  }

  toggleActive(item: ManagerPromotionDto): void {
    if (this.togglingId()) {
      return;
    }

    this.togglingId.set(item.id);
    this.promotionService.toggleActive(item.id).subscribe({
      next: updated => {
        this.togglingId.set(null);
        if (updated.isActive) {
          this.toastr.success(
            this.localization.instant('::Promotions:ToggleActiveSuccessToast', updated.name, updated.code),
            '::Promotions:ToggleActiveToastTitle'
          );
        } else {
          this.toastr.warning(
            this.localization.instant('::Promotions:TogglePauseSuccessToast', updated.name, updated.code),
            '::Promotions:TogglePauseToastTitle'
          );
        }
        this.loadPromotions();
      },
      error: err => {
        this.togglingId.set(null);
        this.toastr.error(this.extractApiErrorMessage(err), '::Toastr:Error');
      },
    });
  }

  openDeleteModal(item: ManagerPromotionDto): void {
    if (!item.canDelete) {
      this.toastr.warning('::BookingHotel:PromotionInUseCannotDelete', '::Toastr:Warning');
      return;
    }
    this.deletingPromotion.set(item);
    this.isDeleteModalOpen.set(true);
  }

  closeDeleteModal(): void {
    this.isDeleteModalOpen.set(false);
    this.deletingPromotion.set(null);
  }

  confirmDelete(): void {
    const target = this.deletingPromotion();
    if (!target || this.isDeleting()) {
      return;
    }

    this.isDeleting.set(true);
    this.promotionService.delete(target.id).subscribe({
      next: () => {
        this.isDeleting.set(false);
        this.isDeleteModalOpen.set(false);
        this.deletingPromotion.set(null);
        this.toastr.success('::Promotions:DeleteSuccessToast', '::Toastr:Success');
        if (this.promotions().length === 1 && this.pageIndex() > 0) {
          this.pageIndex.set(this.pageIndex() - 1);
        }
        this.loadPromotions();
      },
      error: err => {
        this.isDeleting.set(false);
        this.toastr.error(this.extractApiErrorMessage(err), '::Toastr:Error');
      },
    });
  }

  copyCode(code: string): void {
    if (typeof navigator !== 'undefined' && navigator.clipboard?.writeText) {
      void navigator.clipboard.writeText(code);
    }
    this.toastr.info(
      this.localization.instant('::Promotions:CodeCopiedToast', code),
      '::Toastr:Info'
    );
  }

  getStatusBadgeClass(status: PromotionStatus): string {
    switch (status) {
      case PromotionStatus.Active:
        return 'status-active';
      case PromotionStatus.Scheduled:
        return 'status-scheduled';
      case PromotionStatus.Paused:
        return 'status-paused';
      case PromotionStatus.Exhausted:
        return 'status-exhausted';
      case PromotionStatus.Expired:
      default:
        return 'status-expired';
    }
  }

  getStatusLabelKey(status: PromotionStatus): string {
    switch (status) {
      case PromotionStatus.Active:
        return '::Promotions:Status:Active';
      case PromotionStatus.Scheduled:
        return '::Promotions:Status:Scheduled';
      case PromotionStatus.Paused:
        return '::Promotions:Status:Paused';
      case PromotionStatus.Exhausted:
        return '::Promotions:Status:Exhausted';
      case PromotionStatus.Expired:
      default:
        return '::Promotions:Status:Expired';
    }
  }

  formatVnd(value: number | null | undefined): string {
    return new Intl.NumberFormat('vi-VN', { maximumFractionDigits: 0 }).format(value ?? 0);
  }

  private parseOptionalPositiveNumber(val: unknown): number | null {
    if (val === null || val === undefined || val === '') return null;
    const n = Number(val);
    return Number.isFinite(n) ? n : null;
  }

  private parseOptionalNonNegativeNumber(val: unknown): number | null {
    if (val === null || val === undefined || val === '') return null;
    const n = Number(val);
    return Number.isFinite(n) ? n : null;
  }

  private parseOptionalInteger(val: unknown): number | null {
    if (val === null || val === undefined || val === '') return null;
    const n = Math.floor(Number(val));
    return Number.isFinite(n) ? n : null;
  }

  private extractApiErrorMessage(err: any): string {
    const apiErr = err?.error?.error;
    if (apiErr?.message) {
      return apiErr.message;
    }
    if (apiErr?.code) {
      const translated = this.localization.instant(`::${apiErr.code}`);
      if (translated && translated !== `::${apiErr.code}`) {
        return translated;
      }
    }
    return this.localization.instant('::Common:ErrorOccurred');
  }

  private extractIsoDate(value: string | null | undefined): string {
    if (!value) return '';
    return value.split('T')[0];
  }

  private toIsoDate(date: Date): string {
    const y = date.getFullYear();
    const m = String(date.getMonth() + 1).padStart(2, '0');
    const d = String(date.getDate()).padStart(2, '0');
    return `${y}-${m}-${d}`;
  }

  private addDays(date: Date, days: number): Date {
    const next = new Date(date.getFullYear(), date.getMonth(), date.getDate());
    next.setDate(next.getDate() + days);
    return next;
  }
}
