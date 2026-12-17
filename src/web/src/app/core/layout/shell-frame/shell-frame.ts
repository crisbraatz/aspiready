import { BreakpointObserver } from '@angular/cdk/layout';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  inject,
  input,
  linkedSignal,
  OnInit,
} from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatSidenavModule } from '@angular/material/sidenav';
import { RouterOutlet } from '@angular/router';
import { map } from 'rxjs';

import { GeneralRateLimitNotice } from '../../../shared/general-rate-limit-notice/general-rate-limit-notice';
import { CurrentUrl } from '../../navigation/current-url';
import { LastOrganization } from '../../navigation/last-organization';
import type { NavigationArea } from '../../navigation/navigation-item';
import { OrganizationContext } from '../../navigation/organization-context';
import { CurrentAccount } from '../../session/current-account';
import { MyOrganizations } from '../../session/my-organizations';
import { Sidebar } from '../sidebar/sidebar';
import { SidebarState } from '../sidebar-state';
import { SkipLink } from '../skip-link/skip-link';
import { TopBar } from '../top-bar/top-bar';

const desktopQuery = '(min-width: 1024px)';
const asideClasses =
  'shrink-0 overflow-hidden border-r border-outline-variant transition-[width] duration-(--duration-slow) ease-standard motion-reduce:transition-none';

@Component({
  imports: [GeneralRateLimitNotice, MatSidenavModule, RouterOutlet, Sidebar, SkipLink, TopBar],
  selector: 'app-shell-frame',
  templateUrl: './shell-frame.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'block' },
})
export class ShellFrame implements OnInit {
  private readonly currentAccount = inject(CurrentAccount);
  private readonly myOrganizations = inject(MyOrganizations);
  private readonly sidebarState = inject(SidebarState);
  private readonly currentUrl = inject(CurrentUrl);
  private readonly organizationContext = inject(OrganizationContext);
  private readonly lastOrganization = inject(LastOrganization);
  private readonly breakpoints = inject(BreakpointObserver);

  readonly area = input.required<NavigationArea>();

  protected readonly desktop = toSignal(
    this.breakpoints.observe(desktopQuery).pipe(map((state) => state.matches)),
    { initialValue: this.breakpoints.isMatched(desktopQuery) },
  );
  protected readonly collapsed = this.sidebarState.collapsed;
  protected readonly asideWidthClasses = computed(
    () => `${asideClasses} ${this.collapsed() ? 'w-19' : 'w-66'}`,
  );
  protected readonly drawerOpened = linkedSignal({
    source: () => [this.desktop(), this.currentUrl.value()],
    computation: () => false,
  });

  constructor() {
    effect(() => {
      const organizationId = this.organizationContext.organizationId();

      if (organizationId !== null && this.myOrganizations.find(organizationId) !== null) {
        this.lastOrganization.remember(organizationId);
      }
    });
  }

  ngOnInit(): void {
    void this.currentAccount.load();
    void this.myOrganizations.load();
  }

  protected toggleCollapsed(): void {
    this.sidebarState.toggle();
  }
}
