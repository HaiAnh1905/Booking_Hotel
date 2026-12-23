import { Injectable, inject } from '@angular/core';
import { RestService } from '@abp/ng.core';
import { Observable } from 'rxjs';

export enum PromotionDiscountType {
  Percentage = 1,
  FixedAmount = 2,
}

export enum PromotionScopeType {
  AllRooms = 1,
  SpecificRoomTypes = 2,
  SpecificRatePlans = 3,
}

export enum PromotionStatus {
  Active = 1,
  Scheduled = 2,
  Paused = 3,
  Expired = 4,
  Exhausted = 5,
}

export interface GetManagerPromotionsInput {
  hotelId: string;
  filter?: string;
  status?: PromotionStatus | null;
  discountType?: PromotionDiscountType | null;
  skipCount?: number;
  maxResultCount?: number;
}

export interface ManagerPromotionSummaryDto {
  totalCount: number;
  activeCount: number;
  scheduledCount: number;
  inactiveOrExpiredCount: number;
}

export interface ManagerPromotionDto {
  id: string;
  hotelId: string;
  code: string;
  name: string;
  description?: string | null;
  discountType: PromotionDiscountType;
  discountValue: number;
  maxDiscountAmount?: number | null;
  startDate: string;
  endDate: string;
  minOrderAmount?: number | null;
  minNights?: number | null;
  maxUsageCount?: number | null;
  maxUsagePerCustomer?: number | null;
  usedCount: number;
  scopeType: PromotionScopeType;
  targetIds: string[];
  targetNames: string[];
  isActive: boolean;
  computedStatus: PromotionStatus;
  canDelete: boolean;
  isCodeAndTypeLocked: boolean;
  creationTime: string;
  lastModificationTime?: string | null;
}

export interface ManagerPromotionListResultDto {
  summary: ManagerPromotionSummaryDto;
  totalCount: number;
  items: ManagerPromotionDto[];
}

export interface CreateUpdatePromotionDto {
  hotelId: string;
  code: string;
  name: string;
  description?: string | null;
  discountType: PromotionDiscountType;
  discountValue: number;
  maxDiscountAmount?: number | null;
  startDate: string;
  endDate: string;
  minOrderAmount?: number | null;
  minNights?: number | null;
  maxUsageCount?: number | null;
  maxUsagePerCustomer?: number | null;
  scopeType: PromotionScopeType;
  targetIds: string[];
  isActive: boolean;
}

export interface PromotionScopeOptionItemDto {
  id: string;
  name: string;
  code?: string | null;
}

export interface PromotionScopeOptionsDto {
  roomTypes: PromotionScopeOptionItemDto[];
  ratePlans: PromotionScopeOptionItemDto[];
}

@Injectable({
  providedIn: 'root',
})
export class ManagerPromotionService {
  private readonly rest = inject(RestService);
  private readonly baseUrl = '/api/app/manager/promotions';

  getList(input: GetManagerPromotionsInput): Observable<ManagerPromotionListResultDto> {
    const params: Record<string, string | number> = {
      hotelId: input.hotelId,
      skipCount: input.skipCount ?? 0,
      maxResultCount: input.maxResultCount ?? 10,
    };

    if (input.filter && input.filter.trim()) {
      params['filter'] = input.filter.trim();
    }
    if (input.status !== undefined && input.status !== null) {
      params['status'] = input.status;
    }
    if (input.discountType !== undefined && input.discountType !== null) {
      params['discountType'] = input.discountType;
    }

    return this.rest.request<void, ManagerPromotionListResultDto>(
      {
        method: 'GET',
        url: this.baseUrl,
        params,
      },
      { apiName: 'Default' }
    );
  }

  get(id: string): Observable<ManagerPromotionDto> {
    return this.rest.request<void, ManagerPromotionDto>(
      {
        method: 'GET',
        url: `${this.baseUrl}/${id}`,
      },
      { apiName: 'Default' }
    );
  }

  getScopeOptions(hotelId: string): Observable<PromotionScopeOptionsDto> {
    return this.rest.request<void, PromotionScopeOptionsDto>(
      {
        method: 'GET',
        url: `${this.baseUrl}/scope-options`,
        params: { hotelId },
      },
      { apiName: 'Default' }
    );
  }

  create(input: CreateUpdatePromotionDto): Observable<ManagerPromotionDto> {
    return this.rest.request<CreateUpdatePromotionDto, ManagerPromotionDto>(
      {
        method: 'POST',
        url: this.baseUrl,
        body: input,
      },
      { apiName: 'Default', skipHandleError: true }
    );
  }

  update(id: string, input: CreateUpdatePromotionDto): Observable<ManagerPromotionDto> {
    return this.rest.request<CreateUpdatePromotionDto, ManagerPromotionDto>(
      {
        method: 'PUT',
        url: `${this.baseUrl}/${id}`,
        body: input,
      },
      { apiName: 'Default', skipHandleError: true }
    );
  }

  toggleActive(id: string): Observable<ManagerPromotionDto> {
    return this.rest.request<void, ManagerPromotionDto>(
      {
        method: 'POST',
        url: `${this.baseUrl}/${id}/toggle-active`,
      },
      { apiName: 'Default', skipHandleError: true }
    );
  }

  delete(id: string): Observable<void> {
    return this.rest.request<void, void>(
      {
        method: 'DELETE',
        url: `${this.baseUrl}/${id}`,
      },
      { apiName: 'Default', skipHandleError: true }
    );
  }
}
