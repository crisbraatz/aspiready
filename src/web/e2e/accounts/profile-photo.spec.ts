import { type Page } from '@playwright/test';

import { expect, test } from '../fixtures';
import { createInstallerAccount, installerName } from '../support/account-flow';
import { jpegImage, solidPng, type UploadFile } from '../support/images';
import { inviteAndAcceptNewMember, memberRow, openMembers, peter } from '../support/member-flow';
import {
  acceptAsNewPerson,
  chooseLogoFile,
  createOrganization,
  fetchStatus,
  installerOrganizationName,
  openPlatformOrganizations,
  readServedLogo,
} from '../support/organization-flow';
import { profileStrings } from '../support/profile-strings';

async function loadedPhotoUrl(page: Page): Promise<string> {
  return page.locator('app-photo-picker img').evaluateAll((images: HTMLImageElement[]) => {
    const image = images.at(0);

    return image?.complete === true && image.naturalWidth > 0
      ? (image.getAttribute('src') ?? '')
      : '';
  });
}

test.describe('profile photo', () => {
  test.skip(
    ({ isMobile, colorScheme }) => isMobile || colorScheme !== 'light',
    'The profile photo flow is checked once per locale.',
  );

  test.beforeEach(({ freshInstallation }) => {
    expect(freshInstallation).toBeUndefined();
  });

  test('uploads, replaces and removes the photo; colleagues see it and outsiders get 404', async ({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    appLocale,
    copy,
    account,
    organization,
    members,
  }) => {
    test.setTimeout(300_000);
    const profile = profileStrings[appLocale];
    const screens = { appLocale, copy, account, members, organization };
    const shown = { previous: '' };

    const choose = async (file: UploadFile): Promise<string> => {
      await chooseLogoFile(page, file);
      await expect(page.getByText(profile.photoSaved)).toBeVisible({ timeout: 60_000 });
      await expect
        .poll(
          async () => {
            const url = await loadedPhotoUrl(page);

            return url.startsWith('/api/accounts/') && url !== shown.previous;
          },
          { timeout: 30_000 },
        )
        .toBe(true);
      shown.previous = await loadedPhotoUrl(page);

      return shown.previous;
    };

    await createInstallerAccount({ page, context, mailbox, virtualAuthenticator, ...screens });
    await page.goto(`/${appLocale}/account/profile`);
    await expect(page.getByRole('heading', { name: profile.identityTitle })).toBeVisible();
    await expect(page.locator('app-photo-picker img')).toHaveCount(0);
    await expect(page.getByRole('button', { name: profile.photoChoose })).toBeVisible();

    const pngUrl = await choose(solidPng(120, 120));
    const png = await readServedLogo(page, pngUrl);

    expect(pngUrl).toContain('/api/accounts/');
    expect(png.status).toBe(200);
    expect(png.contentType).toBe('image/png');
    expect(png.headers['x-content-type-options']).toContain('nosniff');
    expect(png.headers['content-security-policy']).toBe("default-src 'none'; sandbox");
    expect(png.headers['cache-control']).toContain('immutable');
    await expect(page.getByRole('button', { name: profile.photoChange })).toBeVisible();

    const jpegUrl = await choose(await jpegImage(page));
    const jpeg = await readServedLogo(page, jpegUrl);

    expect(jpeg.contentType).toBe('image/jpeg');
    await expect.poll(() => fetchStatus(page, pngUrl), { timeout: 30_000 }).toBe(404);

    await openMembers(page, screens);
    const colleague = await inviteAndAcceptNewMember({
      administrator: page,
      mailbox,
      virtualAuthenticator,
      screens,
      organizationName: installerOrganizationName,
      newcomer: peter,
    });

    await colleague.page.reload();
    await expect(memberRow(colleague.page, installerName).locator('img')).toHaveAttribute(
      'src',
      jpegUrl,
    );
    await expect.poll(() => fetchStatus(colleague.page, jpegUrl), { timeout: 30_000 }).toBe(200);

    await openPlatformOrganizations(page, appLocale, organization);
    await createOrganization(page, organization, 'Initech', 'owner@initech.example.test');
    const invitation = await mailbox.invitationTo('owner@initech.example.test');
    const outsider = await virtualAuthenticator.openNewPersonDevice();

    await acceptAsNewPerson({
      page: outsider.page,
      link: invitation.link,
      appLocale,
      copy,
      organization,
      organizationName: 'Initech',
      personName: 'Olivia Outsider',
    });
    await expect.poll(() => fetchStatus(outsider.page, jpegUrl), { timeout: 30_000 }).toBe(404);

    await page.goto(`/${appLocale}/account/profile`);
    await page.getByRole('button', { name: profile.photoRemove }).click();
    await expect(page.getByText(profile.photoRemoved)).toBeVisible();
    await expect(page.locator('app-photo-picker img')).toHaveCount(0);
    await expect.poll(() => fetchStatus(page, jpegUrl), { timeout: 30_000 }).toBe(404);

    await page.reload();
    await expect(page.getByRole('button', { name: profile.photoChoose })).toBeVisible();
    await expect(page.getByLabel(profile.nameLabel)).toHaveValue(installerName);
  });
});
