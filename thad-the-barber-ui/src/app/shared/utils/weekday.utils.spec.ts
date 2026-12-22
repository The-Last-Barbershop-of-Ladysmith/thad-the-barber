import { toWeekday } from './weekday.utils';

describe(
  'weekday utils',
  (): void => {
    it(
      'wraps any day number into 0–6',
      (): void => {
        expect(toWeekday(8)).toBe(1);
        expect(toWeekday(-1)).toBe(6);
      },
    );
  },
);
