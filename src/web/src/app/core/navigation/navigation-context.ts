export interface NavigationOrganization {
  readonly organizationId: string;
  readonly role: string;
}

export interface NavigationContext {
  readonly organization: NavigationOrganization | null;
  readonly isPlatformAdministrator: boolean;
}
