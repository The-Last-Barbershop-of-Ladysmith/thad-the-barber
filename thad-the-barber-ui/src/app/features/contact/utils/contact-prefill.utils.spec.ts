import { ContactPrefill } from '../../../shared/models/contact-prefill.model';
import { toContactPrefill, toPrefilledMessage } from './contact-prefill.utils';

describe(
  'toContactPrefill',
  (): void => {
    it(
      'reads the page',
      (): void => {
        expect(toContactPrefill({ page: '/book' })).toEqual({ page: '/book' });
      },
    );

    it.each([
      null,
      undefined,
      '/book',
      {},
      { page: 7 },
    ])(
      'is null for state that is not a prefill: %j',
      (state: unknown): void => {
        expect(toContactPrefill(state)).toBeNull();
      },
    );
  },
);

describe(
  'toPrefilledMessage',
  (): void => {
    it(
      'starts a sentence about the page for the visitor to finish',
      (): void => {
        const prefill: ContactPrefill = { page: '/book' };

        expect(toPrefilledMessage(prefill)).toBe('I ran into a problem on /book: ');
      },
    );
  },
);
