using Aspiready.Core.Features.Organizations.Workspace;

namespace Aspiready.Core.Features.Notes.Writing.DeleteNote;

public sealed record DeleteNoteCommand(OrganizationMember Actor, Guid NoteId);