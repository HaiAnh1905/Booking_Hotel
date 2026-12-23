import { Injectable, inject } from '@angular/core';
import { PagedResultDto, RestService } from '@abp/ng.core';
import { Observable } from 'rxjs';

export enum BookingStatus {
  PendingConfirmation = 1,
  Confirmed = 2,
  CheckedIn = 3,
  Completed = 4,
  Rejected = 5,
  Cancelled = 6,
  NoShow = 7,
  PendingPayment = 8,
}

export enum FrontdeskPaymentMethod {
  VnPay = 1,
  SimulatedOnline = 2,
  Cash = 3,
  BankTransfer = 4,
  CardPos = 5,
}

export enum FrontdeskPaymentTxStatus {
  Pending = 1,
  Succeeded = 2,
  Failed = 3,
  Cancelled = 4,
  Refunded = 5,
}

export enum StayOperationAuditActionType {
  PreviewExtendStay = 1,
  ConfirmExtendStay = 2,
  SelectAlternativeRatePlan = 3,
  CheckoutWithOutstandingBalance = 4,
  AssignRooms = 5,
  ReassignRoom = 6,
  EarlyCheckIn = 7,
  EarlyCheckInFeeWaived = 8,
}

export enum EarlyCheckInFeeType {
  Free = 0,
  PercentageOfFirstNight = 1,
  FixedPerRoom = 2,
}

export enum FrontdeskCheckInMode {
  Standard = 0,
  EarlyCheckIn = 1,
}

export enum EarlyCheckInBlockReason {
  None = 0,
  BeforeArrivalDate = 1,
  AfterCheckOutDate = 2,
  InvalidBookingStatus = 3,
  PolicyDisabled = 4,
  BeforeEarliestAllowedTime = 5,
  NoMatchingFeeTier = 6,
  InsufficientCleanRooms = 7,
}

export enum CheckInRoomUnavailabilityReason {
  None = 0,
  RoomInactiveOrClosed = 1,
  RoomOccupied = 2,
  RoomNotClean = 3,
  RoomClosureOverlap = 4,
  SameDayBookingConflict = 5,
  RoomTypeMismatch = 6,
}

export interface EarlyCheckInFeeTierDto {
  fromTime: string;
  toTime: string;
  feeType: EarlyCheckInFeeType;
  feeValue: number;
}

export interface PreviewFrontdeskCheckInInputDto {
  hotelId: string;
  roomIds?: string[];
}

export interface CheckInRoomCandidateDto {
  roomId: string;
  roomNumber: string;
  floor: number;
  building?: string | null;
  roomTypeId: string;
  roomTypeName: string;
  operationalStatus: number;
  occupancyStatus: number;
  housekeepingStatus: number;
  isAssignedToThisBooking: boolean;
  isEligibleForCheckIn: boolean;
  unavailabilityReason: CheckInRoomUnavailabilityReason;
  conflictingBookingCode?: string | null;
  conflictingGuestName?: string | null;
  conflictingPlannedCheckOutTime?: string | null;
}

export interface EarlyCheckInApprovalTicketSummaryDto {
  id: string;
  status: number;
  amount?: number | null;
  reason: string;
  requestedByStaffName: string;
  reviewedByManagerName?: string | null;
  reviewedAt?: string | null;
  rejectionReason?: string | null;
  creationTime: string;
}

export interface PreviewFrontdeskCheckInResultDto {
  bookingId: string;
  bookingCode: string;
  hotelTimeZoneId: string;
  hotelNow: string;
  standardCheckInTime: string;
  earliestAllowedCheckInTime: string;
  allowEarlyCheckIn: boolean;
  checkInMode: FrontdeskCheckInMode;
  isEarlyCheckIn: boolean;
  earlyCheckInMinutes: number;
  canProceed: boolean;
  blockReason: EarlyCheckInBlockReason;
  policyTiers: EarlyCheckInFeeTierDto[];
  matchedTier?: EarlyCheckInFeeTierDto | null;
  roomsCount: number;
  firstNightUnitPrice: number;
  feePerRoom: number;
  calculatedEarlyCheckInFee: number;
  effectiveEarlyCheckInFee: number;
  currentTotalAmount: number;
  projectedTotalAmount: number;
  totalPaidAmount: number;
  currentOutstandingAmount: number;
  projectedOutstandingAmount: number;
  projectedPaymentStatus: PaymentStatus;
  canWaiveEarlyCheckInFee: boolean;
  hasApprovedWaiverTicket: boolean;
  approvalTicket?: EarlyCheckInApprovalTicketSummaryDto | null;
  eligibleRoomCount: number;
  roomCandidates: CheckInRoomCandidateDto[];
}

export enum ExtendStayRatePlanIssueReason {
  None = 0,
  MissingOriginalRatePlan = 1,
  RatePlanDeleted = 2,
  RatePlanInactive = 3,
  ClosedToDeparture = 4,
}

export interface FrontdeskPaymentTransactionDto {
  id: string;
  bookingId: string;
  transactionCode: string;
  channel: number;
  method: FrontdeskPaymentMethod;
  amount: number;
  currency: string;
  status: FrontdeskPaymentTxStatus;
  gatewayTransactionNo?: string | null;
  gatewayResponseCode?: string | null;
  gatewayBankCode?: string | null;
  referenceCode?: string | null;
  notes?: string | null;
  paidAt?: string | null;
  processedByUserName?: string | null;
  creationTime: string;
}

export interface MarkFrontdeskBookingPaidDto {
  hotelId: string;
  method: FrontdeskPaymentMethod;
  amount?: number | null;
  referenceCode?: string | null;
  notes?: string | null;
  includePendingLateCheckOutFee?: boolean;
}

export interface PreviewExtendStayInputDto {
  hotelId: string;
  newCheckOutDate: string;
  selectedRatePlanId?: string | null;
  useStandardBaseRate?: boolean;
}

export interface ConfirmExtendStayInputDto {
  hotelId: string;
  expectedCurrentCheckOutDate: string;
  newCheckOutDate: string;
  selectedRatePlanId?: string | null;
  useStandardBaseRate?: boolean;
  expectedAdditionalAmount: number;
  guestAgreedToNewCharges: boolean;
  notes?: string | null;
}

