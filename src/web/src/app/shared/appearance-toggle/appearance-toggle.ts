import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';

import { AccountAppearance } from '../../core/account-preferences/account-appearance';
import { Appearance, AppearanceChoice } from '../../core/appearance/appearance';
import { Icon, IconName } from '../icon/icon';

const nextChoices: Readonly<Record<AppearanceChoice, AppearanceChoice>> = {
  System: 'Light',
  Light: 'Dark',
  Dark: 'System',
};

const icons: Readonly<Record<AppearanceChoice, IconName>> = {
  System: 'contrast',
  Light: 'lightMode',
  Dark: 'darkMode',
};

function choiceName(choice: AppearanceChoice): string {
  switch (choice) {
    case 'System':
      return $localize`:@@appearanceToggle.system:System`;
    case 'Light':
      return $localize`:@@appearanceToggle.light:Light`;
    case 'Dark':
      return $localize`:@@appearanceToggle.dark:Dark`;
  }
}

@Component({
  imports: [Icon],
  selector: 'app-appearance-toggle',
  templateUrl: './appearance-toggle.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'inline-flex' },
})
export class AppearanceToggle {
  private readonly appearance = inject(Appearance);
  private readonly accountAppearance = inject(AccountAppearance);

  readonly saveOnAccount = input(false);

  protected readonly icon = computed(() => icons[this.appearance.choice()]);
  protected readonly label = computed(() => {
    const current = choiceName(this.appearance.choice());
    const next = choiceName(nextChoices[this.appearance.choice()]);

    return $localize`:@@appearanceToggle.label:Appearance: ${current}:current:. Switch to ${next}:next:.`;
  });

  protected cycle(): void {
    const previous = this.appearance.choice();
    const next = nextChoices[previous];

    this.appearance.select(next);

    if (this.saveOnAccount()) {
      void this.accountAppearance.save(next, previous);
    }
  }
}
