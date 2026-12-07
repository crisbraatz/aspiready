import { inject, Injectable } from '@angular/core';
import { MatDialog } from '@angular/material/dialog';

import { DisableTotpDialog } from './disable-totp-dialog/disable-totp-dialog';
import { EnableTotpDialog } from './enable-totp-dialog/enable-totp-dialog';
import { openSecurityDialog } from './security-dialog-config';

@Injectable({ providedIn: 'root' })
export class TotpDialogs {
  private readonly dialog = inject(MatDialog);

  enable(): Promise<boolean> {
    return openSecurityDialog(this.dialog, EnableTotpDialog);
  }

  disable(): Promise<boolean> {
    return openSecurityDialog(this.dialog, DisableTotpDialog);
  }
}