export interface ExtendStayDailyPriceDto {
  date: string;
  unitPrice: number;
  roomsCount: number;
  lineTotal: number;
}

export interface ExtendStayRatePlanOptionDto {
  ratePlanId?: string | null;
  ratePlanCode: string;
  ratePlanName: string;
  description: string;
  isStandardBaseRate: boolean;
  isAlternative: boolean;
  includesBreakfast: boolean;
  isRefundable: boolean;
  cancellationCutoffHours: number;
  paymentPolicy: number;
  dailyPrices: ExtendStayDailyPriceDto[];
  subTotalAmount: number;
  applicableFees: number;
  applicableDiscounts: number;
  additionalAmount: number;
}

export interface ExtendStayRoomBookingConflictDto {
  roomId: string;
  roomNumber: string;
  conflictingBookingId: string;
  conflictingBookingCode: string;
  conflictingGuestName: string;
  conflictingBookingStatus: BookingStatus;
  checkInDate: string;
  checkOutDate: string;
  conflictStartDate: string;
  conflictEndDate: string;
}

export interface ExtendStayRoomClosureConflictDto {
  roomId: string;
  roomNumber: string;
  closureId: string;
  closureType: number;
  reason: string;
  startDate: string;
  endDate?: string | null;
}

export interface ExtendStayRoomUnavailableIssueDto {
  roomId: string;
  roomNumber: string;
  operationalStatus: number;
  occupancyStatus: number;
  reason: string;
}

export interface ExtendStayInventoryShortageDayDto {
  date: string;
  availableRooms: number;
  requiredRooms: number;
}

export interface PreviewExtendStayResultDto {
  bookingId: string;
  bookingCode: string;
  hotelTimeZoneId: string;
  currentCheckOutDate: string;
  newCheckOutDate: string;
  addedNights: number;
  roomsCount: number;
  roomTypeId?: string | null;
  roomTypeName: string;
  assignedRoomNumbers: string[];
  canConfirm: boolean;
  hasConflicts: boolean;
  physicalRoomBookingConflicts: ExtendStayRoomBookingConflictDto[];
  roomClosureConflicts: ExtendStayRoomClosureConflictDto[];
  physicalRoomUnavailableIssues: ExtendStayRoomUnavailableIssueDto[];
  inventoryShortageDays: ExtendStayInventoryShortageDayDto[];
  isOriginalRatePlanValid: boolean;
  originalRatePlanIssueReason: ExtendStayRatePlanIssueReason;
  requiresAlternativeRatePlanSelection: boolean;
  appliedRatePlan?: ExtendStayRatePlanOptionDto | null;
  alternativeRatePlans: ExtendStayRatePlanOptionDto[];
  dailyPrices: ExtendStayDailyPriceDto[];
  subTotalAmount: number;
  applicableFees: number;
  applicableDiscounts: number;
  additionalAmount: number;
  currentTotalAmount: number;
  projectedTotalAmount: number;
  totalPaidAmount: number;
  currentOutstandingAmount: number;
  projectedOutstandingAmount: number;
  projectedPaymentStatus: PaymentStatus;
}

export interface BookingStayExtensionDto {
  id: string;
  bookingId: string;
  hotelId: string;
  previousCheckOutDate: string;
  newCheckOutDate: string;
  addedNights: number;
  roomsCount: number;
  previousRatePlanId?: string | null;
  appliedRatePlanId?: string | null;
  ratePlanCodeSnapshot: string;
  ratePlanNameSnapshot: string;
  isAlternativeRatePlan: boolean;
  dailyBreakdown: ExtendStayDailyPriceDto[];
  previousTotalAmount: number;
  additionalAmount: number;
  newTotalAmount: number;
  notes?: string | null;
  processedByUserId?: string | null;
  processedByUserName?: string | null;
  creationTime: string;
}

export interface StayOperationAuditLogDto {
  id: string;
  hotelId: string;
  bookingId: string;
  bookingCode: string;
  actionType: StayOperationAuditActionType;
  actorUserId: string;
  actorUserName: string;
  actionTime: string;
  beforeValueJson?: string | null;
  afterValueJson?: string | null;
  reason?: string | null;
}

export enum PaymentStatus {
  Unpaid = 1,
  PartiallyPaid = 2,
  Paid = 3,
  Refunded = 4,
}

export enum RoomAssignmentStatus {
  Unassigned = 1,
  Assigned = 2,
  PartiallyAssigned = 3,
}

export enum FrontdeskRoomRackStatus {
  Ready = 1,
  Reserved = 2,
  Occupied = 3,
  NotReady = 4,
  Unavailable = 5,
}

export interface FrontdeskQuickBookingItemDto {
  bookingId: string;
  bookingCode: string;
  guestFullName: string;
  guestPhone: string;
  roomTypeName: string;
  assignedRoomId?: string | null;
  assignedRoomNumber?: string | null;
  checkInDate: string;
  checkOutDate: string;
  bookingStatus: BookingStatus;
  roomAssignmentStatus: RoomAssignmentStatus;
  isIdentityVerified: boolean;
}

export interface FrontdeskDashboardDto {
  hotelId: string;
  hotelName: string;
  hotelCode: string;
  businessDate: string;
  totalActiveBookings: number;
  pendingConfirmationCount: number;
  expectedArrivalsTodayCount: number;
  inHouseGuestsCount: number;
  expectedDeparturesTodayCount: number;
  todayArrivals: FrontdeskQuickBookingItemDto[];
  todayDepartures: FrontdeskQuickBookingItemDto[];
  pendingBookings: FrontdeskQuickBookingItemDto[];
}

export interface FrontdeskRoomBookingSummaryDto {
  bookingId: string;
  bookingCode: string;
  guestFullName: string;
  guestPhone: string;
  checkInDate: string;
  checkOutDate: string;
  bookingStatus: BookingStatus;
  paymentStatus: PaymentStatus;
  totalAmount: number;
  depositAmount: number;
  totalPaidAmount: number;
  outstandingAmount: number;
  roomsCount?: number;
  guestCount: number;
  isIdentityVerified: boolean;
}

