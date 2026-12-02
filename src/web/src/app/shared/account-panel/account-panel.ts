import { ChangeDetectionStrategy, Component } from '@angular/core';

@Component({
  selector: 'app-account-panel',
  templateUrl: './account-panel.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'block min-h-dvh' },
})
export class AccountPanel {}
