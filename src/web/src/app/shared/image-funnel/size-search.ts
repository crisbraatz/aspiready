import {
  fillTarget,
  gapTolerance,
  logoByteLimit,
  maximumEncodes,
  maximumLongSide,
  minimumLongSide,
  overshootMargin,
} from './image-limits';

export interface Encoded<T> {
  readonly size: number;
  readonly result: T;
}

interface Attempt {
  readonly scale: number;
  readonly size: number;
}

const lowestFraction = 0.1;
const highestFraction = 0.9;

export async function searchFittingScale<T>(
  longSide: number,
  encode: (scale: number) => Promise<Encoded<T>>,
): Promise<T | null> {
  const minimumScale = Math.min(1, minimumLongSide / longSide);
  let fit: (Attempt & { readonly result: T }) | null = null;
  let over: Attempt | null = null;
  let scale = Math.min(1, maximumLongSide / longSide);

  for (let encodes = 1; encodes <= maximumEncodes; encodes++) {
    const encoded = await encode(scale);

    if (encoded.size <= logoByteLimit) {
      fit = { scale, size: encoded.size, result: encoded.result };
    } else {
      over = { scale, size: encoded.size };
    }

    const next = nextScale(fit, over, minimumScale);

    if (next === null) {
      break;
    }

    scale = next;
  }

  return fit?.result ?? null;
}

function nextScale(fit: Attempt | null, over: Attempt | null, minimumScale: number): number | null {
  if (fit === null) {
    return over === null || over.scale <= minimumScale ? null : shrunkScale(over, minimumScale);
  }

  if (over === null || isGoodEnough(fit, over)) {
    return null;
  }

  return interpolatedScale(fit, over);
}

function isGoodEnough(fit: Attempt, over: Attempt): boolean {
  return (
    fit.size >= logoByteLimit * fillTarget || (over.scale - fit.scale) / over.scale < gapTolerance
  );
}

function shrunkScale(over: Attempt, minimumScale: number): number {
  const estimate = over.scale * Math.sqrt(logoByteLimit / over.size) * overshootMargin;

  return Math.max(estimate, minimumScale);
}

function interpolatedScale(fit: Attempt, over: Attempt): number {
  const position = Math.log(logoByteLimit / fit.size) / Math.log(over.size / fit.size);
  const fraction = Math.min(highestFraction, Math.max(lowestFraction, position));

  return fit.scale + fraction * (over.scale - fit.scale);
}
