import { Page, expect } from '@playwright/test';
import { servedEnvironment } from './served-environment';

const CONTACT_URL: string = `${servedEnvironment.apiBaseUrl}/contact`;

export function isContactRequest(url: URL): boolean {
  return `${url.origin}${url.pathname}` === CONTACT_URL;
}

/** Fills the masked phone field. Its mask redraws on a timer after focus, which can wipe a value filled too soon. */
export async function fillPhone(page: Page): Promise<void> {
  await expect(async (): Promise<void> => {
    await page.locator('#contact-phone').fill('5555550123');
    await expect(page.locator('#contact-phone')).toHaveValue('(555) 555-0123', { timeout: 1_000 });
  }).toPass();
}
