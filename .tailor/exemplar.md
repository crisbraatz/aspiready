# Exemplar

Every task reads these files before writing code: "write like this code". They come from the first feature
(bootstrap and installer invitation with passkey account), which passed every gate, including the
readability review.

| Layer | File |
|---|---|
| Api endpoint | [AcceptInstallerInvitationEndpoint.cs](../src/Aspiready.Api/Features/Invitations/Acceptance/AcceptInstallerInvitation/AcceptInstallerInvitationEndpoint.cs) |
| Api contract | [AcceptInstallerInvitationRequest.cs](../src/Aspiready.Api/Features/Invitations/Acceptance/AcceptInstallerInvitation/AcceptInstallerInvitationRequest.cs) |
| Core command | [AcceptInstallerInvitationCommand.cs](../src/Aspiready.Core/Features/Invitations/Acceptance/AcceptInstallerInvitation/AcceptInstallerInvitationCommand.cs) |
| Core handler | [AcceptInstallerInvitationHandler.cs](../src/Aspiready.Core/Features/Invitations/Acceptance/AcceptInstallerInvitation/AcceptInstallerInvitationHandler.cs) |
| Core validator | [AcceptInstallerInvitationValidator.cs](../src/Aspiready.Core/Features/Invitations/Acceptance/AcceptInstallerInvitation/AcceptInstallerInvitationValidator.cs) |
| Persistence configuration | [InvitationConfiguration.cs](../src/Aspiready.Core/Features/Invitations/InvitationConfiguration.cs) |
| Messaging handler (Worker) | [SendInvitationEmailHandler.cs](../src/Aspiready.Core/Features/Invitations/Delivery/SendInvitationEmail/SendInvitationEmailHandler.cs) |
| Worker command | [BootstrapCommand.cs](../src/Aspiready.Worker/Bootstrap/BootstrapCommand.cs) |
| Angular page | [accept-invitation-page.ts](../src/web/src/app/features/invitations/acceptance/accept-invitation-page/accept-invitation-page.ts) |
| Angular shared component | [account-panel.ts](../src/web/src/app/shared/account-panel/account-panel.ts) |
| Angular feature service | [invitation-acceptance.ts](../src/web/src/app/features/invitations/acceptance/invitation-acceptance.ts) |
| Unit test | [InstallerInvitationLanguageTests.cs](../tests/Aspiready.Tests/Features/Invitations/Installer/PrepareInstallerInvitation/InstallerInvitationLanguageTests.cs) |
| Integration test | [AcceptInstallerInvitationTests.cs](../tests/Aspiready.Tests/Features/Invitations/Acceptance/AcceptInstallerInvitation/AcceptInstallerInvitationTests.cs) |
| Component test | [accept-invitation-page.spec.ts](../src/web/src/app/features/invitations/acceptance/accept-invitation-page/accept-invitation-page.spec.ts) |
| End-to-end test | [accept-installer-invitation.spec.ts](../src/web/e2e/invitations/accept-installer-invitation.spec.ts) |
