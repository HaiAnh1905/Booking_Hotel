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
import { LocalizationPipe } from '@abp/ng.core';
import {
  ManagerBookingService,
  ManagerBookingDto,
  BookingStatus,
  PaymentStatus,
  RoomAssignmentStatus,
} from '../../../services/manager/manager-booking.service';

import { BhDatePipe } from '../../../../shared/pipes/bh-date.pipe';
@Component({
  selector: 'bh-booking-detail-modal',
  standalone: true,
  imports: [BhDatePipe, CommonModule, FormsModule, LocalizationPipe],
  template: `
    <div class="modal-backdrop" *ngIf="isOpen && booking">
      <div class="modal-dialog">
        <div class="modal-content">
          <div class="modal-header">
            <div class="header-left">
              <span class="badge bg-primary me-2 font-monospace">{{ booking.bookingCode }}</span>
              <h5 class="modal-title d-inline">
                {{ 'Manager:Booking:DetailTitle' | abpLocalization }}
              </h5>
              <span
                *ngIf="activeDetail()?.isEarlyCheckIn ?? booking.isEarlyCheckIn"
                class="badge bg-info-subtle text-dark border border-info ms-2"
              >
                <i class="fa-solid fa-sun me-1"></i
                >{{ 'Frontdesk:EarlyCheckInBadge' | abpLocalization }}
              </span>
            </div>
            <button type="button" class="btn-close" (click)="close()"></button>
          </div>

          <div class="modal-body">
            <!-- 3 Trạng thái độc lập -->
            <div class="status-summary-row p-3 bg-light rounded-3 border mb-3">
              <div class="row text-center">
                <div class="col-4">
                  <span class="d-block small text-muted mb-1">{{
                    'Manager:Booking:Status' | abpLocalization
                  }}</span>
                  <span class="badge" [ngClass]="getBookingBadgeClass(booking.bookingStatus)">
                    {{ getBookingStatusKey(booking.bookingStatus) | abpLocalization }}
                  </span>
                </div>
                <div class="col-4">
                  <span class="d-block small text-muted mb-1">{{
                    'Manager:Booking:PaymentStatus' | abpLocalization
                  }}</span>
                  <span class="badge" [ngClass]="getPaymentBadgeClass(booking.paymentStatus)">
                    {{ getPaymentStatusKey(booking.paymentStatus) | abpLocalization }}
                  </span>
                </div>
                <div class="col-4">
                  <span class="d-block small text-muted mb-1">{{
                    'Manager:Booking:RoomAssignment' | abpLocalization
                  }}</span>
                  <ng-container
                    *ngIf="
                      (activeDetail()?.roomAssignmentStatus ?? booking.roomAssignmentStatus) ===
                        RoomAssignmentStatus.PartiallyAssigned;
                      else normalAssignBadge
                    "
                  >
                    <span class="badge bg-warning text-dark d-block mb-1">
                      {{
                        'Manager:Booking:RoomAssignment_PartiallyAssigned'
                          | abpLocalization
                            : getAssignedRoomCount(activeDetail() || booking) + ''
                            : ((activeDetail()?.roomsCount ?? booking.roomsCount) || 1) + ''
                      }}
                    </span>
                    <span
                      class="small text-dark fw-semibold"
                      *ngIf="activeDetail()?.assignedRoomNumber ?? booking.assignedRoomNumber"
                    >
                      {{ activeDetail()?.assignedRoomNumber ?? booking.assignedRoomNumber }}
                    </span>
                  </ng-container>
                  <ng-template #normalAssignBadge>
                    <span class="badge bg-secondary">
                      {{
                        (activeDetail()?.assignedRoomNumber ?? booking.assignedRoomNumber) ||
                          (booking.bookingStatus === BookingStatus.Cancelled ||
                          booking.bookingStatus === BookingStatus.NoShow
                            ? '—'
                            : ('Manager:Booking:RoomAssignment_Unassigned' | abpLocalization))
                      }}
                    </span>
                  </ng-template>
                </div>
              </div>
            </div>

            <!-- Thông tin khách hàng & CCCD che masked -->
            <div class="detail-section mb-3">
              <h6 class="section-title">
                <i class="fa-solid fa-user me-2 text-primary"></i>
                {{ 'Manager:Guest:Info' | abpLocalization }}
              </h6>
              <div class="row g-2">
                <div class="col-6">
                  <span class="lbl">{{ 'Manager:Guest:Name' | abpLocalization }}:</span>
                  <span class="val">{{ booking.guestFullName }}</span>
                </div>
                <div class="col-6">
                  <span class="lbl">{{ 'Manager:Guest:Phone' | abpLocalization }}:</span>
                  <span class="val">{{ booking.guestPhone }}</span>
                </div>
                <div class="col-6">
                  <span class="lbl">{{ 'Manager:Guest:Email' | abpLocalization }}:</span>
                  <span class="val">{{ booking.guestEmail || '-' }}</span>
                </div>
                <div class="col-6">
                  <span class="lbl">{{ 'Manager:Guest:CCCD' | abpLocalization }}:</span>
                  <span class="val font-monospace">{{
                    booking.guestIdentityNumberMasked || '***-***-****'
                  }}</span>
                </div>
              </div>
            </div>

            <!-- Chi tiết phòng & Lịch lưu trú -->
            <div class="detail-section mb-3">
              <h6 class="section-title">
                <i class="fa-solid fa-bed me-2 text-primary"></i>
                {{ 'Manager:Booking:RoomAndDates' | abpLocalization }}
              </h6>
              <div class="row g-2">
                <div class="col-6">
                  <span class="lbl">{{ 'Manager:Room:Type' | abpLocalization }}:</span>
                  <span class="val">{{ booking.roomTypeName }}</span>
                </div>
                <div class="col-6">
                  <span class="lbl">{{ 'Manager:Booking:DirectTag' | abpLocalization }}:</span>
                  <span class="val">
                    <span *ngIf="booking.isDirectBooking" class="badge bg-success">{{
                      'Manager:Booking:DirectBooking' | abpLocalization
                    }}</span>
                    <span
                      *ngIf="!booking.isDirectBooking"
                      class="badge bg-light text-dark border"
                      >{{ 'Manager:Booking:OnlineBooking' | abpLocalization }}</span
                    >
                  </span>
                </div>
                <div class="col-6">
                  <span class="lbl">{{ 'Manager:Booking:CheckInDate' | abpLocalization }}:</span>
                  <span class="val">{{ booking.checkInDate | bhDate }}</span>
                </div>
                <div class="col-6">
                  <span class="lbl">{{ 'Manager:Booking:CheckOutDate' | abpLocalization }}:</span>
                  <span class="val">{{ booking.checkOutDate | bhDate }}</span>
                </div>
                <div
                  class="col-6"
                  *ngIf="activeDetail()?.actualCheckInTime || booking.actualCheckInTime"
                >
                  <span class="lbl"
                    >{{ 'Manager:Booking:ActualCheckInTime' | abpLocalization }}:</span
                  >
                  <span class="val fw-semibold text-success">{{
                    activeDetail()?.actualCheckInTime || booking.actualCheckInTime
                      | bhDate: 'datetime'
                  }}</span>
                </div>
                <div
                  class="col-6"
                  *ngIf="activeDetail()?.actualCheckOutTime || booking.actualCheckOutTime"
                >
                  <span class="lbl">{{ 'Frontdesk:ActualCheckOut' | abpLocalization }}:</span>
                  <span class="val">{{
                    activeDetail()?.actualCheckOutTime || booking.actualCheckOutTime
                      | bhDate: 'datetime'
                  }}</span>
                </div>
              </div>
            </div>

            <!-- Dòng tiền & Thanh toán -->
            <div class="detail-section mb-3">
              <h6 class="section-title">
                <i class="fa-solid fa-receipt me-2 text-primary"></i>
                {{ 'Manager:Booking:Financials' | abpLocalization }}
              </h6>
              <div class="row g-2">
                <div class="col-4">
                  <span class="lbl">{{ 'Manager:Booking:TotalAmount' | abpLocalization }}:</span>
                  <span class="val fw-bold text-primary"
                    >{{
                      activeDetail()?.totalAmount ?? booking.totalAmount | number: '1.0-0'
                    }}
                    ₫</span
                  >
                </div>
                <div class="col-4">
                  <span class="lbl"
                    >{{ 'Manager:Booking:TotalPaidAmount' | abpLocalization }}:</span
                  >
                  <span class="val fw-bold text-success"
                    >{{
                      activeDetail()?.totalPaidAmount ?? booking.totalPaidAmount ?? 0
                        | number: '1.0-0'
                    }}
                    ₫</span
                  >
                </div>
                <div class="col-4">
                  <span class="lbl"
                    >{{ 'Manager:Booking:OutstandingAmount' | abpLocalization }}:</span
                  >
                  <span
                    class="val fw-bold"
                    [class.text-danger]="
                      (activeDetail()?.outstandingAmount ?? booking.outstandingAmount ?? 0) > 0
                    "
                  >
                    {{
                      activeDetail()?.outstandingAmount ?? booking.outstandingAmount ?? 0
                        | number: '1.0-0'
                    }}
                    ₫
                  </span>
                </div>
                <div
                  class="col-12"
                  *ngIf="(activeDetail()?.penaltyAmount ?? booking.penaltyAmount) > 0"
                >
                  <span class="lbl text-danger"
                    >{{ 'Manager:Booking:PenaltyAmount' | abpLocalization }}:</span
                  >
                  <span class="val text-danger fw-bold"
                    >{{
                      activeDetail()?.penaltyAmount ?? booking.penaltyAmount | number: '1.0-0'
                    }}
                    ₫</span
                  >
                </div>
                <div
                  class="col-12"
                  *ngIf="activeDetail()?.waivePenaltyReason || booking.waivePenaltyReason"
                >
                  <span class="lbl text-muted"
                    >{{ 'Manager:Booking:WaivePenaltyReason' | abpLocalization }}:</span
                  >
                  <span class="val fst-italic">{{
                    activeDetail()?.waivePenaltyReason || booking.waivePenaltyReason
                  }}</span>
                </div>
              </div>
            </div>

            <!-- Thông tin Nhận phòng sớm (RM-019) -->
            <div
              class="detail-section mb-3"
              *ngIf="activeDetail()?.isEarlyCheckIn ?? booking.isEarlyCheckIn"
            >
              <h6 class="section-title text-dark">
                <i class="fa-solid fa-sun me-2 text-info"></i>
                {{ 'Manager:Booking:EarlyCheckInSectionTitle' | abpLocalization }}
              </h6>
              <div class="p-2 px-3 rounded-3 bg-light border border-info-subtle small">
                <div
                  class="d-flex justify-content-between mb-1"
                  *ngIf="
                    (activeDetail()?.earlyCheckInMinutes ?? booking.earlyCheckInMinutes ?? 0) > 0
                  "
                >
                  <span class="text-muted"
                    >{{ 'Frontdesk:EarlyCheckInBadge' | abpLocalization }}:</span
                  >
                  <strong>{{
                    'Frontdesk:EarlyCheckInMinutesInfo'
                      | abpLocalization
                        : (activeDetail()?.earlyCheckInMinutes ??
                            booking.earlyCheckInMinutes ??
                            0) + ''
                  }}</strong>
                </div>
                <div class="d-flex justify-content-between mb-1">
                  <span class="text-muted"
                    >{{ 'Frontdesk:EarlyCheckInFeeLabel' | abpLocalization }}:</span
                  >
                  <strong>
                    <ng-container
                      *ngIf="
                        activeDetail()?.earlyCheckInWaived ?? booking.earlyCheckInWaived;
                        else mgrEarlyFee
                      "
                    >
                      <span
                        class="badge bg-success-subtle text-success border border-success-subtle"
                      >
                        {{ 'Frontdesk:EarlyCheckInWaivedBadge' | abpLocalization }} (0 ₫)
                      </span>
                    </ng-container>
                    <ng-template #mgrEarlyFee>
                      <span class="text-primary"
                        >+{{
                          activeDetail()?.earlyCheckInFee ?? booking.earlyCheckInFee ?? 0
                            | number: '1.0-0'
                        }}
                        ₫</span
                      >
                    </ng-template>
                  </strong>
                </div>
                <ng-container
                  *ngIf="activeDetail()?.earlyCheckInWaived ?? booking.earlyCheckInWaived"
                >
                  <div
                    class="d-flex justify-content-between mb-1"
                    *ngIf="
                      (activeDetail()?.earlyCheckInOriginalFee ??
                        booking.earlyCheckInOriginalFee ??
                        0) > 0
                    "
                  >
                    <span class="text-muted"
                      >{{ 'Frontdesk:EarlyCheckInOriginalFeeLabel' | abpLocalization }}:</span
                    >
                    <span class="text-decoration-line-through text-muted"
                      >{{
                        activeDetail()?.earlyCheckInOriginalFee ??
                          booking.earlyCheckInOriginalFee ??
                          0 | number: '1.0-0'
                      }}
                      ₫</span
                    >
                  </div>
                  <div
                    class="d-flex justify-content-between mb-1"
                    *ngIf="
                      activeDetail()?.earlyCheckInWaivedByUserName ||
                      booking.earlyCheckInWaivedByUserName
                    "
                  >
                    <span class="text-muted"
                      >{{ 'Frontdesk:EarlyCheckInWaivedByLabel' | abpLocalization }}:</span
                    >
                    <strong>{{
                      activeDetail()?.earlyCheckInWaivedByUserName ||
                        booking.earlyCheckInWaivedByUserName
                    }}</strong>
                  </div>
                  <div
                    *ngIf="
                      activeDetail()?.earlyCheckInWaivedReason || booking.earlyCheckInWaivedReason
                    "
                  >
                    <span class="text-muted"
                      >{{ 'Frontdesk:EarlyCheckInWaivedReasonLabel' | abpLocalization }}:
                    </span>
                    <strong>{{
                      activeDetail()?.earlyCheckInWaivedReason || booking.earlyCheckInWaivedReason
                    }}</strong>
                  </div>
                </ng-container>
              </div>
            </div>

            <!-- Ngoại lệ Check-out còn công nợ (RM-017 US5) -->
            <div
              class="detail-section mb-3"
              *ngIf="activeDetail()?.outstandingCheckoutReason || booking.outstandingCheckoutReason"
            >
              <h6 class="section-title text-danger">
                <i class="fa-solid fa-shield-exclamation me-2"></i>
                {{ 'Frontdesk:CheckoutOutstandingInfoSection' | abpLocalization }}
              </h6>
              <div class="p-2 px-3 rounded-3 bg-danger-subtle border border-danger-subtle small">
                <div class="d-flex justify-content-between mb-1">
                  <span
                    >{{ 'Frontdesk:CheckoutOutstandingAmountRecorded' | abpLocalization }}:</span
                  >
                  <strong class="text-danger"
                    >{{
                      activeDetail()?.outstandingAmountAtCheckout ??
                        booking.outstandingAmountAtCheckout ??
                        0 | number: '1.0-0'
                    }}
                    ₫</strong
                  >
                </div>
                <div
                  class="d-flex justify-content-between mb-1"
                  *ngIf="
                    activeDetail()?.outstandingCheckoutApprovedByUserName ||
                    booking.outstandingCheckoutApprovedByUserName
                  "
                >
                  <span>{{ 'Frontdesk:CheckoutOutstandingApprovedBy' | abpLocalization }}:</span>
                  <strong>{{
                    activeDetail()?.outstandingCheckoutApprovedByUserName ||
                      booking.outstandingCheckoutApprovedByUserName
                  }}</strong>
                </div>
                <div
                  class="d-flex justify-content-between mb-1"
                  *ngIf="activeDetail()?.outstandingCheckoutTime || booking.outstandingCheckoutTime"
                >
                  <span>{{ 'Frontdesk:CheckoutOutstandingApprovedAt' | abpLocalization }}:</span>
                  <strong>{{
                    activeDetail()?.outstandingCheckoutTime || booking.outstandingCheckoutTime
                      | bhDate: 'datetime'
                  }}</strong>
                </div>
                <div>
                  <span class="text-muted">{{ 'Approvals:Reason' | abpLocalization }}: </span>
                  <strong>{{
                    activeDetail()?.outstandingCheckoutReason || booking.outstandingCheckoutReason
                  }}</strong>
                </div>
              </div>
            </div>

            <!-- Đơn liên kết cùng nhóm lưu trú (RM-021) -->
            <div
              class="detail-section mb-3"
              *ngIf="(activeDetail()?.linkedBookings?.length ?? 0) > 0"
            >
              <h6 class="section-title">
                <i class="fa-solid fa-link me-2 text-info"></i>
                {{ 'Frontdesk:LinkedBookingsSection' | abpLocalization }}
              </h6>
              <div class="d-flex flex-column gap-2">
                <div
                  *ngFor="let lb of activeDetail()?.linkedBookings"
                  class="p-2 rounded-3 bg-light border small d-flex justify-content-between align-items-center"
                >
                  <div>
                    <strong class="font-monospace">{{ lb.bookingCode }}</strong>
                    <span class="badge bg-info-subtle text-dark ms-1">
                      {{
                        (lb.isParent
                          ? 'Frontdesk:LinkedBookingParentTag'
                          : 'Frontdesk:LinkedBookingChildTag'
                        ) | abpLocalization
                      }}
                    </span>
                    <div class="text-muted" style="font-size: 0.78rem;">
                      {{ lb.roomTypeName }} ({{ lb.roomsCount }}) · {{ lb.checkInDate | bhDate }} →
                      {{ lb.checkOutDate | bhDate }}
                      <span *ngIf="lb.assignedRoomNumbers"> · {{ lb.assignedRoomNumbers }}</span>
                    </div>
                  </div>
                  <div class="text-end">
                    <strong>{{ lb.totalAmount | number: '1.0-0' }} ₫</strong>
                    <div
                      *ngIf="lb.outstandingAmount > 0"
                      class="text-danger"
                      style="font-size: 0.76rem;"
                    >
                      -{{ lb.outstandingAmount | number: '1.0-0' }} ₫
                    </div>
                  </div>
                </div>
              </div>
            </div>

            <!-- Lịch sử đặt thêm phòng (RM-021) -->
            <div
              class="detail-section mb-3"
              *ngIf="(activeDetail()?.roomAdditions?.length ?? 0) > 0"
            >
              <h6 class="section-title">
                <i class="fa-solid fa-door-open me-2 text-success"></i>
                {{ 'Frontdesk:RoomAdditionsSection' | abpLocalization }}
              </h6>
              <div class="d-flex flex-column gap-2">
                <div
                  *ngFor="let add of activeDetail()?.roomAdditions"
                  class="p-2 rounded-3 bg-light border small"
                >
                  <div class="d-flex justify-content-between align-items-center">
                    <strong>
                      {{ add.roomTypeNameSnapshot }} × {{ add.addedRoomsCount }}
                      <span
                        *ngIf="add.linkedBookingCode"
                        class="badge bg-info-subtle text-dark ms-1"
                        >{{ add.linkedBookingCode }}</span
                      >
                    </strong>
                    <strong class="text-success"
                      >+{{ add.additionalAmount | number: '1.0-0' }} ₫</strong
                    >
                  </div>
                  <div
                    class="d-flex justify-content-between text-muted mt-1"
                    style="font-size: 0.78rem;"
                  >
                    <span>
                      {{ add.checkInDate | bhDate }} → {{ add.checkOutDate | bhDate }}
                      <span *ngIf="add.assignedRoomNumbersSnapshot">
                        · {{ add.assignedRoomNumbersSnapshot }}</span
                      >
                    </span>
                    <span
                      >{{ add.creationTime | bhDate: 'datetime' }} ·
                      {{ add.processedByUserName || '—' }}</span
                    >
                  </div>
                  <div
                    *ngIf="add.notes"
                    class="text-secondary fst-italic mt-1"
                    style="font-size: 0.78rem;"
                  >
                    {{ add.notes }}
                  </div>
                </div>
              </div>
            </div>

            <!-- Lịch sử gia hạn lưu trú (RM-017 FR-015) -->
            <div
              class="detail-section mb-3"
              *ngIf="(activeDetail()?.stayExtensions?.length ?? 0) > 0"
            >
              <h6 class="section-title">
                <i class="fa-solid fa-calendar-plus me-2 text-success"></i>
                {{ 'Manager:Booking:StayExtensionsTitle' | abpLocalization }}
              </h6>
              <div class="d-flex flex-column gap-2">
                <div
                  *ngFor="let ext of activeDetail()?.stayExtensions"
                  class="p-2 rounded-3 bg-light border small"
                >
                  <div class="d-flex justify-content-between align-items-center">
                    <strong>
                      {{ ext.previousCheckOutDate | bhDate }} → {{ ext.newCheckOutDate | bhDate }}
                      <span class="badge bg-success-subtle text-success ms-1">{{
                        'Frontdesk:ExtendStayHistoryNights' | abpLocalization: ext.addedNights + ''
                      }}</span>
                    </strong>
                    <strong class="text-success"
                      >+{{ ext.additionalAmount | number: '1.0-0' }} ₫</strong
                    >
                  </div>
                  <div
                    class="d-flex justify-content-between text-muted mt-1"
                    style="font-size: 0.78rem;"
                  >
                    <span>
                      {{ ext.ratePlanNameSnapshot || ext.ratePlanCodeSnapshot }}
                      <span
                        *ngIf="ext.isAlternativeRatePlan"
                        class="badge bg-warning-subtle text-dark ms-1"
                      >
                        {{ 'Frontdesk:ExtendStayAlternativeRatePlanBadge' | abpLocalization }}
                      </span>
                    </span>
                    <span
                      >{{ ext.creationTime | bhDate: 'datetime' }} ·
                      {{ ext.processedByUserName || '—' }}</span
                    >
                  </div>
                  <div
                    *ngIf="ext.notes"
                    class="text-secondary fst-italic mt-1"
                    style="font-size: 0.78rem;"
                  >
                    {{ ext.notes }}
                  </div>
                </div>
              </div>
            </div>

            <!-- Nhật ký kiểm toán lưu trú (RM-017 FR-020 / Q5) -->
            <div
              class="detail-section mb-3"
              *ngIf="(activeDetail()?.stayAuditLogs?.length ?? 0) > 0"
            >
              <h6 class="section-title">
                <i class="fa-solid fa-clock-rotate-left me-2 text-primary"></i>
                {{ 'Manager:Booking:StayAuditLogsTitle' | abpLocalization }}
              </h6>
              <div class="d-flex flex-column gap-2" style="max-height: 200px; overflow-y: auto;">
                <div
                  *ngFor="let log of activeDetail()?.stayAuditLogs"
                  class="p-2 rounded-3 bg-light border small"
                >
                  <div class="d-flex justify-content-between align-items-center">
                    <span class="badge bg-secondary-subtle text-dark">
                      {{ 'Manager:Booking:AuditAction_' + log.actionType | abpLocalization }}
                    </span>
                    <span class="text-muted" style="font-size: 0.75rem;">
                      {{ log.actionTime | bhDate: 'datetime' }} · {{ log.actorUserName }}
                    </span>
                  </div>
                  <div *ngIf="log.reason" class="text-secondary mt-1" style="font-size: 0.78rem;">
                    {{ log.reason }}
                  </div>
                </div>
              </div>
            </div>

            <!-- Ghi chú hợp đồng & Yêu cầu đặc biệt -->
            <div
              class="detail-section"
              *ngIf="booking.contractNotes || booking.specialRequests || booking.rejectionReason"
            >
              <h6 class="section-title">
                <i class="fa-solid fa-note-sticky me-2 text-primary"></i>
                {{ 'Common:Notes' | abpLocalization }}
              </h6>
              <p *ngIf="booking.contractNotes" class="mb-1 small">
                <strong>Hợp đồng:</strong> {{ booking.contractNotes }}
              </p>
              <p *ngIf="booking.specialRequests" class="mb-1 small">
                <strong>Yêu cầu:</strong> {{ booking.specialRequests }}
              </p>
              <p *ngIf="booking.rejectionReason" class="mb-1 small text-danger">
                <strong>Lý do từ chối:</strong> {{ booking.rejectionReason }}
              </p>
            </div>

            <!-- Từ chối Box (nếu đang bấm Từ chối) -->
            <div
              *ngIf="isRejecting()"
              class="reject-box mt-3 p-3 bg-danger-subtle rounded-3 border border-danger"
            >
              <label class="form-label small fw-bold text-danger"
                >Lý do từ chối booking <span class="text-danger">*</span></label
              >
              <textarea
                class="form-control form-control-sm mb-2"
                rows="2"
                [(ngModel)]="rejectReason"
              ></textarea>
              <div class="d-flex justify-content-end gap-2">
                <button
                  type="button"
                  class="btn btn-sm btn-outline-secondary"
                  (click)="isRejecting.set(false)"
                >
                  Hủy
                </button>
                <button
                  type="button"
                  class="btn btn-sm btn-danger"
                  [disabled]="!rejectReason"
                  (click)="confirmReject()"
                >
                  Xác Nhận Từ Chối
                </button>
              </div>
            </div>
          </div>

          <div class="modal-footer">
            <!-- Nút duyệt/từ chối nếu PendingConfirmation -->
            <ng-container
              *ngIf="booking.bookingStatus === BookingStatus.PendingConfirmation && !isRejecting()"
            >
              <button type="button" class="btn btn-outline-danger" (click)="isRejecting.set(true)">
                <i class="fa-solid fa-xmark me-1"></i>
                {{ 'Manager:Booking:Reject' | abpLocalization }}
              </button>
              <button type="button" class="btn btn-success" (click)="confirmBooking()">
                <i class="fa-solid fa-check me-1"></i>
                {{ 'Manager:Booking:Confirm' | abpLocalization }}
              </button>
            </ng-container>

            <!-- Nút No-Show nếu Confirmed -->
            <button
              type="button"
              class="btn btn-warning"
              *ngIf="booking.canMarkNoShow"
              (click)="triggerNoShow()"
            >
              <i class="fa-solid fa-user-xmark me-1"></i>
              {{ 'Manager:Booking:MarkNoShow' | abpLocalization }}
            </button>

            <button type="button" class="btn btn-outline-secondary" (click)="close()">
              {{ 'Common:Close' | abpLocalization }}
            </button>
          </div>
        </div>
      </div>
    </div>
  `,
  styles: [
    `
      .modal-backdrop {
        position: fixed;
        top: 0;
        left: 0;
        right: 0;
        bottom: 0;
        background: rgba(15, 23, 42, 0.6);
        display: flex;
        align-items: center;
        justify-content: center;
        z-index: 1050;
      }
      .modal-dialog {
        width: 100%;
        max-width: 620px;
        margin: 20px;
      }
      .modal-content {
        background: #ffffff;
        border-radius: 12px;
        overflow: hidden;
        border: 1px solid #e2e8f0;
      }
      .modal-header {
        padding: 16px 20px;
        border-bottom: 1px solid #f1f5f9;
        display: flex;
        justify-content: space-between;
        align-items: center;
      }
      .modal-body {
        padding: 20px;
        max-height: 75vh;
        overflow-y: auto;
      }
      .modal-footer {
        padding: 14px 20px;
        border-top: 1px solid #f1f5f9;
        display: flex;
        justify-content: flex-end;
        gap: 10px;
        background: #f8fafc;
      }
      .detail-section {
        border-bottom: 1px solid #f1f5f9;
        padding-bottom: 12px;
        .section-title {
          font-size: 0.875rem;
          font-weight: 700;
          color: #0f172a;
          margin-bottom: 8px;
        }
        .lbl {
          font-size: 0.8125rem;
          color: #64748b;
          display: block;
        }
        .val {
          font-size: 0.875rem;
          color: #0f172a;
          font-weight: 500;
        }
      }
    `,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BookingDetailModalComponent implements OnChanges {
  private bookingService = inject(ManagerBookingService);

  readonly BookingStatus = BookingStatus;
  readonly PaymentStatus = PaymentStatus;
  readonly RoomAssignmentStatus = RoomAssignmentStatus;

  @Input() isOpen = false;
  @Input() booking: ManagerBookingDto | null = null;
  @Input() hotelId = '';

  @Output() closed = new EventEmitter<void>();
  @Output() statusUpdated = new EventEmitter<ManagerBookingDto>();
  @Output() noShowTriggered = new EventEmitter<ManagerBookingDto>();

  readonly activeDetail = signal<ManagerBookingDto | null>(null);
  isRejecting = signal<boolean>(false);
  rejectReason = '';

  ngOnChanges(changes: SimpleChanges): void {
    if ((changes['isOpen'] || changes['booking']) && this.isOpen && this.booking && this.hotelId) {
      this.activeDetail.set(this.booking);
      this.bookingService.get(this.booking.id, this.hotelId).subscribe({
        next: fullDetail => this.activeDetail.set(fullDetail),
        error: () => {
          // Keep existing summary fallback
        },
      });
    } else if (!this.isOpen) {
      this.activeDetail.set(null);
    }
  }

  confirmBooking(): void {
    if (!this.booking || !this.hotelId) return;

    this.bookingService.confirm(this.booking.id, this.hotelId).subscribe({
      next: updated => {
        this.statusUpdated.emit(updated);
        this.close();
      },
      error: err => alert(err.error?.error?.message || 'Lỗi xác nhận booking'),
    });
  }

  confirmReject(): void {
    if (!this.booking || !this.hotelId || !this.rejectReason) return;

    this.bookingService
      .reject(this.booking.id, {
        hotelId: this.hotelId,
        reason: this.rejectReason,
      })
      .subscribe({
        next: updated => {
          this.isRejecting.set(false);
          this.statusUpdated.emit(updated);
          this.close();
        },
        error: err => alert(err.error?.error?.message || 'Lỗi từ chối booking'),
      });
  }

  triggerNoShow(): void {
    if (!this.booking) return;
    this.noShowTriggered.emit(this.booking);
    this.close();
  }

  close(): void {
    this.isRejecting.set(false);
    this.rejectReason = '';
    this.closed.emit();
  }

  getBookingBadgeClass(status: BookingStatus): string {
    switch (status) {
      case BookingStatus.Confirmed:
        return 'bg-primary';
      case BookingStatus.CheckedIn:
        return 'bg-success';
      case BookingStatus.Completed:
        return 'bg-info text-dark';
      case BookingStatus.PendingPayment:
      case BookingStatus.PendingConfirmation:
        return 'bg-warning text-dark';
      case BookingStatus.Rejected:
      case BookingStatus.Cancelled:
      case BookingStatus.NoShow:
        return 'bg-danger';
      default:
        return 'bg-secondary';
    }
  }

  getBookingStatusKey(status: BookingStatus): string {
    switch (status) {
      case BookingStatus.Confirmed:
        return 'Manager:Booking:Status_Confirmed';
      case BookingStatus.CheckedIn:
        return 'Manager:Booking:Status_CheckedIn';
      case BookingStatus.Completed:
        return 'Manager:Booking:Status_Completed';
      case BookingStatus.PendingPayment:
        return 'Manager:Booking:Status_PendingPayment';
      case BookingStatus.PendingConfirmation:
        return 'Manager:Booking:Status_Pending';
      case BookingStatus.Rejected:
        return 'Manager:Booking:Status_Rejected';
      case BookingStatus.Cancelled:
        return 'Manager:Booking:Status_Cancelled';
      case BookingStatus.NoShow:
        return 'Manager:Booking:Status_NoShow';
      default:
        return '';
    }
  }

  getPaymentBadgeClass(status: PaymentStatus): string {
    switch (status) {
      case PaymentStatus.Paid:
        return 'bg-success';
      case PaymentStatus.PartiallyPaid:
        return 'bg-warning text-dark';
      case PaymentStatus.Refunded:
        return 'bg-info text-dark';
      default:
        return 'bg-danger';
    }
  }

  getAssignedRoomCount(b: ManagerBookingDto): number {
    if (!b.assignedRoomNumber) return 0;
    return b.assignedRoomNumber.split(',').filter(s => s.trim().length > 0).length;
  }

  getPaymentStatusKey(status: PaymentStatus): string {
    switch (status) {
      case PaymentStatus.Paid:
        return 'Manager:Booking:PaymentStatus_Paid';
      case PaymentStatus.PartiallyPaid:
        return 'Manager:Booking:PaymentStatus_PartiallyPaid';
      case PaymentStatus.Refunded:
        return 'Manager:Booking:PaymentStatus_Refunded';
      default:
        return 'Manager:Booking:PaymentStatus_Unpaid';
    }
  }
}
