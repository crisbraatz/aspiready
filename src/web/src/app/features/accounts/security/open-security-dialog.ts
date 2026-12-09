import { ComponentType } from '@angular/cdk/portal';
import { MatDialog } from '@angular/material/dialog';
import { firstValueFrom } from 'rxjs';

import { dialogConfig } from '../../../shared/dialog/dialog-config';

export async function openSecurityDialog<T>(
  dialog: MatDialog,
  component: ComponentType<T>,
  data: unknown = null,
): Promise<boolean> {
  const changed = await firstValueFrom(
    dialog.open<T, unknown, boolean>(component, dialogConfig(data)).afterClosed(),
  );

  return changed === true;
}
