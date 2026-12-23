import { Injectable, inject } from '@angular/core';
import { PagedResultDto, RestService } from '@abp/ng.core';
import { Observable } from 'rxjs';

export enum ExtraServiceCategory {
  Minibar = 1,
  Laundry = 2,
  FoodAndBeverage = 3,
  AirportTransfer = 4,
  DamageFee = 5,
  Other = 6,
}

export enum FolioStatus {
  Open = 0,
  Settled = 1,
  Void = 2,
}

export enum FolioLineItemType {
  RoomCharge = 1,
  StayExtension = 2,
  AddedRoom = 3,
  EarlyCheckInFee = 4,
  LateCheckOutFee = 5,
  EarlyCheckOutPenalty = 6,
  ServiceCharge = 7,
  ManualAdjustment = 8,
}

export interface HotelExtraServiceDto {
  id: string;
  hotelId: string;
  nameVi: string;
  nameEn: string;
  category: ExtraServiceCategory;
  unitVi: string;
  unitEn: string;
  unitPrice: number;
  description?: string;
  isActive: boolean;
}

export interface CreateUpdateHotelExtraServiceDto {
  hotelId: string;
  nameVi: string;
  nameEn: string;
  category: ExtraServiceCategory;
  unitVi: string;
  unitEn: string;
  unitPrice: number;
  description?: string;
  isActive: boolean;
}

export interface GetManagerExtraServicesInput {
  hotelId: string;
  category?: ExtraServiceCategory | null;
  isActive?: boolean | null;
  keyword?: string | null;
}

export interface GetFrontdeskFoliosInput {
  hotelId: string;
  status?: FolioStatus | null;
  onlyWithBalance?: boolean;
  keyword?: string | null;
  skipCount?: number;
  maxResultCount?: number;
}

export interface FrontdeskFolioListItemDto {
  id: string;
  bookingId: string;
  folioNumber: string;
  bookingCode: string;
  guestFullName: string;
  guestPhone: string;
  assignedRoomNumbers?: string;
  checkInDate: string;
  checkOutDate: string;
  bookingStatus: number;
  status: FolioStatus;
  grandTotal: number;
  paidTotal: number;
  balanceDue: number;
  overpaidAmount: number;
  settledAt?: string;
  creationTime: string;
}

export interface FolioLineItemDto {
  id: string;
  itemType: FolioLineItemType;
  extraServiceId?: string;
  extraServiceCategory?: ExtraServiceCategory;
  descriptionVi: string;
  descriptionEn: string;
  quantity: number;
  unitPrice: number;
  amount: number;
  serviceDate: string;
  internalNotes?: string;
  isVoided: boolean;
  voidReason?: string;
  voidedAt?: string;
  approvalTicketId?: string;
  creationTime: string;
}

export interface FolioPaymentItemDto {
  id: string;
  transactionCode: string;
  channel: number;
  method: number;
  amount: number;
  status: number;
  paidAt?: string;
  creationTime: string;
  referenceCode?: string;
  notes?: string;
}

export interface FolioPendingApprovalDto {
  id: string;
  ticketType: number;
  folioLineItemId?: string;
  amount?: number;
  reason: string;
  requestedByStaffName: string;
  creationTime: string;
}

export interface FrontdeskFolioDetailDto extends FrontdeskFolioListItemDto {
  hotelName: string;
  hotelAddress: string;
  hotelPhone: string;
  hotelEmail: string;
  guestEmail: string;
  roomTypeName: string;
  roomChargesTotal: number;
  serviceChargesTotal: number;
  feeChargesTotal: number;
  adjustmentTotal: number;
  canAddServiceCharge: boolean;
  lineItems: FolioLineItemDto[];
  payments: FolioPaymentItemDto[];
  pendingApprovals: FolioPendingApprovalDto[];
}

export interface AddFolioServiceChargeDto {
  hotelId: string;
  extraServiceId: string;
  quantity: number;
  serviceDate?: string;
  internalNotes?: string;
}

export interface VoidFolioLineItemDto {
  hotelId: string;
  reason: string;
}

export interface RequestFolioAdjustmentDto {
  hotelId: string;
  amount: number;
  reason: string;
}

export interface SettleFolioPaymentDto {
  hotelId: string;
  method: number;
  amount?: number;
  referenceCode?: string;
  notes?: string;
}

export interface RecordFolioRefundDto {
  hotelId: string;
  method: number;
  amount: number;
  referenceCode?: string;
  reason: string;
}

export interface FolioActionResultDto {
  requiresApproval: boolean;
  approvalTicketId?: string;
  folio: FrontdeskFolioDetailDto;
}

@Injectable({ providedIn: 'root' })
export class FolioService {
  private readonly rest = inject(RestService);
  private readonly managerApiUrl = '/api/app/manager/extra-services';
  private readonly frontdeskApiUrl = '/api/app/frontdesk/folios';

