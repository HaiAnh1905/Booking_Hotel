export enum PublicHotelSortBy {
  Default = 0,
  PriceAsc = 1,
  PriceDesc = 2,
  StarRatingDesc = 3,
  ReviewScoreDesc = 4,
}

export enum PublicRateUnavailableReason {
  None = 0,
  SoldOut = 1,
  ExceedsMaxOccupancy = 2,
  ClosedToArrival = 3,
  ClosedToDeparture = 4,
  ClosedToArrivalAndDeparture = 5,
  InsufficientRooms = 6,
}

export enum PublicRatePaymentPolicy {
  PayAtHotel = 1,
  PrepayBeforeCheckIn = 2,
}

export interface PublicDailyPriceDto {
  date: string;
  price: number;
}

export interface UnifiedHotelSearchCriteria {
  destination: string;
  checkInDate: string;
  checkOutDate: string;
  adults: number;
  children: number;
  rooms: number;
}

export interface GetPublicHotelsInput {
  keyword?: string;
  city?: string;
  minStarRating?: number;
  maxStarRating?: number;
  starRatings?: number[];
  amenities?: string[];
  freeCancellationOnly?: boolean;
  breakfastIncludedOnly?: boolean;
  payAtHotelOnly?: boolean;
  hotelIds?: string[];
  minPrice?: number;
  maxPrice?: number;
  checkInDate?: string;
  checkOutDate?: string;
  guests?: number;
  rooms?: number;
  sortBy?: PublicHotelSortBy;
  skipCount?: number;
  maxResultCount?: number;
}

export interface GetPublicHotelDetailInput {
  checkInDate?: string;
  checkOutDate?: string;
  guests?: number;
  rooms?: number;
}

export interface PublicHotelImageDto {
  id: string;
  url: string;
  caption?: string | null;
  isPrimary: boolean;
  sortOrder: number;
}

export interface PublicHotelRoomPreviewDto {
  roomTypeId: string;
  roomTypeName: string;
  bedTypeSummary?: string | null;
  maxOccupancy: number;
  sizeSquareMeters: number;
  availableRoomCount: number;
  startingNightlyPrice?: number | null;
}

export interface PublicHotelSummaryDto {
  id: string;
  name: string;
  code: string;
  city: string;
  address: string;
  starRating: number;
  thumbnailUrl?: string | null;
  photoCount?: number;
  shortDescription?: string | null;
  amenities: string[];
  roomTypeCount: number;
  availableRoomCount: number;
  cheapestRoomTypeName?: string | null;
  startingNightlyPrice?: number | null;
  startingTotalStayPrice?: number | null;
  isTaxAndFeeIncluded?: boolean;
  hasBookableRooms: boolean;
  hasFreeCancellation?: boolean;
  hasBreakfastIncluded?: boolean;
  hasPayAtHotel?: boolean;
  reviewScore?: number | null;
  reviewCount?: number;
  roomPreviews?: PublicHotelRoomPreviewDto[];
}

export interface PublicPopularDestinationDto {
  city: string;
  hotelCount: number;
  startingNightlyPrice?: number | null;
  thumbnailUrl?: string | null;
}

export interface PublicFeaturedHotelsDto {
  hotels: PublicHotelSummaryDto[];
  popularDestinations?: PublicPopularDestinationDto[];
  totalActiveHotelsCount: number;
  totalCitiesCount: number;
  checkInDate: string;
  checkOutDate: string;
  nights: number;
}

export interface PublicHotelListResultDto {
  totalCount: number;
  items: PublicHotelSummaryDto[];
  checkInDate: string;
  checkOutDate: string;
  nights: number;
  guests: number;
  rooms: number;
  availableCities: string[];
  availableAmenities?: string[];
  starFacetCounts?: Record<number, number>;
}

export interface PublicRatePlanQuoteDto {
  ratePlanId?: string | null;
  ratePlanName: string;
  ratePlanCode: string;
  description: string;
  isStandardBaseRate: boolean;
  isRefundable: boolean;
  includesBreakfast: boolean;
  breakfastGuestCount: number;
  cancellationCutoffHours: number;
  paymentPolicy: PublicRatePaymentPolicy;
  averageNightlyPrice: number;
  minNightlyPrice: number;
  maxNightlyPrice: number;
  hasVaryingNightlyPrices: boolean;
  dailyPrices: PublicDailyPriceDto[];
  perRoomStayPrice: number;
  totalStayPrice: number;
  isTaxAndFeeIncluded: boolean;
  taxAndFeeAmount: number;
  totalPayableAmount: number;
  nights: number;
  roomsCount: number;
  minNights?: number | null;
  maxNights?: number | null;
  isBlockedByCta: boolean;
  isBlockedByCtd: boolean;
  isAvailableForSelection: boolean;
  unavailableReason: PublicRateUnavailableReason;
}

export interface VerifyPublicRateSelectionInput extends GetPublicHotelDetailInput {
  roomTypeId: string;
  ratePlanId?: string | null;
}

export interface PublicRateSelectionVerificationDto {
  isValid: boolean;
  unavailableReason: PublicRateUnavailableReason;
  hotelId: string;
  hotelName: string;
  hotelStarRating: number;
  hotelAddress: string;
  hotelCity: string;
  roomTypeId: string;
  roomTypeName: string;
  sizeSquareMeters: number;
  standardOccupancy: number;
  maxOccupancy: number;
  availableRoomCount: number;
  checkInDate: string;
  checkOutDate: string;
  nights: number;
  guests: number;
  rooms: number;
  verifiedQuote?: PublicRatePlanQuoteDto | null;
}

export interface PublicRoomTypeDetailDto {
  id: string;
  name: string;
  description: string;
  sizeSquareMeters: number;
  standardOccupancy: number;
  maxOccupancy: number;
  amenities: string[];
  totalActiveRoomCount: number;
  availableRoomCount: number;
  isCapacitySufficient: boolean;
  startingNightlyPrice?: number | null;
  ratePlans: PublicRatePlanQuoteDto[];
}

export interface PublicHotelDetailDto {
  id: string;
  name: string;
  code: string;
  starRating: number;
  address: string;
  city: string;
  phone: string;
  email: string;
  standardCheckInTime: string;
  standardCheckOutTime: string;
  description?: string | null;
  amenities: string[];
  houseRules?: string | null;
  checkInDate: string;
  checkOutDate: string;
  nights: number;
  guests: number;
  rooms: number;
  startingNightlyPrice?: number | null;
  totalAvailableRoomCount: number;
  thumbnailUrl?: string | null;
  images?: PublicHotelImageDto[];
  roomTypes: PublicRoomTypeDetailDto[];
}

export interface StaySelectionSummary {
  hotelId: string;
  hotelName: string;
  hotelStarRating: number;
  hotelAddress: string;
  hotelCity: string;
  roomTypeId: string;
  roomTypeName: string;
  sizeSquareMeters: number;
  maxOccupancy: number;
  quote: PublicRatePlanQuoteDto;
  checkInDate: string;
  checkOutDate: string;
  nights: number;
  guests: number;
  rooms: number;
}
