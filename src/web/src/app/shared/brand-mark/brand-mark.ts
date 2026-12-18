import { ChangeDetectionStrategy, Component } from '@angular/core';

import { PRODUCT_NAME } from '../../core/brand/product-name';

@Component({
  selector: 'app-brand-mark',
  templateUrl: './brand-mark.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'inline-flex shrink-0' },
})
export class BrandMark {
  protected readonly productName = PRODUCT_NAME.display;
}
