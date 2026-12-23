import { Injectable, inject } from '@angular/core';
import { RestService, PagedResultDto } from '@abp/ng.core';
import { Observable } from 'rxjs';
import {
  BookingRoomAdditionDto,
  BookingStayExtensionDto,
  LinkedStayBookingSummaryDto,
  StayOperationAuditActionType,
  StayOperationAuditLogDto,
} from '../frontdesk/frontdesk.service';

export enum BookingStatus {
  PendingConfirmation = 1,
  Confirmed = 2,
  CheckedIn = 3,
  Completed = 4,
  Rejected = 5,
  Cancelled = 6,
  NoShow = 7,
  PendingPayment = 8
}

export enum PaymentStatus {
  Unpaid = 1,
  PartiallyPaid = 2,
  Paid = 3,
  Refunded = 4
}

export enum RoomAssignmentStatus {
  Unassigned = 1,
  Assigned = 2,
  PartiallyAssigned = 3
}

export interface ManagerBookingDto {
  id: string;
  hotelId: string;
  bookingCode: string;
  guestFullName: string;
  guestPhone: string;
  guestEmail: string;
  guestIdentityNumberMasked: string;
  roomTypeName: string;
  assignedRoomNumber?: string;
  roomsCount?: number;
  checkInDate: string;
  checkOutDate: string;
  actualCheckInTime?: string | null;
  actualCheckOutTime?: string | null;
  totalAmount: number;
  depositAmount: number;
  totalPaidAmount?: number;
  outstandingAmount?: number;
  bookingStatus: BookingStatus;
  paymentStatus: PaymentStatus;
  roomAssignmentStatus: RoomAssignmentStatus;
  canMarkNoShow?: boolean;
  isDirectBooking: boolean;
  contractNotes?: string;
  specialRequests?: string;
  rejectionReason?: string;
  waivePenaltyReason?: string;
  penaltyAmount: number;
  outstandingCheckoutReason?: string | null;
  outstandingCheckoutApprovedByUserName?: string | null;
  outstandingCheckoutTime?: string | null;
  outstandingAmountAtCheckout?: number | null;
  isEarlyCheckIn?: boolean;
  earlyCheckInMinutes?: number;
  earlyCheckInFee?: number;
  earlyCheckInOriginalFee?: number;
  earlyCheckInWaived?: boolean;
  earlyCheckInWaivedReason?: string | null;
  earlyCheckInWaivedByUserName?: string | null;
  earlyCheckInApprovalTicketId?: string | null;
  creationTime: string;
  parentBookingId?: string | null;
  parentBookingCode?: string | null;
  linkedBookings?: LinkedStayBookingSummaryDto[];
  roomAdditions?: BookingRoomAdditionDto[];
  stayExtensions?: BookingStayExtensionDto[];
  stayAuditLogs?: StayOperationAuditLogDto[];
}

export interface GetStayOperationAuditLogsInputDto {
  hotelId: string;
  bookingId?: string;
  actionType?: StayOperationAuditActionType;
  fromDate?: string;
  toDate?: string;
  keyword?: string;
  skipCount?: number;
  maxResultCount?: number;
}

export interface GetManagerBookingsInputDto {
  hotelId: string;
  bookingCode?: string;
  guestKeyword?: string;
  bookingStatus?: BookingStatus;
  paymentStatus?: PaymentStatus;
  fromDate?: string;
  toDate?: string;
  skipCount?: number;
  maxResultCount?: number;
}

export interface CreateDirectBookingDto {
  hotelId: string;
  guestFullName: string;
  guestPhone: string;
  guestEmail?: string;
  guestIdentityNumber?: string;
  roomTypeId: string;
  checkInDate: string;
  checkOutDate: string;
  numberOfRooms: number;
  agreedRatePerNight: number;
  depositAmountReceived: number;
  contractNotes?: string;
  specialRequests?: string;
}

export interface RejectBookingDto {
  hotelId: string;
  reason: string;
}

export interface MarkNoShowDto {
  hotelId: string;
  waivePenalty: boolean;
  penaltyAmountOverride?: number;
  waivePenaltyReason?: string;
}

