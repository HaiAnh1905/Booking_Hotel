import { Injectable, inject } from '@angular/core';
import { RestService } from '@abp/ng.core';
import { Observable } from 'rxjs';
import {
  BookingStatus,
  FrontdeskAvailableRoomDto,
  PaymentStatus,
  RoomAssignmentStatus,
  FrontdeskRoomRackStatus,
} from './frontdesk.service';

export enum TimelineTurnoverStatus {
  Valid = 1,
  InsufficientBuffer = 2,
  DirectOverlap = 3,
}

export interface GetRoomTimelineInput {
  hotelId: string;
  fromDate: string;
  toDate: string;
  roomTypeId?: string;
  floor?: number;
  keyword?: string;
  includeCompleted?: boolean;
  includePendingUnassigned?: boolean;
}

export interface RoomTimelineRoomTypeOptionDto {
  id: string;
  name: string;
}

export interface RoomTimelineSummaryDto {
  totalRooms: number;
  activeBookingsInRange: number;
  unassignedBookingsCount: number;
  partiallyAssignedBookingsCount: number;
  bufferWarningCount: number;
  closureCount: number;
}

export interface RoomTimelineAssignmentBarDto {
  assignmentId: string;
  bookingId: string;
  bookingCode: string;
  guestFullName: string;
  guestPhone: string;
  roomTypeId?: string;
  roomTypeName: string;
  bookingStatus: BookingStatus;
  paymentStatus: PaymentStatus;
  roomAssignmentStatus: RoomAssignmentStatus;
  roomsCount: number;
  assignedRoomsCount: number;
  assignedRoomIds: string[];
  assignedRoomNumbers: string[];
  fromDate: string;
  toDate: string;
  plannedCheckInDateTime: string;
  plannedCheckOutDateTime: string;
  isActive: boolean;
  isHistoricalCompleted: boolean;
  isEarlyCheckIn?: boolean;
  hasClosureConflict: boolean;
  totalAmount: number;
  totalPaidAmount: number;
  outstandingAmount: number;
}

export interface RoomTimelineClosureBlockDto {
  closureId: string;
  closureType: number;
  status: number;
  reason: string;
  startDate: string;
  endDate?: string | null;
}

export interface RoomTimelineTurnoverGapDto {
  previousBookingId: string;
  previousBookingCode: string;
  previousCheckOutDateTime: string;
  nextBookingId: string;
  nextBookingCode: string;
  nextCheckInDateTime: string;
  gapMinutes: number;
  requiredBufferMinutes: number;
  status: TimelineTurnoverStatus;
}

export interface RoomTimelineRowDto {
  roomId: string;
  roomNumber: string;
  floor: number;
  building?: string;
  roomTypeId: string;
  roomTypeName: string;
  rackStatus: FrontdeskRoomRackStatus;
  occupancyStatus: number;
  operationalStatus: number;
  housekeepingStatus: number;
  assignments: RoomTimelineAssignmentBarDto[];
  closures: RoomTimelineClosureBlockDto[];
  turnoverGaps: RoomTimelineTurnoverGapDto[];
}

export interface RoomTimelineUnassignedBookingDto {
  bookingId: string;
  bookingCode: string;
  guestFullName: string;
  guestPhone: string;
  roomTypeId?: string;
  roomTypeName: string;
  roomsCount: number;
  assignedRoomsCount: number;
  assignedRoomIds: string[];
  assignedRoomNumbers: string[];
  checkInDate: string;
  checkOutDate: string;
  plannedCheckInDateTime: string;
  plannedCheckOutDateTime: string;
  bookingStatus: BookingStatus;
  roomAssignmentStatus: RoomAssignmentStatus;
}

export interface RoomTimelineDto {
  hotelId: string;
  hotelName: string;
  timeZoneId: string;
  standardCheckInTime: string;
  standardCheckOutTime: string;
  turnoverBufferMinutes: number;
  standardGapMinutes: number;
  canEditTurnoverBuffer: boolean;
  fromDate: string;
  toDate: string;
  hotelToday: string;
  roomTypes: RoomTimelineRoomTypeOptionDto[];
  floors: number[];
  summary: RoomTimelineSummaryDto;
  rooms: RoomTimelineRowDto[];
  unassignedBookings: RoomTimelineUnassignedBookingDto[];
}

