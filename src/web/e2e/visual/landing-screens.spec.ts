import { expect, test } from '../fixtures';
import { landingStrings } from '../support/landing-strings';
import {
  captureAllSizes,
  captureAtSize,
  captureForApproval,
  prepareScreensFolder,
} from '../support/screens';
import { shellStrings } from '../support/shell-strings';
import { strings } from '../support/strings';

test('@visual landing screens in every state', async ({ page, appLocale, account }) => {
  test.skip(!test.info().project.name.endsWith('-desktop'), 'The sweep sets its own viewports.');
  test.setTimeout(600_000);
  prepareScreensFolder();
  const prefix = `landing-${test.info().project.name.replace(/-desktop$/u, '')}`;
  const copy = landingStrings[appLocale];
  const shell = shellStrings[appLocale];
  const menuButton = page.getByRole('button', { name: copy.openMenu });
  const sheet = page.getByRole('dialog');

  await page.setViewportSize({ width: 1440, height: 900 });
  await page.goto(`/${appLocale}/`);
  await expect(page.getByRole('heading', { level: 1, name: copy.headline })).toBeVisible();
  await expect(page.locator('app-ready-peak')).toBeVisible();
  await page.evaluate(async () => {
    await Promise.allSettled(document.getAnimations().map((animation) => animation.finished));
  });
  await captureForApproval(page, '01-landing');
  await captureAllSizes(page, prefix, 'landing');

  await captureAtSize(
    page,
    prefix,
    'landing-short',
    { width: 1440, height: 700 },
    { focus: false },
  );

  await page.setViewportSize({ width: 1440, height: 900 });
  await page
    .getByRole('banner')
    .getByRole('button', { name: shell.languageButton(strings[appLocale].languageName) })
    .click();
  await expect(page.getByRole('menu')).toBeVisible();
  await captureAllSizes(page, prefix, 'landing-language-menu', { dialog: true, focus: false });
  await page.keyboard.press('Escape');

  await page.setViewportSize({ width: 390, height: 844 });
  await menuButton.click();
  await expect(sheet).toBeVisible();
  await page.evaluate(async () => {
    await Promise.allSettled(document.getAnimations().map((animation) => animation.finished));
  });
  await captureAllSizes(page, prefix, 'landing-menu-sheet', { dialog: true, focus: false });
  await page.keyboard.press('Escape');
  await expect(sheet).toHaveCount(0);

  await page.setViewportSize({ width: 1440, height: 900 });
  await page.getByRole('main').getByRole('link', { name: copy.signIn, exact: true }).click();
  await expect(page.getByRole('heading', { name: account.signInTitle })).toBeVisible();
  await captureForApproval(page, '02-sign-in');
  await captureAllSizes(page, prefix, 'sign-in-from-landing');
});
