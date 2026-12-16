import type { IconName } from '../../shared/icon/icon';
import type { NavigationContext } from './navigation-context';

export type NavigationArea = 'app' | 'admin';

export interface NavigationItem {
  readonly id: string;
  readonly area: NavigationArea;
  readonly label: string;
  readonly icon: IconName;
  readonly path: string;
  readonly order: number;
  readonly visible?: (context: NavigationContext) => boolean;
  readonly global?: boolean;
  readonly matches?: readonly string[];
}
