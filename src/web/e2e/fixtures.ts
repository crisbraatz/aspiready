import { expect, mergeTests, test as base } from '@playwright/test';

import { expectNoAccessibilityViolations } from './support/accessibility';
import { test as installationTest } from './support/installation';
import { test as mailboxTest } from './support/mailbox';
import {
  type AccountStrings,
  type AppLocale,
  type InvitationStrings,
  type LocaleOptions,
  accountStrings,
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
  LocaleOptions & { copy: InvitationStrings; account: AccountStrings }
>({
  appLocale: ['en' satisfies AppLocale, { option: true }],
  copy: async ({ appLocale }, use) => {
    await use(strings[appLocale]);
  },
  account: async ({ appLocale }, use) => {
    await use(accountStrings[appLocale]);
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
