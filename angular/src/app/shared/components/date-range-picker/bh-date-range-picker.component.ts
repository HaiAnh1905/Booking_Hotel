import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  EventEmitter,
  HostListener,
  Input,
  OnChanges,
  OnDestroy,
  OnInit,
  Output,
  SimpleChanges,
  computed,
  inject,
  signal,
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { LocalizationPipe, LocalizationService } from '@abp/ng.core';
import { Subject, takeUntil } from 'rxjs';

interface CalendarDayCell {
  dateStr: string;
  dayNumber: number;
  isCurrentMonth: boolean;
  isToday: boolean;
  isDisabled: boolean;
}

export interface DateRangeChangeEvent {
  startDate: string;
  endDate: string;
}

@Component({
  selector: 'bh-date-range-picker',
  standalone: true,
  imports: [CommonModule, LocalizationPipe],
  templateUrl: './bh-date-range-picker.component.html',
  styleUrls: ['./bh-date-range-picker.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BhDateRangePickerComponent implements OnInit, OnChanges, OnDestroy {
  private readonly elementRef = inject(ElementRef<HTMLElement>);
  private readonly localization = inject(LocalizationService);
  private readonly destroy$ = new Subject<void>();

  @Input() startDate: string | null = '';
  @Input() endDate: string | null = '';
  @Input() startLabelKey = 'Manager:Room:StartDate';
  @Input() endLabelKey = 'Manager:Room:ExpectedEndDate';
  @Input() startRequired = true;
  @Input() endRequired = true;
  @Input() allowSameDay = true;
  @Input() disablePast = true;
  @Input() minDate: string | null = null;
  @Input() showQuickPresets = true;
  @Input() rangePresetsMode: 'duration' | 'period' = 'duration';
  @Input() compact = false;
  @Input() showDurationPill = true;
  @Input() disabled = false;

  @Output() startDateChange = new EventEmitter<string>();
  @Output() endDateChange = new EventEmitter<string>();
  @Output() rangeChange = new EventEmitter<DateRangeChangeEvent>();

  readonly today = this.stripTime(new Date());
  readonly todayStr = this.formatIso(this.today);

  readonly startSignal = signal<string>('');
  readonly endSignal = signal<string>('');
  readonly isOpen = signal<boolean>(false);
  readonly isDropUp = signal<boolean>(false);
  readonly popoverTop = signal<number>(0);
  readonly popoverLeft = signal<number>(0);
  readonly selectingStage = signal<'start' | 'end'>('start');
  readonly hoveredDateStr = signal<string | null>(null);
  readonly currentLang = signal<string>(this.localization.currentLang || 'vi');
  readonly viewMonth = signal<{ year: number; monthIndex: number }>({
    year: this.today.getFullYear(),
    monthIndex: this.today.getMonth(),
  });

  readonly effectiveMinDateStr = computed<string | null>(() => {
    if (this.minDate) return this.minDate;
    return this.disablePast ? this.todayStr : null;
  });

  readonly weekdayHeaders = computed<string[]>(() => {
    const isEn = this.currentLang().toLowerCase().startsWith('en');
    return isEn ? ['Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat', 'Sun'] : ['T2', 'T3', 'T4', 'T5', 'T6', 'T7', 'CN'];
  });

  readonly monthLabel = computed<string>(() => {
    const { year, monthIndex } = this.viewMonth();
    const isEn = this.currentLang().toLowerCase().startsWith('en');
    const locale = isEn ? 'en-US' : 'vi-VN';
    const d = new Date(year, monthIndex, 1);
    const label = new Intl.DateTimeFormat(locale, { month: 'long', year: 'numeric' }).format(d);
    return label.charAt(0).toUpperCase() + label.slice(1);
  });

  readonly canGoPrevMonth = computed<boolean>(() => {
    const minStr = this.effectiveMinDateStr();
    if (!minStr) return true;
    const min = this.parseIso(minStr);
    if (!min) return true;
    const { year, monthIndex } = this.viewMonth();
    return year > min.getFullYear() || (year === min.getFullYear() && monthIndex > min.getMonth());
  });

  readonly calendarWeeks = computed<CalendarDayCell[][]>(() => {
    const { year, monthIndex } = this.viewMonth();
    const minStr = this.effectiveMinDateStr();
    const stage = this.selectingStage();
    const curStart = this.startSignal();

    const firstDay = new Date(year, monthIndex, 1);
    const jsDay = firstDay.getDay(); // 0=Sun..6=Sat
    const mondayOffset = (jsDay + 6) % 7;
    const gridStart = new Date(year, monthIndex, 1 - mondayOffset);

    const weeks: CalendarDayCell[][] = [];
    for (let w = 0; w < 6; w++) {
      const row: CalendarDayCell[] = [];
      for (let d = 0; d < 7; d++) {
        const cellDate = new Date(gridStart.getFullYear(), gridStart.getMonth(), gridStart.getDate() + w * 7 + d);
        const dateStr = this.formatIso(cellDate);
        const isCurrentMonth = cellDate.getMonth() === monthIndex && cellDate.getFullYear() === year;
        let isDisabled = false;
        if (minStr && dateStr < minStr) {
          isDisabled = true;
        }
        if (stage === 'end' && curStart) {
          if (this.allowSameDay ? dateStr < curStart : dateStr <= curStart) {
            isDisabled = true;
          }
        }
        row.push({
          dateStr,
          dayNumber: cellDate.getDate(),
          isCurrentMonth,
          isToday: dateStr === this.todayStr,
          isDisabled,
        });
      }
      weeks.push(row);
    }
    return weeks;
  });

  readonly durationDays = computed<number | null>(() => {
    const s = this.parseIso(this.startSignal());
    const e = this.parseIso(this.endSignal());
    if (!s || !e || e < s) return null;
    const diff = Math.round((e.getTime() - s.getTime()) / 86400000);
    return diff === 0 ? 1 : diff;
  });

  readonly quickPresets = [1, 2, 3, 7, 14];
  readonly periodPresets: { id: 'last30' | 'thisMonth' | 'thisQuarter' | 'thisYear' | 'lastYear'; labelKey: string }[] = [
    { id: 'thisMonth', labelKey: 'DateRangePicker:PeriodThisMonth' },
    { id: 'last30', labelKey: 'DateRangePicker:PeriodLast30Days' },
    { id: 'thisQuarter', labelKey: 'DateRangePicker:PeriodThisQuarter' },
    { id: 'thisYear', labelKey: 'DateRangePicker:PeriodThisYear' },
    { id: 'lastYear', labelKey: 'DateRangePicker:PeriodLastYear' },
  ];

  readonly canGoPrevYear = computed<boolean>(() => {
    const minStr = this.effectiveMinDateStr();
    if (!minStr) return true;
    const min = this.parseIso(minStr);
    if (!min) return true;
    const { year } = this.viewMonth();
    return year > min.getFullYear();
  });

  ngOnInit(): void {
    this.localization.languageChange$.pipe(takeUntil(this.destroy$)).subscribe(lang => {
      this.currentLang.set(lang || 'vi');
    });
  }

  ngOnChanges(changes: SimpleChanges): void {
    if (changes['startDate']) {
      this.startSignal.set(this.normalizeInputDate(this.startDate));
    }
    if (changes['endDate']) {
      this.endSignal.set(this.normalizeInputDate(this.endDate));
    }
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
    this.removeGlobalListeners();
  }

  openFor(stage: 'start' | 'end', event?: Event): void {
    if (this.disabled) return;
    event?.stopPropagation();

    if (this.isOpen() && this.selectingStage() === stage) {
      this.close();
      return;
    }

    this.selectingStage.set(stage);
    this.hoveredDateStr.set(null);

    const anchorStr = stage === 'end' ? this.endSignal() || this.startSignal() : this.startSignal();
    const anchor = this.parseIso(anchorStr) ?? this.today;
    this.viewMonth.set({ year: anchor.getFullYear(), monthIndex: anchor.getMonth() });

    this.calculatePlacement();
    this.isOpen.set(true);
    this.addGlobalListeners();
  }

  close(): void {
    if (!this.isOpen()) return;
    this.isOpen.set(false);
    this.hoveredDateStr.set(null);
    this.removeGlobalListeners();
  }

  prevYear(): void {
    if (!this.canGoPrevYear()) return;
    const { year, monthIndex } = this.viewMonth();
    this.viewMonth.set({ year: year - 1, monthIndex });
  }

  nextYear(): void {
    const { year, monthIndex } = this.viewMonth();
    this.viewMonth.set({ year: year + 1, monthIndex });
  }

  prevMonth(): void {
    if (!this.canGoPrevMonth()) return;
    const { year, monthIndex } = this.viewMonth();
    const d = new Date(year, monthIndex - 1, 1);
    this.viewMonth.set({ year: d.getFullYear(), monthIndex: d.getMonth() });
  }

  nextMonth(): void {
    const { year, monthIndex } = this.viewMonth();
    const d = new Date(year, monthIndex + 1, 1);
    this.viewMonth.set({ year: d.getFullYear(), monthIndex: d.getMonth() });
  }

  onDayClick(cell: CalendarDayCell): void {
    if (cell.isDisabled) return;

    if (this.selectingStage() === 'start') {
      const newStart = cell.dateStr;
      let newEnd = this.endSignal();

      if (newEnd && (this.allowSameDay ? newEnd < newStart : newEnd <= newStart)) {
        const startObj = this.parseIso(newStart)!;
        newEnd = this.formatIso(this.addDays(startObj, this.allowSameDay ? 1 : 1));
      } else if (!newEnd && this.endRequired) {
        const startObj = this.parseIso(newStart)!;
        newEnd = this.formatIso(this.addDays(startObj, 1));
      }

      this.emitChange(newStart, newEnd);
      this.selectingStage.set('end');
      this.hoveredDateStr.set(null);
    } else {
      const curStart = this.startSignal();
      if (!curStart) {
        this.emitChange(cell.dateStr, cell.dateStr);
        this.selectingStage.set('end');
        return;
      }
      if (this.allowSameDay ? cell.dateStr < curStart : cell.dateStr <= curStart) {
        return;
      }
      this.emitChange(curStart, cell.dateStr);
      this.close();
    }
  }

  onDayHover(cell: CalendarDayCell): void {
    if (this.selectingStage() === 'end' && !cell.isDisabled) {
      this.hoveredDateStr.set(cell.dateStr);
    }
  }

  applyQuickPreset(days: number): void {
    const baseStr = this.startSignal() || this.todayStr;
    const baseDate = this.parseIso(baseStr) ?? this.today;
    const minStr = this.effectiveMinDateStr();
    const safeStart = minStr && baseStr < minStr ? this.parseIso(minStr)! : baseDate;
    const newStart = this.formatIso(safeStart);
    const newEnd = this.formatIso(this.addDays(safeStart, days));
    this.emitChange(newStart, newEnd);
    this.close();
  }

  applyPeriodPreset(preset: 'last30' | 'thisMonth' | 'thisQuarter' | 'thisYear' | 'lastYear'): void {
    const y = this.today.getFullYear();
    const m = this.today.getMonth();
    let start: Date;
    let end: Date;

    switch (preset) {
      case 'last30':
        start = this.addDays(this.today, -29);
        end = this.today;
        break;
      case 'thisMonth':
        start = new Date(y, m, 1);
        end = new Date(y, m + 1, 0);
        break;
      case 'thisQuarter': {
        const qStartMonth = Math.floor(m / 3) * 3;
        start = new Date(y, qStartMonth, 1);
        end = new Date(y, qStartMonth + 3, 0);
        break;
      }
      case 'thisYear':
        start = new Date(y, 0, 1);
        end = new Date(y, 11, 31);
        break;
      case 'lastYear':
        start = new Date(y - 1, 0, 1);
        end = new Date(y - 1, 11, 31);
        break;
    }

    this.emitChange(this.formatIso(start), this.formatIso(end));
    this.close();
  }

  clearEndDate(event: Event): void {
    event.stopPropagation();
    if (this.endRequired || this.disabled) return;
    this.emitChange(this.startSignal(), '');
  }

  isRangeStart(dateStr: string): boolean {
    return !!this.startSignal() && dateStr === this.startSignal();
  }

  isRangeEnd(dateStr: string): boolean {
    const end = this.getPreviewEndStr();
    return !!end && dateStr === end;
  }

  isInSelectedRange(dateStr: string): boolean {
    const start = this.startSignal();
    const end = this.getPreviewEndStr();
    if (!start || !end || end <= start) return false;
    return dateStr > start && dateStr < end;
  }

  formatDisplay(iso: string): string {
    if (!iso) return '';
    const parts = iso.split('-');
    return parts.length === 3 ? `${parts[2]}/${parts[1]}/${parts[0]}` : iso;
  }

  private getPreviewEndStr(): string {
    if (this.selectingStage() === 'end') {
      const hovered = this.hoveredDateStr();
      const start = this.startSignal();
      if (hovered && start && hovered >= start) {
        return hovered;
      }
    }
    return this.endSignal();
  }

  private emitChange(startDate: string, endDate: string): void {
    this.startSignal.set(startDate);
    this.endSignal.set(endDate);
    this.startDateChange.emit(startDate);
    this.endDateChange.emit(endDate);
    this.rangeChange.emit({ startDate, endDate });
  }

  private calculatePlacement(): void {
    const rect = this.elementRef.nativeElement.getBoundingClientRect();
    const popoverHeight = 365;
    const popoverWidth = Math.min(350, Math.max(300, rect.width));
    const spaceBelow = window.innerHeight - rect.bottom;
    const spaceAbove = rect.top;
    const dropUp = spaceBelow < popoverHeight && spaceAbove > spaceBelow;
    this.isDropUp.set(dropUp);

    const rawTop = dropUp ? Math.max(12, rect.top - popoverHeight - 6) : Math.min(window.innerHeight - popoverHeight - 12, rect.bottom + 6);
    const rawLeft = Math.max(12, Math.min(rect.left, window.innerWidth - popoverWidth - 12));
    this.popoverTop.set(Math.round(rawTop));
    this.popoverLeft.set(Math.round(rawLeft));
  }

  private addGlobalListeners(): void {
    document.addEventListener('pointerdown', this.onGlobalPointerDown, true);
  }

  private removeGlobalListeners(): void {
    document.removeEventListener('pointerdown', this.onGlobalPointerDown, true);
  }

  private onGlobalPointerDown = (event: Event): void => {
    if (this.isOpen() && event.target && !this.elementRef.nativeElement.contains(event.target as Node)) {
      this.close();
    }
  };

  @HostListener('keydown.escape')
  onEscape(): void {
    this.close();
  }

  private normalizeInputDate(val: string | null | undefined): string {
    if (!val) return '';
    return val.length >= 10 ? val.substring(0, 10) : val;
  }

  private stripTime(d: Date): Date {
    return new Date(d.getFullYear(), d.getMonth(), d.getDate());
  }

  private addDays(d: Date, days: number): Date {
    return new Date(d.getFullYear(), d.getMonth(), d.getDate() + days);
  }

  private formatIso(d: Date): string {
    const y = d.getFullYear();
    const m = String(d.getMonth() + 1).padStart(2, '0');
    const day = String(d.getDate()).padStart(2, '0');
    return `${y}-${m}-${day}`;
  }

  private parseIso(iso: string): Date | null {
    if (!iso || iso.length < 10) return null;
    const [y, m, d] = iso.substring(0, 10).split('-').map(Number);
    if (!y || !m || !d) return null;
    return new Date(y, m - 1, d);
  }
}
