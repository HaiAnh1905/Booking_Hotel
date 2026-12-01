import { Injectable } from '@angular/core';
import { UnifiedHotelSearchCriteria } from '../models/public-hotel.models';

const STORAGE_KEY = 'bh_hotel_listing_search_session_v1';

@Injectable({
  providedIn: 'root',
})
export class ListingSearchSessionService {
  createDefaultCriteria(todayDate: Date = new Date()): UnifiedHotelSearchCriteria {
    const today = this.stripTime(todayDate);
    const tomorrow = this.addDays(today, 1);
    return {
      destination: '',
      checkInDate: this.formatDate(today),
      checkOutDate: this.formatDate(tomorrow),
      adults: 2,
      children: 0,
      rooms: 1,
    };
  }

  save(criteria: UnifiedHotelSearchCriteria): void {
    if (typeof window === 'undefined' || !window.sessionStorage) {
      return;
    }

    const sanitized = this.sanitizeCriteria(criteria);
    try {
      window.sessionStorage.setItem(STORAGE_KEY, JSON.stringify(sanitized));
    } catch {
      // Ignore storage quota / private mode failures gracefully
    }
  }

  load(): UnifiedHotelSearchCriteria | null {
    if (typeof window === 'undefined' || !window.sessionStorage) {
      return null;
    }

    const raw = window.sessionStorage.getItem(STORAGE_KEY);
    if (!raw) {
      return null;
    }

    try {
      const parsed = JSON.parse(raw) as Partial<UnifiedHotelSearchCriteria>;
      return this.sanitizeCriteria(parsed);
    } catch {
      this.clear();
      return null;
    }
  }

  clear(): void {
    if (typeof window === 'undefined' || !window.sessionStorage) {
      return;
    }

    try {
      window.sessionStorage.removeItem(STORAGE_KEY);
    } catch {
      // Ignore storage failures
    }
  }

  sanitizeCriteria(raw: Partial<UnifiedHotelSearchCriteria>): UnifiedHotelSearchCriteria {
    const today = this.stripTime(new Date());
    const defaults = this.createDefaultCriteria(today);

    const destination = typeof raw.destination === 'string' ? raw.destination.trim().slice(0, 100) : '';

    const parsedIn = this.parseDate(raw.checkInDate ?? '');
    const parsedOut = this.parseDate(raw.checkOutDate ?? '');
    let checkInDate = defaults.checkInDate;
    let checkOutDate = defaults.checkOutDate;

    if (parsedIn && parsedIn >= today && parsedOut && parsedOut > parsedIn) {
      const nights = Math.round((parsedOut.getTime() - parsedIn.getTime()) / 86400000);
      if (nights >= 1 && nights <= 60) {
        checkInDate = this.formatDate(parsedIn);
        checkOutDate = this.formatDate(parsedOut);
      }
    }

    const adultsRaw = Number(raw.adults);
    const adults = !Number.isNaN(adultsRaw) ? Math.max(1, Math.min(20, Math.floor(adultsRaw))) : 2;

    const childrenRaw = Number(raw.children);
    const maxChildren = Math.min(10, Math.max(0, 20 - adults));
    const children = !Number.isNaN(childrenRaw) ? Math.max(0, Math.min(maxChildren, Math.floor(childrenRaw))) : 0;

    const roomsRaw = Number(raw.rooms);
    const maxRooms = Math.min(10, adults);
    const rooms = !Number.isNaN(roomsRaw) ? Math.max(1, Math.min(maxRooms, Math.floor(roomsRaw))) : 1;

    return {
      destination,
      checkInDate,
      checkOutDate,
      adults,
      children,
      rooms,
    };
  }

  private stripTime(d: Date): Date {
    return new Date(d.getFullYear(), d.getMonth(), d.getDate());
  }

  private addDays(base: Date, days: number): Date {
    const copy = this.stripTime(base);
    copy.setDate(copy.getDate() + days);
    return copy;
  }

  private parseDate(value: string): Date | null {
    if (!value) return null;
    const parts = value.split('-').map(Number);
    if (parts.length !== 3 || parts.some(Number.isNaN)) return null;
    return new Date(parts[0], parts[1] - 1, parts[2]);
  }

  private formatDate(d: Date): string {
    const year = d.getFullYear();
    const month = String(d.getMonth() + 1).padStart(2, '0');
    const day = String(d.getDate()).padStart(2, '0');
    return `${year}-${month}-${day}`;
  }
}
