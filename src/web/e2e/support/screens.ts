import { mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

import { type Page } from '@playwright/test';

import { expectNoAccessibilityViolations } from './accessibility';

const sizes = [
  { name: '390', width: 390, height: 844 },
  { name: '768', width: 768, height: 1024 },
  { name: '1024', width: 1024, height: 768 },
  { name: '1440', width: 1440, height: 900 },
] as const;

const screensFolder = resolve(process.cwd(), '../../.tailor/session/screens/e2e');

const primaryActionClass = 'mdc-button--unelevated';
const maximumTabStops = 12;

export interface CaptureOptions {
  readonly dialog?: boolean;
  readonly focus?: boolean;
}

export function prepareScreensFolder(): void {
  mkdirSync(screensFolder, { recursive: true });
}

async function capture(
  page: Page,
  file: string,
  options: CaptureOptions,
  keyboardFocus = false,
): Promise<void> {
  await page.mouse.move(0, 0);

  if (!keyboardFocus) {
    await page.evaluate(() => {
      if (document.activeElement instanceof HTMLElement) {
        document.activeElement.blur();
      }
    });
  }

  await page.screenshot({
    path: resolve(screensFolder, file),
    fullPage: options.dialog !== true,
    animations: 'disabled',
    caret: 'hide',
  });
}

async function captureKeyboardFocus(
  page: Page,
  prefix: string,
  state: string,
  options: CaptureOptions,
): Promise<void> {
  for (let stop = 0; stop < maximumTabStops; stop += 1) {
    await page.keyboard.press('Tab');
    const onPrimaryAction = await page.evaluate(
      (className) => document.activeElement?.classList.contains(className) ?? false,
      primaryActionClass,
    );

    if (onPrimaryAction) {
      break;
    }
  }

  await capture(page, `${prefix}-${state}-focus.png`, options, true);
}

export async function captureAllSizes(
  page: Page,
  prefix: string,
  state: string,
  options: CaptureOptions = {},
): Promise<void> {
  for (const size of sizes) {
    await page.setViewportSize({ width: size.width, height: size.height });
    await expectNoAccessibilityViolations(page);
    await capture(page, `${prefix}-${state}-${size.name}.png`, options);
  }

  if (options.focus !== false) {
    await captureKeyboardFocus(page, prefix, state, options);
  }
}
