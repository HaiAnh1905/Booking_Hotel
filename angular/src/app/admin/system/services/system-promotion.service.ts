import { Injectable, inject } from '@angular/core';
import { RestService } from '@abp/ng.core';
import { Observable } from 'rxjs';
import {
  PromotionDiscountType,
  PromotionStatus,
} from '../../services/manager/manager-promotion.service';

export { PromotionDiscountType, PromotionStatus };

export interface GetSystemPromotionsInput {
  filter?: string;
  status?: PromotionStatus | null;
  discountType?: PromotionDiscountType | null;
  skipCount?: number;
  maxResultCount?: number;
}

export interface SystemPromotionSummaryDto {
  totalCount: number;
  activeCount: number;
  scheduledCount: number;
  inactiveOrExpiredCount: number;
}

export interface SystemPromotionDto {
  id: string;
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
  isActive: boolean;
  computedStatus: PromotionStatus;
  canDelete: boolean;
  isCodeAndTypeLocked: boolean;
  creationTime: string;
  lastModificationTime?: string | null;
}

export interface SystemPromotionListResultDto {
  summary: SystemPromotionSummaryDto;
  totalCount: number;
  items: SystemPromotionDto[];
}

export interface CreateUpdateSystemPromotionDto {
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
  isActive: boolean;
}

@Injectable({
  providedIn: 'root',
})
export class SystemPromotionService {
  private readonly rest = inject(RestService);
  private readonly baseUrl = '/api/app/system/promotions';

  getList(input: GetSystemPromotionsInput = {}): Observable<SystemPromotionListResultDto> {
    const params: Record<string, string | number> = {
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

    return this.rest.request<void, SystemPromotionListResultDto>(
      {
        method: 'GET',
        url: this.baseUrl,
        params,
      },
      { apiName: 'Default' }
    );
  }

  get(id: string): Observable<SystemPromotionDto> {
    return this.rest.request<void, SystemPromotionDto>(
      {
        method: 'GET',
        url: `${this.baseUrl}/${id}`,
      },
      { apiName: 'Default' }
    );
  }

  create(input: CreateUpdateSystemPromotionDto): Observable<SystemPromotionDto> {
    return this.rest.request<CreateUpdateSystemPromotionDto, SystemPromotionDto>(
      {
        method: 'POST',
        url: this.baseUrl,
        body: input,
      },
      { apiName: 'Default', skipHandleError: true }
    );
  }

  update(id: string, input: CreateUpdateSystemPromotionDto): Observable<SystemPromotionDto> {
    return this.rest.request<CreateUpdateSystemPromotionDto, SystemPromotionDto>(
      {
        method: 'PUT',
        url: `${this.baseUrl}/${id}`,
        body: input,
      },
      { apiName: 'Default', skipHandleError: true }
    );
  }

  toggleActive(id: string): Observable<SystemPromotionDto> {
    return this.rest.request<void, SystemPromotionDto>(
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
