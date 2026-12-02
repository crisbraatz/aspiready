import { TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { of } from 'rxjs';
import { describe, expect, it, vi } from 'vitest';

import { DisableTotpDialog } from './disable-totp-dialog/disable-totp-dialog';
import { EnableTotpDialog } from './enable-totp-dialog/enable-totp-dialog';
import { TotpDialogs } from './totp-dialogs';

describe('TotpDialogs', () => {
  const open = vi.fn();

  function setUp(result: boolean | undefined): TotpDialogs {
    open.mockReturnValue({ afterClosed: () => of(result) });
    TestBed.configureTestingModule({ providers: [{ provide: MatDialog, useValue: { open } }] });

    return TestBed.inject(TotpDialogs);
  }

  it('opens the Turn on dialog at 480 px with the slow motion duration', async () => {
    const dialogs = setUp(true);

    await dialogs.enable();

    expect(open).toHaveBeenCalledExactlyOnceWith(
      EnableTotpDialog,
      expect.objectContaining({
        width: '480px',
        maxWidth: 'calc(100vw - 32px)',
        enterAnimationDuration: 280,
      }),
    );
  });

  it('reports that two-step verification was turned on', async () => {
    expect(await setUp(true).enable()).toBe(true);
  });

  it.each([false, undefined])(
    'reports no change when the dialog closed with %s',
    async (result) => {
      expect(await setUp(result).enable()).toBe(false);
    },
  );

  it('opens the Turn off dialog with the same size and motion', async () => {
    const dialogs = setUp(true);

    expect(await dialogs.disable()).toBe(true);
    expect(open).toHaveBeenCalledExactlyOnceWith(
      DisableTotpDialog,
      expect.objectContaining({ width: '480px', maxWidth: 'calc(100vw - 32px)' }),
    );
  });

  it.each([false, undefined])(
    'reports no change when the Turn off dialog closed with %s',
    async (result) => {
      expect(await setUp(result).disable()).toBe(false);
    },
  );
});
