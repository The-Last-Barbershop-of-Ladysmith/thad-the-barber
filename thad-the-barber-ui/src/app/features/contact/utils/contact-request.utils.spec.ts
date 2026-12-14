import { ContactRequest } from '../dtos/contact-request.dto';
import { toContactRequest } from './contact-request.utils';

describe(
  'toContactRequest',
  (): void => {
    it(
      'sends the phone as E.164 and the message trimmed',
      (): void => {
        const request: ContactRequest = toContactRequest({
          message: '  Made-up message  ',
          phone: '(555) 555-0123',
        });

        expect(request).toEqual({
          phone: '+15555550123',
          message: 'Made-up message',
        });
      },
    );
  },
);