  // Manager Extra Services
  getManagerExtraServices(input: GetManagerExtraServicesInput): Observable<HotelExtraServiceDto[]> {
    const params: Record<string, any> = { hotelId: input.hotelId };
    if (input.category !== null && input.category !== undefined) params['category'] = input.category;
    if (input.isActive !== null && input.isActive !== undefined) params['isActive'] = input.isActive;
    if (input.keyword && input.keyword.trim()) params['keyword'] = input.keyword.trim();

    return this.rest.request<void, HotelExtraServiceDto[]>({
      method: 'GET',
      url: this.managerApiUrl,
      params,
    });
  }

  createExtraService(input: CreateUpdateHotelExtraServiceDto): Observable<HotelExtraServiceDto> {
    return this.rest.request<CreateUpdateHotelExtraServiceDto, HotelExtraServiceDto>({
      method: 'POST',
      url: this.managerApiUrl,
      body: input,
    });
  }

  updateExtraService(id: string, input: CreateUpdateHotelExtraServiceDto): Observable<HotelExtraServiceDto> {
    return this.rest.request<CreateUpdateHotelExtraServiceDto, HotelExtraServiceDto>({
      method: 'PUT',
      url: `${this.managerApiUrl}/${id}`,
      body: input,
    });
  }

  toggleExtraServiceActive(id: string, hotelId: string): Observable<HotelExtraServiceDto> {
    return this.rest.request<void, HotelExtraServiceDto>({
      method: 'POST',
      url: `${this.managerApiUrl}/${id}/toggle-active`,
      params: { hotelId },
    });
  }

  // Frontdesk Folios
  getFrontdeskFolios(input: GetFrontdeskFoliosInput): Observable<PagedResultDto<FrontdeskFolioListItemDto>> {
    const params: Record<string, any> = {
      hotelId: input.hotelId,
      onlyWithBalance: !!input.onlyWithBalance,
      skipCount: input.skipCount ?? 0,
      maxResultCount: input.maxResultCount ?? 20,
    };
    if (input.status !== null && input.status !== undefined) params['status'] = input.status;
    if (input.keyword && input.keyword.trim()) params['keyword'] = input.keyword.trim();

    return this.rest.request<void, PagedResultDto<FrontdeskFolioListItemDto>>({
      method: 'GET',
      url: this.frontdeskApiUrl,
      params,
    });
  }

  getFolioDetail(id: string, hotelId: string): Observable<FrontdeskFolioDetailDto> {
    return this.rest.request<void, FrontdeskFolioDetailDto>({
      method: 'GET',
      url: `${this.frontdeskApiUrl}/${id}`,
      params: { hotelId },
    });
  }

  getFolioByBooking(bookingId: string, hotelId: string): Observable<FrontdeskFolioDetailDto> {
    return this.rest.request<void, FrontdeskFolioDetailDto>({
      method: 'GET',
      url: `${this.frontdeskApiUrl}/by-booking/${bookingId}`,
      params: { hotelId },
    });
  }

  getActiveServicesForFrontdesk(hotelId: string): Observable<HotelExtraServiceDto[]> {
    return this.rest.request<void, HotelExtraServiceDto[]>({
      method: 'GET',
      url: `${this.frontdeskApiUrl}/active-services`,
      params: { hotelId },
    });
  }

  addServiceCharge(id: string, input: AddFolioServiceChargeDto): Observable<FrontdeskFolioDetailDto> {
    return this.rest.request<AddFolioServiceChargeDto, FrontdeskFolioDetailDto>({
      method: 'POST',
      url: `${this.frontdeskApiUrl}/${id}/charges`,
      body: input,
    });
  }

  voidLineItem(id: string, lineItemId: string, input: VoidFolioLineItemDto): Observable<FolioActionResultDto> {
    return this.rest.request<VoidFolioLineItemDto, FolioActionResultDto>({
      method: 'POST',
      url: `${this.frontdeskApiUrl}/${id}/line-items/${lineItemId}/void`,
      body: input,
    });
  }

  requestAdjustment(id: string, input: RequestFolioAdjustmentDto): Observable<FolioActionResultDto> {
    return this.rest.request<RequestFolioAdjustmentDto, FolioActionResultDto>({
      method: 'POST',
      url: `${this.frontdeskApiUrl}/${id}/adjustments`,
      body: input,
    });
  }

  settlePayment(id: string, input: SettleFolioPaymentDto): Observable<FrontdeskFolioDetailDto> {
    return this.rest.request<SettleFolioPaymentDto, FrontdeskFolioDetailDto>({
      method: 'POST',
      url: `${this.frontdeskApiUrl}/${id}/settle`,
      body: input,
    });
  }

  recordRefund(id: string, input: RecordFolioRefundDto): Observable<FrontdeskFolioDetailDto> {
    return this.rest.request<RecordFolioRefundDto, FrontdeskFolioDetailDto>({
      method: 'POST',
      url: `${this.frontdeskApiUrl}/${id}/refund`,
      body: input,
    });
  }
}
