import { MatDialogConfig } from '@angular/material/dialog';

export function dialogConfig<D = null>(data: D | null = null): MatDialogConfig<D | null> {
  return Object.assign(new MatDialogConfig<D | null>(), {
    width: '480px',
    maxWidth: 'calc(100vw - 32px)',
    enterAnimationDuration: 280,
    exitAnimationDuration: 280,
    autoFocus: 'first-heading',
    data,
  });
}
