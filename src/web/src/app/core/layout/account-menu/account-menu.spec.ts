import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MatMenuHarness } from '@angular/material/menu/testing';
import { MatSnackBar } from '@angular/material/snack-bar';
import { provideRouter } from '@angular/router';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import { SignOut, SignOutOutcome } from '../../auth/sign-out';
import { CurrentAccount } from '../../session/current-account';
import { AccountMenu } from './account-menu';

function fail(message: string): never {
  throw new Error(message);
}

function signOutItem(panel: HTMLElement): HTMLButtonElement {
  return (
    panel.querySelector<HTMLButtonElement>('button[role="menuitem"]') ??
    fail('The account menu did not open.')
  );
}

describe('AccountMenu', () => {
  const run = vi.fn<() => Promise<SignOutOutcome>>();
  const open = vi.fn();
  const pending = signal(false);
  const isPlatformAdministrator = signal(false);
  const photoVersion = signal<string | null>(null);

  beforeEach(() => {
    run.mockReset();
    run.mockResolvedValue({ kind: 'signedOut' });
    open.mockReset();
    pending.set(false);
    isPlatformAdministrator.set(false);
    photoVersion.set(null);
  });

  async function render(): Promise<{ element: HTMLElement; loader: HarnessLoader }> {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: SignOut, useValue: { run, pending } },
        { provide: MatSnackBar, useValue: { open } },
        {
          provide: CurrentAccount,
          useValue: {
            name: signal('Ada Lovelace'),
            email: signal('ada@example.com'),
            accountId: signal('account-1'),
            photoVersion,
            isPlatformAdministrator,
          },
        },
      ],
    });
    const fixture = TestBed.createComponent(AccountMenu);
    await fixture.whenStable();

    return {
      element: fixture.nativeElement as HTMLElement,
      loader: TestbedHarnessEnvironment.loader(fixture),
    };
  }

  async function openMenu(loader: HarnessLoader): Promise<HTMLElement> {
    const menu = await loader.getHarness(MatMenuHarness);
    await menu.open();

    return (
      document.querySelector<HTMLElement>('.mat-mdc-menu-panel') ??
      fail('The account menu did not open.')
    );
  }

  function entries(panel: HTMLElement): string[] {
    return Array.from(panel.querySelectorAll('[role="menuitem"]')).map((item) =>
      item.textContent.trim(),
    );
  }

  it('shows the initials in the avatar and names the button', async () => {
    const { element } = await render();
    const button = element.querySelector('button');

    expect(button?.getAttribute('aria-label')).toBe('Account menu');
    expect(button?.querySelector('[data-initials]')?.getAttribute('data-initials')).toBe('AL');
  });

  it('describes the button with the name and e-mail', async () => {
    const { element } = await render();
    const button = element.querySelector('button');
    const description = element.querySelector(`#${button?.getAttribute('aria-describedby') ?? ''}`);

    expect(description?.textContent.trim()).toBe('Ada Lovelace, ada@example.com');
  });

  it('shows the photo when the account has one', async () => {
    photoVersion.set('v2');
    const { element } = await render();

    expect(element.querySelector('img')?.getAttribute('src')).toBe(
      '/api/accounts/account-1/photo?v=v2',
    );
  });

  it('shows the name and the e-mail with the full text available', async () => {
    const { loader } = await render();
    const panel = await openMenu(loader);

    expect(panel.textContent).toContain('Ada Lovelace');
    expect(panel.querySelector('[title="ada@example.com"]')?.textContent).toBe('ada@example.com');
  });

  it('lists Profile, Preferences, Security and Sign out for everyone', async () => {
    const { loader } = await render();
    const panel = await openMenu(loader);

    expect(entries(panel)).toEqual(['Profile', 'Preferences', 'Security', 'Sign out']);
    expect(
      Array.from(panel.querySelectorAll('a')).map((link) => link.getAttribute('href')),
    ).toEqual(['/account/profile', '/account/preferences', '/account/security']);
  });

  it('adds Platform administration for platform administrators only', async () => {
    isPlatformAdministrator.set(true);
    const { loader } = await render();
    const panel = await openMenu(loader);

    expect(entries(panel)).toEqual([
      'Profile',
      'Preferences',
      'Security',
      'Platform administration',
      'Sign out',
    ]);
    expect(panel.querySelector('a[href="/platform/organizations"]')).not.toBeNull();
  });

  it('signs out', async () => {
    const { loader } = await render();
    const panel = await openMenu(loader);

    signOutItem(panel).click();

    expect(run).toHaveBeenCalledTimes(1);
    expect(open).not.toHaveBeenCalled();
  });

  it('says so when signing out fails', async () => {
    run.mockResolvedValue({ kind: 'failed', problemCode: 'problem.generic' });
    const { loader } = await render();
    const panel = await openMenu(loader);

    signOutItem(panel).click();
    await vi.waitFor(() => {
      expect(open).toHaveBeenCalledWith('Something went wrong. Try again.', 'Dismiss');
    });
  });

  it('disables Sign out while it is running', async () => {
    pending.set(true);
    const { loader } = await render();
    const panel = await openMenu(loader);

    expect(panel.querySelector('button[role="menuitem"]')?.hasAttribute('disabled')).toBe(true);
  });
});
