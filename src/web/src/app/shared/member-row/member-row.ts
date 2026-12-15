import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { RouterLink } from '@angular/router';

import { accountPhotoUrl } from '../account-photo/account-photo-url';
import { Avatar } from '../avatar/avatar';
import { Icon } from '../icon/icon';
import { MemberRowData } from './member-row-data';

@Component({
  imports: [Avatar, Icon, RouterLink],
  selector: 'app-member-row',
  templateUrl: './member-row.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'block' },
})
export class MemberRow {
  readonly member = input.required<MemberRowData>();

  protected readonly photoUrl = computed(() =>
    accountPhotoUrl(this.member().accountId, this.member().photoVersion),
  );
}
