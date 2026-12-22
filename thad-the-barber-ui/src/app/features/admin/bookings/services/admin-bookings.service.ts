import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../../../environments/environment';
import { DayRange } from '../../../booking/models/day-range.model';
import { AdminBookingRequestDto } from '../dtos/admin-booking-request.dto';
import { AdminBookingDto } from '../dtos/admin-booking.dto';
import { AdminCustomerDto } from '../dtos/admin-customer.dto';
import { TimeOffCancelRequestDto } from '../dtos/time-off-cancel-request.dto';
import { TimeOffRequestDto } from '../dtos/time-off-request.dto';

export const ADMIN_BOOKINGS_URL: string = `${environment.apiBaseUrl}/admin/bookings`;
export const ADMIN_CUSTOMERS_URL: string = `${environment.apiBaseUrl}/admin/customers`;
export const ADMIN_TIME_OFF_URL: string = `${environment.apiBaseUrl}/admin/time-off`;

/** Every call goes with the admin token (the session interceptor picks it for `/api/admin/*`). */
@Injectable({ providedIn: 'root' })
export class AdminBookingsService {
  private readonly http: HttpClient = inject(HttpClient);

  list({ firstDay, lastDay }: DayRange): Observable<AdminBookingDto[]> {
    return this.http.get<AdminBookingDto[]>(ADMIN_BOOKINGS_URL, { params: { from: firstDay, to: lastDay } });
  }

  create(request: AdminBookingRequestDto): Observable<AdminBookingDto> {
    return this.http.post<AdminBookingDto>(ADMIN_BOOKINGS_URL, request);
  }

  move(id: string, startAt: string): Observable<AdminBookingDto> {
    return this.http.post<AdminBookingDto>(`${ADMIN_BOOKINGS_URL}/${encodeURIComponent(id)}/move`, { startAt });
  }

  cancel(id: string): Observable<null> {
    return this.http.post<null>(`${ADMIN_BOOKINGS_URL}/${encodeURIComponent(id)}/cancel`, null);
  }

  textConfirmation(id: string): Observable<null> {
    return this.http.post<null>(`${ADMIN_BOOKINGS_URL}/${encodeURIComponent(id)}/text`, null);
  }

  block(request: TimeOffRequestDto): Observable<AdminBookingDto[]> {
    return this.http.post<AdminBookingDto[]>(ADMIN_TIME_OFF_URL, request);
  }

  unblock(request: TimeOffCancelRequestDto): Observable<null> {
    return this.http.post<null>(`${ADMIN_TIME_OFF_URL}/cancel`, request);
  }

  /** Never kept: the query and the answer live only in the search box that asked. */
  searchCustomers(query: string): Observable<AdminCustomerDto[]> {
    return this.http.get<AdminCustomerDto[]>(ADMIN_CUSTOMERS_URL, { params: { query } });
  }
}
