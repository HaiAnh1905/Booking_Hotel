import { Injectable, inject } from '@angular/core';
import { RestService } from '@abp/ng.core';
import { Observable } from 'rxjs';
import { BookingPaymentTransactionDto } from '../models/customer-booking.models';

export interface InitiateBookingPaymentInput {
  bookingId: string;
  bankCode?: string | null;
}

export interface InitiateBookingPaymentResultDto {
  transactionId: string;
  transactionCode: string;
  bookingId: string;
  bookingCode: string;
  amount: number;
  currency: string;
  providerMode: string;
  paymentUrl: string;
}

export interface CompleteSimulatedPaymentInput {
  transactionCode: string;
  signature: string;
  outcome: 'Success' | 'Failed' | 'Cancelled';
  bankCode?: string | null;
}

export interface CompleteSimulatedPaymentResultDto {
  returnUrl: string;
}

export interface VerifyPaymentReturnResultDto {
  isSuccess: boolean;
  isSignatureValid: boolean;
  transactionCode: string;
  bookingId?: string | null;
  bookingCode: string;
  amount: number;
  currency: string;
  transactionStatus: number;
  bookingStatus: number;
  paymentStatus: number;
  responseCode?: string | null;
  gatewayTransactionNo?: string | null;
  bankCode?: string | null;
  paidAt?: string | null;
  messageKey: string;
}

@Injectable({ providedIn: 'root' })
export class BookingPaymentService {
  private readonly restService = inject(RestService);
  private readonly apiName = 'Default';
  private readonly baseUrl = '/api/app/booking-payments';

  initiateOnlinePayment(input: InitiateBookingPaymentInput): Observable<InitiateBookingPaymentResultDto> {
    return this.restService.request<InitiateBookingPaymentInput, InitiateBookingPaymentResultDto>(
      {
        method: 'POST',
        url: `${this.baseUrl}/initiate`,
        body: input,
      },
      { apiName: this.apiName, skipHandleError: true }
    );
  }

  completeSimulatedPayment(input: CompleteSimulatedPaymentInput): Observable<CompleteSimulatedPaymentResultDto> {
    return this.restService.request<CompleteSimulatedPaymentInput, CompleteSimulatedPaymentResultDto>(
      {
        method: 'POST',
        url: `${this.baseUrl}/simulated-complete`,
        body: input,
      },
      { apiName: this.apiName, skipHandleError: true }
    );
  }

  verifyReturn(queryParameters: Record<string, string>): Observable<VerifyPaymentReturnResultDto> {
    return this.restService.request<{ queryParameters: Record<string, string> }, VerifyPaymentReturnResultDto>(
      {
        method: 'POST',
        url: `${this.baseUrl}/verify-return`,
        body: { queryParameters },
      },
      { apiName: this.apiName, skipHandleError: true }
    );
  }

  getByBooking(bookingId: string): Observable<BookingPaymentTransactionDto[]> {
    return this.restService.request<void, BookingPaymentTransactionDto[]>(
      {
        method: 'GET',
        url: `${this.baseUrl}/by-booking/${bookingId}`,
      },
      { apiName: this.apiName, skipHandleError: true }
    );
  }
}