export interface FrontdeskRoomRackItemDto {
  roomId: string;
  roomNumber: string;
  floor: number;
  building?: string | null;
  roomTypeId: string;
  roomTypeName: string;
  capacity: number;
  maxOccupancy: number;
  sizeSquareMeters: number;
  bedType?: string | null;
  description?: string | null;
  rackStatus: FrontdeskRoomRackStatus;
  occupancyStatus: number;
  operationalStatus: number;
  isReadyForCheckIn: boolean;
  unavailableReason?: string | null;
  currentBooking?: FrontdeskRoomBookingSummaryDto | null;
}

export interface FrontdeskRoomRackDto {
  hotelId: string;
  totalRooms: number;
  readyCount: number;
  reservedCount: number;
  occupiedCount: number;
  notReadyCount: number;
  unavailableCount: number;
  floors: number[];
  rooms: FrontdeskRoomRackItemDto[];
}

export interface FrontdeskEmergencyCloseRoomInputDto {
  hotelId: string;
  roomId: string;
  reason: string;
  incidentDescription: string;
  estimatedRecoveryTime?: string | null;
  alternativeRoomId?: string | null;
}

export interface FrontdeskEmergencyCloseRoomResultDto {
  closureId: string;
  roomId: string;
  roomNumber: string;
  affectedBookingsCount: number;
  reassignedImmediately: boolean;
  reassignedToRoomNumber?: string | null;
  reassignedBookingCode?: string | null;
  isCustomerNotified: boolean;
}

export interface FrontdeskReopenRoomInputDto {
  hotelId: string;
  roomId: string;
  recoveryNote?: string | null;
}

export interface FrontdeskReopenRoomResultDto {
  roomId: string;
  roomNumber: string;
  resolvedClosuresCount: number;
  rackStatus: FrontdeskRoomRackStatus;
}

export interface GetFrontdeskRoomRackInput {
  hotelId: string;
  floor?: number | null;
  roomTypeId?: string | null;
  rackStatus?: FrontdeskRoomRackStatus | null;
  search?: string | null;
}

export interface GetFrontdeskReservationsInput {
  hotelId: string;
  keyword?: string | null;
  bookingStatus?: BookingStatus | null;
  roomAssignmentStatus?: RoomAssignmentStatus | null;
  fromDate?: string | null;
  toDate?: string | null;
  arrivalTodayOnly?: boolean | null;
  departureTodayOnly?: boolean | null;
  skipCount?: number;
  maxResultCount?: number;
}

export interface FrontdeskAssignedRoomItemDto {
  roomId: string;
  roomNumber: string;
  floor: number;
  isReadyForCheckIn: boolean;
  plannedCheckInDateTime: string;
  plannedCheckOutDateTime: string;
}

export interface FrontdeskReservationListItemDto {
  id: string;
  hotelId: string;
  bookingCode: string;
  guestFullName: string;
  guestPhone: string;
  guestEmail: string;
  guestIdentityNumberMasked: string;
  isIdentityVerified: boolean;
  roomTypeId?: string | null;
  roomTypeName: string;
  assignedRoomId?: string | null;
  assignedRoomNumber?: string | null;
  assignedRoomIds?: string[];
  assignedRoomNumbers?: string[];
  assignedRooms?: FrontdeskAssignedRoomItemDto[];
  assignedRoomFloor?: number | null;
  assignedRoomIsReady: boolean;
  roomsCount?: number;
  checkInDate: string;
  checkOutDate: string;
  plannedCheckInDateTime?: string | null;
  plannedCheckOutDateTime?: string | null;
  actualCheckInTime?: string | null;
  actualCheckOutTime?: string | null;
  bookingStatus: BookingStatus;
  paymentStatus: PaymentStatus;
  roomAssignmentStatus: RoomAssignmentStatus;
  totalAmount: number;
  depositAmount: number;
  totalPaidAmount: number;
  outstandingAmount: number;
  isEarlyCheckIn?: boolean;
  earlyCheckInMinutes?: number;
  earlyCheckInFee?: number;
  earlyCheckInWaived?: boolean;
  creationTime: string;
}

export interface FrontdeskBookingRoomGuestDto {
  roomIndex: number;
  guestFullName: string;
  guestNationality?: string | null;
  guestContactInfo?: string | null;
  isSameAsBooker: boolean;
}

export enum FrontdeskCheckOutMode {
  Standard = 0,
  EarlyCheckOut = 1,
  LateCheckOut = 2,
}

export enum LateCheckOutFeeType {
  Free = 0,
  PercentageOfLastNight = 1,
  FixedPerRoom = 2,
}

export enum EarlyCheckOutPenaltyType {
  Free = 0,
  PercentageOfUnusedNights = 1,
  OneUnusedNight = 2,
}

export enum BookingRefundStatus {
  None = 0,
  PendingRefund = 1,
  Refunded = 2,
}

export enum FrontdeskStayAlertType {
  OverdueCheckOut = 1,
  UpcomingCheckOut = 2,
  NoShowRisk = 3,
}

export enum FrontdeskStayAlertSeverity {
  Info = 0,
  Warning = 1,
  High = 2,
  Critical = 3,
}

export interface CheckOutApprovalTicketSummaryDto {
  ticketId: string;
  ticketType: number;
  status: number;
  amount: number;
  reason: string;
  reviewedByManagerName?: string | null;
  reviewedAt?: string | null;
  rejectionReason?: string | null;
}

export interface FrontdeskCheckOutPreviewDto {
  bookingId: string;
  bookingCode: string;
  mode: FrontdeskCheckOutMode;
  hotelNow: string;
  standardCheckOutTime: string;
  effectiveCheckOutDeadline: string;
  graceMinutes: number;
  overdueMinutes: number;
  overdueDays: number;
  roomsCount: number;
  originalCheckOutDate: string;
  effectiveCheckOutDate: string;
  stayedNights: number;
  releasedNights: number;
  isNonRefundableRatePlan: boolean;
  stayedNightsAmount: number;
  unusedNightsAmount: number;
  earlyCheckInFee: number;
  calculatedEarlyCheckOutPenalty: number;
  existingLateCheckOutFee: number;
  calculatedLateCheckOutTotalFee: number;
  calculatedLateCheckOutDeltaFee: number;
  currentTotalAmount: number;
  projectedTotalAmount: number;
  totalPaidAmount: number;
  projectedOutstandingAmount: number;
  projectedRefundDueAmount: number;
  canWaiveFeeOrPenalty: boolean;
  canCheckoutWithOutstandingBalance: boolean;
  latestApprovalTicket?: CheckOutApprovalTicketSummaryDto | null;
  linkedGroupBookings?: LinkedStayBookingSummaryDto[];
}

