import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';

import { LanguageCode } from '../../core/language/language-code';
import { LanguageMode, LanguageSelector } from '../../core/language/language-selector';
import { AppearanceToggle } from '../appearance-toggle/appearance-toggle';

@Component({
  imports: [AppearanceToggle, LanguageSelector],
  selector: 'app-signed-out-controls',
  templateUrl: './signed-out-controls.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'flex flex-wrap items-center justify-center gap-3' },
})
export class SignedOutControls {
  readonly mode = input<LanguageMode>('multi');
  readonly languageChange = output<LanguageCode>();
}
