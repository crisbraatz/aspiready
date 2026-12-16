using Aspiready.Core.Features.Organizations.People;

namespace Aspiready.Core.Features.Notes;

public sealed record NoteSummary(Guid Id, string Title, string Excerpt, OrganizationPerson Author, DateTimeOffset EditedAt);