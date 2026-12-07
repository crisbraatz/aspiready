import { TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { of } from 'rxjs';
import { describe, expect, it, vi } from 'vitest';

import { RecoveryKeyDialogs } from './recovery-key-dialogs';
import { RegenerateRecoveryKeyDialog } from './regenerate-recovery-key-dialog/regenerate-recovery-key-dialog';

describe('RecoveryKeyDialogs', () => {
  const open = vi.fn();

  function setUp(result: boolean | undefined): RecoveryKeyDialogs {
    open.mockReturnValue({ afterClosed: () => of(result) });
    TestBed.configureTestingModule({ providers: [{ provide: MatDialog, useValue: { open } }] });

    return TestBed.inject(RecoveryKeyDialogs);
  }

  it('opens the regeneration dialog at 480 px with the slow motion duration', async () => {
    const dialogs = setUp(true);

    await dialogs.regenerate();

    expect(open).toHaveBeenCalledExactlyOnceWith(
      RegenerateRecoveryKeyDialog,
      expect.objectContaining({
        width: '480px',
        maxWidth: 'calc(100vw - 32px)',
        enterAnimationDuration: 280,
        exitAnimationDuration: 280,
        autoFocus: 'first-heading',
      }),
    );
  });

  it('reports that a new key was created', async () => {
    expect(await setUp(true).regenerate()).toBe(true);
  });

  it.each([false, undefined])(
    'reports no change when the dialog closed with %s',
    async (result) => {
      expect(await setUp(result).regenerate()).toBe(false);
    },
  );
});
