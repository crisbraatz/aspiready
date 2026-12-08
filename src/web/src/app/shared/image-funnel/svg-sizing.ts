import { vectorLongSide } from './image-limits';

export interface SizedSvg {
  readonly markup: string;
  readonly width: number;
  readonly height: number;
}

interface Size {
  readonly width: number;
  readonly height: number;
}

const svgNamespace = 'http://www.w3.org/2000/svg';
const defaultSize: Size = { width: 300, height: 150 };
const absoluteLength = /^\s*(\d+(?:\.\d+)?)(?:px)?\s*$/u;

export function sizeSvg(text: string): SizedSvg | null {
  const document = new DOMParser().parseFromString(text, 'image/svg+xml');
  const root = document.documentElement;

  if (
    document.querySelector('parsererror') !== null ||
    root.localName !== 'svg' ||
    root.namespaceURI !== svgNamespace
  ) {
    return null;
  }

  const intrinsic = intrinsicSizeOf(root);
  const factor = vectorLongSide / Math.max(intrinsic.width, intrinsic.height);
  const width = Math.max(1, Math.round(intrinsic.width * factor));
  const height = Math.max(1, Math.round(intrinsic.height * factor));

  if (!root.hasAttribute('viewBox')) {
    root.setAttribute('viewBox', `0 0 ${String(intrinsic.width)} ${String(intrinsic.height)}`);
  }

  root.setAttribute('width', String(width));
  root.setAttribute('height', String(height));

  return { markup: new XMLSerializer().serializeToString(document), width, height };
}

function intrinsicSizeOf(root: Element): Size {
  return viewBoxSizeOf(root) ?? declaredSizeOf(root) ?? defaultSize;
}

function viewBoxSizeOf(root: Element): Size | null {
  const numbers = (root.getAttribute('viewBox') ?? '')
    .split(/[\s,]+/u)
    .filter((part) => part !== '')
    .map(Number);
  const [, , width, height] = numbers;

  return numbers.length === 4 && isPositive(width) && isPositive(height) ? { width, height } : null;
}

function declaredSizeOf(root: Element): Size | null {
  const width = absoluteLengthOf(root.getAttribute('width'));
  const height = absoluteLengthOf(root.getAttribute('height'));

  return isPositive(width) && isPositive(height) ? { width, height } : null;
}

function absoluteLengthOf(value: string | null): number {
  const match = absoluteLength.exec(value ?? '');

  return match === null ? Number.NaN : Number(match[1]);
}

function isPositive(value: number | undefined): value is number {
  return value !== undefined && Number.isFinite(value) && value > 0;
}
