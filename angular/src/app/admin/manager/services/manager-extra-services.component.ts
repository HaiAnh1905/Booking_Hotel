import { ChangeDetectionStrategy, Component, computed, effect, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { LocalizationPipe, LocalizationService } from '@abp/ng.core';
import {
  CreateUpdateHotelExtraServiceDto,
  ExtraServiceCategory,
  FolioService,
  HotelExtraServiceDto,
} from '../../services/folio/folio.service';
import { PropertyContextService } from '../../services/property-context.service';
import { BhToastrService } from '../../../shared/components/toastr/bh-toastr.service';
import { BhModalComponent } from '../../../shared/components/modal/bh-modal.component';
import { BhEmptyStateComponent } from '../../../shared/components/empty-state/bh-empty-state.component';
import { BhLoadingSpinnerComponent } from '../../../shared/components/loading-spinner/bh-loading-spinner.component';
import {
  BhSearchableSelectComponent,
  SelectOption,
} from '../../../shared/components/searchable-select/bh-searchable-select.component';

@Component({
  selector: 'bh-manager-extra-services',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    LocalizationPipe,
    BhModalComponent,
    BhEmptyStateComponent,
    BhLoadingSpinnerComponent,
    BhSearchableSelectComponent,
  ],
  templateUrl: './manager-extra-services.component.html',
  styleUrls: ['./manager-extra-services.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ManagerExtraServicesComponent {
  private readonly folioService = inject(FolioService);
  private readonly propertyService = inject(PropertyContextService);
  private readonly toastr = inject(BhToastrService);
  private readonly localization = inject(LocalizationService);

  readonly ExtraServiceCategory = ExtraServiceCategory;

  readonly services = signal<HotelExtraServiceDto[]>([]);
  readonly isLoading = signal<boolean>(false);
  readonly isSaving = signal<boolean>(false);

  // Filters
  readonly selectedCategory = signal<ExtraServiceCategory | null>(null);
  readonly selectedActiveFilter = signal<string>('all');
  readonly keyword = signal<string>('');

  // Modal state
  readonly isModalOpen = signal<boolean>(false);
  readonly editingId = signal<string | null>(null);
  formNameVi = '';
  formNameEn = '';
  formCategory: ExtraServiceCategory = ExtraServiceCategory.Minibar;
  formUnitVi = '';
  formUnitEn = '';
  formUnitPrice = 0;
  formDescription = '';
  formIsActive = true;

  readonly categoryOptions = computed<SelectOption[]>(() => [
    { value: ExtraServiceCategory.Minibar, label: this.localization.instant('Folio:ServiceCategory:Minibar') },
    { value: ExtraServiceCategory.Laundry, label: this.localization.instant('Folio:ServiceCategory:Laundry') },
    { value: ExtraServiceCategory.FoodAndBeverage, label: this.localization.instant('Folio:ServiceCategory:FoodAndBeverage') },
    { value: ExtraServiceCategory.AirportTransfer, label: this.localization.instant('Folio:ServiceCategory:AirportTransfer') },
    { value: ExtraServiceCategory.DamageFee, label: this.localization.instant('Folio:ServiceCategory:DamageFee') },
    { value: ExtraServiceCategory.Other, label: this.localization.instant('Folio:ServiceCategory:Other') },
  ]);

  readonly filterCategoryOptions = computed<SelectOption[]>(() => [
    { value: null, label: this.localization.instant('Folio:FilterAllStatuses') },
    ...this.categoryOptions(),
  ]);

  readonly activeFilterOptions = computed<SelectOption[]>(() => [
    { value: 'all', label: this.localization.instant('Folio:FilterAllStatuses') },
    { value: 'active', label: this.localization.instant('ExtraService:StatusActive') },
    { value: 'inactive', label: this.localization.instant('ExtraService:StatusInactive') },
  ]);

  readonly activeCount = computed(() => this.services().filter(s => s.isActive).length);

  constructor() {
    effect(() => {
      const hotelId = this.propertyService.currentHotelId();
      if (hotelId) {
        this.loadServices();
      } else {
        this.services.set([]);
      }
    });
  }

  loadServices(): void {
    const hotelId = this.propertyService.currentHotelId();
    if (!hotelId) return;

    const activeFilter = this.selectedActiveFilter();
    const isActive = activeFilter === 'active' ? true : activeFilter === 'inactive' ? false : null;

    this.isLoading.set(true);
    this.folioService
      .getManagerExtraServices({
        hotelId,
        category: this.selectedCategory(),
        isActive,
        keyword: this.keyword(),
      })
      .subscribe({
        next: list => {
          this.services.set(list || []);
          this.isLoading.set(false);
        },
        error: err => {
          this.toastr.error(
            err?.error?.error?.message || this.localization.instant('Common:Error'),
            this.localization.instant('Common:Error')
          );
          this.services.set([]);
          this.isLoading.set(false);
        },
      });
  }

  onCategoryFilterChange(val: ExtraServiceCategory | null): void {
    this.selectedCategory.set(val);
    this.loadServices();
  }

  onActiveFilterChange(val: string): void {
    this.selectedActiveFilter.set(val || 'all');
    this.loadServices();
  }

  openCreateModal(): void {
    this.editingId.set(null);
    this.formNameVi = '';
    this.formNameEn = '';
    this.formCategory = ExtraServiceCategory.Minibar;
    this.formUnitVi = '';
    this.formUnitEn = '';
    this.formUnitPrice = 0;
    this.formDescription = '';
    this.formIsActive = true;
    this.isModalOpen.set(true);
  }

  openEditModal(item: HotelExtraServiceDto): void {
    this.editingId.set(item.id);
    this.formNameVi = item.nameVi;
    this.formNameEn = item.nameEn;
    this.formCategory = item.category;
    this.formUnitVi = item.unitVi;
    this.formUnitEn = item.unitEn;
    this.formUnitPrice = item.unitPrice;
    this.formDescription = item.description || '';
    this.formIsActive = item.isActive;
    this.isModalOpen.set(true);
  }

  closeModal(): void {
    this.isModalOpen.set(false);
  }

  saveService(): void {
    const hotelId = this.propertyService.currentHotelId();
    if (!hotelId) return;

    if (
      !this.formNameVi.trim() ||
      !this.formNameEn.trim() ||
      !this.formUnitVi.trim() ||
      !this.formUnitEn.trim() ||
      this.formUnitPrice < 0
    ) {
      this.toastr.warning(
        this.localization.instant('Common:RequiredFieldsMissing'),
        this.localization.instant('Common:Warning')
      );
      return;
    }

    const payload: CreateUpdateHotelExtraServiceDto = {
      hotelId,
      nameVi: this.formNameVi.trim(),
      nameEn: this.formNameEn.trim(),
      category: this.formCategory,
      unitVi: this.formUnitVi.trim(),
      unitEn: this.formUnitEn.trim(),
      unitPrice: Number(this.formUnitPrice) || 0,
      description: this.formDescription.trim() || undefined,
      isActive: this.formIsActive,
    };

    this.isSaving.set(true);
    const id = this.editingId();
    const request$ = id
      ? this.folioService.updateExtraService(id, payload)
      : this.folioService.createExtraService(payload);

    request$.subscribe({
      next: () => {
        this.isSaving.set(false);
        this.isModalOpen.set(false);
        this.toastr.success(
          this.localization.instant('ExtraService:SaveSuccess'),
          this.localization.instant('Common:Success')
        );
        this.loadServices();
      },
      error: err => {
        this.isSaving.set(false);
        this.toastr.error(
          err?.error?.error?.message || this.localization.instant('Common:Error'),
          this.localization.instant('Common:Error')
        );
      },
    });
  }

  toggleActive(item: HotelExtraServiceDto): void {
    const hotelId = this.propertyService.currentHotelId();
    if (!hotelId) return;

    this.folioService.toggleExtraServiceActive(item.id, hotelId).subscribe({
      next: () => {
        this.toastr.success(
          this.localization.instant('ExtraService:ToggleSuccess'),
          this.localization.instant('Common:Success')
        );
        this.loadServices();
      },
      error: err => {
        this.toastr.error(
          err?.error?.error?.message || this.localization.instant('Common:Error'),
          this.localization.instant('Common:Error')
        );
      },
    });
  }

  getCategoryLabelKey(category: ExtraServiceCategory): string {
    switch (category) {
      case ExtraServiceCategory.Minibar:
        return 'Folio:ServiceCategory:Minibar';
      case ExtraServiceCategory.Laundry:
        return 'Folio:ServiceCategory:Laundry';
      case ExtraServiceCategory.FoodAndBeverage:
        return 'Folio:ServiceCategory:FoodAndBeverage';
      case ExtraServiceCategory.AirportTransfer:
        return 'Folio:ServiceCategory:AirportTransfer';
      case ExtraServiceCategory.DamageFee:
        return 'Folio:ServiceCategory:DamageFee';
      default:
        return 'Folio:ServiceCategory:Other';
    }
  }
}
