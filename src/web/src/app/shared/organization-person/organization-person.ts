import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

import { OrganizationPersonResponse } from '../../api/generated/model';
import { accountPhotoUrl } from '../account-photo/account-photo-url';
import { Avatar } from '../avatar/avatar';
import { Icon } from '../icon/icon';

@Component({
  imports: [Avatar, Icon],
  selector: 'app-organization-person',
  templateUrl: './organization-person.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'inline-flex min-w-0 items-center gap-2' },
})
export class OrganizationPerson {
  readonly person = input.required<OrganizationPersonResponse>();

  protected readonly active = computed(
    () => this.person().state === 'active' && this.person().accountId !== null,
  );
  protected readonly photoUrl = computed(() => {
    const { accountId, photoVersion } = this.person();

    return this.active() && accountId !== null ? accountPhotoUrl(accountId, photoVersion) : null;
  });
  protected readonly label = computed(() => {
    if (this.active()) {
      return this.person().name ?? '';
    }

    return this.person().state === 'deleted'
      ? $localize`:@@organizationPerson.deleted:Deleted account`
      : $localize`:@@organizationPerson.former:Former member`;
  });
}
