import {
  ChangeDetectionStrategy,
  Component,
  EventEmitter,
  Input,
  OnChanges,
  Output,
  SimpleChanges,
  computed,
  inject,
  signal,
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { toSignal } from '@angular/core/rxjs-interop';
import { LocalizationPipe, LocalizationService, SessionStateService } from '@abp/ng.core';
import { BhLoadingSpinnerComponent } from '../../../../shared/components/loading-spinner/bh-loading-spinner.component';
import { BhDateInputComponent } from '../../../../shared/components/date-input/bh-date-input.component';
import { BhToastrService } from '../../../../shared/components/toastr/bh-toastr.service';
import {
  ExtendStayRatePlanOptionDto,
  FrontdeskReservationDetailDto,
  FrontdeskService,
  PreviewExtendStayResultDto,
} from '../../../services/frontdesk/frontdesk.service';

@Component({
  selector: 'bh-frontdesk-extend-stay-modal',
  standalone: true,
  imports: [CommonModule, FormsModule, LocalizationPipe, BhLoadingSpinnerComponent, BhDateInputComponent],
  templateUrl: './frontdesk-extend-stay-modal.component.html',
  styleUrls: ['./frontdesk-extend-stay-modal.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FrontdeskExtendStayModalComponent implements OnChanges {
  private readonly frontdeskService = inject(FrontdeskService);
  private readonly toastr = inject(BhToastrService);
  private readonly localization = inject(LocalizationService);
  private readonly sessionState = inject(SessionStateService);

  private readonly currentLang = toSignal(this.sessionState.getLanguage$(), { initialValue: 'vi' });

  @Input() isOpen = false;
  @Input() hotelId: string | null = null;
  @Input() bookingId: string | null = null;
  @Input() bookingCode = '';
  @Input() guestFullName = '';
  @Input() currentCheckOutDate = '';

  @Output() closed = new EventEmitter<void>();
  @Output() extended = new EventEmitter<FrontdeskReservationDetailDto>();
  @Output() openConflictBooking = new EventEmitter<string>();

  readonly quickNightOptions = [1, 2, 3, 7];

  readonly newCheckOutDate = signal<string>('');
  readonly selectedRatePlanId = signal<string | null>(null);
  readonly useStandardBaseRate = signal<boolean>(false);
  readonly guestAgreed = signal<boolean>(false);
  readonly notes = signal<string>('');

  readonly isPreviewLoading = signal<boolean>(false);
  readonly isSubmitting = signal<boolean>(false);
  readonly previewError = signal<string | null>(null);
  readonly preview = signal<PreviewExtendStayResultDto | null>(null);

  readonly minNewCheckOutDate = computed<string>(() => this.addDaysIso(this.currentCheckOutDate, 1));
  readonly maxNewCheckOutDate = computed<string>(() => this.addDaysIso(this.currentCheckOutDate, 30));

  readonly canSubmit = computed<boolean>(() => {
    const p = this.preview();
    return !!p && p.canConfirm && this.guestAgreed() && !this.isSubmitting() && !this.isPreviewLoading();
  });

  ngOnChanges(changes: SimpleChanges): void {
    if ((changes['isOpen'] || changes['bookingId']) && this.isOpen && this.bookingId && this.hotelId) {
      this.initializeAndPreview();
    }
  }

  private initializeAndPreview(): void {
    const defaultTarget = this.addDaysIso(this.currentCheckOutDate, 1);
    this.newCheckOutDate.set(defaultTarget);
    this.selectedRatePlanId.set(null);
    this.useStandardBaseRate.set(false);
    this.guestAgreed.set(false);
    this.notes.set('');
    this.previewError.set(null);
    this.preview.set(null);
    this.runPreview();
  }

  selectQuickNights(nights: number): void {
    const target = this.addDaysIso(this.currentCheckOutDate, nights);
    this.newCheckOutDate.set(target);
    this.guestAgreed.set(false);
    this.runPreview();
  }

  onDateInputChange(value: string): void {
    this.newCheckOutDate.set(value);
    this.guestAgreed.set(false);
    if (value && this.isValidDateOrder(this.currentCheckOutDate, value)) {
      this.runPreview();
    } else {
      this.preview.set(null);
      this.previewError.set(this.localization.instant('BookingHotel:ExtendStayInvalidDateRange'));
    }
  }

  selectAlternativeRatePlan(option: ExtendStayRatePlanOptionDto): void {
    if (option.isStandardBaseRate) {
      this.selectedRatePlanId.set(null);
      this.useStandardBaseRate.set(true);
    } else {
      this.selectedRatePlanId.set(option.ratePlanId ?? null);
      this.useStandardBaseRate.set(false);
    }
    this.guestAgreed.set(false);
    this.runPreview();
  }

  isAlternativeOptionSelected(option: ExtendStayRatePlanOptionDto): boolean {
    if (option.isStandardBaseRate) {
      return this.useStandardBaseRate();
    }
    return !!option.ratePlanId && this.selectedRatePlanId() === option.ratePlanId;
  }

  runPreview(): void {
    if (!this.bookingId || !this.hotelId || !this.newCheckOutDate()) return;

    this.isPreviewLoading.set(true);
    this.previewError.set(null);

    this.frontdeskService
      .previewExtendStay(this.bookingId, {
        hotelId: this.hotelId,
        newCheckOutDate: this.newCheckOutDate(),
        selectedRatePlanId: this.selectedRatePlanId(),
        useStandardBaseRate: this.useStandardBaseRate(),
      })
      .subscribe({
        next: res => {
          this.preview.set(res);
          this.isPreviewLoading.set(false);
        },
        error: err => {
          this.preview.set(null);
          this.isPreviewLoading.set(false);
          this.previewError.set(
            err?.error?.error?.message || this.localization.instant('Frontdesk:LoadError')
          );
        },
      });
  }

  confirmExtension(): void {
    const p = this.preview();
    if (!p || !this.bookingId || !this.hotelId || !this.canSubmit()) return;

    this.isSubmitting.set(true);
    this.frontdeskService
      .extendStay(this.bookingId, {
        hotelId: this.hotelId,
        expectedCurrentCheckOutDate: this.extractDateOnly(p.currentCheckOutDate),
        newCheckOutDate: this.extractDateOnly(p.newCheckOutDate),
        selectedRatePlanId: this.selectedRatePlanId(),
        useStandardBaseRate: this.useStandardBaseRate(),
        expectedAdditionalAmount: p.additionalAmount,
        guestAgreedToNewCharges: this.guestAgreed(),
        notes: this.notes().trim() || null,
      })
      .subscribe({
        next: updated => {
          this.isSubmitting.set(false);
          this.toastr.success(
            this.localization.instant(
              'Frontdesk:ExtendStaySuccess',
              updated.bookingCode,
              this.formatDateDisplay(updated.checkOutDate)
            )
          );
          this.extended.emit(updated);
          this.closed.emit();
        },
        error: err => {
          this.isSubmitting.set(false);
          const msg = err?.error?.error?.message || this.localization.instant('Frontdesk:LoadError');
          this.toastr.error(msg, this.localization.instant('Toastr:Error'));
          // Re-run preview so Receptionist immediately sees updated conflicts/prices
          this.guestAgreed.set(false);
          this.runPreview();
        },
      });
  }

  onOpenConflict(conflictBookingId: string): void {
    this.openConflictBooking.emit(conflictBookingId);
  }

  close(): void {
    if (this.isSubmitting()) return;
    this.closed.emit();
  }

  getActiveQuickNight(): number | null {
    const cur = this.extractDateOnly(this.currentCheckOutDate);
    const target = this.extractDateOnly(this.newCheckOutDate());
    if (!cur || !target) return null;
    const diff = Math.round((Date.parse(target) - Date.parse(cur)) / 86400000);
    return this.quickNightOptions.includes(diff) ? diff : null;
  }

  openDatePicker(inputEl: HTMLInputElement): void {
    const pickerInput = inputEl as HTMLInputElement & { showPicker?: () => void };
    if (typeof pickerInput.showPicker === 'function') {
      try {
        pickerInput.showPicker();
        return;
      } catch {
        // Fallback to focus/click below
      }
    }
    inputEl.focus();
    inputEl.click();
  }

  formatDateDisplay(iso: string | null | undefined): string {
    if (!iso) return '—';
    const d = this.extractDateOnly(iso);
    const parts = d.split('-');
    if (parts.length !== 3) return iso;
    const isEnglish = (this.currentLang() || '').toLowerCase().startsWith('en');
    // EN: MM/DD/YYYY, VI (default): DD/MM/YYYY
    return isEnglish
      ? `${parts[1]}/${parts[2]}/${parts[0]}`
      : `${parts[2]}/${parts[1]}/${parts[0]}`;
  }

  private extractDateOnly(iso: string | null | undefined): string {
    if (!iso) return '';
    return iso.split('T')[0];
  }

  private addDaysIso(baseIso: string, days: number): string {
    const datePart = this.extractDateOnly(baseIso);
    if (!datePart) return '';
    const [y, m, d] = datePart.split('-').map(Number);
    const dt = new Date(Date.UTC(y, (m || 1) - 1, (d || 1) + days));
    return `${dt.getUTCFullYear()}-${String(dt.getUTCMonth() + 1).padStart(2, '0')}-${String(dt.getUTCDate()).padStart(2, '0')}`;
  }

  private isValidDateOrder(startIso: string, endIso: string): boolean {
    const s = this.extractDateOnly(startIso);
    const e = this.extractDateOnly(endIso);
    if (!s || !e) return false;
    return e > s;
  }
}
