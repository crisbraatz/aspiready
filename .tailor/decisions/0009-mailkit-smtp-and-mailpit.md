# 9. Send e-mail with MailKit over SMTP and use Mailpit locally

Status: Accepted · 2026-12-01

## Context
The product sends transactional e-mail and each adopter uses a different provider.

## Decision
MailKit 5.0.0 over SMTP, configured per environment (host, port, TLS, user, sender); the password comes from
the environment secret store. Sending happens only in the Worker through the outbox. Templates exist per
language in `.resx`. Locally, Mailpit v1.34.1 catches mail (`CommunityToolkit.Aspire.Hosting.MailPit`
17.0.0); it is local only and its UI is protected by basic auth.

## Alternatives
- A provider-specific SDK: rejected because it ties the template to one vendor.

## Consequences
- Any SMTP provider works without code changes.
- Delivery failures are retried durably by the outbox.
