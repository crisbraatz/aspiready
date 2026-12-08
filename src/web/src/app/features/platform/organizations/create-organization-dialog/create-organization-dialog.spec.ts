import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldHarness } from '@angular/material/form-field/testing';
import { MatInputHarness } from '@angular/material/input/testing';
import { describe, expect, it, vi } from 'vitest';

import { CreateOutcome, PlatformOrganizations } from '../platform-organizations';
import { CreateOrganizationDialog } from './create-organization-dialog';

describe('CreateOrganizationDialog', () => {
  const close = vi.fn<(result: boolean) => void>();
  const create = vi.fn<(name: string, email: string) => Promise<CreateOutcome>>();

  async function render(): Promise<{ loader: HarnessLoader; element: HTMLElement }> {
    TestBed.configureTestingModule({
      providers: [
        { provide: MatDialogRef, useValue: { close } },
        { provide: PlatformOrganizations, useValue: { create } },
      ],
    });
    const fixture = TestBed.createComponent(CreateOrganizationDialog);
    await fixture.whenStable();

    return {
      loader: TestbedHarnessEnvironment.loader(fixture),
      element: fixture.nativeElement as HTMLElement,
    };
  }

  async function fill(loader: HarnessLoader, name: string, email: string): Promise<void> {
    const [nameInput, emailInput] = await loader.getAllHarnesses(MatInputHarness);
    await nameInput.setValue(name);
    await emailInput.setValue(email);
  }

  async function submit(loader: HarnessLoader): Promise<void> {
    await (await loader.getHarness(MatButtonHarness.with({ text: 'Create' }))).click();
  }

  async function errors(loader: HarnessLoader): Promise<string[][]> {
    const fields = await loader.getAllHarnesses(MatFormFieldHarness);

    return Promise.all(fields.map((field) => field.getTextErrors()));
  }

  it('explains that the invitation follows the database', async () => {
    const { element } = await render();

    expect(element.querySelector('h2')?.textContent.trim()).toBe('Create organization');
    expect(element.textContent).toContain(
      "We'll e-mail an invitation as soon as the database is ready.",
    );
  });

  it('shows both field errors and does not send an empty form', async () => {
    const { loader } = await render();

    await submit(loader);

    expect(await errors(loader)).toEqual([
      ["Enter the organization's name."],
      ['Enter a valid e-mail address.'],
    ]);
    expect(create).not.toHaveBeenCalled();
  });

  it('rejects an address without a domain', async () => {
    const { loader } = await render();

    await fill(loader, 'Acme', 'ana');
    await submit(loader);

    expect(await errors(loader)).toEqual([[], ['Enter a valid e-mail address.']]);
    expect(create).not.toHaveBeenCalled();
  });

  it('creates the organization with the cleaned values and closes', async () => {
    create.mockResolvedValue({ kind: 'created' });
    const { loader } = await render();

    await fill(loader, '  Acme   Ltd ', ' ana@example.com ');
    await submit(loader);

    expect(create).toHaveBeenCalledExactlyOnceWith('Acme Ltd', 'ana@example.com');
    expect(close).toHaveBeenCalledWith(true);
  });

  it('announces that it is creating while the request runs', async () => {
    let finish: (outcome: CreateOutcome) => void = () => undefined;
    create.mockReturnValue(new Promise((resolve) => (finish = resolve)));
    const { loader, element } = await render();

    await fill(loader, 'Acme', 'ana@example.com');
    await submit(loader);

    expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe('Creating…');
    finish({ kind: 'created' });
  });

  it('shows a taken name on the name field', async () => {
    create.mockResolvedValue({ kind: 'nameRejected', problemCode: 'organization.name.taken' });
    const { loader } = await render();

    await fill(loader, 'Acme', 'ana@example.com');
    await submit(loader);

    expect(await errors(loader)).toEqual([
      ['That name is already in use. Choose another one.'],
      [],
    ]);
    expect(close).not.toHaveBeenCalledWith(true);
  });

  it('shows a rejected address on the e-mail field', async () => {
    create.mockResolvedValue({ kind: 'emailRejected' });
    const { loader } = await render();

    await fill(loader, 'Acme', 'ana@example.com');
    await submit(loader);

    expect(await errors(loader)).toEqual([[], ['Enter a valid e-mail address.']]);
  });

  it('shows the rate limit notice and keeps the button disabled', async () => {
    create.mockResolvedValue({ kind: 'rateLimited', retryAfterSeconds: 90 });
    const { loader, element } = await render();

    await fill(loader, 'Acme', 'ana@example.com');
    await submit(loader);

    expect(element.querySelector('app-rate-limit-notice')).not.toBeNull();
    expect(
      await (await loader.getHarness(MatButtonHarness.with({ text: 'Create' }))).isDisabled(),
    ).toBe(true);
  });

  it('shows another failure as an alert', async () => {
    create.mockResolvedValue({ kind: 'failed', problemCode: 'organization.multipleNotAllowed' });
    const { loader, element } = await render();

    await fill(loader, 'Acme', 'ana@example.com');
    await submit(loader);

    expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
      'This installation runs a single organization.',
    );
  });

  it('closes without creating when cancelled', async () => {
    const { loader } = await render();

    await (await loader.getHarness(MatButtonHarness.with({ text: 'Cancel' }))).click();

    expect(close).toHaveBeenCalledWith(false);
    expect(create).not.toHaveBeenCalled();
  });
});
