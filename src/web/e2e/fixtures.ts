import { expect, mergeTests, test as base } from '@playwright/test';

import { expectNoAccessibilityViolations } from './support/accessibility';
import { test as installationTest } from './support/installation';
import { type MemberStrings, memberStrings } from './support/member-strings';
import { test as mailboxTest } from './support/mailbox';
import { type NoteStrings, noteStrings } from './support/note-strings';
import { type OrganizationStrings, organizationStrings } from './support/organization-strings';
import { type PlatformStrings, platformStrings } from './support/platform-strings';
import {
  type AccountStrings,
  type AppLocale,
  type InvitationStrings,
  type LocaleOptions,
  type RecoveryStrings,
  accountStrings,
  recoveryStrings,
  strings,
} from './support/strings';
import { test as virtualAuthenticatorTest } from './support/virtual-authenticator';

const accessibilityTest = base.extend<{ accessibilityScan: undefined }>({
  accessibilityScan: [
    async ({ page }, use) => {
      await use(undefined);
      if (page.url() === 'about:blank') {
        return;
      }
      await expectNoAccessibilityViolations(page);
    },
    { auto: true },
  ],
});

const localeTest = base.extend<
  LocaleOptions & {
    copy: InvitationStrings;
    account: AccountStrings;
    recovery: RecoveryStrings;
    organization: OrganizationStrings;
    members: MemberStrings;
    notes: NoteStrings;
    platform: PlatformStrings;
  }
>({
  appLocale: ['en' satisfies AppLocale, { option: true }],
  copy: async ({ appLocale }, use) => {
    await use(strings[appLocale]);
  },
  account: async ({ appLocale }, use) => {
    await use(accountStrings[appLocale]);
  },
  recovery: async ({ appLocale }, use) => {
    await use(recoveryStrings[appLocale]);
  },
  organization: async ({ appLocale }, use) => {
    await use(organizationStrings[appLocale]);
  },
  members: async ({ appLocale }, use) => {
    await use(memberStrings[appLocale]);
  },
  notes: async ({ appLocale }, use) => {
    await use(noteStrings[appLocale]);
  },
  platform: async ({ appLocale }, use) => {
    await use(platformStrings[appLocale]);
  },
});

export const test = mergeTests(
  accessibilityTest,
  localeTest,
  mailboxTest,
  installationTest,
  virtualAuthenticatorTest,
);

export { expect };
