import {
  PublicDailyPriceDto,
  PublicRatePlanQuoteDto,
  PublicRateUnavailableReason,
} from './public-hotel.models';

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

export enum PaymentStatus {
  Unpaid = 1,
  PartiallyPaid = 2,
  Paid = 3,
  Refunded = 4,
}

export enum BookingPaymentPolicy {
  PayAtHotel = 1,
  PayOnline = 2,
  PayDeposit = 3,
  PayFullAmount = 4,
}

export enum PaymentChannel {
  OnlineGateway = 1,
  FrontdeskManual = 2,
}

export enum PaymentMethod {
  VnPay = 1,
  SimulatedOnline = 2,
  Cash = 3,
  BankTransfer = 4,
  CardPos = 5,
}

export enum PaymentTransactionStatus {
  Pending = 1,
  Succeeded = 2,
  Failed = 3,
  Cancelled = 4,
  Refunded = 5,
}

export interface BookingPaymentTransactionDto {
  id: string;
  bookingId: string;
  transactionCode: string;
  channel: PaymentChannel;
  method: PaymentMethod;
  amount: number;
  currency: string;
  status: PaymentTransactionStatus;
  gatewayTransactionNo?: string | null;
  gatewayResponseCode?: string | null;
  gatewayBankCode?: string | null;
  referenceCode?: string | null;
  notes?: string | null;
  paidAt?: string | null;
  processedByUserName?: string | null;
  creationTime: string;
}

export interface CheckoutSelectionState {
  hotelId: string;
  roomTypeId: string;
  ratePlanId?: string | null;
  checkInDate: string;
  checkOutDate: string;
  adults: number;
  children: number;
  rooms: number;
}

export interface PrepareCustomerBookingInput {
  hotelId: string;
  roomTypeId: string;
  ratePlanId?: string | null;
  checkInDate: string;
  checkOutDate: string;
  adults: number;
  children: number;
  rooms: number;
  existingHoldId?: string | null;
  preserveExistingHoldOnFailure?: boolean;
  skipHoldMutation?: boolean;
}

export interface RoomInventoryHoldDto {
  holdId: string;
  hotelId: string;
  roomTypeId: string;
  ratePlanId?: string | null;
  checkInDate: string;
  checkOutDate: string;
  roomsCount: number;
  expiresAtUtc: string;
  remainingSeconds: number;
  holdDurationMinutes: number;
}

export interface ReleaseRoomHoldInput {
  holdId: string;
  reason?: string | null;
}

export interface PrefillBookerDto {
  fullName: string;
  email: string;
  phone: string;
}

export interface CustomerAvailablePromotionDto {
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
  usedCount?: number;
  maxUsagePerCustomer?: number | null;
  scopeType?: number;
  targetNames?: string[];
  estimatedDiscountAmount: number;
  finalTotalAmount: number;
  isEligible: boolean;
  ineligibleReasonCode?: string | null;
}

export interface CustomerClaimedCheckoutPromotionDto {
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
  maxUsagePerCustomer?: number | null;
  customerUsedCount: number;
  claimedAt: string;
  estimatedDiscountAmount: number;
  finalTotalAmount: number;
  isEligible: boolean;
  ineligibleReasonCode?: string | null;
}

export interface PreviewCustomerPromotionInput extends PrepareCustomerBookingInput {
  promotionCode?: string | null;
  platformPromotionCode?: string | null;
}

export interface CustomerPromotionPreviewDto {
  promotionId?: string | null;
  code: string;
  name: string;
  discountType?: number | null;
  discountValue: number;
  maxDiscountAmount?: number | null;
  originalTotalAmount: number;
  discountAmount: number;
  afterHotelAmount?: number;
  platformPromotionId?: string | null;
  platformCode?: string | null;
  platformName?: string | null;
  platformDiscountType?: number | null;
  platformDiscountValue?: number;
  platformMaxDiscountAmount?: number | null;
  platformDiscountAmount?: number;
  totalDiscountAmount?: number;
  finalTotalAmount: number;
  expectedPaymentAmount: number;
}

export interface CustomerBookingCheckoutContextDto {
  isAvailable: boolean;
  unavailableReason: PublicRateUnavailableReason;
  hotelId: string;
  hotelName: string;
  hotelCode: string;
  hotelStarRating: number;
  hotelAddress: string;
  hotelCity: string;
  hotelPhone: string;
  hotelEmail: string;
  hotelThumbnailUrl?: string | null;
  standardCheckInTime: string;
  standardCheckOutTime: string;
  houseRules?: string | null;
  roomTypeId: string;
  roomTypeName: string;
  sizeSquareMeters: number;
  maxOccupancy: number;
  availableRoomCount: number;
  checkInDate: string;
  checkOutDate: string;
  nights: number;
  adults: number;
  children: number;
  guests: number;
  rooms: number;
  quote?: PublicRatePlanQuoteDto | null;
  paymentPolicy: BookingPaymentPolicy;
  expectedPaymentAmount: number;
  prefillBooker: PrefillBookerDto;
  availablePromotions?: CustomerAvailablePromotionDto[];
  claimedPlatformPromotions?: CustomerClaimedCheckoutPromotionDto[];
  serverNowUtc?: string;
  activeHold?: RoomInventoryHoldDto | null;
}

export interface BookerInfoInput {
  fullName: string;
  email: string;
  phone: string;
  country?: string | null;
}

export interface BookingRoomGuestInput {
  roomIndex: number;
  guestFullName?: string | null;
  guestNationality?: string | null;
  guestContactInfo?: string | null;
  isSameAsBooker: boolean;
}

export interface BookingSpecialRequestsInput {
  extraBed: boolean;
  nonSmokingRoom: boolean;
  earlyCheckIn: boolean;
  estimatedArrivalTime?: string | null;
  notes?: string | null;
}

