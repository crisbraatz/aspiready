import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  LOCALE_ID,
  output,
} from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatMenuModule } from '@angular/material/menu';
import { MatSelectModule } from '@angular/material/select';

import { Icon } from '../../shared/icon/icon';

import { LanguageCode, languageCodes, toLanguageCode } from './language-code';

export type LanguageMode = 'single' | 'multi';

export type LanguageVariant = 'field' | 'menu' | 'row';

interface LanguageOption {
  readonly code: LanguageCode;
  readonly name: string;
}

@Component({
  imports: [Icon, MatButtonModule, MatFormFieldModule, MatMenuModule, MatSelectModule],
  selector: 'app-language-selector',
  templateUrl: './language-selector.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LanguageSelector {
  private readonly localeId = inject(LOCALE_ID);

  readonly mode = input<LanguageMode>('multi');
  readonly hidden = input(false);
  readonly variant = input<LanguageVariant>('field');
  readonly languageChange = output<LanguageCode>();

  protected readonly visible = computed(() => this.mode() === 'multi' && !this.hidden());
  protected readonly current = computed(() => toLanguageCode(this.localeId));
  protected readonly currentName = computed(() => languageName(this.current()));
  protected readonly menuLabel = computed(() => {
    const name = this.currentName();

    return $localize`:@@common.language.menuLabel:Language: ${name}:name:`;
  });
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
