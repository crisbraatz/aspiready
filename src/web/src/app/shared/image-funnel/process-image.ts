import { ImageEnvironment } from './image-environment';
import { ImageFunnelError } from './image-funnel-error';
import { ImageKind, sniffImageKind, sniffLength } from './image-kind';
import { OutputFormat, outputFormatFor } from './output-format';
import { searchFittingScale } from './size-search';

export interface ProcessedImage {
  readonly blob: Blob;
  readonly width: number;
  readonly height: number;
  readonly type: OutputFormat;
}

export async function processImage(
  file: File,
  environment: ImageEnvironment,
): Promise<ProcessedImage> {
  const head = new Uint8Array(await file.slice(0, sniffLength).arrayBuffer());
  const kind = sniffImageKind(head, file.type);
  const decoded = await environment.decode(file, kind);

  try {
    const type = await outputTypeFor(kind, environment);
    const longSide = Math.max(decoded.width, decoded.height);
    const processed = await searchFittingScale(longSide, async (scale) => {
      const width = Math.max(1, Math.round(decoded.width * scale));
      const height = Math.max(1, Math.round(decoded.height * scale));
      const blob = await environment.encode(decoded, width, height, type);

      if (blob === null) {
        throw new ImageFunnelError('undecodable');
      }

      return { size: blob.size, result: { blob, width, height, type } };
    });

    if (processed === null) {
      throw new ImageFunnelError('undecodable');
    }

    return processed;
  } finally {
    decoded.release();
  }
}

async function outputTypeFor(
  kind: ImageKind,
  environment: ImageEnvironment,
): Promise<OutputFormat> {
  return outputFormatFor(kind, kind === 'webp' ? await environment.canEncodeWebp() : true);
}