export interface CreateCustomerBookingInput {
  idempotencyKey?: string;
  holdId?: string | null;
  hotelId: string;
  roomTypeId: string;
  ratePlanId?: string | null;
  checkInDate: string;
  checkOutDate: string;
  adults: number;
  children: number;
  rooms: number;
  expectedTotalAmount?: number | null;
  promotionCode?: string | null;
  platformPromotionCode?: string | null;
  booker: BookerInfoInput;
  isBookingForSomeoneElse: boolean;
  roomGuests: BookingRoomGuestInput[];
  specialRequests?: BookingSpecialRequestsInput | null;
  acceptedBookingTerms: boolean;
  acceptedCancellationAndPaymentPolicy: boolean;
}

export interface BookingRoomGuestDto {
  roomIndex: number;
  guestFullName: string;
  guestNationality?: string | null;
  guestContactInfo?: string | null;
  isSameAsBooker: boolean;
}

export interface CustomerBookingSummaryDto {
  id: string;
  bookingCode: string;
  hotelId: string;
  hotelName: string;
  hotelCity: string;
  hotelStarRating: number;
  hotelThumbnailUrl?: string | null;
  roomTypeName: string;
  ratePlanName: string;
  ratePlanCode: string;
  checkInDate: string;
  checkOutDate: string;
  nights: number;
  roomsCount: number;
  adultsCount: number;
  childrenCount: number;
  totalAmount: number;
  promotionCode?: string | null;
  originalTotalAmount?: number;
  discountAmount?: number;
  platformPromotionCode?: string | null;
  platformDiscountAmount?: number;
  expectedPaymentAmount: number;
  totalPaidAmount?: number;
  outstandingAmount?: number;
  paymentPolicy: BookingPaymentPolicy;
  paymentStatus: PaymentStatus;
  bookingStatus: BookingStatus;
  parentBookingId?: string | null;
  parentBookingCode?: string | null;
  canCancel?: boolean;
  cancellationReason?: string | null;
  isRefundable?: boolean;
  cancellationCutoffHours?: number;
  cancellationPolicyOutcome?: 'FreeUnpaid' | 'Refundable' | 'PastCutoff' | 'NonRefundable' | string;
  estimatedCancellationRefundAmount?: number;
  cancellationRefundDueAmount?: number;
  cancellationRefundStatus?: number;
  isEarlyCheckIn?: boolean;
  earlyCheckInFee?: number;
  isEarlyCheckOut?: boolean;
  earlyCheckOutPenaltyAmount?: number;
  earlyCheckOutRefundDueAmount?: number;
  earlyCheckOutRefundStatus?: number;
  isLateCheckOut?: boolean;
  approvedLateCheckOutTime?: string | null;
  lateCheckOutFee?: number;
  creationTime: string;
  paymentExpiresAt?: string | null;
}

export interface CancelCustomerBookingInput {
  reason: string;
}

export interface CustomerBookingStayExtensionDto {
  id: string;
  previousCheckOutDate: string;
  newCheckOutDate: string;
  addedNights: number;
  ratePlanNameSnapshot: string;
  additionalAmount: number;
  newTotalAmount: number;
  creationTime: string;
}

export interface CustomerBookingDetailDto extends CustomerBookingSummaryDto {
  hotelAddress: string;
  hotelPhone: string;
  hotelEmail: string;
  standardCheckInTime: string;
  standardCheckOutTime: string;
  actualCheckInTime?: string | null;
  actualCheckOutTime?: string | null;
  earlyCheckInWaived?: boolean;
  originalCheckOutDate?: string | null;
  earlyCheckOutReleasedNights?: number;
  earlyCheckOutPenaltyWaived?: boolean;
  lateCheckOutWaived?: boolean;
  houseRules?: string | null;
  cancellationRefundedAt?: string | null;
  cancellationRefundMethod?: string | null;
  includesBreakfast: boolean;
  bookerFullName: string;
  bookerEmail: string;
  bookerPhone: string;
  bookerCountry?: string | null;
  isBookingForSomeoneElse: boolean;
  specialRequests?: string | null;
  roomGuests: BookingRoomGuestDto[];
  dailyPrices: PublicDailyPriceDto[];
  paymentTransactions?: BookingPaymentTransactionDto[];
  stayExtensions?: CustomerBookingStayExtensionDto[];
  linkedBookings?: CustomerLinkedBookingSummaryDto[];
  roomAdditions?: CustomerBookingRoomAdditionDto[];
  serviceCharges?: CustomerBookingServiceChargeDto[];
}

export interface CustomerBookingServiceChargeDto {
  descriptionVi: string;
  descriptionEn: string;
  category?: number | null;
  quantity: number;
  unitPrice: number;
  amount: number;
  serviceDate: string;
}

export interface CustomerLinkedBookingSummaryDto {
  bookingId: string;
  bookingCode: string;
  isParent: boolean;
  roomTypeName: string;
  roomsCount: number;
  checkInDate: string;
  checkOutDate: string;
  bookingStatus: BookingStatus;
  paymentStatus: PaymentStatus;
  totalAmount: number;
  outstandingAmount: number;
}

export interface CustomerBookingRoomAdditionDto {
  id: string;
  linkedBookingId?: string | null;
  linkedBookingCode?: string | null;
  mode: number;
  roomTypeNameSnapshot: string;
  ratePlanNameSnapshot: string;
  checkInDate: string;
  checkOutDate: string;
  nights: number;
  addedRoomsCount: number;
  assignedRoomNumbersSnapshot?: string | null;
  additionalAmount: number;
  creationTime: string;
}

export interface GetMyBookingsInput {
  bookingStatus?: BookingStatus;
  skipCount?: number;
  maxResultCount?: number;
}
