import { inject, Injectable } from '@angular/core';

import { GeneralRateLimit } from '../http/general-rate-limit';
import { CurrentAccount } from './current-account';
import { MyOrganizations } from './my-organizations';

@Injectable({ providedIn: 'root' })
export class SessionReset {
  private readonly currentAccount = inject(CurrentAccount);
  private readonly myOrganizations = inject(MyOrganizations);
  private readonly generalRateLimit = inject(GeneralRateLimit);

  clear(): void {
    this.currentAccount.clear();
    this.myOrganizations.clear();
    this.generalRateLimit.clear();
  }
}
