import {
  ChangeDetectionStrategy,
  Component,
  OnInit,
  computed,
  inject,
  signal,
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { LocalizationPipe, LocalizationService, SessionStateService } from '@abp/ng.core';
import { toSignal } from '@angular/core/rxjs-interop';
import {
  CreateUpdateSystemPromotionDto,
  PromotionDiscountType,
  PromotionStatus,
  SystemPromotionDto,
  SystemPromotionService,
  SystemPromotionSummaryDto,
} from '../services/system-promotion.service';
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
  selector: 'bh-platform-promotion-list',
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
  templateUrl: './platform-promotion-list.component.html',
  styleUrls: ['./platform-promotion-list.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PlatformPromotionListComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly promotionService = inject(SystemPromotionService);
  private readonly toastr = inject(BhToastrService);
  private readonly scrollRestoration = inject(ScrollRestorationService);
  private readonly localization = inject(LocalizationService);
  private readonly sessionState = inject(SessionStateService);
  private readonly currentLang = toSignal(this.sessionState.getLanguage$(), { initialValue: 'vi' });

  readonly PromotionDiscountType = PromotionDiscountType;
  readonly PromotionStatus = PromotionStatus;

  readonly isLoading = signal<boolean>(false);
  readonly isSaving = signal<boolean>(false);
  readonly togglingId = signal<string | null>(null);

  readonly summary = signal<SystemPromotionSummaryDto>({
    totalCount: 0,
    activeCount: 0,
    scheduledCount: 0,
    inactiveOrExpiredCount: 0,
  });
  readonly promotions = signal<SystemPromotionDto[]>([]);
  readonly totalCount = signal<number>(0);

  // Filters & Pagination
  readonly searchKeyword = signal<string>('');
  readonly selectedStatus = signal<PromotionStatus | null>(null);
  readonly selectedDiscountType = signal<PromotionDiscountType | null>(null);
  readonly pageIndex = signal<number>(0);
  readonly pageSize = 10;

  // Create / Edit Modal State
  readonly isFormModalOpen = signal<boolean>(false);
  readonly editingPromotion = signal<SystemPromotionDto | null>(null);
  readonly formErrorMessage = signal<string | null>(null);

  // Delete Confirm Modal State
  readonly isDeleteModalOpen = signal<boolean>(false);
  readonly deletingPromotion = signal<SystemPromotionDto | null>(null);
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
    isActive: [true],
  });

  readonly activeDiscountType = signal<PromotionDiscountType>(PromotionDiscountType.Percentage);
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

  readonly formModalConfig = computed<BhModalConfig>(() => ({
    titleKey: this.editingPromotion()
      ? '::SystemPromotions:ModalEditTitle'
      : '::SystemPromotions:ModalCreateTitle',
    iconClass: 'fa-solid fa-tags text-info',
    confirmTextKey: '::SystemPromotions:SaveButton',
    cancelTextKey: '::Common:Cancel',
    confirmVariant: 'primary',
    size: 'lg',
  }));

  readonly deleteModalConfig: BhModalConfig = {
    titleKey: '::SystemPromotions:DeleteModalTitle',
    iconClass: 'fa-solid fa-trash-can text-danger',
    confirmTextKey: '::SystemPromotions:DeleteConfirmButton',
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

  constructor() {
    this.form.get('discountType')?.valueChanges.subscribe(val => {
      const next = (val ?? PromotionDiscountType.Percentage) as PromotionDiscountType;
      this.activeDiscountType.set(next);
      if (next === PromotionDiscountType.FixedAmount) {
        this.form.get('maxDiscountAmount')?.setValue(null, { emitEvent: false });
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
  }

  ngOnInit(): void {
    this.loadPromotions();
  }

  loadPromotions(): void {
    this.isLoading.set(true);
    this.promotionService
      .getList({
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
    const today = this.toIsoDate(new Date());
    const nextMonth = this.toIsoDate(this.addDays(new Date(), 30));

    this.editingPromotion.set(null);
    this.formErrorMessage.set(null);
    this.activeDiscountType.set(PromotionDiscountType.Percentage);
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
        isActive: true,
      },
      { emitEvent: false }
    );
    this.form.markAsUntouched();
    this.isFormModalOpen.set(true);
  }

  openEditModal(item: SystemPromotionDto): void {
    const startIso = this.extractIsoDate(item.startDate);
    const endIso = this.extractIsoDate(item.endDate);

    this.editingPromotion.set(item);
    this.formErrorMessage.set(null);
    this.activeDiscountType.set(item.discountType);
    this.currentStartDate.set(startIso);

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
        isActive: item.isActive,
      },
      { emitEvent: false }
    );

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
    this.form.get('code')?.setValue(`BH-${suffix}`);
    this.form.get('code')?.markAsDirty();
  }

  onCodeBlur(): void {
    const ctrl = this.form.get('code');
    if (ctrl && !ctrl.disabled) {
      const normalized = String(ctrl.value ?? '').trim().toUpperCase();
      ctrl.setValue(normalized, { emitEvent: false });
    }
  }

  savePromotion(): void {
    if (this.isSaving()) {
      return;
    }

    this.form.markAllAsTouched();
    this.formErrorMessage.set(null);

    const raw = this.form.getRawValue();
    const code = String(raw.code ?? '').trim().toUpperCase();
    const name = String(raw.name ?? '').trim();
    const discountType = (raw.discountType ?? PromotionDiscountType.Percentage) as PromotionDiscountType;
    const discountValue = Number(raw.discountValue);
    const maxDiscountAmount = this.toNullableNumber(raw.maxDiscountAmount);
    const startDate = String(raw.startDate ?? '').trim();
    const endDate = String(raw.endDate ?? '').trim();
    const minOrderAmount = this.toNullableNumber(raw.minOrderAmount);
    const minNights = this.toNullableInt(raw.minNights);
    const maxUsageCount = this.toNullableInt(raw.maxUsageCount);
    const maxUsagePerCustomer = this.toNullableInt(raw.maxUsagePerCustomer);

    if (!CODE_PATTERN.test(code)) {
      this.formErrorMessage.set(this.localization.instant('::Promotions:ValidationCodePattern'));
      return;
    }
    if (!name || !startDate || !endDate) {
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
    if (endDate < startDate) {
      this.formErrorMessage.set(this.localization.instant('::Promotions:ValidationDateRange'));
      return;
    }

    const payload: CreateUpdateSystemPromotionDto = {
      code,
      name,
      description: String(raw.description ?? '').trim() || null,
      discountType,
      discountValue,
      maxDiscountAmount: discountType === PromotionDiscountType.Percentage ? maxDiscountAmount : null,
      startDate,
      endDate,
      minOrderAmount,
      minNights,
      maxUsageCount,
      maxUsagePerCustomer,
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
          editing ? '::SystemPromotions:UpdateSuccessToast' : '::SystemPromotions:CreateSuccessToast',
          '::Toastr:Success'
        );
        if (!editing) {
          this.pageIndex.set(0);
        }
        this.loadPromotions();
      },
      error: err => {
        this.isSaving.set(false);
        const msg = this.extractApiError(err);
        this.formErrorMessage.set(msg);
        this.toastr.error(msg, '::Toastr:Error');
      },
    });
  }

  toggleActive(item: SystemPromotionDto): void {
    if (this.togglingId()) {
      return;
    }

    this.togglingId.set(item.id);
    this.promotionService.toggleActive(item.id).subscribe({
      next: updated => {
        this.togglingId.set(null);
        this.toastr.success(
          this.localization.instant(
            updated.isActive ? '::Promotions:ToggleActiveSuccessToast' : '::Promotions:TogglePauseSuccessToast',
            updated.name,
            updated.code
          ),
          updated.isActive ? '::Promotions:ToggleActiveToastTitle' : '::Promotions:TogglePauseToastTitle'
        );
        this.loadPromotions();
      },
      error: err => {
        this.togglingId.set(null);
        this.toastr.error(this.extractApiError(err), '::Toastr:Error');
      },
    });
  }

  openDeleteModal(item: SystemPromotionDto): void {
    if (!item.canDelete) {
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
        this.toastr.success('::SystemPromotions:DeleteSuccessToast', '::Toastr:Success');
        if (this.promotions().length === 1 && this.pageIndex() > 0) {
          this.pageIndex.update(p => Math.max(0, p - 1));
        }
        this.loadPromotions();
      },
      error: err => {
        this.isDeleting.set(false);
        this.toastr.error(this.extractApiError(err), '::Toastr:Error');
      },
    });
  }

  copyCode(code: string): void {
    if (typeof navigator !== 'undefined' && navigator.clipboard) {
      navigator.clipboard.writeText(code).catch(() => {});
    }
    this.toastr.success(
      this.localization.instant('::Promotions:CodeCopiedToast', code),
      '::Toastr:Success'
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
    if (value === null || value === undefined) return '0';
    return new Intl.NumberFormat('vi-VN').format(Math.round(value));
  }

  private toNullableNumber(val: unknown): number | null {
    if (val === null || val === undefined || val === '') return null;
    const num = Number(val);
    return Number.isFinite(num) ? num : null;
  }

  private toNullableInt(val: unknown): number | null {
    if (val === null || val === undefined || val === '') return null;
    const num = Math.trunc(Number(val));
    return Number.isFinite(num) ? num : null;
  }

  private toIsoDate(d: Date): string {
    const yyyy = d.getFullYear();
    const mm = String(d.getMonth() + 1).padStart(2, '0');
    const dd = String(d.getDate()).padStart(2, '0');
    return `${yyyy}-${mm}-${dd}`;
  }

  private addDays(d: Date, days: number): Date {
    const next = new Date(d);
    next.setDate(next.getDate() + days);
    return next;
  }

  private extractIsoDate(isoOrDate: string): string {
    if (!isoOrDate) return this.toIsoDate(new Date());
    return isoOrDate.substring(0, 10);
  }

  private extractApiError(err: unknown): string {
    const e = err as { error?: { error?: { message?: string; details?: string } }; message?: string };
    return (
      e?.error?.error?.message ||
      e?.error?.error?.details ||
      this.localization.instant('::Common:ErrorOccurred')
    );
  }
}