export interface NoShowResultDto {
  bookingId: string;
  bookingStatus: BookingStatus;
  paymentStatus: PaymentStatus;
  penaltyAmountApplied: number;
  refundAmountInitiated: number;
  releasedRoomNumbers: string[];
  auditMessage?: string;
}

export interface DirectBookingAvailabilityDto {
  roomTypeId: string;
  totalActiveRooms: number;
  availableRooms: number;
}

export interface ManagerAvailableRoomDto {
  roomId: string;
  roomNumber: string;
  floor: number;
  roomTypeId: string;
  roomTypeName: string;
  basePrice: number;
  isSameRoomType: boolean;
  isUpgrade: boolean;
}

export interface ManagerReassignRoomDto {
  hotelId: string;
  newRoomId: string;
  currentRoomId?: string | null;
  reason?: string | null;
}

@Injectable({
  providedIn: 'root'
})
export class ManagerBookingService {
  private rest = inject(RestService);

  getList(input: GetManagerBookingsInputDto): Observable<PagedResultDto<ManagerBookingDto>> {
    return this.rest.request<GetManagerBookingsInputDto, PagedResultDto<ManagerBookingDto>>({
      method: 'GET',
      url: `/api/app/manager/bookings`,
      params: input
    });
  }

  get(id: string, hotelId: string): Observable<ManagerBookingDto> {
    return this.rest.request<void, ManagerBookingDto>({
      method: 'GET',
      url: `/api/app/manager/bookings/${id}`,
      params: { hotelId }
    });
  }

  getDirectBookingAvailability(
    hotelId: string,
    roomTypeId: string,
    checkInDate: string,
    checkOutDate: string
  ): Observable<DirectBookingAvailabilityDto> {
    return this.rest.request<void, DirectBookingAvailabilityDto>({
      method: 'GET',
      url: `/api/app/manager/bookings/direct-booking-availability`,
      params: { hotelId, roomTypeId, checkInDate, checkOutDate }
    });
  }

  createDirectBooking(input: CreateDirectBookingDto): Observable<ManagerBookingDto> {
    return this.rest.request<CreateDirectBookingDto, ManagerBookingDto>({
      method: 'POST',
      url: `/api/app/manager/bookings/direct-booking`,
      body: input
    });
  }

  confirm(id: string, hotelId: string): Observable<ManagerBookingDto> {
    return this.rest.request<void, ManagerBookingDto>({
      method: 'POST',
      url: `/api/app/manager/bookings/${id}/confirm`,
      params: { hotelId }
    });
  }

  reject(id: string, input: RejectBookingDto): Observable<ManagerBookingDto> {
    return this.rest.request<RejectBookingDto, ManagerBookingDto>({
      method: 'POST',
      url: `/api/app/manager/bookings/${id}/reject`,
      body: input
    });
  }

  markNoShow(id: string, input: MarkNoShowDto): Observable<NoShowResultDto> {
    return this.rest.request<MarkNoShowDto, NoShowResultDto>({
      method: 'POST',
      url: `/api/app/manager/bookings/${id}/mark-no-show`,
      body: input
    });
  }

  getAvailableRooms(id: string, hotelId: string): Observable<ManagerAvailableRoomDto[]> {
    return this.rest.request<void, ManagerAvailableRoomDto[]>({
      method: 'GET',
      url: `/api/app/manager/bookings/${id}/available-rooms`,
      params: { hotelId }
    });
  }

  reassignRoom(id: string, input: ManagerReassignRoomDto): Observable<ManagerBookingDto> {
    return this.rest.request<ManagerReassignRoomDto, ManagerBookingDto>({
      method: 'POST',
      url: `/api/app/manager/bookings/${id}/reassign-room`,
      body: input
    });
  }

  getStayAuditLogs(input: GetStayOperationAuditLogsInputDto): Observable<PagedResultDto<StayOperationAuditLogDto>> {
    return this.rest.request<GetStayOperationAuditLogsInputDto, PagedResultDto<StayOperationAuditLogDto>>({
      method: 'GET',
      url: `/api/app/manager/bookings/stay-audit-logs`,
      params: input
    });
  }
}
