import { inject, Injectable } from '@angular/core';
import { MatSnackBar } from '@angular/material/snack-bar';
import { firstValueFrom } from 'rxjs';

import { AccountService } from '../../api/generated/account/account.service';
import { Appearance, AppearanceChoice } from '../appearance/appearance';
import { failureOutcomeOf } from '../http/failure-outcome';
import { problemMessage } from '../http/problem-messages';

@Injectable({ providedIn: 'root' })
export class AccountAppearance {
  private readonly api = inject(AccountService);
  private readonly appearance = inject(Appearance);
  private readonly snackBar = inject(MatSnackBar);

  private confirmed: AppearanceChoice = 'System';
  private waiting = 0;
  private queue: Promise<unknown> = Promise.resolve();

  save(choice: AppearanceChoice, previous: AppearanceChoice): Promise<boolean> {
    if (this.waiting === 0) {
      this.confirmed = previous;
    }

    this.waiting++;

    const saving = this.queue.then(() => this.send(choice));
    this.queue = saving;

    return saving;
  }

  private async send(choice: AppearanceChoice): Promise<boolean> {
    try {
      await firstValueFrom(this.api.changeAppearance({ appearance: choice }));
      this.confirmed = choice;

      return true;
    } catch (error) {
      this.restore(choice);
      this.notifyFailure(error);

      return false;
    } finally {
      this.waiting--;
    }
  }

  private restore(failed: AppearanceChoice): void {
    if (this.appearance.choice() === failed) {
      this.appearance.select(this.confirmed);
    }
  }

  private notifyFailure(error: unknown): void {
    const outcome = failureOutcomeOf(error);

    this.snackBar.open(
      problemMessage(outcome.kind === 'failed' ? outcome.problemCode : 'problem.generic'),
      $localize`:@@shell.accountMenu.dismiss:Dismiss`,
    );
  }
}
