import { type Page } from '@playwright/test';

import { expect, test } from '../fixtures';
import {
  createAccountWithTotp,
  createInstallerAccount,
  openSecurity,
} from '../support/account-flow';

type Motion = 'no-preference' | 'reduce';

const observedMilliseconds = 900;

function countAnimationsWhileOpening(page: Page): Promise<number> {
  return page.evaluate(
    (duration) =>
      new Promise<number>((resolve) => {
        const started = performance.now();
        let most = 0;

        const sample = (): void => {
          const dialogAnimations = document
            .getAnimations()
            .filter(
              (animation) =>
                animation.effect?.getComputedTiming().iterations !== Infinity &&
                (animation.effect as KeyframeEffect | null)?.target?.closest(
                  '.cdk-overlay-container',
                ) != null,
            );

          most = Math.max(most, dialogAnimations.length);

          if (performance.now() - started < duration) {
            requestAnimationFrame(sample);
          } else {
            resolve(most);
          }
        };

        sample();
      }),
    observedMilliseconds,
  );
}

async function animationsWhenOpening(page: Page, motion: Motion, open: () => Promise<void>) {
  await page.emulateMedia({ reducedMotion: motion });
  await page.reload();
  const counting = countAnimationsWhileOpening(page);

  await open();

  return counting;
}

test.describe('dialog motion', () => {
  test.skip(
    ({ isMobile, colorScheme, appLocale }) =>
      isMobile || colorScheme !== 'light' || appLocale !== 'en',
    'The motion preference is checked once.',
  );

  test.beforeEach(({ freshInstallation }) => {
    expect(freshInstallation).toBeUndefined();
  });

  test('the turn on dialog animates by default and stays still for reduced motion', async ({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    appLocale,
    copy,
    account,
  }) => {
    const screens = { appLocale, copy, account };
    const dialog = page.getByRole('dialog');
    const open = async (): Promise<void> => {
      await page.getByRole('button', { name: account.turnOn }).click();
      await expect(dialog.getByRole('heading', { name: account.enableConfirmTitle })).toBeVisible();
    };
    const close = async (): Promise<void> => {
      await dialog.getByRole('button', { name: account.dialogCancel }).click();
      await expect(dialog).toHaveCount(0);
    };

    await createInstallerAccount({ page, context, mailbox, virtualAuthenticator, ...screens });
    await openSecurity(page, screens);

    expect(await animationsWhenOpening(page, 'no-preference', open)).toBeGreaterThan(0);
    await close();
    expect(await animationsWhenOpening(page, 'reduce', open)).toBe(0);
  });

  test('the turn off dialog animates by default and stays still for reduced motion', async ({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    appLocale,
    copy,
    account,
  }) => {
    const screens = { appLocale, copy, account };
    const dialog = page.getByRole('dialog');
    const open = async (): Promise<void> => {
      await page.getByRole('button', { name: account.turnOff }).click();
      await expect(
        dialog.getByRole('heading', { name: account.disableConfirmTitle }),
      ).toBeVisible();
    };

    await createAccountWithTotp({ page, context, mailbox, virtualAuthenticator, ...screens });

    expect(await animationsWhenOpening(page, 'no-preference', open)).toBeGreaterThan(0);
    await dialog.getByRole('button', { name: account.dialogCancel }).click();
    await expect(dialog).toHaveCount(0);
    expect(await animationsWhenOpening(page, 'reduce', open)).toBe(0);
  });
});
