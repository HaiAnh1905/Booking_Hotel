import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, of } from 'rxjs';
import { catchError, map, shareReplay, timeout } from 'rxjs/operators';
import type { SelectOption } from '../components/searchable-select/bh-searchable-select.component';

export interface VietnamProvince {
  code: number | string;
  name: string;
  codename?: string;
  division_type?: string;
  /** Parent province/centrally-governed city name for provincial cities, towns, and resort islands. */
  parentName?: string;
  /** Canonical value persisted to Hotel.City (e.g. "Thành phố Quy Nhơn, Tỉnh Bình Định" or "Tỉnh Bình Định"). */
  fullName?: string;
}

export interface VietnamApiDistrict {
  code: number | string;
  name: string;
  codename?: string;
  division_type?: string;
  province_code?: number | string;
}

export interface VietnamApiProvince {
  code: number | string;
  name: string;
  codename?: string;
  division_type?: string;
  districts?: VietnamApiDistrict[];
}

interface FallbackProvinceSeed {
  code: number;
  name: string;
  subLocations?: Array<{
    name: string;
    division_type: 'thành phố' | 'thị xã' | 'huyện';
  }>;
}

const TOURIST_ISLAND_DISTRICT_KEYS = new Set([
  'con dao',
  'phu quy',
  'ly son',
  'cat hai',
  'van don',
  'co to',
]);

function normalizeLocationKey(value: string): string {
  return (value || '')
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .replace(/đ/g, 'd')
    .replace(/Đ/g, 'D')
    .toLowerCase()
    .replace(/\s+/g, ' ')
    .trim();
}

function isIncludedDistrict(district: VietnamApiDistrict): boolean {
  const division = normalizeLocationKey(district.division_type || '');
  if (division === 'thanh pho' || division === 'thi xa') {
    return true;
  }

  const normalizedName = normalizeLocationKey(district.name || '')
    .replace(/^(huyen|thi xa|thanh pho)\s+/i, '')
    .trim();

  return TOURIST_ISLAND_DISTRICT_KEYS.has(normalizedName);
}

function getDistrictSortRank(divisionType?: string): number {
  const division = normalizeLocationKey(divisionType || '');
  if (division === 'thanh pho') return 0;
  if (division === 'thi xa') return 1;
  return 2;
}

