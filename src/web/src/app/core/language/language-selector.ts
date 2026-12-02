import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  LOCALE_ID,
  output,
} from '@angular/core';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatSelectModule } from '@angular/material/select';

import { LanguageCode, languageCodes, toLanguageCode } from './language-code';

export type LanguageMode = 'single' | 'multi';

interface LanguageOption {
  readonly code: LanguageCode;
  readonly name: string;
}

@Component({
  imports: [MatFormFieldModule, MatSelectModule],
  selector: 'app-language-selector',
  templateUrl: './language-selector.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LanguageSelector {
  private readonly localeId = inject(LOCALE_ID);

  readonly mode = input<LanguageMode>('multi');
  readonly hidden = input(false);
  readonly languageChange = output<LanguageCode>();

  protected readonly visible = computed(() => this.mode() === 'multi' && !this.hidden());
  protected readonly current = computed(() => toLanguageCode(this.localeId));
  protected readonly options: readonly LanguageOption[] = languageCodes.map((code) => ({
    code,
    name: languageName(code),
  }));

  protected selectLanguage(code: LanguageCode): void {
    if (code === this.current()) {
      return;
    }

    this.languageChange.emit(code);
  }
}

function languageName(code: LanguageCode): string {
  switch (code) {
    case 'en':
      return $localize`:@@common.language.en:English`;
    case 'pt-BR':
      return $localize`:@@common.language.ptBR:Português (Brasil)`;
    case 'es':
      return $localize`:@@common.language.es:Español`;
  }
}
