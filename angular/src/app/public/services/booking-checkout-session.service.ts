import { Injectable } from '@angular/core';
import { CheckoutSelectionState } from '../models/customer-booking.models';

const STORAGE_KEY = 'bh_booking_checkout_selection';

@Injectable({
  providedIn: 'root',
})
export class BookingCheckoutSessionService {
  save(selection: CheckoutSelectionState): void {
    try {
      sessionStorage.setItem(STORAGE_KEY, JSON.stringify(selection));
    } catch {
      // Ignore storage quota errors
    }
  }

  load(): CheckoutSelectionState | null {
    try {
      const raw = sessionStorage.getItem(STORAGE_KEY);
      if (!raw) return null;
      const parsed = JSON.parse(raw) as CheckoutSelectionState;
      if (!parsed?.hotelId || !parsed?.roomTypeId || !parsed?.checkInDate || !parsed?.checkOutDate) {
        return null;
      }
      return {
        hotelId: parsed.hotelId,
        roomTypeId: parsed.roomTypeId,
        ratePlanId: parsed.ratePlanId ?? null,
        checkInDate: parsed.checkInDate,
        checkOutDate: parsed.checkOutDate,
        adults: Math.max(1, Number(parsed.adults) || 2),
        children: Math.max(0, Number(parsed.children) || 0),
        rooms: Math.max(1, Number(parsed.rooms) || 1),
      };
    } catch {
      return null;
    }
  }

  clear(): void {
    try {
      sessionStorage.removeItem(STORAGE_KEY);
    } catch {}
  }
}
