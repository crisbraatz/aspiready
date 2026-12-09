import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { MatSelectHarness } from '@angular/material/select/testing';
import { provideRouter, Router } from '@angular/router';
import { describe, expect, it, type MockInstance, vi } from 'vitest';

import { DeviceSessionResponse, MyOrganizationResponse } from '../../../../api/generated/model';
import { LanguagePreference } from '../../../../core/language/language-preference';
import { LocalizationSettings } from '../../../../core/language/localization-settings';
import { OrganizationSetupNotice } from '../../../organizations/organization-setup-notice';
import { Organizations } from '../../../organizations/organizations';
import { AccountSecurity, SecurityResult, SecurityState } from '../account-security';
import { RecoveryKeyDialogs } from '../recovery-key-dialogs';
import { TotpDialogs } from '../totp-dialogs';
import { SecurityPage } from './security-page';

const current: DeviceSessionResponse = {
  id: 'current',
  browser: 'Chrome',
  operatingSystem: 'macOS',
  createdAt: '2026-12-02T12:05:00Z',
  lastUsedAt: '2026-12-02T12:05:00Z',
  isCurrent: true,
};
const other: DeviceSessionResponse = {
  id: 'other',
  browser: 'Safari',
  operatingSystem: 'iOS',
  createdAt: '2026-12-01T12:12:00Z',
  lastUsedAt: '2026-12-01T18:40:00Z',
  isCurrent: false,
};

