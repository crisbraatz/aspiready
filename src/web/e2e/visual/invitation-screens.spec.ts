import { mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

import { type Page } from '@playwright/test';

import { expect, test } from '../fixtures';
import { expectNoAccessibilityViolations } from '../support/accessibility';
import { createPasskey, openInvitation, submitName } from '../support/invitation-flow';

const sizes = [
  { name: '390', width: 390, height: 844 },
  { name: '768', width: 768, height: 1024 },
  { name: '1024', width: 1024, height: 768 },
  { name: '1440', width: 1440, height: 900 },
] as const;

const screensFolder = resolve(process.cwd(), '../../.tailor/session/screens/e2e');

const primaryActionClass = 'mdc-button--unelevated';
const maximumTabStops = 12;

async function capture(page: Page, file: string): Promise<void> {
  await page.mouse.move(0, 0);
  await page.screenshot({
    path: resolve(screensFolder, file),
    fullPage: true,
    animations: 'disabled',
    caret: 'hide',
  });
}

async function captureAllSizes(page: Page, prefix: string, state: string): Promise<void> {
  for (const size of sizes) {
    await page.setViewportSize({ width: size.width, height: size.height });
    await expectNoAccessibilityViolations(page);
    await capture(page, `${prefix}-${state}-${size.name}.png`);
  }

  await captureKeyboardFocus(page, prefix, state);
}

async function captureKeyboardFocus(page: Page, prefix: string, state: string): Promise<void> {
  for (let stop = 0; stop < maximumTabStops; stop += 1) {
    await page.keyboard.press('Tab');
    const onPrimaryAction = await page.evaluate(
      (className) => document.activeElement?.classList.contains(className) ?? false,
      primaryActionClass,
    );

    if (onPrimaryAction) {
      break;
    }
  }

  await capture(page, `${prefix}-${state}-focus.png`);
}

test('@visual invitation screens in every state', async ({
  page,
  mailbox,
  virtualAuthenticator,
  freshInstallation,
  appLocale,
  copy,
}) => {
  expect(freshInstallation).toBeUndefined();
  test.skip(!test.info().project.name.endsWith('-desktop'), 'The sweep sets its own viewports.');
  mkdirSync(screensFolder, { recursive: true });
  const prefix = test.info().project.name.replace(/-desktop$/u, '');

  await page.goto(`/${appLocale}/invitation`);
  await expect(page.getByRole('heading', { name: copy.invalidTitle })).toBeVisible();
  await captureAllSizes(page, prefix, 'invalid');

  await page.goto('about:blank');
  await virtualAuthenticator.cancel();
  await openInvitation(page, await mailbox.latestInvitationLink(), appLocale, copy);
  await captureAllSizes(page, prefix, 'name');

  await submitName(page, copy, 'x'.repeat(101));
  await expect(page.getByText(copy.nameTooLong)).toBeVisible();
  await captureAllSizes(page, prefix, 'name-error');

  await submitName(page, copy, 'Ana Installer');
  await expect(page.getByRole('heading', { name: copy.passkeyTitle })).toBeVisible();
  await captureAllSizes(page, prefix, 'passkey');

  await createPasskey(page, copy);
  await expect(page.getByRole('alert')).toHaveText(copy.passkeyCancelled);
  await captureAllSizes(page, prefix, 'passkey-cancelled');

  await page.context().credentials.install();
  await createPasskey(page, copy);
  await expect(page.getByRole('heading', { name: copy.recoveryKeyTitle })).toBeVisible();
  await captureAllSizes(page, prefix, 'recovery-key');

  await page.getByRole('checkbox', { name: copy.recoveryKeySaved }).check();
  await page.getByRole('button', { name: copy.recoveryKeyContinue }).click();
  await expect(page.getByRole('heading', { name: copy.doneTitle })).toBeVisible();
  await captureAllSizes(page, prefix, 'done');

  await page.goto(`/${appLocale}/invitation/recovery-key`);
  await expect(page.getByText(copy.recoveryKeyUnavailable)).toBeVisible();
  await captureAllSizes(page, prefix, 'recovery-key-unavailable');
});
