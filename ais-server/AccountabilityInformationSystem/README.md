# AccountabilityInformationSystem

All commands below are run from this directory (`ais-server/AccountabilityInformationSystem`).

## Build

```bash
# Build the solution
dotnet build AccountabilityInformationSystem.sln

# Full rebuild (ignores previous build outputs)
dotnet build AccountabilityInformationSystem.sln --no-incremental

# Clean everything first, then rebuild
dotnet clean AccountabilityInformationSystem.sln && dotnet build AccountabilityInformationSystem.sln
```

## Test

```bash
# Build and run all tests
dotnet test AccountabilityInformationSystem.sln

# Run all tests without rebuilding
dotnet test AccountabilityInformationSystem.sln --no-build

# Run a single test project
dotnet test AccountabilityInformationSystem.UnitTests
dotnet test AccountabilityInformationSystem.IntegrationTests

# Run only matching tests, e.g. the auth ones
dotnet test AccountabilityInformationSystem.sln --filter "FullyQualifiedName~Identity.Auth"
```

## Run

```bash
# Start the whole app (API, client, SQL Server, MailPit, Azurite) with Aspire
dotnet run --project AccountabilityInformationSystem.Aspire.AppHost
```

The console prints the Aspire dashboard login URL. In Development, emails are not delivered to real inboxes: they are caught by MailPit, which you can open from the **mailpit** resource in the dashboard.

### First administrator

The API creates an administrator at start-up when `Seeding:AdminEmail` and `Seeding:AdminPassword` are set and no user has that email. The password is not in the repository, so set it once with [user secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets):

```bash
dotnet user-secrets set "Seeding:AdminPassword" "<a strong password>" --project AccountabilityInformationSystem.Api
```

It needs at least 8 characters with an uppercase letter, a lowercase letter, a digit and a symbol. In Azure use the App Service settings `Seeding__AdminEmail`, `Seeding__AdminUsername` and `Seeding__AdminPassword`, and remove the password again after the first start. When there is no administrator and these are empty, the API logs a warning.
