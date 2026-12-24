import { DestroyRef, Injectable, inject } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import {
  NavigationCancel,
  NavigationEnd,
  NavigationError,
  NavigationStart,
  Router,
} from '@angular/router';

export interface ScrollSnapshot {
  windowY: number;
  containerY: number;
  url: string;
  capturedAt: number;
}

export interface ScrollToTopOptions {
  target?: HTMLElement | string | null;
  behavior?: ScrollBehavior;
}

interface PendingNavigationContext {
  id: number;
  trigger: 'imperative' | 'popstate' | 'hashchange';
  restoredId: number | null;
  outgoingPath: string;
}

const SCROLL_CONTAINER_SELECTOR = '.page-body, .bh-mgmt-content';
const MAX_ID_SNAPSHOTS = 100;
const MAX_URL_SNAPSHOTS = 50;
const MAX_RESTORE_MS = 2500;
const HEIGHT_TOLERANCE_PX = 24;
const SCROLL_ABORT_KEYS = new Set([
  'ArrowUp',
  'ArrowDown',
  'PageUp',
  'PageDown',
  'Home',
  'End',
  ' ',
  'Spacebar',
]);

@Injectable({
  providedIn: 'root',
})
export class ScrollRestorationService {
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);

  private initialized = false;
  private activeNavigationId: number | null = null;
  private activeRouteUrl = '';
  private activeRoutePath = '';
  private pendingNavigation: PendingNavigationContext | null = null;

  private readonly snapshotsById = new Map<number, ScrollSnapshot>();
  private readonly snapshotsByUrl = new Map<string, ScrollSnapshot>();

  private mutationObserver: MutationObserver | null = null;
  private restoreTimeoutId: ReturnType<typeof setTimeout> | null = null;
  private restoreRafId: number | null = null;
  private forwardConfirmRafId: number | null = null;
  private removeUserAbortListeners: (() => void) | null = null;

  constructor() {
    this.destroyRef.onDestroy(() => {
      this.cancelPendingRestore();
    });
  }

  /**
   * Idempotently binds Angular Router event listeners and sets history.scrollRestoration = 'manual'.
   * Called once from AppComponent constructor.
   */
  initialize(): void {
    if (this.initialized) {
      return;
    }
    this.initialized = true;

    if (typeof window !== 'undefined' && 'scrollRestoration' in window.history) {
      try {
        window.history.scrollRestoration = 'manual';
      } catch {
        // Ignore read-only history.scrollRestoration in restricted environments
      }
    }

    this.router.events.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(evt => {
      if (evt instanceof NavigationStart) {
        this.onNavigationStart(evt);
        return;
      }

      if (evt instanceof NavigationCancel || evt instanceof NavigationError) {
        if (this.pendingNavigation?.id === evt.id) {
          this.pendingNavigation = null;
        }
        return;
      }

      if (evt instanceof NavigationEnd) {
        this.onNavigationEnd(evt);
      }
    });
  }

  /**
   * Immediately scrolls the active page/portal container (or a targeted sub-section/modal container)
   * back to its top edge. Used by pagination controls (Q2: A).
   * - When `target` resolves to a scrollable container (`overflowY` is `auto`/`scroll`/`overlay`
   *   with overflow, or `scrollTop > 0`), resets `el.scrollTop = 0`.
   * - When `target` resolves to a non-scrollable in-page section (e.g. `#hotel-reviews-section`),
   *   calls `el.scrollIntoView({ behavior, block: 'start' })`.
   */
  scrollToTop(options?: ScrollToTopOptions): void {
    this.cancelPendingRestore();

    if (typeof window === 'undefined' || typeof document === 'undefined') {
      return;
    }

    const behavior: ScrollBehavior = options?.behavior ?? 'auto';
    const targetRef = options?.target;

    if (targetRef) {
      const targetEl =
        typeof targetRef === 'string'
          ? document.querySelector<HTMLElement>(targetRef)
          : targetRef;

      if (targetEl) {
        if (this.isScrollableContainer(targetEl)) {
          if (typeof targetEl.scrollTo === 'function') {
            targetEl.scrollTo({ top: 0, left: 0, behavior });
          }
          targetEl.scrollTop = 0;
        } else if (typeof targetEl.scrollIntoView === 'function') {
          targetEl.scrollIntoView({ behavior, block: 'start' });
        }
        return;
      }
    }

    this.applyGlobalTopReset(behavior);
  }

  /**
   * Cancels any active async Back/Forward restoration observer/timers and pending top-confirm frame.
   */
  cancelPendingRestore(): void {
    if (this.mutationObserver) {
      this.mutationObserver.disconnect();
      this.mutationObserver = null;
    }

    if (this.restoreTimeoutId !== null) {
      clearTimeout(this.restoreTimeoutId);
      this.restoreTimeoutId = null;
    }

    if (this.restoreRafId !== null && typeof cancelAnimationFrame === 'function') {
      cancelAnimationFrame(this.restoreRafId);
      this.restoreRafId = null;
    }

    if (this.forwardConfirmRafId !== null && typeof cancelAnimationFrame === 'function') {
      cancelAnimationFrame(this.forwardConfirmRafId);
      this.forwardConfirmRafId = null;
    }

    if (this.removeUserAbortListeners) {
      this.removeUserAbortListeners();
      this.removeUserAbortListeners = null;
    }
  }

  private onNavigationStart(evt: NavigationStart): void {
    if (this.activeNavigationId !== null && typeof window !== 'undefined') {
      const snapshot: ScrollSnapshot = {
        windowY: this.getWindowScrollY(),
        containerY: this.getActiveContainerScrollY(),
        url: this.activeRouteUrl,
        capturedAt: Date.now(),
      };
      this.saveSnapshot(this.activeNavigationId, snapshot);
    }

    this.cancelPendingRestore();

    this.pendingNavigation = {
      id: evt.id,
      trigger: evt.navigationTrigger ?? 'imperative',
      restoredId: evt.restoredState?.navigationId ?? null,
      outgoingPath: this.activeRoutePath,
    };
  }

  private onNavigationEnd(evt: NavigationEnd): void {
    const pending = this.pendingNavigation?.id === evt.id ? this.pendingNavigation : null;
    this.pendingNavigation = null;

    const finalUrl = evt.urlAfterRedirects || evt.url || '';
    const { path: nextPath, fragment } = this.parseUrl(finalUrl);
    const outgoingPath = pending ? pending.outgoingPath : this.activeRoutePath;
    const pathChanged = nextPath !== outgoingPath;

    this.activeNavigationId = evt.id;
    this.activeRouteUrl = finalUrl;
    this.activeRoutePath = nextPath;

    if (typeof window === 'undefined' || typeof document === 'undefined') {
      return;
    }

    // FR-003: Respect anchor fragments (#section-id), including inside .page-body containers.
    if (fragment) {
      this.scrollToFragmentIfInsideContainer(fragment);
      return;
    }

    // Q1: B / FR-004: Restore previous scroll position on Browser Back/Forward (popstate).
    if (pending?.trigger === 'popstate') {
      const snapshot = this.findSnapshot(pending.restoredId, finalUrl);
      if (snapshot) {
        if (snapshot.windowY > 0 || snapshot.containerY > 0) {
          this.restoreSnapshotWithAsyncRetry(snapshot);
        } else {
          this.resetTopAndConfirmFrame('auto');
        }
        return;
      }

      // F3: No snapshot found fallback -> reset only if path changed; otherwise preserve scroll.
      if (pathChanged) {
        this.resetTopAndConfirmFrame('auto');
      }
      return;
    }

    // FR-001, FR-002, FR-005, FR-006, FR-007: Forward navigation resets instantly when pathname changes;
    // same-path query updates (filters/sort/search) preserve current scroll position (Q2: A).
    if (pathChanged) {
      this.resetTopAndConfirmFrame('auto');
    }
  }

  private resetTopAndConfirmFrame(behavior: ScrollBehavior): void {
    this.applyGlobalTopReset(behavior);

    if (typeof requestAnimationFrame === 'function') {
      this.forwardConfirmRafId = requestAnimationFrame(() => {
        this.forwardConfirmRafId = null;
        this.applyGlobalTopReset(behavior);
      });
    }
  }

  private applyGlobalTopReset(behavior: ScrollBehavior): void {
    if (typeof window.scrollTo === 'function') {
      window.scrollTo({ top: 0, left: 0, behavior });
    }
    if (document.documentElement) {
      document.documentElement.scrollTop = 0;
    }
    if (document.body) {
      document.body.scrollTop = 0;
    }

    document.querySelectorAll<HTMLElement>(SCROLL_CONTAINER_SELECTOR).forEach(el => {
      el.scrollTop = 0;
    });
  }

  private restoreSnapshotWithAsyncRetry(snapshot: ScrollSnapshot): void {
    const attemptRestore = (): boolean => {
      this.applySnapshotPosition(snapshot);
      return this.isSnapshotTargetReachable(snapshot);
    };

    if (attemptRestore()) {
      return;
    }

    this.bindUserAbortListeners();

    const scheduleAttempt = () => {
      if (this.restoreRafId !== null) {
        return;
      }

      const run = () => {
        this.restoreRafId = null;
        if (attemptRestore()) {
          this.cancelPendingRestore();
        }
      };

      if (typeof requestAnimationFrame === 'function') {
        this.restoreRafId = requestAnimationFrame(run);
      } else {
        run();
      }
    };

    scheduleAttempt();

    if (typeof MutationObserver !== 'undefined' && document.body) {
      this.mutationObserver = new MutationObserver(() => {
        scheduleAttempt();
      });
      this.mutationObserver.observe(document.body, {
        childList: true,
        subtree: true,
      });
    }

    this.restoreTimeoutId = setTimeout(() => {
      this.applySnapshotPosition(snapshot);
      this.cancelPendingRestore();
    }, MAX_RESTORE_MS);
  }

  private applySnapshotPosition(snapshot: ScrollSnapshot): void {
    if (snapshot.windowY > 0) {
      const maxWindowY = this.getMaxWindowScrollY();
      const targetWindowY = maxWindowY > 0 ? Math.min(snapshot.windowY, maxWindowY) : snapshot.windowY;
      if (typeof window.scrollTo === 'function') {
        window.scrollTo({ top: targetWindowY, left: 0, behavior: 'auto' });
      }
      if (document.documentElement) {
        document.documentElement.scrollTop = targetWindowY;
      }
    }

    if (snapshot.containerY > 0) {
      document.querySelectorAll<HTMLElement>(SCROLL_CONTAINER_SELECTOR).forEach(el => {
        const maxContainerY = Math.max(0, el.scrollHeight - el.clientHeight);
        el.scrollTop = maxContainerY > 0 ? Math.min(snapshot.containerY, maxContainerY) : snapshot.containerY;
      });
    }
  }

  private isSnapshotTargetReachable(snapshot: ScrollSnapshot): boolean {
    let windowReady = true;
    if (snapshot.windowY > 0) {
      const maxWindowY = this.getMaxWindowScrollY();
      windowReady = maxWindowY >= snapshot.windowY - HEIGHT_TOLERANCE_PX;
    }

    let containerReady = true;
    if (snapshot.containerY > 0) {
      const containers = Array.from(document.querySelectorAll<HTMLElement>(SCROLL_CONTAINER_SELECTOR));
      if (containers.length === 0) {
        containerReady = false;
      } else {
        containerReady = containers.some(
          el => Math.max(0, el.scrollHeight - el.clientHeight) >= snapshot.containerY - HEIGHT_TOLERANCE_PX,
        );
      }
    }

    return windowReady && containerReady;
  }

  private bindUserAbortListeners(): void {
    const abort = () => {
      this.cancelPendingRestore();
    };

    const onKeyDown = (event: KeyboardEvent) => {
      if (SCROLL_ABORT_KEYS.has(event.key)) {
        abort();
      }
    };

    const passiveCapture: AddEventListenerOptions = { passive: true, capture: true };
    const captureOnly: AddEventListenerOptions = { capture: true };

    window.addEventListener('wheel', abort, passiveCapture);
    window.addEventListener('touchstart', abort, passiveCapture);
    window.addEventListener('pointerdown', abort, passiveCapture);
    window.addEventListener('keydown', onKeyDown, captureOnly);

    this.removeUserAbortListeners = () => {
      window.removeEventListener('wheel', abort, passiveCapture);
      window.removeEventListener('touchstart', abort, passiveCapture);
      window.removeEventListener('pointerdown', abort, passiveCapture);
      window.removeEventListener('keydown', onKeyDown, captureOnly);
    };
  }

  private scrollToFragmentIfInsideContainer(fragment: string): void {
    const tryScroll = () => {
      const decoded = this.safeDecodeFragment(fragment);
      const target = document.getElementById(decoded);
      if (!target) {
        return;
      }
      if (target.closest(SCROLL_CONTAINER_SELECTOR) && typeof target.scrollIntoView === 'function') {
        target.scrollIntoView({ behavior: 'auto', block: 'start' });
      }
    };

    tryScroll();
    if (typeof requestAnimationFrame === 'function') {
      this.forwardConfirmRafId = requestAnimationFrame(() => {
        this.forwardConfirmRafId = null;
        tryScroll();
      });
    }
  }

  private saveSnapshot(navId: number, snapshot: ScrollSnapshot): void {
    if (this.snapshotsById.has(navId)) {
      this.snapshotsById.delete(navId);
    }
    this.snapshotsById.set(navId, snapshot);
    while (this.snapshotsById.size > MAX_ID_SNAPSHOTS) {
      const oldestKey = this.snapshotsById.keys().next().value;
      if (oldestKey === undefined) break;
      this.snapshotsById.delete(oldestKey);
    }

    if (snapshot.url) {
      if (this.snapshotsByUrl.has(snapshot.url)) {
        this.snapshotsByUrl.delete(snapshot.url);
      }
      this.snapshotsByUrl.set(snapshot.url, snapshot);
      while (this.snapshotsByUrl.size > MAX_URL_SNAPSHOTS) {
        const oldestUrl = this.snapshotsByUrl.keys().next().value;
        if (oldestUrl === undefined) break;
        this.snapshotsByUrl.delete(oldestUrl);
      }
    }
  }

  private findSnapshot(restoredId: number | null, url: string): ScrollSnapshot | undefined {
    if (restoredId !== null) {
      const byId = this.snapshotsById.get(restoredId);
      if (byId) {
        return byId;
      }
    }
    return url ? this.snapshotsByUrl.get(url) : undefined;
  }

  private isScrollableContainer(el: HTMLElement): boolean {
    if (el.scrollTop > 0) {
      return true;
    }

    if (typeof window.getComputedStyle === 'function') {
      const overflowY = window.getComputedStyle(el).overflowY;
      if (
        (overflowY === 'auto' || overflowY === 'scroll' || overflowY === 'overlay') &&
        el.scrollHeight > el.clientHeight
      ) {
        return true;
      }
    }

    return false;
  }

  private getWindowScrollY(): number {
    const y =
      window.scrollY ||
      window.pageYOffset ||
      document.documentElement?.scrollTop ||
      document.body?.scrollTop ||
      0;
    return Number.isFinite(y) && y > 0 ? Math.round(y) : 0;
  }

  private getMaxWindowScrollY(): number {
    const docHeight = Math.max(
      document.documentElement?.scrollHeight ?? 0,
      document.body?.scrollHeight ?? 0,
    );
    const viewportHeight = window.innerHeight || document.documentElement?.clientHeight || 0;
    return Math.max(0, docHeight - viewportHeight);
  }

  private getActiveContainerScrollY(): number {
    let maxY = 0;
    document.querySelectorAll<HTMLElement>(SCROLL_CONTAINER_SELECTOR).forEach(el => {
      if (el.scrollTop > maxY) {
        maxY = el.scrollTop;
      }
    });
    return Number.isFinite(maxY) && maxY > 0 ? Math.round(maxY) : 0;
  }

  private parseUrl(url: string): { path: string; fragment: string | null } {
    const hashIndex = url.indexOf('#');
    const withoutFragment = hashIndex >= 0 ? url.slice(0, hashIndex) : url;
    const fragment = hashIndex >= 0 ? url.slice(hashIndex + 1) || null : null;
    const queryIndex = withoutFragment.indexOf('?');
    const path = queryIndex >= 0 ? withoutFragment.slice(0, queryIndex) : withoutFragment;
    return { path, fragment };
  }

  private safeDecodeFragment(fragment: string): string {
    try {
      return decodeURIComponent(fragment);
    } catch {
      return fragment;
    }
  }
}
