import { ComponentType } from '@angular/cdk/portal';
import { MatDialog } from '@angular/material/dialog';
import { firstValueFrom } from 'rxjs';

import { dialogConfig } from './dialog-config';

export async function openDialog<R>(
  dialog: MatDialog,
  component: ComponentType<unknown>,
  data: unknown = null,
): Promise<R | undefined> {
  return firstValueFrom(
    dialog.open<unknown, unknown, R>(component, dialogConfig(data)).afterClosed(),
  );
}
