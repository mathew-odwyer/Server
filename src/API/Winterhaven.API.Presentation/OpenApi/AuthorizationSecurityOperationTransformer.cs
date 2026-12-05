using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using Winterhaven.API.Presentation.Authentication;

namespace Winterhaven.API.Presentation.OpenApi;

internal sealed class AuthorizationSecurityOperationTransformer : IOpenApiOperationTransformer
{
    public Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        var endpointMetadata = context.Description.ActionDescriptor.EndpointMetadata;

        // Anonymous endpoints do not require credentials, even when authorization metadata is also present.
        if (endpointMetadata.OfType<IAllowAnonymous>().Any())
        {
            return Task.CompletedTask;
        }

        var authorizeData = endpointMetadata.OfType<IAuthorizeData>().ToArray();

        if (authorizeData.Length == 0)
        {
            return Task.CompletedTask;
        }

        var authenticationSchemes = authorizeData
            .SelectMany(data => string.IsNullOrWhiteSpace(data.AuthenticationSchemes)
                ? [WinterhavenBearerDefaults.Name]
                : data.AuthenticationSchemes.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .SelectMany(scheme => scheme switch
            {
                JwtBearerDefaults.AuthenticationScheme => [JwtBearerDefaults.AuthenticationScheme],
                WinterhavenBearerDefaults.ServerAuthenticationScheme => [WinterhavenBearerDefaults.ServerAuthenticationScheme],
                WinterhavenBearerDefaults.Name =>
                [
                    JwtBearerDefaults.AuthenticationScheme,
                    WinterhavenBearerDefaults.ServerAuthenticationScheme,
                ],
                _ => Array.Empty<string>(),
            })
            .Distinct(StringComparer.Ordinal);

        operation.Security ??= [];

        // Each requirement is an alternative, so the default policy accepts either JWT or API key.
        foreach (string? scheme in authenticationSchemes)
        {
            operation.Security.Add(new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference(scheme, context.Document)] = [],
            });
        }

        return Task.CompletedTask;
    }
}
