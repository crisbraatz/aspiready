import { describe, expect, it, type Mock, vi } from 'vitest';

import { DecodedImage, ImageEnvironment } from './image-environment';
import { ImageFunnelError } from './image-funnel-error';
import { ImageKind, sniffImageKind } from './image-kind';
import { logoByteLimit } from './image-limits';
import { encodingQuality, OutputFormat, outputFormatFor } from './output-format';
import { processImage } from './process-image';
import { searchFittingScale } from './size-search';
import { sizeSvg } from './svg-sizing';

function bytes(...values: number[]): Uint8Array {
  return Uint8Array.from(values);
}

function text(value: string): Uint8Array {
  return new TextEncoder().encode(value);
}

describe('sniffImageKind', () => {
  it.each<[string, Uint8Array, ImageKind]>([
    ['png', bytes(0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a, 1, 2), 'png'],
    ['jpeg', bytes(0xff, 0xd8, 0xff, 0xe0, 0), 'jpeg'],
    ['gif', text('GIF89a....'), 'gif'],
    ['bmp', text('BM......'), 'bmp'],
    ['webp', text('RIFF....WEBPVP8 '), 'webp'],
    ['svg', text('<svg xmlns="http://www.w3.org/2000/svg"/>'), 'svg'],
    ['svg with a declaration', text('  <?xml version="1.0"?><svg/>'), 'svg'],
    ['svg with a comment first', text('<!-- made by hand --><svg/>'), 'svg'],
    ['heic', text('....ftypheic'), 'other'],
    ['avif', text('....ftypavif'), 'other'],
    ['riff that is not webp', text('RIFF....WAVEfmt '), 'other'],
    ['empty', bytes(), 'other'],
  ])('recognizes %s by its leading bytes', (_name, head, expected) => {
    expect(sniffImageKind(head, '')).toBe(expected);
  });

  it('ignores a misleading declared type when the bytes say otherwise', () => {
    expect(sniffImageKind(bytes(0xff, 0xd8, 0xff, 0xe0), 'image/png')).toBe('jpeg');
  });

  it('trusts an svg declared type when the bytes are not conclusive', () => {
    expect(sniffImageKind(text('   '), 'image/svg+xml')).toBe('svg');
  });
});

describe('outputFormatFor', () => {
  it.each<[ImageKind, boolean, OutputFormat]>([
    ['png', true, 'image/png'],
    ['jpeg', true, 'image/jpeg'],
    ['webp', true, 'image/webp'],
    ['webp', false, 'image/png'],
    ['svg', true, 'image/png'],
    ['gif', true, 'image/png'],
    ['bmp', true, 'image/png'],
    ['other', true, 'image/jpeg'],
  ])('maps %s (webp encoder: %s) to %s', (kind, webpEncodable, expected) => {
    expect(outputFormatFor(kind, webpEncodable)).toBe(expected);
  });

  it('uses a fixed quality of 0.92 for the lossy formats and none for png', () => {
    expect(encodingQuality('image/jpeg')).toBe(0.92);
    expect(encodingQuality('image/webp')).toBe(0.92);
    expect(encodingQuality('image/png')).toBeUndefined();
  });
});

describe('sizeSvg', () => {
  const namespace = 'xmlns="http://www.w3.org/2000/svg"';

  function sized(source: string): { width: number; height: number; markup: string } {
    const result = sizeSvg(source);

    if (result === null) {
      throw new Error('The svg was rejected.');
    }

    return result;
  }

  it('takes the size from the viewBox and scales the long side to 1024', () => {
    const result = sized(`<svg ${namespace} viewBox="0 0 200 100"/>`);

    expect([result.width, result.height]).toEqual([1024, 512]);
    expect(result.markup).toContain('width="1024"');
    expect(result.markup).toContain('height="512"');
  });

  it('keeps an odd aspect ratio', () => {
    const result = sized(`<svg ${namespace} viewBox="0 0 10 40"/>`);

    expect([result.width, result.height]).toEqual([256, 1024]);
  });

  it('uses absolute width and height and adds the missing viewBox', () => {
    const result = sized(`<svg ${namespace} width="200px" height="100"/>`);

    expect([result.width, result.height]).toEqual([1024, 512]);
    expect(result.markup).toContain('viewBox="0 0 200 100"');
  });

  it('prefers the viewBox over declared sizes', () => {
    const result = sized(`<svg ${namespace} width="20000" height="10000" viewBox="0 0 50 100"/>`);

    expect([result.width, result.height]).toEqual([512, 1024]);
  });

  it('falls back to 300 by 150 without a usable size', () => {
    const result = sized(`<svg ${namespace} width="100%" height="100%"/>`);

    expect([result.width, result.height]).toEqual([1024, 512]);
    expect(result.markup).toContain('viewBox="0 0 300 150"');
  });

  it('ignores a viewBox with a zero side', () => {
    const result = sized(`<svg ${namespace} viewBox="0 0 0 100" width="40" height="20"/>`);

    expect([result.width, result.height]).toEqual([1024, 512]);
  });

  it('rejects markup that is not an svg document', () => {
    expect(sizeSvg('<html xmlns="http://www.w3.org/1999/xhtml"/>')).toBeNull();
    expect(sizeSvg('<svg')).toBeNull();
    expect(sizeSvg('not xml at all')).toBeNull();
  });
});

