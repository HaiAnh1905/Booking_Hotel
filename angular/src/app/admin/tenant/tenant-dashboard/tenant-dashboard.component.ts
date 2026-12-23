import { ChangeDetectionStrategy, ChangeDetectorRef, Component, DestroyRef, OnInit, inject } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { merge } from 'rxjs';
import { CommonModule } from '@angular/common';
import { RouterModule } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { LocalizationPipe } from '@abp/ng.core';
import { TenantDashboardOverviewDto, TenantDashboardService } from '../../services/tenant-dashboard.service';
import { RealtimeConnectionService } from '../../../shared/services/realtime/realtime-connection.service';
import { RealtimeModules } from '../../../shared/services/realtime/realtime.models';
import {
  BhDateRangePickerComponent,
  DateRangeChangeEvent,
} from '../../../shared/components/date-range-picker/bh-date-range-picker.component';

@Component({
  selector: 'bh-tenant-dashboard',
  standalone: true,
  imports: [CommonModule, RouterModule, FormsModule, LocalizationPipe, BhDateRangePickerComponent],
  templateUrl: './tenant-dashboard.component.html',
  styleUrls: ['./tenant-dashboard.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TenantDashboardComponent implements OnInit {
  private dashboardService = inject(TenantDashboardService);
  private realtime = inject(RealtimeConnectionService);
  private destroyRef = inject(DestroyRef);
  private cdr = inject(ChangeDetectorRef);

  isLoading = true;
  startDate: string = '';
  endDate: string = '';

  overview: TenantDashboardOverviewDto = {
    chainName: '',
    totalHotelCount: 0,
    operatingBranchCount: 0,
    suspendedBranchCount: 0,
    totalStaffCount: 0,
    totalBookingCount: 0,
    monthlyCashRevenue: 0,
    averageOccupancyPercent: 0,
    averageRevPar: 0,
    averageAdr: 0,
    branches: [],
  };

  ngOnInit(): void {
    const now = new Date();
    const firstDay = new Date(now.getFullYear(), now.getMonth(), 1);
    this.startDate = this.formatDateInput(firstDay);
    this.endDate = this.formatDateInput(now);
    this.loadOverview();

    merge(
      this.realtime.onModules$([RealtimeModules.Bookings, RealtimeModules.Rooms, RealtimeModules.StayOperations, RealtimeModules.Dashboard, RealtimeModules.Staff], 400),
      this.realtime.reconnected$
    )
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => this.loadOverview());
  }

  private formatDateInput(date: Date): string {
    const year = date.getFullYear();
    const month = String(date.getMonth() + 1).padStart(2, '0');
    const day = String(date.getDate()).padStart(2, '0');
    return `${year}-${month}-${day}`;
  }

  loadOverview(): void {
    this.isLoading = true;
    this.cdr.markForCheck();

    this.dashboardService
      .getOverview({
        startDate: this.startDate || undefined,
        endDate: this.endDate || undefined,
      })
      .subscribe({
        next: (data) => {
          this.overview = data;
          this.isLoading = false;
          this.cdr.markForCheck();
        },
        error: () => {
          this.isLoading = false;
          this.cdr.markForCheck();
        },
      });
  }

  onDateRangeChange(event: DateRangeChangeEvent): void {
    this.startDate = event.startDate;
    this.endDate = event.endDate;
    if (this.startDate && this.endDate) {
      this.loadOverview();
    }
  }

  get formatRevenue(): string {
    return new Intl.NumberFormat('vi-VN', { style: 'currency', currency: 'VND' }).format(
      this.overview.monthlyCashRevenue || 0
    );
  }

  get formatRevPar(): string {
    return new Intl.NumberFormat('vi-VN', { style: 'currency', currency: 'VND' }).format(
      this.overview.averageRevPar || 0
    );
  }

  get formatAdr(): string {
    return new Intl.NumberFormat('vi-VN', { style: 'currency', currency: 'VND' }).format(
      this.overview.averageAdr || 0
    );
  }

  get formatOccupancy(): string {
    return (this.overview.averageOccupancyPercent || 0).toFixed(1) + '%';
  }

  get sortedBranches() {
    return [...(this.overview.branches || [])].sort((a, b) => b.revPar - a.revPar);
  }
}
