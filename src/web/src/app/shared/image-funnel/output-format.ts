import { ImageKind } from './image-kind';
import { lossyQuality } from './image-limits';

export type OutputFormat = 'image/png' | 'image/jpeg' | 'image/webp';

export function outputFormatFor(kind: ImageKind, webpEncodable: boolean): OutputFormat {
  switch (kind) {
    case 'jpeg':
    case 'other':
      return 'image/jpeg';
    case 'webp':
      return webpEncodable ? 'image/webp' : 'image/png';
    case 'png':
    case 'gif':
    case 'bmp':
    case 'svg':
      return 'image/png';
  }
}

export function encodingQuality(type: OutputFormat): number | undefined {
  return type === 'image/png' ? undefined : lossyQuality;
}
