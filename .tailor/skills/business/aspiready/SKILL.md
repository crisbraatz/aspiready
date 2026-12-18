---
name: aspiready-business
description: Business knowledge of aspiready, a public multi-tenant SaaS foundation template. Use when planning, implementing or reviewing any feature that touches accounts, profiles, e-mail change, account deletion, organizations, memberships, roles, invitations, authentication, sessions, recovery, localization, appearance, navigation, the landing and shells, organization data and the notes example or platform administration, and whenever a domain term needs a precise meaning.
---

# aspiready business

## Goal

aspiready is a public, MIT-licensed template that accelerates building multi-tenant SaaS products. It
ships the foundation every product needs (passwordless identity, isolated organizations, durable
messaging, object storage, observability and engineering conventions) so adopters describe only their own
business features on top of it, while the code stays readable and maintainable as features grow.

## Audience

- The author, for their own products.
- External individuals, teams and companies that adopt the template. Documentation is written for people
  who have never seen the project, and the template is versioned so adopters can upgrade.

## Scope boundaries

- Market-specific compliance (LGPD, GDPR and others) is out of scope; each adopter handles its own.
- The foundation is a development accelerator, not a complete product: adopter features live in
  `Features/<area>/<capability>/<operation>`.

## Reference volume

Small to medium SaaS on a single VPS or a starter AKS cluster: up to 100,000 accounts, 100 organizations,
and 200 requests per second at peak (estimated 2,000 to 4,000 simultaneous active people). Defaults: one
replica per service (Api and Worker, configurable), small per-organization connection pools (3 connections
per organization, PostgreSQL `max_connections=800`), single PostgreSQL instance (ADR 0028).

## Where to read more

- [glossary.md](references/glossary.md): the domain words and their exact meaning.
- [entities.md](references/entities.md): main entities and where each lives.
- [rules.md](references/rules.md): business rules of the foundation.
