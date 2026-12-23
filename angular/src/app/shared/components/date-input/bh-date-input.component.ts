import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  EventEmitter,
  HostListener,
  Input,
  Output,
  computed,
  forwardRef,
  inject,
  signal,
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { ControlValueAccessor, NG_VALUE_ACCESSOR } from '@angular/forms';
import { toSignal } from '@angular/core/rxjs-interop';
import { SessionStateService } from '@abp/ng.core';
import { formatLocalizedDateValue, isEnglishLanguage } from '../../pipes/bh-date.pipe';

interface CalendarDayCell {
  iso: string;
  day: number;
  inCurrentMonth: boolean;
  isToday: boolean;
  isSelected: boolean;
  isDisabled: boolean;
}

@Component({
  selector: 'bh-date-input',
  standalone: true,
  imports: [CommonModule],
  providers: [
    {
      provide: NG_VALUE_ACCESSOR,
      useExisting: forwardRef(() => BhDateInputComponent),
      multi: true,
    },
  ],
  template: `
    <div class="bh-date-root">
      <div
        class="bh-date-input-wrap"
        [class.is-open]="isOpen()"
        [class.is-disabled]="disabled || isControlDisabled()"
        [class.is-sm]="size === 'sm'"
        tabindex="0"
        role="combobox"
        [attr.aria-expanded]="isOpen()"
        (click)="togglePopover()"
        (keydown.enter)="togglePopover(); $event.preventDefault()"
        (keydown.space)="togglePopover(); $event.preventDefault()"
      >
        <span class="bh-date-display" [class.is-placeholder]="!internalValue()">
          {{ displayText }}
        </span>

        <div class="bh-date-suffix">
          @if (internalValue() && clearable && !disabled && !isControlDisabled()) {
            <button
              type="button"
              class="bh-date-clear-btn"
              [attr.aria-label]="clearLabel()"
              (click)="clearValue($event)"
            >
              <i class="fa-solid fa-xmark" aria-hidden="true"></i>
            </button>
          }
          <i class="fa-regular fa-calendar bh-date-icon" aria-hidden="true"></i>
        </div>
      </div>

      @if (isOpen()) {
        <div
          class="bh-date-popover"
          [class.align-right]="alignRight()"
          [class.drop-up]="dropUp()"
          (click)="$event.stopPropagation()"
        >
          <!-- Header -->
          <div class="bh-cal-header">
            <button
              type="button"
              class="bh-cal-nav-btn"
              (click)="prevPeriod()"
              [attr.aria-label]="isEn() ? 'Previous' : 'Trước'"
            >
              <i class="fa-solid fa-chevron-left"></i>
            </button>

            <button
              type="button"
              class="bh-cal-title-btn"
              (click)="toggleMonthYearPicker()"
            >
              <span>{{ headerTitle() }}</span>
              <i
                class="fa-solid ms-1"
                [class.fa-caret-down]="!showMonthPicker()"
                [class.fa-caret-up]="showMonthPicker()"
              ></i>
            </button>

            <button
              type="button"
              class="bh-cal-nav-btn"
              (click)="nextPeriod()"
              [attr.aria-label]="isEn() ? 'Next' : 'Sau'"
            >
              <i class="fa-solid fa-chevron-right"></i>
            </button>
          </div>

          @if (showMonthPicker()) {
            <!-- Month Quick Picker -->
            <div class="bh-cal-year-row">
              @for (yr of quickYears(); track yr) {
                <button
                  type="button"
                  class="bh-cal-year-chip"
                  [class.is-active]="yr === viewYear()"
                  (click)="viewYear.set(yr)"
                >
                  {{ yr }}
                </button>
              }
            </div>
            <div class="bh-cal-months-grid">
              @for (m of monthLabels(); track $index) {
                <button
                  type="button"
                  class="bh-cal-month-cell"
                  [class.is-active]="$index === viewMonth()"
                  [disabled]="isMonthOutOfRange(viewYear(), $index)"
                  (click)="selectMonth($index)"
                >
                  {{ m }}
                </button>
              }
            </div>
          } @else {
            <!-- Weekdays -->
            <div class="bh-cal-weekdays">
              @for (wd of weekdayLabels(); track wd) {
                <span class="bh-cal-weekday">{{ wd }}</span>
              }
            </div>

            <!-- Days Grid -->
            <div class="bh-cal-days-grid">
              @for (cell of calendarDays(); track cell.iso) {
                <button
                  type="button"
                  class="bh-cal-day"
                  [class.is-outside]="!cell.inCurrentMonth"
                  [class.is-today]="cell.isToday"
                  [class.is-selected]="cell.isSelected"
                  [disabled]="cell.isDisabled"
                  (click)="selectDay(cell)"
                >
                  {{ cell.day }}
                </button>
              }
            </div>
          }

          <!-- Footer -->
          <div class="bh-cal-footer">
            @if (clearable) {
              <button
                type="button"
                class="bh-cal-footer-btn is-muted"
                [disabled]="!internalValue()"
                (click)="clearValue($event)"
              >
                {{ clearLabel() }}
              </button>
            } @else {
              <span></span>
            }

            <button
              type="button"
              class="bh-cal-footer-btn is-primary"
              [disabled]="isTodayDisabled()"
              (click)="selectToday()"
            >
              {{ todayLabel() }}
            </button>
          </div>
        </div>
      }
    </div>
  `,
  styles: [
    `
      :host {
        display: block;
        width: 100%;
      }

      .bh-date-root {
        position: relative;
        width: 100%;
      }

      .bh-date-input-wrap {
        position: relative;
        height: 38px;
        min-width: 140px;
        border: 1px solid #cbd5e1;
        border-radius: 9px;
        background: #ffffff;
        padding: 0 11px;
        display: flex;
        align-items: center;
        justify-content: space-between;
        gap: 8px;
        cursor: pointer;
        user-select: none;
        transition: border-color 0.15s ease, box-shadow 0.15s ease, background-color 0.15s ease;
      }

      .bh-date-input-wrap.is-sm {
        height: 32px;
        padding: 0 9px;
        border-radius: 7px;
      }

      .bh-date-input-wrap:hover:not(.is-disabled) {
        border-color: #64748b;
      }

      .bh-date-input-wrap.is-open:not(.is-disabled),
      .bh-date-input-wrap:focus-visible:not(.is-disabled) {
        outline: none;
        border-color: #0f172a;
        box-shadow: 0 0 0 3px rgba(15, 23, 42, 0.08);
      }

      .bh-date-input-wrap.is-disabled {
        background: #f1f5f9;
        opacity: 0.7;
        cursor: not-allowed;
      }

      .bh-date-display {
        font-size: 0.88rem;
        font-weight: 500;
        color: #0f172a;
        white-space: nowrap;
        overflow: hidden;
        text-overflow: ellipsis;
      }

      .bh-date-input-wrap.is-sm .bh-date-display {
        font-size: 0.82rem;
      }

      .bh-date-display.is-placeholder {
        color: #94a3b8;
        font-weight: 400;
      }

      .bh-date-suffix {
        display: inline-flex;
        align-items: center;
        gap: 6px;
        flex-shrink: 0;
      }

      .bh-date-clear-btn {
        border: none;
        background: #f1f5f9;
        color: #64748b;
        width: 18px;
        height: 18px;
        border-radius: 50%;
        display: inline-flex;
        align-items: center;
        justify-content: center;
        font-size: 0.7rem;
        padding: 0;
        cursor: pointer;
        transition: background-color 0.15s ease, color 0.15s ease;
      }

      .bh-date-clear-btn:hover {
        background: #e2e8f0;
        color: #0f172a;
      }

      .bh-date-icon {
        color: #475569;
        font-size: 0.88rem;
        pointer-events: none;
      }

      .bh-date-popover {
        position: absolute;
        top: calc(100% + 6px);
        left: 0;
        z-index: 1080;
        width: 284px;
        background: #ffffff;
        border: 1px solid #e2e8f0;
        border-radius: 12px;
        box-shadow: 0 14px 36px rgba(15, 23, 42, 0.14), 0 2px 8px rgba(15, 23, 42, 0.06);
        padding: 12px;
        animation: bhDateFadeIn 0.14s ease-out;
      }

      .bh-date-popover.align-right {
        left: auto;
        right: 0;
      }

      .bh-date-popover.drop-up {
        top: auto;
        bottom: calc(100% + 6px);
      }

      @keyframes bhDateFadeIn {
        from {
          opacity: 0;
          transform: translateY(-4px);
        }
        to {
          opacity: 1;
          transform: translateY(0);
        }
      }

      .bh-cal-header {
        display: flex;
        align-items: center;
        justify-content: space-between;
        margin-bottom: 10px;
      }

      .bh-cal-nav-btn {
        width: 30px;
        height: 30px;
        border: 1px solid #e2e8f0;
        border-radius: 8px;
        background: #ffffff;
        color: #334155;
        display: inline-flex;
        align-items: center;
        justify-content: center;
        font-size: 0.75rem;
        cursor: pointer;
        transition: all 0.15s ease;
      }

      .bh-cal-nav-btn:hover {
        background: #f8fafc;
        border-color: #94a3b8;
        color: #0f172a;
      }

      .bh-cal-title-btn {
        border: none;
        background: transparent;
        font-size: 0.9rem;
        font-weight: 700;
        color: #0f172a;
        padding: 4px 10px;
        border-radius: 8px;
        cursor: pointer;
        transition: background-color 0.15s ease;
      }

      .bh-cal-title-btn:hover {
        background: #f1f5f9;
      }

      .bh-cal-weekdays {
        display: grid;
        grid-template-columns: repeat(7, 1fr);
        margin-bottom: 4px;
      }

      .bh-cal-weekday {
        text-align: center;
        font-size: 0.72rem;
        font-weight: 700;
        color: #64748b;
        padding: 4px 0;
      }

      .bh-cal-days-grid {
        display: grid;
        grid-template-columns: repeat(7, 1fr);
        gap: 2px;
      }

      .bh-cal-day {
        height: 34px;
        border: 1px solid transparent;
        border-radius: 8px;
        background: transparent;
        color: #0f172a;
        font-size: 0.83rem;
        font-weight: 500;
        cursor: pointer;
        display: inline-flex;
        align-items: center;
        justify-content: center;
        transition: all 0.12s ease;
      }

      .bh-cal-day:hover:not(:disabled):not(.is-selected) {
        background: #f1f5f9;
      }

      .bh-cal-day.is-outside {
        color: #cbd5e1;
      }

      .bh-cal-day.is-today:not(.is-selected) {
        border-color: #0f172a;
        font-weight: 700;
      }

      .bh-cal-day.is-selected {
        background: #0f172a;
        color: #ffffff;
        font-weight: 700;
      }

      .bh-cal-day:disabled {
        color: #cbd5e1;
        cursor: not-allowed;
        text-decoration: line-through;
      }

      .bh-cal-year-row {
        display: grid;
        grid-template-columns: repeat(4, 1fr);
        gap: 4px;
        max-height: 112px;
        overflow-y: auto;
        padding: 4px 2px 8px;
        margin-bottom: 6px;
        border-bottom: 1px solid #e2e8f0;
      }

      .bh-cal-year-chip {
        height: 28px;
        border: 1px solid #e2e8f0;
        border-radius: 6px;
        background: #ffffff;
        color: #334155;
        font-size: 0.76rem;
        font-weight: 600;
        cursor: pointer;

        &:hover {
          background: #f1f5f9;
          color: #0f172a;
        }

        &.is-active {
          background: #0f172a;
          border-color: #0f172a;
          color: #ffffff;
        }
      }

      .bh-cal-month-cell:disabled {
        opacity: 0.35;
        cursor: not-allowed;
        pointer-events: none;
      }

      .bh-cal-months-grid {
        display: grid;
        grid-template-columns: repeat(3, 1fr);
        gap: 6px;
        padding: 6px 0;
      }

      .bh-cal-month-cell {
        height: 36px;
        border: 1px solid #e2e8f0;
        border-radius: 8px;
        background: #ffffff;
        color: #334155;
        font-size: 0.8rem;
        font-weight: 600;
        cursor: pointer;
        transition: all 0.12s ease;
      }

      .bh-cal-month-cell:hover {
        background: #f8fafc;
        border-color: #94a3b8;
      }

      .bh-cal-month-cell.is-active {
        background: #0f172a;
        border-color: #0f172a;
        color: #ffffff;
      }

      .bh-cal-footer {
        display: flex;
        justify-content: space-between;
        align-items: center;
        margin-top: 10px;
        padding-top: 8px;
        border-top: 1px solid #f1f5f9;
      }

      .bh-cal-footer-btn {
        border: none;
        background: transparent;
        font-size: 0.8rem;
        font-weight: 600;
        padding: 4px 8px;
        border-radius: 6px;
        cursor: pointer;
        transition: background-color 0.15s ease;
      }

      .bh-cal-footer-btn.is-muted {
        color: #64748b;
      }

      .bh-cal-footer-btn.is-muted:hover:not(:disabled) {
        background: #f1f5f9;
        color: #0f172a;
      }

      .bh-cal-footer-btn.is-primary {
        color: #0f172a;
        background: #f1f5f9;
      }

      .bh-cal-footer-btn.is-primary:hover:not(:disabled) {
        background: #e2e8f0;
      }

      .bh-cal-footer-btn:disabled {
        opacity: 0.4;
        cursor: not-allowed;
      }
    `,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BhDateInputComponent implements ControlValueAccessor {
  private static activeInstance: BhDateInputComponent | null = null;

  private readonly elementRef = inject(ElementRef<HTMLElement>);
  private readonly sessionState = inject(SessionStateService);
  private readonly currentLang = toSignal(this.sessionState.getLanguage$(), { initialValue: 'vi' });

  private readonly minSig = signal<string | null>(null);
  private readonly maxSig = signal<string | null>(null);

  @Input() set min(val: string | null | undefined) {
    this.minSig.set(val ? String(val).split('T')[0] : null);
  }
  get min(): string | null {
    return this.minSig();
  }

  @Input() set max(val: string | null | undefined) {
    this.maxSig.set(val ? String(val).split('T')[0] : null);
  }
  get max(): string | null {
    return this.maxSig();
  }

  @Input() disabled = false;
  @Input() clearable = true;
  @Input() size: 'md' | 'sm' = 'md';
  @Input() placeholder?: string | null;

  @Output() valueChange = new EventEmitter<string>();

  readonly internalValue = signal<string>('');
  readonly isControlDisabled = signal<boolean>(false);
  readonly isOpen = signal<boolean>(false);
  readonly alignRight = signal<boolean>(false);
  readonly dropUp = signal<boolean>(false);
  readonly showMonthPicker = signal<boolean>(false);

  private readonly now = new Date();
  readonly viewYear = signal<number>(this.now.getFullYear());
  readonly viewMonth = signal<number>(this.now.getMonth()); // 0..11

  private onChange: (val: string) => void = () => {};
  onTouched: () => void = () => {};

  readonly isEn = computed(() => isEnglishLanguage(this.currentLang()));

  readonly clearLabel = computed(() => (this.isEn() ? 'Clear' : 'Xóa'));
  readonly todayLabel = computed(() => (this.isEn() ? 'Today' : 'Hôm nay'));

  readonly weekdayLabels = computed(() =>
    this.isEn()
      ? ['Mo', 'Tu', 'We', 'Th', 'Fr', 'Sa', 'Su']
      : ['T2', 'T3', 'T4', 'T5', 'T6', 'T7', 'CN']
  );

  readonly monthLabels = computed(() =>
    this.isEn()
      ? ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec']
      : ['Th 1', 'Th 2', 'Th 3', 'Th 4', 'Th 5', 'Th 6', 'Th 7', 'Th 8', 'Th 9', 'Th 10', 'Th 11', 'Th 12']
  );

  readonly headerTitle = computed(() => {
    const year = this.viewYear();
    const month = this.viewMonth();
    if (this.showMonthPicker()) {
      return `${year}`;
    }
    if (this.isEn()) {
      const fullMonths = [
        'January', 'February', 'March', 'April', 'May', 'June',
        'July', 'August', 'September', 'October', 'November', 'December',
      ];
      return `${fullMonths[month]} ${year}`;
    }
    return `Tháng ${month + 1}, ${year}`;
  });

  readonly calendarDays = computed<CalendarDayCell[]>(() => {
    const year = this.viewYear();
    const month = this.viewMonth();
    const selectedIso = this.internalValue();
    const todayIso = this.toIsoDate(new Date());

    const firstDay = new Date(year, month, 1);
    // Monday-first offset: Sun(0) -> 6, Mon(1) -> 0, ..., Sat(6) -> 5
    const startOffset = (firstDay.getDay() + 6) % 7;
    const gridStart = new Date(year, month, 1 - startOffset);

    const cells: CalendarDayCell[] = [];
    for (let i = 0; i < 42; i++) {
      const dt = new Date(gridStart.getFullYear(), gridStart.getMonth(), gridStart.getDate() + i);
      const iso = this.toIsoDate(dt);
      cells.push({
        iso,
        day: dt.getDate(),
        inCurrentMonth: dt.getMonth() === month,
        isToday: iso === todayIso,
        isSelected: !!selectedIso && iso === selectedIso,
        isDisabled: this.isDateOutOfRange(iso),
      });
    }
    return cells;
  });

  get displayText(): string {
    const val = this.internalValue();
    if (!val) {
      if (this.placeholder) return this.placeholder;
      return this.isEn() ? 'MM/DD/YYYY' : 'DD/MM/YYYY';
    }
    return formatLocalizedDateValue(val, this.currentLang(), 'date');
  }

  writeValue(value: string | null | undefined): void {
    const clean = value ? String(value).split('T')[0] : '';
    this.internalValue.set(clean);
    if (clean) {
      const parsed = this.parseIsoDate(clean);
      if (parsed) {
        this.viewYear.set(parsed.getFullYear());
        this.viewMonth.set(parsed.getMonth());
      }
    }
  }

  registerOnChange(fn: (val: string) => void): void {
    this.onChange = fn;
  }

  registerOnTouched(fn: () => void): void {
    this.onTouched = fn;
  }

  setDisabledState(isDisabled: boolean): void {
    this.isControlDisabled.set(isDisabled);
  }

  togglePopover(): void {
    if (this.disabled || this.isControlDisabled()) return;

    const nextState = !this.isOpen();
    if (nextState) {
      if (BhDateInputComponent.activeInstance && BhDateInputComponent.activeInstance !== this) {
        BhDateInputComponent.activeInstance.closePopover();
      }
      BhDateInputComponent.activeInstance = this;
      this.syncViewToCurrentValue();
      this.showMonthPicker.set(false);
      this.computePlacement();
    } else {
      if (BhDateInputComponent.activeInstance === this) {
        BhDateInputComponent.activeInstance = null;
      }
      this.onTouched();
    }
    this.isOpen.set(nextState);
  }

  closePopover(): void {
    if (!this.isOpen()) return;
    if (BhDateInputComponent.activeInstance === this) {
      BhDateInputComponent.activeInstance = null;
    }
    this.isOpen.set(false);
    this.showMonthPicker.set(false);
    this.onTouched();
  }

  toggleMonthYearPicker(): void {
    this.showMonthPicker.update(v => !v);
  }

  prevPeriod(): void {
    if (this.showMonthPicker()) {
      this.viewYear.update(y => y - 1);
      return;
    }
    const m = this.viewMonth();
    if (m === 0) {
      this.viewMonth.set(11);
      this.viewYear.update(y => y - 1);
    } else {
      this.viewMonth.set(m - 1);
    }
  }

  nextPeriod(): void {
    if (this.showMonthPicker()) {
      this.viewYear.update(y => y + 1);
      return;
    }
    const m = this.viewMonth();
    if (m === 11) {
      this.viewMonth.set(0);
      this.viewYear.update(y => y + 1);
    } else {
      this.viewMonth.set(m + 1);
    }
  }

  selectMonth(monthIndex: number): void {
    this.viewMonth.set(monthIndex);
    this.showMonthPicker.set(false);
  }

  selectDay(cell: CalendarDayCell): void {
    if (cell.isDisabled) return;
    this.emitValue(cell.iso);
    this.closePopover();
  }

  selectToday(): void {
    const todayIso = this.toIsoDate(new Date());
    if (this.isDateOutOfRange(todayIso)) return;
    this.emitValue(todayIso);
    this.closePopover();
  }

  clearValue(event: Event): void {
    event.stopPropagation();
    if (this.disabled || this.isControlDisabled()) return;
    this.emitValue('');
    this.closePopover();
  }

  isTodayDisabled(): boolean {
    return this.isDateOutOfRange(this.toIsoDate(new Date()));
  }

  @HostListener('document:click', ['$event'])
  onDocumentClick(event: MouseEvent): void {
    if (!this.isOpen()) return;
    const target = event.target as Node | null;
    if (target && !this.elementRef.nativeElement.contains(target)) {
      this.closePopover();
    }
  }

  @HostListener('document:keydown.escape')
  onEscape(): void {
    this.closePopover();
  }

  private emitValue(val: string): void {
    this.internalValue.set(val);
    this.onChange(val);
    this.valueChange.emit(val);
  }

  private syncViewToCurrentValue(): void {
    const val = this.internalValue();
    let dt = (val ? this.parseIsoDate(val) : null) ?? new Date();
    const minClean = this.minSig();
    const maxClean = this.maxSig();
    const minDt = minClean ? this.parseIsoDate(minClean) : null;
    const maxDt = maxClean ? this.parseIsoDate(maxClean) : null;
    if (maxDt && dt > maxDt) dt = maxDt;
    if (minDt && dt < minDt) dt = minDt;
    this.viewYear.set(dt.getFullYear());
    this.viewMonth.set(dt.getMonth());
  }

  private computePlacement(): void {
    const rect = this.elementRef.nativeElement.getBoundingClientRect();
    const viewportWidth = typeof window !== 'undefined' ? window.innerWidth : 1200;
    const viewportHeight = typeof window !== 'undefined' ? window.innerHeight : 800;
    this.alignRight.set(rect.left + 296 > viewportWidth && rect.right >= 296);

    const spaceBelow = viewportHeight - rect.bottom;
    const spaceAbove = rect.top;
    this.dropUp.set(spaceBelow < 330 && spaceAbove > spaceBelow);
  }

  private isDateOutOfRange(iso: string): boolean {
    const minClean = this.minSig();
    const maxClean = this.maxSig();
    if (minClean && iso < minClean) return true;
    if (maxClean && iso > maxClean) return true;
    return false;
  }

  isMonthOutOfRange(year: number, monthIndex: number): boolean {
    const firstDay = `${year}-${String(monthIndex + 1).padStart(2, '0')}-01`;
    const lastDayDate = new Date(year, monthIndex + 1, 0);
    const lastDay = this.toIsoDate(lastDayDate);
    const minClean = this.minSig();
    const maxClean = this.maxSig();
    if (minClean && lastDay < minClean) return true;
    if (maxClean && firstDay > maxClean) return true;
    return false;
  }

  quickYears(): number[] {
    const nowYear = new Date().getFullYear();
    const minClean = this.minSig();
    const maxClean = this.maxSig();
    const minY = minClean ? Number(minClean.slice(0, 4)) : nowYear - 10;
    const maxY = maxClean ? Number(maxClean.slice(0, 4)) : nowYear + 5;
    const years: number[] = [];
    for (let y = maxY; y >= minY; y--) {
      years.push(y);
    }
    return years;
  }

  private toIsoDate(dt: Date): string {
    const y = dt.getFullYear();
    const m = String(dt.getMonth() + 1).padStart(2, '0');
    const d = String(dt.getDate()).padStart(2, '0');
    return `${y}-${m}-${d}`;
  }

  private parseIsoDate(iso: string): Date | null {
    const parts = iso.split('-').map(Number);
    if (parts.length !== 3 || parts.some(n => Number.isNaN(n))) return null;
    return new Date(parts[0], parts[1] - 1, parts[2]);
  }
}
