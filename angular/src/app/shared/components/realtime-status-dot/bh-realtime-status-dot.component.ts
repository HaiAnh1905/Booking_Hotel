import { CommonModule } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { LocalizationPipe } from '@abp/ng.core';
import { RealtimeConnectionService } from '../../services/realtime/realtime-connection.service';

@Component({
  selector: 'bh-realtime-status-dot',
  standalone: true,
  imports: [CommonModule, LocalizationPipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (state() !== 'disconnected') {
      <span
        class="bh-rt-pill"
        [class.is-live]="state() === 'connected'"
        [class.is-reconnecting]="state() === 'reconnecting' || state() === 'connecting'"
        [attr.title]="labelKey() | abpLocalization"
        role="status"
        aria-live="polite"
      >
        <span class="bh-rt-dot"></span>
        <span class="bh-rt-text">{{ labelKey() | abpLocalization }}</span>
      </span>
    }
  `,
  styles: [`
    .bh-rt-pill {
      display: inline-flex;
      align-items: center;
      gap: 6px;
      padding: 4px 10px;
      border-radius: 999px;
      font-size: 12px;
      font-weight: 600;
      line-height: 1;
      border: 1px solid rgba(15, 23, 42, 0.1);
      background: rgba(255, 255, 255, 0.85);
      color: #334155;
      white-space: nowrap;
      user-select: none;
    }
    .bh-rt-dot {
      width: 7px;
      height: 7px;
      border-radius: 50%;
      flex-shrink: 0;
    }
    .bh-rt-pill.is-live {
      color: #15803d;
      border-color: rgba(21, 128, 61, 0.22);
      background: rgba(240, 253, 244, 0.9);
    }
    .bh-rt-pill.is-live .bh-rt-dot {
      background: #22c55e;
      box-shadow: 0 0 0 3px rgba(34, 197, 94, 0.2);
    }
    .bh-rt-pill.is-reconnecting {
      color: #b45309;
      border-color: rgba(180, 83, 9, 0.25);
      background: rgba(255, 251, 235, 0.95);
    }
    .bh-rt-pill.is-reconnecting .bh-rt-dot {
      background: #f59e0b;
      animation: bhRtPulse 1.2s ease-in-out infinite;
    }
    @keyframes bhRtPulse {
      0%, 100% { opacity: 1; transform: scale(1); }
      50% { opacity: 0.4; transform: scale(0.8); }
    }
    @media (max-width: 768px) {
      .bh-rt-text { display: none; }
      .bh-rt-pill { padding: 6px; }
    }
  `],
})
export class BhRealtimeStatusDotComponent {
  private readonly realtime = inject(RealtimeConnectionService);
  readonly state = this.realtime.connectionState;

  readonly labelKey = computed(() => {
    switch (this.state()) {
      case 'connected':
        return 'Realtime:Status:Live';
      case 'reconnecting':
      case 'connecting':
        return 'Realtime:Status:Reconnecting';
      default:
        return 'Realtime:Status:Disconnected';
    }
  });
}
