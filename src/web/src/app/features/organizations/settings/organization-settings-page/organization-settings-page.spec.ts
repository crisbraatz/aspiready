import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { MatFormFieldHarness } from '@angular/material/form-field/testing';
import { MatInputHarness } from '@angular/material/input/testing';
import { By } from '@angular/platform-browser';
import { ActivatedRoute, convertToParamMap, provideRouter, Router } from '@angular/router';
import { beforeEach, describe, expect, it, type Mock, type MockInstance, vi } from 'vitest';

import { OrganizationResponse } from '../../../../api/generated/model';
import { LanguagePreference } from '../../../../core/language/language-preference';
import { LocalizationSettings } from '../../../../core/language/localization-settings';
import { ProcessedImage } from '../../../../shared/image-funnel/process-image';
import { LogoPicker } from '../../../../shared/logo-picker/logo-picker';
import { OrganizationAccessNotice } from '../../organization-access-notice';
import { LogoOutcome, OrganizationLoad, Organizations, RenameOutcome } from '../../organizations';
import { OrganizationSettingsPage } from './organization-settings-page';

const id = '0193-a';
const organization: OrganizationResponse = {
  organizationId: id,
  name: 'Acme Ltd',
  status: 'active',
  ready: true,
  logoVersion: 'v1',
  version: 4,
};
const logo: ProcessedImage = {
  blob: new Blob([new Uint8Array([1])], { type: 'image/png' }),
  width: 8,
  height: 8,
  type: 'image/png',
};

