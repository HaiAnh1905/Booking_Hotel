import { TestBed } from '@angular/core/testing';
import { SessionStateService } from '@abp/ng.core';
import { BehaviorSubject } from 'rxjs';
import { BhTimeInputComponent } from './bh-time-input.component';

describe('BhTimeInputComponent', () => {
  const lang$ = new BehaviorSubject<string>('vi');
  const sessionStub = {
    getLanguage: () => lang$.value,
    getLanguage$: () => lang$.asObservable(),
  };

  beforeEach(async () => {
    lang$.next('vi');
    await TestBed.configureTestingModule({
      imports: [BhTimeInputComponent],
      providers: [{ provide: SessionStateService, useValue: sessionStub }],
    }).compileComponents();
  });

  it('normalizes HH:mm:ss input to 24-hour HH:mm display', () => {
    const fixture = TestBed.createComponent(BhTimeInputComponent);
    const comp = fixture.componentInstance;
    comp.writeValue('14:30:00');
    fixture.detectChanges();

    expect(comp.internalValue()).toBe('14:30');
    expect(comp.selectedHour()).toBe(14);
    expect(comp.selectedMinute()).toBe(30);
    expect(fixture.nativeElement.textContent).toContain('14:30');
  });

  it('selects quick preset and emits formatted value', () => {
    const fixture = TestBed.createComponent(BhTimeInputComponent);
    const comp = fixture.componentInstance;
    comp.presets = ['12:00', '14:00'];
    const changed = vi.fn();
    comp.registerOnChange(changed);

    comp.togglePopover();
    fixture.detectChanges();
    expect(comp.isOpen()).toBe(true);

    comp.selectPreset('12:00');
    expect(comp.internalValue()).toBe('12:00');
    expect(changed).toHaveBeenCalledWith('12:00');
    expect(comp.isOpen()).toBe(false);
  });
});
