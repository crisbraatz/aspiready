using Aspiready.Core.Features.Organizations.Workspace;

namespace Aspiready.Core.Features.Notes.Writing.EditNote;

public sealed record EditNoteCommand(OrganizationMember Actor, Guid NoteId, string Title, string Body, uint? ExpectedVersion);