const FALLBACK_SEEDS: FallbackProvinceSeed[] = [
  {
    code: 1,
    name: 'Thành phố Hà Nội',
    subLocations: [{ name: 'Thị xã Sơn Tây', division_type: 'thị xã' }],
  },
  {
    code: 2,
    name: 'Tỉnh Hà Giang',
    subLocations: [{ name: 'Thành phố Hà Giang', division_type: 'thành phố' }],
  },
  {
    code: 4,
    name: 'Tỉnh Cao Bằng',
    subLocations: [{ name: 'Thành phố Cao Bằng', division_type: 'thành phố' }],
  },
  {
    code: 6,
    name: 'Tỉnh Bắc Kạn',
    subLocations: [{ name: 'Thành phố Bắc Kạn', division_type: 'thành phố' }],
  },
  {
    code: 8,
    name: 'Tỉnh Tuyên Quang',
    subLocations: [{ name: 'Thành phố Tuyên Quang', division_type: 'thành phố' }],
  },
  {
    code: 10,
    name: 'Tỉnh Lào Cai',
    subLocations: [
      { name: 'Thành phố Lào Cai', division_type: 'thành phố' },
      { name: 'Thị xã Sa Pa', division_type: 'thị xã' },
    ],
  },
  {
    code: 11,
    name: 'Tỉnh Điện Biên',
    subLocations: [
      { name: 'Thành phố Điện Biên Phủ', division_type: 'thành phố' },
      { name: 'Thị xã Mường Lay', division_type: 'thị xã' },
    ],
  },
  {
    code: 12,
    name: 'Tỉnh Lai Châu',
    subLocations: [{ name: 'Thành phố Lai Châu', division_type: 'thành phố' }],
  },
  {
    code: 14,
    name: 'Tỉnh Sơn La',
    subLocations: [
      { name: 'Thành phố Sơn La', division_type: 'thành phố' },
      { name: 'Thị xã Mộc Châu', division_type: 'thị xã' },
    ],
  },
  {
    code: 15,
    name: 'Tỉnh Yên Bái',
    subLocations: [
      { name: 'Thành phố Yên Bái', division_type: 'thành phố' },
      { name: 'Thị xã Nghĩa Lộ', division_type: 'thị xã' },
    ],
  },
  {
    code: 17,
    name: 'Tỉnh Hoà Bình',
    subLocations: [{ name: 'Thành phố Hòa Bình', division_type: 'thành phố' }],
  },
  {
    code: 19,
    name: 'Tỉnh Thái Nguyên',
    subLocations: [
      { name: 'Thành phố Thái Nguyên', division_type: 'thành phố' },
      { name: 'Thành phố Sông Công', division_type: 'thành phố' },
      { name: 'Thành phố Phổ Yên', division_type: 'thành phố' },
    ],
  },
  {
    code: 20,
    name: 'Tỉnh Lạng Sơn',
    subLocations: [{ name: 'Thành phố Lạng Sơn', division_type: 'thành phố' }],
  },
  {
    code: 22,
    name: 'Tỉnh Quảng Ninh',
    subLocations: [
      { name: 'Thành phố Hạ Long', division_type: 'thành phố' },
      { name: 'Thành phố Móng Cái', division_type: 'thành phố' },
      { name: 'Thành phố Cẩm Phả', division_type: 'thành phố' },
      { name: 'Thành phố Uông Bí', division_type: 'thành phố' },
      { name: 'Thành phố Đông Triều', division_type: 'thành phố' },
      { name: 'Thị xã Quảng Yên', division_type: 'thị xã' },
      { name: 'Huyện Vân Đồn', division_type: 'huyện' },
      { name: 'Huyện Cô Tô', division_type: 'huyện' },
    ],
  },
  {
    code: 24,
    name: 'Tỉnh Bắc Giang',
    subLocations: [
      { name: 'Thành phố Bắc Giang', division_type: 'thành phố' },
      { name: 'Thị xã Việt Yên', division_type: 'thị xã' },
    ],
  },
  {
    code: 25,
    name: 'Tỉnh Phú Thọ',
    subLocations: [
      { name: 'Thành phố Việt Trì', division_type: 'thành phố' },
      { name: 'Thị xã Phú Thọ', division_type: 'thị xã' },
    ],
  },
  {
    code: 26,
    name: 'Tỉnh Vĩnh Phúc',
    subLocations: [
      { name: 'Thành phố Vĩnh Yên', division_type: 'thành phố' },
      { name: 'Thành phố Phúc Yên', division_type: 'thành phố' },
    ],
  },
  {
    code: 27,
    name: 'Tỉnh Bắc Ninh',
    subLocations: [
      { name: 'Thành phố Bắc Ninh', division_type: 'thành phố' },
      { name: 'Thành phố Từ Sơn', division_type: 'thành phố' },
      { name: 'Thị xã Quế Võ', division_type: 'thị xã' },
      { name: 'Thị xã Thuận Thành', division_type: 'thị xã' },
    ],
  },
  {
    code: 30,
    name: 'Tỉnh Hải Dương',
    subLocations: [
      { name: 'Thành phố Hải Dương', division_type: 'thành phố' },
      { name: 'Thành phố Chí Linh', division_type: 'thành phố' },
      { name: 'Thị xã Kinh Môn', division_type: 'thị xã' },
    ],
  },
  {
    code: 31,
    name: 'Thành phố Hải Phòng',
    subLocations: [
      { name: 'Thành phố Thủy Nguyên', division_type: 'thành phố' },
      { name: 'Huyện Cát Hải', division_type: 'huyện' },
    ],
  },
  {
    code: 33,
    name: 'Tỉnh Hưng Yên',
    subLocations: [
      { name: 'Thành phố Hưng Yên', division_type: 'thành phố' },
      { name: 'Thị xã Mỹ Hào', division_type: 'thị xã' },
    ],
  },
  {
    code: 34,
    name: 'Tỉnh Thái Bình',
    subLocations: [{ name: 'Thành phố Thái Bình', division_type: 'thành phố' }],
  },
  {
    code: 35,
    name: 'Tỉnh Hà Nam',
    subLocations: [
      { name: 'Thành phố Phủ Lý', division_type: 'thành phố' },
      { name: 'Thị xã Duy Tiên', division_type: 'thị xã' },
    ],
  },
  {
    code: 36,
    name: 'Tỉnh Nam Định',
    subLocations: [{ name: 'Thành phố Nam Định', division_type: 'thành phố' }],
  },
  {
    code: 37,
    name: 'Tỉnh Ninh Bình',
    subLocations: [
      { name: 'Thành phố Ninh Bình', division_type: 'thành phố' },
      { name: 'Thành phố Tam Điệp', division_type: 'thành phố' },
    ],
  },
  {
    code: 38,
    name: 'Tỉnh Thanh Hóa',
    subLocations: [
      { name: 'Thành phố Thanh Hóa', division_type: 'thành phố' },
      { name: 'Thành phố Sầm Sơn', division_type: 'thành phố' },
      { name: 'Thị xã Bỉm Sơn', division_type: 'thị xã' },
      { name: 'Thị xã Nghi Sơn', division_type: 'thị xã' },
    ],
  },
  {
    code: 40,
    name: 'Tỉnh Nghệ An',
    subLocations: [
      { name: 'Thành phố Vinh', division_type: 'thành phố' },
      { name: 'Thị xã Cửa Lò', division_type: 'thị xã' },
      { name: 'Thị xã Thái Hòa', division_type: 'thị xã' },
      { name: 'Thị xã Hoàng Mai', division_type: 'thị xã' },
    ],
  },
  {
    code: 42,
    name: 'Tỉnh Hà Tĩnh',
    subLocations: [
      { name: 'Thành phố Hà Tĩnh', division_type: 'thành phố' },
      { name: 'Thị xã Hồng Lĩnh', division_type: 'thị xã' },
      { name: 'Thị xã Kỳ Anh', division_type: 'thị xã' },
    ],
  },
  {
    code: 44,
    name: 'Tỉnh Quảng Bình',
    subLocations: [
      { name: 'Thành phố Đồng Hới', division_type: 'thành phố' },
      { name: 'Thị xã Ba Đồn', division_type: 'thị xã' },
    ],
  },
  {
    code: 45,
    name: 'Tỉnh Quảng Trị',
    subLocations: [
      { name: 'Thành phố Đông Hà', division_type: 'thành phố' },
      { name: 'Thị xã Quảng Trị', division_type: 'thị xã' },
    ],
  },
  {
    code: 46,
    name: 'Tỉnh Thừa Thiên Huế',
    subLocations: [
      { name: 'Thành phố Huế', division_type: 'thành phố' },
      { name: 'Thị xã Hương Thủy', division_type: 'thị xã' },
      { name: 'Thị xã Hương Trà', division_type: 'thị xã' },
    ],
  },
  {
    code: 48,
    name: 'Thành phố Đà Nẵng',
  },
  {
    code: 49,
    name: 'Tỉnh Quảng Nam',
    subLocations: [
      { name: 'Thành phố Hội An', division_type: 'thành phố' },
      { name: 'Thành phố Tam Kỳ', division_type: 'thành phố' },
      { name: 'Thị xã Điện Bàn', division_type: 'thị xã' },
    ],
  },
  {
    code: 51,
    name: 'Tỉnh Quảng Ngãi',
    subLocations: [
      { name: 'Thành phố Quảng Ngãi', division_type: 'thành phố' },
      { name: 'Thị xã Đức Phổ', division_type: 'thị xã' },
      { name: 'Huyện Lý Sơn', division_type: 'huyện' },
    ],
  },
  {
    code: 52,
    name: 'Tỉnh Bình Định',
    subLocations: [
      { name: 'Thành phố Quy Nhơn', division_type: 'thành phố' },
      { name: 'Thị xã An Nhơn', division_type: 'thị xã' },
      { name: 'Thị xã Hoài Nhơn', division_type: 'thị xã' },
    ],
  },
  {
    code: 54,
    name: 'Tỉnh Phú Yên',
    subLocations: [
      { name: 'Thành phố Tuy Hòa', division_type: 'thành phố' },
      { name: 'Thị xã Sông Cầu', division_type: 'thị xã' },
      { name: 'Thị xã Đông Hòa', division_type: 'thị xã' },
    ],
  },
  {
    code: 56,
    name: 'Tỉnh Khánh Hòa',
    subLocations: [
      { name: 'Thành phố Nha Trang', division_type: 'thành phố' },
      { name: 'Thành phố Cam Ranh', division_type: 'thành phố' },
      { name: 'Thị xã Ninh Hòa', division_type: 'thị xã' },
    ],
  },
  {
    code: 58,
    name: 'Tỉnh Ninh Thuận',
    subLocations: [{ name: 'Thành phố Phan Rang - Tháp Chàm', division_type: 'thành phố' }],
  },
  {
    code: 60,
    name: 'Tỉnh Bình Thuận',
    subLocations: [
      { name: 'Thành phố Phan Thiết', division_type: 'thành phố' },
      { name: 'Thị xã La Gi', division_type: 'thị xã' },
      { name: 'Huyện Phú Quý', division_type: 'huyện' },
    ],
  },
  {
    code: 62,
    name: 'Tỉnh Kon Tum',
    subLocations: [{ name: 'Thành phố Kon Tum', division_type: 'thành phố' }],
  },
  {
    code: 64,
    name: 'Tỉnh Gia Lai',
    subLocations: [
      { name: 'Thành phố Pleiku', division_type: 'thành phố' },
      { name: 'Thị xã An Khê', division_type: 'thị xã' },
      { name: 'Thị xã Ayun Pa', division_type: 'thị xã' },
    ],
  },
  {
    code: 66,
    name: 'Tỉnh Đắk Lắk',
    subLocations: [
      { name: 'Thành phố Buôn Ma Thuột', division_type: 'thành phố' },
      { name: 'Thị xã Buôn Hồ', division_type: 'thị xã' },
    ],
  },
  {
    code: 67,
    name: 'Tỉnh Đắk Nông',
    subLocations: [{ name: 'Thành phố Gia Nghĩa', division_type: 'thành phố' }],
  },
  {
    code: 68,
    name: 'Tỉnh Lâm Đồng',
    subLocations: [
      { name: 'Thành phố Đà Lạt', division_type: 'thành phố' },
      { name: 'Thành phố Bảo Lộc', division_type: 'thành phố' },
    ],
  },
  {
    code: 70,
    name: 'Tỉnh Bình Phước',
    subLocations: [
      { name: 'Thành phố Đồng Xoài', division_type: 'thành phố' },
      { name: 'Thị xã Phước Long', division_type: 'thị xã' },
      { name: 'Thị xã Bình Long', division_type: 'thị xã' },
      { name: 'Thị xã Chơn Thành', division_type: 'thị xã' },
    ],
  },
  {
    code: 72,
    name: 'Tỉnh Tây Ninh',
    subLocations: [
      { name: 'Thành phố Tây Ninh', division_type: 'thành phố' },
      { name: 'Thị xã Hòa Thành', division_type: 'thị xã' },
      { name: 'Thị xã Trảng Bàng', division_type: 'thị xã' },
    ],
  },
  {
    code: 74,
    name: 'Tỉnh Bình Dương',
    subLocations: [
      { name: 'Thành phố Thủ Dầu Một', division_type: 'thành phố' },
      { name: 'Thành phố Dĩ An', division_type: 'thành phố' },
      { name: 'Thành phố Thuận An', division_type: 'thành phố' },
      { name: 'Thành phố Tân Uyên', division_type: 'thành phố' },
      { name: 'Thành phố Bến Cát', division_type: 'thành phố' },
    ],
  },
  {
    code: 75,
    name: 'Tỉnh Đồng Nai',
    subLocations: [
      { name: 'Thành phố Biên Hòa', division_type: 'thành phố' },
      { name: 'Thành phố Long Khánh', division_type: 'thành phố' },
    ],
  },
  {
    code: 77,
    name: 'Tỉnh Bà Rịa - Vũng Tàu',
    subLocations: [
      { name: 'Thành phố Vũng Tàu', division_type: 'thành phố' },
      { name: 'Thành phố Bà Rịa', division_type: 'thành phố' },
      { name: 'Thị xã Phú Mỹ', division_type: 'thị xã' },
      { name: 'Huyện Côn Đảo', division_type: 'huyện' },
    ],
  },
  {
    code: 79,
    name: 'Thành phố Hồ Chí Minh',
    subLocations: [{ name: 'Thành phố Thủ Đức', division_type: 'thành phố' }],
  },
  {
    code: 80,
    name: 'Tỉnh Long An',
    subLocations: [
      { name: 'Thành phố Tân An', division_type: 'thành phố' },
      { name: 'Thị xã Kiến Tường', division_type: 'thị xã' },
    ],
  },
  {
    code: 82,
    name: 'Tỉnh Tiền Giang',
    subLocations: [
      { name: 'Thành phố Mỹ Tho', division_type: 'thành phố' },
      { name: 'Thành phố Gò Công', division_type: 'thành phố' },
      { name: 'Thị xã Cai Lậy', division_type: 'thị xã' },
    ],
  },
  {
    code: 83,
    name: 'Tỉnh Bến Tre',
    subLocations: [{ name: 'Thành phố Bến Tre', division_type: 'thành phố' }],
  },
  {
    code: 84,
    name: 'Tỉnh Trà Vinh',
    subLocations: [
      { name: 'Thành phố Trà Vinh', division_type: 'thành phố' },
      { name: 'Thị xã Duyên Hải', division_type: 'thị xã' },
    ],
  },
  {
    code: 86,
    name: 'Tỉnh Vĩnh Long',
    subLocations: [
      { name: 'Thành phố Vĩnh Long', division_type: 'thành phố' },
      { name: 'Thị xã Bình Minh', division_type: 'thị xã' },
    ],
  },
  {
    code: 87,
    name: 'Tỉnh Đồng Tháp',
    subLocations: [
      { name: 'Thành phố Cao Lãnh', division_type: 'thành phố' },
      { name: 'Thành phố Sa Đéc', division_type: 'thành phố' },
      { name: 'Thành phố Hồng Ngự', division_type: 'thành phố' },
    ],
  },
  {
    code: 89,
    name: 'Tỉnh An Giang',
    subLocations: [
      { name: 'Thành phố Long Xuyên', division_type: 'thành phố' },
      { name: 'Thành phố Châu Đốc', division_type: 'thành phố' },
      { name: 'Thị xã Tân Châu', division_type: 'thị xã' },
      { name: 'Thị xã Tịnh Biên', division_type: 'thị xã' },
    ],
  },
  {
    code: 91,
    name: 'Tỉnh Kiên Giang',
    subLocations: [
      { name: 'Thành phố Phú Quốc', division_type: 'thành phố' },
      { name: 'Thành phố Rạch Giá', division_type: 'thành phố' },
      { name: 'Thành phố Hà Tiên', division_type: 'thành phố' },
    ],
  },
  {
    code: 92,
    name: 'Thành phố Cần Thơ',
  },
  {
    code: 93,
    name: 'Tỉnh Hậu Giang',
    subLocations: [
      { name: 'Thành phố Vị Thanh', division_type: 'thành phố' },
      { name: 'Thành phố Ngã Bảy', division_type: 'thành phố' },
      { name: 'Thị xã Long Mỹ', division_type: 'thị xã' },
    ],
  },
  {
    code: 94,
    name: 'Tỉnh Sóc Trăng',
    subLocations: [
      { name: 'Thành phố Sóc Trăng', division_type: 'thành phố' },
      { name: 'Thị xã Vĩnh Châu', division_type: 'thị xã' },
      { name: 'Thị xã Ngã Năm', division_type: 'thị xã' },
    ],
  },
  {
    code: 95,
    name: 'Tỉnh Bạc Liêu',
    subLocations: [
      { name: 'Thành phố Bạc Liêu', division_type: 'thành phố' },
      { name: 'Thị xã Giá Rai', division_type: 'thị xã' },
    ],
  },
  {
    code: 96,
    name: 'Tỉnh Cà Mau',
    subLocations: [{ name: 'Thành phố Cà Mau', division_type: 'thành phố' }],
  },
];

