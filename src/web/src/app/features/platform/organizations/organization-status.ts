import { ChipTone } from '../../../shared/chip/chip';

export type PlatformStatus = 'preparing' | 'needsConfiguration' | 'active' | 'suspended';

export function platformStatusOf(status: string): PlatformStatus {
  switch (status) {
    case 'needsConfiguration':
    case 'suspended':
    case 'active':
      return status;
    default:
      return 'preparing';
  }
}

export function platformStatusTone(status: PlatformStatus): ChipTone {
  switch (status) {
    case 'active':
      return 'success';
    case 'needsConfiguration':
      return 'primary';
    case 'suspended':
      return 'error';
    case 'preparing':
      return 'neutral';
  }
}

export function platformStatusLabel(status: PlatformStatus): string {
  switch (status) {
    case 'active':
      return $localize`:@@platform.status.active:Active`;
    case 'needsConfiguration':
      return $localize`:@@platform.status.needsConfiguration:Needs configuration`;
    case 'suspended':
      return $localize`:@@platform.status.suspended:Suspended`;
    case 'preparing':
      return $localize`:@@platform.status.preparing:Preparing`;
  }
}