export interface CheckTimelineTimeConflictInput {
  hotelId: string;
  bookingId: string;
  roomId?: string;
  proposedCheckInDateTime?: string;
  proposedCheckOutDateTime?: string;
}

export interface TimelineBookingConflictItemDto {
  roomId: string;
  roomNumber: string;
  conflictingBookingId: string;
  conflictingBookingCode: string;
  conflictingGuestName: string;
  conflictingGuestPhone: string;
  conflictingBookingStatus: BookingStatus;
  conflictingCheckInDateTime: string;
  conflictingCheckOutDateTime: string;
  direction: 'Next' | 'Previous' | 'Overlap';
  gapMinutes: number;
  shortfallMinutes: number;
  turnoverStatus: TimelineTurnoverStatus;
  canReassignConflictingBooking: boolean;
  suggestedAlternativeRooms: FrontdeskAvailableRoomDto[];
}

export interface TimelineClosureConflictItemDto {
  roomId: string;
  roomNumber: string;
  closureId: string;
  reason: string;
  startDate: string;
  endDate?: string | null;
}

export interface CheckTimelineTimeConflictResultDto {
  canAccommodate: boolean;
  turnoverBufferMinutes: number;
  currentCheckInDateTime: string;
  currentCheckOutDateTime: string;
  proposedCheckInDateTime: string;
  proposedCheckOutDateTime: string;
  bookingConflicts: TimelineBookingConflictItemDto[];
  closureConflicts: TimelineClosureConflictItemDto[];
}

export interface UpdateHotelTurnoverBufferInput {
  hotelId: string;
  turnoverBufferMinutes: number;
  confirmExceedStandardGap: boolean;
}

export interface HotelTurnoverBufferResultDto {
  hotelId: string;
  turnoverBufferMinutes: number;
  standardCheckInTime: string;
  standardCheckOutTime: string;
  standardGapMinutes: number;
  exceedsStandardGap: boolean;
}

@Injectable({ providedIn: 'root' })
export class FrontdeskTimelineService {
  private readonly rest = inject(RestService);
  private readonly apiName = 'Default';

  getTimeline(input: GetRoomTimelineInput): Observable<RoomTimelineDto> {
    const params: Record<string, any> = {
      hotelId: input.hotelId,
      fromDate: input.fromDate,
      toDate: input.toDate,
    };
    if (input.roomTypeId) params['roomTypeId'] = input.roomTypeId;
    if (input.floor !== undefined && input.floor !== null) params['floor'] = input.floor;
    if (input.keyword) params['keyword'] = input.keyword;
    if (input.includeCompleted !== undefined) params['includeCompleted'] = input.includeCompleted;
    if (input.includePendingUnassigned !== undefined) {
      params['includePendingUnassigned'] = input.includePendingUnassigned;
    }

    return this.rest.request<any, RoomTimelineDto>(
      {
        method: 'GET',
        url: '/api/app/frontdesk/room-timeline',
        params,
      },
      { apiName: this.apiName }
    );
  }

  checkTimeConflict(
    input: CheckTimelineTimeConflictInput
  ): Observable<CheckTimelineTimeConflictResultDto> {
    return this.rest.request<CheckTimelineTimeConflictInput, CheckTimelineTimeConflictResultDto>(
      {
        method: 'POST',
        url: '/api/app/frontdesk/room-timeline/check-time-conflict',
        body: input,
      },
      { apiName: this.apiName }
    );
  }

  updateTurnoverBuffer(
    input: UpdateHotelTurnoverBufferInput
  ): Observable<HotelTurnoverBufferResultDto> {
    return this.rest.request<UpdateHotelTurnoverBufferInput, HotelTurnoverBufferResultDto>(
      {
        method: 'PUT',
        url: '/api/app/frontdesk/room-timeline/turnover-buffer',
        body: input,
      },
      { apiName: this.apiName }
    );
  }
}
