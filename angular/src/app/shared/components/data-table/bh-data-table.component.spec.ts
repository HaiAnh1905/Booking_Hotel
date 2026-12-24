import { TestBed } from '@angular/core/testing';
import { LocalizationService } from '@abp/ng.core';
import { of } from 'rxjs';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { BhDataTableComponent } from './bh-data-table.component';
import { ScrollRestorationService } from '../../services/scroll-restoration.service';

describe('BhDataTableComponent', () => {
  let scrollToTopSpy: ReturnType<typeof vi.fn>;

  beforeEach(async () => {
    scrollToTopSpy = vi.fn();

    await TestBed.configureTestingModule({
      imports: [BhDataTableComponent],
      providers: [
        {
          provide: ScrollRestorationService,
          useValue: {
            scrollToTop: scrollToTopSpy,
          },
        },
        {
          provide: LocalizationService,
          useValue: {
            get: (key: string) => of(key),
            instant: (key: string) => key,
          },
        },
      ],
    }).compileComponents();
  });

  it('emits pageChange and triggers ScrollRestorationService.scrollToTop() when changing pages (Q2: A)', () => {
    const fixture = TestBed.createComponent(BhDataTableComponent);
    const comp = fixture.componentInstance;
    comp.pagination = {
      currentPage: 1,
      pageSize: 10,
      totalCount: 35,
    };

    const pageChangeSpy = vi.fn();
    comp.pageChange.subscribe(pageChangeSpy);

    comp.goToPage(2);

    expect(pageChangeSpy).toHaveBeenCalledWith({ page: 2, pageSize: 10 });
    expect(scrollToTopSpy).toHaveBeenCalledTimes(1);
  });

  it('does not emit or scroll when target page is out of range or equals currentPage (F2)', () => {
    const fixture = TestBed.createComponent(BhDataTableComponent);
    const comp = fixture.componentInstance;
    comp.pagination = {
      currentPage: 2,
      pageSize: 10,
      totalCount: 25,
    };

    const pageChangeSpy = vi.fn();
    comp.pageChange.subscribe(pageChangeSpy);

    comp.goToPage(2);
    comp.goToPage(0);
    comp.goToPage(4);

    expect(pageChangeSpy).not.toHaveBeenCalled();
    expect(scrollToTopSpy).not.toHaveBeenCalled();
  });

  it('emits sortChange on column sort without triggering scrollToTop() (Q2: A)', () => {
    const fixture = TestBed.createComponent(BhDataTableComponent);
    const comp = fixture.componentInstance;
    comp.pagination = {
      currentPage: 1,
      pageSize: 10,
      totalCount: 35,
    };

    const sortChangeSpy = vi.fn();
    comp.sortChange.subscribe(sortChangeSpy);

    comp.onSort({ field: 'name', headerKey: 'Common:Name', sortable: true });

    expect(sortChangeSpy).toHaveBeenCalledWith({ field: 'name', direction: 'asc' });
    expect(scrollToTopSpy).not.toHaveBeenCalled();
  });
});
