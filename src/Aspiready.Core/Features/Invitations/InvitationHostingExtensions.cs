using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Aspiready.Core.Features.Invitations;

public static class InvitationHostingExtensions
{
    public static TBuilder AddInvitationOptions<TBuilder>(this TBuilder builder)
        where TBuilder : IHostApplicationBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);

        _ = builder.Services.AddOptions<InvitationOptions>()
            .Bind(builder.Configuration.GetSection(InvitationOptions.SectionName))
            .Validate(options => options.InstallerValidity > TimeSpan.Zero, "Invitations__InstallerValidity must be greater than zero.")
            .Validate(options => options.OrganizationValidity > TimeSpan.Zero, "Invitations__OrganizationValidity must be greater than zero.")
            .Validate(options => options.MemberValidity > TimeSpan.Zero, "Invitations__MemberValidity must be greater than zero.")
            .ValidateOnStart();

        return builder;
    }
}