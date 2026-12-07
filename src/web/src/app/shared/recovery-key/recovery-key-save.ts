import { ChangeDetectionStrategy, Component, input, output, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';

import { RecoveryKeyDisplay } from './recovery-key-display';

@Component({
  imports: [MatButtonModule, MatCheckboxModule, RecoveryKeyDisplay],
  selector: 'app-recovery-key-save',
  templateUrl: './recovery-key-save.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'flex flex-col gap-4' },
})
export class RecoveryKeySave {
  readonly recoveryKey = input.required<string | null>();
  readonly failure = input<string | null>(null);
  readonly submitting = input(false);
  readonly continued = output();

  protected readonly saved = signal(false);
}
