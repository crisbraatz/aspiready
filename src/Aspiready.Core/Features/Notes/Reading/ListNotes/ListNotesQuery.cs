using Aspiready.Core.Features.Organizations.Workspace;

namespace Aspiready.Core.Features.Notes.Reading.ListNotes;

public sealed record ListNotesQuery(OrganizationMember Actor, string Search, int Page);