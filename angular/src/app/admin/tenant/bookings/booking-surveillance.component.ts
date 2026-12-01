import { ChangeDetectionStrategy, ChangeDetectorRef, Component, OnInit, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { LocalizationPipe, LocalizationService } from '@abp/ng.core';
import { GetBookingSurveillanceInput, TenantBookingSurveillanceDto, TenantDashboardService } from '../../services/tenant-dashboard.service';
import { HotelDto, HotelService } from '../../services/hotel.service';
import { BookingDetailModalComponent } from './booking-detail-modal.component';
import {
  BhSearchableSelectComponent,
  SelectOption,
} from '../../../shared/components/searchable-select/bh-searchable-select.component';

@Component({
  selector: 'bh-booking-surveillance',
  standalone: true,
  imports: [CommonModule, FormsModule, LocalizationPipe, BookingDetailModalComponent, BhSearchableSelectComponent],
  templateUrl: './booking-surveillance.component.html',
  styleUrls: ['./booking-surveillance.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BookingSurveillanceComponent implements OnInit {
  private cdr = inject(ChangeDetectorRef);
  private dashboardService = inject(TenantDashboardService);
  private hotelService = inject(HotelService);
  private localization = inject(LocalizationService);

  bookings: TenantBookingSurveillanceDto[] = [];
  hotels: HotelDto[] = [];
  hotelOptions: SelectOption[] = [];
  statusOptions: SelectOption[] = [];
  paymentStatusOptions: SelectOption[] = [];
  isLoading = false;

  searchQuery = '';
  selectedHotelId = '';
  selectedStatus = '';
  selectedPaymentStatus = '';

  isDetailModalOpen = false;
  selectedBookingForDetail: TenantBookingSurveillanceDto | null = null;

  ngOnInit(): void {
    this.buildStaticOptions();
    this.loadHotels();
    this.loadBookings();
  }

  private buildStaticOptions(): void {
    this.hotelOptions = [
      { value: '', label: this.localization.instant('TenantBookings:FilterHotel') },
      ...this.hotels.map(h => ({ value: h.id, label: `${h.code} - ${h.name}` })),
    ];
    this.statusOptions = [
      { value: '', label: this.localization.instant('TenantBookings:FilterStatus') },
      { value: 'Confirmed', label: 'Confirmed' },
      { value: 'CheckedIn', label: 'CheckedIn' },
      { value: 'Completed', label: 'Completed' },
      { value: 'Cancelled', label: 'Cancelled' },
    ];
    this.paymentStatusOptions = [
      { value: '', label: this.localization.instant('TenantBookings:PaymentAll') },
      { value: 'FullyPaid', label: this.localization.instant('TenantBookings:PaymentFullyPaid') },
      { value: 'PartiallyPaid', label: this.localization.instant('TenantBookings:PaymentPartiallyPaid') },
      { value: 'Unpaid', label: this.localization.instant('TenantBookings:PaymentUnpaid') },
    ];
  }

  loadHotels(): void {
    this.hotelService.getList({ maxResultCount: 1000 }).subscribe({
      next: (res) => {
        this.hotels = res.items || [];
        this.hotelOptions = [
          { value: '', label: this.localization.instant('TenantBookings:FilterHotel') },
          ...this.hotels.map(h => ({ value: h.id, label: `${h.code} - ${h.name}` })),
        ];
        this.cdr.markForCheck();
      },
    });
  }

  loadBookings(): void {
    this.isLoading = true;
    this.cdr.markForCheck();

    const input: GetBookingSurveillanceInput = {
      hotelId: this.selectedHotelId || undefined,
      status: this.selectedStatus || undefined,
      paymentStatus: this.selectedPaymentStatus || undefined,
      filter: this.searchQuery || undefined,
      maxResultCount: 100,
    };

    this.dashboardService.getSurveillanceBookings(input).subscribe({
      next: (res) => {
        this.bookings = res.items || [];
        this.isLoading = false;
        this.cdr.markForCheck();
      },
      error: () => {
        this.isLoading = false;
        this.cdr.markForCheck();
      },
    });
  }

  onFilterChange(): void {
    this.loadBookings();
  }

  openDetail(booking: TenantBookingSurveillanceDto): void {
    this.selectedBookingForDetail = booking;
    this.isDetailModalOpen = true;
  }
}