function buildFallbackLocations(): VietnamProvince[] {
  const result: VietnamProvince[] = [];
  for (const seed of FALLBACK_SEEDS) {
    result.push({
      code: seed.code,
      name: seed.name,
      fullName: seed.name,
      division_type: seed.name.startsWith('Thành phố') ? 'thành phố trung ương' : 'tỉnh',
    });

    if (seed.subLocations) {
      seed.subLocations.forEach((sub, idx) => {
        result.push({
          code: `${seed.code}-${idx + 1}`,
          name: sub.name,
          parentName: seed.name,
          fullName: `${sub.name}, ${seed.name}`,
          division_type: sub.division_type,
        });
      });
    }
  }
  return result;
}

export const VIETNAM_PROVINCES_FALLBACK: VietnamProvince[] = buildFallbackLocations();

export function buildVietnamLocationsFromApi(apiProvinces: VietnamApiProvince[]): VietnamProvince[] {
  const result: VietnamProvince[] = [];
  const seen = new Set<string>();

  for (const province of apiProvinces) {
    const provinceName = (province.name || '').trim();
    if (!provinceName) continue;

    const provinceKey = normalizeLocationKey(provinceName);
    if (!seen.has(provinceKey)) {
      seen.add(provinceKey);
      result.push({
        code: province.code,
        name: provinceName,
        fullName: provinceName,
        codename: province.codename,
        division_type: province.division_type,
      });
    }

    const includedDistricts = (province.districts || [])
      .filter((d) => {
        const dName = (d.name || '').trim();
        if (!dName) return false;
        if (normalizeLocationKey(dName) === provinceKey) return false;
        return isIncludedDistrict(d);
      })
      .sort((a, b) => getDistrictSortRank(a.division_type) - getDistrictSortRank(b.division_type));

    for (const district of includedDistricts) {
      const districtName = district.name.trim();
      const fullName = `${districtName}, ${provinceName}`;
      const fullKey = normalizeLocationKey(fullName);
      if (seen.has(fullKey)) continue;

      seen.add(fullKey);
      result.push({
        code: `${province.code}-${district.code}`,
        name: districtName,
        parentName: provinceName,
        fullName,
        codename: district.codename,
        division_type: district.division_type,
      });
    }
  }

  return result;
}

