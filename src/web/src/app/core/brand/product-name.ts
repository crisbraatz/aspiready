import { PRODUCT_NAME, type ProductNameVariants } from './product-name.generated';

export { PRODUCT_NAME, type ProductNameVariants };

const spaceRunPattern = / +/g;
const allowedCharactersPattern = /^[A-Za-z0-9 _-]+$/;
const wordSeparatorPattern = /[\s\-_]+/;
const camelBoundaryPattern = /(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])/;
const asciiLetterStartPattern = /^[A-Za-z]/;

function capitalizeWord(word: string): string {
  return word[0].toUpperCase() + word.slice(1).toLowerCase();
}

export function createProductNameVariants(name: string): ProductNameVariants {
  if (name.trim().length === 0) {
    throw new Error('Product name must not be empty.');
  }

  if (!allowedCharactersPattern.test(name)) {
    throw new Error(
      'Product name may only contain ASCII letters, digits, spaces, hyphens, and underscores.',
    );
  }

  const display = name.trim().replace(spaceRunPattern, ' ');

  const words = display
    .split(wordSeparatorPattern)
    .filter((segment) => segment.length > 0)
    .flatMap((segment) => segment.split(camelBoundaryPattern))
    .filter((word) => word.length > 0);

  if (words.length === 0 || !asciiLetterStartPattern.test(display)) {
    throw new Error('Product name must start with an ASCII letter.');
  }

  const lowerWords = words.map((word) => word.toLowerCase());
  const titleWords = words.map(capitalizeWord);

  return {
    display,
    lower: display.toLowerCase(),
    upper: display.toUpperCase(),
    title: titleWords.join(' '),
    snakeCase: lowerWords.join('_'),
    kebabCase: lowerWords.join('-'),
    pascalCase: titleWords.join(''),
  };
}
