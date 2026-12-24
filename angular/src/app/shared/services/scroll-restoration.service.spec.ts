import { TestBed } from '@angular/core/testing';
import {
  Event as RouterEvent,
  NavigationCancel,
  NavigationEnd,
  NavigationStart,
  Router,
} from '@angular/router';
import { Subject } from 'rxjs';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { ScrollRestorationService } from './scroll-restoration.service';

describe('ScrollRestorationService', () => {
  let service: ScrollRestorationService;
  let routerEvents$: Subject<RouterEvent>;
  let scrollToSpy: ReturnType<typeof vi.fn>;
  let originalScrollTo: typeof window.scrollTo;
  let originalInnerHeight: PropertyDescriptor | undefined;
  let originalDocScrollHeight: PropertyDescriptor | undefined;
  let originalWindowScrollY: PropertyDescriptor | undefined;
  let originalScrollRestoration: PropertyDescriptor | undefined;
  let currentWindowY = 0;

  const setDocumentMetrics = (scrollHeight: number, innerHeight = 800) => {
    Object.defineProperty(window, 'innerHeight', {
      configurable: true,
      value: innerHeight,
    });
    Object.defineProperty(document.documentElement, 'scrollHeight', {
      configurable: true,
      value: scrollHeight,
    });
  };

  const setWindowY = (y: number) => {
    currentWindowY = y;
    document.documentElement.scrollTop = y;
  };

  const emitForwardNavigation = (id: number, url: string, urlAfterRedirects = url) => {
    routerEvents$.next(new NavigationStart(id, url, 'imperative'));
    routerEvents$.next(new NavigationEnd(id, url, urlAfterRedirects));
  };

  const emitPopstateNavigation = (id: number, url: string, restoredNavigationId: number) => {
    routerEvents$.next(
      new NavigationStart(id, url, 'popstate', { navigationId: restoredNavigationId }),
    );
    routerEvents$.next(new NavigationEnd(id, url, url));
  };

  beforeEach(() => {
    vi.useFakeTimers();
    routerEvents$ = new Subject<RouterEvent>();
    currentWindowY = 0;
    document.body.innerHTML = '';

    originalScrollTo = window.scrollTo;
    originalInnerHeight = Object.getOwnPropertyDescriptor(window, 'innerHeight');
    originalDocScrollHeight = Object.getOwnPropertyDescriptor(
      document.documentElement,
      'scrollHeight',
    );
    originalWindowScrollY = Object.getOwnPropertyDescriptor(window, 'scrollY');
    originalScrollRestoration = Object.getOwnPropertyDescriptor(window.history, 'scrollRestoration');

    Object.defineProperty(window.history, 'scrollRestoration', {
      configurable: true,
      writable: true,
      value: 'auto',
    });

    Object.defineProperty(window, 'scrollY', {
      configurable: true,
      get: () => currentWindowY,
    });

    scrollToSpy = vi.fn((arg1?: ScrollToOptions | number, arg2?: number) => {
      if (typeof arg1 === 'object' && arg1 !== null && typeof arg1.top === 'number') {
        currentWindowY = arg1.top;
      } else if (typeof arg2 === 'number') {
        currentWindowY = arg2;
      }
    });
    window.scrollTo = scrollToSpy as unknown as typeof window.scrollTo;

    setDocumentMetrics(3000, 800);

    TestBed.configureTestingModule({
      providers: [
        ScrollRestorationService,
        {
          provide: Router,
          useValue: {
            events: routerEvents$.asObservable(),
          },
        },
      ],
    });

    service = TestBed.inject(ScrollRestorationService);
    service.initialize();
  });

  afterEach(() => {
    service.cancelPendingRestore();
    document.body.innerHTML = '';
    window.scrollTo = originalScrollTo;
    if (originalInnerHeight) {
      Object.defineProperty(window, 'innerHeight', originalInnerHeight);
    }
    if (originalDocScrollHeight) {
      Object.defineProperty(document.documentElement, 'scrollHeight', originalDocScrollHeight);
    }
    if (originalWindowScrollY) {
      Object.defineProperty(window, 'scrollY', originalWindowScrollY);
    }
    if (originalScrollRestoration) {
      Object.defineProperty(window.history, 'scrollRestoration', originalScrollRestoration);
    } else {
      delete (window.history as { scrollRestoration?: ScrollRestoration }).scrollRestoration;
    }
    vi.useRealTimers();
    vi.restoreAllMocks();
  });

  it('sets history.scrollRestoration to manual and ignores duplicate initialize() calls', () => {
    expect(window.history.scrollRestoration).toBe('manual');

    service.initialize();
    setWindowY(600);
    scrollToSpy.mockClear();

    emitForwardNavigation(1, '/hotels');
    emitForwardNavigation(2, '/booking');

    // Should reset once per NavigationEnd (not duplicated by second initialize())
    expect(scrollToSpy).toHaveBeenCalledWith({ top: 0, left: 0, behavior: 'auto' });
    expect(currentWindowY).toBe(0);
  });

  it('resets window and .page-body/.bh-mgmt-content to top on forward navigation and redirects', () => {
    const pageBody = document.createElement('div');
    pageBody.className = 'page-body';
    pageBody.scrollTop = 480;
    document.body.appendChild(pageBody);

    const mgmtContent = document.createElement('div');
    mgmtContent.className = 'bh-mgmt-content';
    mgmtContent.scrollTop = 320;
    document.body.appendChild(mgmtContent);

    emitForwardNavigation(1, '/hotels/abc');
    setWindowY(950);
    pageBody.scrollTop = 480;
    mgmtContent.scrollTop = 320;
    scrollToSpy.mockClear();

    // Redirect scenario: /booking -> /auth/login
    emitForwardNavigation(2, '/booking', '/auth/login?returnUrl=%2Fbooking');

    expect(scrollToSpy).toHaveBeenCalledWith({ top: 0, left: 0, behavior: 'auto' });
    expect(currentWindowY).toBe(0);
    expect(document.documentElement.scrollTop).toBe(0);
    expect(pageBody.scrollTop).toBe(0);
    expect(mgmtContent.scrollTop).toBe(0);
  });

  it('preserves current scroll position when only query parameters change on the same path (Q2: A)', () => {
    emitForwardNavigation(1, '/hotels?city=HN');
    setWindowY(720);
    scrollToSpy.mockClear();

    emitForwardNavigation(2, '/hotels?city=HN&stars=5');

    expect(scrollToSpy).not.toHaveBeenCalled();
    expect(currentWindowY).toBe(720);
  });

  it('does not override anchor #fragment navigation and scrolls internal container anchors into view (FR-003)', () => {
    const pageBody = document.createElement('div');
    pageBody.className = 'page-body';
    const anchorTarget = document.createElement('section');
    anchorTarget.id = 'rooms-section';
    const scrollIntoViewSpy = vi.fn();
    anchorTarget.scrollIntoView = scrollIntoViewSpy;
    pageBody.appendChild(anchorTarget);
    document.body.appendChild(pageBody);

    emitForwardNavigation(1, '/hotels');
    setWindowY(500);
    scrollToSpy.mockClear();

    emitForwardNavigation(2, '/hotels/123#rooms-section');

    expect(scrollToSpy).not.toHaveBeenCalled();
    expect(scrollIntoViewSpy).toHaveBeenCalledWith({ behavior: 'auto', block: 'start' });
  });

  it('restores saved window and .page-body scroll offsets immediately on popstate Back navigation (Q1: B)', () => {
    const pageBody = document.createElement('div');
    pageBody.className = 'page-body';
    Object.defineProperty(pageBody, 'scrollHeight', { configurable: true, value: 2400 });
    Object.defineProperty(pageBody, 'clientHeight', { configurable: true, value: 700 });
    document.body.appendChild(pageBody);

    emitForwardNavigation(1, '/frontdesk/reservations');
    setWindowY(640);
    pageBody.scrollTop = 410;

    // Navigate forward -> resets to 0
    emitForwardNavigation(2, '/frontdesk/folios');
    expect(currentWindowY).toBe(0);
    expect(pageBody.scrollTop).toBe(0);

    // Press Browser Back -> restores navId 1
    emitPopstateNavigation(3, '/frontdesk/reservations', 1);

    expect(currentWindowY).toBe(640);
    expect(pageBody.scrollTop).toBe(410);
  });

  it('retries popstate restoration via MutationObserver when async page content finishes rendering', () => {
    emitForwardNavigation(1, '/hotels');
    setWindowY(1200);

    emitForwardNavigation(2, '/hotels/hotel-1');
    expect(currentWindowY).toBe(0);

    // Simulate short loading skeleton right when Back triggers
    setDocumentMetrics(900, 800); // max scrollable = 100 < 1200
    emitPopstateNavigation(3, '/hotels', 1);
    expect(currentWindowY).toBe(100); // clamped while loading

    // Simulate async API rendering hotel cards into DOM
    setDocumentMetrics(3200, 800);
    const card = document.createElement('div');
    card.textContent = 'Loaded Hotel Card';
    document.body.appendChild(card);

    vi.advanceTimersByTime(50);

    expect(currentWindowY).toBe(1200);
  });

  it('aborts pending async popstate restoration immediately when user scrolls manually', () => {
    emitForwardNavigation(1, '/hotels');
    setWindowY(1400);

    emitForwardNavigation(2, '/hotels/hotel-2');
    setDocumentMetrics(900, 800); // short skeleton
    emitPopstateNavigation(3, '/hotels', 1);

    // User manually scrolls with mouse wheel
    window.dispatchEvent(new Event('wheel'));
    setWindowY(250);
    scrollToSpy.mockClear();

    // Even after async content loads and timeout passes, service must not hijack scroll
    setDocumentMetrics(3500, 800);
    document.body.appendChild(document.createElement('div'));
    vi.advanceTimersByTime(3000);

    expect(scrollToSpy).not.toHaveBeenCalled();
    expect(currentWindowY).toBe(250);
  });

  it('safely clamps to available height after 2500ms timeout when restored list is shorter', () => {
    emitForwardNavigation(1, '/hotels');
    setWindowY(1500);

    emitForwardNavigation(2, '/hotels/hotel-3');
    setDocumentMetrics(1100, 800); // maxScrollY = 300 (< 1500)
    emitPopstateNavigation(3, '/hotels', 1);

    vi.advanceTimersByTime(2600);
    expect(currentWindowY).toBe(300);
  });

  it('applies F3 no-snapshot popstate fallback (resets on path change, preserves on same path)', () => {
    emitForwardNavigation(1, '/hotels?city=HN');
    setWindowY(550);
    scrollToSpy.mockClear();

    // Same path popstate with unknown restoredId & unknown URL
    emitPopstateNavigation(2, '/hotels?city=DN', 999);
    expect(scrollToSpy).not.toHaveBeenCalled();
    expect(currentWindowY).toBe(550);

    // Different path popstate with unknown restoredId & unknown URL
    emitPopstateNavigation(3, '/wishlist', 998);
    expect(scrollToSpy).toHaveBeenCalledWith({ top: 0, left: 0, behavior: 'auto' });
    expect(currentWindowY).toBe(0);
  });

  it('handles cancelled navigations cleanly without corrupting active path tracking', () => {
    emitForwardNavigation(1, '/hotels');
    setWindowY(400);

    routerEvents$.next(new NavigationStart(2, '/booking', 'imperative'));
    routerEvents$.next(new NavigationCancel(2, '/booking', 'guard rejected'));

    scrollToSpy.mockClear();
    emitForwardNavigation(3, '/hotels?stars=4');
    expect(scrollToSpy).not.toHaveBeenCalled();
    expect(currentWindowY).toBe(400);
  });

  it('scrollToTop() handles global reset, scrollable modal container (F1), and in-page section (F1)', () => {
    // 1. Global reset
    const pageBody = document.createElement('div');
    pageBody.className = 'page-body';
    pageBody.scrollTop = 300;
    document.body.appendChild(pageBody);
    setWindowY(800);

    service.scrollToTop();
    expect(currentWindowY).toBe(0);
    expect(pageBody.scrollTop).toBe(0);

    // 2. Targeted scrollable container (.bh-modal-backdrop)
    const modalBackdrop = document.createElement('div');
    modalBackdrop.className = 'bh-modal-backdrop';
    modalBackdrop.style.overflowY = 'auto';
    Object.defineProperty(modalBackdrop, 'scrollHeight', { configurable: true, value: 1200 });
    Object.defineProperty(modalBackdrop, 'clientHeight', { configurable: true, value: 500 });
    modalBackdrop.scrollTop = 350;
    const modalScrollIntoView = vi.fn();
    modalBackdrop.scrollIntoView = modalScrollIntoView;
    document.body.appendChild(modalBackdrop);

    service.scrollToTop({ target: '.bh-modal-backdrop' });
    expect(modalBackdrop.scrollTop).toBe(0);
    expect(modalScrollIntoView).not.toHaveBeenCalled();

    // 3. Targeted in-page section (#hotel-reviews-section)
    const reviewsSection = document.createElement('section');
    reviewsSection.id = 'hotel-reviews-section';
    const reviewsScrollIntoView = vi.fn();
    reviewsSection.scrollIntoView = reviewsScrollIntoView;
    document.body.appendChild(reviewsSection);

    service.scrollToTop({ target: '#hotel-reviews-section' });
    expect(reviewsScrollIntoView).toHaveBeenCalledWith({ behavior: 'auto', block: 'start' });
  });
});
