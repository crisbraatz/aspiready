import { ComponentType } from '@angular/cdk/portal';
import { MatDialog } from '@angular/material/dialog';
import { firstValueFrom } from 'rxjs';

import { securityDialogConfig } from '../../accounts/security/security-dialog-config';

export async function openMembersDialog<R>(
  dialog: MatDialog,
  component: ComponentType<unknown>,
  data: unknown = null,
): Promise<R | undefined> {
  return firstValueFrom(
    dialog.open<unknown, unknown, R>(component, securityDialogConfig(data)).afterClosed(),
  );
}
