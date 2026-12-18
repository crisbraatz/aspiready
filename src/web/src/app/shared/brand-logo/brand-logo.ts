import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';

import { Appearance } from '../../core/appearance/appearance';
import { PRODUCT_NAME } from '../../core/brand/product-name';

@Component({
  selector: 'app-brand-logo',
  templateUrl: './brand-logo.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'block' },
})
export class BrandLogo {
  private readonly appearance = inject(Appearance);

  protected readonly productName = PRODUCT_NAME.display;
  protected readonly source = computed(() =>
    this.appearance.effective() === 'dark' ? 'brand/logo-dark.svg' : 'brand/logo-light.svg',
  );
}
