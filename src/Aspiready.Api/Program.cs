using Aspiready.Api.Features.Accounts.Deletion.DeleteAccount;
using Aspiready.Api.Features.Accounts.Deletion.GetAccountDeletion;
using Aspiready.Api.Features.Accounts.Email.CancelEmailChange;
using Aspiready.Api.Features.Accounts.Email.ConfirmEmailChange;
using Aspiready.Api.Features.Accounts.Email.RequestEmailChange;
using Aspiready.Api.Features.Accounts.Email.ResendEmailChangeCode;
using Aspiready.Api.Features.Accounts.Grants.BeginGrant;
using Aspiready.Api.Features.Accounts.Grants.VerifyGrantCode;
using Aspiready.Api.Features.Accounts.Grants.VerifyGrantPasskey;
using Aspiready.Api.Features.Accounts.Preferences.ChangeAppearance;
using Aspiready.Api.Features.Accounts.Preferences.ChangeLanguage;
using Aspiready.Api.Features.Accounts.Profile.ChangeName;
using Aspiready.Api.Features.Accounts.Profile.GetProfile;
using Aspiready.Api.Features.Accounts.Profile.Photo.GetAccountPhoto;
using Aspiready.Api.Features.Accounts.Profile.Photo.RemoveAccountPhoto;
using Aspiready.Api.Features.Accounts.Profile.Photo.UploadAccountPhoto;
using Aspiready.Api.Features.Accounts.Recovery.CancelRecovery;
using Aspiready.Api.Features.Accounts.Recovery.CompleteRecovery;
using Aspiready.Api.Features.Accounts.Recovery.ConfirmRecoveryTotp;
using Aspiready.Api.Features.Accounts.Recovery.CreateRecoveryPasskeyOptions;
using Aspiready.Api.Features.Accounts.Recovery.GetRecovery;
using Aspiready.Api.Features.Accounts.Recovery.RegisterRecoveryPasskey;
using Aspiready.Api.Features.Accounts.Recovery.ResendRecoveryCode;
using Aspiready.Api.Features.Accounts.Recovery.StartRecovery;
using Aspiready.Api.Features.Accounts.Recovery.StartRecoveryTotp;
using Aspiready.Api.Features.Accounts.Recovery.VerifyRecoveryProof;
using Aspiready.Api.Features.Accounts.RecoveryKey.AcknowledgeRecoveryKey;
using Aspiready.Api.Features.Accounts.RecoveryKey.RegenerateRecoveryKey;
using Aspiready.Api.Features.Accounts.Security.GetAccountSecurity;
using Aspiready.Api.Features.Accounts.Sessions.EndOtherSessions;
using Aspiready.Api.Features.Accounts.Sessions.EndSession;
using Aspiready.Api.Features.Accounts.Sessions.ListSessions;
using Aspiready.Api.Features.Accounts.Sessions.SignOut;
using Aspiready.Api.Features.Accounts.SignIn.CancelSignInChallenge;
using Aspiready.Api.Features.Accounts.SignIn.CreateSignInOptions;
using Aspiready.Api.Features.Accounts.SignIn.GetSignInChallenge;
using Aspiready.Api.Features.Accounts.SignIn.SignInWithPasskey;
using Aspiready.Api.Features.Accounts.SignIn.VerifySignInCode;
using Aspiready.Api.Features.Accounts.Totp.ConfirmTotpEnrollment;
using Aspiready.Api.Features.Accounts.Totp.DisableTotp;
using Aspiready.Api.Features.Accounts.Totp.StartTotpEnrollment;
using Aspiready.Api.Features.Invitations.Acceptance.AcceptInvitation;
using Aspiready.Api.Features.Invitations.Acceptance.CreatePasskeyOptions;
using Aspiready.Api.Features.Invitations.Acceptance.ExchangeInvitationToken;
using Aspiready.Api.Features.Invitations.Acceptance.GetCurrentInvitation;
using Aspiready.Api.Features.Invitations.Acceptance.JoinOrganization;
using Aspiready.Api.Features.Invitations.Management.ChangeOrganizationInvitationRecipient;
using Aspiready.Api.Features.Invitations.Management.ResendOrganizationInvitation;
using Aspiready.Api.Features.Invitations.Management.RevokeOrganizationInvitation;
using Aspiready.Api.Features.Invitations.MemberInvitations.CancelMemberInvitation;
using Aspiready.Api.Features.Invitations.MemberInvitations.ChangeMemberInvitationRecipient;
using Aspiready.Api.Features.Invitations.MemberInvitations.InviteMember;
using Aspiready.Api.Features.Invitations.MemberInvitations.ListPendingMemberInvitations;
using Aspiready.Api.Features.Invitations.MemberInvitations.ResendMemberInvitation;
using Aspiready.Api.Features.Notes.Reading.GetNote;
using Aspiready.Api.Features.Notes.Reading.ListNotes;
using Aspiready.Api.Features.Notes.Writing.CreateNote;
using Aspiready.Api.Features.Notes.Writing.DeleteNote;
using Aspiready.Api.Features.Notes.Writing.EditNote;
using Aspiready.Api.Features.Organizations.Configuration.ConfigureOrganization;
using Aspiready.Api.Features.Organizations.Details.GetOrganization;
using Aspiready.Api.Features.Organizations.Listing.ListMyOrganizations;
using Aspiready.Api.Features.Organizations.Logo.GetOrganizationLogo;
using Aspiready.Api.Features.Organizations.Logo.RemoveOrganizationLogo;
using Aspiready.Api.Features.Organizations.Logo.UploadOrganizationLogo;
using Aspiready.Api.Features.Organizations.Members.BlockMember;
using Aspiready.Api.Features.Organizations.Members.ChangeMemberRole;
using Aspiready.Api.Features.Organizations.Members.GetMember;
using Aspiready.Api.Features.Organizations.Members.ListBlockedMembers;
using Aspiready.Api.Features.Organizations.Members.ListMembers;
using Aspiready.Api.Features.Organizations.Members.RemoveMember;
using Aspiready.Api.Features.Organizations.Members.UnblockMember;
using Aspiready.Api.Features.Organizations.Settings.RenameOrganization;
using Aspiready.Api.Features.Platform.Accounts.BlockAccount;
using Aspiready.Api.Features.Platform.Accounts.GetPlatformAccount;
using Aspiready.Api.Features.Platform.Accounts.GrantPlatformAdministrator;
using Aspiready.Api.Features.Platform.Accounts.ListPlatformAccountOrganizations;
using Aspiready.Api.Features.Platform.Accounts.ListPlatformAccounts;
using Aspiready.Api.Features.Platform.Accounts.RevokePlatformAdministrator;
using Aspiready.Api.Features.Platform.Accounts.UnblockAccount;
using Aspiready.Api.Features.Platform.Localization.GetLocalizationSettings;
using Aspiready.Api.Features.Platform.Organizations.CreateOrganization;
using Aspiready.Api.Features.Platform.Organizations.GetPlatformOrganization;
using Aspiready.Api.Features.Platform.Organizations.ListPlatformOrganizationInvitations;
using Aspiready.Api.Features.Platform.Organizations.ListPlatformOrganizationMembers;
using Aspiready.Api.Features.Platform.Organizations.ListPlatformOrganizations;
using Aspiready.Api.Features.Platform.Organizations.ReactivateOrganization;
using Aspiready.Api.Features.Platform.Organizations.SuspendOrganization;
using Aspiready.Api.Features.Platform.Support.GetSupportContacts;
using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.RateLimiting;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Features.Organizations.Workspace;
using Aspiready.Core.Features.Platform.Support;
using Aspiready.Core.Infrastructure.Hosting;
using Aspiready.Core.Infrastructure.Messaging;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Core.Infrastructure.Storage;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

_ = builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);

builder.UsePlaceholderSettings();
builder.AddHostDefaults();
builder.AddApiTelemetry();
builder.AddForwardedHeadersDefaults();
builder.AddPlatformPersistence();
builder.AddObjectStorage();
builder.AddMessaging();
builder.AddApiIdentity();
builder.AddSupportOptions();
builder.AddOrganizationOptions();
builder.AddOrganizationWorkspace();
builder.AddValkeyRateLimiting();
builder.AddPostgresAndRabbitMqReadiness();
builder.AddApiProblemDetails();
builder.WithoutBackgroundServices();

WebApplication app = builder.Build();

app.UseForwardedHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseMiddleware<NoStoreMiddleware>();
app.UseAuthentication();
app.UseGeneralRateLimits();
app.UseAuthorization();

app.MapHealthEndpoints();
app.MapApiReference();
app.MapAntiforgeryEndpoints();
app.MapGetLocalizationSettings();
app.MapGetSupportContacts();

RouteGroupBuilder tokenExchange = app.MapGroup("/api/invitations")
    .WithTags("Invitations")
    .RequireRateLimit(RateLimitPolicies.TokenExchange)
    .AddEndpointFilter<AntiforgeryEndpointFilter>();

_ = tokenExchange.MapExchangeInvitationToken();

