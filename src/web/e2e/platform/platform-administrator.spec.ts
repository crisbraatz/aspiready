import { expect, test } from '../fixtures';
import { expectNoAccessibilityViolations } from '../support/accessibility';
import { createInstallerAccount } from '../support/account-flow';
import { inviteAndAcceptNewMember, openMembers, peter } from '../support/member-flow';
import { installerOrganizationName } from '../support/organization-flow';
import {
  accountIdFrom,
  captureGrantRequest,
  chooseStatusFilter,
  gotoAccounts,
  grantAdministrator,
  openAccountDetail,
  replayGrantRequest,
  revokeAdministrator,
} from '../support/platform-flow';
import {
  chooseFromAccountMenu,
  expectPlatformAdministrationItem,
  shellOf,
  sidebarLink,
} from '../support/shell-flow';

test.describe('platform administrator role', () => {
  test.skip(
    ({ isMobile, colorScheme }) => isMobile || colorScheme !== 'light',
    'The platform administrator flow is checked once per locale.',
  );

  test.beforeEach(({ freshInstallation }) => {
    expect(freshInstallation).toBeUndefined();
  });

  test('grants and removes the role with a passkey, and a grant cannot be replayed', async ({
    page,
    context,
    mailbox,
    virtualAuthenticator,
    appLocale,
    copy,
    account,
    organization,
    members,
    platform,
  }) => {
    const screens = { appLocale, copy, account, members, organization, platform };

    await createInstallerAccount({ page, context, mailbox, virtualAuthenticator, ...screens });
    await openMembers(page, screens);
    const device = await inviteAndAcceptNewMember({
      administrator: page,
      mailbox,
      virtualAuthenticator,
      screens,
      organizationName: installerOrganizationName,
      newcomer: peter,
    });
    const person = device.page;

    await expectPlatformAdministrationItem(person, appLocale, false);

    await gotoAccounts(page, screens);
    await openAccountDetail(page, peter.name);
    const accountId = accountIdFrom(page);
    const sentGrant = captureGrantRequest(page);

    await grantAdministrator(page, platform, peter.name);
    await expect(page.getByText(platform.administratorChip, { exact: true })).toBeVisible();
    await expect(
      page.getByRole('button', { name: platform.administratorRemove, exact: true }),
    ).toBeVisible();
    await expectNoAccessibilityViolations(page);

    const granted = await mailbox.messageTo(peter.email, platform.grantedSubject);

    expect(granted.text).toContain(peter.name);
    expect(granted.text).not.toMatch(/token=|\/invitation/u);

    await person.reload();
    await expectPlatformAdministrationItem(person, appLocale, true);
    await chooseFromAccountMenu(person, appLocale, shellOf(appLocale).platformAdministration);
    await sidebarLink(person, appLocale, shellOf(appLocale).platformAccounts).click();
    await expect(
      person.getByRole('heading', { name: platform.accountsTitle, level: 1 }),
    ).toBeVisible();

    await page.reload();
    await revokeAdministrator(page, platform, peter.name);
    await expect(page.getByText(platform.administratorChip, { exact: true })).toHaveCount(0);
    await expect(
      page.getByRole('button', { name: platform.administratorMake, exact: true }),
    ).toBeVisible();
    expect((await mailbox.messageTo(peter.email, platform.revokedSubject)).text).toContain(
      peter.name,
    );

    const replay = await replayGrantRequest(page, sentGrant());

    expect(replay).toEqual({ status: 403, code: 'grant.invalid' });
    expect(accountIdFrom(page)).toBe(accountId);

    await chooseStatusFilter(person, platform.filterActive);
    await expect(person.getByRole('heading', { name: platform.forbiddenTitle })).toBeVisible();
    await expectNoAccessibilityViolations(person);

    await person.goto(`/${appLocale}/account/security`);
    await expectPlatformAdministrationItem(person, appLocale, false);
  });
});
