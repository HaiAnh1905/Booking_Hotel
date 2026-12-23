import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { firstValueFrom } from 'rxjs';
import {
  VIETNAM_PROVINCES_FALLBACK,
  VietnamApiProvince,
  VietnamProvincesService,
  buildVietnamLocationsFromApi,
  toLocationSelectOptions,
} from './vietnam-provinces.service';
import { BhSearchableSelectComponent } from '../components/searchable-select/bh-searchable-select.component';

describe('VietnamProvincesService', () => {
  let service: VietnamProvincesService;
  let httpMock: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [BhSearchableSelectComponent],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();

    service = TestBed.inject(VietnamProvincesService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('includes provincial cities, towns, tourist islands and provinces in fallback list', () => {
    const names = VIETNAM_PROVINCES_FALLBACK.map((x) => x.fullName || x.name);

    expect(names).toContain('Tỉnh Bình Định');
    expect(names).toContain('Thành phố Quy Nhơn, Tỉnh Bình Định');
    expect(names).toContain('Thành phố Nha Trang, Tỉnh Khánh Hòa');
    expect(names).toContain('Thành phố Đà Lạt, Tỉnh Lâm Đồng');
    expect(names).toContain('Thành phố Hội An, Tỉnh Quảng Nam');
    expect(names).toContain('Thành phố Phú Quốc, Tỉnh Kiên Giang');
    expect(names).toContain('Thành phố Vũng Tàu, Tỉnh Bà Rịa - Vũng Tàu');
    expect(names).toContain('Thành phố Hạ Long, Tỉnh Quảng Ninh');
    expect(names).toContain('Thị xã Sa Pa, Tỉnh Lào Cai');
    expect(names).toContain('Huyện Côn Đảo, Tỉnh Bà Rịa - Vũng Tàu');

    // Every canonical value must fit within Hotel.City max length (128)
    for (const item of VIETNAM_PROVINCES_FALLBACK) {
      expect((item.fullName || item.name).length).toBeLessThanOrEqual(128);
    }
  });

  it('extracts cities, towns, and resort islands from depth=2 API while excluding rural districts', () => {
    const mockApi: VietnamApiProvince[] = [
      {
        code: 52,
        name: 'Tỉnh Bình Định',
        division_type: 'tỉnh',
        districts: [
          { code: 549, name: 'Thị xã Hoài Nhơn', division_type: 'thị xã' },
          { code: 542, name: 'Huyện An Lão', division_type: 'huyện' },
          { code: 540, name: 'Thành phố Quy Nhơn', division_type: 'thành phố' },
        ],
      },
      {
        code: 77,
        name: 'Tỉnh Bà Rịa - Vũng Tàu',
        division_type: 'tỉnh',
        districts: [
          { code: 747, name: 'Thành phố Vũng Tàu', division_type: 'thành phố' },
          { code: 755, name: 'Huyện Côn Đảo', division_type: 'huyện' },
          { code: 750, name: 'Huyện Châu Đức', division_type: 'huyện' },
        ],
      },
    ];

    const built = buildVietnamLocationsFromApi(mockApi);
    expect(built.map((x) => x.fullName)).toEqual([
      'Tỉnh Bình Định',
      'Thành phố Quy Nhơn, Tỉnh Bình Định',
      'Thị xã Hoài Nhơn, Tỉnh Bình Định',
      'Tỉnh Bà Rịa - Vũng Tàu',
      'Thành phố Vũng Tàu, Tỉnh Bà Rịa - Vũng Tàu',
      'Huyện Côn Đảo, Tỉnh Bà Rịa - Vũng Tàu',
    ]);
  });

  it('maps depth=2 API response into SelectOption[]', async () => {
    const promise = firstValueFrom(service.getLocationOptions());
    const req = httpMock.expectOne('https://provinces.open-api.vn/api/?depth=2');
    req.flush([
      {
        code: 52,
        name: 'Tỉnh Bình Định',
        division_type: 'tỉnh',
        districts: [{ code: 540, name: 'Thành phố Quy Nhơn', division_type: 'thành phố' }],
      },
    ]);

    const options = await promise;
    expect(options).toEqual([
      { value: 'Tỉnh Bình Định', label: 'Tỉnh Bình Định', sublabel: undefined },
      {
        value: 'Thành phố Quy Nhơn, Tỉnh Bình Định',
        label: 'Thành phố Quy Nhơn',
        sublabel: 'Tỉnh Bình Định',
      },
    ]);
  });

  it('falls back to complete built-in locations including Quy Nhơn when API fails', async () => {
    const promise = firstValueFrom(service.getLocationOptions());
    const req = httpMock.expectOne('https://provinces.open-api.vn/api/?depth=2');
    req.error(new ProgressEvent('network error'));

    const options = await promise;
    const quyNhon = options.find((o) => o.value === 'Thành phố Quy Nhơn, Tỉnh Bình Định');
    expect(quyNhon).toEqual({
      value: 'Thành phố Quy Nhơn, Tỉnh Bình Định',
      label: 'Thành phố Quy Nhơn',
      sublabel: 'Tỉnh Bình Định',
    });
  });

  it('supports searching Quy Nhơn by city, province, or combined query in BhSearchableSelectComponent', () => {
    const fixture = TestBed.createComponent(BhSearchableSelectComponent);
    const comp = fixture.componentInstance;
    comp.options = toLocationSelectOptions(VIETNAM_PROVINCES_FALLBACK);
    fixture.detectChanges();

    // Search by city without tones
    comp.searchText = 'quy nhon';
    comp.onSearchChange();
    expect(comp.filteredOptions.some((o) => o.value === 'Thành phố Quy Nhơn, Tỉnh Bình Định')).toBe(true);

    // Search by province shows both the province and Quy Nhơn
    comp.searchText = 'Bình Định';
    comp.onSearchChange();
    const valuesForBinhDinh = comp.filteredOptions.map((o) => o.value);
    expect(valuesForBinhDinh).toContain('Tỉnh Bình Định');
    expect(valuesForBinhDinh).toContain('Thành phố Quy Nhơn, Tỉnh Bình Định');

    // Search by combined city + province without tones
    comp.searchText = 'quy nhon binh dinh';
    comp.onSearchChange();
    expect(comp.filteredOptions.map((o) => o.value)).toEqual(['Thành phố Quy Nhơn, Tỉnh Bình Định']);

    // Existing saved value "Bình Định" resolves to province, while "Quy Nhơn" resolves to Quy Nhơn
    comp.writeValue('Bình Định');
    expect(comp.selectedOption?.value).toBe('Tỉnh Bình Định');

    comp.writeValue('Quy Nhơn');
    expect(comp.selectedOption?.value).toBe('Thành phố Quy Nhơn, Tỉnh Bình Định');
  });
});
