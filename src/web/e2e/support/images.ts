import { randomBytes } from 'node:crypto';
import { crc32, deflateSync } from 'node:zlib';

import { type Page } from '@playwright/test';

export interface UploadFile {
  readonly name: string;
  readonly mimeType: string;
  readonly buffer: Buffer;
}

const pngSignature = Buffer.from([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]);
const bytesPerPixel = 3;

function chunk(type: string, data: Buffer): Buffer {
  const header = Buffer.alloc(8);
  const checksum = Buffer.alloc(4);

  header.writeUInt32BE(data.length, 0);
  header.write(type, 4, 'ascii');
  checksum.writeUInt32BE(crc32(Buffer.concat([header.subarray(4), data])), 0);

  return Buffer.concat([header, data, checksum]);
}

function encodePng(width: number, height: number, pixels: (row: number) => Buffer): Buffer {
  const header = Buffer.alloc(13);

  header.writeUInt32BE(width, 0);
  header.writeUInt32BE(height, 4);
  header[8] = 8;
  header[9] = 2;

  const rows: Buffer[] = [];

  for (let row = 0; row < height; row += 1) {
    rows.push(Buffer.concat([Buffer.from([0]), pixels(row)]));
  }

  return Buffer.concat([
    pngSignature,
    chunk('IHDR', header),
    chunk('IDAT', deflateSync(Buffer.concat(rows))),
    chunk('IEND', Buffer.alloc(0)),
  ]);
}

const markBackground = [0x71, 0x18, 0xd6];
const markForeground = [0xf6, 0xf4, 0xfa];
const markApexHeight = 0.28;
const markSlope = 1.2;
const markHalfThickness = 0.08;
const markLeftEdge = 0.18;
const markRightEdge = 0.82;

function isOnMark(column: number, row: number, width: number, height: number): boolean {
  const horizontal = column / width;
  const vertical = row / height;
  const centerline = markApexHeight + Math.abs(horizontal - 0.5) * markSlope;

  return (
    horizontal >= markLeftEdge &&
    horizontal <= markRightEdge &&
    Math.abs(vertical - centerline) <= markHalfThickness
  );
}

export function markPng(width: number, height: number): UploadFile {
  return {
    name: 'logo.png',
    mimeType: 'image/png',
    buffer: encodePng(width, height, (row) => {
      const pixels = Buffer.alloc(width * bytesPerPixel);

      for (let column = 0; column < width; column += 1) {
        pixels.set(
          isOnMark(column, row, width, height) ? markForeground : markBackground,
          column * bytesPerPixel,
        );
      }

      return pixels;
    }),
  };
}

export function solidPng(width: number, height: number): UploadFile {
  const row = Buffer.alloc(width * bytesPerPixel);

  for (let column = 0; column < width; column += 1) {
    row.set([0x71, 0x18, 0xd6], column * bytesPerPixel);
  }

  return {
    name: 'logo.png',
    mimeType: 'image/png',
    buffer: encodePng(width, height, () => row),
  };
}

export function noisePng(width: number, height: number): UploadFile {
  return {
    name: 'photo.png',
    mimeType: 'image/png',
    buffer: encodePng(width, height, () => randomBytes(width * bytesPerPixel)),
  };
}

export function svgImage(): UploadFile {
  const markup =
    '<svg xmlns="http://www.w3.org/2000/svg" width="240" height="120" viewBox="0 0 240 120">' +
    '<rect width="240" height="120" fill="#7118d6"/><circle cx="60" cy="60" r="40" fill="#f4e9ff"/></svg>';

  return { name: 'logo.svg', mimeType: 'image/svg+xml', buffer: Buffer.from(markup) };
}

export function gifImage(): UploadFile {
  return {
    name: 'logo.gif',
    mimeType: 'image/gif',
    buffer: Buffer.from('R0lGODlhAQABAIAAAHEY1gAAACwAAAAAAQABAAACAkQBADs=', 'base64'),
  };
}

export function heicImage(): UploadFile {
  const header = Buffer.from([0, 0, 0, 24, 0x66, 0x74, 0x79, 0x70, 0x68, 0x65, 0x69, 0x63]);

  return {
    name: 'photo.heic',
    mimeType: 'image/heic',
    buffer: Buffer.concat([header, randomBytes(64)]),
  };
}

export async function jpegImage(page: Page): Promise<UploadFile> {
  const encoded = await page.evaluate(async () => {
    const canvas = document.createElement('canvas');

    canvas.width = 160;
    canvas.height = 90;
    const context = canvas.getContext('2d');

    if (context === null) {
      return '';
    }

    context.fillStyle = '#7118d6';
    context.fillRect(0, 0, 160, 90);
    const blob = await new Promise<Blob | null>((resolve) => {
      canvas.toBlob(resolve, 'image/jpeg', 0.9);
    });

    if (blob === null) {
      return '';
    }

    const bytes = new Uint8Array(await blob.arrayBuffer());

    return btoa(Array.from(bytes, (value) => String.fromCharCode(value)).join(''));
  });

  return { name: 'logo.jpg', mimeType: 'image/jpeg', buffer: Buffer.from(encoded, 'base64') };
}
