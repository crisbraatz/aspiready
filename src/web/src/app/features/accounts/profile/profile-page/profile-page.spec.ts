import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldHarness } from '@angular/material/form-field/testing';
import { MatInputHarness } from '@angular/material/input/testing';
import { of } from 'rxjs';
import { beforeEach, describe, expect, it, type Mock, vi } from 'vitest';

import { ProfileResponse } from '../../../../api/generated/model';
import { CurrentAccount } from '../../../../core/session/current-account';
import { ImageFunnel } from '../../../../shared/image-funnel/image-funnel';
import { ChangeEmailDialog } from '../change-email-dialog/change-email-dialog';
import { DeleteAccountDialog } from '../delete-account-dialog/delete-account-dialog';
import { ChangeNameOutcome, PhotoOutcome, Profile, ProfileLoad } from '../profile';
import { ProfilePage } from './profile-page';

const profile: ProfileResponse = {
  accountId: '0193',
  name: 'Ana Souza',
  email: 'ana@example.test',
  photoVersion: null,
  language: 'en',
  appearance: 'System',
  version: 3,
};

describe('ProfilePage', () => {
  let load: Mock<() => Promise<ProfileLoad>>;
  let changeName: Mock<(name: string, version: number | string) => Promise<ChangeNameOutcome>>;
  let uploadPhoto: Mock<(photo: Blob, version: number | string) => Promise<PhotoOutcome>>;
  let removePhoto: Mock<(version: number | string) => Promise<PhotoOutcome>>;
  let reloadAccount: Mock<() => Promise<void>>;
  let openEmailDialog: Mock<(component: unknown) => { afterClosed: () => unknown }>;
  const processed = {
    blob: new Blob([new Uint8Array([1, 2, 3])], { type: 'image/png' }),
    width: 10,
    height: 10,
    type: 'image/png',
  };

  beforeEach(() => {
    load = vi.fn(() => Promise.resolve({ kind: 'loaded', profile }));
    changeName = vi.fn(() => Promise.resolve({ kind: 'changed' }));
    uploadPhoto = vi.fn(() => Promise.resolve({ kind: 'saved' }));
    removePhoto = vi.fn(() => Promise.resolve({ kind: 'saved' }));
    openEmailDialog = vi.fn(() => ({ afterClosed: () => of(true) }));
    reloadAccount = vi.fn(() => Promise.resolve());
  });

  async function render(): Promise<{ element: HTMLElement; loader: HarnessLoader }> {
    TestBed.configureTestingModule({
      providers: [
        { provide: Profile, useValue: { load, changeName, uploadPhoto, removePhoto } },
        { provide: CurrentAccount, useValue: { reload: reloadAccount } },
        { provide: MatDialog, useValue: { open: openEmailDialog } },
        { provide: ImageFunnel, useValue: { process: vi.fn(() => Promise.resolve(processed)) } },
      ],
    });
    const fixture = TestBed.createComponent(ProfilePage);
    await fixture.whenStable();
    await fixture.whenStable();

    return {
      element: fixture.nativeElement as HTMLElement,
      loader: TestbedHarnessEnvironment.loader(fixture),
    };
  }

  async function pickPhoto(element: HTMLElement): Promise<void> {
    const input = element.querySelector<HTMLInputElement>('input[type="file"]');

    if (input === null) {
      throw new Error('The file input is missing.');
    }

    Object.defineProperty(input, 'files', {
      value: [new File([new Uint8Array([9])], 'me.png')],
      configurable: true,
    });
    input.dispatchEvent(new Event('change'));
    await vi.waitFor(() => {
      expect(uploadPhoto).toHaveBeenCalled();
    });
  }

  async function save(loader: HarnessLoader, value?: string): Promise<void> {
    if (value !== undefined) {
      await (await loader.getHarness(MatInputHarness)).setValue(value);
    }

    await (await loader.getHarness(MatButtonHarness.with({ text: 'Save' }))).click();
  }

  it('shows the identity card with the name field and the read-only e-mail', async () => {
    const { element, loader } = await render();

    expect(element.querySelector('h2')?.textContent.trim()).toBe('Identity');
    expect(await (await loader.getHarness(MatInputHarness)).getValue()).toBe('Ana Souza');
    expect(element.querySelector('dd')?.textContent.trim()).toBe('ana@example.test');
    expect(element.querySelector('app-avatar [data-initials]')?.getAttribute('data-initials')).toBe(
      'AS',
    );
  });

  it('opens the e-mail change dialog from the Change e-mail button', async () => {
    const { loader } = await render();

    await (await loader.getHarness(MatButtonHarness.with({ text: 'Change e-mail' }))).click();

    expect(openEmailDialog).toHaveBeenCalledExactlyOnceWith(
      ChangeEmailDialog,
      expect.objectContaining({ width: '480px' }),
    );
  });

  it('ends with the danger card, apart from the identity card', async () => {
    const { element } = await render();

    const sections = Array.from(element.querySelectorAll('section'));
    const danger = sections.at(-1);

    expect(sections).toHaveLength(2);
    expect(danger?.querySelector('h2')?.textContent.trim()).toBe('Delete account');
    expect(danger?.querySelector('h2')?.classList).toContain('text-error');
    expect(danger?.textContent).toContain("This can't be undone.");
    expect(danger?.querySelector('button')?.className).toContain('--mat-sys-error');
    expect(sections[0].className).not.toContain('error');
  });

  it('opens the deletion dialog with the loaded e-mail from the Delete account button', async () => {
    const { loader } = await render();

    await (await loader.getHarness(MatButtonHarness.with({ text: 'Delete account' }))).click();

    expect(openEmailDialog).toHaveBeenCalledExactlyOnceWith(
      DeleteAccountDialog,
      expect.objectContaining({ width: '480px', data: { email: 'ana@example.test' } }),
    );
    expect(load).toHaveBeenCalledOnce();
  });

  it('reloads the profile and announces the change after the e-mail was changed', async () => {
    load.mockResolvedValueOnce({ kind: 'loaded', profile }).mockResolvedValueOnce({
      kind: 'loaded',
      profile: { ...profile, email: 'new@example.test', version: 4 },
    });
    const { element, loader } = await render();

    await (await loader.getHarness(MatButtonHarness.with({ text: 'Change e-mail' }))).click();

    await vi.waitFor(() => {
      expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe('E-mail changed.');
    });
    expect(load).toHaveBeenCalledTimes(2);
    expect(reloadAccount).toHaveBeenCalledOnce();
    expect(element.querySelector('dd')?.textContent.trim()).toBe('new@example.test');
  });

  it('changes nothing when the dialog closes without a change', async () => {
    openEmailDialog.mockReturnValue({ afterClosed: () => of(false) });
    const { element, loader } = await render();

    await (await loader.getHarness(MatButtonHarness.with({ text: 'Change e-mail' }))).click();

    expect(load).toHaveBeenCalledOnce();
    expect(reloadAccount).not.toHaveBeenCalled();
    expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe('');
  });

  it('saves the cleaned name with the loaded version and confirms in a status region', async () => {
    load.mockResolvedValueOnce({ kind: 'loaded', profile }).mockResolvedValueOnce({
      kind: 'loaded',
      profile: { ...profile, name: 'Ana Maria', version: 4 },
    });
    const { element, loader } = await render();

    await save(loader, '  Ana   Maria ');

    expect(changeName).toHaveBeenCalledExactlyOnceWith('Ana Maria', 3);
    expect(load).toHaveBeenCalledTimes(2);
    expect(reloadAccount).toHaveBeenCalledOnce();
    expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe('Name saved.');
    expect(await (await loader.getHarness(MatInputHarness)).getValue()).toBe('Ana Maria');
  });

  it('announces that it is saving while the change runs', async () => {
    let finish: (outcome: ChangeNameOutcome) => void = () => undefined;
    changeName.mockReturnValue(new Promise((resolve) => (finish = resolve)));
    const { element, loader } = await render();

    await save(loader, 'Ana Maria');

    expect(
      Array.from(element.querySelectorAll('[role="status"]')).map((status) =>
        status.textContent.trim(),
      ),
    ).toContain('Saving…');
    finish({ kind: 'changed' });
  });

  it('shows errors only after the name was submitted and does not call the service', async () => {
    const { loader } = await render();
    await (await loader.getHarness(MatInputHarness)).setValue('   ');
    const field = await loader.getHarness(MatFormFieldHarness);

    expect(await field.getTextErrors()).toEqual([]);
    await save(loader);

    expect(await field.getTextErrors()).toEqual(['Enter your name.']);
    expect(changeName).not.toHaveBeenCalled();
  });

  it('clears an earlier confirmation when the name is refused', async () => {
    const { element, loader } = await render();
    await pickPhoto(element);
    await vi.waitFor(() => {
      expect(element.textContent).toContain('Photo saved.');
    });

    await save(loader, '   ');

    expect(element.textContent).not.toContain('Photo saved.');
  });

  it('refuses a name longer than 100 characters on the field', async () => {
    const { loader } = await render();

    await save(loader, 'a'.repeat(101));

    const field = await loader.getHarness(MatFormFieldHarness);
    expect(await field.getTextErrors()).toEqual(['Use 100 characters or fewer.']);
    expect(changeName).not.toHaveBeenCalled();
  });

  it('shows the field error the server returned', async () => {
    changeName.mockResolvedValue({ kind: 'nameRejected', problemCode: 'account.name.tooLong' });
    const { loader } = await render();

    await save(loader, 'Ana');

    const field = await loader.getHarness(MatFormFieldHarness);
    expect(await field.getTextErrors()).toEqual(['Use 100 characters or fewer.']);
  });

  it('reloads the latest profile and explains a change made elsewhere', async () => {
    changeName.mockResolvedValue({ kind: 'versionMismatch' });
    load.mockResolvedValueOnce({ kind: 'loaded', profile }).mockResolvedValueOnce({
      kind: 'loaded',
      profile: { ...profile, name: 'Renamed elsewhere', version: 4 },
    });
    const { element, loader } = await render();

    await save(loader, 'Mine');

    expect(await (await loader.getHarness(MatInputHarness)).getValue()).toBe('Renamed elsewhere');
    expect(element.querySelector('[role="alert"]')?.textContent).toContain(
      'Your profile changed in another tab',
    );
  });

  it('shows the rate-limit notice when the change is limited', async () => {
    changeName.mockResolvedValue({ kind: 'rateLimited', retryAfterSeconds: 60 });
    const { element, loader } = await render();

    await save(loader, 'Ana Maria');

    expect(element.querySelector('app-rate-limit-notice')?.textContent).toContain(
      'Too many attempts',
    );
  });

  it('shows another failure in an alert', async () => {
    changeName.mockResolvedValue({ kind: 'failed', problemCode: 'rateLimit.unavailable' });
    const { element, loader } = await render();

    await save(loader, 'Ana Maria');

    expect(element.querySelector('[role="alert"]')?.textContent.trim()).toBe(
      'The service is unavailable right now. Try again soon.',
    );
  });

  it('shows a progress bar while loading', async () => {
    load.mockReturnValue(new Promise(() => undefined));
    const { element } = await render();

    expect(element.querySelector('mat-progress-bar')).not.toBeNull();
  });

  it('offers to try again when loading fails', async () => {
    load.mockResolvedValueOnce({ kind: 'failed' });
    const { element, loader } = await render();
    expect(element.querySelector('h2')?.textContent.trim()).toBe("We can't load your profile");

    await (await loader.getHarness(MatButtonHarness.with({ text: 'Try again' }))).click();

    expect(element.querySelector('h2')?.textContent.trim()).toBe('Identity');
  });

  it('shows the initials when there is no photo and the stored photo when there is one', async () => {
    const withoutPhoto = await render();

    expect(withoutPhoto.element.querySelector('app-photo-picker img')).toBeNull();
    expect(
      withoutPhoto.element
        .querySelector('app-avatar [data-initials]')
        ?.getAttribute('data-initials'),
    ).toBe('AS');

    TestBed.resetTestingModule();
    load.mockResolvedValue({ kind: 'loaded', profile: { ...profile, photoVersion: 'abc' } });
    const withPhoto = await render();

    expect(withPhoto.element.querySelector('app-photo-picker img')?.getAttribute('src')).toBe(
      '/api/accounts/0193/photo?v=abc',
    );
  });

  it('uploads the chosen photo with the loaded version and announces it', async () => {
    load.mockResolvedValueOnce({ kind: 'loaded', profile }).mockResolvedValueOnce({
      kind: 'loaded',
      profile: { ...profile, photoVersion: 'new', version: 4 },
    });
    const { element } = await render();

    await pickPhoto(element);
    await vi.waitFor(() => {
      expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe('Photo saved.');
    });

    expect(uploadPhoto).toHaveBeenCalledExactlyOnceWith(processed.blob, 3);
    expect(load).toHaveBeenCalledTimes(2);
    expect(reloadAccount).toHaveBeenCalledOnce();
    expect(element.querySelector('app-photo-picker img')?.getAttribute('src')).toBe(
      '/api/accounts/0193/photo?v=new',
    );
  });

  it('removes the photo with the loaded version and announces it', async () => {
    load.mockResolvedValueOnce({ kind: 'loaded', profile: { ...profile, photoVersion: 'abc' } });
    load.mockResolvedValueOnce({ kind: 'loaded', profile: { ...profile, version: 4 } });
    const { element, loader } = await render();

    await (await loader.getHarness(MatButtonHarness.with({ text: 'Remove' }))).click();

    expect(removePhoto).toHaveBeenCalledExactlyOnceWith(3);
    expect(reloadAccount).toHaveBeenCalledOnce();
    expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe('Photo removed.');
    expect(element.querySelector('app-photo-picker img')).toBeNull();
  });

  it('shows a rejected photo in the picker and goes back to the stored photo', async () => {
    uploadPhoto.mockResolvedValue({ kind: 'failed', problemCode: 'account.photo.tooLarge' });
    const { element } = await render();

    await pickPhoto(element);
    await vi.waitFor(() => {
      expect(element.querySelector('app-photo-picker [role="alert"]')?.textContent.trim()).toBe(
        'That image is too large. Choose a smaller one.',
      );
    });

    expect(element.querySelector('app-photo-picker img')).toBeNull();
  });

  it('reloads the latest profile and explains a photo change made elsewhere', async () => {
    uploadPhoto.mockResolvedValue({ kind: 'versionMismatch' });
    load.mockResolvedValueOnce({ kind: 'loaded', profile }).mockResolvedValueOnce({
      kind: 'loaded',
      profile: { ...profile, name: 'Renamed elsewhere', version: 4 },
    });
    const { element, loader } = await render();

    await pickPhoto(element);
    await vi.waitFor(() => {
      expect(element.querySelector('[role="alert"]')?.textContent).toContain(
        'Your profile changed in another tab',
      );
    });

    expect(await (await loader.getHarness(MatInputHarness)).getValue()).toBe('Renamed elsewhere');
  });

  it('shows the rate-limit notice when the photo change is limited', async () => {
    uploadPhoto.mockResolvedValue({ kind: 'rateLimited', retryAfterSeconds: 60 });
    const { element } = await render();

    await pickPhoto(element);
    await vi.waitFor(() => {
      expect(element.querySelector('app-photo-picker app-rate-limit-notice')).not.toBeNull();
    });
  });
});
