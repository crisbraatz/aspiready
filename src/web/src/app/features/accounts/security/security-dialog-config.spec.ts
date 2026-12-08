import { ComponentType } from '@angular/cdk/portal';
import { MatDialog } from '@angular/material/dialog';
import { of } from 'rxjs';
import { describe, expect, it, vi } from 'vitest';

import { openSecurityDialog, securityDialogConfig } from './security-dialog-config';

describe('securityDialogConfig', () => {
  it('sizes the dialog at 480 px with the slow motion duration and focuses the heading', () => {
    expect(securityDialogConfig()).toMatchObject({
      width: '480px',
      maxWidth: 'calc(100vw - 32px)',
      enterAnimationDuration: 280,
      exitAnimationDuration: 280,
      autoFocus: 'first-heading',
    });
  });

  it('returns a new configuration each time', () => {
    expect(securityDialogConfig()).not.toBe(securityDialogConfig());
  });

  describe('openSecurityDialog', () => {
    const exampleDialog = Symbol('dialog') as unknown as ComponentType<unknown>;

    function dialogClosingWith(result: boolean | undefined): {
      dialog: MatDialog;
      open: ReturnType<typeof vi.fn>;
    } {
      const open = vi.fn().mockReturnValue({ afterClosed: () => of(result) });

      return { dialog: { open } as unknown as MatDialog, open };
    }

    it('opens the component with the security configuration', async () => {
      const { dialog, open } = dialogClosingWith(true);

      await openSecurityDialog(dialog, exampleDialog);

      expect(open).toHaveBeenCalledExactlyOnceWith(
        exampleDialog,
        expect.objectContaining({ width: '480px', autoFocus: 'first-heading' }),
      );
    });

    it('passes the data to the dialog', async () => {
      const { dialog, open } = dialogClosingWith(true);

      await openSecurityDialog(dialog, exampleDialog, { organizationId: 'abc' });

      expect(open).toHaveBeenCalledExactlyOnceWith(
        exampleDialog,
        expect.objectContaining({ data: { organizationId: 'abc' } }),
      );
    });

    it('reports a change only when the dialog closed with true', async () => {
      expect(await openSecurityDialog(dialogClosingWith(true).dialog, exampleDialog)).toBe(true);
      expect(await openSecurityDialog(dialogClosingWith(false).dialog, exampleDialog)).toBe(false);
      expect(await openSecurityDialog(dialogClosingWith(undefined).dialog, exampleDialog)).toBe(
        false,
      );
    });
  });
});
