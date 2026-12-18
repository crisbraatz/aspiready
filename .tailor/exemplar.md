# Exemplar

Reference code for this project. Every task writes code like these files. They come from the first feature
(bootstrap and installer invitation with passkey account), which passed every gate, including the
readability review.

- **Feature**: bootstrap-installer-invitation
- **Recorded**: 2026-12-02

| Layer | File |
|---|---|
| Api endpoint | [AcceptInvitationEndpoint.cs](../src/Aspiready.Api/Features/Invitations/Acceptance/AcceptInvitation/AcceptInvitationEndpoint.cs) |
| Api contract | [AcceptInvitationRequest.cs](../src/Aspiready.Api/Features/Invitations/Acceptance/AcceptInvitation/AcceptInvitationRequest.cs) |
| Core command | [AcceptInvitationCommand.cs](../src/Aspiready.Core/Features/Invitations/Acceptance/AcceptInvitation/AcceptInvitationCommand.cs) |
| Core handler | [AcceptInvitationHandler.cs](../src/Aspiready.Core/Features/Invitations/Acceptance/AcceptInvitation/AcceptInvitationHandler.cs) |
| Core validator | [AcceptInvitationValidator.cs](../src/Aspiready.Core/Features/Invitations/Acceptance/AcceptInvitation/AcceptInvitationValidator.cs) |
| Persistence configuration | [InvitationConfiguration.cs](../src/Aspiready.Core/Features/Invitations/InvitationConfiguration.cs) |
| Messaging handler (Worker) | [SendInvitationEmailHandler.cs](../src/Aspiready.Core/Features/Invitations/Delivery/SendInvitationEmail/SendInvitationEmailHandler.cs) |
| Worker command | [BootstrapCommand.cs](../src/Aspiready.Worker/Bootstrap/BootstrapCommand.cs) |
| Angular page | [accept-invitation-page.ts](../src/web/src/app/features/invitations/acceptance/accept-invitation-page/accept-invitation-page.ts) |
| Angular shared component | [account-panel.ts](../src/web/src/app/shared/account-panel/account-panel.ts) |
| Angular feature service | [invitation-acceptance.ts](../src/web/src/app/features/invitations/acceptance/invitation-acceptance.ts) |
| Unit test | [InstallerInvitationLanguageTests.cs](../tests/Aspiready.Tests/Features/Invitations/Installer/PrepareInstallerInvitation/InstallerInvitationLanguageTests.cs) |
| Integration test | [AcceptInvitationTests.cs](../tests/Aspiready.Tests/Features/Invitations/Acceptance/AcceptInvitation/AcceptInvitationTests.cs) |
| Component test | [accept-invitation-page.spec.ts](../src/web/src/app/features/invitations/acceptance/accept-invitation-page/accept-invitation-page.spec.ts) |
| End-to-end test | [accept-invitation.spec.ts](../src/web/e2e/invitations/accept-invitation.spec.ts) |
