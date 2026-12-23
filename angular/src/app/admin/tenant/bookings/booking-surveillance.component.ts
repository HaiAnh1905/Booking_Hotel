import {
  ChangeDetectionStrategy,
  ChangeDetectorRef,
  Component,
  OnInit,
  inject,
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { LocalizationPipe, LocalizationService } from '@abp/ng.core';
import {
  GetBookingSurveillanceInput,
  TenantBookingSurveillanceDto,
  TenantDashboardService,
} from '../../services/tenant-dashboard.service';
import { HotelLookupDto, HotelService } from '../../services/hotel.service';
import { BookingDetailModalComponent } from './booking-detail-modal.component';
import { bindRealtimeRefresh } from '../../../shared/services/realtime/realtime-connection.service';
import { RealtimeModules } from '../../../shared/services/realtime/realtime.models';
import {
  BhSearchableSelectComponent,
  SelectOption,
} from '../../../shared/components/searchable-select/bh-searchable-select.component';

import { BhDatePipe } from '../../../shared/pipes/bh-date.pipe';
@Component({
  selector: 'bh-booking-surveillance',
  standalone: true,
  imports: [
    BhDatePipe,
    CommonModule,
    FormsModule,
    LocalizationPipe,
    BookingDetailModalComponent,
    BhSearchableSelectComponent,
  ],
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
  hotels: HotelLookupDto[] = [];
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

  constructor() {
    bindRealtimeRefresh([RealtimeModules.Bookings, RealtimeModules.StayOperations], () => {
      this.loadBookings();
    });
  }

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
      {
        value: 'PendingPayment',
        label: this.localization.instant('CustomerBooking:BookingStatus:PendingPayment'),
      },
      {
        value: 'PendingConfirmation',
        label: this.localization.instant('CustomerBooking:BookingStatus:PendingConfirmation'),
      },
      {
        value: 'Confirmed',
        label: this.localization.instant('CustomerBooking:BookingStatus:Confirmed'),
      },
      {
        value: 'CheckedIn',
        label: this.localization.instant('CustomerBooking:BookingStatus:CheckedIn'),
      },
      {
        value: 'Completed',
        label: this.localization.instant('CustomerBooking:BookingStatus:Completed'),
      },
      {
        value: 'Cancelled',
        label: this.localization.instant('CustomerBooking:BookingStatus:Cancelled'),
      },
      { value: 'NoShow', label: this.localization.instant('CustomerBooking:BookingStatus:NoShow') },
      {
        value: 'Rejected',
        label: this.localization.instant('CustomerBooking:BookingStatus:Rejected'),
      },
    ];
    this.paymentStatusOptions = [
      { value: '', label: this.localization.instant('TenantBookings:PaymentAll') },
      {
        value: 'FullyPaid',
        label: this.localization.instant('CustomerBooking:PaymentStatus:Paid'),
      },
      {
        value: 'PartiallyPaid',
        label: this.localization.instant('CustomerBooking:PaymentStatus:PartiallyPaid'),
      },
      { value: 'Unpaid', label: this.localization.instant('CustomerBooking:PaymentStatus:Unpaid') },
      {
        value: 'Refunded',
        label: this.localization.instant('CustomerBooking:PaymentStatus:Refunded'),
      },
    ];
  }

  getStatusLabel(status: string): string {
    const key = `CustomerBooking:BookingStatus:${status}`;
    const localized = this.localization.instant(key);
    return localized !== key ? localized : status;
  }

  getPaymentStatusLabel(paymentStatus: string): string {
    const normalized = paymentStatus === 'FullyPaid' ? 'Paid' : paymentStatus;
    const key = `CustomerBooking:PaymentStatus:${normalized}`;
    const localized = this.localization.instant(key);
    return localized !== key ? localized : paymentStatus;
  }

  getStatusBadgeClass(status: string): string {
    switch (status) {
      case 'Confirmed':
        return 'bg-primary-subtle text-primary';
      case 'CheckedIn':
        return 'bg-info-subtle text-info';
      case 'Completed':
        return 'bg-success-subtle text-success';
      case 'PendingPayment':
      case 'PendingConfirmation':
        return 'bg-warning-subtle text-warning-emphasis';
      case 'Cancelled':
      case 'Rejected':
      case 'NoShow':
        return 'bg-danger-subtle text-danger';
      default:
        return 'bg-secondary-subtle text-secondary';
    }
  }

  getPaymentBadgeClass(paymentStatus: string): string {
    switch (paymentStatus) {
      case 'FullyPaid':
      case 'Paid':
        return 'bg-success-subtle text-success';
      case 'PartiallyPaid':
        return 'bg-warning-subtle text-warning-emphasis';
      case 'Refunded':
        return 'bg-info-subtle text-info';
      case 'Unpaid':
        return 'bg-secondary-subtle text-secondary';
      default:
        return 'bg-secondary-subtle text-secondary';
    }
  }

  loadHotels(): void {
    this.hotelService.getLookup().subscribe({
      next: items => {
        this.hotels = items || [];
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
      next: res => {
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
