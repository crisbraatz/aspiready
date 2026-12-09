import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { RouterLink } from '@angular/router';

import { Avatar } from '../../../../shared/avatar/avatar';
import { Icon } from '../../../../shared/icon/icon';
import { MemberRowData } from '../member-row-data';

@Component({
  imports: [Avatar, Icon, RouterLink],
  selector: 'app-member-row',
  templateUrl: './member-row.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'block' },
})
export class MemberRow {
  readonly member = input.required<MemberRowData>();
}
