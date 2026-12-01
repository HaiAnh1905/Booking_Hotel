import {
  ChangeDetectionStrategy,
  Component,
  EventEmitter,
  Input,
  OnChanges,
  Output,
  SimpleChanges,
  inject,
  signal,
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { LocalizationPipe, LocalizationService } from '@abp/ng.core';
import { BhLoadingSpinnerComponent } from '../../../../shared/components/loading-spinner/bh-loading-spinner.component';
import { BhToastrService } from '../../../../shared/components/toastr/bh-toastr.service';
import {
  CheckTimelineTimeConflictResultDto,
  FrontdeskTimelineService,
  TimelineBookingConflictItemDto,
  TimelineTurnoverStatus,
} from '../../../services/frontdesk/frontdesk-timeline.service';

export interface ReassignConflictRequest {
  bookingId: string;
  bookingCode: string;
  guestName: string;
  bookingStatus: number;
  fromRoomId: string;
  fromRoomNumber: string;
  suggestedRoomId?: string;
}

@Component({
  selector: 'bh-frontdesk-time-conflict-modal',
  standalone: true,
  imports: [CommonModule, FormsModule, LocalizationPipe, BhLoadingSpinnerComponent],
  templateUrl: './frontdesk-time-conflict-modal.component.html',
  styleUrls: ['./frontdesk-time-conflict-modal.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FrontdeskTimeConflictModalComponent implements OnChanges {
  private readonly timelineService = inject(FrontdeskTimelineService);
  private readonly toastr = inject(BhToastrService);
  private readonly localization = inject(LocalizationService);

  readonly TimelineTurnoverStatus = TimelineTurnoverStatus;

  @Input() isOpen = false;
  @Input() hotelId = '';
  @Input() bookingId = '';
  @Input() bookingCode = '';
  @Input() guestFullName = '';
  @Input() roomId: string | null = null;
  @Input() roomNumber: string | null = null;
  @Input() currentCheckInDateTime = '';
  @Input() currentCheckOutDateTime = '';
  @Input() refreshTrigger = 0;

  @Output() closed = new EventEmitter<void>();
  @Output() reassignConflictBooking = new EventEmitter<ReassignConflictRequest>();

  readonly isChecking = signal<boolean>(false);
  readonly proposedCheckInLocal = signal<string>('');
  readonly proposedCheckOutLocal = signal<string>('');
  readonly result = signal<CheckTimelineTimeConflictResultDto | null>(null);

  ngOnChanges(changes: SimpleChanges): void {
    if (this.isOpen && (changes['isOpen'] || changes['bookingId'] || changes['roomId'])) {
      this.proposedCheckInLocal.set(this.toDateTimeLocalInput(this.currentCheckInDateTime));
      // Default simulation: +2 hours late check-out so Receptionist sees impact immediately
      const defaultLateOut = this.addHoursToIso(this.currentCheckOutDateTime, 2);
      this.proposedCheckOutLocal.set(this.toDateTimeLocalInput(defaultLateOut));
      this.result.set(null);
      if (this.hotelId && this.bookingId) {
        this.runCheck();
      }
    } else if (this.isOpen && changes['refreshTrigger'] && this.result()) {
      this.runCheck();
    }
  }

  applyQuickLateHours(hours: number): void {
    const updated = this.addHoursToIso(this.currentCheckOutDateTime, hours);
    this.proposedCheckOutLocal.set(this.toDateTimeLocalInput(updated));
    this.runCheck();
  }

  runCheck(): void {
    if (!this.hotelId || !this.bookingId || this.isChecking()) return;

    this.isChecking.set(true);
    this.timelineService
      .checkTimeConflict({
        hotelId: this.hotelId,
        bookingId: this.bookingId,
        roomId: this.roomId || undefined,
        proposedCheckInDateTime: this.proposedCheckInLocal() || undefined,
        proposedCheckOutDateTime: this.proposedCheckOutLocal() || undefined,
      })
      .subscribe({
        next: res => {
          this.result.set(res);
          this.isChecking.set(false);
        },
        error: err => {
          this.isChecking.set(false);
          const code = err?.error?.error?.code;
          const msg =
            (code && this.localization.instant(code) !== code ? this.localization.instant(code) : null) ||
            err?.error?.error?.message ||
            this.localization.instant('Frontdesk:LoadError');
          this.toastr.error(msg);
        },
      });
  }

  triggerReassignConflict(conflict: TimelineBookingConflictItemDto, suggestedRoomId?: string): void {
    this.reassignConflictBooking.emit({
      bookingId: conflict.conflictingBookingId,
      bookingCode: conflict.conflictingBookingCode,
      guestName: conflict.conflictingGuestName,
      bookingStatus: conflict.conflictingBookingStatus,
      fromRoomId: conflict.roomId,
      fromRoomNumber: conflict.roomNumber,
      suggestedRoomId: suggestedRoomId || conflict.suggestedAlternativeRooms[0]?.roomId,
    });
  }

  close(): void {
    this.closed.emit();
  }

  absMinutes(val: number): number {
    return Math.abs(val);
  }

  private toDateTimeLocalInput(iso: string): string {
    if (!iso) return '';
    // Keep wall-clock YYYY-MM-DDTHH:mm directly if ISO-like
    const match = iso.match(/^(\d{4}-\d{2}-\d{2})T(\d{2}:\d{2})/);
    if (match) {
      return `${match[1]}T${match[2]}`;
    }
    const d = new Date(iso);
    if (isNaN(d.getTime())) return '';
    const pad = (n: number) => String(n).padStart(2, '0');
    return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}`;
  }

  private addHoursToIso(iso: string, hours: number): string {
    if (!iso) return '';
    const localStr = this.toDateTimeLocalInput(iso);
    if (!localStr) return '';
    const [datePart, timePart] = localStr.split('T');
    const [y, m, d] = datePart.split('-').map(Number);
    const [hh, mm] = timePart.split(':').map(Number);
    const dt = new Date(y, m - 1, d, hh + hours, mm, 0);
    const pad = (n: number) => String(n).padStart(2, '0');
    return `${dt.getFullYear()}-${pad(dt.getMonth() + 1)}-${pad(dt.getDate())}T${pad(dt.getHours())}:${pad(dt.getMinutes())}:00`;
  }
}
