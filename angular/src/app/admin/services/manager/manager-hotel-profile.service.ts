import { Injectable, inject } from '@angular/core';
import { RestService } from '@abp/ng.core';
import { Observable } from 'rxjs';
import {
  EarlyCheckInFeeTierDto,
  EarlyCheckOutPenaltyType,
  LateCheckOutFeeType,
} from '../frontdesk/frontdesk.service';

export interface LateCheckOutFeeTierDto {
  fromTime: string;
  toTime: string;
  feeType: LateCheckOutFeeType;
  feeValue: number;
}

export interface HotelCheckOutPolicyDto {
  hotelId: string;
  standardCheckOutTime: string;
  checkOutGraceMinutes: number;
  checkOutAlertLeadMinutes: number;
  allowLateCheckOut: boolean;
  latestAllowedCheckOutTime: string;
  lateCheckOutTiers: LateCheckOutFeeTierDto[];
  earlyCheckOutPenaltyType: EarlyCheckOutPenaltyType;
  earlyCheckOutPenaltyValue: number;
}

export interface UpdateHotelCheckOutPolicyDto {
  checkOutGraceMinutes: number;
  checkOutAlertLeadMinutes: number;
  allowLateCheckOut: boolean;
  latestAllowedCheckOutTime: string;
  lateCheckOutTiers: LateCheckOutFeeTierDto[];
  earlyCheckOutPenaltyType: EarlyCheckOutPenaltyType;
  earlyCheckOutPenaltyValue: number;
}

export interface HotelImageDto {
  id: string;
  hotelId: string;
  url: string;
  publicId: string;
  caption?: string | null;
  isPrimary: boolean;
  sortOrder: number;
}

export interface UpdateHotelImageDto {
  caption?: string | null;
  isPrimary: boolean;
  sortOrder: number;
}

export interface ReorderHotelImagesDto {
  hotelId: string;
  imageIds: string[];
}

export interface ManagerHotelProfileDto {
  id: string;
  name: string;
  code: string;
  address: string;
  city: string;
  phone: string;
  email: string;
  starRating: number;
  roomCount: number;
  managerName: string;
  standardCheckInTime: string;
  standardCheckOutTime: string;
  turnoverBufferMinutes?: number;
  allowEarlyCheckIn?: boolean;
  earliestAllowedCheckInTime?: string;
  earlyCheckInTiers?: EarlyCheckInFeeTierDto[];
  autoNoShowEnabled?: boolean;
  noShowCutoffTime?: string;
  noShowCutoffNextDay?: boolean;
  description?: string;
  amenitiesJson?: string;
  houseRules?: string;
  images: HotelImageDto[];
}

export interface UpdateManagerHotelProfileDto {
  hotelId: string;
  address: string;
  city: string;
  phone: string;
  email: string;
  standardCheckInTime: string;
  standardCheckOutTime: string;
  turnoverBufferMinutes?: number;
  confirmExceedStandardGap?: boolean;
  allowEarlyCheckIn?: boolean;
  earliestAllowedCheckInTime?: string;
  earlyCheckInTiers?: EarlyCheckInFeeTierDto[];
  autoNoShowEnabled?: boolean;
  noShowCutoffTime?: string;
  noShowCutoffNextDay?: boolean;
  description?: string;
  amenitiesJson?: string;
  houseRules?: string;
}

@Injectable({
  providedIn: 'root',
})
export class ManagerHotelProfileService {
  private rest = inject(RestService);

  get(hotelId: string): Observable<ManagerHotelProfileDto> {
    return this.rest.request<void, ManagerHotelProfileDto>({
      method: 'GET',
      url: `/api/app/manager/hotel-profile`,
      params: { hotelId },
    });
  }

  update(input: UpdateManagerHotelProfileDto): Observable<ManagerHotelProfileDto> {
    return this.rest.request<UpdateManagerHotelProfileDto, ManagerHotelProfileDto>({
      method: 'PUT',
      url: `/api/app/manager/hotel-profile`,
      body: input,
    });
  }

  uploadImage(
    hotelId: string,
    file: File,
    caption?: string,
    isPrimary: boolean = false
  ): Observable<HotelImageDto> {
    const formData = new FormData();
    formData.append('hotelId', hotelId);
    formData.append('file', file, file.name);
    if (caption && caption.trim()) {
      formData.append('caption', caption.trim());
    }
    formData.append('isPrimary', String(isPrimary));

    return this.rest.request<FormData, HotelImageDto>({
      method: 'POST',
      url: `/api/app/manager/hotel-profile/images`,
      body: formData,
    });
  }

  updateImage(
    hotelId: string,
    imageId: string,
    input: UpdateHotelImageDto
  ): Observable<HotelImageDto> {
    return this.rest.request<UpdateHotelImageDto, HotelImageDto>({
      method: 'PUT',
      url: `/api/app/manager/hotel-profile/images/${imageId}`,
      params: { hotelId },
      body: input,
    });
  }

  replaceImage(
    hotelId: string,
    imageId: string,
    file: File,
    caption?: string,
    isPrimary?: boolean
  ): Observable<HotelImageDto> {
    const formData = new FormData();
    formData.append('hotelId', hotelId);
    formData.append('file', file, file.name);
    if (caption !== undefined) {
      formData.append('caption', caption.trim());
    }
    if (isPrimary !== undefined) {
      formData.append('isPrimary', String(isPrimary));
    }

    return this.rest.request<FormData, HotelImageDto>({
      method: 'PUT',
      url: `/api/app/manager/hotel-profile/images/${imageId}/file`,
      body: formData,
    });
  }

  deleteImage(hotelId: string, imageId: string): Observable<void> {
    return this.rest.request<void, void>({
      method: 'DELETE',
      url: `/api/app/manager/hotel-profile/images/${imageId}`,
      params: { hotelId },
    });
  }

  reorderImages(input: ReorderHotelImagesDto): Observable<HotelImageDto[]> {
    return this.rest.request<ReorderHotelImagesDto, HotelImageDto[]>({
      method: 'PUT',
      url: `/api/app/manager/hotel-profile/images/reorder`,
      body: input,
    });
  }

  getCheckOutPolicy(hotelId: string): Observable<HotelCheckOutPolicyDto> {
    return this.rest.request<void, HotelCheckOutPolicyDto>({
      method: 'GET',
      url: `/api/app/manager/hotel-profile/checkout-policy`,
      params: { hotelId },
    });
  }

  updateCheckOutPolicy(hotelId: string, input: UpdateHotelCheckOutPolicyDto): Observable<HotelCheckOutPolicyDto> {
    return this.rest.request<UpdateHotelCheckOutPolicyDto, HotelCheckOutPolicyDto>({
      method: 'PUT',
      url: `/api/app/manager/hotel-profile/checkout-policy`,
      params: { hotelId },
      body: input,
    });
  }
}
