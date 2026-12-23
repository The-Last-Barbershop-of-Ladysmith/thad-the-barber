import { Signal, effect } from '@angular/core';

/**
 * The browser asks before closing or reloading the tab, only while `isAsking` is true: an always-on listener keeps the
 * page out of the back/forward cache. Call it in an injection context.
 */
export function askBeforeUnloadWhile(isAsking: Signal<boolean>): void {
  if (typeof window === 'undefined') {
    return;
  }
  const onBeforeUnload: (event: BeforeUnloadEvent) => void = (event: BeforeUnloadEvent): void => {
    event.preventDefault();
  };
  effect((onCleanup: (cleanup: () => void) => void): void => {
    if (!isAsking()) {
      return;
    }
    window.addEventListener('beforeunload', onBeforeUnload);
    onCleanup((): void => {
      window.removeEventListener('beforeunload', onBeforeUnload);
    });
  });
}
