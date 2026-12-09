import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { RouterLink } from '@angular/router';

export type PlatformSection = 'organizations' | 'accounts';

@Component({
  imports: [MatButtonModule, RouterLink],
  selector: 'app-platform-header',
  templateUrl: './platform-header.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'flex flex-col gap-3' },
})
export class PlatformHeader {
  readonly section = input.required<PlatformSection>();

  protected readonly links = [
    {
      section: 'organizations',
      path: '/platform/organizations',
      label: $localize`:@@platform.header.organizations:Organizations`,
    },
    {
      section: 'accounts',
      path: '/platform/accounts',
      label: $localize`:@@platform.header.accounts:Accounts`,
    },
  ] as const;
}
