import { ChangeDetectionStrategy, Component, input } from '@angular/core';

import { SupportContactsResponse } from '../../api/generated/model';

@Component({
  selector: 'app-support-contacts',
  templateUrl: './support-contacts.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'flex flex-col gap-4' },
})
export class SupportContacts {
  readonly contacts = input.required<SupportContactsResponse>();
}
