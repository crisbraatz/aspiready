import { inject, Injectable } from '@angular/core';
import { MatDialog, MatDialogConfig } from '@angular/material/dialog';
import { firstValueFrom } from 'rxjs';

import { DisableTotpDialog } from './disable-totp-dialog/disable-totp-dialog';
import { EnableTotpDialog } from './enable-totp-dialog/enable-totp-dialog';

function dialogConfig(): MatDialogConfig<null> {
  return Object.assign(new MatDialogConfig<null>(), {
    width: '480px',
    maxWidth: 'calc(100vw - 32px)',
    enterAnimationDuration: 280,
    exitAnimationDuration: 280,
    autoFocus: 'first-heading',
  });
}

@Injectable({ providedIn: 'root' })
export class TotpDialogs {
  private readonly dialog = inject(MatDialog);

  async enable(): Promise<boolean> {
    const changed = await firstValueFrom(
      this.dialog
        .open<EnableTotpDialog, null, boolean>(EnableTotpDialog, dialogConfig())
        .afterClosed(),
    );

    return changed === true;
  }

  async disable(): Promise<boolean> {
    const changed = await firstValueFrom(
      this.dialog
        .open<DisableTotpDialog, null, boolean>(DisableTotpDialog, dialogConfig())
        .afterClosed(),
    );

    return changed === true;
  }
}
