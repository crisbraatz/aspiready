import { defineConfig, devices, type Project } from '@playwright/test';

import { appLocales, type LocaleOptions } from './e2e/support/strings';

const isCi = process.env['CI'] !== undefined;
const includeVisual = process.env['E2E_VISUAL'] !== undefined;
const caddySpki = process.env['E2E_CADDY_SPKI'];

const colorSchemes = ['light', 'dark'] as const;

const viewports = [
  { name: 'desktop', width: 1440, height: 900, isMobile: false },
  { name: 'mobile', width: 390, height: 844, isMobile: true },
] as const;

const projects: Project<LocaleOptions>[] = appLocales.flatMap((appLocale) =>
  colorSchemes.flatMap((colorScheme) =>
    viewports.map((viewport) => ({
      name: `${appLocale}-${colorScheme}-${viewport.name}`,
      use: {
        ...devices['Desktop Chrome'],
        appLocale,
        locale: appLocale,
        colorScheme,
        viewport: { width: viewport.width, height: viewport.height },
        isMobile: viewport.isMobile,
        hasTouch: viewport.isMobile,
      },
    })),
  ),
);

export default defineConfig<LocaleOptions>({
  testDir: './e2e',
  outputDir: './e2e/output/test-results',
  fullyParallel: false,
  workers: 1,
  timeout: 120_000,
  grep: includeVisual ? /@visual/u : undefined,
  grepInvert: includeVisual ? undefined : /@visual/u,
  forbidOnly: isCi,
  retries: isCi ? 2 : 0,
  reporter: isCi ? [['blob'], ['github']] : [['list']],
  use: {
    baseURL: process.env['E2E_BASE_URL'] ?? 'https://localhost',
    trace: 'on-first-retry',
    launchOptions: {
      args: caddySpki === undefined ? [] : [`--ignore-certificate-errors-spki-list=${caddySpki}`],
    },
  },
  projects,
});
