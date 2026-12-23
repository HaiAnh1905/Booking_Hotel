import { Injectable, inject } from '@angular/core';
import { RestService } from '@abp/ng.core';
import { Observable } from 'rxjs';

export enum CustomerWalletVoucherStatus {
  Available = 1,
  Used = 2,
  ExpiredOrExhausted = 3,
}

export interface PublicPlatformPromotionDto {
  id: string;
  code: string;
  name: string;
  description?: string | null;
  discountType: number;
  discountValue: number;
  maxDiscountAmount?: number | null;
  startDate: string;
  endDate: string;
  minOrderAmount?: number | null;
  minNights?: number | null;
  maxUsageCount?: number | null;
  usedCount: number;
  remainingUsageCount?: number | null;
  maxUsagePerCustomer?: number | null;
  computedStatus: number;
  isClaimed: boolean;
  claimedAt?: string | null;
  customerUsedCount: number;
  isCustomerLimitReached: boolean;
  canClaim: boolean;
}

export interface ClaimPlatformPromotionResultDto {
  platformPromotionId: string;
  code: string;
  alreadyClaimed: boolean;
  claimedAt: string;
}

export interface CustomerWalletVoucherItemDto {
  claimId: string;
  platformPromotionId: string;
  code: string;
  name: string;
  description?: string | null;
  discountType: number;
  discountValue: number;
  maxDiscountAmount?: number | null;
  startDate: string;
  endDate: string;
  minOrderAmount?: number | null;
  minNights?: number | null;
  maxUsageCount?: number | null;
  usedCount: number;
  remainingUsageCount?: number | null;
  maxUsagePerCustomer?: number | null;
  customerUsedCount: number;
  computedStatus: number;
  walletStatus: CustomerWalletVoucherStatus;
  claimedAt: string;
}

export interface CustomerVoucherWalletDto {
  totalCount: number;
  availableCount: number;
  usedCount: number;
  expiredOrExhaustedCount: number;
  items: CustomerWalletVoucherItemDto[];
}

@Injectable({
  providedIn: 'root',
})
export class CustomerPlatformPromotionService {
  private readonly rest = inject(RestService);
  private readonly baseUrl = '/api/app/public/platform-promotions';

  getPublicList(take?: number): Observable<PublicPlatformPromotionDto[]> {
    const params: Record<string, number> = {};
    if (take && take > 0) {
      params['take'] = take;
    }

    return this.rest.request<void, PublicPlatformPromotionDto[]>(
      {
        method: 'GET',
        url: this.baseUrl,
        params,
      },
      { apiName: 'Default' }
    );
  }

  claim(platformPromotionId: string): Observable<ClaimPlatformPromotionResultDto> {
    return this.rest.request<void, ClaimPlatformPromotionResultDto>(
      {
        method: 'POST',
        url: `${this.baseUrl}/${platformPromotionId}/claim`,
      },
      { apiName: 'Default', skipHandleError: true }
    );
  }

  getMyWallet(status?: CustomerWalletVoucherStatus | null): Observable<CustomerVoucherWalletDto> {
    const params: Record<string, number> = {};
    if (status !== undefined && status !== null) {
      params['status'] = status;
    }

    return this.rest.request<void, CustomerVoucherWalletDto>(
      {
        method: 'GET',
        url: `${this.baseUrl}/my-wallet`,
        params,
      },
      { apiName: 'Default' }
    );
  }
}
