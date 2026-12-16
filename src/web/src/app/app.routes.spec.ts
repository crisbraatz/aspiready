import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Route, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { describe, expect, it } from 'vitest';

import { routes } from './app.routes';

@Component({ template: '<h1>Organizations stub</h1>' })
class OrganizationsStub {}

@Component({ template: '<h1>Account stub</h1>' })
class AccountStub {}

function shellRoute(): Route {
  const shell = routes.find((route) => route.path === '' && route.loadComponent !== undefined);

  if (shell === undefined) {
    throw new Error('The app shell route is missing.');
  }

  return shell;
}

function withStubbedAreas(shell: Route): Route {
  const stubs: Readonly<Record<string, Route[]>> = {
    organizations: [{ path: '', component: OrganizationsStub }],
    account: [{ path: '', component: AccountStub }],
  };

  return {
    ...shell,
    children: shell.children?.map((child) => ({
      path: child.path,
      loadChildren: () => Promise.resolve(stubs[child.path ?? ''] ?? []),
    })),
  };
}

describe('app routes', () => {
  it('lazy loads the shell on a pathless route whose children are lazy areas', async () => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([withStubbedAreas(shellRoute())]),
      ],
    });
    const harness = await RouterTestingHarness.create();

    await harness.navigateByUrl('/account');
    await harness.fixture.whenStable();

    const main = harness.routeNativeElement?.querySelector('main#main-content');

    expect(TestBed.inject(Router).url).toBe('/account');
    expect(main?.textContent).toContain('Account stub');

    await harness.navigateByUrl('/organizations');
    await harness.fixture.whenStable();

    expect(main?.textContent).toContain('Organizations stub');
  });

  it('puts the organizations and account areas under the shell', () => {
    expect(shellRoute().children?.map((child) => child.path)).toEqual(['organizations', 'account']);
  });

  it('keeps organization configuration outside the shell and ahead of it', () => {
    const paths = routes.map((route) => route.path);

    expect(paths.indexOf('organizations/:organizationId/configure')).toBeGreaterThanOrEqual(0);
    expect(paths.indexOf('organizations/:organizationId/configure')).toBeLessThan(
      routes.indexOf(shellRoute()),
    );
  });

  it.each(['sign-in', 'recovery', 'invitation', 'platform'])(
    'keeps %s outside the shell',
    (path) => {
      expect(routes.some((route) => route.path === path)).toBe(true);
      expect(shellRoute().children?.some((child) => child.path === path)).toBe(false);
    },
  );

  it('sends unknown addresses to the home route', () => {
    expect(routes.at(-1)).toEqual({ path: '**', redirectTo: '' });
  });
});
