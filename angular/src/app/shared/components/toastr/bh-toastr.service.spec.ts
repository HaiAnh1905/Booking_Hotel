import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { BhToastrService } from './bh-toastr.service';

describe('BhToastrService', () => {
  let service: BhToastrService;

  beforeEach(() => {
    vi.useFakeTimers();
    TestBed.configureTestingModule({});
    service = TestBed.inject(BhToastrService);
  });

  afterEach(() => {
    service.clearAll();
    vi.useRealTimers();
  });

  it('shows 5th toast briefly, animates oldest toast leaving, then settles at 4 newest toasts', () => {
    service.warning('msg-1');
    service.warning('msg-2');
    service.warning('msg-3');
    service.warning('msg-4');
    expect(service.toasts().map(t => t.messageKey)).toEqual(['msg-1', 'msg-2', 'msg-3', 'msg-4']);

    // Stage 1: 5th toast appears first (all 5 active briefly)
    service.info('msg-5');
    expect(service.toasts().map(t => t.messageKey)).toEqual(['msg-1', 'msg-2', 'msg-3', 'msg-4', 'msg-5']);
    expect(service.toasts()[0].leaving).toBe(false);

    // Stage 2: After EVICT_DELAY_MS, oldest toast enters leaving state (slides inward & collapses)
    vi.advanceTimersByTime(BhToastrService.EVICT_DELAY_MS);
    expect(service.toasts().length).toBe(5);
    expect(service.toasts()[0].leaving).toBe(true);
    expect(service.toasts().slice(1).every(t => !t.leaving)).toBe(true);

    // Stage 3: After LEAVE_DURATION_MS, oldest toast is removed and 4 newest remain
    vi.advanceTimersByTime(BhToastrService.LEAVE_DURATION_MS);
    expect(service.toasts().map(t => t.messageKey)).toEqual(['msg-2', 'msg-3', 'msg-4', 'msg-5']);
  });

  it('animates leaving before removing when duration expires', () => {
    service.success('auto-msg', 'Toastr:Success', 1500);
    expect(service.toasts().length).toBe(1);

    vi.advanceTimersByTime(1500);
    expect(service.toasts().length).toBe(1);
    expect(service.toasts()[0].leaving).toBe(true);

    vi.advanceTimersByTime(BhToastrService.LEAVE_DURATION_MS);
    expect(service.toasts().length).toBe(0);
  });
});
