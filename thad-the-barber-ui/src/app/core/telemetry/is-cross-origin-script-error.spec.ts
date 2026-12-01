import { isCrossOriginScriptError } from './is-cross-origin-script-error';

describe(
  'isCrossOriginScriptError',
  (): void => {
    it(
      'is true for the Error Angular makes from a window error event that has no error and only the hidden message',
      (): void => {
        const event: ErrorEvent = new ErrorEvent('error', { message: 'Script error.' });

        expect(isCrossOriginScriptError(new Error('Script error.', { cause: event }))).toBe(true);
      },
    );

    it(
      'is false for an error of the same message that did not come from a window event',
      (): void => {
        expect(isCrossOriginScriptError(new Error('Script error.'))).toBe(false);
      },
    );

    it(
      'is false for a window event whose message is readable',
      (): void => {
        const event: ErrorEvent = new ErrorEvent('error', { message: 'x is not a function' });

        expect(isCrossOriginScriptError(new Error('x is not a function', { cause: event }))).toBe(false);
      },
    );

    it(
      'is false for anything that is not an Error',
      (): void => {
        expect(isCrossOriginScriptError('Script error.')).toBe(false);
        expect(isCrossOriginScriptError(null)).toBe(false);
      },
    );
  },
);
