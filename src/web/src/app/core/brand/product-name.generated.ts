export interface ProductNameVariants {
  readonly display: string;
  readonly lower: string;
  readonly upper: string;
  readonly title: string;
  readonly snakeCase: string;
  readonly kebabCase: string;
  readonly pascalCase: string;
}

export const PRODUCT_NAME: ProductNameVariants = {
  display: 'aspiready',
  lower: 'aspiready',
  upper: 'ASPIREADY',
  title: 'Aspiready',
  snakeCase: 'aspiready',
  kebabCase: 'aspiready',
  pascalCase: 'Aspiready',
} as const;