RouteGroupBuilder invitations = app.MapGroup("/api/invitations")
    .WithTags("Invitations")
    .RequireRateLimit(RateLimitPolicies.Invitations)
    .AddEndpointFilter<AntiforgeryEndpointFilter>();

_ = invitations.MapGetCurrentInvitation();
_ = invitations.MapCreatePasskeyOptions();
_ = invitations.MapAcceptInvitation();
_ = invitations.MapJoinOrganization();

RouteGroupBuilder signInOptions = app.MapGroup("/api/auth/sign-in")
    .WithTags("Authentication")
    .RequireRateLimit(RateLimitPolicies.SignInOptions)
    .AddEndpointFilter<AntiforgeryEndpointFilter>();

_ = signInOptions.MapCreateSignInOptions();

RouteGroupBuilder signIn = app.MapGroup("/api/auth/sign-in")
    .WithTags("Authentication")
    .RequireRateLimit(RateLimitPolicies.SignIn)
    .AddEndpointFilter<AntiforgeryEndpointFilter>();

_ = signIn.MapSignInWithPasskey();
_ = signIn.MapGetSignInChallenge();
_ = signIn.MapCancelSignInChallenge();

RouteGroupBuilder signInCode = app.MapGroup("/api/auth/sign-in")
    .WithTags("Authentication")
    .RequireRateLimit(RateLimitPolicies.TotpVerification, RateLimitPartitions.ClientAddressAndAccount)
    .AddEndpointFilter<AntiforgeryEndpointFilter>();

_ = signInCode.MapVerifySignInCode();

RouteGroupBuilder recoveryRequests = app.MapGroup("/api/auth/recovery")
    .WithTags("Recovery")
    .RequireRateLimit(RateLimitPolicies.RecoveryRequests)
    .AddEndpointFilter<AntiforgeryEndpointFilter>();

_ = recoveryRequests.MapStartRecovery();
_ = recoveryRequests.MapResendRecoveryCode();

RouteGroupBuilder recoveryVerification = app.MapGroup("/api/auth/recovery")
    .WithTags("Recovery")
    .RequireRateLimit(RateLimitPolicies.RecoveryVerification)
    .AddEndpointFilter<AntiforgeryEndpointFilter>();

_ = recoveryVerification.MapVerifyRecoveryProof();

RouteGroupBuilder recoverySession = app.MapGroup("/api/auth/recovery")
    .WithTags("Recovery")
    .RequireRateLimit(RateLimitPolicies.RecoverySession)
    .AddEndpointFilter<AntiforgeryEndpointFilter>();

_ = recoverySession.MapGetRecovery();
_ = recoverySession.MapCancelRecovery();
_ = recoverySession.MapCreateRecoveryPasskeyOptions();
_ = recoverySession.MapRegisterRecoveryPasskey();
_ = recoverySession.MapStartRecoveryTotp();
_ = recoverySession.MapCompleteRecovery();

RouteGroupBuilder recoveryTotp = app.MapGroup("/api/auth/recovery")
    .WithTags("Recovery")
    .RequireRateLimit(RateLimitPolicies.TotpVerification)
    .AddEndpointFilter<AntiforgeryEndpointFilter>();

_ = recoveryTotp.MapConfirmRecoveryTotp();

RouteGroupBuilder authenticated = app.MapGroup("/api/auth")
    .WithTags("Authentication")
    .RequireAuthorization()
    .AddEndpointFilter<AntiforgeryEndpointFilter>();

_ = authenticated.MapSignOut();

RouteGroupBuilder account = app.MapGroup("/api/account")
    .WithTags("Account")
    .RequireAuthorization()
    .AddEndpointFilter<AntiforgeryEndpointFilter>();

_ = account.MapAcknowledgeRecoveryKey();
_ = account.MapRegenerateRecoveryKey();
_ = account.MapGetAccountSecurity();
_ = account.MapGetProfile();
_ = account.MapGetAccountDeletion();
_ = account.MapCancelEmailChange();
_ = account.MapListSessions();
_ = account.MapEndSession();
_ = account.MapEndOtherSessions();

RouteGroupBuilder profileChanges = account.MapGroup(string.Empty)
    .WithTags("Account")
    .RequireRateLimit(RateLimitPolicies.ProfileChanges, RateLimitPartitions.Account);

_ = profileChanges.MapChangeName();
_ = profileChanges.MapChangeLanguage();
_ = profileChanges.MapChangeAppearance();
_ = profileChanges.MapRemoveAccountPhoto();

