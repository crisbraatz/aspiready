import { expect, mergeTests, test as base } from '@playwright/test';

import { expectNoAccessibilityViolations } from './support/accessibility';
import { test as installationTest } from './support/installation';
import { test as mailboxTest } from './support/mailbox';
import {
  type AppLocale,
  type InvitationStrings,
  type LocaleOptions,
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

const localeTest = base.extend<LocaleOptions & { copy: InvitationStrings }>({
  appLocale: ['en' satisfies AppLocale, { option: true }],
  copy: async ({ appLocale }, use) => {
    await use(strings[appLocale]);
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
