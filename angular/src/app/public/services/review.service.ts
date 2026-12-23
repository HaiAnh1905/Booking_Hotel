import { Injectable, inject } from '@angular/core';
import { RestService } from '@abp/ng.core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';

export enum PublicReviewSortBy {
  Newest = 0,
  HighestScore = 1,
  LowestScore = 2,
}

export interface CreateCustomerReviewDto {
  bookingId: string;
  cleanlinessScore: number;
  staffScore: number;
  amenitiesScore: number;
  locationScore: number;
  comment: string;
  isAnonymous: boolean;
  photoUrls?: string[];
}

export interface UpdateCustomerReviewDto {
  cleanlinessScore: number;
  staffScore: number;
  amenitiesScore: number;
  locationScore: number;
  comment: string;
  isAnonymous: boolean;
  photoUrls?: string[];
}

export interface UploadReviewPhotoResultDto {
  photoUrl: string;
}

export interface ReportReviewDto {
  reason: string;
}

export interface ReportReviewResultDto {
  reportCount: number;
}

export interface CustomerReviewDto {
  id: string;
  hotelId: string;
  hotelName: string;
  bookingId: string;
  bookingCode: string;
  cleanlinessScore: number;
  staffScore: number;
  amenitiesScore: number;
  locationScore: number;
  overallScore: number;
  comment: string;
  photoUrls: string[];
  isAnonymous: boolean;
  isHidden: boolean;
  editCount: number;
  canEdit: boolean;
  canDelete: boolean;
  lastEditedAt?: string | null;
  creationTime: string;
  officialReply?: string | null;
  repliedAt?: string | null;
}

export interface PublicHotelReviewSummaryDto {
  averageOverallScore?: number | null;
  totalCount: number;
  averageCleanlinessScore?: number | null;
  averageStaffScore?: number | null;
  averageAmenitiesScore?: number | null;
  averageLocationScore?: number | null;
  starDistribution: Record<number, number>;
}

export interface PublicHotelReviewItemDto {
  id: string;
  guestDisplayName: string;
  isAnonymous: boolean;
  guestAvatarUrl?: string | null;
  roomTypeName?: string | null;
  stayCheckInDate: string;
  stayCheckOutDate: string;
  cleanlinessScore: number;
  staffScore: number;
  amenitiesScore: number;
  locationScore: number;
  overallScore: number;
  comment: string;
  photoUrls: string[];
  creationTime: string;
  lastEditedAt?: string | null;
  officialReply?: string | null;
  repliedAt?: string | null;
  isCurrentUserAuthor?: boolean;
  hasCurrentUserReported?: boolean;
}

export interface PublicHotelReviewsResultDto {
  summary: PublicHotelReviewSummaryDto;
  totalCount: number;
  items: PublicHotelReviewItemDto[];
}

export interface GetPublicHotelReviewsInput {
  ratingBucket?: number | null;
  sortBy?: PublicReviewSortBy;
  skipCount?: number;
  maxResultCount?: number;
}

@Injectable({ providedIn: 'root' })
export class ReviewService {
  private readonly rest = inject(RestService);
  private readonly apiBase = (environment.apis?.default?.url || '').replace(/\/$/, '');

  resolveAssetUrl(url?: string | null): string | null {
    if (!url) return null;
    if (/^https?:\/\//i.test(url)) return url;
    return `${this.apiBase}${url.startsWith('/') ? '' : '/'}${url}`;
  }

  resolveAvatarUrl(avatarUrl?: string | null): string | null {
    return this.resolveAssetUrl(avatarUrl);
  }

  getMyReviews(): Observable<CustomerReviewDto[]> {
    return this.rest.request<void, CustomerReviewDto[]>(
      {
        method: 'GET',
        url: '/api/app/customer/reviews/my',
      },
      { skipHandleError: true }
    );
  }

  createReview(input: CreateCustomerReviewDto): Observable<CustomerReviewDto> {
    return this.rest.request<CreateCustomerReviewDto, CustomerReviewDto>(
      {
        method: 'POST',
        url: '/api/app/customer/reviews',
        body: input,
      },
      { skipHandleError: true }
    );
  }

  updateReview(id: string, input: UpdateCustomerReviewDto): Observable<CustomerReviewDto> {
    return this.rest.request<UpdateCustomerReviewDto, CustomerReviewDto>(
      {
        method: 'PUT',
        url: `/api/app/customer/reviews/${id}`,
        body: input,
      },
      { skipHandleError: true }
    );
  }

  deleteReview(id: string): Observable<void> {
    return this.rest.request<void, void>(
      {
        method: 'DELETE',
        url: `/api/app/customer/reviews/${id}`,
      },
      { skipHandleError: true }
    );
  }

  uploadPhoto(file: File): Observable<UploadReviewPhotoResultDto> {
    const formData = new FormData();
    formData.append('file', file, file.name);
    return this.rest.request<FormData, UploadReviewPhotoResultDto>(
      {
        method: 'POST',
        url: '/api/app/customer/reviews/photos',
        body: formData,
      },
      { skipHandleError: true }
    );
  }

  reportReview(reviewId: string, input: ReportReviewDto): Observable<ReportReviewResultDto> {
    return this.rest.request<ReportReviewDto, ReportReviewResultDto>(
      {
        method: 'POST',
        url: `/api/app/customer/reviews/${reviewId}/report`,
        body: input,
      },
      { skipHandleError: true }
    );
  }

  getPublicHotelReviews(
    hotelId: string,
    input: GetPublicHotelReviewsInput = {}
  ): Observable<PublicHotelReviewsResultDto> {
    const params: Record<string, string | number> = {};
    if (input.ratingBucket != null) params['ratingBucket'] = input.ratingBucket;
    if (input.sortBy != null) params['sortBy'] = input.sortBy;
    if (input.skipCount != null) params['skipCount'] = input.skipCount;
    if (input.maxResultCount != null) params['maxResultCount'] = input.maxResultCount;

    return this.rest.request<void, PublicHotelReviewsResultDto>(
      {
        method: 'GET',
        url: `/api/app/public/hotels/${hotelId}/reviews`,
        params,
      },
      { skipHandleError: true }
    );
  }
}
