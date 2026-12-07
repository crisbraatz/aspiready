import { ComponentType } from '@angular/cdk/portal';
import { MatDialog, MatDialogConfig } from '@angular/material/dialog';
import { firstValueFrom } from 'rxjs';

export function securityDialogConfig(): MatDialogConfig<null> {
  return Object.assign(new MatDialogConfig<null>(), {
    width: '480px',
    maxWidth: 'calc(100vw - 32px)',
    enterAnimationDuration: 280,
    exitAnimationDuration: 280,
    autoFocus: 'first-heading',
  });
}

export async function openSecurityDialog<T>(
  dialog: MatDialog,
  component: ComponentType<T>,
): Promise<boolean> {
  const changed = await firstValueFrom(
    dialog.open<T, null, boolean>(component, securityDialogConfig()).afterClosed(),
  );

  return changed === true;
}
