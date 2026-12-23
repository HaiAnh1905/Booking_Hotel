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
import {
  BulkToggleRatePlanMappingsDto,
  BulkUpsertRatePlanMappingsDto,
  ManagerRateService,
  RatePlanMappingCellDto,
  RatePlanMappingMatrixDto,
  RatePlanMappingPlanColDto,
  RatePlanMappingRoomTypeRowDto,
  UpsertRatePlanMappingCellDto,
} from '../../../../services/manager/manager-rate.service';
import {
  BhSearchableSelectComponent,
  SelectOption,
} from '../../../../../shared/components/searchable-select/bh-searchable-select.component';
import { BhEmptyStateComponent } from '../../../../../shared/components/empty-state/bh-empty-state.component';
import { BhToastrService } from '../../../../../shared/components/toastr/bh-toastr.service';
import { BhConfirmService } from '../../../../../shared/components/confirm-modal/bh-confirm.service';
import { bindRealtimeRefresh } from '../../../../../shared/services/realtime/realtime-connection.service';
import { RealtimeModules } from '../../../../../shared/services/realtime/realtime.models';

export interface OpenCalendarForMappingEvent {
  roomTypeId: string;
  ratePlanId: string;
}

@Component({
  selector: 'bh-rate-plan-mapping-matrix',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    LocalizationPipe,
    BhSearchableSelectComponent,
    BhEmptyStateComponent,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="mapping-matrix-shell">
      <!-- KPI Strip -->
      @if (matrix(); as m) {
        <div class="mapping-kpi-grid mb-3">
          <div class="kpi-card">
            <span class="kpi-val">{{ m.totalPairs }}</span>
            <span class="kpi-lbl">{{ 'Manager:RateMapping:KpiTotalPairs' | abpLocalization }}</span>
          </div>
          <div class="kpi-card kpi-active">
            <span class="kpi-val">{{ m.activeCount }}</span>
            <span class="kpi-lbl">{{ 'Manager:RateMapping:KpiActive' | abpLocalization }}</span>
          </div>
          <div class="kpi-card kpi-paused">
            <span class="kpi-val">{{ m.inactiveCount }}</span>
            <span class="kpi-lbl">{{ 'Manager:RateMapping:KpiInactive' | abpLocalization }}</span>
          </div>
          <div class="kpi-card kpi-unlinked">
            <span class="kpi-val">{{ m.unlinkedCount }}</span>
            <span class="kpi-lbl">{{ 'Manager:RateMapping:KpiUnlinked' | abpLocalization }}</span>
          </div>
        </div>
      }

      <!-- Toolbar -->
      <div class="mapping-toolbar mb-3">
        <div class="toolbar-left">
          <div class="search-input-wrap">
            <i class="fa-solid fa-magnifying-glass"></i>
            <input
              type="text"
              class="form-control form-control-sm"
              [placeholder]="'Manager:RateMapping:SearchPlaceholder' | abpLocalization"
              [ngModel]="keyword()"
              (ngModelChange)="keyword.set($event)" />
          </div>
          <div class="status-filter-wrap">
            <bh-searchable-select
              [options]="statusFilterOptions()"
              [searchable]="false"
              [clearable]="false"
              [ngModel]="statusFilter()"
              (ngModelChange)="statusFilter.set($event || 'all')">
            </bh-searchable-select>
          </div>
        </div>

        <div class="toolbar-right">
          <button
            type="button"
            class="btn btn-sm btn-outline-secondary"
            [disabled]="isLoading()"
            (click)="loadMatrix()">
            <i class="fa-solid fa-rotate me-1" [class.fa-spin]="isLoading()"></i>
            {{ 'Common:Refresh' | abpLocalization }}
          </button>
          <button
            type="button"
            class="btn btn-sm btn-bulk-map"
            [disabled]="!matrix() || matrix()!.roomTypes.length === 0 || matrix()!.ratePlans.length === 0"
            (click)="openBulkModal()">
            <i class="fa-solid fa-layer-group me-1"></i>
            {{ 'Manager:RateMapping:BulkMapButton' | abpLocalization }}
          </button>
        </div>
      </div>

      <!-- Loading -->
      @if (isLoading() && !matrix()) {
        <div class="state-box py-5 text-center text-muted">
          <i class="fa-solid fa-spinner fa-spin fa-2x mb-2"></i>
          <p class="mb-0">{{ 'Common:Loading' | abpLocalization }}</p>
        </div>
      } @else if (matrix(); as m) {
        @if (m.roomTypes.length === 0 || m.ratePlans.length === 0) {
          <bh-empty-state
            iconClass="fa-solid fa-link-slash"
            titleKey="Manager:RateMapping:EmptyTitle"
            descriptionKey="Manager:RateMapping:EmptyDesc">
          </bh-empty-state>
        } @else {
          <!-- Matrix Table -->
          <div class="matrix-card">
            <div class="matrix-scroll">
              <table class="matrix-table">
                <thead>
                  <tr>
                    <th class="sticky-col room-header-col">
                      {{ 'Manager:Room:Type' | abpLocalization }}
                    </th>
                    @for (rp of filteredRatePlans(); track rp.ratePlanId) {
                      <th class="plan-col-header">
                        <div class="plan-head-top">
                          <span class="plan-code-badge">{{ rp.code }}</span>
                          <span class="plan-adj-badge" [class.is-neg]="rp.defaultPriceAdjustmentPercent < 0" [class.is-pos]="rp.defaultPriceAdjustmentPercent > 0">
                            {{ rp.defaultPriceAdjustmentPercent >= 0 ? '+' : '' }}{{ rp.defaultPriceAdjustmentPercent }}%
                          </span>
                        </div>
                        <div class="plan-name" [title]="rp.name">{{ rp.name }}</div>
                        <div class="plan-policy-tags">
                          <span class="mini-tag" [class.tag-ok]="rp.isRefundable" [class.tag-warn]="!rp.isRefundable">
                            {{ (rp.isRefundable ? 'Manager:Rates:Refundable' : 'Manager:Rates:NonRefundable') | abpLocalization }}
                          </span>
                          @if (rp.includesBreakfast) {
                            <span class="mini-tag tag-bf">
                              <i class="fa-solid fa-mug-saucer"></i>
                            </span>
                          }
                        </div>
                        <div class="col-bulk-actions">
                          <button
                            type="button"
                            class="tiny-action-btn btn-on"
                            [title]="'Manager:RateMapping:BulkTurnOnCol' | abpLocalization"
                            (click)="bulkToggle({ ratePlanId: rp.ratePlanId, isActive: true })">
                            <i class="fa-solid fa-toggle-on"></i>
                          </button>
                          <button
                            type="button"
                            class="tiny-action-btn btn-off"
                            [title]="'Manager:RateMapping:BulkTurnOffCol' | abpLocalization"
                            (click)="bulkToggle({ ratePlanId: rp.ratePlanId, isActive: false })">
                            <i class="fa-solid fa-toggle-off"></i>
                          </button>
                        </div>
                      </th>
                    }
                  </tr>
                </thead>
                <tbody>
                  @for (rt of filteredRoomTypes(); track rt.roomTypeId) {
                    <tr>
                      <td class="sticky-col room-row-cell">
                        <div class="room-name" [title]="rt.name">{{ rt.name }}</div>
                        <div class="room-meta">
                          <span class="base-price">{{ rt.basePrice | number:'1.0-0' }} VNĐ</span>
                          <span class="dot">•</span>
                          <span>{{ rt.activeRoomsCount }} {{ 'Manager:RateMapping:RoomsUnit' | abpLocalization }}</span>
                        </div>
                        <div class="row-bulk-actions">
                          <button
                            type="button"
                            class="tiny-action-btn btn-on"
                            [title]="'Manager:RateMapping:BulkTurnOnRow' | abpLocalization"
                            (click)="bulkToggle({ roomTypeId: rt.roomTypeId, isActive: true })">
                            <i class="fa-solid fa-toggle-on"></i>
                          </button>
                          <button
                            type="button"
                            class="tiny-action-btn btn-off"
                            [title]="'Manager:RateMapping:BulkTurnOffRow' | abpLocalization"
                            (click)="bulkToggle({ roomTypeId: rt.roomTypeId, isActive: false })">
                            <i class="fa-solid fa-toggle-off"></i>
                          </button>
                        </div>
                      </td>

                      @for (rp of filteredRatePlans(); track rp.ratePlanId) {
                        @let cell = getCell(rt.roomTypeId, rp.ratePlanId);
                        <td class="mapping-cell-td" [class.is-filtered-out]="!matchesStatusFilter(cell)">
                          @if (cell && cell.isLinked) {
                            <div
                              class="cell-card"
                              [class.is-active]="cell.isActive"
                              [class.is-paused]="!cell.isActive"
                              (click)="openCellModal(rt, rp, cell)">
                              <div class="cell-top">
                                <span class="state-pill" [class.pill-active]="cell.isActive" [class.pill-paused]="!cell.isActive">
                                  {{ (cell.isActive ? 'Manager:RateMapping:StatusActive' : 'Manager:RateMapping:StatusInactive') | abpLocalization }}
                                </span>
                                <span class="source-pill" [class.is-custom]="cell.isCustomPrice">
                                  {{ (cell.isCustomPrice ? 'Manager:RateMapping:PriceCustom' : 'Manager:RateMapping:PriceAuto') | abpLocalization }}
                                </span>
                              </div>
                              <div class="cell-price">
                                {{ cell.effectiveBasePrice | number:'1.0-0' }} <span>VNĐ</span>
                              </div>
                              @if (cell.minNights || cell.maxNights) {
                                <div class="cell-nights">
                                  <i class="fa-regular fa-moon me-1"></i>
                                  @if (cell.minNights && cell.maxNights) {
                                    {{ cell.minNights }}–{{ cell.maxNights }} {{ 'Manager:RateMapping:NightsUnit' | abpLocalization }}
                                  } @else if (cell.minNights) {
                                    ≥ {{ cell.minNights }} {{ 'Manager:RateMapping:NightsUnit' | abpLocalization }}
                                  } @else {
                                    ≤ {{ cell.maxNights }} {{ 'Manager:RateMapping:NightsUnit' | abpLocalization }}
                                  }
                                </div>
                              }
                              <div class="cell-actions" (click)="$event.stopPropagation()">
                                <button
                                  type="button"
                                  class="cell-btn"
                                  [title]="'Manager:RateMapping:OpenCalendarTooltip' | abpLocalization"
                                  (click)="emitOpenCalendar(rt.roomTypeId, rp.ratePlanId)">
                                  <i class="fa-regular fa-calendar-days"></i>
                                </button>
                                <button
                                  type="button"
                                  class="cell-btn"
                                  [title]="'Common:Edit' | abpLocalization"
                                  (click)="openCellModal(rt, rp, cell)">
                                  <i class="fa-solid fa-pen"></i>
                                </button>
                                <button
                                  type="button"
                                  class="cell-btn"
                                  [class.btn-toggle-on]="cell.isActive"
                                  [title]="(cell.isActive ? 'Manager:RateMapping:QuickPause' : 'Manager:RateMapping:QuickActivate') | abpLocalization"
                                  (click)="quickToggleCell(cell)">
                                  <i class="fa-solid" [class.fa-toggle-on]="cell.isActive" [class.fa-toggle-off]="!cell.isActive"></i>
                                </button>
                              </div>
                            </div>
                          } @else {
                            <button
                              type="button"
                              class="cell-unlinked-btn"
                              (click)="openCellModal(rt, rp, cell)">
                              <i class="fa-solid fa-plus"></i>
                              <span>{{ 'Manager:RateMapping:LinkAction' | abpLocalization }}</span>
                              @if (cell) {
                                <small>{{ cell.autoCalculatedBasePrice | number:'1.0-0' }} VNĐ</small>
                              }
                            </button>
                          }
                        </td>
                      }
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          </div>
        }
      }

      <!-- Cell Link / Edit Modal -->
      @if (cellModalOpen() && editingContext(); as ctx) {
        <div class="bh-modal-backdrop" (click)="closeCellModal()">
          <div class="bh-modal-card" (click)="$event.stopPropagation()">
            <div class="bh-modal-header">
              <div>
                <h3 class="modal-title mb-0">
                  {{ (ctx.cell?.isLinked ? 'Manager:RateMapping:EditCellTitle' : 'Manager:RateMapping:LinkCellTitle') | abpLocalization }}
                </h3>
                <p class="modal-sub mb-0">
                  <strong>{{ ctx.roomType.name }}</strong> × <span class="code-chip">{{ ctx.ratePlan.code }}</span> {{ ctx.ratePlan.name }}
                </p>
              </div>
              <button type="button" class="close-btn" (click)="closeCellModal()">
                <i class="fa-solid fa-xmark"></i>
              </button>
            </div>

            <div class="bh-modal-body">
              <div class="auto-preview-banner mb-3">
                <span>{{ 'Manager:RateMapping:AutoPriceHint' | abpLocalization }}:</span>
                <strong>{{ (ctx.cell?.autoCalculatedBasePrice ?? ctx.roomType.basePrice) | number:'1.0-0' }} VNĐ</strong>
                <small class="text-muted">({{ ctx.roomType.basePrice | number:'1.0-0' }} × {{ ctx.ratePlan.defaultPriceAdjustmentPercent >= 0 ? '+' : '' }}{{ ctx.ratePlan.defaultPriceAdjustmentPercent }}%)</small>
              </div>

              <div class="mb-3">
                <label class="form-label fw-semibold">{{ 'Manager:RateMapping:PricingModeLabel' | abpLocalization }}</label>
                <div class="mode-switch">
                  <button
                    type="button"
                    class="mode-btn"
                    [class.active]="cellFormUseAutoPrice()"
                    (click)="cellFormUseAutoPrice.set(true)">
                    {{ 'Manager:RateMapping:ModeAuto' | abpLocalization }}
                  </button>
                  <button
                    type="button"
                    class="mode-btn"
                    [class.active]="!cellFormUseAutoPrice()"
                    (click)="cellFormUseAutoPrice.set(false)">
                    {{ 'Manager:RateMapping:ModeCustom' | abpLocalization }}
                  </button>
                </div>
              </div>

              @if (!cellFormUseAutoPrice()) {
                <div class="mb-3">
                  <label class="form-label fw-semibold">{{ 'Manager:RateMapping:CustomPriceLabel' | abpLocalization }} (VNĐ)</label>
                  <input
                    type="number"
                    min="1000"
                    step="1000"
                    class="form-control"
                    [ngModel]="cellFormCustomPrice()"
                    (ngModelChange)="cellFormCustomPrice.set($event !== null && $event !== '' ? +$event : null)" />
                </div>
              }

              <div class="row g-3 mb-3">
                <div class="col-6">
                  <label class="form-label fw-semibold">{{ 'Manager:RateMapping:MinNightsLabel' | abpLocalization }}</label>
                  <input
                    type="number"
                    min="1"
                    max="365"
                    class="form-control"
                    [placeholder]="'Common:Optional' | abpLocalization"
                    [ngModel]="cellFormMinNights()"
                    (ngModelChange)="cellFormMinNights.set($event !== null && $event !== '' ? +$event : null)" />
                </div>
                <div class="col-6">
                  <label class="form-label fw-semibold">{{ 'Manager:RateMapping:MaxNightsLabel' | abpLocalization }}</label>
                  <input
                    type="number"
                    min="1"
                    max="365"
                    class="form-control"
                    [placeholder]="'Common:Optional' | abpLocalization"
                    [ngModel]="cellFormMaxNights()"
                    (ngModelChange)="cellFormMaxNights.set($event !== null && $event !== '' ? +$event : null)" />
                </div>
              </div>

              <label class="toggle-row">
                <input
                  type="checkbox"
                  [ngModel]="cellFormIsActive()"
                  (ngModelChange)="cellFormIsActive.set($event)" />
                <span>{{ 'Manager:RateMapping:ActiveOnSaleLabel' | abpLocalization }}</span>
              </label>
            </div>

            <div class="bh-modal-footer">
              @if (ctx.cell?.isLinked) {
                <button
                  type="button"
                  class="btn btn-sm btn-outline-danger me-auto"
                  [disabled]="isSaving()"
                  (click)="confirmUnlinkCell(ctx)">
                  <i class="fa-solid fa-link-slash me-1"></i>
                  {{ 'Manager:RateMapping:UnlinkButton' | abpLocalization }}
                </button>
              }
              <button type="button" class="btn btn-sm btn-outline-secondary" (click)="closeCellModal()">
                {{ 'Common:Cancel' | abpLocalization }}
              </button>
              <button
                type="button"
                class="btn btn-sm btn-primary-save"
                [disabled]="isSaving()"
                (click)="saveCellModal()">
                <i class="fa-solid fa-floppy-disk me-1"></i>
                {{ 'Common:Save' | abpLocalization }}
              </button>
            </div>
          </div>
        </div>
      }

      <!-- Bulk Mapping Modal (Q2: OverwriteExisting defaults to false) -->
      @if (bulkModalOpen() && matrix(); as m) {
        <div class="bh-modal-backdrop" (click)="closeBulkModal()">
          <div class="bh-modal-card bulk-modal" (click)="$event.stopPropagation()">
            <div class="bh-modal-header">
              <div>
                <h3 class="modal-title mb-0">{{ 'Manager:RateMapping:BulkModalTitle' | abpLocalization }}</h3>
                <p class="modal-sub mb-0">{{ 'Manager:RateMapping:BulkModalSubtitle' | abpLocalization }}</p>
              </div>
              <button type="button" class="close-btn" (click)="closeBulkModal()">
                <i class="fa-solid fa-xmark"></i>
              </button>
            </div>

            <div class="bh-modal-body">
              <div class="row g-3 mb-3">
                <div class="col-md-6">
                  <div class="d-flex justify-content-between align-items-center mb-1">
                    <label class="form-label fw-semibold mb-0">{{ 'Manager:Room:Type' | abpLocalization }}</label>
                    <button type="button" class="btn-link-sm" (click)="toggleSelectAllRoomTypes()">
                      {{ (bulkSelectedRoomTypeIds().length === m.roomTypes.length ? 'Common:DeselectAll' : 'Common:SelectAll') | abpLocalization }}
                    </button>
                  </div>
                  <div class="checklist-box">
                    @for (rt of m.roomTypes; track rt.roomTypeId) {
                      <label class="check-item">
                        <input
                          type="checkbox"
                          [checked]="bulkSelectedRoomTypeIds().includes(rt.roomTypeId)"
                          (change)="toggleBulkRoomType(rt.roomTypeId)" />
                        <span>{{ rt.name }}</span>
                        <small class="ms-auto text-muted">{{ rt.basePrice | number:'1.0-0' }}</small>
                      </label>
                    }
                  </div>
                </div>

                <div class="col-md-6">
                  <div class="d-flex justify-content-between align-items-center mb-1">
                    <label class="form-label fw-semibold mb-0">{{ 'Manager:Rates:SectionRatePlans' | abpLocalization }}</label>
                    <button type="button" class="btn-link-sm" (click)="toggleSelectAllRatePlans()">
                      {{ (bulkSelectedRatePlanIds().length === m.ratePlans.length ? 'Common:DeselectAll' : 'Common:SelectAll') | abpLocalization }}
                    </button>
                  </div>
                  <div class="checklist-box">
                    @for (rp of m.ratePlans; track rp.ratePlanId) {
                      <label class="check-item">
                        <input
                          type="checkbox"
                          [checked]="bulkSelectedRatePlanIds().includes(rp.ratePlanId)"
                          (change)="toggleBulkRatePlan(rp.ratePlanId)" />
                        <span><strong>{{ rp.code }}</strong> — {{ rp.name }}</span>
                      </label>
                    }
                  </div>
                </div>
              </div>

              <div class="mb-3">
                <label class="form-label fw-semibold">{{ 'Manager:RateMapping:PricingModeLabel' | abpLocalization }}</label>
                <div class="mode-switch">
                  <button
                    type="button"
                    class="mode-btn"
                    [class.active]="bulkUseAutoPrice()"
                    (click)="bulkUseAutoPrice.set(true)">
                    {{ 'Manager:RateMapping:ModeAuto' | abpLocalization }}
                  </button>
                  <button
                    type="button"
                    class="mode-btn"
                    [class.active]="!bulkUseAutoPrice()"
                    (click)="bulkUseAutoPrice.set(false)">
                    {{ 'Manager:RateMapping:ModeCustom' | abpLocalization }}
                  </button>
                </div>
              </div>

              @if (!bulkUseAutoPrice()) {
                <div class="mb-3">
                  <label class="form-label fw-semibold">{{ 'Manager:RateMapping:CustomPriceLabel' | abpLocalization }} (VNĐ)</label>
                  <input
                    type="number"
                    min="1000"
                    step="1000"
                    class="form-control"
                    [ngModel]="bulkCustomPrice()"
                    (ngModelChange)="bulkCustomPrice.set($event !== null && $event !== '' ? +$event : null)" />
                </div>
              }

              <div class="row g-3 mb-3">
                <div class="col-6">
                  <label class="form-label fw-semibold">{{ 'Manager:RateMapping:MinNightsLabel' | abpLocalization }}</label>
                  <input
                    type="number"
                    min="1"
                    max="365"
                    class="form-control"
                    [placeholder]="'Common:Optional' | abpLocalization"
                    [ngModel]="bulkMinNights()"
                    (ngModelChange)="bulkMinNights.set($event !== null && $event !== '' ? +$event : null)" />
                </div>
                <div class="col-6">
                  <label class="form-label fw-semibold">{{ 'Manager:RateMapping:MaxNightsLabel' | abpLocalization }}</label>
                  <input
                    type="number"
                    min="1"
                    max="365"
                    class="form-control"
                    [placeholder]="'Common:Optional' | abpLocalization"
                    [ngModel]="bulkMaxNights()"
                    (ngModelChange)="bulkMaxNights.set($event !== null && $event !== '' ? +$event : null)" />
                </div>
              </div>

              <div class="d-flex flex-column gap-2">
                <label class="toggle-row">
                  <input
                    type="checkbox"
                    [ngModel]="bulkIsActive()"
                    (ngModelChange)="bulkIsActive.set($event)" />
                  <span>{{ 'Manager:RateMapping:ActiveOnSaleLabel' | abpLocalization }}</span>
                </label>
                <label class="toggle-row warn-row">
                  <input
                    type="checkbox"
                    [ngModel]="bulkOverwriteExisting()"
                    (ngModelChange)="bulkOverwriteExisting.set($event)" />
                  <span>{{ 'Manager:RateMapping:OverwriteExistingLabel' | abpLocalization }}</span>
                </label>
              </div>
            </div>

            <div class="bh-modal-footer">
              <button type="button" class="btn btn-sm btn-outline-secondary" (click)="closeBulkModal()">
                {{ 'Common:Cancel' | abpLocalization }}
              </button>
              <button
                type="button"
                class="btn btn-sm btn-primary-save"
                [disabled]="isSaving() || bulkSelectedRoomTypeIds().length === 0 || bulkSelectedRatePlanIds().length === 0"
                (click)="submitBulkModal()">
                <i class="fa-solid fa-check me-1"></i>
                {{ 'Manager:RateMapping:BulkApplyButton' | abpLocalization }}
              </button>
            </div>
          </div>
        </div>
      }
    </div>
  `,
  styles: [`
    .mapping-kpi-grid {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(170px, 1fr));
      gap: 0.75rem;
    }
    .kpi-card {
      background: #ffffff;
      border: 1px solid #e2e8f0;
      border-radius: 12px;
      padding: 0.9rem 1.1rem;
      display: flex;
      flex-direction: column;
      gap: 2px;
      .kpi-val { font-size: 1.5rem; font-weight: 800; color: #0f172a; line-height: 1.15; }
      .kpi-lbl { font-size: 0.78rem; color: #64748b; font-weight: 600; }
      &.kpi-active { border-left: 4px solid #16a34a; .kpi-val { color: #15803d; } }
      &.kpi-paused { border-left: 4px solid #f59e0b; .kpi-val { color: #b45309; } }
      &.kpi-unlinked { border-left: 4px solid #94a3b8; }
    }
    .mapping-toolbar {
      background: #ffffff;
      border: 1px solid #e2e8f0;
      border-radius: 12px;
      padding: 0.75rem 1rem;
      display: flex;
      justify-content: space-between;
      align-items: center;
      flex-wrap: wrap;
      gap: 0.75rem;
    }
    .toolbar-left, .toolbar-right {
      display: flex;
      align-items: center;
      gap: 0.65rem;
      flex-wrap: wrap;
    }
    .search-input-wrap {
      position: relative;
      min-width: 240px;
      i { position: absolute; left: 10px; top: 50%; transform: translateY(-50%); color: #94a3b8; font-size: 0.8rem; }
      input { padding-left: 30px; }
    }
    .status-filter-wrap { min-width: 185px; }
    .btn-bulk-map {
      background: #0f172a;
      color: #00ffff;
      border: 1px solid #0f172a;
      font-weight: 700;
      &:hover:not(:disabled) { background: #1e293b; color: #00ffff; }
    }
    .matrix-card {
      background: #ffffff;
      border: 1px solid #e2e8f0;
      border-radius: 12px;
      overflow: hidden;
    }
    .matrix-scroll {
      overflow-x: auto;
    }
    .matrix-table {
      width: 100%;
      border-collapse: separate;
      border-spacing: 0;
      th, td {
        border-bottom: 1px solid #e2e8f0;
        border-right: 1px solid #f1f5f9;
        vertical-align: top;
      }
      th {
        background: #f8fafc;
        padding: 12px;
      }
      .sticky-col {
        position: sticky;
        left: 0;
        z-index: 3;
        min-width: 220px;
        max-width: 240px;
        border-right: 1px solid #e2e8f0;
        background: #ffffff;
      }
      th.sticky-col {
        background: #f8fafc;
        z-index: 4;
        font-size: 0.78rem;
        text-transform: uppercase;
        color: #475569;
        font-weight: 700;
      }
    }
    .plan-col-header { min-width: 195px; }
    .plan-head-top { display: flex; align-items: center; justify-content: space-between; gap: 6px; margin-bottom: 4px; }
    .plan-code-badge {
      font-family: monospace;
      font-size: 0.72rem;
      font-weight: 700;
      background: #0f172a;
      color: #00ffff;
      padding: 2px 7px;
      border-radius: 5px;
    }
    .plan-adj-badge {
      font-size: 0.72rem;
      font-weight: 700;
      padding: 2px 6px;
      border-radius: 999px;
      background: #e2e8f0;
      color: #334155;
      &.is-neg { background: #dcfce7; color: #166534; }
      &.is-pos { background: #fef3c7; color: #92400e; }
    }
    .plan-name { font-size: 0.85rem; font-weight: 700; color: #0f172a; margin-bottom: 4px; }
    .plan-policy-tags { display: flex; gap: 4px; flex-wrap: wrap; margin-bottom: 6px; }
    .mini-tag {
      font-size: 0.68rem;
      font-weight: 600;
      padding: 1px 6px;
      border-radius: 4px;
      &.tag-ok { background: #e0f2fe; color: #0369a1; }
      &.tag-warn { background: #fee2e2; color: #b91c1c; }
      &.tag-bf { background: #fef3c7; color: #b45309; }
    }
    .col-bulk-actions, .row-bulk-actions {
      display: flex;
      gap: 4px;
      margin-top: 4px;
    }
    .tiny-action-btn {
      border: 1px solid #cbd5e1;
      background: #ffffff;
      border-radius: 5px;
      padding: 2px 6px;
      font-size: 0.75rem;
      cursor: pointer;
      &.btn-on { color: #16a34a; &:hover { background: #f0fdf4; border-color: #16a34a; } }
      &.btn-off { color: #64748b; &:hover { background: #f1f5f9; border-color: #64748b; } }
    }
    .room-row-cell {
      padding: 12px;
      .room-name { font-weight: 700; color: #0f172a; font-size: 0.88rem; }
      .room-meta {
        font-size: 0.76rem;
        color: #64748b;
        margin-top: 3px;
        display: flex;
        align-items: center;
        gap: 5px;
        .base-price { font-weight: 600; color: #0f766e; }
      }
    }
    .mapping-cell-td {
      padding: 8px;
      &.is-filtered-out { opacity: 0.25; }
    }
    .cell-card {
      border-radius: 10px;
      padding: 9px 10px;
      border: 1px solid #cbd5e1;
      cursor: pointer;
      transition: all 0.14s ease;
      display: flex;
      flex-direction: column;
      gap: 5px;
      &.is-active {
        background: #f0fdf4;
        border-color: #86efac;
        &:hover { border-color: #16a34a; box-shadow: 0 4px 10px rgba(22, 163, 74, 0.12); }
      }
      &.is-paused {
        background: #fffbeb;
        border-color: #fde68a;
        &:hover { border-color: #d97706; }
      }
    }
    .cell-top { display: flex; justify-content: space-between; align-items: center; gap: 4px; }
    .state-pill {
      font-size: 0.68rem;
      font-weight: 700;
      padding: 1px 6px;
      border-radius: 999px;
      &.pill-active { background: #dcfce7; color: #15803d; }
      &.pill-paused { background: #fef3c7; color: #b45309; }
    }
    .source-pill {
      font-size: 0.66rem;
      font-weight: 600;
      padding: 1px 5px;
      border-radius: 4px;
      background: #e2e8f0;
      color: #475569;
      &.is-custom { background: #e0f2fe; color: #0369a1; }
    }
    .cell-price {
      font-size: 0.96rem;
      font-weight: 800;
      color: #0f172a;
      font-variant-numeric: tabular-nums;
      span { font-size: 0.72rem; font-weight: 600; color: #64748b; }
    }
    .cell-nights { font-size: 0.72rem; color: #475569; font-weight: 600; }
    .cell-actions {
      display: flex;
      gap: 4px;
      margin-top: 2px;
      .cell-btn {
        border: 1px solid #cbd5e1;
        background: #ffffff;
        color: #475569;
        border-radius: 6px;
        width: 26px;
        height: 24px;
        display: inline-flex;
        align-items: center;
        justify-content: center;
        font-size: 0.72rem;
        cursor: pointer;
        &:hover { background: #f8fafc; color: #0f172a; border-color: #64748b; }
        &.btn-toggle-on { color: #16a34a; }
      }
    }
    .cell-unlinked-btn {
      width: 100%;
      min-height: 82px;
      border: 1.5px dashed #cbd5e1;
      border-radius: 10px;
      background: #f8fafc;
      color: #64748b;
      display: flex;
      flex-direction: column;
      align-items: center;
      justify-content: center;
      gap: 3px;
      font-size: 0.78rem;
      font-weight: 600;
      cursor: pointer;
      transition: all 0.14s ease;
      small { font-size: 0.7rem; color: #94a3b8; font-weight: 500; }
      &:hover {
        border-color: #0284c7;
        background: #f0f9ff;
        color: #0369a1;
      }
    }
    .bh-modal-backdrop {
      position: fixed;
      inset: 0;
      background: rgba(15, 23, 42, 0.55);
      z-index: 1060;
      display: flex;
      align-items: center;
      justify-content: center;
      padding: 1rem;
    }
    .bh-modal-card {
      width: 100%;
      max-width: 520px;
      max-height: 90vh;
      background: #ffffff;
      border-radius: 14px;
      box-shadow: 0 24px 50px rgba(15, 23, 42, 0.25);
      display: flex;
      flex-direction: column;
      overflow: hidden;
      &.bulk-modal { max-width: 680px; }
    }
    .bh-modal-header {
      padding: 1rem 1.25rem;
      border-bottom: 1px solid #e2e8f0;
      display: flex;
      justify-content: space-between;
      align-items: flex-start;
      .modal-title { font-size: 1rem; font-weight: 700; color: #0f172a; }
      .modal-sub { font-size: 0.8rem; color: #64748b; margin-top: 2px; }
      .code-chip { font-family: monospace; background: #0f172a; color: #00ffff; padding: 1px 6px; border-radius: 4px; font-size: 0.74rem; }
      .close-btn { border: none; background: transparent; color: #64748b; font-size: 1.1rem; cursor: pointer; }
    }
    .bh-modal-body { padding: 1.15rem 1.25rem; overflow-y: auto; }
    .bh-modal-footer {
      padding: 0.85rem 1.25rem;
      border-top: 1px solid #e2e8f0;
      background: #f8fafc;
      display: flex;
      justify-content: flex-end;
      gap: 0.5rem;
    }
    .auto-preview-banner {
      background: #f0f9ff;
      border: 1px solid #bae6fd;
      border-radius: 8px;
      padding: 0.6rem 0.85rem;
      font-size: 0.82rem;
      display: flex;
      align-items: center;
      gap: 6px;
      flex-wrap: wrap;
    }
    .mode-switch {
      display: grid;
      grid-template-columns: 1fr 1fr;
      gap: 6px;
      .mode-btn {
        border: 1px solid #cbd5e1;
        background: #ffffff;
        padding: 0.45rem 0.75rem;
        border-radius: 8px;
        font-size: 0.82rem;
        font-weight: 600;
        color: #475569;
        cursor: pointer;
        &.active { background: #0f172a; color: #00ffff; border-color: #0f172a; }
      }
    }
    .toggle-row {
      display: flex;
      align-items: center;
      gap: 8px;
      font-size: 0.84rem;
      font-weight: 600;
      color: #1e293b;
      cursor: pointer;
      &.warn-row { color: #b45309; }
    }
    .checklist-box {
      border: 1px solid #e2e8f0;
      border-radius: 8px;
      max-height: 170px;
      overflow-y: auto;
      padding: 6px;
      display: flex;
      flex-direction: column;
      gap: 4px;
      .check-item {
        display: flex;
        align-items: center;
        gap: 8px;
        padding: 5px 8px;
        border-radius: 6px;
        font-size: 0.82rem;
        cursor: pointer;
        &:hover { background: #f8fafc; }
      }
    }
    .btn-link-sm {
      border: none;
      background: transparent;
      color: #0284c7;
      font-size: 0.76rem;
      font-weight: 600;
      cursor: pointer;
    }
    .btn-primary-save {
      background: #0f172a;
      color: #00ffff;
      border: 1px solid #0f172a;
      font-weight: 700;
      &:hover:not(:disabled) { background: #1e293b; color: #00ffff; }
    }
  `],
})
export class RatePlanMappingMatrixComponent implements OnChanges {
  private readonly rateService = inject(ManagerRateService);
  private readonly toastr = inject(BhToastrService);
  private readonly confirmService = inject(BhConfirmService);
  private readonly localization = inject(LocalizationService);

  @Input() hotelId: string | null = null;
  @Output() openCalendar = new EventEmitter<OpenCalendarForMappingEvent>();
  @Output() mappingChanged = new EventEmitter<void>();

  readonly matrix = signal<RatePlanMappingMatrixDto | null>(null);
  readonly isLoading = signal<boolean>(false);
  readonly isSaving = signal<boolean>(false);
  readonly keyword = signal<string>('');
  readonly statusFilter = signal<'all' | 'active' | 'inactive' | 'unlinked'>('all');

  // Single cell modal
  readonly cellModalOpen = signal<boolean>(false);
  readonly editingContext = signal<{
    roomType: RatePlanMappingRoomTypeRowDto;
    ratePlan: RatePlanMappingPlanColDto;
    cell: RatePlanMappingCellDto | null;
  } | null>(null);
  readonly cellFormUseAutoPrice = signal<boolean>(true);
  readonly cellFormCustomPrice = signal<number | null>(null);
  readonly cellFormMinNights = signal<number | null>(null);
  readonly cellFormMaxNights = signal<number | null>(null);
  readonly cellFormIsActive = signal<boolean>(true);

  // Bulk modal
  readonly bulkModalOpen = signal<boolean>(false);
  readonly bulkSelectedRoomTypeIds = signal<string[]>([]);
  readonly bulkSelectedRatePlanIds = signal<string[]>([]);
  readonly bulkUseAutoPrice = signal<boolean>(true);
  readonly bulkCustomPrice = signal<number | null>(null);
  readonly bulkMinNights = signal<number | null>(null);
  readonly bulkMaxNights = signal<number | null>(null);
  readonly bulkIsActive = signal<boolean>(true);
  readonly bulkOverwriteExisting = signal<boolean>(false);

  private readonly cellLookup = computed(() => {
    const map = new Map<string, RatePlanMappingCellDto>();
    const m = this.matrix();
    if (!m) return map;
    for (const c of m.cells) {
      map.set(`${c.roomTypeId}::${c.ratePlanId}`, c);
    }
    return map;
  });

  readonly statusFilterOptions = computed<SelectOption[]>(() => [
    { value: 'all', label: this.localization.instant('Manager:RateMapping:FilterAll') },
    { value: 'active', label: this.localization.instant('Manager:RateMapping:StatusActive') },
    { value: 'inactive', label: this.localization.instant('Manager:RateMapping:StatusInactive') },
    { value: 'unlinked', label: this.localization.instant('Manager:RateMapping:StatusUnlinked') },
  ]);

  readonly filteredRoomTypes = computed(() => {
    const m = this.matrix();
    if (!m) return [];
    const kw = this.keyword().trim().toLowerCase();
    if (!kw) return m.roomTypes;
    const matchedByName = m.roomTypes.filter(rt => rt.name.toLowerCase().includes(kw));
    return matchedByName.length > 0 ? matchedByName : m.roomTypes;
  });

  readonly filteredRatePlans = computed(() => {
    const m = this.matrix();
    if (!m) return [];
    const kw = this.keyword().trim().toLowerCase();
    if (!kw) return m.ratePlans;
    const matched = m.ratePlans.filter(
      rp => rp.name.toLowerCase().includes(kw) || rp.code.toLowerCase().includes(kw)
    );
    return matched.length > 0 ? matched : m.ratePlans;
  });

  constructor() {
    bindRealtimeRefresh([RealtimeModules.Pricing], () => {
      if (this.hotelId && !this.cellModalOpen() && !this.bulkModalOpen()) {
        this.loadMatrix();
      }
    }, 350);
  }

  ngOnChanges(changes: SimpleChanges): void {
    if (changes['hotelId']) {
      if (this.hotelId) {
        this.loadMatrix();
      } else {
        this.matrix.set(null);
      }
    }
  }

  loadMatrix(): void {
    if (!this.hotelId) return;
    this.isLoading.set(true);
    this.rateService.getMappingMatrix(this.hotelId).subscribe({
      next: res => {
        this.matrix.set(res);
        this.isLoading.set(false);
      },
      error: () => {
        this.isLoading.set(false);
        this.toastr.error(this.localization.instant('Manager:RateMapping:LoadError'));
      },
    });
  }

  getCell(roomTypeId: string, ratePlanId: string): RatePlanMappingCellDto | null {
    return this.cellLookup().get(`${roomTypeId}::${ratePlanId}`) ?? null;
  }

  matchesStatusFilter(cell: RatePlanMappingCellDto | null): boolean {
    const filter = this.statusFilter();
    if (filter === 'all') return true;
    if (filter === 'unlinked') return !cell || !cell.isLinked;
    if (filter === 'active') return Boolean(cell?.isLinked && cell.isActive);
    return Boolean(cell?.isLinked && !cell.isActive);
  }

  openCellModal(
    roomType: RatePlanMappingRoomTypeRowDto,
    ratePlan: RatePlanMappingPlanColDto,
    cell: RatePlanMappingCellDto | null
  ): void {
    this.editingContext.set({ roomType, ratePlan, cell });
    this.cellFormUseAutoPrice.set(!(cell?.isLinked && cell.isCustomPrice));
    this.cellFormCustomPrice.set(cell?.customBasePrice ?? cell?.autoCalculatedBasePrice ?? roomType.basePrice);
    this.cellFormMinNights.set(cell?.minNights ?? null);
    this.cellFormMaxNights.set(cell?.maxNights ?? null);
    this.cellFormIsActive.set(cell?.isLinked ? cell.isActive : true);
    this.cellModalOpen.set(true);
  }

  closeCellModal(): void {
    this.cellModalOpen.set(false);
    this.editingContext.set(null);
  }

  saveCellModal(): void {
    const ctx = this.editingContext();
    if (!this.hotelId || !ctx || this.isSaving()) return;

    const min = this.cellFormMinNights();
    const max = this.cellFormMaxNights();
    if (min !== null && max !== null && min > max) {
      this.toastr.warning(this.localization.instant('BookingHotel:InvalidStayLengthConstraint'));
      return;
    }

    const dto: UpsertRatePlanMappingCellDto = {
      hotelId: this.hotelId,
      roomTypeId: ctx.roomType.roomTypeId,
      ratePlanId: ctx.ratePlan.ratePlanId,
      isActive: this.cellFormIsActive(),
      useAutoPrice: this.cellFormUseAutoPrice(),
      customBasePrice: this.cellFormUseAutoPrice() ? null : this.cellFormCustomPrice(),
      minNights: min,
      maxNights: max,
    };

    this.isSaving.set(true);
    this.rateService.upsertMappingCell(dto).subscribe({
      next: () => {
        this.isSaving.set(false);
        this.closeCellModal();
        this.toastr.success(this.localization.instant('Manager:RateMapping:SaveSuccess'));
        this.loadMatrix();
        this.mappingChanged.emit();
      },
      error: err => {
        this.isSaving.set(false);
        this.toastr.error(err?.error?.error?.message || this.localization.instant('Common:Error'));
      },
    });
  }

  quickToggleCell(cell: RatePlanMappingCellDto): void {
    if (!this.hotelId || this.isSaving()) return;
    this.isSaving.set(true);
    this.rateService
      .upsertMappingCell({
        hotelId: this.hotelId,
        roomTypeId: cell.roomTypeId,
        ratePlanId: cell.ratePlanId,
        isActive: !cell.isActive,
        useAutoPrice: !cell.isCustomPrice,
        customBasePrice: cell.isCustomPrice ? cell.customBasePrice : null,
        minNights: cell.minNights,
        maxNights: cell.maxNights,
      })
      .subscribe({
        next: () => {
          this.isSaving.set(false);
          this.loadMatrix();
          this.mappingChanged.emit();
        },
        error: () => {
          this.isSaving.set(false);
        },
      });
  }

  async confirmUnlinkCell(ctx: {
    roomType: RatePlanMappingRoomTypeRowDto;
    ratePlan: RatePlanMappingPlanColDto;
    cell: RatePlanMappingCellDto | null;
  }): Promise<void> {
    if (!this.hotelId) return;
    const confirmed = await this.confirmService.confirm({
      title: this.localization.instant('Manager:RateMapping:UnlinkConfirmTitle'),
      message: this.localization.instant('Manager:RateMapping:UnlinkConfirmMessage'),
      confirmText: this.localization.instant('Manager:RateMapping:UnlinkButton'),
      cancelText: this.localization.instant('Common:Cancel'),
      type: 'danger',
    });
    if (!confirmed) return;

    this.isSaving.set(true);
    this.rateService
      .deleteMappingCell(this.hotelId, ctx.roomType.roomTypeId, ctx.ratePlan.ratePlanId)
      .subscribe({
        next: () => {
          this.isSaving.set(false);
          this.closeCellModal();
          this.toastr.success(this.localization.instant('Manager:RateMapping:UnlinkSuccess'));
          this.loadMatrix();
          this.mappingChanged.emit();
        },
        error: err => {
          this.isSaving.set(false);
          this.toastr.error(err?.error?.error?.message || this.localization.instant('Common:Error'));
        },
      });
  }

  bulkToggle(target: { roomTypeId?: string; ratePlanId?: string; isActive: boolean }): void {
    if (!this.hotelId || this.isSaving()) return;
    const dto: BulkToggleRatePlanMappingsDto = {
      hotelId: this.hotelId,
      roomTypeId: target.roomTypeId,
      ratePlanId: target.ratePlanId,
      isActive: target.isActive,
    };
    this.isSaving.set(true);
    this.rateService.bulkToggleMappings(dto).subscribe({
      next: changed => {
        this.isSaving.set(false);
        if (changed > 0) {
          this.toastr.success(this.localization.instant('Manager:RateMapping:BulkToggleSuccess'));
          this.loadMatrix();
          this.mappingChanged.emit();
        }
      },
      error: () => {
        this.isSaving.set(false);
      },
    });
  }

  openBulkModal(): void {
    const m = this.matrix();
    if (!m) return;
    this.bulkSelectedRoomTypeIds.set(m.roomTypes.map(rt => rt.roomTypeId));
    this.bulkSelectedRatePlanIds.set([]);
    this.bulkUseAutoPrice.set(true);
    this.bulkCustomPrice.set(null);
    this.bulkMinNights.set(null);
    this.bulkMaxNights.set(null);
    this.bulkIsActive.set(true);
    this.bulkOverwriteExisting.set(false);
    this.bulkModalOpen.set(true);
  }

  closeBulkModal(): void {
    this.bulkModalOpen.set(false);
  }

  toggleBulkRoomType(id: string): void {
    this.bulkSelectedRoomTypeIds.update(list =>
      list.includes(id) ? list.filter(x => x !== id) : [...list, id]
    );
  }

  toggleBulkRatePlan(id: string): void {
    this.bulkSelectedRatePlanIds.update(list =>
      list.includes(id) ? list.filter(x => x !== id) : [...list, id]
    );
  }

  toggleSelectAllRoomTypes(): void {
    const m = this.matrix();
    if (!m) return;
    if (this.bulkSelectedRoomTypeIds().length === m.roomTypes.length) {
      this.bulkSelectedRoomTypeIds.set([]);
    } else {
      this.bulkSelectedRoomTypeIds.set(m.roomTypes.map(rt => rt.roomTypeId));
    }
  }

  toggleSelectAllRatePlans(): void {
    const m = this.matrix();
    if (!m) return;
    if (this.bulkSelectedRatePlanIds().length === m.ratePlans.length) {
      this.bulkSelectedRatePlanIds.set([]);
    } else {
      this.bulkSelectedRatePlanIds.set(m.ratePlans.map(rp => rp.ratePlanId));
    }
  }

  submitBulkModal(): void {
    if (!this.hotelId || this.isSaving()) return;
    const min = this.bulkMinNights();
    const max = this.bulkMaxNights();
    if (min !== null && max !== null && min > max) {
      this.toastr.warning(this.localization.instant('BookingHotel:InvalidStayLengthConstraint'));
      return;
    }

    const dto: BulkUpsertRatePlanMappingsDto = {
      hotelId: this.hotelId,
      roomTypeIds: this.bulkSelectedRoomTypeIds(),
      ratePlanIds: this.bulkSelectedRatePlanIds(),
      isActive: this.bulkIsActive(),
      useAutoPrice: this.bulkUseAutoPrice(),
      customBasePrice: this.bulkUseAutoPrice() ? null : this.bulkCustomPrice(),
      minNights: min,
      maxNights: max,
      overwriteExisting: this.bulkOverwriteExisting(),
    };

    this.isSaving.set(true);
    this.rateService.bulkUpsertMappings(dto).subscribe({
      next: () => {
        this.isSaving.set(false);
        this.closeBulkModal();
        this.toastr.success(this.localization.instant('Manager:RateMapping:BulkSaveSuccess'));
        this.loadMatrix();
        this.mappingChanged.emit();
      },
      error: err => {
        this.isSaving.set(false);
        this.toastr.error(err?.error?.error?.message || this.localization.instant('Common:Error'));
      },
    });
  }

  emitOpenCalendar(roomTypeId: string, ratePlanId: string): void {
    this.openCalendar.emit({ roomTypeId, ratePlanId });
  }
}
