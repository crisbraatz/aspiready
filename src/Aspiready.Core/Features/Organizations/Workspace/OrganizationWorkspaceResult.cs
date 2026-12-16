namespace Aspiready.Core.Features.Organizations.Workspace;

public sealed record OrganizationWorkspaceResult<TResult>(OrganizationWorkspaceOutcome Outcome, TResult? Value);