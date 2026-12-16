using Aspiready.Core.Features.Organizations.Workspace;

namespace Aspiready.Core.Features.Notes.Writing.CreateNote;

public sealed record CreateNoteCommand(OrganizationMember Actor, string Title, string Body);