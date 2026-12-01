import {
  ChangeDetectionStrategy,
  Component,
  EventEmitter,
  Input,
  OnChanges,
  Output,
  SimpleChanges,
  computed,
  inject,
  signal,
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { LocalizationPipe, LocalizationService } from '@abp/ng.core';
import { BhLoadingSpinnerComponent } from '../../../../shared/components/loading-spinner/bh-loading-spinner.component';
import {
  BhSearchableSelectComponent,
  SelectOption,
} from '../../../../shared/components/searchable-select/bh-searchable-select.component';
import { BhToastrService } from '../../../../shared/components/toastr/bh-toastr.service';
import {
  BookingStatus,
  FrontdeskAvailableRoomDto,
  FrontdeskReservationDetailDto,
  FrontdeskService,
} from '../../../services/frontdesk/frontdesk.service';

export type MultiRoomModalMode = 'assign-rooms' | 'reassign-room';

@Component({
  selector: 'bh-frontdesk-multi-room-assign-modal',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    LocalizationPipe,
    BhLoadingSpinnerComponent,
    BhSearchableSelectComponent,
  ],
  templateUrl: './frontdesk-multi-room-assign-modal.component.html',
  styleUrls: ['./frontdesk-multi-room-assign-modal.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FrontdeskMultiRoomAssignModalComponent implements OnChanges {
  private readonly frontdesk = inject(FrontdeskService);
  private readonly toastr = inject(BhToastrService);
  private readonly localization = inject(LocalizationService);

  @Input() isOpen = false;
  @Input() mode: MultiRoomModalMode = 'assign-rooms';
  @Input() hotelId = '';
  @Input() bookingId = '';
  @Input() bookingCode = '';
  @Input() guestFullName = '';
  @Input() roomTypeName = '';
  @Input() bookingStatus: BookingStatus = BookingStatus.Confirmed;
  @Input() roomsCount = 1;
  @Input() currentRoomIds: string[] = [];
  @Input() fromRoomId: string | null = null;
  @Input() fromRoomNumber: string | null = null;
  @Input() initialTargetRoomId: string | null = null;

  @Output() closed = new EventEmitter<void>();
  @Output() saved = new EventEmitter<FrontdeskReservationDetailDto>();

  readonly isLoading = signal<boolean>(false);
  readonly isSubmitting = signal<boolean>(false);
  readonly availableRooms = signal<FrontdeskAvailableRoomDto[]>([]);
  readonly selectedRoomIds = signal<string[]>([]);
  readonly targetRoomId = signal<string>('');
  readonly reason = signal<string>('');

  readonly maxRooms = computed(() => Math.max(1, this.roomsCount || 1));
  readonly selectedCount = computed(() => this.selectedRoomIds().length);

  readonly targetRoomOptions = computed<SelectOption[]>(() => {
    return this.availableRooms().map(r => {
      const floorLabel = this.localization.instant('Frontdesk:TimelineFloorLabel', String(r.floor));
      const readiness = r.isReadyForImmediateCheckIn
        ? this.localization.instant('Frontdesk:MultiRoomReadyBadge')
        : this.localization.instant('Frontdesk:MultiRoomFutureOnlyBadge');
      return {
        value: r.roomId,
        label: `${r.roomNumber} (${r.roomTypeName})`,
        sublabel: `${floorLabel} • ${readiness}`,
      };
    });
  });

  ngOnChanges(changes: SimpleChanges): void {
    if (
      this.isOpen &&
      this.hotelId &&
      this.bookingId &&
      (changes['isOpen'] || changes['bookingId'] || changes['mode'] || changes['fromRoomId'])
    ) {
      this.reason.set('');
      this.selectedRoomIds.set([...(this.currentRoomIds || [])]);
      this.targetRoomId.set(this.initialTargetRoomId || '');
      this.loadAvailableRooms();
    }
  }

  private loadAvailableRooms(): void {
    this.isLoading.set(true);
    const forCheckIn =
      this.mode === 'reassign-room' && this.bookingStatus === BookingStatus.CheckedIn;
    const excludeRoomId =
      this.mode === 'reassign-room' && this.fromRoomId ? this.fromRoomId : undefined;

    this.frontdesk
      .getAvailableRooms(this.bookingId, this.hotelId, forCheckIn, excludeRoomId)
      .subscribe({
        next: rooms => {
          let filtered = rooms;
          if (this.mode === 'reassign-room') {
            // Exclude rooms already assigned to this same booking
            const existingSet = new Set(this.currentRoomIds || []);
            filtered = rooms.filter(
              r => r.roomId !== this.fromRoomId && !existingSet.has(r.roomId)
            );
          }
          this.availableRooms.set(filtered);
          if (
            this.mode === 'reassign-room' &&
            this.initialTargetRoomId &&
            filtered.some(r => r.roomId === this.initialTargetRoomId)
          ) {
            this.targetRoomId.set(this.initialTargetRoomId);
          } else if (this.mode === 'reassign-room' && !this.targetRoomId() && filtered.length > 0) {
            this.targetRoomId.set(filtered[0].roomId);
          }
          this.isLoading.set(false);
        },
        error: err => {
          this.isLoading.set(false);
          this.toastr.error(this.extractErrorMessage(err));
        },
      });
  }

  isRoomSelected(roomId: string): boolean {
    return this.selectedRoomIds().includes(roomId);
  }

  toggleRoom(roomId: string): void {
    const current = this.selectedRoomIds();
    if (current.includes(roomId)) {
      this.selectedRoomIds.set(current.filter(id => id !== roomId));
      return;
    }

    if (current.length >= this.maxRooms()) {
      this.toastr.warning(
        this.localization.instant('Frontdesk:MultiRoomMaxReached', String(this.maxRooms()))
      );
      return;
    }

    this.selectedRoomIds.set([...current, roomId]);
  }

  submit(): void {
    if (this.isSubmitting()) return;

    if (this.mode === 'reassign-room') {
      if (!this.fromRoomId || !this.targetRoomId()) return;
      const targetRoom = this.availableRooms().find(r => r.roomId === this.targetRoomId());
      this.isSubmitting.set(true);
      this.frontdesk
        .reassignRoom(this.bookingId, {
          hotelId: this.hotelId,
          fromRoomId: this.fromRoomId,
          toRoomId: this.targetRoomId(),
          reason: this.reason().trim() || null,
        })
        .subscribe({
          next: detail => {
            this.isSubmitting.set(false);
            this.toastr.success(
              this.localization.instant(
                'Frontdesk:ReassignSuccess',
                this.fromRoomNumber || '',
                targetRoom?.roomNumber || ''
              )
            );
            this.saved.emit(detail);
          },
          error: err => {
            this.isSubmitting.set(false);
            this.toastr.error(this.extractErrorMessage(err));
          },
        });
      return;
    }

    this.isSubmitting.set(true);
    this.frontdesk
      .assignRooms(this.bookingId, {
        hotelId: this.hotelId,
        roomIds: this.selectedRoomIds(),
        reason: this.reason().trim() || null,
      })
      .subscribe({
        next: detail => {
          this.isSubmitting.set(false);
          this.toastr.success(this.localization.instant('Frontdesk:MultiRoomSaveSuccess'));
          this.saved.emit(detail);
        },
        error: err => {
          this.isSubmitting.set(false);
          this.toastr.error(this.extractErrorMessage(err));
        },
      });
  }

  close(): void {
    if (this.isSubmitting()) return;
    this.closed.emit();
  }

  private extractErrorMessage(err: any): string {
    const code = err?.error?.error?.code;
    if (code) {
      const translated = this.localization.instant(code);
      if (translated && translated !== code) {
        return translated;
      }
    }
    return (
      err?.error?.error?.message ||
      err?.message ||
      this.localization.instant('Frontdesk:LoadError')
    );
  }
}