export function toLocationSelectOptions(locations: VietnamProvince[]): SelectOption[] {
  return locations.map((loc) => ({
    value: loc.fullName || loc.name,
    label: loc.name,
    sublabel: loc.parentName,
  }));
}

@Injectable({
  providedIn: 'root',
})
export class VietnamProvincesService {
  private http = inject(HttpClient);
  private provincesCache$?: Observable<VietnamProvince[]>;

  getProvinces(): Observable<VietnamProvince[]> {
    if (!this.provincesCache$) {
      this.provincesCache$ = this.http
        .get<VietnamApiProvince[]>('https://provinces.open-api.vn/api/?depth=2')
        .pipe(
          timeout(4500),
          map((items) => {
            if (Array.isArray(items) && items.length > 0) {
              const built = buildVietnamLocationsFromApi(items);
              return built.length > 0 ? built : VIETNAM_PROVINCES_FALLBACK;
            }
            return VIETNAM_PROVINCES_FALLBACK;
          }),
          catchError(() => of(VIETNAM_PROVINCES_FALLBACK)),
          shareReplay(1)
        );
    }
    return this.provincesCache$;
  }

  getLocationOptions(): Observable<SelectOption[]> {
    return this.getProvinces().pipe(map(toLocationSelectOptions));
  }
}
