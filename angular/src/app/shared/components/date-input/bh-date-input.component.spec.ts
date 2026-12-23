import { TestBed } from '@angular/core/testing';
import { SessionStateService } from '@abp/ng.core';
import { BehaviorSubject } from 'rxjs';
import { describe, it, expect, vi, beforeEach } from 'vitest';
import { BhDateInputComponent } from './bh-date-input.component';

describe('BhDateInputComponent', () => {
  let lang$: BehaviorSubject<string>;

  beforeEach(async () => {
    lang$ = new BehaviorSubject<string>('vi');
    await TestBed.configureTestingModule({
      imports: [BhDateInputComponent],
      providers: [
        {
          provide: SessionStateService,
          useValue: { getLanguage$: () => lang$.asObservable() },
        },
      ],
    }).compileComponents();
  });

  it('displays localized placeholder and formatted date for VI and EN', () => {
    const fixture = TestBed.createComponent(BhDateInputComponent);
    const comp = fixture.componentInstance;
    fixture.detectChanges();

    expect(comp.displayText).toBe('DD/MM/YYYY');

    comp.writeValue('2026-12-09');
    expect(comp.displayText).toBe('09/12/2026');

    lang$.next('en');
    fixture.detectChanges();
    expect(comp.displayText).toBe('12/09/2026');
  });

  it('opens custom calendar popover, selects a day, and emits ISO string', () => {
    const fixture = TestBed.createComponent(BhDateInputComponent);
    const comp = fixture.componentInstance;
    const onChangeSpy = vi.fn();
    comp.registerOnChange(onChangeSpy);
    fixture.detectChanges();

    comp.togglePopover();
    expect(comp.isOpen()).toBe(true);

    const cells = comp.calendarDays();
    const targetCell = cells.find(c => c.inCurrentMonth && !c.isDisabled);
    expect(targetCell).toBeTruthy();

    comp.selectDay(targetCell!);
    expect(comp.internalValue()).toBe(targetCell!.iso);
    expect(onChangeSpy).toHaveBeenCalledWith(targetCell!.iso);
    expect(comp.isOpen()).toBe(false);
  });

  it('enforces min and max date bounds and supports clearing value', () => {
    const fixture = TestBed.createComponent(BhDateInputComponent);
    const comp = fixture.componentInstance;
    comp.min = '2026-12-10';
    comp.max = '2026-12-15';
    comp.writeValue('2026-12-12');
    fixture.detectChanges();

    const cells = comp.calendarDays();
    const beforeMin = cells.find(c => c.iso === '2026-12-09');
    const withinRange = cells.find(c => c.iso === '2026-12-12');
    const afterMax = cells.find(c => c.iso === '2026-12-16');

    expect(beforeMin?.isDisabled).toBe(true);
    expect(withinRange?.isDisabled).toBe(false);
    expect(afterMax?.isDisabled).toBe(true);

    comp.clearValue(new MouseEvent('click'));
    expect(comp.internalValue()).toBe('');
  });
});
