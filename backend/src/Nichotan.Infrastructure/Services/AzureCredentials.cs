using Azure.Core;
using Azure.Identity;

namespace Nichotan.Infrastructure.Services;

/// <summary>
/// How the app signs in to Azure services. In Azure (Container Apps sets IDENTITY_ENDPOINT) it uses its managed identity, picked by
/// AZURE_CLIENT_ID. Elsewhere the managed identity is skipped: probing for it off Azure fails outright instead of falling through,
/// which would stop a developer's "az login" from being used.
/// </summary>
public static class AzureCredentials
{
    public static TokenCredential Create() => new DefaultAzureCredential(new DefaultAzureCredentialOptions
    {
        ExcludeManagedIdentityCredential = string.IsNullOrEmpty(Environment.GetEnvironmentVariable("IDENTITY_ENDPOINT")),
    });
}
