import { existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const webDirectory = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const brandDirectory = resolve(webDirectory, '..', '..', 'brand');
const productConfigPath = resolve(webDirectory, '..', '..', 'product.json');
const generatedFilePath = resolve(webDirectory, 'src/app/core/brand/product-name.generated.ts');
const indexHtmlPath = resolve(webDirectory, 'src/index.html');
const stagedBrandDirectory = resolve(webDirectory, '.brand');

const spaceRunPattern = / +/g;
const allowedCharactersPattern = /^[A-Za-z0-9 _-]+$/;
const wordSeparatorPattern = /[\s\-_]+/;
const camelBoundaryPattern = /(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])/;
const asciiLetterStartPattern = /^[A-Za-z]/;
const titleTagPattern = /<title>[^<]*<\/title>/;

function capitalizeWord(word) {
  return word[0].toUpperCase() + word.slice(1).toLowerCase();
}

function createProductNameVariants(rawName) {
  if (typeof rawName !== 'string') {
    throw new Error('Product name must be a string.');
  }

  if (rawName.trim().length === 0) {
    throw new Error('Product name must not be empty.');
  }

  if (!allowedCharactersPattern.test(rawName)) {
    throw new Error(
      'Product name may only contain ASCII letters, digits, spaces, hyphens, and underscores.',
    );
  }

  const display = rawName.trim().replace(spaceRunPattern, ' ');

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

function escapeHtml(text) {
  return text
    .replaceAll('&', '&amp;')
    .replaceAll('<', '&lt;')
    .replaceAll('>', '&gt;')
    .replaceAll('"', '&quot;')
    .replaceAll("'", '&#39;');
}

function formatGeneratedModule(variants) {
  return [
    'export interface ProductNameVariants {',
    '  readonly display: string;',
    '  readonly lower: string;',
    '  readonly upper: string;',
    '  readonly title: string;',
    '  readonly snakeCase: string;',
    '  readonly kebabCase: string;',
    '  readonly pascalCase: string;',
    '}',
    '',
    'export const PRODUCT_NAME: ProductNameVariants = {',
    `  display: '${variants.display}',`,
    `  lower: '${variants.lower}',`,
    `  upper: '${variants.upper}',`,
    `  title: '${variants.title}',`,
    `  snakeCase: '${variants.snakeCase}',`,
    `  kebabCase: '${variants.kebabCase}',`,
    `  pascalCase: '${variants.pascalCase}',`,
    '} as const;',
    '',
  ].join('\n');
}

function renderIndexHtml(currentHtml, displayName) {
  if (!titleTagPattern.test(currentHtml)) {
    throw new Error(`Could not locate <title> tag in ${indexHtmlPath}.`);
  }

  return currentHtml.replace(titleTagPattern, `<title>${escapeHtml(displayName)}</title>`);
}

function writeTextIfChanged(filePath, expectedContent) {
  if (existsSync(filePath) && readFileSync(filePath, 'utf8') === expectedContent) {
    return;
  }

  mkdirSync(dirname(filePath), { recursive: true });
  writeFileSync(filePath, expectedContent, 'utf8');
}

function copyFileIfChanged(sourcePath, destinationPath) {
  const sourceBytes = readFileSync(sourcePath);

  if (existsSync(destinationPath) && readFileSync(destinationPath).equals(sourceBytes)) {
    return;
  }

  mkdirSync(dirname(destinationPath), { recursive: true });
  writeFileSync(destinationPath, sourceBytes);
}

function main(argv) {
  let checkOnly = false;

  for (const argument of argv) {
    if (argument === '--check') {
      checkOnly = true;
    } else {
      throw new Error(`Unknown argument: ${argument}. Expected no arguments or --check.`);
    }
  }

  if (!existsSync(productConfigPath)) {
    throw new Error(`Missing brand configuration file: ${productConfigPath}`);
  }

  const parsedConfig = JSON.parse(readFileSync(productConfigPath, 'utf8'));
  const variants = createProductNameVariants(parsedConfig?.name);

  const logoPairs = [
    {
      source: resolve(brandDirectory, `${variants.kebabCase}-logo-light.svg`),
      destination: resolve(stagedBrandDirectory, 'logo-light.svg'),
    },
    {
      source: resolve(brandDirectory, `${variants.kebabCase}-logo-dark.svg`),
      destination: resolve(stagedBrandDirectory, 'logo-dark.svg'),
    },
  ];

  const missingLogos = logoPairs.filter((pair) => !existsSync(pair.source));
  if (missingLogos.length > 0) {
    const missingList = missingLogos.map((pair) => pair.source).join(', ');
    throw new Error(`Missing brand logo SVG(s): ${missingList}`);
  }

  const expectedGenerated = formatGeneratedModule(variants);
  const currentIndexHtml = readFileSync(indexHtmlPath, 'utf8');
  const expectedIndexHtml = renderIndexHtml(currentIndexHtml, variants.display);

  if (checkOnly) {
    const driftedFiles = [];

    if (
      !existsSync(generatedFilePath) ||
      readFileSync(generatedFilePath, 'utf8') !== expectedGenerated
    ) {
      driftedFiles.push('src/app/core/brand/product-name.generated.ts');
    }

    if (currentIndexHtml !== expectedIndexHtml) {
      driftedFiles.push('src/index.html');
    }

    if (driftedFiles.length > 0) {
      throw new Error(
        `Brand files are out of sync with product.json (${driftedFiles.join(', ')}). Run "npm run brand:sync" in src/web.`,
      );
    }

    return;
  }

  writeTextIfChanged(generatedFilePath, expectedGenerated);
  writeTextIfChanged(indexHtmlPath, expectedIndexHtml);

  for (const pair of logoPairs) {
    copyFileIfChanged(pair.source, pair.destination);
  }
}

try {
  main(process.argv.slice(2));
} catch (error) {
  console.error(error instanceof Error ? error.message : String(error));
  process.exitCode = 1;
}
