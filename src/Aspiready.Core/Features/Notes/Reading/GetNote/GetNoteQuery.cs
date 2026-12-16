using Aspiready.Core.Features.Organizations.Workspace;

namespace Aspiready.Core.Features.Notes.Reading.GetNote;

public sealed record GetNoteQuery(OrganizationMember Actor, Guid NoteId);