import { Injectable, signal } from '@angular/core';
import { BhToastMessage, ToastType } from '../../models/ui-models';

@Injectable({
  providedIn: 'root',
})
export class BhToastrService {
  static readonly MAX_VISIBLE_TOASTS = 4;
  static readonly EVICT_DELAY_MS = 180;
  static readonly LEAVE_DURATION_MS = 380;

  private readonly toastsSignal = signal<BhToastMessage[]>([]);
  private readonly autoTimers = new Map<string, ReturnType<typeof setTimeout>>();
  private readonly evictTimers = new Map<string, ReturnType<typeof setTimeout>>();
  private readonly leaveTimers = new Map<string, ReturnType<typeof setTimeout>>();
  readonly toasts = this.toastsSignal.asReadonly();

  success(messageKey: string, titleKey: string = 'Toastr:Success', durationMs: number = 4000): void {
    this.addToast('success', messageKey, titleKey, durationMs);
  }

  error(messageKey: string, titleKey: string = 'Toastr:Error', durationMs: number = 5000): void {
    this.addToast('error', messageKey, titleKey, durationMs);
  }

  warning(messageKey: string, titleKey: string = 'Toastr:Warning', durationMs: number = 4500): void {
    this.addToast('warning', messageKey, titleKey, durationMs);
  }

  info(messageKey: string, titleKey: string = 'Toastr:Info', durationMs: number = 4000): void {
    this.addToast('info', messageKey, titleKey, durationMs);
  }

  remove(id: string): void {
    this.beginLeave(id);
  }

  clearAll(): void {
    for (const timer of this.autoTimers.values()) clearTimeout(timer);
    for (const timer of this.evictTimers.values()) clearTimeout(timer);
    for (const timer of this.leaveTimers.values()) clearTimeout(timer);
    this.autoTimers.clear();
    this.evictTimers.clear();
    this.leaveTimers.clear();
    this.toastsSignal.set([]);
  }

  private addToast(type: ToastType, messageKey: string, titleKey: string, durationMs: number): void {
    const id = `toast-${Date.now()}-${Math.random().toString(36).substring(2, 7)}`;
    const newToast: BhToastMessage = {
      id,
      type,
      titleKey,
      messageKey,
      durationMs,
      timestamp: new Date(),
      leaving: false,
    };

    this.toastsSignal.update(toasts => [...toasts, newToast]);

    if (durationMs > 0) {
      const timer = setTimeout(() => {
        this.beginLeave(id);
      }, durationMs);
      this.autoTimers.set(id, timer);
    }

    this.scheduleOverflowEviction();
  }

  private scheduleOverflowEviction(): void {
    const active = this.toastsSignal().filter(t => !t.leaving);
    const overflow = active.length - BhToastrService.MAX_VISIBLE_TOASTS;
    if (overflow <= 0) {
      return;
    }

    // If > 5 active toasts arrived rapidly, immediately start leaving the extra oldest ones
    // while keeping the 5th-to-4th transition beat (EVICT_DELAY_MS) so 5 appear briefly before #1 exits
    for (let i = 0; i < overflow; i++) {
      const target = active[i];
      const remainingAfterThis = active.length - i;
      const shouldExitImmediately = remainingAfterThis > BhToastrService.MAX_VISIBLE_TOASTS + 1;

      if (shouldExitImmediately) {
        this.clearEvictTimer(target.id);
        this.beginLeave(target.id);
      } else if (!this.evictTimers.has(target.id)) {
        const timer = setTimeout(() => {
          this.evictTimers.delete(target.id);
          this.beginLeave(target.id);
        }, BhToastrService.EVICT_DELAY_MS);
        this.evictTimers.set(target.id, timer);
      }
    }
  }

  private beginLeave(id: string): void {
    this.clearAutoTimer(id);
    this.clearEvictTimer(id);

    const existing = this.toastsSignal().find(t => t.id === id);
    if (!existing || existing.leaving) {
      return;
    }

    this.toastsSignal.update(toasts =>
      toasts.map(t => (t.id === id ? { ...t, leaving: true } : t))
    );

    const timer = setTimeout(() => {
      this.leaveTimers.delete(id);
      this.toastsSignal.update(toasts => toasts.filter(t => t.id !== id));
    }, BhToastrService.LEAVE_DURATION_MS);
    this.leaveTimers.set(id, timer);
  }

  private clearAutoTimer(id: string): void {
    const timer = this.autoTimers.get(id);
    if (timer !== undefined) {
      clearTimeout(timer);
      this.autoTimers.delete(id);
    }
  }

  private clearEvictTimer(id: string): void {
    const timer = this.evictTimers.get(id);
    if (timer !== undefined) {
      clearTimeout(timer);
      this.evictTimers.delete(id);
    }
  }
}

