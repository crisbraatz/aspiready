# 4. Use a platform database plus one database per organization

Status: Accepted · 2026-12-01

## Context
Organizations must be isolated from each other, and platform-level data (accounts, organizations, database
locations) must exist outside any organization.

## Decision
A platform database holds platform data and a registry of database locations; each organization has its own
database. The EF model is common to both kinds with a single migration lineage. The organization is resolved
from a per-tab context authorized by the server, and the organization `DbContext` connection comes from the
registry. Wolverine keeps an inbox and outbox per database. The Worker applies migrations to every database
under a lock, records version and failure per database and isolates a failing organization while the others
continue. Pools are small per database.

## Alternatives
- A single database with an `OrganizationId` column, an EF query filter and row-level security: rejected
  because isolation would depend on every query being filtered correctly.

## Consequences
- Strong isolation and simple per-organization backup and removal.
- Migrations, connection management and messaging must handle many databases; runtime tenant discovery with
  Wolverine needs a spike before the first feature depends on it.
