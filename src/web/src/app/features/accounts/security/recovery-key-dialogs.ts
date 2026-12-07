import { inject, Injectable } from '@angular/core';
import { MatDialog } from '@angular/material/dialog';

import { RegenerateRecoveryKeyDialog } from './regenerate-recovery-key-dialog/regenerate-recovery-key-dialog';
import { openSecurityDialog } from './security-dialog-config';

@Injectable({ providedIn: 'root' })
export class RecoveryKeyDialogs {
  private readonly dialog = inject(MatDialog);

  regenerate(): Promise<boolean> {
    return openSecurityDialog(this.dialog, RegenerateRecoveryKeyDialog);
  }
}
