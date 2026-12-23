# Specification Quality Checklist: Điều Chỉnh & Đồng Bộ Danh Sách Hạng Phòng và Gói Giá Theo RM-030 (RM-031)

**Purpose:** Validate specification completeness and quality before proceeding to clarification / planning  
**Created:** 2026-12-15  
**Feature:** [spec.md](../spec.md)

## Content Quality

- [x] Directly resolves the legacy `branchConfig?.IsActive ?? true` mismatch with `RM-030`
- [x] Covers all 4 aligned touchpoints: `/hotels/:id` (Customer), `/manager/rates` Tab 2 (Calendar), `/manager/rooms` (Room Types), and `/tenant/rate-plans` (Chain Rate Plans)
- [x] Zero schema migrations required; reuses `HotelRatePlan` (`RM-030`) cleanly
- [x] Written clearly in Vietnamese consistent with project specs (`RM-001`–`RM-030`)

## Requirement Completeness

- [x] Explicit mapping rule (`BR-001`) and Tab 1 ↔ Tab 2 consistency (`BR-003`) clearly specified
- [x] `MinNights`/`MaxNights` display on `/hotels/:id` and `/manager/rates` specified (`FR-001`–`FR-003`)
- [x] Usage & mapping counts on `/manager/rooms` and `/tenant/rate-plans` specified (`FR-004`, `FR-005`)
- [x] Legacy data edge case flagged for quick clarification in `/speckit.clarify RM-031`
- [x] Measurable success criteria (`SC-001`–`SC-004`) and VI/EN localization rules preserved

## Feature Readiness

- [x] Ready for `/speckit.clarify RM-031` or `/speckit.plan RM-031`.
