import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { MatButtonHarness } from '@angular/material/button/testing';
import { MatFormFieldHarness } from '@angular/material/form-field/testing';
import { MatInputHarness } from '@angular/material/input/testing';
import { ActivatedRoute, convertToParamMap, provideRouter, Router } from '@angular/router';
import { beforeEach, describe, expect, it, type Mock, type MockInstance, vi } from 'vitest';

import { MyOrganizationResponse, OrganizationResponse } from '../../../../api/generated/model';
import { LanguageSelector } from '../../../../core/language/language-selector';
import { LanguagePreference } from '../../../../core/language/language-preference';
import { LocalizationSettings } from '../../../../core/language/localization-settings';
import { ProcessedImage } from '../../../../shared/image-funnel/process-image';
import { LogoPicker } from '../../../../shared/logo-picker/logo-picker';
import { OrganizationSetupNotice } from '../../organization-setup-notice';
import {
  ConfigureOutcome,
  LogoOutcome,
  OrganizationLoad,
  Organizations,
} from '../../organizations';
import { PendingOrganizationName } from '../../pending-organization-name';
import { OrganizationConfigurationPage } from './organization-configuration-page';

const id = '0193-a';
const organization: OrganizationResponse = {
  organizationId: id,
  name: 'Initial org',
  status: 'needsConfiguration',
  ready: true,
  logoVersion: null,
  version: 4,
};
const logo: ProcessedImage = {
  blob: new Blob([new Uint8Array([1])], { type: 'image/png' }),
  width: 8,
  height: 8,
  type: 'image/png',
};

