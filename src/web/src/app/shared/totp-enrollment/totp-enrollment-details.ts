import { Clipboard } from '@angular/cdk/clipboard';
import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';

import { TotpEnrollmentResponse } from '../../api/generated/model';

@Component({
  imports: [MatButtonModule],
  selector: 'app-totp-enrollment-details',
  templateUrl: './totp-enrollment-details.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'flex flex-col gap-4 md:flex-row md:items-start' },
})
export class TotpEnrollmentDetails {
  private readonly clipboard = inject(Clipboard);

  readonly enrollment = input.required<TotpEnrollmentResponse>();

  protected readonly copied = signal(false);
  protected readonly keyGroups = computed(() =>
    this.enrollment()
      .manualKey.split(' ')
      .filter((group) => group !== ''),
  );

  protected copyKey(): void {
    const key = this.keyGroups().join('');

    if (key !== '' && this.clipboard.copy(key)) {
      this.copied.set(true);
    }
  }
}
