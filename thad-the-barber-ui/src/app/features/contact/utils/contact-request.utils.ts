import { ContactRequest } from '../dtos/contact-request.dto';
import { ContactFormValue } from '../models/contact-form-value.model';
import { toE164 } from '../../../shared/utils/phone.utils';

/** The form's message and phone as the API takes them: the message trimmed, the phone as E.164. */
export function toContactRequest(value: ContactFormValue): ContactRequest {
  return {
    phone: toE164(value.phone),
    message: value.message.trim(),
  };
}
