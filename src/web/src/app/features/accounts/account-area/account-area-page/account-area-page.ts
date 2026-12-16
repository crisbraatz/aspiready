import { ChangeDetectionStrategy, Component } from '@angular/core';
import { MatTabsModule } from '@angular/material/tabs';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';

import { ShellPage } from '../../../../shared/shell-page/shell-page';

@Component({
  imports: [MatTabsModule, RouterLink, RouterLinkActive, RouterOutlet, ShellPage],
  selector: 'app-account-area-page',
  templateUrl: './account-area-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'block' },
})
export class AccountAreaPage {}
