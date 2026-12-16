import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { describe, expect, it, vi } from 'vitest';

import { NoteDeleteOutcome, Notes } from '../notes';
import { DeleteNoteDialog } from './delete-note-dialog';
import { DeleteNoteDialogData } from './delete-note-dialog-data';

describe('DeleteNoteDialog', () => {
  const close = vi.fn<(result?: unknown) => void>();
  const remove = vi.fn<Notes['remove']>();

  async function render(
    authorIsTold = false,
  ): Promise<{ loader: HarnessLoader; element: HTMLElement }> {
    const data: DeleteNoteDialogData = {
      organizationId: 'org-1',
      noteId: 'n1',
      title: 'Quarterly planning',
      authorIsTold,
    };
    TestBed.configureTestingModule({
      providers: [
        { provide: MatDialogRef, useValue: { close } },
        { provide: MAT_DIALOG_DATA, useValue: data },
        { provide: Notes, useValue: { remove } },
      ],
    });
    const fixture = TestBed.createComponent(DeleteNoteDialog);
    await fixture.whenStable();

    return {
      loader: TestbedHarnessEnvironment.loader(fixture),
      element: fixture.nativeElement as HTMLElement,
    };
  }

  async function confirm(loader: HarnessLoader, outcome: NoteDeleteOutcome): Promise<void> {
    remove.mockResolvedValue(outcome);
    await (await loader.getHarness(MatButtonHarness.with({ text: 'Delete' }))).click();
  }

  it('names the note and says its history keeps only who deleted it', async () => {
    const { element } = await render();

    expect(element.querySelector('h2')?.textContent.trim()).toBe('Delete this note?');
    expect(element.textContent).toContain('“Quarterly planning” will be deleted permanently.');
    expect(element.textContent).toContain('Its history keeps only who deleted it and when.');
    expect(element.textContent).not.toContain('told by e-mail');
  });

  it('tells an administrator that the author will be told by e-mail', async () => {
    const { element } = await render(true);

    expect(element.textContent).toContain(
      'The author will be told by e-mail that an administrator deleted it.',
    );
  });

  it('closes without deleting on Cancel', async () => {
    const { loader } = await render();

    await (await loader.getHarness(MatButtonHarness.with({ text: 'Cancel' }))).click();

    expect(close).toHaveBeenCalledWith();
    expect(remove).not.toHaveBeenCalled();
  });

  it.each(['deleted', 'noteGone', 'lostAccess'] as const)('closes as %s', async (kind) => {
    const { loader } = await render();

    await confirm(loader, { kind });

    expect(remove).toHaveBeenCalledWith('org-1', 'n1');
    expect(close).toHaveBeenCalledWith({ kind });
  });

  it('shows the problem and stays open when the delete fails', async () => {
    const { loader, element } = await render();

    await confirm(loader, { kind: 'failed', problemCode: 'authorization.forbidden' });

    expect(element.querySelector('[role="alert"]')?.textContent).toContain(
      "You don't have permission to do this.",
    );
  });

  it('says the organization data is unavailable', async () => {
    const { loader, element } = await render();

    await confirm(loader, { kind: 'unavailable' });

    expect(element.querySelector('[role="alert"]')?.textContent).toContain(
      "The organization's data is temporarily unavailable.",
    );
  });

  it('shows the rate limit notice and disables Delete while it counts down', async () => {
    const { loader, element } = await render();

    await confirm(loader, { kind: 'rateLimited', retryAfterSeconds: 90 });

    expect(element.querySelector('app-rate-limit-notice')).not.toBeNull();
    expect(
      await (await loader.getHarness(MatButtonHarness.with({ text: 'Delete' }))).isDisabled(),
    ).toBe(true);
  });
});
