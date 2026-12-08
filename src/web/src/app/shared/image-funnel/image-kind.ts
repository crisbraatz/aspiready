export type ImageKind = 'png' | 'jpeg' | 'webp' | 'gif' | 'bmp' | 'svg' | 'other';

const pngSignature = [0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a];
const jpegSignature = [0xff, 0xd8, 0xff];
const gifSignature = [0x47, 0x49, 0x46, 0x38];
const bmpSignature = [0x42, 0x4d];
const riffSignature = [0x52, 0x49, 0x46, 0x46];
const webpSignature = [0x57, 0x45, 0x42, 0x50];
const svgMediaType = 'image/svg+xml';
const svgOpenings = ['<svg', '<?xml', '<!'];

export const sniffLength = 512;

export function sniffImageKind(head: Uint8Array, declaredType: string): ImageKind {
  if (startsWith(head, pngSignature, 0)) {
    return 'png';
  }

  if (startsWith(head, jpegSignature, 0)) {
    return 'jpeg';
  }

  if (startsWith(head, gifSignature, 0)) {
    return 'gif';
  }

  if (startsWith(head, riffSignature, 0) && startsWith(head, webpSignature, 8)) {
    return 'webp';
  }

  if (startsWith(head, bmpSignature, 0)) {
    return 'bmp';
  }

  return declaredType === svgMediaType || looksLikeSvg(head) ? 'svg' : 'other';
}

function startsWith(head: Uint8Array, signature: readonly number[], offset: number): boolean {
  return signature.every((byte, index) => head[offset + index] === byte);
}

function looksLikeSvg(head: Uint8Array): boolean {
  const text = new TextDecoder().decode(head).trimStart();

  return svgOpenings.some((opening) => text.startsWith(opening));
}
