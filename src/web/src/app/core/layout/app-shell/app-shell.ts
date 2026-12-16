import { ChangeDetectionStrategy, Component } from '@angular/core';

import { AppearanceToggle } from '../../../shared/appearance-toggle/appearance-toggle';
import { AccountMenu } from '../account-menu/account-menu';
import { OrganizationSwitcher } from '../organization-switcher/organization-switcher';
import { ShellFrame } from '../shell-frame/shell-frame';

@Component({
  imports: [AccountMenu, AppearanceToggle, OrganizationSwitcher, ShellFrame],
  selector: 'app-shell',
  templateUrl: './app-shell.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'block' },
})
export class AppShell {}