export interface LateCheckOutReplacementRoomDto {
  roomId: string;
  roomNumber: string;
  floor: string;
  housekeepingStatus: string;
}

export interface LateCheckOutRoomConflictDto {
  roomId: string;
  roomNumber: string;
  conflictType: 'NextBooking' | 'RoomClosure' | string;
  nextBookingId?: string | null;
  nextBookingCode?: string | null;
  nextGuestFullName?: string | null;
  nextPlannedCheckInDateTime?: string | null;
  closureReason?: string | null;
  replacementRooms: LateCheckOutReplacementRoomDto[];
}

export interface FrontdeskLateCheckOutPreviewDto {
  bookingId: string;
  canApprove: boolean;
  blockReason?: string | null;
  requestedCheckOutDateTime: string;
  standardCheckOutTime: string;
  latestAllowedCheckOutTime: string;
  allowLateCheckOut: boolean;
  turnoverBufferMinutes: number;
  lastNightUnitRate: number;
  roomsCount: number;
  existingLateCheckOutFee: number;
  calculatedTotalLateCheckOutFee: number;
  calculatedDeltaFee: number;
  projectedTotalAmount: number;
  projectedOutstandingAmount: number;
  canWaiveFee: boolean;
  canCancelExistingLateCheckOut: boolean;
  approvedLateCheckOutTime?: string | null;
  latestApprovalTicket?: CheckOutApprovalTicketSummaryDto | null;
  conflicts: LateCheckOutRoomConflictDto[];
}

export interface FrontdeskApproveLateCheckOutInputDto {
  requestedCheckOutTime: string;
  expectedDeltaFee: number;
  guestConfirmedFee: boolean;
  waiveFee: boolean;
  waiveReason?: string | null;
}

export interface ConfirmEarlyCheckOutRefundInputDto {
  refundMethod: string;
  notes?: string | null;
}

export interface FrontdeskStayAlertItemDto {
  bookingId: string;
  bookingCode: string;
  guestFullName: string;
  guestPhone: string;
  roomNumbers: string[];
  alertType: FrontdeskStayAlertType;
  severity: FrontdeskStayAlertSeverity;
  deadlineDateTime: string;
  minutesDelta: number;
  hasSameDayNextBooking: boolean;
  nextBookingCode?: string | null;
  hasApprovedLateCheckOut: boolean;
}

export interface FrontdeskStayAlertsDto {
  hotelId: string;
  hotelNow: string;
  totalCount: number;
  criticalCount: number;
  overdueCount: number;
  upcomingCount: number;
  noShowRiskCount: number;
  items: FrontdeskStayAlertItemDto[];
}

export interface FrontdeskReservationDetailDto extends FrontdeskReservationListItemDto {
  guestId?: string | null;
  guestKey: string;
  isBookingForSomeoneElse?: boolean;
  bookerFullName?: string | null;
  bookerPhone?: string | null;
  bookerEmail?: string | null;
  roomGuests?: FrontdeskBookingRoomGuestDto[];
  specialRequests?: string | null;
  frontdeskNotes?: string | null;
  cancellationReason?: string | null;
  isRefundable?: boolean;
  cancellationCutoffHours?: number;
  cancellationPolicyOutcome?: 'FreeUnpaid' | 'Refundable' | 'PastCutoff' | 'NonRefundable' | string;
  estimatedCancellationRefundAmount?: number;
  cancellationRefundDueAmount?: number;
  cancellationRefundStatus?: BookingRefundStatus;
  cancellationRefundedAt?: string | null;
  cancellationRefundedByUserName?: string | null;
  cancellationRefundMethod?: string | null;
  cancellationRefundNotes?: string | null;
  rejectionReason?: string | null;
  outstandingCheckoutReason?: string | null;
  outstandingCheckoutApprovedByUserName?: string | null;
  outstandingCheckoutTime?: string | null;
  outstandingAmountAtCheckout?: number | null;
  canCheckoutWithOutstandingBalance?: boolean;
  earlyCheckInOriginalFee?: number;
  earlyCheckInWaivedReason?: string | null;
  earlyCheckInWaivedByUserName?: string | null;
  earlyCheckInApprovalTicketId?: string | null;
  isEarlyCheckOut?: boolean;
  originalCheckOutDate?: string | null;
  earlyCheckOutReleasedNights?: number;
  earlyCheckOutPenaltyAmount?: number;
  earlyCheckOutOriginalPenaltyAmount?: number;
  earlyCheckOutPenaltyWaived?: boolean;
  earlyCheckOutPenaltyWaivedReason?: string | null;
  earlyCheckOutPenaltyWaivedByUserName?: string | null;
  earlyCheckOutApprovalTicketId?: string | null;
  earlyCheckOutRefundDueAmount?: number;
  earlyCheckOutRefundStatus?: BookingRefundStatus;
  earlyCheckOutRefundedAt?: string | null;
  earlyCheckOutRefundedByUserName?: string | null;
  earlyCheckOutRefundMethod?: string | null;
  earlyCheckOutRefundNotes?: string | null;
  isLateCheckOut?: boolean;
  approvedLateCheckOutTime?: string | null;
  lateCheckOutMinutes?: number;
  lateCheckOutFee?: number;
  lateCheckOutOriginalFee?: number;
  lateCheckOutWaived?: boolean;
  lateCheckOutWaivedReason?: string | null;
  lateCheckOutWaivedByUserName?: string | null;
  lateCheckOutApprovalTicketId?: string | null;
  lastModificationTime?: string | null;
  paymentTransactions?: FrontdeskPaymentTransactionDto[];
  stayExtensions?: BookingStayExtensionDto[];
  stayAuditLogs?: StayOperationAuditLogDto[];
  parentBookingId?: string | null;
  parentBookingCode?: string | null;
  linkedBookings?: LinkedStayBookingSummaryDto[];
  roomAdditions?: BookingRoomAdditionDto[];
}

