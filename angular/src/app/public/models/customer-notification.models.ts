export enum CustomerNotificationCategory {
  Booking = 1,
  Payment = 2,
  Stay = 3,
}

export enum CustomerNotificationSeverity {
  Info = 1,
  Warning = 2,
  Critical = 3,
}

export enum CustomerNotificationEventType {
  BookingConfirmedCreated = 101,
  BookingPendingPaymentCreated = 102,
  BookingConfirmedByHotel = 103,
  BookingCancelledPaymentExpired = 104,
  BookingCancelledByCustomer = 105,
  BookingCancelledByHotel = 106,
  BookingMarkedNoShow = 107,

  OnlinePaymentSucceeded = 201,
  OnlinePaymentFailed = 202,
  FrontdeskPaymentSettled = 203,
  RefundPendingRecorded = 204,
  RefundCompleted = 205,

  CheckedInStandard = 301,
  CheckedInEarly = 302,
  RoomReassigned = 303,
  StayExtended = 304,
  RoomAddedSameBooking = 305,
  RoomAddedLinkedBooking = 306,
  LateCheckOutApproved = 307,
  LateCheckOutCancelled = 308,
  CheckedOutCompleted = 309,

  ReminderPaymentExpiringSoon = 401,
  ReminderUpcomingCheckIn = 402,
  ReminderUpcomingCheckOut = 403,
}

export interface GetCustomerNotificationsInput {
  category?: CustomerNotificationCategory | null;
  isRead?: boolean | null;
  skipCount?: number;
  maxResultCount?: number;
  evaluateReminders?: boolean;
}

export interface CustomerNotificationDto {
  id: string;
  bookingId?: string | null;
  bookingCode?: string | null;
  category: CustomerNotificationCategory;
  eventType: CustomerNotificationEventType;
  severity: CustomerNotificationSeverity;
  title: string;
  message: string;
  isRead: boolean;
  readAt?: string | null;
  creationTime: string;
}

export interface CustomerNotificationListResultDto {
  totalCount: number;
  unreadCount: number;
  items: CustomerNotificationDto[];
}

export interface CustomerNotificationUnreadCountDto {
  unreadCount: number;
}

export interface MarkNotificationReadResultDto {
  id: string;
  isRead: boolean;
  readAt?: string | null;
  unreadCount: number;
}

export interface MarkAllNotificationsReadResultDto {
  markedCount: number;
  unreadCount: number;
}