describe('searchFittingScale', () => {
  function search(
    longSide: number,
    sizeAt: (scale: number) => number,
  ): Promise<{ scale: number; size: number } | null> {
    return searchFittingScale(longSide, (scale) => {
      const size = sizeAt(scale);

      return Promise.resolve({ size, result: { scale, size } });
    });
  }

  it('stops at the first encode when the image already fits', async () => {
    const encode = vi.fn((scale: number) =>
      Promise.resolve({ size: 1000, result: { scale, size: 1000 } }),
    );

    const result = await searchFittingScale(3000, encode);

    expect(encode).toHaveBeenCalledExactlyOnceWith(1);
    expect(result?.scale).toBe(1);
  });

  it('caps the long side at 4096 pixels before encoding', async () => {
    const encode = vi.fn((scale: number) =>
      Promise.resolve({ size: 1000, result: { scale, size: 1000 } }),
    );

    await searchFittingScale(8192, encode);

    expect(encode).toHaveBeenCalledExactlyOnceWith(0.5);
  });

  it.each([
    ['a photograph', 4_000_000, 6000],
    ['a heavy photograph', 40_000_000, 6000],
    ['noise', 400_000_000, 5000],
    ['a small overshoot', 1_300_000, 1000],
  ])('finds a fitting scale for %s within eight encodes', async (_name, fullSize, longSide) => {
    const sizeAt = vi.fn((scale: number) => fullSize * Math.min(scale, 4096 / longSide) ** 2);

    const result = await search(longSide, (scale) => sizeAt(scale));

    expect(sizeAt.mock.calls.length).toBeLessThanOrEqual(8);
    expect(result).not.toBeNull();
    expect(result?.size).toBeLessThanOrEqual(logoByteLimit);
    expect(result?.size).toBeGreaterThanOrEqual(logoByteLimit * 0.9);
  });

  it('keeps the best fit when the size is not smooth', async () => {
    const sizes = new Map<number, number>();

    const result = await search(4000, (scale) => {
      const size = 1_100_000 * scale ** 2 * (sizes.size % 2 === 0 ? 1.4 : 0.8);
      sizes.set(scale, size);

      return size;
    });

    expect(sizes.size).toBeLessThanOrEqual(8);
    expect(result?.size ?? 0).toBeLessThanOrEqual(logoByteLimit);
  });

  it('never goes below sixteen pixels on the long side', async () => {
    const scales: number[] = [];

    const result = await search(4000, (scale) => {
      scales.push(scale);

      return 5_000_000;
    });

    expect(result).toBeNull();
    expect(Math.min(...scales) * 4000).toBeGreaterThanOrEqual(16 - 1e-9);
    expect(scales.length).toBeLessThanOrEqual(8);
  });

  it('stops once the remaining gap is under two percent', async () => {
    const sizeAt = vi.fn((scale: number) => (scale > 0.5 ? 2_000_000 : 900_000));

    const result = await search(1000, (scale) => sizeAt(scale));

    expect(result?.size).toBe(900_000);
    expect(sizeAt.mock.calls.length).toBeLessThanOrEqual(8);
  });
});