RouteGroupBuilder photoUploads = account.MapGroup(string.Empty)
    .WithTags("Account")
    .RequireRateLimit(RateLimitPolicies.PhotoUploads, RateLimitPartitions.Account);

_ = photoUploads.MapUploadAccountPhoto();

RouteGroupBuilder emailChangeRequests = account.MapGroup(string.Empty)
    .WithTags("Account")
    .RequireRateLimit(RateLimitPolicies.EmailChangeRequests, RateLimitPartitions.Account);

_ = emailChangeRequests.MapRequestEmailChange();
_ = emailChangeRequests.MapResendEmailChangeCode();

RouteGroupBuilder emailChangeVerification = account.MapGroup(string.Empty)
    .WithTags("Account")
    .RequireRateLimit(RateLimitPolicies.EmailChangeVerification, RateLimitPartitions.Account);

_ = emailChangeVerification.MapConfirmEmailChange();

RouteGroupBuilder accountDeletion = account.MapGroup(string.Empty)
    .WithTags("Account")
    .RequireRateLimit(RateLimitPolicies.AccountDeletion, RateLimitPartitions.Account);

_ = accountDeletion.MapDeleteAccount();

RouteGroupBuilder accounts = app.MapGroup("/api/accounts")
    .WithTags("Account")
    .RequireAuthorization()
    .AddEndpointFilter<AntiforgeryEndpointFilter>();

_ = accounts.MapGetAccountPhoto();

RouteGroupBuilder organizations = app.MapGroup("/api/organizations")
    .WithTags("Organizations")
    .RequireAuthorization()
    .AddEndpointFilter<AntiforgeryEndpointFilter>();

_ = organizations.MapListMyOrganizations();
_ = organizations.MapGetOrganization();
_ = organizations.MapRemoveOrganizationLogo();
_ = organizations.MapGetOrganizationLogo();
_ = organizations.MapListMembers();
_ = organizations.MapGetMember();
_ = organizations.MapListBlockedMembers();
_ = organizations.MapListPendingMemberInvitations();
_ = organizations.MapCancelMemberInvitation();

RouteGroupBuilder organizationChanges = app.MapGroup("/api/organizations")
    .WithTags("Organizations")
    .RequireAuthorization()
    .RequireRateLimit(RateLimitPolicies.OrganizationChanges, RateLimitPartitions.Account)
    .AddEndpointFilter<AntiforgeryEndpointFilter>();

_ = organizationChanges.MapConfigureOrganization();
_ = organizationChanges.MapRenameOrganization();

RouteGroupBuilder membershipChanges = app.MapGroup("/api/organizations")
    .WithTags("Organizations")
    .RequireAuthorization()
    .RequireRateLimit(RateLimitPolicies.MembershipChanges, RateLimitPartitions.Account)
    .AddEndpointFilter<AntiforgeryEndpointFilter>();

_ = membershipChanges.MapChangeMemberRole();
_ = membershipChanges.MapBlockMember();
_ = membershipChanges.MapUnblockMember();
_ = membershipChanges.MapRemoveMember();

RouteGroupBuilder noteReading = app.MapGroup("/api/organizations")
    .WithTags("Notes")
    .RequireAuthorization()
    .AddEndpointFilter<AntiforgeryEndpointFilter>();

_ = noteReading.MapListNotes();
_ = noteReading.MapGetNote();

RouteGroupBuilder noteChanges = app.MapGroup("/api/organizations")
    .WithTags("Notes")
    .RequireAuthorization()
    .RequireRateLimit(RateLimitPolicies.NoteChanges, RateLimitPartitions.Account)
    .AddEndpointFilter<AntiforgeryEndpointFilter>();

_ = noteChanges.MapCreateNote();
_ = noteChanges.MapEditNote();
_ = noteChanges.MapDeleteNote();

RouteGroupBuilder memberInvitations = app.MapGroup("/api/organizations")
    .WithTags("Organizations")
    .RequireAuthorization()
    .RequireRateLimit(RateLimitPolicies.OrganizationInvitations, RateLimitPartitions.Account)
    .RequireRateLimit(RateLimitPolicies.OrganizationInvitationSending, RateLimitPartitions.Organization)
    .AddEndpointFilter<AntiforgeryEndpointFilter>();

_ = memberInvitations.MapInviteMember();
_ = memberInvitations.MapResendMemberInvitation();
_ = memberInvitations.MapChangeMemberInvitationRecipient();

