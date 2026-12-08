using Aspiready.Core.Features.Invitations;
using Aspiready.Core.Features.Organizations;

namespace Aspiready.Tests.Support;

internal sealed record SeededOrganization(Organization Organization, Invitation Invitation, string? Token);