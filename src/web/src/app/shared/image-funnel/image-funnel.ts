import { DOCUMENT } from '@angular/common';
import { inject, Injectable } from '@angular/core';

import { BrowserImageEnvironment } from './browser-image-environment';
import { processImage, ProcessedImage } from './process-image';

@Injectable({ providedIn: 'root' })
export class ImageFunnel {
  private readonly environment = new BrowserImageEnvironment(inject(DOCUMENT));

  process(file: File): Promise<ProcessedImage> {
    return processImage(file, this.environment);
  }
}