RouteGroupBuilder organizationLogoUploads = app.MapGroup("/api/organizations")
    .WithTags("Organizations")
    .RequireAuthorization()
    .RequireRateLimit(RateLimitPolicies.LogoUploads, RateLimitPartitions.Account)
    .AddEndpointFilter<AntiforgeryEndpointFilter>();

_ = organizationLogoUploads.MapUploadOrganizationLogo();

RouteGroupBuilder platformAccounts = app.MapGroup("/api/platform/accounts")
    .WithTags("Platform")
    .RequireAuthorization()
    .AddEndpointFilter<AntiforgeryEndpointFilter>();

_ = platformAccounts.MapListPlatformAccounts();
_ = platformAccounts.MapGetPlatformAccount();
_ = platformAccounts.MapListPlatformAccountOrganizations();

RouteGroupBuilder platformAccountChanges = app.MapGroup("/api/platform/accounts")
    .WithTags("Platform")
    .RequireAuthorization()
    .RequireRateLimit(RateLimitPolicies.PlatformChanges, RateLimitPartitions.Account)
    .AddEndpointFilter<AntiforgeryEndpointFilter>();

_ = platformAccountChanges.MapBlockAccount();
_ = platformAccountChanges.MapUnblockAccount();
_ = platformAccountChanges.MapGrantPlatformAdministrator();
_ = platformAccountChanges.MapRevokePlatformAdministrator();

RouteGroupBuilder platformOrganizationCreation = app.MapGroup("/api/platform/organizations")
    .WithTags("Platform")
    .RequireAuthorization()
    .RequireRateLimit(RateLimitPolicies.OrganizationCreation, RateLimitPartitions.Account)
    .AddEndpointFilter<AntiforgeryEndpointFilter>();

_ = platformOrganizationCreation.MapCreateOrganization();

RouteGroupBuilder platformOrganizations = app.MapGroup("/api/platform/organizations")
    .WithTags("Platform")
    .RequireAuthorization()
    .AddEndpointFilter<AntiforgeryEndpointFilter>();

_ = platformOrganizations.MapListPlatformOrganizations();
_ = platformOrganizations.MapGetPlatformOrganization();
_ = platformOrganizations.MapListPlatformOrganizationMembers();
_ = platformOrganizations.MapListPlatformOrganizationInvitations();

RouteGroupBuilder platformOrganizationChanges = app.MapGroup("/api/platform/organizations")
    .WithTags("Platform")
    .RequireAuthorization()
    .RequireRateLimit(RateLimitPolicies.PlatformChanges, RateLimitPartitions.Account)
    .AddEndpointFilter<AntiforgeryEndpointFilter>();

_ = platformOrganizationChanges.MapRevokeOrganizationInvitation();
_ = platformOrganizationChanges.MapSuspendOrganization();
_ = platformOrganizationChanges.MapReactivateOrganization();

RouteGroupBuilder platformInvitations = app.MapGroup("/api/platform/organizations")
    .WithTags("Platform")
    .RequireAuthorization()
    .RequireRateLimit(RateLimitPolicies.OrganizationInvitations, RateLimitPartitions.Account)
    .AddEndpointFilter<AntiforgeryEndpointFilter>();

_ = platformInvitations.MapResendOrganizationInvitation();
_ = platformInvitations.MapChangeOrganizationInvitationRecipient();

RouteGroupBuilder grants = account.MapGroup("/grants")
    .WithTags("Grants")
    .RequireRateLimit(RateLimitPolicies.Grants, RateLimitPartitions.ClientAddressAndAccount);

_ = grants.MapBeginGrant();
_ = grants.MapVerifyGrantPasskey();

RouteGroupBuilder grantCodes = account.MapGroup("/grants")
    .WithTags("Grants")
    .RequireRateLimit(RateLimitPolicies.TotpVerification, RateLimitPartitions.ClientAddressAndAccount);

_ = grantCodes.MapVerifyGrantCode();

RouteGroupBuilder totpGrants = account.MapGroup("/totp")
    .WithTags("TOTP")
    .RequireRateLimit(RateLimitPolicies.Grants, RateLimitPartitions.ClientAddressAndAccount);

_ = totpGrants.MapStartTotpEnrollment();

RouteGroupBuilder totpCodes = account.MapGroup("/totp")
    .WithTags("TOTP")
    .RequireRateLimit(RateLimitPolicies.TotpVerification, RateLimitPartitions.ClientAddressAndAccount);

_ = totpCodes.MapConfirmTotpEnrollment();

RouteGroupBuilder totp = account.MapGroup("/totp").WithTags("TOTP");

_ = totp.MapDisableTotp();

await app.RunAsync().ConfigureAwait(false);