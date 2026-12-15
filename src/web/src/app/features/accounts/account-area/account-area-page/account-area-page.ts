import { ChangeDetectionStrategy, Component } from '@angular/core';
import { MatTabsModule } from '@angular/material/tabs';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';

import { BrandLogo } from '../../../../shared/brand-logo/brand-logo';

@Component({
  imports: [BrandLogo, MatTabsModule, RouterLink, RouterLinkActive, RouterOutlet],
  selector: 'app-account-area-page',
  templateUrl: './account-area-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'block min-h-dvh' },
})
export class AccountAreaPage {}
