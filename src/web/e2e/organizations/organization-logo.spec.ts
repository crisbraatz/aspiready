import { expect, test } from '../fixtures';
import { expectNoAccessibilityViolations } from '../support/accessibility';
import { acceptInstallerInvitation, createInstallerAccount } from '../support/account-flow';
import {
  gifImage,
  heicImage,
  jpegImage,
  noisePng,
  solidPng,
  svgImage,
  type UploadFile,
} from '../support/images';
import {
  chooseLogoFile,
  fetchStatus,
  readServedLogo,
  setStorageRunning,
  shownLogoUrl,
} from '../support/organization-flow';

const maximumBytes = 1_048_576;
const maximumSide = 4096;

test.describe('organization logo', () => {
  test.skip(
    ({ isMobile, colorScheme }) => isMobile || colorScheme !== 'light',
    'The logo flow is checked once per locale.',
  );

  test.beforeEach(({ freshInstallation }) => {
    expect(freshInstallation).toBeUndefined();
  });

  test('explains an undecodable file and a storage outage while configuring', async ({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    appLocale,
    copy,
    account,
    organization,
  }) => {
    test.setTimeout(240_000);

    await acceptInstallerInvitation({
      page,
      context,
      mailbox,
      virtualAuthenticator,
      appLocale,
      copy,
      account,
    });
    await page.getByLabel(organization.configureNameLabel, { exact: true }).fill('Umbrella');

    await chooseLogoFile(page, heicImage());
    await expect(page.getByRole('alert').getByText(organization.logoUndecodable)).toBeVisible();
    await expectNoAccessibilityViolations(page);

    await chooseLogoFile(page, solidPng(200, 100));
    await expect(page.getByRole('button', { name: organization.logoChange })).toBeVisible();
    await expect(page.getByRole('alert')).toHaveCount(0);

    await setStorageRunning(false);

    try {
      await page.getByRole('button', { name: organization.configureSubmit }).click();
      await expect(
        page.getByRole('alert').getByText(organization.storageUnavailable),
      ).toBeVisible();
      await expectNoAccessibilityViolations(page);
      await page.getByRole('button', { name: organization.configureSkipLogo }).click();
      await expect(
        page.getByRole('tab', { name: account.securityTitle, selected: true }),
      ).toBeVisible();
      await expect(page.getByText(organization.organizationConfigured)).toBeVisible();
    } finally {
      await setStorageRunning(true);
    }

    await page.getByRole('link', { name: organization.securityOrganizationsLink }).click();
    await expect(page.getByRole('heading', { name: organization.settingsTitle })).toBeVisible();
    await expect(page.locator('app-organization-logo img')).toHaveCount(0);
  });

  test.describe('conversions and delivery', () => {
    test.skip(
      ({ appLocale }) => appLocale !== 'en',
      'The image funnel does not depend on the language.',
    );

    test('converts every format, caps the size and serves the logo safely', async ({
      page,
      context,
      mailbox,
      virtualAuthenticator,
      appLocale,
      copy,
      account,
      organization,
    }) => {
      test.setTimeout(240_000);
      const screens = { appLocale, copy, account };

      await createInstallerAccount({ page, context, mailbox, virtualAuthenticator, ...screens });
      await page.getByRole('link', { name: organization.securityOrganizationsLink }).click();
      await expect(page.getByRole('heading', { name: organization.settingsTitle })).toBeVisible();

      const shown = { previous: '' };

      const upload = async (file: UploadFile): Promise<string> => {
        await chooseLogoFile(page, file);
        await expect(page.getByText(organization.settingsLogoSaved)).toBeVisible({
          timeout: 60_000,
        });

        await expect.poll(() => shownLogoUrl(page), { timeout: 30_000 }).not.toBe(shown.previous);
        shown.previous = await shownLogoUrl(page);

        return shown.previous;
      };

      const cases: readonly { readonly file: UploadFile; readonly type: string }[] = [
        { file: solidPng(120, 60), type: 'image/png' },
        { file: await jpegImage(page), type: 'image/jpeg' },
        { file: svgImage(), type: 'image/png' },
        { file: gifImage(), type: 'image/png' },
      ];
      const seen = new Set<string>();

      for (const { file, type } of cases) {
        const url = await upload(file);
        const served = await readServedLogo(page, url);

        expect(served.status).toBe(200);
        expect(served.contentType).toBe(type);
        expect(seen.has(url)).toBe(false);
        seen.add(url);
      }

      const noisy = await readServedLogo(page, await upload(noisePng(2400, 2400)));

      expect(noisy.contentType).toBe('image/png');
      expect(noisy.bytes).toBeLessThanOrEqual(maximumBytes);
      expect(noisy.width).toBeGreaterThan(0);

      const wide = await readServedLogo(page, await upload(solidPng(6000, 60)));

      expect(Math.max(wide.width, wide.height)).toBeLessThanOrEqual(maximumSide);
      expect(wide.width).toBeGreaterThan(wide.height);

      const url = await shownLogoUrl(page);
      const { headers } = await readServedLogo(page, url);

      expect(headers['x-content-type-options']).toContain('nosniff');
      expect(headers['content-disposition']).toContain('inline');
      expect(headers['content-security-policy']).toBe("default-src 'none'; sandbox");
      expect(headers['cache-control']).toContain('immutable');
      expect(headers['cache-control']).toContain('private');

      const stranger = await virtualAuthenticator.openNewPersonDevice();

      await stranger.page.goto(`/${appLocale}/sign-in`);
      expect(await fetchStatus(stranger.page, url)).toBe(401);

      await page.getByRole('button', { name: organization.logoRemove }).click();
      await expect(page.getByText(organization.settingsLogoRemoved)).toBeVisible();
      await expect(page.locator('app-organization-logo img')).toHaveCount(0);
      await expect.poll(() => fetchStatus(page, url), { timeout: 30_000 }).toBe(404);
      await expectNoAccessibilityViolations(page);

      await page.route('**/api/organizations/*/logo*', (route) =>
        route.request().method() === 'GET' ? route.abort() : route.continue(),
      );
      await chooseLogoFile(page, solidPng(80, 80));
      await expect(page.getByText(organization.settingsLogoSaved)).toBeVisible();
      await page.reload();
      await expect(page.getByRole('heading', { name: organization.settingsTitle })).toBeVisible();
      await expect(page.locator('app-organization-logo img')).toHaveCount(0);
      await expect(
        page.locator('app-organization-logo span[aria-hidden="true"]').first(),
      ).toHaveText('AH');
      await expectNoAccessibilityViolations(page);
    });
  });
});