export interface FrontdeskAvailableRoomDto {
  roomId: string;
  roomNumber: string;
  floor: number;
  building?: string | null;
  roomTypeId: string;
  roomTypeName: string;
  occupancyStatus?: number;
  housekeepingStatus?: number;
  isReadyForImmediateCheckIn?: boolean;
  isCurrentlyAssignedToThisBooking?: boolean;
}

export interface AssignFrontdeskRoomsDto {
  hotelId: string;
  roomIds: string[];
  reason?: string | null;
}

export interface ReassignFrontdeskRoomDto {
  hotelId: string;
  fromRoomId: string;
  toRoomId: string;
  reason?: string | null;
}

export interface UpdateFrontdeskReservationDto {
  hotelId: string;
  guestFullName: string;
  guestPhone: string;
  guestEmail?: string | null;
  specialRequests?: string | null;
  frontdeskNotes?: string | null;
}

export interface FrontdeskCheckInDto {
  hotelId: string;
  roomId?: string | null;
  roomIds?: string[];
  guestFullName: string;
  guestPhone: string;
  guestEmail?: string | null;
  identityNumber: string;
  frontdeskNotes?: string | null;
  expectedEarlyCheckInFee?: number | null;
  guestAgreedToEarlyCheckInFee?: boolean;
  waiveEarlyCheckInFee?: boolean;
  earlyCheckInWaiveReason?: string | null;
  approvalTicketId?: string | null;
}

export interface FrontdeskCheckOutDto {
  hotelId: string;
  frontdeskNotes?: string | null;
  allowWithOutstandingBalance?: boolean;
  outstandingBalanceReason?: string | null;
  expectedFeeOrPenaltyAmount?: number | null;
  expectedProjectedTotalAmount?: number | null;
  guestConfirmedFeeOrPenalty?: boolean;
  waiveFeeOrPenalty?: boolean;
  waiveReason?: string | null;
  approvalTicketId?: string | null;
}

export interface GetFrontdeskGuestsInput {
  hotelId: string;
  keyword?: string | null;
  skipCount?: number;
  maxResultCount?: number;
}

export interface FrontdeskGuestListItemDto {
  guestKey: string;
  guestId?: string | null;
  fullName: string;
  phoneNumber: string;
  email: string;
  identityNumberMasked: string;
  isIdentityVerified: boolean;
  totalBookingsCount: number;
  activeBookingsCount: number;
  lastCheckInDate?: string | null;
}

export interface FrontdeskGuestBookingItemDto {
  bookingId: string;
  bookingCode: string;
  roomTypeName: string;
  assignedRoomNumber?: string | null;
  checkInDate: string;
  checkOutDate: string;
  actualCheckInTime?: string | null;
  actualCheckOutTime?: string | null;
  bookingStatus: BookingStatus;
  paymentStatus: PaymentStatus;
  totalAmount: number;
}

export interface FrontdeskGuestDetailDto extends FrontdeskGuestListItemDto {
  bookings: FrontdeskGuestBookingItemDto[];
}

export interface UpdateFrontdeskGuestDto {
  hotelId: string;
  fullName: string;
  phoneNumber: string;
  email?: string | null;
  identityNumber?: string | null;
}

export interface FrontdeskNoShowPreviewDto {
  bookingId: string;
  bookingCode: string;
  bookingStatus: number;
  canMarkNoShow: boolean;
  blockReason?: string;
  isBeforeCutoff: boolean;
  effectiveCutoffLocal: string;
  isLateArrivalGuaranteed: boolean;
  lateArrivalHoldUntil?: string;
  ratePlanName: string;
  isRefundable: boolean;
  totalAmount: number;
  totalPaidAmount: number;
  estimatedPenaltyAmount: number;
  estimatedRefundDueAmount: number;
  assignedRoomNumbersToRelease: string[];
}

export interface SetLateArrivalHoldInput {
  hotelId: string;
  isLateArrivalGuaranteed: boolean;
  holdUntil?: string;
  notes?: string;
}

export interface ReinstateNoShowPreviewDto {
  bookingId: string;
  bookingCode: string;
  roomTypeName: string;
  roomsCount: number;
  originalCheckInDate: string;
  originalCheckOutDate: string;
  remainingFromDate: string;
  remainingToDate: string;
  isAvailable: boolean;
  availableRoomCount: number;
  canReinstateDirectly: boolean;
  hasPendingApprovalTicket: boolean;
  unavailableReason?: string;
}

export interface ReinstateNoShowResultDto {
  requiresApproval: boolean;
  approvalTicketId?: string;
  reinstated: boolean;
  bookingStatus: number;
}

@Injectable({ providedIn: 'root' })
export class FrontdeskService {
  private rest = inject(RestService);

  getDashboardOverview(hotelId: string): Observable<FrontdeskDashboardDto> {
    return this.rest.request<void, FrontdeskDashboardDto>({
      method: 'GET',
      url: '/api/app/frontdesk/dashboard/overview',
      params: { hotelId },
    });
  }

  getRoomRack(input: GetFrontdeskRoomRackInput): Observable<FrontdeskRoomRackDto> {
    const params: Record<string, any> = { hotelId: input.hotelId };
    if (input.floor !== null && input.floor !== undefined) params['floor'] = input.floor;
    if (input.roomTypeId) params['roomTypeId'] = input.roomTypeId;
    if (input.rackStatus !== null && input.rackStatus !== undefined) params['rackStatus'] = input.rackStatus;
    if (input.search?.trim()) params['search'] = input.search.trim();

    return this.rest.request<void, FrontdeskRoomRackDto>({
      method: 'GET',
      url: '/api/app/frontdesk/room-rack',
      params,
    });
  }

