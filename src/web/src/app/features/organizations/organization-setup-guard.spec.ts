import { TestBed } from '@angular/core/testing';
import { provideRouter, Router, UrlTree } from '@angular/router';
import { describe, expect, it, vi } from 'vitest';

import { MyOrganizationResponse } from '../../api/generated/model';
import { organizationSetupGuard } from './organization-setup-guard';
import { Organizations } from './organizations';

describe('organizationSetupGuard', () => {
  const organization: MyOrganizationResponse = {
    organizationId: '0193-b',
    name: null,
    status: 'needsConfiguration',
    logoVersion: null,
    needsConfiguration: true,
    ready: true,
    role: 'administrator',
  };

  async function run(pending: MyOrganizationResponse | null): Promise<boolean | UrlTree> {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        {
          provide: Organizations,
          useValue: { findNeedingConfiguration: () => Promise.resolve(pending) },
        },
      ],
    });

    return TestBed.runInInjectionContext(async () => {
      const result = await organizationSetupGuard(
        TestBed.inject(Router).routerState.snapshot.root,
        TestBed.inject(Router).routerState.snapshot,
      );

      return result as boolean | UrlTree;
    });
  }

  it('lets the person through when nothing needs configuration', async () => {
    expect(await run(null)).toBe(true);
  });

  it('sends the person to the configuration of the organization that needs it', async () => {
    const result = await run(organization);

    expect(result instanceof UrlTree && TestBed.inject(Router).serializeUrl(result)).toBe(
      '/organizations/0193-b/configure',
    );
  });

  it('asks the service for the oldest ready organization only once per navigation', async () => {
    const find = vi.fn(() => Promise.resolve(null));
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: Organizations, useValue: { findNeedingConfiguration: find } },
      ],
    });

    await TestBed.runInInjectionContext(() =>
      organizationSetupGuard(
        TestBed.inject(Router).routerState.snapshot.root,
        TestBed.inject(Router).routerState.snapshot,
      ),
    );

    expect(find).toHaveBeenCalledOnce();
  });
});
