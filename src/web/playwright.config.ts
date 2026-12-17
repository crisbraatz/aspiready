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

const a11yPattern = '**/a11y/**/*.spec.ts';
const localizationPattern = '**/localization/**/*.spec.ts';
const visualPattern = '**/visual/**/*.spec.ts';
const mobileLayoutPatterns = [
  '**/landing/landing.spec.ts',
  '**/shell/app-shell.spec.ts',
  '**/shell/admin-shell.spec.ts',
  '**/shell/keyboard.spec.ts',
];

function projectSpecFilter(
  projectName: string,
): Pick<Project<LocaleOptions>, 'testMatch' | 'testIgnore'> {
  if (includeVisual) {
    return { testMatch: visualPattern };
  }

  if (projectName === 'en-light-desktop') {
    return { testIgnore: ['**/visual/**', '**/localization/**'] };
  }

  if (projectName === 'en-light-mobile') {
    return { testMatch: [...mobileLayoutPatterns, a11yPattern] };
  }

  if (projectName === 'pt-BR-light-desktop' || projectName === 'es-light-desktop') {
    return { testMatch: [localizationPattern, a11yPattern] };
  }

  return { testMatch: a11yPattern };
}

const projects: Project<LocaleOptions>[] = appLocales.flatMap((appLocale) =>
  colorSchemes.flatMap((colorScheme) =>
    viewports.map((viewport) => {
      const name = `${appLocale}-${colorScheme}-${viewport.name}`;

      return {
        name,
        ...projectSpecFilter(name),
        use: {
          ...devices['Desktop Chrome'],
          appLocale,
          locale: appLocale,
          colorScheme,
          viewport: { width: viewport.width, height: viewport.height },
          isMobile: viewport.isMobile,
          hasTouch: viewport.isMobile,
        },
      };
    }),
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
