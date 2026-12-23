import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  HostListener,
  Input,
  OnChanges,
  OnInit,
  SimpleChanges,
  inject,
  signal,
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { Router } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { LocalizationPipe } from '@abp/ng.core';
import { merge, of, timer } from 'rxjs';
import { catchError, switchMap } from 'rxjs/operators';
import {
  FrontdeskService,
  FrontdeskStayAlertItemDto,
  FrontdeskStayAlertSeverity,
  FrontdeskStayAlertType,
  FrontdeskStayAlertsDto,
} from '../../../services/frontdesk/frontdesk.service';
import { FrontdeskAlertsRefreshService } from '../../services/frontdesk-alerts-refresh.service';
import { RealtimeConnectionService } from '../../../../shared/services/realtime/realtime-connection.service';
import { RealtimeModules } from '../../../../shared/services/realtime/realtime.models';

@Component({
  selector: 'bh-frontdesk-stay-alerts-bell',
  standalone: true,
  imports: [CommonModule, LocalizationPipe],
  templateUrl: './frontdesk-stay-alerts-bell.component.html',
  styleUrls: ['./frontdesk-stay-alerts-bell.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FrontdeskStayAlertsBellComponent implements OnInit, OnChanges {
  private readonly frontdeskService = inject(FrontdeskService);
  private readonly refreshBus = inject(FrontdeskAlertsRefreshService);
  private readonly realtime = inject(RealtimeConnectionService);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  private readonly elementRef = inject(ElementRef<HTMLElement>);

  @Input() hotelId: string | null = null;

  readonly isOpen = signal<boolean>(false);
  readonly isLoading = signal<boolean>(false);
  readonly alerts = signal<FrontdeskStayAlertsDto | null>(null);

  readonly AlertType = FrontdeskStayAlertType;
  readonly Severity = FrontdeskStayAlertSeverity;

  ngOnInit(): void {
    // Q3: Keep 60s clock-based polling for RM-020 stay alerts + instant refresh on StayOperations / Bookings
    merge(
      timer(0, 60000),
      this.refreshBus.refresh$,
      this.realtime.onModules$([RealtimeModules.StayOperations, RealtimeModules.Bookings], 300),
      this.realtime.reconnected$
    )
      .pipe(
        switchMap(() => {
          if (!this.hotelId) {
            return of(null);
          }
          this.isLoading.set(true);
          return this.frontdeskService.getStayAlerts(this.hotelId).pipe(
            catchError(() => of(null))
          );
        }),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe(res => {
        if (res) {
          this.alerts.set(res);
        }
        this.isLoading.set(false);
      });
  }

  ngOnChanges(changes: SimpleChanges): void {
    if (changes['hotelId'] && this.hotelId) {
      this.refreshNow();
    }
  }

  toggleDropdown(): void {
    const next = !this.isOpen();
    this.isOpen.set(next);
    if (next) {
      this.refreshNow();
    }
  }

  refreshNow(event?: Event): void {
    event?.stopPropagation();
    if (!this.hotelId) return;
    this.isLoading.set(true);
    this.frontdeskService.getStayAlerts(this.hotelId).subscribe({
      next: res => {
        this.alerts.set(res);
        this.isLoading.set(false);
      },
      error: () => {
        this.isLoading.set(false);
      },
    });
  }

  navigateAction(
    item: FrontdeskStayAlertItemDto,
    action: 'checkout' | 'late-checkout' | 'extend' | 'detail',
    event?: Event,
  ): void {
    event?.stopPropagation();
    this.isOpen.set(false);
    if (action === 'checkout') {
      this.router.navigate(['/frontdesk/check-in-out'], {
        queryParams: { tab: 'checkout', bookingId: item.bookingId },
      });
      return;
    }

    this.router.navigate(['/frontdesk/reservations'], {
      queryParams: { bookingId: item.bookingId, action },
    });
  }

  @HostListener('document:click', ['$event'])
  onDocumentClick(event: MouseEvent): void {
    if (!this.isOpen()) return;
    if (!this.elementRef.nativeElement.contains(event.target as Node)) {
      this.isOpen.set(false);
    }
  }
}