describe('OrganizationConfigurationPage', () => {
  const switchLanguage = vi.fn<(code: string) => void>();
  let load: Mock<(id: string) => Promise<OrganizationLoad>>;
  let configure: Mock<(id: string, name: string) => Promise<ConfigureOutcome>>;
  let uploadLogo: Mock<(id: string, blob: Blob, version: number | string) => Promise<LogoOutcome>>;
  let findNeedingConfiguration: Mock<() => Promise<MyOrganizationResponse | null>>;

  beforeEach(() => {
    load = vi.fn(() => Promise.resolve({ kind: 'loaded', organization }));
    configure = vi.fn(() => Promise.resolve({ kind: 'configured' }));
    uploadLogo = vi.fn(() => Promise.resolve({ kind: 'saved' }));
    findNeedingConfiguration = vi.fn(() => Promise.resolve(null));
  });

  async function render(query: Record<string, string> = { setup: 'new' }): Promise<{
    fixture: ComponentFixture<OrganizationConfigurationPage>;
    element: HTMLElement;
    loader: HarnessLoader;
    navigate: MockInstance<Router['navigate']>;
  }> {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        {
          provide: ActivatedRoute,
          useValue: {
            snapshot: {
              paramMap: convertToParamMap({ organizationId: id }),
              queryParamMap: convertToParamMap(query),
            },
          },
        },
        {
          provide: Organizations,
          useValue: { load, configure, uploadLogo, findNeedingConfiguration },
        },
        { provide: LocalizationSettings, useValue: { mode: signal('multi') } },
        { provide: LanguagePreference, useValue: { switchLanguage } },
      ],
    });
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const fixture = TestBed.createComponent(OrganizationConfigurationPage);
    await fixture.whenStable();

    return {
      fixture,
      element: fixture.nativeElement as HTMLElement,
      loader: TestbedHarnessEnvironment.loader(fixture),
      navigate,
    };
  }

  async function save(loader: HarnessLoader): Promise<void> {
    await (await loader.getHarness(MatButtonHarness.with({ text: 'Save and continue' }))).click();
  }

  async function chooseLogo(
    fixture: ComponentFixture<OrganizationConfigurationPage>,
  ): Promise<void> {
    fixture.debugElement
      .query(By.directive(LogoPicker))
      .injector.get(LogoPicker)
      .logoChosen.emit(logo);
    await fixture.whenStable();
  }

  it('shows step 4 of 4 after the invitation was accepted', async () => {
    const { element } = await render();

    expect(element.querySelector('app-step-progress')?.textContent).toContain('Step 4 of 4');
    expect(element.querySelector('h1')?.textContent.trim()).toBe('Set up your organization');
  });

  it('shows no progress when the configuration is forced on sign-in', async () => {
    const { element } = await render({});

    expect(element.querySelector('app-step-progress')).toBeNull();
    expect(element.querySelector('h1')?.textContent.trim()).toBe('Set up your organization');
  });

  it('prefills the name that the platform administrator gave', async () => {
    const { loader } = await render();

    expect(await (await loader.getHarness(MatInputHarness)).getValue()).toBe('Initial org');
  });

  it('prefers the name typed before a language switch', async () => {
    TestBed.configureTestingModule({});
    const storage = new Map<string, string>([[`aspiready.organization.name.${id}`, 'Typed name']]);
    vi.spyOn(Storage.prototype, 'getItem').mockImplementation((key) => storage.get(key) ?? null);
    const { loader } = await render();

    expect(await (await loader.getHarness(MatInputHarness)).getValue()).toBe('Typed name');
    vi.restoreAllMocks();
  });

  it('keeps the typed name in session storage when the language changes', async () => {
    const { fixture, loader } = await render();
    await (await loader.getHarness(MatInputHarness)).setValue('Acme');
    const write = vi.spyOn(TestBed.inject(PendingOrganizationName), 'write');

    fixture.debugElement
      .query(By.directive(LanguageSelector))
      .injector.get(LanguageSelector)
      .languageChange.emit('es');

    expect(write).toHaveBeenCalledExactlyOnceWith(id, 'Acme');
    expect(switchLanguage).toHaveBeenCalledWith('es');
  });

  it('asks for a name only after a save was attempted', async () => {
    const { loader } = await render();
    const input = await loader.getHarness(MatInputHarness);
    await input.setValue('');
    const field = await loader.getHarness(MatFormFieldHarness);

    expect(await field.getTextErrors()).toEqual([]);
    await save(loader);

    expect(await field.getTextErrors()).toEqual(["Enter the organization's name."]);
    expect(configure).not.toHaveBeenCalled();
  });

  it('configures with the cleaned name and ends on Security with the notice', async () => {
    const { loader, navigate } = await render();
    await (await loader.getHarness(MatInputHarness)).setValue('  Acme   Ltd ');

    await save(loader);

    expect(configure).toHaveBeenCalledExactlyOnceWith(id, 'Acme Ltd');
    expect(navigate).toHaveBeenCalledExactlyOnceWith(['/account', 'security']);
    expect(TestBed.inject(OrganizationSetupNotice).take()).toBe(true);
  });

  it('shows the rate-limit notice and keeps saving off while it counts down', async () => {
    configure.mockResolvedValue({ kind: 'rateLimited', retryAfterSeconds: 90 });
    const { element, loader } = await render();

    await save(loader);

    expect(element.querySelector('app-rate-limit-notice')?.textContent).toContain(
      'Too many attempts',
    );
    const button = await loader.getHarness(MatButtonHarness.with({ text: 'Save and continue' }));
    expect(await button.isDisabled()).toBe(true);
  });

  it('moves on to the next organization that needs configuration', async () => {
    findNeedingConfiguration.mockResolvedValue({
      organizationId: 'next',
      name: null,
      status: 'needsConfiguration',
      logoVersion: null,
      needsConfiguration: true,
      ready: true,
      role: 'administrator',
    });
    const { loader, navigate } = await render();

    await save(loader);

    expect(navigate).toHaveBeenCalledExactlyOnceWith(['/organizations', 'next', 'configure']);
    expect(TestBed.inject(OrganizationSetupNotice).take()).toBe(false);
  });

  it('uploads the chosen logo before it configures', async () => {
    const { fixture, loader } = await render();
    await chooseLogo(fixture);

    await save(loader);

    expect(uploadLogo).toHaveBeenCalledExactlyOnceWith(id, logo.blob, 4);
    expect(uploadLogo.mock.invocationCallOrder[0]).toBeLessThan(
      configure.mock.invocationCallOrder[0] ?? 0,
    );
  });

  it('shows the field error when the name is taken and keeps the person on the page', async () => {
    configure.mockResolvedValue({ kind: 'nameRejected', problemCode: 'organization.name.taken' });
    const { loader, navigate } = await render();

    await save(loader);

    const field = await loader.getHarness(MatFormFieldHarness);
    expect(await field.getTextErrors()).toEqual([
      'That name is already in use. Choose another one.',
    ]);
    expect(navigate).not.toHaveBeenCalled();
  });

  it('lets the person continue without a logo when the storage is unavailable', async () => {
    uploadLogo.mockResolvedValue({ kind: 'failed', problemCode: 'storage.unavailable' });
    const { fixture, element, loader, navigate } = await render();
    await chooseLogo(fixture);

    await save(loader);

    expect(configure).not.toHaveBeenCalled();
    expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
      'Image storage is unavailable right now. Try again soon.',
    );

    await (
      await loader.getHarness(MatButtonHarness.with({ text: 'Continue without a logo' }))
    ).click();

    expect(uploadLogo).toHaveBeenCalledOnce();
    expect(configure).toHaveBeenCalledOnce();
    expect(navigate).toHaveBeenCalledWith(['/account', 'security']);
  });

  it('shows the rate-limit notice when too many uploads were made', async () => {
    uploadLogo.mockResolvedValue({ kind: 'rateLimited', retryAfterSeconds: 120 });
    const { fixture, element, loader } = await render();
    await chooseLogo(fixture);

    await save(loader);

    expect(element.querySelector('app-rate-limit-notice')?.textContent).toContain(
      'Too many attempts',
    );
    expect(configure).not.toHaveBeenCalled();
  });

  it('reloads the version and explains a stale upload', async () => {
    uploadLogo.mockResolvedValue({ kind: 'versionMismatch' });
    load.mockResolvedValueOnce({ kind: 'loaded', organization }).mockResolvedValueOnce({
      kind: 'loaded',
      organization: { ...organization, version: 5 },
    });
    const { fixture, element, loader } = await render();
    await chooseLogo(fixture);

    await save(loader);

    expect(load).toHaveBeenCalledTimes(2);
    expect(element.querySelector('[role="alert"]')?.textContent).toContain(
      'Someone else changed this organization',
    );
  });

  it('shows a problem that is not about the name in an alert', async () => {
    configure.mockResolvedValue({ kind: 'failed', problemCode: 'organization.preparing' });
    const { element, loader } = await render();

    await save(loader);

    expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
      'This organization is still being prepared. Try again in a moment.',
    );
  });

  it('opens Settings when the organization is already configured', async () => {
    load.mockResolvedValue({ kind: 'loaded', organization: { ...organization, status: 'active' } });
    const { navigate } = await render();

    expect(navigate).toHaveBeenCalledWith(['/organizations', id, 'settings'], { replaceUrl: true });
  });

  it('says so when the organization cannot be found', async () => {
    load.mockResolvedValue({ kind: 'notFound' });
    const { element } = await render();

    expect(element.querySelector('h1')?.textContent.trim()).toBe("We can't find this organization");
    expect(element.querySelector('a')?.getAttribute('href')).toBe('/account/security');
  });

  it('offers to try again when the organization cannot be loaded', async () => {
    load.mockResolvedValueOnce({ kind: 'failed' });
    const { element, loader, fixture } = await render();
    expect(element.querySelector('h1')?.textContent.trim()).toBe("We can't load your organization");

    await (await loader.getHarness(MatButtonHarness.with({ text: 'Try again' }))).click();
    await fixture.whenStable();

    expect(element.querySelector('h1')?.textContent.trim()).toBe('Set up your organization');
  });

  it('disables saving while it works', async () => {
    let finish: (outcome: ConfigureOutcome) => void = () => undefined;
    configure.mockReturnValue(new Promise((resolve) => (finish = resolve)));
    const { loader, element } = await render();

    await save(loader);

    const button = await loader.getHarness(MatButtonHarness.with({ text: 'Save and continue' }));
    expect(await button.isDisabled()).toBe(true);
    expect(
      Array.from(element.querySelectorAll('[role="status"]')).map((status) =>
        status.textContent.trim(),
      ),
    ).toContain('Saving…');
    finish({ kind: 'configured' });
  });
});