describe('SecurityPage', () => {
  const load = vi.fn<() => Promise<void>>();
  const refresh = vi.fn<() => Promise<void>>();
  const endSession = vi.fn<(id: string) => Promise<void>>();
  const endOtherSessions = vi.fn<() => Promise<void>>();
  const signOut = vi.fn<() => Promise<boolean>>();
  const enable = vi.fn<() => Promise<boolean>>();
  const disable = vi.fn<() => Promise<boolean>>();
  const regenerate = vi.fn<() => Promise<boolean>>();
  const switchLanguage = vi.fn<(code: string) => void>();

  async function render(
    options: {
      state?: SecurityState;
      summary?: {
        name: string;
        email: string;
        totpEnabled: boolean;
        recoveryKeyCreatedAt?: string | null;
        recoveryKeyAcknowledged?: boolean;
        isPlatformAdministrator?: boolean;
      };
      sessions?: DeviceSessionResponse[];
      result?: SecurityResult;
      pending?: string;
      mode?: string;
      organizationConfigured?: boolean;
      organizations?: readonly MyOrganizationResponse[] | null;
    } = {},
  ): Promise<{
    loader: HarnessLoader;
    element: HTMLElement;
    navigate: MockInstance<Router['navigate']>;
  }> {
    load.mockResolvedValue();
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        {
          provide: AccountSecurity,
          useValue: {
            state: signal(options.state ?? 'ready'),
            summary: signal(
              options.summary ?? {
                name: 'Ana Installer',
                email: 'installer@example.test',
                totpEnabled: false,
                recoveryKeyCreatedAt: '2026-12-01T12:12:00Z',
                recoveryKeyAcknowledged: true,
              },
            ),
            sessions: signal(options.sessions ?? [current, other]),
            result: signal(options.result ?? null),
            pending: signal(options.pending ?? null),
            load,
            refresh,
            endSession,
            endOtherSessions,
            signOut,
          },
        },
        {
          provide: Organizations,
          useValue: { list: () => Promise.resolve(options.organizations ?? []) },
        },
        { provide: TotpDialogs, useValue: { enable, disable } },
        { provide: RecoveryKeyDialogs, useValue: { regenerate } },
        { provide: LocalizationSettings, useValue: { mode: signal(options.mode ?? 'multi') } },
        { provide: LanguagePreference, useValue: { switchLanguage } },
      ],
    });
    if (options.organizationConfigured === true) {
      TestBed.inject(OrganizationSetupNotice).announce();
    }

    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const fixture = TestBed.createComponent(SecurityPage);
    await fixture.whenStable();

    return {
      loader: TestbedHarnessEnvironment.loader(fixture),
      element: fixture.nativeElement as HTMLElement,
      navigate,
    };
  }

  async function button(loader: HarnessLoader, text: string | RegExp): Promise<MatButtonHarness> {
    return loader.getHarness(MatButtonHarness.with({ text }));
  }

  it('announces once that the organization was configured', async () => {
    const { element } = await render({ organizationConfigured: true });

    expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe(
      'Organization configured.',
    );
    expect(TestBed.inject(OrganizationSetupNotice).take()).toBe(false);
  });

  it('shows no organization notice by default', async () => {
    const { element } = await render();

    expect(element.textContent).not.toContain('Organization configured.');
  });

  const sole: MyOrganizationResponse = {
    organizationId: 'org-1',
    name: 'Acme Ltd',
    status: 'active',
    logoVersion: null,
    needsConfiguration: false,
    ready: true,
    role: 'member',
  };

  function linkTo(element: HTMLElement, text: string): Element | undefined {
    return Array.from(element.querySelectorAll('a')).find(
      (anchor) => anchor.textContent.trim() === text,
    );
  }

  it('describes the organizations section for administrators and members alike', async () => {
    const { element } = await render();

    expect(element.textContent).toContain('Open your organizations, their members and settings.');
  });

  it('links straight to the Members page of the only organization', async () => {
    const { element } = await render({ organizations: [sole] });

    expect(linkTo(element, 'Members')?.getAttribute('href')).toBe('/organizations/org-1/members');
  });

  it('links to My organizations when there are several active ones', async () => {
    const { element } = await render({
      organizations: [sole, { ...sole, organizationId: 'org-2' }],
    });

    expect(linkTo(element, 'Members')?.getAttribute('href')).toBe('/organizations');
  });

  it('counts only active organizations', async () => {
    const { element } = await render({
      organizations: [sole, { ...sole, organizationId: 'org-2', status: 'suspended' }],
    });

    expect(linkTo(element, 'Members')?.getAttribute('href')).toBe('/organizations/org-1/members');
  });

  it.each([
    ['none', []],
    ['one that is not active', [{ ...sole, status: 'suspended' }]],
    ['an unavailable list', null],
  ])('shows no Members link with %s', async (_name, organizations) => {
    const { element } = await render({ organizations });

    expect(linkTo(element, 'Members')).toBeUndefined();
  });

  it('links to the organizations the person belongs to', async () => {
    const { element } = await render();

    const link = Array.from(element.querySelectorAll('a')).find(
      (anchor) => anchor.textContent.trim() === 'Open organizations',
    );

    expect(link?.getAttribute('href')).toBe('/organizations');
  });

  it('shows platform administrators a Platform section linking organizations and accounts', async () => {
    const { element } = await render({
      summary: {
        name: 'Ana',
        email: 'ana@example.test',
        totpEnabled: false,
        isPlatformAdministrator: true,
      },
    });

    const section = element.querySelector('section[aria-labelledby="security-platform-title"]');
    const links = Array.from(section?.querySelectorAll('a') ?? []).map((anchor) => [
      anchor.textContent.trim(),
      anchor.getAttribute('href'),
    ]);

    expect(section?.querySelector('h2')?.textContent.trim()).toBe('Platform');
    expect(links).toEqual([
      ['Organizations', '/platform/organizations'],
      ['Accounts', '/platform/accounts'],
    ]);
  });

  it('no longer lists the platform organizations among the organization links', async () => {
    const { element } = await render({
      summary: {
        name: 'Ana',
        email: 'ana@example.test',
        totpEnabled: false,
        isPlatformAdministrator: true,
      },
    });

    expect(element.textContent).not.toContain('Platform organizations');
  });

  it('hides the Platform section from other accounts', async () => {
    const { element } = await render({
      summary: {
        name: 'Ana',
        email: 'ana@example.test',
        totpEnabled: false,
        isPlatformAdministrator: false,
      },
    });

    expect(element.querySelector('#security-platform-title')).toBeNull();
    expect(element.querySelector('a[href^="/platform"]')).toBeNull();
  });

  it('loads the data when it opens', async () => {
    await render();

    expect(load).toHaveBeenCalled();
  });

  it('shows the title, the account identity and the sections', async () => {
    const { element } = await render();

    expect(element.querySelector('h1')?.textContent.trim()).toBe('Security');
    expect(element.textContent).toContain('Ana Installer');
    expect(element.textContent).toContain('installer@example.test');
    expect(
      Array.from(element.querySelectorAll('h2')).map((heading) => heading.textContent.trim()),
    ).toEqual(['Two-step verification', 'Recovery key', 'Organizations', 'Devices']);
    expect(element.querySelector('main')?.classList.contains('md:max-w-180')).toBe(true);
  });

  it('shows a progress bar while loading and no data', async () => {
    const { element } = await render({ state: 'loading' });

    expect(element.querySelector('mat-progress-bar')).not.toBeNull();
    expect(element.querySelector('h2')).toBeNull();
  });

  it('offers a retry when loading failed', async () => {
    const { loader, element } = await render({ state: 'error' });

    expect(element.querySelector('h1')?.textContent.trim()).toBe(
      "We can't load your security settings",
    );
    load.mockClear();
    await (await button(loader, 'Try again')).click();

    expect(load).toHaveBeenCalledOnce();
  });

  describe('two-step verification', () => {
    it('shows Off and offers Turn on', async () => {
      const { element, loader } = await render();

      expect(element.querySelector('#security-totp-title + span')?.textContent.trim()).toBe('Off');
      expect(
        await loader.getAllHarnesses(MatButtonHarness.with({ text: 'Turn off' })),
      ).toHaveLength(0);
      expect(await (await button(loader, 'Turn on')).isDisabled()).toBe(false);
    });

    it('shows On and offers Turn off', async () => {
      const { element, loader } = await render({
        summary: { name: 'Ana', email: 'ana@example.test', totpEnabled: true },
      });

      expect(element.querySelector('#security-totp-title + span')?.textContent.trim()).toBe('On');
      expect(await loader.getAllHarnesses(MatButtonHarness.with({ text: 'Turn on' }))).toHaveLength(
        0,
      );
      await button(loader, 'Turn off');
    });

    it('opens the Turn on dialog and refreshes when it changed something', async () => {
      enable.mockResolvedValue(true);
      const { loader } = await render();

      await (await button(loader, 'Turn on')).click();

      expect(enable).toHaveBeenCalledOnce();
      expect(refresh).toHaveBeenCalledOnce();
    });

    it('focuses the button that replaced the one that opened the dialog', async () => {
      enable.mockResolvedValue(true);
      const { loader } = await render();

      await (await button(loader, 'Turn on')).click();

      expect(document.activeElement?.textContent.trim()).toBe('Turn on');
    });

    it('leaves the focus alone when the dialog was dismissed', async () => {
      enable.mockResolvedValue(false);
      const { loader } = await render();

      await (await button(loader, 'Turn on')).click();

      expect(document.activeElement?.tagName).toBe('H1');
    });

    it('does not refresh when the dialog was dismissed', async () => {
      refresh.mockClear();
      enable.mockResolvedValue(false);
      const { loader } = await render();

      await (await button(loader, 'Turn on')).click();

      expect(refresh).not.toHaveBeenCalled();
    });

    it('opens the Turn off dialog and refreshes when it changed something', async () => {
      refresh.mockClear();
      disable.mockResolvedValue(true);
      const { loader } = await render({
        summary: { name: 'Ana', email: 'ana@example.test', totpEnabled: true },
      });

      await (await button(loader, 'Turn off')).click();

      expect(disable).toHaveBeenCalledOnce();
      expect(refresh).toHaveBeenCalledOnce();
    });
  });

  describe('recovery key', () => {
    it('shows the Saved chip, the creation date without a time and a stroked button', async () => {
      const { loader, element } = await render();
      const section = element.querySelector('[aria-labelledby="security-recovery-key-title"]');

      expect(section?.textContent).toContain('Saved');
      expect(section?.textContent).toMatch(/Created\s+Dec 1, 2026(?!,)/u);
      expect(section?.querySelector('time')?.getAttribute('datetime')).toBe('2026-12-01T12:12:00Z');
      expect(section?.textContent).not.toContain("You haven't confirmed");
      expect(
        await (
          await (await button(loader, 'Generate new key')).host()
        ).hasClass('mat-mdc-outlined-button'),
      ).toBe(true);
    });

    it('shows the reminder, the Not confirmed chip and a flat button when unconfirmed', async () => {
      const { loader, element } = await render({
        summary: {
          name: 'Ana',
          email: 'ana@example.test',
          totpEnabled: false,
          recoveryKeyCreatedAt: '2026-12-01T12:12:00Z',
          recoveryKeyAcknowledged: false,
        },
      });
      const section = element.querySelector('[aria-labelledby="security-recovery-key-title"]');

      expect(section?.textContent).toContain('Not confirmed');
      expect(section?.textContent).toContain(
        "You haven't confirmed that you saved your recovery key. Generate a new one and keep it somewhere safe.",
      );
      expect(
        await (
          await (await button(loader, 'Generate new key')).host()
        ).hasClass('mat-mdc-unelevated-button'),
      ).toBe(true);
    });

    it('omits the creation time when there is none', async () => {
      const { element } = await render({
        summary: {
          name: 'Ana',
          email: 'ana@example.test',
          totpEnabled: false,
          recoveryKeyCreatedAt: null,
          recoveryKeyAcknowledged: true,
        },
      });

      expect(
        element.querySelector('[aria-labelledby="security-recovery-key-title"] time'),
      ).toBeNull();
    });

    it('refreshes and focuses the button when the dialog changed the key', async () => {
      refresh.mockClear();
      regenerate.mockResolvedValue(true);
      const { loader } = await render();

      await (await button(loader, 'Generate new key')).click();

      expect(regenerate).toHaveBeenCalledOnce();
      expect(refresh).toHaveBeenCalledOnce();
      expect(await (await button(loader, 'Generate new key')).isFocused()).toBe(true);
    });

    it('does not refresh when the dialog was dismissed', async () => {
      refresh.mockClear();
      regenerate.mockResolvedValue(false);
      const { loader } = await render();

      await (await button(loader, 'Generate new key')).click();

      expect(refresh).not.toHaveBeenCalled();
    });
  });

  describe('sessions', () => {
    it('lists the sessions with browser, system and times, marking this device', async () => {
      const { element } = await render();

      const rows = Array.from(element.querySelectorAll('li'));

      expect(rows).toHaveLength(2);
      expect(rows[0].textContent).toContain('Chrome on macOS');
      expect(rows[0].textContent).toContain('This device');
      expect(rows[0].textContent).toContain('Last used just now');
      expect(rows[0].querySelector('button')).toBeNull();
      expect(rows[1].textContent).toContain('Safari on iOS');
      expect(rows[1].textContent).toMatch(/Signed in\s+Dec 1, 2026/u);
      expect(rows[1].textContent).toMatch(/Last used\s+Dec 1, 2026/u);
      expect(rows[1].textContent).not.toContain('This device');
    });

    it('shows the times without seconds', async () => {
      const { element } = await render();

      const text = Array.from(element.querySelectorAll('li time')).map((time) => time.textContent);

      expect(text).toHaveLength(3);
      for (const value of text) {
        expect(value).toMatch(/^[A-Z][a-z]{2} \d{1,2}, 2026, \d{1,2}:\d{2}\s[AP]M$/u);
      }
    });

    it('moves the focus to the Devices heading after ending a session', async () => {
      const { loader, element } = await render();

      await (await loader.getHarness(MatButtonHarness.with({ text: 'End' }))).click();

      expect(document.activeElement).toBe(element.querySelector('#security-devices-title'));
    });

    it('moves the focus to the Devices heading after ending the other sessions', async () => {
      const { loader, element } = await render();

      await (await button(loader, 'End other sessions')).click();

      expect(document.activeElement).toBe(element.querySelector('#security-devices-title'));
    });

    it('ends another session with a button named after it', async () => {
      const { loader, element } = await render();

      const end = await loader.getHarness(MatButtonHarness.with({ text: 'End' }));
      await end.click();

      expect(element.querySelector('li button')?.getAttribute('aria-label')).toBe(
        'End session: Safari on iOS',
      );
      expect(endSession).toHaveBeenCalledExactlyOnceWith('other');
    });

    it('ends the other sessions', async () => {
      endOtherSessions.mockClear();
      const { loader } = await render();

      await (await button(loader, 'End other sessions')).click();

      expect(endOtherSessions).toHaveBeenCalledOnce();
    });

    it('cannot end other sessions when there are none', async () => {
      endOtherSessions.mockClear();
      const { loader } = await render({ sessions: [current] });

      const endOthers = await button(loader, 'End other sessions');
      await endOthers.click();

      expect(await endOthers.isDisabled()).toBe(true);
      expect(endOtherSessions).not.toHaveBeenCalled();
    });

    it('disables the actions while one is running', async () => {
      const { loader } = await render({ pending: 'other' });

      expect(await (await button(loader, 'End other sessions')).isDisabled()).toBe(true);
      expect(await (await button(loader, 'End')).isDisabled()).toBe(true);
      expect(await (await button(loader, 'Sign out')).isDisabled()).toBe(true);
    });

    it('confirms through a status region', async () => {
      const { element } = await render({ result: { kind: 'sessionEnded' } });

      expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe('Session ended.');
    });

    it('confirms ending the other sessions', async () => {
      const { element } = await render({ result: { kind: 'otherSessionsEnded' } });

      expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe(
        'Other sessions ended.',
      );
    });

    it('shows the problem when an action failed', async () => {
      const { element } = await render({
        result: { kind: 'failed', problemCode: 'rateLimit.unavailable' },
      });

      expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe(
        'The service is unavailable right now. Try again soon.',
      );
    });

    it('keeps an empty status region ready to announce', async () => {
      const { element } = await render();

      expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe('');
    });
  });

  describe('sign out', () => {
    it('opens the sign-in page after signing out', async () => {
      signOut.mockResolvedValue(true);
      const { loader, navigate } = await render();

      await (await button(loader, 'Sign out')).click();

      expect(navigate).toHaveBeenCalledExactlyOnceWith(['/sign-in']);
    });

    it('stays on the page when signing out failed', async () => {
      signOut.mockResolvedValue(false);
      const { loader, navigate } = await render();

      await (await button(loader, 'Sign out')).click();

      expect(navigate).not.toHaveBeenCalled();
    });
  });

  it('switches language through the preference', async () => {
    const { loader } = await render();

    const select = await loader.getHarness(MatSelectHarness);
    await select.clickOptions({ text: 'Español' });

    expect(switchLanguage).toHaveBeenCalledWith('es');
  });

  describe('worst-case data', () => {
    const longName =
      'Aleksandra Wiśniewska-Kowalczyk de la Santísima Trinidad y Montenegro Ferreira';
    const longEmail = 'bartholomew.fitzgerald.the.third@northwind-industries-holdings.example.com';

    it('wraps a long name and an unbreakable e-mail address instead of overflowing', async () => {
      const { element } = await render({
        summary: { name: longName, email: longEmail, totpEnabled: false },
      });

      const [name, email] = Array.from(element.querySelectorAll('header p'));

      expect(name.textContent).toBe(longName);
      expect(name.classList.contains('break-words')).toBe(true);
      expect(email.textContent).toBe(longEmail);
      expect(email.classList.contains('break-all')).toBe(true);
    });

    it('describes sessions the User-Agent could not identify', async () => {
      const { element } = await render({
        sessions: [
          { ...current, browser: 'Unknown', operatingSystem: 'Unknown' },
          { ...other, browser: 'Unknown', operatingSystem: 'Linux' },
          { ...other, id: 'third', browser: 'Opera', operatingSystem: 'Unknown' },
        ],
      });

      const labels = Array.from(element.querySelectorAll('li > div > p:first-child')).map((label) =>
        label.textContent.trim(),
      );

      expect(labels).toEqual(['Unknown device', 'Unknown browser on Linux', 'Opera']);
    });

    it('lists the hundred sessions the server returns at most, each with its own End button', async () => {
      const sessions = [
        current,
        ...Array.from({ length: 99 }, (_, index) => ({
          ...other,
          id: `session-${String(index)}`,
          browser: 'Samsung Internet',
          operatingSystem: 'Android',
        })),
      ];
      const { element } = await render({ sessions });

      expect(element.querySelectorAll('li')).toHaveLength(100);
      expect(element.querySelectorAll('li button')).toHaveLength(99);
    });
  });
});
