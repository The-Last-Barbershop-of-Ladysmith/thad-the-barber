import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, from, switchMap } from 'rxjs';
import { environment } from '../../../../environments/environment';
import { shrinkPhoto } from '../../../shared/utils/photo-shrink.utils';
import { ContactReceipt } from '../dtos/contact-receipt.dto';
import { ContactRequest } from '../dtos/contact-request.dto';

export const CONTACT_URL: string = `${environment.apiBaseUrl}/contact`;

@Injectable({ providedIn: 'root' })
export class ContactService {
  private readonly http: HttpClient = inject(HttpClient);

  /**
   * Sends the message as a form, so photos can go with it. Each photo is shrunk first, as the admin pages do: a
   * phone's original is far over what the API takes.
   */
  sendMessage(request: ContactRequest, photos: readonly File[]): Observable<ContactReceipt> {
    return from(Promise.all(photos.map((photo: File): Promise<File> => shrinkPhoto(photo)))).pipe(
      switchMap((shrunk: File[]): Observable<ContactReceipt> => {
        const form: FormData = new FormData();
        form.append('phone', request.phone);
        form.append('message', request.message);
        shrunk.forEach((photo: File): void => {
          form.append('images', photo);
        });
        return this.http.post<ContactReceipt>(CONTACT_URL, form);
      }),
    );
  }
}
