import { ComponentType } from '@angular/cdk/portal';
import { MatDialog, MatDialogConfig } from '@angular/material/dialog';
import { firstValueFrom } from 'rxjs';

export function securityDialogConfig<D = null>(data: D | null = null): MatDialogConfig<D | null> {
  return Object.assign(new MatDialogConfig<D | null>(), {
    width: '480px',
    maxWidth: 'calc(100vw - 32px)',
    enterAnimationDuration: 280,
    exitAnimationDuration: 280,
    autoFocus: 'first-heading',
    data,
  });
}

export async function openSecurityDialog<T>(
  dialog: MatDialog,
  component: ComponentType<T>,
  data: unknown = null,
): Promise<boolean> {
  const changed = await firstValueFrom(
    dialog.open<T, unknown, boolean>(component, securityDialogConfig(data)).afterClosed(),
  );

  return changed === true;
}
