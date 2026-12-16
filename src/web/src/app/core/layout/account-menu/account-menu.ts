import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { MatMenuModule } from '@angular/material/menu';
import { MatSnackBar } from '@angular/material/snack-bar';
import { RouterLink } from '@angular/router';

import { accountPhotoUrl } from '../../../shared/account-photo/account-photo-url';
import { Avatar } from '../../../shared/avatar/avatar';
import { Icon } from '../../../shared/icon/icon';
import { SignOut } from '../../auth/sign-out';
import { problemMessage } from '../../http/problem-messages';
import { CurrentAccount } from '../../session/current-account';

@Component({
  imports: [Avatar, Icon, MatMenuModule, RouterLink],
  selector: 'app-account-menu',
  templateUrl: './account-menu.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'flex' },
})
export class AccountMenu {
  private readonly signOutSession = inject(SignOut);
  private readonly snackBar = inject(MatSnackBar);

  protected readonly account = inject(CurrentAccount);
  protected readonly signingOut = this.signOutSession.pending;
  protected readonly photoUrl = computed(() => {
    const accountId = this.account.accountId();

    return accountId === null ? null : accountPhotoUrl(accountId, this.account.photoVersion());
  });

  protected readonly identity = computed(() =>
    [this.account.name(), this.account.email()].filter((value) => value !== null).join(', '),
  );

  protected async signOut(): Promise<void> {
    const outcome = await this.signOutSession.run();

    if (outcome.kind === 'failed') {
      this.snackBar.open(
        problemMessage(outcome.problemCode),
        $localize`:@@shell.accountMenu.dismiss:Dismiss`,
      );
    }
  }
}
