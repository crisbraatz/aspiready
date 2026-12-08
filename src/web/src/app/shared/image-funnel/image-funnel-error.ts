export type ImageFunnelFailure = 'undecodable';

export class ImageFunnelError extends Error {
  readonly kind: ImageFunnelFailure;

  constructor(kind: ImageFunnelFailure) {
    super(kind);
    this.name = 'ImageFunnelError';
    this.kind = kind;
  }
}