  emergencyCloseRoom(
    input: FrontdeskEmergencyCloseRoomInputDto
  ): Observable<FrontdeskEmergencyCloseRoomResultDto> {
    return this.rest.request<
      FrontdeskEmergencyCloseRoomInputDto,
      FrontdeskEmergencyCloseRoomResultDto
    >({
      method: 'POST',
      url: '/api/app/frontdesk/room-rack/emergency-closure',
      body: input,
    });
  }

  reopenRoom(
    input: FrontdeskReopenRoomInputDto
  ): Observable<FrontdeskReopenRoomResultDto> {
    return this.rest.request<
      FrontdeskReopenRoomInputDto,
      FrontdeskReopenRoomResultDto
    >({
      method: 'POST',
      url: '/api/app/frontdesk/room-rack/reopen',
      body: input,
    });
  }

  getReservations(input: GetFrontdeskReservationsInput): Observable<PagedResultDto<FrontdeskReservationListItemDto>> {
    const params: Record<string, any> = {
      hotelId: input.hotelId,
      skipCount: input.skipCount ?? 0,
      maxResultCount: input.maxResultCount ?? 20,
    };
    if (input.keyword?.trim()) params['keyword'] = input.keyword.trim();
    if (input.bookingStatus !== null && input.bookingStatus !== undefined) params['bookingStatus'] = input.bookingStatus;
    if (input.roomAssignmentStatus !== null && input.roomAssignmentStatus !== undefined) {
      params['roomAssignmentStatus'] = input.roomAssignmentStatus;
    }
    if (input.fromDate) params['fromDate'] = input.fromDate;
    if (input.toDate) params['toDate'] = input.toDate;
    if (input.arrivalTodayOnly) params['arrivalTodayOnly'] = true;
    if (input.departureTodayOnly) params['departureTodayOnly'] = true;

    return this.rest.request<void, PagedResultDto<FrontdeskReservationListItemDto>>({
      method: 'GET',
      url: '/api/app/frontdesk/reservations',
      params,
    });
  }

  getReservation(id: string, hotelId: string): Observable<FrontdeskReservationDetailDto> {
    return this.rest.request<void, FrontdeskReservationDetailDto>({
      method: 'GET',
      url: `/api/app/frontdesk/reservations/${id}`,
      params: { hotelId },
    });
  }

  getAvailableRooms(
    id: string,
    hotelId: string,
    forCheckIn?: boolean,
    excludeRoomId?: string
  ): Observable<FrontdeskAvailableRoomDto[]> {
    const params: Record<string, any> = { hotelId };
    if (forCheckIn !== undefined) params['forCheckIn'] = forCheckIn;
    if (excludeRoomId) params['excludeRoomId'] = excludeRoomId;
    return this.rest.request<void, FrontdeskAvailableRoomDto[]>({
      method: 'GET',
      url: `/api/app/frontdesk/reservations/${id}/available-rooms`,
      params,
    });
  }

  confirmReservation(id: string, hotelId: string): Observable<FrontdeskReservationDetailDto> {
    return this.rest.request<{ hotelId: string }, FrontdeskReservationDetailDto>({
      method: 'POST',
      url: `/api/app/frontdesk/reservations/${id}/confirm`,
      body: { hotelId },
    });
  }

  assignRoom(id: string, hotelId: string, roomId: string): Observable<FrontdeskReservationDetailDto> {
    return this.rest.request<{ hotelId: string; roomId: string }, FrontdeskReservationDetailDto>({
      method: 'POST',
      url: `/api/app/frontdesk/reservations/${id}/assign-room`,
      body: { hotelId, roomId },
    });
  }

  assignRooms(id: string, input: AssignFrontdeskRoomsDto): Observable<FrontdeskReservationDetailDto> {
    return this.rest.request<AssignFrontdeskRoomsDto, FrontdeskReservationDetailDto>({
      method: 'POST',
      url: `/api/app/frontdesk/reservations/${id}/assign-rooms`,
      body: input,
    });
  }

  reassignRoom(id: string, input: ReassignFrontdeskRoomDto): Observable<FrontdeskReservationDetailDto> {
    return this.rest.request<ReassignFrontdeskRoomDto, FrontdeskReservationDetailDto>({
      method: 'POST',
      url: `/api/app/frontdesk/reservations/${id}/reassign-room`,
      body: input,
    });
  }

  updateReservation(id: string, input: UpdateFrontdeskReservationDto): Observable<FrontdeskReservationDetailDto> {
    return this.rest.request<UpdateFrontdeskReservationDto, FrontdeskReservationDetailDto>({
      method: 'PUT',
      url: `/api/app/frontdesk/reservations/${id}`,
      body: input,
    });
  }

  cancelReservation(id: string, hotelId: string, reason: string): Observable<FrontdeskReservationDetailDto> {
    return this.rest.request<{ hotelId: string; reason: string }, FrontdeskReservationDetailDto>({
      method: 'POST',
      url: `/api/app/frontdesk/reservations/${id}/cancel`,
      body: { hotelId, reason },
    });
  }

  markNoShow(id: string, hotelId: string, reason?: string): Observable<FrontdeskReservationDetailDto> {
    return this.rest.request<{ hotelId: string; reason?: string }, FrontdeskReservationDetailDto>({
      method: 'POST',
      url: `/api/app/frontdesk/reservations/${id}/mark-no-show`,
      body: { hotelId, reason },
    });
  }

  previewNoShow(id: string, hotelId: string): Observable<FrontdeskNoShowPreviewDto> {
    return this.rest.request<void, FrontdeskNoShowPreviewDto>({
      method: 'GET',
      url: `/api/app/frontdesk/reservations/${id}/noshow-preview`,
      params: { hotelId },
    });
  }

  setLateArrivalHold(id: string, input: SetLateArrivalHoldInput): Observable<FrontdeskReservationDetailDto> {
    return this.rest.request<SetLateArrivalHoldInput, FrontdeskReservationDetailDto>({
      method: 'POST',
      url: `/api/app/frontdesk/reservations/${id}/late-arrival-hold`,
      body: input,
    });
  }

  previewReinstateNoShow(id: string, hotelId: string): Observable<ReinstateNoShowPreviewDto> {
    return this.rest.request<void, ReinstateNoShowPreviewDto>({
      method: 'GET',
      url: `/api/app/frontdesk/reservations/${id}/reinstate-preview`,
      params: { hotelId },
    });
  }

