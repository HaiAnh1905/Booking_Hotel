import { Injectable, computed, inject, signal } from '@angular/core';
import { AuthService, RestService } from '@abp/ng.core';

const WISHLIST_STORAGE_KEY = 'bh_wishlist_hotel_ids';

@Injectable({ providedIn: 'root' })
export class CustomerWishlistService {
  private readonly rest = inject(RestService);
  private readonly authService = inject(AuthService);

  private readonly favoriteIdsSignal = signal<string[]>([]);
  private readonly isLoadedSignal = signal<boolean>(false);
  private lastAuthState: boolean | null = null;
  private isSyncing = false;

  readonly favoriteIds = this.favoriteIdsSignal.asReadonly();
  readonly isLoaded = this.isLoadedSignal.asReadonly();
  readonly favoriteSet = computed(() => new Set(this.favoriteIdsSignal()));
  readonly count = computed(() => this.favoriteIdsSignal().length);

  ensureLoaded(): void {
    const authenticated = this.authService.isAuthenticated;

    if (!authenticated) {
      if (this.lastAuthState !== false) {
        this.lastAuthState = false;
        this.favoriteIdsSignal.set(this.readLocalStorage());
      }
      this.isLoadedSignal.set(true);
      return;
    }

    if (this.lastAuthState === true) {
      if (!this.isSyncing) {
        this.isLoadedSignal.set(true);
      }
      return;
    }

    if (this.isSyncing) {
      return;
    }

    this.lastAuthState = true;
    const localIds = this.readLocalStorage();
    this.isSyncing = true;
    this.isLoadedSignal.set(false);

    if (localIds.length > 0) {
      this.rest
        .request<{ hotelIds: string[] }, string[]>(
          {
            method: 'POST',
            url: '/api/app/customer/favorite-hotels/sync',
            body: { hotelIds: localIds },
          },
          { skipHandleError: true }
        )
        .subscribe({
          next: merged => {
            this.isSyncing = false;
            this.favoriteIdsSignal.set(merged || []);
            this.clearLocalStorage();
            this.isLoadedSignal.set(true);
          },
          error: () => {
            this.isSyncing = false;
            this.favoriteIdsSignal.set(localIds);
            this.isLoadedSignal.set(true);
          },
        });
    } else {
      this.rest
        .request<void, string[]>(
          {
            method: 'GET',
            url: '/api/app/customer/favorite-hotels',
          },
          { skipHandleError: true }
        )
        .subscribe({
          next: ids => {
            this.isSyncing = false;
            this.favoriteIdsSignal.set(ids || []);
            this.isLoadedSignal.set(true);
          },
          error: () => {
            this.isSyncing = false;
            this.isLoadedSignal.set(true);
          },
        });
    }
  }

  isFavorite(hotelId: string): boolean {
    return this.favoriteSet().has(hotelId);
  }

  /**
   * Optimistically toggles favorite state and returns the new boolean state.
   */
  toggle(hotelId: string): boolean {
    if (!hotelId) return false;
    const current = this.favoriteIdsSignal();
    const wasFav = current.includes(hotelId);
    const nextList = wasFav ? current.filter(id => id !== hotelId) : [hotelId, ...current];
    this.favoriteIdsSignal.set(nextList);

    if (!this.authService.isAuthenticated) {
      this.writeLocalStorage(nextList);
      return !wasFav;
    }

    const req$ = wasFav
      ? this.rest.request<void, void>(
          { method: 'DELETE', url: `/api/app/customer/favorite-hotels/${hotelId}` },
          { skipHandleError: true }
        )
      : this.rest.request<void, void>(
          { method: 'POST', url: `/api/app/customer/favorite-hotels/${hotelId}` },
          { skipHandleError: true }
        );

    req$.subscribe({
      error: () => {
        this.favoriteIdsSignal.set(current);
      },
    });

    return !wasFav;
  }

  clearAll(): void {
    const previous = this.favoriteIdsSignal();
    if (previous.length === 0) return;

    this.favoriteIdsSignal.set([]);

    if (!this.authService.isAuthenticated) {
      this.clearLocalStorage();
      return;
    }

    this.rest
      .request<void, void>(
        { method: 'DELETE', url: '/api/app/customer/favorite-hotels' },
        { skipHandleError: true }
      )
      .subscribe({
        error: () => {
          this.favoriteIdsSignal.set(previous);
        },
      });
  }

  clearInMemoryOnLogout(): void {
    this.lastAuthState = null;
    this.isSyncing = false;
    this.favoriteIdsSignal.set(this.readLocalStorage());
    this.isLoadedSignal.set(true);
  }

  private readLocalStorage(): string[] {
    if (typeof window === 'undefined') return [];
    try {
      const raw = window.localStorage.getItem(WISHLIST_STORAGE_KEY);
      if (!raw) return [];
      const parsed = JSON.parse(raw);
      return Array.isArray(parsed) ? parsed.filter((x): x is string => typeof x === 'string') : [];
    } catch {
      return [];
    }
  }

  private writeLocalStorage(ids: string[]): void {
    if (typeof window === 'undefined') return;
    try {
      window.localStorage.setItem(WISHLIST_STORAGE_KEY, JSON.stringify(ids));
    } catch {
      // Ignore quota errors
    }
  }

  private clearLocalStorage(): void {
    if (typeof window === 'undefined') return;
    try {
      window.localStorage.removeItem(WISHLIST_STORAGE_KEY);
    } catch {
      // Ignore storage errors
    }
  }
}
