import { readAsDataUrl, textToDataUrl } from './data-url';
import { DecodedImage, ImageEnvironment } from './image-environment';
import { ImageFunnelError } from './image-funnel-error';
import { ImageKind } from './image-kind';
import { encodingQuality, OutputFormat } from './output-format';
import { sizeSvg } from './svg-sizing';

const probeSide = 8;
const flatteningColor = '#ffffff';

export class BrowserImageEnvironment implements ImageEnvironment {
  private webpProbe: Promise<boolean> | null = null;

  constructor(private readonly document: Document) {}

  async decode(file: File, kind: ImageKind): Promise<DecodedImage> {
    try {
      return kind === 'svg' ? await this.decodeSvg(file) : await this.decodeRaster(file);
    } catch {
      throw new ImageFunnelError('undecodable');
    }
  }

  canEncodeWebp(): Promise<boolean> {
    this.webpProbe ??= this.probeWebp();

    return this.webpProbe;
  }

  async encode(
    image: DecodedImage,
    width: number,
    height: number,
    type: OutputFormat,
  ): Promise<Blob | null> {
    const canvas = this.createCanvas(width, height);
    const context = canvas.getContext('2d');

    if (context === null) {
      return null;
    }

    if (type === 'image/jpeg') {
      context.fillStyle = flatteningColor;
      context.fillRect(0, 0, width, height);
    }

    context.imageSmoothingQuality = 'high';
    image.draw(context, width, height);

    return toBlob(canvas, type);
  }

  private async probeWebp(): Promise<boolean> {
    const blob = await toBlob(this.createCanvas(probeSide, probeSide), 'image/webp');

    return blob?.type === 'image/webp';
  }

  private createCanvas(width: number, height: number): HTMLCanvasElement {
    const canvas = this.document.createElement('canvas');
    canvas.width = width;
    canvas.height = height;

    return canvas;
  }

  private async decodeRaster(file: File): Promise<DecodedImage> {
    try {
      const bitmap = await createImageBitmap(file, { imageOrientation: 'from-image' });

      return {
        width: bitmap.width,
        height: bitmap.height,
        draw: (context, width, height) => {
          context.drawImage(bitmap, 0, 0, width, height);
        },
        release: () => {
          bitmap.close();
        },
      };
    } catch {
      return this.decodeThroughElement(await readAsDataUrl(file));
    }
  }

  private async decodeSvg(file: File): Promise<DecodedImage> {
    const sized = sizeSvg(await file.text());

    if (sized === null) {
      throw new ImageFunnelError('undecodable');
    }

    const element = await this.loadElement(textToDataUrl(sized.markup, 'image/svg+xml'));

    return this.wrapElement(element, sized.width, sized.height);
  }

  private async decodeThroughElement(dataUrl: string): Promise<DecodedImage> {
    const element = await this.loadElement(dataUrl);

    return this.wrapElement(element, element.naturalWidth, element.naturalHeight);
  }

  private async loadElement(source: string): Promise<HTMLImageElement> {
    const element = this.document.createElement('img');
    element.src = source;
    await element.decode();

    return element;
  }

  private wrapElement(element: HTMLImageElement, width: number, height: number): DecodedImage {
    return {
      width,
      height,
      draw: (context, targetWidth, targetHeight) => {
        context.drawImage(element, 0, 0, targetWidth, targetHeight);
      },
      release: () => undefined,
    };
  }
}

function toBlob(canvas: HTMLCanvasElement, type: OutputFormat): Promise<Blob | null> {
  return new Promise((resolve) => {
    canvas.toBlob(resolve, type, encodingQuality(type));
  });
}