  reinstateNoShow(id: string, hotelId: string, reason: string): Observable<ReinstateNoShowResultDto> {
    return this.rest.request<{ hotelId: string; reason: string }, ReinstateNoShowResultDto>({
      method: 'POST',
      url: `/api/app/frontdesk/reservations/${id}/reinstate-noshow`,
      body: { hotelId, reason },
    });
  }

  markPaid(id: string, input: MarkFrontdeskBookingPaidDto): Observable<FrontdeskReservationDetailDto> {
    return this.rest.request<MarkFrontdeskBookingPaidDto, FrontdeskReservationDetailDto>({
      method: 'POST',
      url: `/api/app/frontdesk/reservations/${id}/mark-paid`,
      body: input,
    });
  }

  previewCheckIn(id: string, input: PreviewFrontdeskCheckInInputDto): Observable<PreviewFrontdeskCheckInResultDto> {
    return this.rest.request<PreviewFrontdeskCheckInInputDto, PreviewFrontdeskCheckInResultDto>({
      method: 'POST',
      url: `/api/app/frontdesk/reservations/${id}/check-in/preview`,
      body: input,
    });
  }

  checkIn(id: string, input: FrontdeskCheckInDto): Observable<FrontdeskReservationDetailDto> {
    return this.rest.request<FrontdeskCheckInDto, FrontdeskReservationDetailDto>(
      {
        method: 'POST',
        url: `/api/app/frontdesk/reservations/${id}/check-in`,
        body: input,
      },
      { skipHandleError: true }
    );
  }

  previewCheckOut(id: string, hotelId: string): Observable<FrontdeskCheckOutPreviewDto> {
    return this.rest.request<void, FrontdeskCheckOutPreviewDto>({
      method: 'POST',
      url: `/api/app/frontdesk/reservations/${id}/check-out/preview`,
      params: { hotelId },
    });
  }

  checkOut(id: string, input: FrontdeskCheckOutDto): Observable<FrontdeskReservationDetailDto> {
    return this.rest.request<FrontdeskCheckOutDto, FrontdeskReservationDetailDto>({
      method: 'POST',
      url: `/api/app/frontdesk/reservations/${id}/check-out`,
      body: input,
    });
  }

  confirmEarlyCheckOutRefund(
    id: string,
    hotelId: string,
    input: ConfirmEarlyCheckOutRefundInputDto
  ): Observable<FrontdeskReservationDetailDto> {
    return this.rest.request<ConfirmEarlyCheckOutRefundInputDto, FrontdeskReservationDetailDto>({
      method: 'POST',
      url: `/api/app/frontdesk/reservations/${id}/confirm-refund`,
      params: { hotelId },
      body: input,
    });
  }

  confirmCancellationRefund(
    id: string,
    hotelId: string,
    input: ConfirmEarlyCheckOutRefundInputDto
  ): Observable<FrontdeskReservationDetailDto> {
    return this.rest.request<ConfirmEarlyCheckOutRefundInputDto, FrontdeskReservationDetailDto>({
      method: 'POST',
      url: `/api/app/frontdesk/reservations/${id}/confirm-cancellation-refund`,
      params: { hotelId },
      body: input,
    });
  }

  previewLateCheckOut(
    id: string,
    hotelId: string,
    requestedCheckOutTime: string
  ): Observable<FrontdeskLateCheckOutPreviewDto> {
    return this.rest.request<{ requestedCheckOutTime: string }, FrontdeskLateCheckOutPreviewDto>({
      method: 'POST',
      url: `/api/app/frontdesk/reservations/${id}/late-check-out/preview`,
      params: { hotelId },
      body: { requestedCheckOutTime },
    });
  }

  approveLateCheckOut(
    id: string,
    hotelId: string,
    input: FrontdeskApproveLateCheckOutInputDto
  ): Observable<FrontdeskReservationDetailDto> {
    return this.rest.request<FrontdeskApproveLateCheckOutInputDto, FrontdeskReservationDetailDto>({
      method: 'POST',
      url: `/api/app/frontdesk/reservations/${id}/late-check-out/approve`,
      params: { hotelId },
      body: input,
    });
  }

  cancelLateCheckOut(id: string, hotelId: string): Observable<FrontdeskReservationDetailDto> {
    return this.rest.request<void, FrontdeskReservationDetailDto>({
      method: 'POST',
      url: `/api/app/frontdesk/reservations/${id}/late-check-out/cancel`,
      params: { hotelId },
    });
  }

  getStayAlerts(hotelId: string): Observable<FrontdeskStayAlertsDto> {
    return this.rest.request<void, FrontdeskStayAlertsDto>(
      {
        method: 'GET',
        url: `/api/app/frontdesk/reservations/stay-alerts`,
        params: { hotelId },
      },
      { skipHandleError: true }
    );
  }

  previewExtendStay(id: string, input: PreviewExtendStayInputDto): Observable<PreviewExtendStayResultDto> {
    return this.rest.request<PreviewExtendStayInputDto, PreviewExtendStayResultDto>({
      method: 'POST',
      url: `/api/app/frontdesk/reservations/${id}/extend-stay/preview`,
      body: input,
    });
  }

  extendStay(id: string, input: ConfirmExtendStayInputDto): Observable<FrontdeskReservationDetailDto> {
    return this.rest.request<ConfirmExtendStayInputDto, FrontdeskReservationDetailDto>({
      method: 'POST',
      url: `/api/app/frontdesk/reservations/${id}/extend-stay`,
      body: input,
    });
  }

  getStayExtensions(id: string, hotelId: string): Observable<BookingStayExtensionDto[]> {
    return this.rest.request<void, BookingStayExtensionDto[]>({
      method: 'GET',
      url: `/api/app/frontdesk/reservations/${id}/extensions`,
      params: { hotelId },
    });
  }

