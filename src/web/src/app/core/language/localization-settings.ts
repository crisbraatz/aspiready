import { rxResource } from '@angular/core/rxjs-interop';
import { computed, inject, Injectable } from '@angular/core';

import { LocalizationService } from '../../api/generated';
import { LanguageMode } from './language-selector';

@Injectable({ providedIn: 'root' })
export class LocalizationSettings {
  private readonly localization = inject(LocalizationService);

  readonly settings = rxResource({
    stream: () => this.localization.getLocalizationSettings(),
  });

  readonly mode = computed<LanguageMode>(() =>
    this.settings.value()?.mode === 'multi' ? 'multi' : 'single',
  );
}
