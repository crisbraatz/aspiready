import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';

import { Icon } from '../../../shared/icon/icon';

@Component({
  imports: [Icon],
  selector: 'app-top-bar',
  templateUrl: './top-bar.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'block shrink-0' },
})
export class TopBar {
  readonly showMenuButton = input(false);
  readonly menuExpanded = input(false);
  readonly menuRequested = output();
}
