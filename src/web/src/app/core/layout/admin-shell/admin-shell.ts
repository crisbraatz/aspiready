import { ChangeDetectionStrategy, Component, inject, OnInit, signal } from '@angular/core';
import { RouterLink } from '@angular/router';

import { AppearanceToggle } from '../../../shared/appearance-toggle/appearance-toggle';
import { Icon } from '../../../shared/icon/icon';
import { SignedInDestination } from '../../navigation/signed-in-destination';
import { AccountMenu } from '../account-menu/account-menu';
import { ShellFrame } from '../shell-frame/shell-frame';

@Component({
  imports: [AccountMenu, AppearanceToggle, Icon, RouterLink, ShellFrame],
  selector: 'app-admin-shell',
  templateUrl: './admin-shell.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'block' },
})
export class AdminShell implements OnInit {
  private readonly destination = inject(SignedInDestination);

  protected readonly appHome = signal('/organizations');

  ngOnInit(): void {
    void this.loadAppHome();
  }

  private async loadAppHome(): Promise<void> {
    this.appHome.set(await this.destination.appHome());
  }
}
