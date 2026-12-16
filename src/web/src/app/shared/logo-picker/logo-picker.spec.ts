import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { describe, expect, it, vi } from 'vitest';

import { ImageFunnel } from '../image-funnel/image-funnel';
import { ImageFunnelError } from '../image-funnel/image-funnel-error';
import { ProcessedImage } from '../image-funnel/process-image';
import { LogoPicker } from './logo-picker';

describe('LogoPicker', () => {
  const processed: ProcessedImage = {
    blob: new Blob([new Uint8Array([1, 2, 3])], { type: 'image/png' }),
    width: 10,
    height: 10,
    type: 'image/png',
  };

  async function render(
    inputs: Record<string, unknown> = {},
    process: (file: File) => Promise<ProcessedImage> = () => Promise.resolve(processed),
  ): Promise<{
    fixture: ComponentFixture<LogoPicker>;
    element: HTMLElement;
    loader: HarnessLoader;
    chosen: ProcessedImage[];
    removed: () => number;
  }> {
    TestBed.configureTestingModule({
      providers: [{ provide: ImageFunnel, useValue: { process: vi.fn(process) } }],
    });
    const fixture = TestBed.createComponent(LogoPicker);

    for (const [name, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(name, value);
    }

    const chosen: ProcessedImage[] = [];
    let removedCount = 0;
    fixture.componentInstance.logoChosen.subscribe((image) => chosen.push(image));
    fixture.componentInstance.logoRemoved.subscribe(() => removedCount++);
    await fixture.whenStable();

    return {
      fixture,
      element: fixture.nativeElement as HTMLElement,
      loader: TestbedHarnessEnvironment.loader(fixture),
      chosen,
      removed: () => removedCount,
    };
  }

  async function pickFile(
    fixture: ComponentFixture<LogoPicker>,
    element: HTMLElement,
    file: File,
  ): Promise<void> {
    const input = element.querySelector<HTMLInputElement>('input[type="file"]');

    if (input === null) {
      throw new Error('The file input is missing.');
    }

    Object.defineProperty(input, 'files', { value: [file], configurable: true });
    input.dispatchEvent(new Event('change'));
    await fixture.whenStable();
    await vi.waitFor(async () => {
      await fixture.whenStable();
      expect(element.querySelector('mat-progress-bar')).toBeNull();
    });
  }

  const file = new File([new Uint8Array([9])], 'logo.heic', { type: '' });

  it('offers Choose image without a logo and no Remove button', async () => {
    const { loader } = await render();

    expect(
      await loader.getAllHarnesses(MatButtonHarness.with({ text: 'Choose image' })),
    ).toHaveLength(1);
    expect(
      await loader.getAllHarnesses(MatButtonHarness.with({ text: 'Remove logo' })),
    ).toHaveLength(0);
  });

  it('accepts any image and explains the resizing', async () => {
    const { element } = await render();

    expect(element.querySelector('input[type="file"]')?.getAttribute('accept')).toContain(
      'image/*',
    );
    expect(element.textContent).toContain('resize it to fit 1 MB');
  });

  it('processes the chosen file, previews the result and emits it', async () => {
    const { fixture, element, chosen } = await render({ organizationName: 'Acme Ltd' });

    await pickFile(fixture, element, file);

    expect(chosen).toEqual([processed]);
    expect(element.querySelector('img')?.getAttribute('src')).toMatch(/^data:image\/png;base64,/u);
    expect(element.textContent).toContain('Change image');
  });

  it('announces that the image is ready and that the logo was removed', async () => {
    const { fixture, element, loader } = await render({
      organizationId: '0193',
      savedVersion: 'v1',
    });
    const announcement = (): string | undefined =>
      element.querySelector('[role="status"].sr-only')?.textContent.trim();

    await pickFile(fixture, element, file);
    expect(announcement()).toBe('Image ready');

    await (await loader.getHarness(MatButtonHarness.with({ text: 'Remove logo' }))).click();
    await fixture.whenStable();
    expect(announcement()).toBe('Logo removed');
  });

  it('shows the stored logo when there is no preview', async () => {
    const { element } = await render({ organizationId: '0193', savedVersion: 'v1' });

    expect(element.querySelector('img')?.getAttribute('src')).toBe(
      '/api/organizations/0193/logo?v=v1',
    );
  });

  it('shows the initials of the name without any logo', async () => {
    const { element } = await render({ organizationName: 'Acme Ltd' });

    expect(element.querySelector('img')).toBeNull();
    expect(element.querySelector('[data-initials]')?.getAttribute('data-initials')).toBe('AL');
  });

  it('shows one alert asking for JPEG or PNG when the file cannot be decoded', async () => {
    const { fixture, element, chosen } = await render({}, () =>
      Promise.reject(new ImageFunnelError('undecodable')),
    );

    await pickFile(fixture, element, file);

    expect(chosen).toEqual([]);
    expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
      "We can't open that image. Choose a JPEG or PNG file.",
    );
  });

  it('clears the message when another file is chosen', async () => {
    const attempts = [
      () => Promise.reject(new ImageFunnelError('undecodable')),
      () => Promise.resolve(processed),
    ];
    const { fixture, element } = await render({}, () => {
      const attempt = attempts.shift();

      return attempt === undefined ? Promise.resolve(processed) : attempt();
    });

    await pickFile(fixture, element, file);
    await pickFile(fixture, element, file);

    expect(element.querySelector('[role="alert"]')).toBeNull();
  });

  it('shows the failure that the page reports', async () => {
    const { element } = await render({ failure: 'Image storage is unavailable right now.' });

    expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
      'Image storage is unavailable right now.',
    );
  });

  it('shows the shared rate-limit notice instead of the failure', async () => {
    const { element } = await render({ rateLimitSeconds: 90, failure: 'Hidden' });

    expect(element.querySelector('app-rate-limit-notice')?.textContent).toContain(
      'Too many attempts',
    );
    expect(element.textContent).not.toContain('Hidden');
  });

  it('removes the logo, emits it and moves focus to Choose image', async () => {
    const { fixture, element, loader, removed } = await render({
      organizationId: '0193',
      savedVersion: 'v1',
    });

    await (await loader.getHarness(MatButtonHarness.with({ text: 'Remove logo' }))).click();
    await fixture.whenStable();

    expect(removed()).toBe(1);
    expect(document.activeElement?.textContent).toContain('Change image');
    expect(element.querySelector('img')).not.toBeNull();
  });

  it('disables the buttons while the page is busy', async () => {
    const { loader } = await render({ savedVersion: 'v1', busy: true });

    expect(
      await (await loader.getHarness(MatButtonHarness.with({ text: 'Change image' }))).isDisabled(),
    ).toBe(true);
    expect(
      await (await loader.getHarness(MatButtonHarness.with({ text: 'Remove logo' }))).isDisabled(),
    ).toBe(true);
  });

  it('goes back to the stored logo when the preview is discarded', async () => {
    const { fixture, element } = await render({ organizationId: '0193', savedVersion: 'v1' });
    await pickFile(fixture, element, file);

    fixture.componentInstance.discardPreview();
    await fixture.whenStable();

    expect(element.querySelector('img')?.getAttribute('src')).toBe(
      '/api/organizations/0193/logo?v=v1',
    );
  });

  it('drops the preview when the stored version changes', async () => {
    const { fixture, element } = await render({ organizationId: '0193', savedVersion: 'v1' });
    await pickFile(fixture, element, file);

    fixture.componentRef.setInput('savedVersion', 'v2');
    await fixture.whenStable();

    expect(element.querySelector('img')?.getAttribute('src')).toBe(
      '/api/organizations/0193/logo?v=v2',
    );
  });
});
