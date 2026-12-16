import { ChangeDetectionStrategy, Component, inject } from '@angular/core';

import { ReadyPeakPlayback } from '../ready-peak-playback';

@Component({
  selector: 'app-ready-peak',
  templateUrl: './ready-peak.html',
  styleUrl: './ready-peak.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { 'aria-hidden': 'true', '[class.drawing]': 'drawing' },
})
export class ReadyPeak {
  protected readonly drawing = inject(ReadyPeakPlayback).claim();
}
