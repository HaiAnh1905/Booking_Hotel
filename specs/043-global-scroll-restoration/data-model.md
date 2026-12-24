# Data Model: Global Route Scroll Restoration (RM-043)

**Feature**: `043-global-scroll-restoration` (`RM-043`)  
**Date**: 2026-12-23  
**Database / EF Core Impact**: **None** (0 Entities, 0 Migrations, 0 Backend Changes — pure client-side ephemeral UI navigation state).

---

## Client-Side Ephemeral State Models

### 1. `ScrollSnapshot`
Captures the scroll coordinates of a route right before the user leaves it, enabling accurate `popstate` (Browser Back/Forward) restoration across both `window` and internal admin/frontdesk scroll containers.

| Field | Type | Constraints / Validation | Description |
| --- | --- | --- | --- |
| `windowY` | `number` | `>= 0` (finite integer) | Vertical scroll offset of `window` / `documentElement` / `body` |
| `containerY` | `number` | `>= 0` (finite integer) | Vertical scroll offset of the active portal content container (`.page-body` or `.bh-mgmt-content`), `0` if none active |
| `url` | `string` | Non-empty normalized URL | Full route URL (`urlAfterRedirects`) associated with the snapshot |
| `capturedAt` | `number` | Epoch ms (`Date.now()`) | Timestamp when snapshot was recorded (useful for diagnostics/testing) |

**Storage & Bounds**:
- Primary index: `Map<number, ScrollSnapshot>` keyed by Angular Router `navigationId` (bounded LRU/FIFO at **max 100 entries**).
- Fallback index: `Map<string, ScrollSnapshot>` keyed by normalized URL (bounded at **max 50 entries**) for cases where `restoredState.navigationId` is absent.
- Lifetime: In-memory for the active browser tab only; cleared automatically on full page reload or service destruction.

---

### 2. `PendingNavigationContext`
Tracks metadata from `NavigationStart` until the matching `NavigationEnd` / `NavigationCancel` / `NavigationError` settles.

| Field | Type | Description |
| --- | --- | --- |
| `id` | `number` | Angular Router navigation ID |
| `trigger` | `'imperative' \| 'popstate' \| 'hashchange'` | Source of the navigation event |
| `restoredId` | `number \| null` | Target history `navigationId` from `evt.restoredState?.navigationId` (non-null on Back/Forward) |
| `outgoingPath` | `string` | Route pathname (stripped of `?query` and `#fragment`) before navigation began |

---

### 3. `ScrollToTopOptions`
Input contract for explicit pagination-triggered scroll resets (`Q2: A`).

| Field | Type | Default | Description |
| --- | --- | --- | --- |
| `target` | `HTMLElement \| string \| null \| undefined` | `undefined` (full page + `.page-body`) | Optional DOM element or CSS selector (e.g. `#hotel-reviews-section` or drawer scroll body) for scoped section/drawer pagination |
| `behavior` | `ScrollBehavior` | `'auto'` | Scroll behavior (`'auto'` instant by default per `FR-006`) |

---

## State Transitions

```text
[Idle]
  │
  ├── NavigationStart
  │     • Capture ScrollSnapshot for outgoing activeNavigationId
  │     • Cancel any active async restoration observer/timer
  │     • Enter [PendingNavigation]
  │
  ├── NavigationCancel / NavigationError
  │     • Clear pending navigation -> [Idle]
  │
  └── NavigationEnd (urlAfterRedirects)
        ├── Has #fragment (FR-003)
        │     • Defer to anchorScrolling / scrollIntoView(fragment) -> [Idle]
        │
        ├── trigger === 'popstate' (Q1: B / FR-004)
        │     ├── Snapshot found with windowY > 0 or containerY > 0
        │     │     • Apply immediate restore
        │     │     • If scrollable height < target -> [RestoringHistory (MutationObserver, max 2500ms)]
        │     │           ├── Target height reached -> Apply & disconnect -> [Idle]
        │     │           ├── User scroll/wheel/touch/keydown -> Abort & disconnect -> [Idle]
        │     │           ├── New NavigationStart -> Abort & disconnect -> [PendingNavigation]
        │     │           └── 2500ms timeout -> Final clamped apply & disconnect -> [Idle]
        │     │     • Else -> [Idle]
        │     └── No snapshot found (F3)
        │           ├── nextPath !== outgoingPath -> Reset to top (0) -> [Idle]
        │           └── nextPath === outgoingPath -> Keep current scroll -> [Idle]
        │     └── Snapshot found with windowY === 0 and containerY === 0 -> Reset to top (0) -> [Idle]
        │
        └── trigger !== 'popstate' (Forward / Redirect)
              ├── nextPath !== outgoingPath (FR-001, FR-002, FR-006, FR-007)
              │     • Reset window + .page-body + .bh-mgmt-content to 0 (instant + next rAF) -> [Idle]
              └── nextPath === outgoingPath (same page filter/sort query change — Q2: A / FR-005)
                    • No-op (preserve current scroll position) -> [Idle]

[Explicit Pagination Event (Q2: A / FR-005)]
  └── ScrollRestorationService.scrollToTop(options?)
        • Cancel any active restoration observer
        • Scroll target section/drawer OR window + active .page-body/.bh-mgmt-content to top (instant)
```