describe('OrganizationSettingsPage', () => {
  let load: Mock<(id: string) => Promise<OrganizationLoad>>;
  let rename: Mock<(id: string, name: string, version: number | string) => Promise<RenameOutcome>>;
  let uploadLogo: Mock<(id: string, blob: Blob, version: number | string) => Promise<LogoOutcome>>;
  let removeLogo: Mock<(id: string, version: number | string) => Promise<LogoOutcome>>;

  beforeEach(() => {
    load = vi.fn(() => Promise.resolve({ kind: 'loaded', organization }));
    rename = vi.fn(() => Promise.resolve({ kind: 'renamed' }));
    uploadLogo = vi.fn(() => Promise.resolve({ kind: 'saved' }));
    removeLogo = vi.fn(() => Promise.resolve({ kind: 'saved' }));
  });

  async function render(): Promise<{
    fixture: ComponentFixture<OrganizationSettingsPage>;
    navigate: MockInstance<Router['navigate']>;
    notice: OrganizationAccessNotice;
    element: HTMLElement;
    loader: HarnessLoader;
  }> {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { paramMap: convertToParamMap({ organizationId: id }) } },
        },
        { provide: Organizations, useValue: { load, rename, uploadLogo, removeLogo } },
        { provide: LocalizationSettings, useValue: { mode: signal('multi') } },
        { provide: LanguagePreference, useValue: { switchLanguage: vi.fn() } },
      ],
    });
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const notice = TestBed.inject(OrganizationAccessNotice);
    const fixture = TestBed.createComponent(OrganizationSettingsPage);
    await fixture.whenStable();

    return {
      navigate,
      notice,
      fixture,
      element: fixture.nativeElement as HTMLElement,
      loader: TestbedHarnessEnvironment.loader(fixture),
    };
  }

  async function saveName(loader: HarnessLoader, value?: string): Promise<void> {
    if (value !== undefined) {
      await (await loader.getHarness(MatInputHarness)).setValue(value);
    }

    await (await loader.getHarness(MatButtonHarness.with({ text: 'Save name' }))).click();
  }

  function picker(fixture: ComponentFixture<OrganizationSettingsPage>): LogoPicker {
    return fixture.debugElement.query(By.directive(LogoPicker)).injector.get(LogoPicker);
  }

  it('shows the title, the organization and the sections', async () => {
    const { element } = await render();

    expect(element.querySelector('h1')?.textContent.trim()).toBe('Settings');
    expect(element.querySelector('header')?.textContent).toContain('Acme Ltd');
    expect(
      Array.from(element.querySelectorAll('h2')).map((heading) => heading.textContent.trim()),
    ).toEqual(['Name', 'Logo']);
    expect(
      Array.from(element.querySelectorAll('header a')).map((link) => [
        link.textContent.trim(),
        link.getAttribute('href'),
      ]),
    ).toEqual([
      ['Members', '/organizations/0193-a/members'],
      ['Back to Security', '/account/security'],
    ]);
  });

  it('prefills the name', async () => {
    const { loader } = await render();

    expect(await (await loader.getHarness(MatInputHarness)).getValue()).toBe('Acme Ltd');
  });

  it('renames with the loaded version and confirms in a status region', async () => {
    const { element, loader } = await render();

    await saveName(loader, '  Beta   Co ');

    expect(rename).toHaveBeenCalledExactlyOnceWith(id, 'Beta Co', 4);
    expect(load).toHaveBeenCalledTimes(2);
    expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe('Name saved.');
  });

  it('shows the rate-limit notice when renaming is limited', async () => {
    rename.mockResolvedValue({ kind: 'rateLimited', retryAfterSeconds: 60 });
    const { element, loader } = await render();

    await saveName(loader, 'Beta');

    expect(element.querySelector('app-rate-limit-notice')?.textContent).toContain(
      'Too many attempts',
    );
  });

  it('announces that it is saving while the rename runs', async () => {
    let finish: (outcome: RenameOutcome) => void = () => undefined;
    rename.mockReturnValue(new Promise((resolve) => (finish = resolve)));
    const { element, loader } = await render();

    await saveName(loader, 'Beta');

    expect(
      Array.from(element.querySelectorAll('[role="status"]')).map((status) =>
        status.textContent.trim(),
      ),
    ).toContain('Saving…');
    finish({ kind: 'renamed' });
  });

  it('shows errors only after the name was submitted', async () => {
    const { loader } = await render();
    await (await loader.getHarness(MatInputHarness)).setValue('');
    const field = await loader.getHarness(MatFormFieldHarness);

    expect(await field.getTextErrors()).toEqual([]);
    await saveName(loader);

    expect(await field.getTextErrors()).toEqual(["Enter the organization's name."]);
    expect(rename).not.toHaveBeenCalled();
  });

  it('shows a taken name on the field', async () => {
    rename.mockResolvedValue({ kind: 'nameRejected', problemCode: 'organization.name.taken' });
    const { loader } = await render();

    await saveName(loader, 'Beta');

    const field = await loader.getHarness(MatFormFieldHarness);
    expect(await field.getTextErrors()).toEqual([
      'That name is already in use. Choose another one.',
    ]);
  });

  it('reloads the latest version and explains a stale change', async () => {
    rename.mockResolvedValue({ kind: 'versionMismatch' });
    load.mockResolvedValueOnce({ kind: 'loaded', organization }).mockResolvedValueOnce({
      kind: 'loaded',
      organization: { ...organization, name: 'Changed elsewhere', version: 5 },
    });
    const { element, loader } = await render();

    await saveName(loader, 'Mine');

    expect(await (await loader.getHarness(MatInputHarness)).getValue()).toBe('Changed elsewhere');
    expect(element.querySelector('[role="alert"]')?.textContent).toContain(
      'Someone else changed this organization',
    );
  });

  it('uploads a chosen logo with the version and confirms it', async () => {
    const { fixture, element } = await render();

    picker(fixture).logoChosen.emit(logo);
    await vi.waitFor(() => {
      expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe('Logo saved.');
    });

    expect(uploadLogo).toHaveBeenCalledExactlyOnceWith(id, logo.blob, 4);
  });

  it('shows the storage failure and goes back to the saved logo', async () => {
    uploadLogo.mockResolvedValue({ kind: 'failed', problemCode: 'storage.unavailable' });
    const { fixture, element } = await render();

    picker(fixture).logoChosen.emit(logo);
    await vi.waitFor(() => {
      expect(element.querySelector('app-logo-picker [role="alert"]')?.textContent.trim()).toBe(
        'Image storage is unavailable right now. Try again soon.',
      );
    });
  });

  it('shows the rate-limit notice for too many uploads', async () => {
    uploadLogo.mockResolvedValue({ kind: 'rateLimited', retryAfterSeconds: 90 });
    const { fixture, element } = await render();

    picker(fixture).logoChosen.emit(logo);
    await vi.waitFor(() => {
      expect(element.querySelector('app-rate-limit-notice')).not.toBeNull();
    });
  });

  it('explains a stale logo change and reloads', async () => {
    uploadLogo.mockResolvedValue({ kind: 'versionMismatch' });
    const { fixture, element } = await render();

    picker(fixture).logoChosen.emit(logo);
    await vi.waitFor(() => {
      expect(element.querySelector('app-logo-picker [role="alert"]')?.textContent).toContain(
        'Someone else changed this organization',
      );
    });
    expect(load).toHaveBeenCalledTimes(2);
  });

  it('removes the logo, confirms it and moves focus to the image button', async () => {
    const { fixture, element, loader } = await render();

    await (await loader.getHarness(MatButtonHarness.with({ text: 'Remove logo' }))).click();
    await fixture.whenStable();

    expect(removeLogo).toHaveBeenCalledExactlyOnceWith(id, 4);
    expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe('Logo removed.');
    expect(document.activeElement?.textContent.trim()).toBe('Change image');
  });

  it('goes back to My organizations with the access notice when the organization is not found', async () => {
    load.mockResolvedValue({ kind: 'notFound' });
    const { navigate, notice } = await render();

    expect(navigate).toHaveBeenCalledExactlyOnceWith(['/organizations'], { replaceUrl: true });
    expect(notice.take('lostAccess')).toBe(true);
  });

  it('keeps the forbidden state for a member who is not an administrator', async () => {
    load.mockResolvedValue({ kind: 'forbidden' });
    const { element, navigate, notice } = await render();

    expect(element.querySelector('h1')?.textContent.trim()).toBe("You can't change these settings");
    expect(navigate).not.toHaveBeenCalled();
    expect(notice.take('lostAccess')).toBe(false);
  });

  it('goes back to My organizations when the reload after a save loses access', async () => {
    rename.mockResolvedValue({ kind: 'versionMismatch' });
    const { loader, navigate, notice } = await render();
    load.mockResolvedValue({ kind: 'notFound' });

    await saveName(loader, 'Acme Brasil');

    expect(navigate).toHaveBeenCalledExactlyOnceWith(['/organizations'], { replaceUrl: true });
    expect(notice.take('lostAccess')).toBe(true);
  });

  it('offers to try again when loading fails', async () => {
    load.mockResolvedValueOnce({ kind: 'failed' });
    const { fixture, element, loader } = await render();
    expect(element.querySelector('h1')?.textContent.trim()).toBe("We can't load your settings");

    await (await loader.getHarness(MatButtonHarness.with({ text: 'Try again' }))).click();
    await fixture.whenStable();

    expect(element.querySelector('h1')?.textContent.trim()).toBe('Settings');
  });
});
