import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../../../environments/environment';
import { AdminCalendarDto } from '../dtos/admin-calendar.dto';
import { CalendarShareRequestDto } from '../dtos/calendar-share-request.dto';

export const ADMIN_CALENDAR_URL: string = `${environment.apiBaseUrl}/admin/calendar`;

@Injectable({ providedIn: 'root' })
export class AdminCalendarService {
  private readonly http: HttpClient = inject(HttpClient);

  get(): Observable<AdminCalendarDto> {
    return this.http.get<AdminCalendarDto>(ADMIN_CALENDAR_URL);
  }

  share(request: CalendarShareRequestDto): Observable<null> {
    return this.http.post<null>(`${ADMIN_CALENDAR_URL}/share`, request);
  }
}
