using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;

namespace Anvil.Api.Access;

public static class AccessSetup
{
    public static IServiceCollection AddTailscaleAccess(this IServiceCollection services, AccessOptions access)
    {
        services.AddAuthentication(TailscaleAuthentication.SchemeName)
            .AddScheme<AuthenticationSchemeOptions, TailscaleAuthentication>(TailscaleAuthentication.SchemeName, configureOptions: null);
        services.AddAuthorization(options =>
        {
            if (access.IsRestricted)
            {
                options.FallbackPolicy = AllowedUsersPolicy(access.AllowedLogins);
            }
        });
        return services;
    }

    private static AuthorizationPolicy AllowedUsersPolicy(IReadOnlySet<string> allowedLogins) =>
        new AuthorizationPolicyBuilder(TailscaleAuthentication.SchemeName)
            .RequireAuthenticatedUser()
            .RequireAssertion(context => context.User.Identity?.Name is { } login && allowedLogins.Contains(login))
            .Build();
}