  getGuests(input: GetFrontdeskGuestsInput): Observable<PagedResultDto<FrontdeskGuestListItemDto>> {
    const params: Record<string, any> = {
      hotelId: input.hotelId,
      skipCount: input.skipCount ?? 0,
      maxResultCount: input.maxResultCount ?? 20,
    };
    if (input.keyword?.trim()) params['keyword'] = input.keyword.trim();

    return this.rest.request<void, PagedResultDto<FrontdeskGuestListItemDto>>({
      method: 'GET',
      url: '/api/app/frontdesk/guests',
      params,
    });
  }

  getGuestDetail(hotelId: string, guestKey: string): Observable<FrontdeskGuestDetailDto> {
    return this.rest.request<void, FrontdeskGuestDetailDto>({
      method: 'GET',
      url: '/api/app/frontdesk/guests/detail',
      params: { hotelId, guestKey },
    });
  }

  updateGuest(guestKey: string, input: UpdateFrontdeskGuestDto): Observable<FrontdeskGuestDetailDto> {
    return this.rest.request<UpdateFrontdeskGuestDto, FrontdeskGuestDetailDto>({
      method: 'PUT',
      url: '/api/app/frontdesk/guests/detail',
      params: { guestKey },
      body: input,
    });
  }

  previewAddRoom(id: string, input: PreviewAddRoomInputDto): Observable<PreviewAddRoomResultDto> {
    return this.rest.request<PreviewAddRoomInputDto, PreviewAddRoomResultDto>({
      method: 'POST',
      url: `/api/app/frontdesk/reservations/${id}/add-room/preview`,
      body: input,
    });
  }

  confirmAddRoom(id: string, input: ConfirmAddRoomInputDto): Observable<ConfirmAddRoomResultDto> {
    return this.rest.request<ConfirmAddRoomInputDto, ConfirmAddRoomResultDto>({
      method: 'POST',
      url: `/api/app/frontdesk/reservations/${id}/add-room`,
      body: input,
    });
  }

  getRoomAdditions(id: string, hotelId: string): Observable<BookingRoomAdditionDto[]> {
    return this.rest.request<void, BookingRoomAdditionDto[]>({
      method: 'GET',
      url: `/api/app/frontdesk/reservations/${id}/room-additions`,
      params: { hotelId },
    });
  }
}

export enum BookingRoomAdditionMode {
  SameBookingMerge = 1,
  LinkedBooking = 2,
}

export interface PreviewAddRoomInputDto {
  hotelId: string;
  roomTypeId?: string | null;
  selectedRatePlanId?: string | null;
  useStandardBaseRate?: boolean;
  checkInDate: string;
  checkOutDate: string;
  roomsCount: number;
}

export interface AddRoomRoomTypeOptionDto {
  roomTypeId: string;
  roomTypeName: string;
  maxOccupancy: number;
  isParentRoomType: boolean;
  availableRoomCount: number;
}

export interface AddRoomPhysicalRoomOptionDto {
  roomId: string;
  roomNumber: string;
  floor: number;
  housekeepingStatus: number;
  occupancyStatus: number;
  isSelectable: boolean;
  unavailableReasonKey?: string | null;
}

export interface PreviewAddRoomResultDto {
  parentBookingId: string;
  parentBookingCode: string;
  hotelTimeZoneId: string;
  hotelToday: string;
  canAddRoom: boolean;
  blockReasonKey?: string | null;
  blockReasonMessage?: string | null;
  mode: BookingRoomAdditionMode;
  isImmediateCheckIn: boolean;
  requiresPhysicalRoomSelection: boolean;
  selectedRoomTypeId: string;
  selectedRoomTypeName: string;
  checkInDate: string;
  checkOutDate: string;
  nights: number;
  roomsCount: number;
  availableInventoryCount: number;
  selectedRatePlanId?: string | null;
  selectedRatePlanCode: string;
  selectedRatePlanName: string;
  useStandardBaseRate: boolean;
  roomTypeOptions: AddRoomRoomTypeOptionDto[];
  ratePlanOptions: ExtendStayRatePlanOptionDto[];
  physicalRoomOptions: AddRoomPhysicalRoomOptionDto[];
  dailyPrices: ExtendStayDailyPriceDto[];
  additionalAmount: number;
  currentParentTotalAmount: number;
  projectedTargetTotalAmount: number;
  projectedTargetOutstandingAmount: number;
}

export interface AddRoomGuestInputDto {
  roomIndex: number;
  guestFullName?: string | null;
  guestContactInfo?: string | null;
  guestNationality?: string | null;
  isSameAsBooker: boolean;
}

export interface ConfirmAddRoomInputDto {
  hotelId: string;
  roomTypeId: string;
  selectedRatePlanId?: string | null;
  useStandardBaseRate: boolean;
  checkInDate: string;
  checkOutDate: string;
  roomsCount: number;
  selectedRoomIds: string[];
  roomGuests: AddRoomGuestInputDto[];
  expectedAdditionalAmount: number;
  guestAgreedToNewCharges: boolean;
  notes?: string | null;
}

export interface BookingRoomAdditionDto {
  id: string;
  parentBookingId: string;
  linkedBookingId?: string | null;
  linkedBookingCode?: string | null;
  mode: BookingRoomAdditionMode;
  roomTypeId: string;
  roomTypeNameSnapshot: string;
  ratePlanCodeSnapshot: string;
  ratePlanNameSnapshot: string;
  checkInDate: string;
  checkOutDate: string;
  nights: number;
  addedRoomsCount: number;
  assignedRoomNumbersSnapshot?: string | null;
  additionalAmount: number;
  notes?: string | null;
  processedByUserName?: string | null;
  creationTime: string;
}

export interface LinkedStayBookingSummaryDto {
  bookingId: string;
  bookingCode: string;
  isParent: boolean;
  roomTypeName: string;
  roomsCount: number;
  assignedRoomNumbers?: string | null;
  checkInDate: string;
  checkOutDate: string;
  bookingStatus: BookingStatus;
  paymentStatus: PaymentStatus;
  totalAmount: number;
  outstandingAmount: number;
}

export interface ConfirmAddRoomResultDto {
  mode: BookingRoomAdditionMode;
  additionRecord: BookingRoomAdditionDto;
  parentBooking: FrontdeskReservationDetailDto;
  linkedBooking?: FrontdeskReservationDetailDto | null;
}
