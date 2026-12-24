export const RealtimeModules = {
  Bookings: 'Bookings',
  Rooms: 'Rooms',
  StayOperations: 'StayOperations',
  Pricing: 'Pricing',
  Guests: 'Guests',
  Notifications: 'Notifications',
  Dashboard: 'Dashboard',
  Staff: 'Staff',
} as const;

export type RealtimeModuleName = (typeof RealtimeModules)[keyof typeof RealtimeModules];

export enum RealtimeEventType {
  BookingCreated = 101,
  BookingCancelled = 102,
  BookingStatusChanged = 103,
  BookingPaymentUpdated = 104,

  RoomStatusChanged = 201,
  RoomClosureChanged = 202,
  RoomInventoryHoldChanged = 203,

  BookingCheckedIn = 301,
  BookingCheckedOut = 302,
  BookingStayExtended = 303,
  BookingRoomAdded = 304,
  BookingRoomChanged = 305,
  LateCheckoutUpdated = 306,

  RoomPriceUpdated = 401,
  RatePlanUpdated = 402,
  HotelRatePlanUpdated = 403,

  GuestProfileUpdated = 501,

  StaffNotificationCreated = 601,
  CustomerNotificationCreated = 602,
  StayAlertUpdated = 603,

  DashboardMetricsChanged = 701,

  StaffRolesOrHotelsChanged = 801,
  StaffAccountLockChanged = 802,
}

export interface RealtimeEventMessage {
  eventType: RealtimeEventType;
  module: RealtimeModuleName | string;
  tenantId?: string | null;
  hotelId?: string | null;
  entityId?: string | null;
  targetRole?: string | null;
  actorUserId?: string | null;
  action?: string | null;
  occurredAtUtc: string;
  metadata?: Record<string, string>;
}

export type RealtimeConnectionState = 'disconnected' | 'connecting' | 'connected' | 'reconnecting';
