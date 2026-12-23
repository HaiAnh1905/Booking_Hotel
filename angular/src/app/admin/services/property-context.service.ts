import { Injectable, computed, inject, signal } from '@angular/core';
import { ConfigStateService } from '@abp/ng.core';

export interface HotelItemDto {
  id: string;
  name: string;
  code: string;
  address?: string;
  isPrimary?: boolean;
}

const STORAGE_KEY = 'bh_active_hotel_id';
const STORAGE_USER_KEY = 'bh_active_hotel_user_id';

@Injectable({
  providedIn: 'root',
})
export class PropertyContextService {
  private readonly configState = inject(ConfigStateService, { optional: true });
  private lastKnownUserId: string | null = null;

  readonly currentHotelId = signal<string | null>(null);
  readonly assignedHotels = signal<HotelItemDto[]>([]);
  readonly isLoading = signal<boolean>(false);

  readonly currentHotel = computed(() => {
    const id = this.currentHotelId();
    if (!id) return this.assignedHotels()[0] || null;
    return (
      this.assignedHotels().find(h => h.id.toLowerCase() === id.toLowerCase()) ||
      this.assignedHotels()[0] ||
      null
    );
  });

  constructor() {
    this.initializeContext();
    this.watchCurrentUserChanges();
  }

  private initializeContext(): void {
    // 1. Ưu tiên đọc trực tiếp từ URL query param (?hotelId=...) ngay khi khởi tạo service
    let initialId: string | null = null;
    if (typeof window !== 'undefined' && window.location?.search) {
      const params = new URLSearchParams(window.location.search);
      initialId = params.get('hotelId');
    }

    // 2. Nếu không có trên URL, đọc từ sessionStorage của tab hiện tại (chỉ dùng nếu khớp user hiện tại)
    if (!initialId && typeof sessionStorage !== 'undefined') {
      const savedUserId = sessionStorage.getItem(STORAGE_USER_KEY);
      const currentUserId = this.getCurrentUserId();
      if (!currentUserId || !savedUserId || savedUserId === currentUserId) {
        initialId = sessionStorage.getItem(STORAGE_KEY);
      } else {
        sessionStorage.removeItem(STORAGE_KEY);
        sessionStorage.removeItem(STORAGE_USER_KEY);
      }
    }

    if (initialId) {
      this.currentHotelId.set(initialId);
      this.persistActiveHotel(initialId);
    }
  }

  private watchCurrentUserChanges(): void {
    if (!this.configState) return;
    this.lastKnownUserId = this.getCurrentUserId();

    this.configState.getOne$('currentUser').subscribe((user: any) => {
      const nextUserId: string | null = user?.isAuthenticated && user?.id ? String(user.id) : null;
      const savedOwner = typeof sessionStorage !== 'undefined' ? sessionStorage.getItem(STORAGE_USER_KEY) : null;

      // Đăng xuất hoặc đổi sang tài khoản khác → xóa sạch ngữ cảnh khách sạn cũ
      if (!nextUserId) {
        if (this.lastKnownUserId || this.currentHotelId() || this.assignedHotels().length > 0) {
          this.clear();
        }
        this.lastKnownUserId = null;
        return;
      }

      if ((this.lastKnownUserId && this.lastKnownUserId !== nextUserId) || (savedOwner && savedOwner !== nextUserId)) {
        this.clear();
      }
      this.lastKnownUserId = nextUserId;
    });
  }

  private getCurrentUserId(): string | null {
    const user = this.configState?.getOne('currentUser') as any;
    return user?.isAuthenticated && user?.id ? String(user.id) : null;
  }

  private persistActiveHotel(hotelId: string): void {
    if (typeof sessionStorage === 'undefined') return;
    sessionStorage.setItem(STORAGE_KEY, hotelId);
    const uid = this.getCurrentUserId();
    if (uid) {
      sessionStorage.setItem(STORAGE_USER_KEY, uid);
    }
  }

  clear(): void {
    this.assignedHotels.set([]);
    this.currentHotelId.set(null);
    if (typeof sessionStorage !== 'undefined') {
      sessionStorage.removeItem(STORAGE_KEY);
      sessionStorage.removeItem(STORAGE_USER_KEY);
    }
  }

  setAssignedHotels(hotels: HotelItemDto[]): void {
    if (!hotels || hotels.length === 0) {
      this.clear();
      return;
    }

    this.assignedHotels.set(hotels);

    const currentId = this.currentHotelId();
    // Nếu currentId hiện tại đã có và thuộc danh sách cơ sở được phân công, giữ nguyên
    if (currentId && hotels.some(h => h.id.toLowerCase() === currentId.toLowerCase())) {
      this.persistActiveHotel(currentId);
      return;
    }

    // Nếu chưa có hoặc currentId không thuộc danh sách được phân công, gán cơ sở chính hoặc cơ sở đầu tiên
    const primary = hotels.find(h => h.isPrimary) || hotels[0];
    this.setActiveHotel(primary.id);
  }

  setActiveHotel(hotelId: string): void {
    this.currentHotelId.set(hotelId);
    this.persistActiveHotel(hotelId);
  }
}
