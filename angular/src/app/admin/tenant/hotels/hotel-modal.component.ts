import { ChangeDetectionStrategy, Component, EventEmitter, Input, OnChanges, OnDestroy, Output, SimpleChanges, inject, ChangeDetectorRef } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormBuilder, FormGroup, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { LocalizationPipe, LocalizationService } from '@abp/ng.core';
import { BhModalComponent } from '../../../shared/components/modal/bh-modal.component';
import { BhModalConfig } from '../../../shared/models/ui-models';
import { BhSearchableSelectComponent, SelectOption } from '../../../shared/components/searchable-select/bh-searchable-select.component';
import { CreateUpdateHotelDto, HotelDto, HotelImageDto, HotelService, HotelStatus } from '../../services/hotel.service';

export interface PendingHotelImage {
  file: File;
  previewUrl: string;
  caption: string;
  isPrimary: boolean;
}

export type HotelModalSavePayload = CreateUpdateHotelDto & {
  pendingImages?: PendingHotelImage[];
};

const MAX_IMAGE_SIZE_BYTES = 10 * 1024 * 1024;
const ALLOWED_MIME_TYPES = ['image/jpeg', 'image/png', 'image/webp', 'image/gif'];

@Component({
  selector: 'bh-hotel-modal',
  standalone: true,
  imports: [CommonModule, FormsModule, ReactiveFormsModule, LocalizationPipe, BhModalComponent, BhSearchableSelectComponent],
  template: `
    <bh-modal
      [isOpen]="isOpen"
      [config]="modalConfig"
      (confirm)="onSubmit()"
      (cancel)="onCancel()"
    >
      <form [formGroup]="form" class="hotel-form" (ngSubmit)="onSubmit()">
        <div *ngIf="errorMessage" class="alert alert-danger d-flex align-items-center mb-3">
          <i class="fa-solid fa-triangle-exclamation me-2"></i>
          <div>{{ errorMessage }}</div>
        </div>

        <div class="row g-3">
          <div class="col-md-8">
            <label class="form-label">{{ 'TenantHotels:FieldName' | abpLocalization }} <span class="text-danger">*</span></label>
            <input
              type="text"
              class="form-control"
              formControlName="name"
              [class.is-invalid]="(form.get('name')?.touched && form.get('name')?.invalid) || !!nameExistsError"
              [placeholder]="'TenantHotels:FieldName' | abpLocalization"
              (blur)="onNameBlur()"
              (input)="onNameInput()"
            />
            <div class="text-danger small mt-1" *ngIf="nameExistsError">
              {{ nameExistsError }}
            </div>
            <div class="text-danger small mt-1" *ngIf="!nameExistsError && form.get('name')?.touched && form.get('name')?.invalid">
              {{ 'Common:FieldRequired' | abpLocalization }}
            </div>
          </div>

          <div class="col-md-4">
            <label class="form-label">{{ 'TenantHotels:FieldCode' | abpLocalization }} <span class="text-danger">*</span></label>
            <input
              type="text"
              class="form-control text-uppercase"
              formControlName="code"
              [placeholder]="'TenantHotels:PlaceholderCode' | abpLocalization"
              (input)="onCodeInput($event)"
            />
            <div class="text-danger small mt-1" *ngIf="form.get('code')?.touched && form.get('code')?.invalid">
              {{ 'TenantHotels:CodeValidation' | abpLocalization }}
            </div>
          </div>

          <div class="col-md-7">
            <label class="form-label">{{ 'TenantHotels:FieldAddress' | abpLocalization }} <span class="text-danger">*</span></label>
            <input
              type="text"
              class="form-control"
              formControlName="address"
              [placeholder]="'TenantHotels:FieldAddress' | abpLocalization"
            />
            <div class="text-danger small mt-1" *ngIf="form.get('address')?.touched && form.get('address')?.invalid">
              {{ 'Common:FieldRequired' | abpLocalization }}
            </div>
          </div>

          <div class="col-md-5">
            <label class="form-label">{{ 'TenantHotels:FieldCity' | abpLocalization }} <span class="text-danger">*</span></label>
            <bh-searchable-select
              formControlName="city"
              [options]="provinceOptions"
              [placeholder]="'TenantHotels:SelectCity' | abpLocalization"
              [searchPlaceholder]="'TenantHotels:SearchProvincePlaceholder' | abpLocalization"
              [emptyText]="'TenantHotels:NoMatchingResults' | abpLocalization"
              [clearable]="false"
            ></bh-searchable-select>
            <div class="text-danger small mt-1" *ngIf="form.get('city')?.touched && form.get('city')?.invalid">
              {{ 'Common:FieldRequired' | abpLocalization }}
            </div>
          </div>

          <div class="col-md-6">
            <label class="form-label">{{ 'TenantHotels:FieldPhone' | abpLocalization }} <span class="text-danger">*</span></label>
            <input
              type="text"
              class="form-control"
              formControlName="phone"
              [placeholder]="'TenantHotels:PlaceholderPhone' | abpLocalization"
            />
            <div class="text-danger small mt-1" *ngIf="form.get('phone')?.touched && form.get('phone')?.invalid">
              {{ 'Common:FieldRequired' | abpLocalization }}
            </div>
          </div>

          <div class="col-md-6">
            <label class="form-label">{{ 'TenantHotels:FieldEmail' | abpLocalization }} <span class="text-danger">*</span></label>
            <input
              type="email"
              class="form-control"
              formControlName="email"
              placeholder="branch@bookinghotel.vn"
            />
            <div class="text-danger small mt-1" *ngIf="form.get('email')?.touched && form.get('email')?.invalid">
              {{ 'Common:FieldRequired' | abpLocalization }}
            </div>
          </div>

          <div class="col-md-4">
            <label class="form-label">{{ 'TenantHotels:FieldRating' | abpLocalization }} <span class="text-danger">*</span></label>
            <bh-searchable-select
              formControlName="starRating"
              [options]="starRatingOptions"
              [searchable]="false"
              [clearable]="false"
              [placeholder]="'TenantHotels:FieldRating' | abpLocalization"
            ></bh-searchable-select>
          </div>

          <div class="col-md-4">
            <label class="form-label">{{ 'TenantHotels:FieldCapacity' | abpLocalization }} <span class="text-danger">*</span></label>
            <input type="number" class="form-control" formControlName="roomCount" min="1" max="5000" />
            <div class="text-danger small mt-1" *ngIf="form.get('roomCount')?.touched && form.get('roomCount')?.invalid">
              {{ 'Common:FieldRequired' | abpLocalization }}
            </div>
          </div>

          <div class="col-md-4">
            <label class="form-label">{{ 'TenantHotels:ColStatus' | abpLocalization }} <span class="text-danger">*</span></label>
            <bh-searchable-select
              formControlName="status"
              [options]="statusOptions"
              [searchable]="false"
              [clearable]="false"
              [placeholder]="'TenantHotels:ColStatus' | abpLocalization"
            ></bh-searchable-select>
          </div>

          <div class="col-md-4">
            <label class="form-label">{{ 'TenantHotels:StandardCheckInTime' | abpLocalization }} <span class="text-danger">*</span></label>
            <input type="time" class="form-control" formControlName="standardCheckInTime" />
          </div>

          <div class="col-md-4">
            <label class="form-label">{{ 'TenantHotels:StandardCheckOutTime' | abpLocalization }} <span class="text-danger">*</span></label>
            <input type="time" class="form-control" formControlName="standardCheckOutTime" />
          </div>

          <div class="col-md-4">
            <label class="form-label">{{ 'TenantHotels:BookingCutoffDays' | abpLocalization }} <span class="text-danger">*</span></label>
            <input type="number" class="form-control" formControlName="bookingCutoffDays" min="1" max="90" />
          </div>

          <div class="col-md-12">
            <label class="form-label">{{ 'TenantHotels:FieldManager' | abpLocalization }}</label>
            <bh-searchable-select
              formControlName="managerUserId"
              [options]="managerOptions"
              [placeholder]="'TenantHotels:SelectManager' | abpLocalization"
              [searchPlaceholder]="'TenantHotels:SearchManagerPlaceholder' | abpLocalization"
              [emptyText]="'TenantHotels:NoMatchingResults' | abpLocalization"
              [clearable]="true"
              [clearOptionLabel]="'TenantHotels:UnassignedManager' | abpLocalization"
            ></bh-searchable-select>
          </div>

          <!-- ==================== HÌNH ẢNH CƠ SỞ KHÁCH SẠN (CLOUDINARY) ==================== -->
          <div class="col-md-12">
            <div class="tenant-images-section">
              <div class="tenant-images-header">
                <div>
                  <label class="form-label fw-semibold mb-0">
                    <i class="fa-solid fa-images text-primary me-1"></i>
                    {{ 'Manager:HotelProfile:GalleryTitle' | abpLocalization }}
                    <span class="img-count-badge">{{ hotel ? existingImages.length : pendingImages.length }}</span>
                  </label>
                  <div class="small text-muted">
                    {{ 'Manager:HotelProfile:ChooseImageFile' | abpLocalization }}
                  </div>
                </div>

                <div>
                  <input
                    #hotelImageInput
                    type="file"
                    accept="image/jpeg,image/png,image/webp,image/gif"
                    multiple
                    class="d-none"
                    (change)="onImageFilesPicked($event)"
                  />
                  <button
                    type="button"
                    class="btn btn-sm btn-outline-primary fw-semibold"
                    [disabled]="isImageBusy"
                    (click)="hotelImageInput.click()"
                  >
                    <i class="fa-solid me-1" [ngClass]="isImageBusy ? 'fa-spinner fa-spin' : 'fa-cloud-arrow-up'"></i>
                    {{ 'Manager:HotelProfile:AddImage' | abpLocalization }}
                  </button>
                </div>
              </div>

              <div *ngIf="imageError" class="alert alert-danger py-2 px-3 small mt-2 mb-0">
                <i class="fa-solid fa-triangle-exclamation me-1"></i> {{ imageError }}
              </div>

              <div *ngIf="isLoadingImages" class="text-center py-3 text-muted small">
                <i class="fa-solid fa-spinner fa-spin me-1"></i> {{ 'Common:Loading' | abpLocalization }}
              </div>

              <!-- Inline Edit Panel for existing image -->
              <div *ngIf="editingImage" class="inline-edit-box mt-2">
                <div class="d-flex justify-content-between align-items-center mb-2">
                  <span class="fw-semibold small text-primary">
                    <i class="fa-solid fa-pen me-1"></i> {{ 'Manager:HotelProfile:EditImage' | abpLocalization }}
                  </span>
                  <button type="button" class="btn-close btn-sm" (click)="cancelEditImage()" [disabled]="isImageBusy"></button>
                </div>

                <div class="row g-2 align-items-center">
                  <div class="col-md-5">
                    <input
                      type="text"
                      class="form-control form-control-sm"
                      [(ngModel)]="editCaption"
                      [ngModelOptions]="{ standalone: true }"
                      maxlength="500"
                      [placeholder]="'Manager:HotelProfile:ImageCaptionPlaceholder' | abpLocalization"
                    />
                  </div>
                  <div class="col-md-4">
                    <input
                      #replaceFileInput
                      type="file"
                      accept="image/jpeg,image/png,image/webp,image/gif"
                      class="d-none"
                      (change)="onReplaceFilePicked($event)"
                    />
                    <button
                      type="button"
                      class="btn btn-sm btn-light border w-100 text-truncate"
                      (click)="replaceFileInput.click()"
                      [disabled]="isImageBusy"
                    >
                      <i class="fa-solid fa-camera me-1"></i>
                      {{ editReplaceFile ? editReplaceFile.name : ('Manager:HotelProfile:ReplaceImageFile' | abpLocalization) }}
                    </button>
                  </div>
                  <div class="col-md-3 d-flex justify-content-end gap-1">
                    <button
                      type="button"
                      class="btn btn-sm btn-primary"
                      (click)="saveEditImage()"
                      [disabled]="isImageBusy"
                    >
                      <i *ngIf="isImageBusy" class="fa-solid fa-spinner fa-spin me-1"></i>
                      {{ 'Common:Save' | abpLocalization }}
                    </button>
                  </div>
                </div>
              </div>

              <!-- Existing Images Grid (Edit mode) -->
              <ng-container *ngIf="hotel && !isLoadingImages">
                <div *ngIf="existingImages.length === 0" class="tenant-images-empty mt-2">
                  <i class="fa-regular fa-image me-1"></i>
                  {{ 'Manager:HotelProfile:NoImagesYet' | abpLocalization }}
                </div>

                <div *ngIf="existingImages.length > 0" class="tenant-images-grid mt-2">
                  <div
                    *ngFor="let img of existingImages"
                    class="tenant-image-item"
                    [class.is-primary]="img.isPrimary"
                  >
                    <div class="thumb-box">
                      <img [src]="img.url" [alt]="img.caption || hotel.name" loading="lazy" />
                      <span *ngIf="img.isPrimary" class="primary-pill">
                        <i class="fa-solid fa-star me-1"></i>{{ 'Manager:HotelProfile:PrimaryBadge' | abpLocalization }}
                      </span>
                    </div>
                    <div class="thumb-footer">
                      <span class="thumb-caption" [title]="img.caption || ''">{{ img.caption || '—' }}</span>
                      <div class="thumb-actions">
                        <button
                          *ngIf="!img.isPrimary"
                          type="button"
                          class="btn btn-xs btn-outline-warning"
                          [title]="'Manager:HotelProfile:SetPrimary' | abpLocalization"
                          [disabled]="isImageBusy"
                          (click)="setExistingPrimary(img)"
                        >
                          <i class="fa-regular fa-star"></i>
                        </button>
                        <button
                          type="button"
                          class="btn btn-xs btn-outline-primary"
                          [title]="'Manager:HotelProfile:EditImage' | abpLocalization"
                          [disabled]="isImageBusy"
                          (click)="startEditImage(img)"
                        >
                          <i class="fa-solid fa-pen"></i>
                        </button>
                        <button
                          type="button"
                          class="btn btn-xs btn-outline-danger"
                          [title]="'Manager:HotelProfile:DeleteImage' | abpLocalization"
                          [disabled]="isImageBusy"
                          (click)="deleteExistingImage(img)"
                        >
                          <i class="fa-solid fa-trash"></i>
                        </button>
                      </div>
                    </div>
                  </div>
                </div>
              </ng-container>

              <!-- Pending Images Grid (Create mode) -->
              <ng-container *ngIf="!hotel">
                <div *ngIf="pendingImages.length === 0" class="tenant-images-empty mt-2">
                  <i class="fa-regular fa-image me-1"></i>
                  {{ 'Manager:HotelProfile:NoImagesYet' | abpLocalization }}
                </div>

                <div *ngIf="pendingImages.length > 0" class="tenant-images-grid mt-2">
                  <div
                    *ngFor="let item of pendingImages; let idx = index"
                    class="tenant-image-item"
                    [class.is-primary]="item.isPrimary"
                  >
                    <div class="thumb-box">
                      <img [src]="item.previewUrl" [alt]="item.file.name" />
                      <span *ngIf="item.isPrimary" class="primary-pill">
                        <i class="fa-solid fa-star me-1"></i>{{ 'Manager:HotelProfile:PrimaryBadge' | abpLocalization }}
                      </span>
                    </div>
                    <div class="thumb-footer flex-column align-items-stretch gap-1">
                      <input
                        type="text"
                        class="form-control form-control-sm caption-mini-input"
                        [(ngModel)]="item.caption"
                        [ngModelOptions]="{ standalone: true }"
                        [placeholder]="'Manager:HotelProfile:ImageCaption' | abpLocalization"
                      />
                      <div class="d-flex justify-content-end gap-1">
                        <button
                          *ngIf="!item.isPrimary"
                          type="button"
                          class="btn btn-xs btn-outline-warning"
                          [title]="'Manager:HotelProfile:SetPrimary' | abpLocalization"
                          (click)="setPendingPrimary(idx)"
                        >
                          <i class="fa-regular fa-star"></i>
                        </button>
                        <button
                          type="button"
                          class="btn btn-xs btn-outline-danger"
                          [title]="'Manager:HotelProfile:DeleteImage' | abpLocalization"
                          (click)="removePendingImage(idx)"
                        >
                          <i class="fa-solid fa-trash"></i>
                        </button>
                      </div>
                    </div>
                  </div>
                </div>
              </ng-container>
            </div>
          </div>
        </div>
      </form>
    </bh-modal>
  `,
  styles: [`
    .tenant-images-section {
      border: 1px solid #e2e8f0;
      border-radius: 10px;
      padding: 14px;
      background: #f8fafc;
    }
    .tenant-images-header {
      display: flex;
      justify-content: space-between;
      align-items: center;
      flex-wrap: wrap;
      gap: 8px;
    }
    .img-count-badge {
      display: inline-flex;
      align-items: center;
      justify-content: center;
      min-width: 20px;
      height: 20px;
      padding: 0 6px;
      border-radius: 999px;
      background: #e0f2fe;
      color: #0369a1;
      font-size: 0.72rem;
      font-weight: 700;
      margin-left: 4px;
    }
    .tenant-images-empty {
      border: 1px dashed #cbd5e1;
      border-radius: 8px;
      padding: 16px;
      text-align: center;
      font-size: 0.82rem;
      color: #64748b;
      background: #ffffff;
    }
    .inline-edit-box {
      background: #ffffff;
      border: 1px solid #bfdbfe;
      border-radius: 8px;
      padding: 10px 12px;
    }
    .tenant-images-grid {
      display: grid;
      grid-template-columns: repeat(auto-fill, minmax(150px, 1fr));
      gap: 10px;
    }
    .tenant-image-item {
      border: 1px solid #e2e8f0;
      border-radius: 8px;
      overflow: hidden;
      background: #ffffff;
      display: flex;
      flex-direction: column;
    }
    .tenant-image-item.is-primary {
      border-color: #f59e0b;
      box-shadow: 0 0 0 2px rgba(245, 158, 11, 0.16);
    }
    .thumb-box {
      position: relative;
      aspect-ratio: 16 / 10;
      background: #0f172a;
      overflow: hidden;
    }
    .thumb-box img {
      width: 100%;
      height: 100%;
      object-fit: cover;
      display: block;
    }
    .primary-pill {
      position: absolute;
      top: 6px;
      left: 6px;
      background: linear-gradient(135deg, #f59e0b, #d97706);
      color: #ffffff;
      font-size: 0.65rem;
      font-weight: 700;
      padding: 2px 7px;
      border-radius: 999px;
    }
    .thumb-footer {
      padding: 6px 8px;
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 4px;
    }
    .thumb-caption {
      font-size: 0.75rem;
      color: #475569;
      white-space: nowrap;
      overflow: hidden;
      text-overflow: ellipsis;
      min-width: 0;
    }
    .thumb-actions {
      display: flex;
      align-items: center;
      gap: 3px;
      flex-shrink: 0;
    }
    .btn-xs {
      padding: 2px 6px;
      font-size: 0.7rem;
      line-height: 1.3;
    }
    .caption-mini-input {
      font-size: 0.75rem;
      padding: 2px 6px;
      height: 26px;
    }
  `],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class HotelModalComponent implements OnChanges, OnDestroy {
  private fb = inject(FormBuilder);
  private localization = inject(LocalizationService);
  private hotelService = inject(HotelService);
  private cdr = inject(ChangeDetectorRef);

  @Input() isOpen = false;
  @Input() hotel: HotelDto | null = null;
  @Input() provinceOptions: SelectOption[] = [];
  @Input() managerOptions: SelectOption[] = [];
  @Input() errorMessage: string | null = null;
  @Input() isSubmitting = false;

  @Output() save = new EventEmitter<HotelModalSavePayload>();
  @Output() cancel = new EventEmitter<void>();

  readonly HotelStatus = HotelStatus;
  nameExistsError: string | null = null;

  // Image management state
  existingImages: HotelImageDto[] = [];
  pendingImages: PendingHotelImage[] = [];
  isLoadingImages = false;
  isImageBusy = false;
  imageError: string | null = null;
  editingImage: HotelImageDto | null = null;
  editCaption = '';
  editReplaceFile: File | null = null;

  get starRatingOptions(): SelectOption[] {
    const starsText = this.localization.instant('TenantHotels:Stars');
    return [
      { value: 5, label: `5 ${starsText}`, icon: 'fa-solid fa-star text-warning' },
      { value: 4, label: `4 ${starsText}`, icon: 'fa-solid fa-star text-warning' },
      { value: 3, label: `3 ${starsText}`, icon: 'fa-solid fa-star text-warning' },
      { value: 2, label: `2 ${starsText}`, icon: 'fa-solid fa-star text-warning' },
      { value: 1, label: `1 ${starsText}`, icon: 'fa-solid fa-star text-warning' },
    ];
  }

  get statusOptions(): SelectOption[] {
    return [
      {
        value: HotelStatus.Operating,
        label: this.localization.instant('TenantHotels:StatusOperating'),
        icon: 'fa-solid fa-circle-check text-success',
      },
      {
        value: HotelStatus.ScheduledSuspended,
        label: this.localization.instant('TenantHotels:StatusScheduledSuspended'),
        icon: 'fa-solid fa-calendar-xmark text-warning',
      },
      {
        value: HotelStatus.EmergencySuspended,
        label: this.localization.instant('TenantHotels:StatusEmergencySuspended'),
        icon: 'fa-solid fa-triangle-exclamation text-danger',
      },
      {
        value: HotelStatus.Maintenance,
        label: this.localization.instant('TenantHotels:StatusMaintenance'),
        icon: 'fa-solid fa-wrench text-info',
      },
      {
        value: HotelStatus.Closed,
        label: this.localization.instant('TenantHotels:StatusClosed'),
        icon: 'fa-solid fa-ban text-secondary',
      },
    ];
  }

  form: FormGroup = this.fb.group({
    name: ['', [Validators.required, Validators.maxLength(256)]],
    code: ['', [Validators.required, Validators.pattern('^[A-Z0-9\\-_]{3,20}$')]],
    address: ['', [Validators.required, Validators.maxLength(512)]],
    city: ['', [Validators.required]],
    phone: ['', [Validators.required]],
    email: ['', [Validators.required, Validators.email]],
    starRating: [5, [Validators.required, Validators.min(1), Validators.max(5)]],
    roomCount: [50, [Validators.required, Validators.min(1)]],
    status: [HotelStatus.Operating, [Validators.required]],
    standardCheckInTime: ['14:00', [Validators.required]],
    standardCheckOutTime: ['12:00', [Validators.required]],
    bookingCutoffDays: [14, [Validators.required, Validators.min(1)]],
    managerUserId: [''],
  });

  get modalConfig(): BhModalConfig {
    return {
      titleKey: this.hotel ? 'TenantHotels:EditModalTitle' : 'TenantHotels:CreateModalTitle',
      confirmTextKey: this.hotel ? 'Common:Save' : 'TenantHotels:CreateHotel',
      cancelTextKey: 'Common:Cancel',
      confirmVariant: 'primary',
      size: 'lg',
      iconClass: 'fa-solid fa-hotel',
    };
  }

  ngOnDestroy(): void {
    this.clearPendingImages();
  }

  ngOnChanges(changes: SimpleChanges): void {
    if (changes['isOpen'] && this.isOpen) {
      this.nameExistsError = null;
      this.imageError = null;
      this.editingImage = null;
      this.editReplaceFile = null;
      if (this.form.get('name')?.hasError('nameExists')) {
        const errors = { ...this.form.get('name')?.errors };
        delete errors['nameExists'];
        this.form.get('name')?.setErrors(Object.keys(errors).length ? errors : null);
      }

      if (this.hotel) {
        this.loadExistingImages(this.hotel.id);
      } else {
        this.existingImages = [];
        this.clearPendingImages();
      }
    }

    if (changes['isOpen'] && !this.isOpen) {
      this.editingImage = null;
      this.editReplaceFile = null;
      this.imageError = null;
      this.clearPendingImages();
    }

    if (changes['errorMessage'] && this.errorMessage) {
      if (this.errorMessage.includes(this.form.get('name')?.value?.trim())) {
        this.nameExistsError = this.errorMessage;
        this.form.get('name')?.setErrors({ ...(this.form.get('name')?.errors || {}), nameExists: true });
      }
    }

    if (changes['hotel'] && this.hotel) {
      this.nameExistsError = null;
      let selectedManagerId = this.hotel.managerUserId || '';
      if (!selectedManagerId && this.hotel.managerName) {
        const found = this.managerOptions.find(o =>
          (o.label && o.label.includes(this.hotel!.managerName!)) ||
          o.value === this.hotel!.managerName
        );
        if (found && found.value) {
          selectedManagerId = found.value as string;
        }
      }

      this.form.patchValue({
        name: this.hotel.name,
        code: this.hotel.code,
        address: this.hotel.address,
        city: this.hotel.city,
        phone: this.hotel.phone,
        email: this.hotel.email,
        starRating: this.hotel.starRating,
        roomCount: this.hotel.roomCount,
        status: this.hotel.status,
        standardCheckInTime: this.hotel.standardCheckInTime?.slice(0, 5) || '14:00',
        standardCheckOutTime: this.hotel.standardCheckOutTime?.slice(0, 5) || '12:00',
        bookingCutoffDays: this.hotel.bookingCutoffDays || 14,
        managerUserId: selectedManagerId,
      });

      if (this.isOpen) {
        this.loadExistingImages(this.hotel.id);
      }
    } else if (changes['isOpen'] && this.isOpen && !this.hotel) {
      this.nameExistsError = null;
      this.form.reset({
        name: '',
        code: '',
        address: '',
        city: '',
        phone: '',
        email: '',
        starRating: 5,
        roomCount: 50,
        status: HotelStatus.Operating,
        standardCheckInTime: '14:00',
        standardCheckOutTime: '12:00',
        bookingCutoffDays: 14,
        managerUserId: '',
      });
    }
  }

  // ==================== IMAGE MANAGEMENT ====================

  private loadExistingImages(hotelId: string): void {
    this.isLoadingImages = true;
    this.imageError = null;
    this.cdr.markForCheck();

    this.hotelService.getImages(hotelId).subscribe({
      next: imgs => {
        this.existingImages = imgs || [];
        this.isLoadingImages = false;
        this.cdr.markForCheck();
      },
      error: () => {
        this.existingImages = [];
        this.isLoadingImages = false;
        this.cdr.markForCheck();
      },
    });
  }

  onImageFilesPicked(event: Event): void {
    const input = event.target as HTMLInputElement;
    const files = Array.from(input.files || []);
    input.value = '';
    if (files.length === 0) return;

    this.imageError = null;
    const validFiles: File[] = [];
    for (const file of files) {
      if (!ALLOWED_MIME_TYPES.includes(file.type)) {
        this.imageError = 'Chỉ hỗ trợ định dạng ảnh JPG, PNG, WEBP hoặc GIF.';
        continue;
      }
      if (file.size > MAX_IMAGE_SIZE_BYTES) {
        this.imageError = 'Dung lượng mỗi ảnh tối đa là 10MB.';
        continue;
      }
      validFiles.push(file);
    }

    if (validFiles.length === 0) {
      this.cdr.markForCheck();
      return;
    }

    if (this.hotel) {
      this.uploadFilesSequentially(this.hotel.id, validFiles, 0);
    } else {
      for (const file of validFiles) {
        this.pendingImages.push({
          file,
          previewUrl: URL.createObjectURL(file),
          caption: '',
          isPrimary: this.pendingImages.length === 0,
        });
      }
      this.cdr.markForCheck();
    }
  }

  private uploadFilesSequentially(hotelId: string, files: File[], index: number): void {
    if (index >= files.length) {
      this.isImageBusy = false;
      this.loadExistingImages(hotelId);
      return;
    }

    this.isImageBusy = true;
    this.cdr.markForCheck();
    const isPrimary = this.existingImages.length === 0 && index === 0;

    this.hotelService.uploadImage(hotelId, files[index], undefined, isPrimary).subscribe({
      next: uploaded => {
        this.existingImages = [...this.existingImages, uploaded];
        this.uploadFilesSequentially(hotelId, files, index + 1);
      },
      error: err => {
        this.isImageBusy = false;
        this.imageError = err.error?.error?.message || 'Không thể tải ảnh lên Cloudinary.';
        this.cdr.markForCheck();
      },
    });
  }

  setExistingPrimary(img: HotelImageDto): void {
    if (!this.hotel || this.isImageBusy) return;
    this.isImageBusy = true;
    this.imageError = null;
    this.cdr.markForCheck();

    this.hotelService
      .updateImage(this.hotel.id, img.id, {
        caption: img.caption || undefined,
        isPrimary: true,
        sortOrder: img.sortOrder,
      })
      .subscribe({
        next: () => {
          this.isImageBusy = false;
          this.loadExistingImages(this.hotel!.id);
        },
        error: err => {
          this.isImageBusy = false;
          this.imageError = err.error?.error?.message || 'Không thể đặt ảnh đại diện.';
          this.cdr.markForCheck();
        },
      });
  }

  startEditImage(img: HotelImageDto): void {
    this.editingImage = img;
    this.editCaption = img.caption || '';
    this.editReplaceFile = null;
    this.imageError = null;
    this.cdr.markForCheck();
  }

  cancelEditImage(): void {
    this.editingImage = null;
    this.editReplaceFile = null;
    this.cdr.markForCheck();
  }

  onReplaceFilePicked(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = '';
    if (!file) return;

    if (!ALLOWED_MIME_TYPES.includes(file.type)) {
      this.imageError = 'Chỉ hỗ trợ định dạng ảnh JPG, PNG, WEBP hoặc GIF.';
      this.cdr.markForCheck();
      return;
    }
    if (file.size > MAX_IMAGE_SIZE_BYTES) {
      this.imageError = 'Dung lượng ảnh tối đa là 10MB.';
      this.cdr.markForCheck();
      return;
    }

    this.imageError = null;
    this.editReplaceFile = file;
    this.cdr.markForCheck();
  }

  saveEditImage(): void {
    if (!this.hotel || !this.editingImage || this.isImageBusy) return;
    this.isImageBusy = true;
    this.imageError = null;
    this.cdr.markForCheck();

    const hotelId = this.hotel.id;
    const target = this.editingImage;

    const req$ = this.editReplaceFile
      ? this.hotelService.replaceImage(hotelId, target.id, this.editReplaceFile, this.editCaption, target.isPrimary)
      : this.hotelService.updateImage(hotelId, target.id, {
          caption: this.editCaption,
          isPrimary: target.isPrimary,
          sortOrder: target.sortOrder,
        });

    req$.subscribe({
      next: () => {
        this.isImageBusy = false;
        this.editingImage = null;
        this.editReplaceFile = null;
        this.loadExistingImages(hotelId);
      },
      error: err => {
        this.isImageBusy = false;
        this.imageError = err.error?.error?.message || 'Không thể cập nhật ảnh.';
        this.cdr.markForCheck();
      },
    });
  }

  deleteExistingImage(img: HotelImageDto): void {
    if (!this.hotel || this.isImageBusy) return;
    this.isImageBusy = true;
    this.imageError = null;
    this.cdr.markForCheck();

    const hotelId = this.hotel.id;
    this.hotelService.deleteImage(hotelId, img.id).subscribe({
      next: () => {
        if (this.editingImage?.id === img.id) {
          this.editingImage = null;
          this.editReplaceFile = null;
        }
        this.isImageBusy = false;
        this.loadExistingImages(hotelId);
      },
      error: err => {
        this.isImageBusy = false;
        this.imageError = err.error?.error?.message || 'Không thể xóa ảnh.';
        this.cdr.markForCheck();
      },
    });
  }

  setPendingPrimary(index: number): void {
    this.pendingImages = this.pendingImages.map((item, i) => ({
      ...item,
      isPrimary: i === index,
    }));
    this.cdr.markForCheck();
  }

  removePendingImage(index: number): void {
    const removed = this.pendingImages[index];
    if (removed) {
      URL.revokeObjectURL(removed.previewUrl);
    }
    this.pendingImages = this.pendingImages.filter((_, i) => i !== index);
    if (this.pendingImages.length > 0 && !this.pendingImages.some(i => i.isPrimary)) {
      this.pendingImages[0].isPrimary = true;
    }
    this.cdr.markForCheck();
  }

  private clearPendingImages(): void {
    for (const item of this.pendingImages) {
      URL.revokeObjectURL(item.previewUrl);
    }
    this.pendingImages = [];
  }

  // ==================== FORM HANDLERS ====================

  onNameInput(): void {
    if (this.nameExistsError) {
      this.nameExistsError = null;
      if (this.form.get('name')?.hasError('nameExists')) {
        const errors = { ...this.form.get('name')?.errors };
        delete errors['nameExists'];
        this.form.get('name')?.setErrors(Object.keys(errors).length ? errors : null);
      }
      this.cdr.markForCheck();
    }
  }

  onNameBlur(): void {
    const raw = this.form.get('name')?.value;
    const name = raw ? raw.trim() : '';
    if (!name) return;

    if (this.hotel && this.hotel.name && this.hotel.name.trim().toLowerCase() === name.toLowerCase()) {
      this.nameExistsError = null;
      this.cdr.markForCheck();
      return;
    }

    this.hotelService.checkNameExists(name, this.hotel?.id).subscribe({
      next: (exists) => {
        if (exists) {
          const msg = this.localization.instant('TenantHotels:ErrNameAlreadyExists', name) ||
            `Tên khách sạn '${name}' đã tồn tại trong chuỗi. Vui lòng chọn tên khác.`;
          this.nameExistsError = msg;
          this.form.get('name')?.setErrors({ ...(this.form.get('name')?.errors || {}), nameExists: true });
        } else {
          this.nameExistsError = null;
          if (this.form.get('name')?.hasError('nameExists')) {
            const errors = { ...this.form.get('name')?.errors };
            delete errors['nameExists'];
            this.form.get('name')?.setErrors(Object.keys(errors).length ? errors : null);
          }
        }
        this.cdr.markForCheck();
      },
      error: () => {}
    });
  }

  onCodeInput(event: Event): void {
    const input = event.target as HTMLInputElement;
    if (!input) return;
    const start = input.selectionStart;
    const end = input.selectionEnd;
    const upper = input.value.toUpperCase();
    if (input.value !== upper) {
      input.value = upper;
      this.form.get('code')?.setValue(upper, { emitEvent: false });
      this.form.get('code')?.updateValueAndValidity();
      if (start !== null && end !== null) {
        input.setSelectionRange(start, end);
      }
    }
  }

  onSubmit(): void {
    if (this.nameExistsError) {
      this.form.get('name')?.markAsTouched();
      return;
    }
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    const val = this.form.value;
    const selectedOption = this.managerOptions.find(o => o.value === val.managerUserId);
    const resolvedManagerName = selectedOption && selectedOption.value
      ? (selectedOption.label.split(' (')[0] || selectedOption.label).trim()
      : '';

    this.save.emit({
      name: val.name.trim(),
      code: val.code.trim().toUpperCase(),
      address: val.address.trim(),
      city: val.city?.trim() || '',
      phone: val.phone.trim(),
      email: val.email.trim(),
      starRating: Number(val.starRating),
      roomCount: Number(val.roomCount),
      status: Number(val.status),
      standardCheckInTime: val.standardCheckInTime ? `${val.standardCheckInTime}:00` : undefined,
      standardCheckOutTime: val.standardCheckOutTime ? `${val.standardCheckOutTime}:00` : undefined,
      bookingCutoffDays: Number(val.bookingCutoffDays) || 14,
      managerUserId: val.managerUserId || null,
      managerName: resolvedManagerName,
      pendingImages: !this.hotel && this.pendingImages.length > 0 ? [...this.pendingImages] : undefined,
    });
  }

  onCancel(): void {
    this.cancel.emit();
  }
}
