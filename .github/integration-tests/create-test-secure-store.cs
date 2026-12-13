#!/usr/bin/env dotnet
// Creates a throwaway SecureStore for the integration tests (README section 2.8), and for the
// Kind environments when deploy/scripts/create-secrets.sh runs with GENERATE_SECURE_STORE=1
// (README section 6) and for the OpenTofu platform stack in CI (.github/scripts/opentofu-ci-inputs.sh).
//
// The image contains no secrets, and no CI job uses repository secrets, so the API container of the
// test run gets a store with test values instead: the credentials of the run's own throwaway database,
// a placeholder Resend key (the emails go to the Resend stub, which ignores it) and random token secrets.
//
// Usage: dotnet run .github/integration-tests/create-test-secure-store.cs -- <store path> <key file path>
// Reads POSTGRES_USER and POSTGRES_PASSWORD from the environment.
//
// The package version must match SecureStore in Backend/Directory.Packages.props, which Dependabot
// keeps up to date; update this line in the same change.
#:package SecureStore@1.3.0

using System.Security.Cryptography;
using NeoSmart.SecureStore;

if (args.Length != 2)
{
    Console.Error.WriteLine("Usage: dotnet run create-test-secure-store.cs -- <store path> <key file path>");
    return 2;
}

string databaseUsername = GetRequired("POSTGRES_USER");
string databasePassword = GetRequired("POSTGRES_PASSWORD");

using SecretsManager secretsManager = SecretsManager.CreateStore();
secretsManager.GenerateKey();

secretsManager.Set("ConnectionStrings:DefaultUsername", databaseUsername);
secretsManager.Set("ConnectionStrings:DefaultPassword", databasePassword);
secretsManager.Set("Resend:ApiKey", "integration-tests-resend-stub");

foreach (string name in new[] { "EmailVerification", "JsonWeb", "PasswordReset", "Refresh" })
{
    secretsManager.Set($"TokenSecrets:{name}", Convert.ToBase64String(RandomNumberGenerator.GetBytes(48)));
}

secretsManager.SaveStore(args[0]);
secretsManager.ExportKey(args[1]);

Console.WriteLine($"Created the throwaway store {args[0]} with the key file {args[1]}.");
return 0;

static string GetRequired(string name)
{
    string? value = Environment.GetEnvironmentVariable(name);

    if (string.IsNullOrWhiteSpace(value))
    {
        throw new InvalidOperationException($"The environment variable '{name}' is required.");
    }

    return value;
}
