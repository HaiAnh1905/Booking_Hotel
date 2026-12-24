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
  ViewChild,
  computed,
  inject,
  signal,
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { LocalizationPipe, LocalizationService } from '@abp/ng.core';
import { Subject, takeUntil } from 'rxjs';
import { BhToastrService } from '../../../shared/components/toastr/bh-toastr.service';
import { UnifiedHotelSearchCriteria } from '../../models/public-hotel.models';

interface CalendarDayCell {
  dateStr: string;
  dayNumber: number;
  isCurrentMonth: boolean;
  isPast: boolean;
  isToday: boolean;
  isDisabled: boolean;
}

interface CalendarMonthView {
  year: number;
  monthIndex: number; // 0..11
  label: string;
  weeks: CalendarDayCell[][];
}

@Component({
  selector: 'bh-hotel-search-bar',
  standalone: true,
  imports: [CommonModule, FormsModule, LocalizationPipe],
  templateUrl: './bh-hotel-search-bar.component.html',
  styleUrls: ['./bh-hotel-search-bar.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BhHotelSearchBarComponent implements OnInit, OnChanges, OnDestroy {
  private readonly elementRef = inject(ElementRef<HTMLElement>);
  private readonly localization = inject(LocalizationService);
  private readonly toastr = inject(BhToastrService);
  private readonly destroy$ = new Subject<void>();

  @ViewChild('destinationInput') destinationInputRef?: ElementRef<HTMLInputElement>;

  @Input() variant: 'hero' | 'compact' = 'hero';
  @Input() criteria?: UnifiedHotelSearchCriteria;
  @Input() availableCities: string[] = [];
  @Input() requireDestination = true;

  @Output() searchSubmit = new EventEmitter<UnifiedHotelSearchCriteria>();

  readonly today = this.stripTime(new Date());
  readonly todayStr = this.formatDate(this.today);

  // Reactive state signals
  destination = signal<string>('');
  checkInDate = signal<string>(this.todayStr);
  checkOutDate = signal<string>(this.formatDate(this.addDays(this.today, 1)));
  adults = signal<number>(2);
  children = signal<number>(0);
  rooms = signal<number>(1);
  destinationInvalid = signal<boolean>(false);

  // Active popover state
  openPopover = signal<'none' | 'destination' | 'calendar' | 'guests'>('none');
  mobileExpanded = signal<boolean>(false);
  selectingStage = signal<'checkIn' | 'checkOut'>('checkIn');
  hoveredDateStr = signal<string | null>(null);
  calendarBaseMonth = signal<{ year: number; monthIndex: number }>({
    year: this.today.getFullYear(),
    monthIndex: this.today.getMonth(),
  });

  currentLang = signal<string>(this.localization.currentLang || 'vi');
  private readonly citiesSignal = signal<string[]>([]);

  filteredCities = computed(() => {
    const query = this.destination().trim().toLowerCase();
    const list = this.citiesSignal();
    if (!query) {
      return list;
    }
    return list.filter(city => city.toLowerCase().includes(query));
  });

  nights = computed(() => {
    const start = this.parseDate(this.checkInDate());
    const end = this.parseDate(this.checkOutDate());
    if (!start || !end || end <= start) return 1;
    return Math.max(1, Math.round((end.getTime() - start.getTime()) / 86400000));
  });

  dateRangeSummary = computed(() => {
    void this.currentLang();
    const start = this.parseDate(this.checkInDate()) ?? this.today;
    const end = this.parseDate(this.checkOutDate()) ?? this.addDays(start, 1);
    const nightCount = this.nights();

    const startText = this.formatCompactNumericDate(start);
    const endText = this.formatCompactNumericDate(end);
    const nightLabel =
      nightCount === 1
        ? this.localization.instant('::PublicDiscovery:NightSingle')
        : this.localization.instant('::PublicDiscovery:NightsCount', nightCount.toString());

    return `${startText} – ${endText} (${nightLabel})`;
  });

  private formatCompactNumericDate(date: Date): string {
    const day = String(date.getDate()).padStart(2, '0');
    const month = String(date.getMonth() + 1).padStart(2, '0');
    const year = date.getFullYear();
    return `${day}/${month}/${year}`;
  }

  guestsRoomsSummary = computed(() => {
    // Depend on currentLang so switching VI <-> EN re-computes immediately
    this.currentLang();
    const a = this.adults();
    const c = this.children();
    const r = this.rooms();

    const adultsText = this.localization.instant('::PublicDiscovery:AdultsShort', a.toString());
    const childrenText = this.localization.instant('::PublicDiscovery:ChildrenShort', c.toString());
    const roomsText = this.localization.instant('::PublicDiscovery:RoomsShort', r.toString());

    return `${adultsText}, ${childrenText}, ${roomsText}`;
  });

  weekdayHeaders = computed(() => {
    const lang = this.currentLang();
    const isEn = lang.toLowerCase().startsWith('en');
    return isEn
      ? ['Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat', 'Sun']
      : ['T2', 'T3', 'T4', 'T5', 'T6', 'T7', 'CN'];
  });

  calendarMonths = computed<CalendarMonthView[]>(() => {
    const base = this.calendarBaseMonth();
    const lang = this.currentLang();
    const locale = lang.toLowerCase().startsWith('en') ? 'en-US' : 'vi-VN';
    const secondDate = new Date(base.year, base.monthIndex + 1, 1);

    return [
      this.buildMonthView(base.year, base.monthIndex, locale),
      this.buildMonthView(secondDate.getFullYear(), secondDate.getMonth(), locale),
    ];
  });

  canGoPrevMonth = computed(() => {
    const base = this.calendarBaseMonth();
    return (
      base.year > this.today.getFullYear() ||
      (base.year === this.today.getFullYear() && base.monthIndex > this.today.getMonth())
    );
  });

  ngOnInit(): void {
    this.localization.languageChange$.pipe(takeUntil(this.destroy$)).subscribe(lang => {
      this.currentLang.set(lang || 'vi');
    });
  }

  ngOnChanges(changes: SimpleChanges): void {
    if (changes['availableCities']) {
      this.citiesSignal.set(this.availableCities ?? []);
    }

    if (changes['criteria'] && this.criteria) {
      this.syncFromCriteria(this.criteria);
    }
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }

  @HostListener('document:click', ['$event'])
  onDocumentClick(event: MouseEvent): void {
    if (this.openPopover() === 'none') {
      return;
    }

    const target = event.target as Node | null;
    if (target && !this.elementRef.nativeElement.contains(target)) {
      this.closePopovers();
    }
  }

  @HostListener('document:keydown.escape')
  onEscapeKey(): void {
    this.closePopovers();
  }

  openDestinationDropdown(): void {
    this.openPopover.set('destination');
  }

  onDestinationInput(value: string): void {
    this.destination.set(value);
    if (value.trim().length > 0) {
      this.destinationInvalid.set(false);
    }
    this.openPopover.set('destination');
  }

  selectCitySuggestion(city: string): void {
    this.destination.set(city);
    this.destinationInvalid.set(false);
    this.openPopover.set('none');
  }

  clearDestination(event: MouseEvent): void {
    event.stopPropagation();
    this.destination.set('');
    this.destinationInvalid.set(false);
    this.destinationInputRef?.nativeElement.focus();
  }

  toggleCalendarPopover(): void {
    if (this.openPopover() === 'calendar') {
      this.openPopover.set('none');
      return;
    }

    const start = this.parseDate(this.checkInDate()) ?? this.today;
    this.calendarBaseMonth.set({
      year: start.getFullYear(),
      monthIndex: start.getMonth(),
    });
    this.selectingStage.set('checkIn');
    this.hoveredDateStr.set(null);
    this.openPopover.set('calendar');
  }

  toggleGuestsPopover(): void {
    this.openPopover.set(this.openPopover() === 'guests' ? 'none' : 'guests');
  }

  closePopovers(): void {
    this.openPopover.set('none');
    this.hoveredDateStr.set(null);
  }

  prevMonth(): void {
    if (!this.canGoPrevMonth()) return;
    const base = this.calendarBaseMonth();
    const prev = new Date(base.year, base.monthIndex - 1, 1);
    this.calendarBaseMonth.set({ year: prev.getFullYear(), monthIndex: prev.getMonth() });
  }

  nextMonth(): void {
    const base = this.calendarBaseMonth();
    const next = new Date(base.year, base.monthIndex + 1, 1);
    this.calendarBaseMonth.set({ year: next.getFullYear(), monthIndex: next.getMonth() });
  }

  onCalendarDayClick(cell: CalendarDayCell): void {
    if (cell.isDisabled || !cell.isCurrentMonth) {
      return;
    }

    const clicked = this.parseDate(cell.dateStr)!;

    if (this.selectingStage() === 'checkIn') {
      this.checkInDate.set(cell.dateStr);
      const currentEnd = this.parseDate(this.checkOutDate());
      if (!currentEnd || currentEnd <= clicked || this.diffDays(clicked, currentEnd) > 60) {
        this.checkOutDate.set(this.formatDate(this.addDays(clicked, 1)));
      }
      this.selectingStage.set('checkOut');
      return;
    }

    // Selecting check-out
    const start = this.parseDate(this.checkInDate())!;
    if (clicked <= start) {
      // Clicked earlier or same date -> restart check-in at clicked date
      this.checkInDate.set(cell.dateStr);
      this.checkOutDate.set(this.formatDate(this.addDays(clicked, 1)));
      this.selectingStage.set('checkOut');
      return;
    }

    if (this.diffDays(start, clicked) > 60) {
      const clampedEnd = this.addDays(start, 60);
      this.checkOutDate.set(this.formatDate(clampedEnd));
    } else {
      this.checkOutDate.set(cell.dateStr);
    }

    this.selectingStage.set('checkIn');
    this.hoveredDateStr.set(null);
    this.openPopover.set('none');
  }

  onCalendarDayHover(cell: CalendarDayCell): void {
    if (this.selectingStage() === 'checkOut' && !cell.isDisabled && cell.isCurrentMonth) {
      this.hoveredDateStr.set(cell.dateStr);
    }
  }

  isRangeStart(dateStr: string): boolean {
    return dateStr === this.checkInDate();
  }

  isRangeEnd(dateStr: string): boolean {
    if (this.selectingStage() === 'checkOut') {
      const hovered = this.hoveredDateStr();
      if (hovered && hovered > this.checkInDate()) {
        return dateStr === hovered;
      }
    }
    return dateStr === this.checkOutDate();
  }

  isInSelectedRange(dateStr: string): boolean {
    const start = this.checkInDate();
    let end = this.checkOutDate();
    if (this.selectingStage() === 'checkOut') {
      const hovered = this.hoveredDateStr();
      if (hovered && hovered > start) {
        end = hovered;
      }
    }
    return dateStr > start && dateStr < end;
  }

  adjustAdults(delta: number): void {
    const nextAdults = Math.max(1, Math.min(20, this.adults() + delta));
    const maxChildren = Math.min(10, 20 - nextAdults);
    this.adults.set(nextAdults);
    if (this.children() > maxChildren) {
      this.children.set(maxChildren);
    }
    if (this.rooms() > nextAdults) {
      this.rooms.set(Math.max(1, nextAdults));
    }
  }

  adjustChildren(delta: number): void {
    const maxChildren = Math.min(10, Math.max(0, 20 - this.adults()));
    const nextChildren = Math.max(0, Math.min(maxChildren, this.children() + delta));
    this.children.set(nextChildren);
  }

  adjustRooms(delta: number): void {
    const maxRooms = Math.min(10, this.adults());
    const nextRooms = Math.max(1, Math.min(maxRooms, this.rooms() + delta));
    this.rooms.set(nextRooms);
  }

  canIncrementAdults(): boolean {
    return this.adults() < 20 && this.adults() + this.children() < 20;
  }

  canIncrementChildren(): boolean {
    return this.children() < 10 && this.adults() + this.children() < 20;
  }

  canIncrementRooms(): boolean {
    return this.rooms() < Math.min(10, this.adults());
  }

  onSubmit(): void {
    const trimmedDest = this.destination().trim();
    if (this.requireDestination && !trimmedDest) {
      this.destinationInvalid.set(true);
      this.openPopover.set('destination');
      this.toastr.error('::PublicDiscovery:DestinationRequiredToast', '::Toastr:Error');
      setTimeout(() => this.destinationInputRef?.nativeElement.focus(), 0);
      return;
    }

    const start = this.parseDate(this.checkInDate());
    const end = this.parseDate(this.checkOutDate());
    if (!start || !end || start < this.today || end <= start) {
      this.toastr.error('::PublicDiscovery:InvalidStayDatesToast', '::Toastr:Error');
      this.openPopover.set('calendar');
      return;
    }

    this.destinationInvalid.set(false);
    this.closePopovers();
    this.mobileExpanded.set(false);

    this.searchSubmit.emit({
      destination: trimmedDest,
      checkInDate: this.checkInDate(),
      checkOutDate: this.checkOutDate(),
      adults: this.adults(),
      children: this.children(),
      rooms: this.rooms(),
    });
  }

  openMobileSearch(): void {
    this.mobileExpanded.set(true);
  }

  closeMobileSearch(): void {
    this.closePopovers();
    this.mobileExpanded.set(false);
  }

  private syncFromCriteria(c: UnifiedHotelSearchCriteria): void {
    this.destination.set(c.destination ?? '');
    this.destinationInvalid.set(false);

    const parsedIn = this.parseDate(c.checkInDate);
    const parsedOut = this.parseDate(c.checkOutDate);
    if (parsedIn && parsedIn >= this.today && parsedOut && parsedOut > parsedIn) {
      this.checkInDate.set(this.formatDate(parsedIn));
      this.checkOutDate.set(this.formatDate(parsedOut));
    } else {
      this.checkInDate.set(this.todayStr);
      this.checkOutDate.set(this.formatDate(this.addDays(this.today, 1)));
    }

    const safeAdults = Math.max(1, Math.min(20, Math.floor(c.adults || 2)));
    const safeChildren = Math.max(0, Math.min(Math.min(10, 20 - safeAdults), Math.floor(c.children || 0)));
    const safeRooms = Math.max(1, Math.min(Math.min(10, safeAdults), Math.floor(c.rooms || 1)));

    this.adults.set(safeAdults);
    this.children.set(safeChildren);
    this.rooms.set(safeRooms);
  }

  private buildMonthView(year: number, monthIndex: number, locale: string): CalendarMonthView {
    const firstOfMonth = new Date(year, monthIndex, 1);
    const lastOfMonth = new Date(year, monthIndex + 1, 0);
    const label = new Intl.DateTimeFormat(locale, { month: 'long', year: 'numeric' }).format(firstOfMonth);

    // Monday-first offset (0 = Mon ... 6 = Sun)
    const startOffset = (firstOfMonth.getDay() + 6) % 7;
    const totalCells = Math.ceil((startOffset + lastOfMonth.getDate()) / 7) * 7;

    const weeks: CalendarDayCell[][] = [];
    let currentWeek: CalendarDayCell[] = [];

    for (let i = 0; i < totalCells; i++) {
      const dayOffset = i - startOffset;
      const cellDate = new Date(year, monthIndex, 1 + dayOffset);
      const isCurrentMonth = cellDate.getMonth() === monthIndex;
      const isPast = cellDate < this.today;
      const dateStr = this.formatDate(cellDate);

      currentWeek.push({
        dateStr,
        dayNumber: cellDate.getDate(),
        isCurrentMonth,
        isPast,
        isToday: dateStr === this.todayStr,
        isDisabled: !isCurrentMonth || isPast,
      });

      if (currentWeek.length === 7) {
        weeks.push(currentWeek);
        currentWeek = [];
      }
    }

    return {
      year,
      monthIndex,
      label: label.charAt(0).toUpperCase() + label.slice(1),
      weeks,
    };
  }

  private formatLocalizedShortDate(d: Date, locale: string): string {
    return new Intl.DateTimeFormat(locale, {
      weekday: 'short',
      day: 'numeric',
      month: 'short',
    }).format(d);
  }

  private stripTime(d: Date): Date {
    return new Date(d.getFullYear(), d.getMonth(), d.getDate());
  }

  private addDays(base: Date, days: number): Date {
    const copy = this.stripTime(base);
    copy.setDate(copy.getDate() + days);
    return copy;
  }

  private diffDays(start: Date, end: Date): number {
    return Math.round((end.getTime() - start.getTime()) / 86400000);
  }

  private parseDate(value: string): Date | null {
    if (!value) return null;
    const parts = value.split('-').map(Number);
    if (parts.length !== 3 || parts.some(Number.isNaN)) return null;
    return new Date(parts[0], parts[1] - 1, parts[2]);
  }

  private formatDate(d: Date): string {
    const year = d.getFullYear();
    const month = String(d.getMonth() + 1).padStart(2, '0');
    const day = String(d.getDate()).padStart(2, '0');
    return `${year}-${month}-${day}`;
  }
}