describe('processImage', () => {
  function decodedImage(width: number, height: number): DecodedImage & { released: () => boolean } {
    let released = false;

    return {
      width,
      height,
      draw: vi.fn(),
      release: () => {
        released = true;
      },
      released: () => released,
    };
  }

  interface Encode {
    readonly width: number;
    readonly height: number;
    readonly type: OutputFormat;
  }

  function environment(
    image: DecodedImage,
    options: { webp?: boolean; sizeOf?: (width: number) => number } = {},
  ): {
    environment: ImageEnvironment;
    decode: Mock<ImageEnvironment['decode']>;
    canEncodeWebp: Mock<ImageEnvironment['canEncodeWebp']>;
    encode: Mock<ImageEnvironment['encode']>;
    encodes: Encode[];
  } {
    const encodes: Encode[] = [];
    const decode = vi.fn<ImageEnvironment['decode']>(() => Promise.resolve(image));
    const canEncodeWebp = vi.fn<ImageEnvironment['canEncodeWebp']>(() =>
      Promise.resolve(options.webp ?? true),
    );
    const encode = vi.fn<ImageEnvironment['encode']>((_image, width, height, type) => {
      encodes.push({ width, height, type });

      return Promise.resolve(new Blob([new Uint8Array(options.sizeOf?.(width) ?? 100)], { type }));
    });

    return {
      environment: { decode, canEncodeWebp, encode },
      decode,
      canEncodeWebp,
      encode,
      encodes,
    };
  }

  function fileOf(head: Uint8Array, name = 'logo', type = ''): File {
    return new File([head.slice().buffer], name, { type });
  }

  const png = bytes(0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a);
  const jpeg = bytes(0xff, 0xd8, 0xff, 0xe0);
  const webp = text('RIFF....WEBPVP8 ');
  const heic = text('....ftypheic');

  it('keeps png and encodes once when the image fits', async () => {
    const image = decodedImage(400, 300);
    const funnel = environment(image);

    const processed = await processImage(fileOf(png), funnel.environment);

    expect(processed).toMatchObject({ width: 400, height: 300, type: 'image/png' });
    expect(funnel.encodes).toEqual([{ width: 400, height: 300, type: 'image/png' }]);
    expect(image.released()).toBe(true);
  });

  it('turns an unknown format such as heic into jpeg', async () => {
    const processed = await processImage(
      fileOf(heic, 'photo.heic'),
      environment(decodedImage(10, 10)).environment,
    );

    expect(processed.type).toBe('image/jpeg');
  });

  it('keeps webp where the browser can encode it', async () => {
    const processed = await processImage(
      fileOf(webp),
      environment(decodedImage(10, 10)).environment,
    );

    expect(processed.type).toBe('image/webp');
  });

  it('turns webp into png where the browser cannot encode webp', async () => {
    const processed = await processImage(
      fileOf(webp),
      environment(decodedImage(10, 10), { webp: false }).environment,
    );

    expect(processed.type).toBe('image/png');
  });

  it('does not ask for the webp encoder for other formats', async () => {
    const funnel = environment(decodedImage(10, 10));

    await processImage(fileOf(jpeg), funnel.environment);

    expect(funnel.canEncodeWebp).not.toHaveBeenCalled();
  });

  it('downscales proportionally to fit the size limit and the 4096 pixel cap', async () => {
    const funnel = environment(decodedImage(8000, 4000), {
      sizeOf: (width) => (width * width) / 4,
    });

    const processed = await processImage(fileOf(jpeg), funnel.environment);

    expect(processed.blob.size).toBeLessThanOrEqual(logoByteLimit);
    expect(processed.width / processed.height).toBeCloseTo(2, 1);
    expect(funnel.encodes[0]).toEqual({ width: 4096, height: 2048, type: 'image/jpeg' });
    expect(funnel.encodes.length).toBeLessThanOrEqual(8);
  });

  it('reports one undecodable error when decoding fails and decodes by content', async () => {
    const funnel = environment(decodedImage(1, 1));
    funnel.decode.mockRejectedValue(new ImageFunnelError('undecodable'));

    await expect(
      processImage(fileOf(heic, 'photo.png', 'image/png'), funnel.environment),
    ).rejects.toMatchObject({ name: 'ImageFunnelError', kind: 'undecodable' });
    expect(funnel.decode).toHaveBeenCalledWith(expect.anything(), 'other');
  });

  it('reports undecodable when the encoder returns nothing and still releases the image', async () => {
    const image = decodedImage(10, 10);
    const funnel = environment(image);
    funnel.encode.mockResolvedValue(null);

    await expect(processImage(fileOf(png), funnel.environment)).rejects.toMatchObject({
      kind: 'undecodable',
    });
    expect(image.released()).toBe(true);
  });

  it('reports undecodable when no scale fits', async () => {
    const funnel = environment(decodedImage(4000, 4000), { sizeOf: () => 2_000_000 });

    await expect(processImage(fileOf(png), funnel.environment)).rejects.toMatchObject({
      kind: 'undecodable',
    });
  });
});
