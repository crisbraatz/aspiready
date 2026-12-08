namespace Aspiready.Core.Features.Organizations;

public sealed class Organization
{
    public Guid Id { get; set; }

    public string? Name { get; set; }

    public string? NormalizedName { get; set; }

    public Guid? LogoObjectId { get; set; }

    public string? LogoContentType { get; set; }

    public DateTimeOffset? ConfiguredAt { get; set; }

    public OrganizationStatus Status { get; set; }

    public bool IsInitial { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public uint Version { get; set; }
}