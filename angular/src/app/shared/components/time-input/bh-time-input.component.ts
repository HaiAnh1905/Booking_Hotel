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
import { isEnglishLanguage } from '../../pipes/bh-date.pipe';

@Component({
  selector: 'bh-time-input',
  standalone: true,
  imports: [CommonModule],
  providers: [
    {
      provide: NG_VALUE_ACCESSOR,
      useExisting: forwardRef(() => BhTimeInputComponent),
      multi: true,
    },
  ],
  template: `
    <div class="bh-time-root">
      <div
        class="bh-time-input-wrap"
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
        <span class="bh-time-display" [class.is-placeholder]="!internalValue()">
          {{ internalValue() || placeholderText() }}
        </span>

        <div class="bh-time-suffix">
          <span class="bh-time-badge">24h</span>
          <i class="fa-regular fa-clock bh-time-icon" aria-hidden="true"></i>
        </div>
      </div>

      @if (isOpen()) {
        <div
          class="bh-time-popover"
          [class.align-right]="alignRight()"
          (click)="$event.stopPropagation()"
        >
          <!-- Header -->
          <div class="bh-tp-header">
            <div class="bh-tp-preview">
              <span class="bh-tp-digit">{{ pad2(selectedHour()) }}</span>
              <span class="bh-tp-colon">:</span>
              <span class="bh-tp-digit">{{ pad2(selectedMinute()) }}</span>
            </div>
            <span class="bh-tp-subtitle">{{ isEn() ? '24-hour format' : 'Định dạng 24 giờ' }}</span>
          </div>

          <!-- Quick Presets -->
          @if (presets.length > 0) {
            <div class="bh-tp-presets">
              <span class="bh-tp-presets-label">{{ isEn() ? 'Quick pick' : 'Chọn nhanh' }}</span>
              <div class="bh-tp-preset-chips">
                @for (preset of presets; track preset) {
                  <button
                    type="button"
                    class="bh-tp-chip"
                    [class.is-active]="internalValue() === preset"
                    (click)="selectPreset(preset)"
                  >
                    {{ preset }}
                  </button>
                }
              </div>
            </div>
          }

          <!-- Dual Columns: Hours & Minutes -->
          <div class="bh-tp-columns">
            <div class="bh-tp-col">
              <div class="bh-tp-col-title">{{ isEn() ? 'Hour' : 'Giờ' }}</div>
              <div class="bh-tp-scroll" #hourList>
                @for (h of hours; track h) {
                  <button
                    type="button"
                    class="bh-tp-cell"
                    [class.is-selected]="h === selectedHour()"
                    [attr.data-hour]="h"
                    (click)="pickHour(h)"
                  >
                    {{ pad2(h) }}
                  </button>
                }
              </div>
            </div>

            <div class="bh-tp-col-divider"></div>

            <div class="bh-tp-col">
              <div class="bh-tp-col-title">{{ isEn() ? 'Minute' : 'Phút' }}</div>
              <div class="bh-tp-scroll" #minuteList>
                @for (m of minutes(); track m) {
                  <button
                    type="button"
                    class="bh-tp-cell"
                    [class.is-selected]="m === selectedMinute()"
                    [attr.data-minute]="m"
                    (click)="pickMinute(m)"
                  >
                    {{ pad2(m) }}
                  </button>
                }
              </div>
            </div>
          </div>

          <!-- Footer -->
          <div class="bh-tp-footer">
            <button type="button" class="bh-tp-done-btn" (click)="closePopover()">
              <i class="fa-solid fa-check me-1"></i>
              {{ isEn() ? 'Done' : 'Xong' }}
            </button>
          </div>
        </div>
      }
    </div>
  `,
  styles: [`
    :host {
      display: block;
      width: 100%;
    }

    .bh-time-root {
      position: relative;
      width: 100%;
    }

    .bh-time-input-wrap {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 0.5rem;
      width: 100%;
      min-height: 40px;
      padding: 0.45rem 0.75rem;
      background-color: #ffffff;
      border: 1px solid #cbd5e1;
      border-radius: 8px;
      cursor: pointer;
      user-select: none;
      transition: border-color 0.15s ease, box-shadow 0.15s ease;

      &:hover:not(.is-disabled) {
        border-color: #94a3b8;
      }

      &:focus,
      &.is-open {
        outline: none;
        border-color: #2563eb;
        box-shadow: 0 0 0 3px rgba(37, 99, 235, 0.12);
      }

      &.is-sm {
        min-height: 34px;
        padding: 0.3rem 0.65rem;
        font-size: 0.85rem;
      }

      &.is-disabled {
        background-color: #f8fafc;
        color: #94a3b8;
        cursor: not-allowed;
      }
    }

    .bh-time-display {
      font-size: 0.925rem;
      font-weight: 600;
      color: #0f172a;
      font-variant-numeric: tabular-nums;
      letter-spacing: 0.02em;

      &.is-placeholder {
        color: #94a3b8;
        font-weight: 400;
      }
    }

    .bh-time-suffix {
      display: inline-flex;
      align-items: center;
      gap: 0.45rem;
      flex-shrink: 0;
    }

    .bh-time-badge {
      font-size: 0.68rem;
      font-weight: 600;
      color: #64748b;
      background: #f1f5f9;
      padding: 0.1rem 0.4rem;
      border-radius: 4px;
      letter-spacing: 0.02em;
    }

    .bh-time-icon {
      color: #64748b;
      font-size: 0.95rem;
    }

    .bh-time-popover {
      position: absolute;
      top: calc(100% + 6px);
      left: 0;
      z-index: 1080;
      width: 268px;
      background: #ffffff;
      border: 1px solid #e2e8f0;
      border-radius: 12px;
      box-shadow: 0 12px 30px rgba(15, 23, 42, 0.14), 0 2px 6px rgba(15, 23, 42, 0.06);
      overflow: hidden;
      animation: bhTimeFadeIn 0.12s ease-out;

      &.align-right {
        left: auto;
        right: 0;
      }
    }

    @keyframes bhTimeFadeIn {
      from {
        opacity: 0;
        transform: translateY(-4px);
      }
      to {
        opacity: 1;
        transform: translateY(0);
      }
    }

    .bh-tp-header {
      display: flex;
      align-items: center;
      justify-content: space-between;
      padding: 0.7rem 0.9rem;
      background: #f8fafc;
      border-bottom: 1px solid #e2e8f0;
    }

    .bh-tp-preview {
      display: inline-flex;
      align-items: center;
      gap: 0.2rem;
      font-size: 1.15rem;
      font-weight: 700;
      color: #0f172a;
      font-variant-numeric: tabular-nums;
    }

    .bh-tp-digit {
      background: #ffffff;
      border: 1px solid #e2e8f0;
      border-radius: 6px;
      padding: 0.1rem 0.45rem;
      min-width: 36px;
      text-align: center;
    }

    .bh-tp-colon {
      color: #64748b;
      font-weight: 700;
    }

    .bh-tp-subtitle {
      font-size: 0.72rem;
      color: #64748b;
      font-weight: 500;
    }

    .bh-tp-presets {
      padding: 0.6rem 0.9rem;
      border-bottom: 1px solid #f1f5f9;
      background: #ffffff;
    }

    .bh-tp-presets-label {
      display: block;
      font-size: 0.7rem;
      font-weight: 600;
      text-transform: uppercase;
      letter-spacing: 0.04em;
      color: #64748b;
      margin-bottom: 0.4rem;
    }

    .bh-tp-preset-chips {
      display: flex;
      flex-wrap: wrap;
      gap: 0.35rem;
    }

    .bh-tp-chip {
      border: 1px solid #e2e8f0;
      background: #f8fafc;
      color: #334155;
      font-size: 0.76rem;
      font-weight: 600;
      font-variant-numeric: tabular-nums;
      padding: 0.22rem 0.55rem;
      border-radius: 6px;
      cursor: pointer;
      transition: all 0.12s ease;

      &:hover {
        border-color: #93c5fd;
        background: #eff6ff;
        color: #1d4ed8;
      }

      &.is-active {
        background: #0f172a;
        border-color: #0f172a;
        color: #ffffff;
      }
    }

    .bh-tp-columns {
      display: flex;
      height: 196px;
      background: #ffffff;
    }

    .bh-tp-col {
      flex: 1;
      display: flex;
      flex-direction: column;
      min-width: 0;
    }

    .bh-tp-col-divider {
      width: 1px;
      background: #f1f5f9;
    }

    .bh-tp-col-title {
      text-align: center;
      font-size: 0.7rem;
      font-weight: 700;
      text-transform: uppercase;
      letter-spacing: 0.05em;
      color: #64748b;
      padding: 0.45rem 0 0.35rem;
      border-bottom: 1px solid #f1f5f9;
      flex-shrink: 0;
    }

    .bh-tp-scroll {
      flex: 1;
      overflow-y: auto;
      padding: 0.35rem;
      display: flex;
      flex-direction: column;
      gap: 0.15rem;

      &::-webkit-scrollbar {
        width: 5px;
      }

      &::-webkit-scrollbar-thumb {
        background: #cbd5e1;
        border-radius: 999px;
      }
    }

    .bh-tp-cell {
      width: 100%;
      border: none;
      background: transparent;
      color: #334155;
      font-size: 0.85rem;
      font-weight: 500;
      font-variant-numeric: tabular-nums;
      padding: 0.36rem 0;
      border-radius: 6px;
      cursor: pointer;
      transition: background-color 0.12s ease, color 0.12s ease;

      &:hover {
        background: #f1f5f9;
        color: #0f172a;
      }

      &.is-selected {
        background: #0f172a;
        color: #ffffff;
        font-weight: 700;
      }
    }

    .bh-tp-footer {
      display: flex;
      justify-content: flex-end;
      padding: 0.55rem 0.75rem;
      background: #f8fafc;
      border-top: 1px solid #e2e8f0;
    }

    .bh-tp-done-btn {
      border: none;
      background: #0f172a;
      color: #ffffff;
      font-size: 0.78rem;
      font-weight: 600;
      padding: 0.35rem 0.85rem;
      border-radius: 6px;
      cursor: pointer;
      transition: opacity 0.15s ease;

      &:hover {
        opacity: 0.9;
      }
    }
  `],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BhTimeInputComponent implements ControlValueAccessor {
  private readonly elRef = inject(ElementRef<HTMLElement>);
  private readonly sessionState = inject(SessionStateService);

  @Input() size: 'md' | 'sm' = 'md';
  @Input() disabled = false;
  @Input() minuteStep = 5;
  @Input() presets: string[] = [];
  @Input() placeholder = '';

  @Output() valueChange = new EventEmitter<string>();

  private readonly currentLang = toSignal(this.sessionState.getLanguage$(), {
    initialValue: this.sessionState.getLanguage() || 'vi',
  });

  readonly isEn = computed(() => isEnglishLanguage(this.currentLang()));
  readonly isOpen = signal(false);
  readonly alignRight = signal(false);
  readonly isControlDisabled = signal(false);

  readonly internalValue = signal<string>('');
  readonly selectedHour = signal<number>(14);
  readonly selectedMinute = signal<number>(0);

  readonly hours: number[] = Array.from({ length: 24 }, (_, i) => i);

  readonly minutes = computed<number[]>(() => {
    const step = Math.max(1, Math.min(30, this.minuteStep || 5));
    const list: number[] = [];
    for (let m = 0; m < 60; m += step) {
      list.push(m);
    }
    const current = this.selectedMinute();
    if (!list.includes(current)) {
      list.push(current);
      list.sort((a, b) => a - b);
    }
    return list;
  });

  readonly placeholderText = computed(() => this.placeholder || (this.isEn() ? 'HH:mm' : 'Giờ:Phút'));

  private onChange: (val: string) => void = () => {};
  private onTouched: () => void = () => {};

  writeValue(value: string | null | undefined): void {
    const normalized = this.normalizeTimeString(value);
    this.internalValue.set(normalized);
    if (normalized) {
      const [hStr, mStr] = normalized.split(':');
      this.selectedHour.set(parseInt(hStr, 10));
      this.selectedMinute.set(parseInt(mStr, 10));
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
    if (this.disabled || this.isControlDisabled()) {
      return;
    }

    if (this.isOpen()) {
      this.closePopover();
      return;
    }

    this.computeAlignment();
    this.isOpen.set(true);
    setTimeout(() => this.scrollSelectedIntoView(), 0);
  }

  closePopover(): void {
    if (this.isOpen()) {
      this.isOpen.set(false);
      this.onTouched();
    }
  }

  pickHour(hour: number): void {
    this.selectedHour.set(hour);
    this.commitSelection(hour, this.selectedMinute());
  }

  pickMinute(minute: number): void {
    this.selectedMinute.set(minute);
    this.commitSelection(this.selectedHour(), minute);
  }

  selectPreset(preset: string): void {
    const normalized = this.normalizeTimeString(preset);
    if (!normalized) return;
    const [hStr, mStr] = normalized.split(':');
    const h = parseInt(hStr, 10);
    const m = parseInt(mStr, 10);
    this.selectedHour.set(h);
    this.selectedMinute.set(m);
    this.commitSelection(h, m);
    this.closePopover();
  }

  pad2(n: number): string {
    return n < 10 ? `0${n}` : `${n}`;
  }

  @HostListener('document:click', ['$event'])
  onDocumentClick(event: MouseEvent): void {
    if (!this.isOpen()) return;
    const target = event.target as Node | null;
    if (target && !this.elRef.nativeElement.contains(target)) {
      this.closePopover();
    }
  }

  @HostListener('document:keydown.escape')
  onEscape(): void {
    if (this.isOpen()) {
      this.closePopover();
    }
  }

  private commitSelection(hour: number, minute: number): void {
    const formatted = `${this.pad2(hour)}:${this.pad2(minute)}`;
    this.internalValue.set(formatted);
    this.onChange(formatted);
    this.valueChange.emit(formatted);
  }

  private normalizeTimeString(value: string | null | undefined): string {
    if (!value || typeof value !== 'string') {
      return '';
    }
    const match = value.trim().match(/^(\d{1,2}):(\d{2})(?::\d{2})?$/);
    if (!match) {
      return '';
    }
    const h = Math.max(0, Math.min(23, parseInt(match[1], 10)));
    const m = Math.max(0, Math.min(59, parseInt(match[2], 10)));
    return `${this.pad2(h)}:${this.pad2(m)}`;
  }

  private computeAlignment(): void {
    if (typeof window === 'undefined') return;
    const rect = this.elRef.nativeElement.getBoundingClientRect();
    this.alignRight.set(rect.left + 276 > window.innerWidth - 12);
  }

  private scrollSelectedIntoView(): void {
    const host = this.elRef.nativeElement;
    const activeHour = host.querySelector(`[data-hour="${this.selectedHour()}"]`) as HTMLElement | null;
    const activeMin = host.querySelector(`[data-minute="${this.selectedMinute()}"]`) as HTMLElement | null;
    if (typeof activeHour?.scrollIntoView === 'function') {
      activeHour.scrollIntoView({ block: 'center' });
    }
    if (typeof activeMin?.scrollIntoView === 'function') {
      activeMin.scrollIntoView({ block: 'center' });
    }
  }
}
