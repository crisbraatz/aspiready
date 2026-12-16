import { inject, Injectable } from '@angular/core';

import type { NavigationContext } from './navigation-context';
import type { NavigationArea, NavigationItem } from './navigation-item';
import { NAVIGATION_ITEMS } from './navigation-items';

const organizationUrlPattern = /^\/organizations\/[^/]+(.*)$/;
const organizationListUrlPattern = /^\/organizations(?=\/|$)(.*)$/;
const adminUrlPattern = /^\/platform(?=\/|$)(.*)$/;

@Injectable({ providedIn: 'root' })
export class Navigation {
  private readonly items = (inject(NAVIGATION_ITEMS, { optional: true }) ?? []).flat();

  constructor() {
    rejectDuplicateIds(this.items);
  }

  itemsFor(area: NavigationArea, context: NavigationContext): readonly NavigationItem[] {
    return this.items
      .filter((item) => item.area === area && (item.visible?.(context) ?? true))
      .sort((first, second) => first.order - second.order);
  }

  activeItem(area: NavigationArea, url: string): NavigationItem | null {
    return (
      this.items
        .filter((item) => item.area === area)
        .map((item) => ({ item, length: matchLength(item, relativePathOf(area, item, url)) }))
        .filter((candidate) => candidate.length >= 0)
        .sort((first, second) => second.length - first.length)[0]?.item ?? null
    );
  }

  commandsFor(item: NavigationItem, organizationId: string | null): string[] | null {
    const segments = item.path === '' ? [] : item.path.split('/');

    if (item.area === 'admin') {
      return ['/platform', ...segments];
    }

    if (item.global) {
      return ['/organizations', ...segments];
    }

    return organizationId === null ? null : ['/organizations', organizationId, ...segments];
  }
}

function rejectDuplicateIds(items: readonly NavigationItem[]): void {
  const seen = new Set<string>();

  for (const item of items) {
    if (seen.has(item.id)) {
      throw new Error(`Navigation item id "${item.id}" is registered more than once.`);
    }

    seen.add(item.id);
  }
}

function relativePathOf(area: NavigationArea, item: NavigationItem, url: string): string | null {
  const path = url.split(/[?#]/)[0] ?? '';
  const match = urlPatternOf(area, item).exec(path);

  if (match === null) {
    return null;
  }

  return trimSlashes(match[1]);
}

function urlPatternOf(area: NavigationArea, item: NavigationItem): RegExp {
  if (area === 'admin') {
    return adminUrlPattern;
  }

  return item.global ? organizationListUrlPattern : organizationUrlPattern;
}

function matchLength(item: NavigationItem, relativePath: string | null): number {
  if (relativePath === null) {
    return -1;
  }

  const prefixes = (item.matches ?? []).map(trimSlashes);
  const lengths = [item.path, ...prefixes]
    .filter((prefix) => isWithin(relativePath, prefix))
    .map((prefix) => prefix.length);

  return lengths.length === 0 ? -1 : Math.max(...lengths);
}

function isWithin(relativePath: string, prefix: string): boolean {
  if (prefix === '') {
    return relativePath === '';
  }

  return relativePath === prefix || relativePath.startsWith(`${prefix}/`);
}

function trimSlashes(value: string): string {
  return value.replace(/^\/+|\/+$/g, '');
}
