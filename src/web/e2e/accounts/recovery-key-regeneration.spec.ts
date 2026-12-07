import { type Page } from '@playwright/test';

import { expect, test } from '../fixtures';
import { expectNoAccessibilityViolations } from '../support/accessibility';
import {
  createAccountWithTotp,
  createInstallerAccount,
  openSecurity,
} from '../support/account-flow';
import { type RecoveryScreens } from '../support/recovery-flow';

function recoveryKeySection(page: Page, screens: RecoveryScreens): ReturnType<Page['getByRole']> {
  return page.getByRole('region', { name: screens.recovery.keySection });
}

async function readDialogKey(page: Page): Promise<string> {
  const groups = page.getByRole('dialog').locator('app-recovery-key-display [role="group"] span');

  await expect(groups).toHaveCount(8);

  return (await groups.allInnerTexts()).join('');
}

async function generate(page: Page, screens: RecoveryScreens): Promise<string> {
  const { recovery } = screens;
  const dialog = page.getByRole('dialog');

  await recoveryKeySection(page, screens).getByRole('button', { name: recovery.generate }).click();
  await expect(dialog.getByRole('heading', { name: recovery.regenerateTitle })).toBeVisible();
  await dialog.getByRole('button', { name: recovery.regenerateUse }).click();

  return readDialogKey(page);
}

test.describe('recovery key regeneration', () => {
  test.beforeEach(({ freshInstallation }) => {
    expect(freshInstallation).toBeUndefined();
  });

  test('shows the reminder after closing early and clears it once the key is saved', async ({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    appLocale,
    copy,
    account,
    recovery,
  }) => {
    const screens = { appLocale, copy, account, recovery };
    const dialog = page.getByRole('dialog');
    const section = recoveryKeySection(page, screens);
    const oldKey = await createInstallerAccount({
      page,
      context,
      mailbox,
      virtualAuthenticator,
      ...screens,
    });

    await openSecurity(page, screens);
    await expect(section.getByText(recovery.keyChipSaved, { exact: true })).toBeVisible();
    await expect(section.getByText(recovery.keyReminder)).toHaveCount(0);
    await expect(section.locator('time')).toHaveAttribute('datetime', /^\d{4}-\d{2}-\d{2}T/u);
    expect(await section.locator('time').innerText()).not.toMatch(/\d:\d{2}:\d{2}/u);
    await expectNoAccessibilityViolations(page);

    const firstKey = await generate(page, screens);

    expect(firstKey).toMatch(/^[0-9A-Z]{32}$/u);
    expect(firstKey).not.toBe(oldKey);
    await expect(dialog.getByRole('heading', { name: recovery.regenerateKeyTitle })).toBeVisible();
    await expect(dialog.getByRole('button', { name: recovery.regenerateDone })).toBeDisabled();
    await expectNoAccessibilityViolations(page);

    await page.keyboard.press('Escape');
    await expect(dialog).toBeVisible();

    await dialog.getByRole('button', { name: recovery.regenerateClose }).click();
    await expect(dialog).toHaveCount(0);
    await expect(section.getByText(recovery.keyChipNotConfirmed, { exact: true })).toBeVisible();
    await expect(section.getByText(recovery.keyReminder)).toBeVisible();
    await expect(section.getByRole('button', { name: recovery.generate })).toBeFocused();
    await expectNoAccessibilityViolations(page);

    const secondKey = await generate(page, screens);

    expect(secondKey).not.toBe(firstKey);
    await dialog.getByRole('button', { name: copy.recoveryKeyCopy }).click();
    await expect(dialog.getByText(copy.recoveryKeyCopied, { exact: true })).toBeVisible();
    await dialog.getByRole('checkbox', { name: recovery.keySaved }).check();
    await dialog.getByRole('button', { name: recovery.regenerateDone }).click();
    await expect(dialog).toHaveCount(0);

    await expect(section.getByText(recovery.keyChipSaved, { exact: true })).toBeVisible();
    await expect(section.getByText(recovery.keyReminder)).toHaveCount(0);
    await expect(section.getByRole('button', { name: recovery.generate })).toBeFocused();
    await expectNoAccessibilityViolations(page);

    const message = await mailbox.messageWithSubject(recovery.replacedSubject);
    expect(message.text).toContain(`/${appLocale}/account/security`);
    for (const key of [oldKey, firstKey, secondKey]) {
      expect(message.text).not.toContain(key);
      expect(message.html).not.toContain(key);
    }
  });

  test.describe('once per locale', () => {
    test.skip(
      ({ isMobile, colorScheme }) => isMobile || colorScheme !== 'light',
      'These flows are checked once per locale.',
    );

    test('asks for the authenticator code when two-step verification is on', async ({
      page,
      context,
      mailbox,
      virtualAuthenticator,
      appLocale,
      copy,
      account,
      recovery,
    }) => {
      const screens = { appLocale, copy, account, recovery };
      const dialog = page.getByRole('dialog');
      const totp = await createAccountWithTotp({
        page,
        context,
        mailbox,
        virtualAuthenticator,
        ...screens,
      });

      await recoveryKeySection(page, screens)
        .getByRole('button', { name: recovery.generate })
        .click();
      await expect(dialog.getByRole('heading', { name: recovery.regenerateTitle })).toBeVisible();
      await dialog.getByRole('button', { name: recovery.regenerateUse }).click();
      await expect(dialog.getByRole('heading', { name: account.codeTitle })).toBeVisible();
      await expectNoAccessibilityViolations(page);

      await dialog.getByLabel(account.codeLabel).fill(totp.wrongCode());
      await dialog.getByRole('button', { name: recovery.generate }).click();
      await expect(dialog.getByText(account.codeInvalid)).toBeVisible();

      await dialog.getByLabel(account.codeLabel).fill(totp.nextCode());
      await dialog.getByRole('button', { name: recovery.generate }).click();
      await expect(
        dialog.getByRole('heading', { name: recovery.regenerateKeyTitle }),
      ).toBeVisible();
      expect(await readDialogKey(page)).toMatch(/^[0-9A-Z]{32}$/u);

      await dialog.getByRole('checkbox', { name: recovery.keySaved }).check();
      await dialog.getByRole('button', { name: recovery.regenerateDone }).click();
      await expect(dialog).toHaveCount(0);
    });

    test('keeps the dialog on the first step when the passkey is refused', async ({
      page,
      context,
      mailbox,
      virtualAuthenticator,
      appLocale,
      copy,
      account,
      recovery,
    }) => {
      const screens = { appLocale, copy, account, recovery };
      const dialog = page.getByRole('dialog');

      await createInstallerAccount({ page, context, mailbox, virtualAuthenticator, ...screens });
      await openSecurity(page, screens);
      await recoveryKeySection(page, screens)
        .getByRole('button', { name: recovery.generate })
        .click();
      await expect(dialog.getByRole('heading', { name: recovery.regenerateTitle })).toBeVisible();

      const restore = await virtualAuthenticator.refuseAssertions();
      await dialog.getByRole('button', { name: recovery.regenerateUse }).click();
      await expect(dialog.getByRole('alert')).toHaveText(account.dialogCancelled);
      await restore();

      await dialog.getByRole('button', { name: account.dialogCancel }).click();
      await expect(dialog).toHaveCount(0);
      await expect(
        recoveryKeySection(page, screens).getByText(recovery.keyChipSaved, { exact: true }),
      ).toBeVisible();
    });
  });
});
