import { TestBed } from '@angular/core/testing';
import { LocalizationService } from '@abp/ng.core';
import { describe, it, expect, vi, beforeEach } from 'vitest';
import { BhSearchableSelectComponent, SelectOption } from './bh-searchable-select.component';

describe('BhSearchableSelectComponent', () => {
  const sampleOptions: SelectOption[] = [
    { value: 'minibar', label: 'Minibar' },
    { value: 'laundry', label: 'Giặt là' },
    { value: 'transfer', label: 'Đưa đón sân bay' },
  ];

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [BhSearchableSelectComponent],
      providers: [
        {
          provide: LocalizationService,
          useValue: { instant: (k: string) => k },
        },
      ],
    }).compileComponents();
  });

  it('renders selected option label and emits changes on selection', () => {
    const fixture = TestBed.createComponent(BhSearchableSelectComponent);
    const comp = fixture.componentInstance;
    comp.options = sampleOptions;
    const onChangeSpy = vi.fn();
    comp.registerOnChange(onChangeSpy);

    comp.writeValue('laundry');
    fixture.detectChanges();

    expect(comp.selectedOption?.label).toBe('Giặt là');

    comp.onSelectOption(sampleOptions[2]);
    expect(onChangeSpy).toHaveBeenCalledWith('transfer');
    expect(comp.selectedOption?.value).toBe('transfer');
  });

  it('filters options by search term case-insensitively', () => {
    const fixture = TestBed.createComponent(BhSearchableSelectComponent);
    const comp = fixture.componentInstance;
    comp.options = sampleOptions;
    comp.searchable = true;
    fixture.detectChanges();

    comp.searchText = 'mini';
    comp.onSearchChange();
    expect(comp.filteredOptions.length).toBe(1);
    expect(comp.filteredOptions[0].value).toBe('minibar');
  });
});
