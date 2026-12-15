import { ContactPrefill } from '../../../shared/models/contact-prefill.model';

/** The navigation state as a prefill, or null when it isn't one (the page was opened directly). */
export function toContactPrefill(state: unknown): ContactPrefill | null {
  if (typeof state !== 'object' || state === null || !('page' in state) || typeof state.page !== 'string') {
    return null;
  }
  return { page: state.page };
}

/** The start of the message for a problem on `page`, which the visitor finishes. */
export function toPrefilledMessage(prefill: ContactPrefill): string {
  return `I ran into a problem on ${prefill.page}: `;
}
