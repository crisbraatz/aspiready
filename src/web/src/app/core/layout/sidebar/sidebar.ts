import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { MatTooltipModule } from '@angular/material/tooltip';
import { RouterLink } from '@angular/router';

import { BrandLogo } from '../../../shared/brand-logo/brand-logo';
import { BrandMark } from '../../../shared/brand-mark/brand-mark';
import { Icon } from '../../../shared/icon/icon';
import { CurrentUrl } from '../../navigation/current-url';
import { Navigation } from '../../navigation/navigation';
import type { NavigationArea } from '../../navigation/navigation-item';
import { OrganizationContext } from '../../navigation/organization-context';

const itemClasses =
  'flex h-10 items-center gap-3 rounded-control px-3.5 text-sm/5 font-medium whitespace-nowrap transition-colors duration-(--duration-fast) ease-standard motion-reduce:transition-none';

@Component({
  imports: [BrandLogo, BrandMark, Icon, MatTooltipModule, RouterLink],
  selector: 'app-sidebar',
  templateUrl: './sidebar.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'flex h-full flex-col bg-surface-container' },
})
export class Sidebar {
  private readonly navigation = inject(Navigation);
  private readonly organizationContext = inject(OrganizationContext);
  private readonly currentUrl = inject(CurrentUrl);

  readonly area = input<NavigationArea>('app');
  readonly collapsed = input(false);
  readonly collapsible = input(false);
  readonly closable = input(false);
  readonly collapseToggled = output();
  readonly closeRequested = output();

  protected readonly activeId = computed(
    () => this.navigation.activeItem(this.area(), this.currentUrl.value())?.id ?? null,
  );
  protected readonly entries = computed(() => {
    const organizationId = this.organizationContext.navigationOrganizationId();
    const context = this.organizationContext.navigationContext();
    const activeId = this.activeId();

    return this.navigation.itemsFor(this.area(), context).flatMap((item) => {
      const commands = this.navigation.commandsFor(item, organizationId);

      return commands === null ? [] : [{ item, commands, active: item.id === activeId }];
    });
  });
  protected readonly expandLabel = $localize`:@@shell.sidebar.expand:Expand sidebar`;
  protected readonly activeItemClasses = `${itemClasses} bg-primary/8 text-primary`;
  protected readonly idleItemClasses = `${itemClasses} text-on-surface hover:bg-primary/5`;
}
