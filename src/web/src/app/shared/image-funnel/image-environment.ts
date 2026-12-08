import { ImageKind } from './image-kind';
import { OutputFormat } from './output-format';

export interface DecodedImage {
  readonly width: number;
  readonly height: number;
  draw(context: CanvasRenderingContext2D, width: number, height: number): void;
  release(): void;
}

export interface ImageEnvironment {
  decode(file: File, kind: ImageKind): Promise<DecodedImage>;
  canEncodeWebp(): Promise<boolean>;
  encode(
    image: DecodedImage,
    width: number,
    height: number,
    type: OutputFormat,
  ): Promise<Blob | null>;
}
