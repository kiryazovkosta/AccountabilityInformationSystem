using System.Net;
using System.Net.Http.Json;
using AccountabilityInformationSystem.Api.Domain.Entities.Identity;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace AccountabilityInformationSystem.IntegrationTests.Features.Security;

/// <summary>
/// AIS-006: who may call what. Every endpoint the API maps must be listed in <see cref="Matrix"/>, so a new
/// endpoint fails <see cref="EveryMappedEndpoint_ShouldBeInTheAccessMatrix"/> until someone decides its access.
/// Each listed endpoint is then called for real as anonymous, Member, FlowUser and Admin.
/// Ownership between two users of the same role is covered by WarrantyRecordOwnershipTests.
/// </summary>
[Collection(AisWithAutoEmailConfirmIntegrationTestCollection.Name)]
public sealed class EndpointAccessMatrixTests(AisWithAutoEmailConfirmWebApplicationFactory factory)
{
    private const string Anonymous = "Anonymous";
    private const string AnySignedIn = "AnySignedIn";
    private const string MasterData = $"{Role.Admin},{Role.FlowUser}";
    private const string FlowOnly = $"{Role.Admin},{Role.FlowUser}";
    private const string AdminOnly = Role.Admin;
    private const string UnknownId = "does-not-exist";

    // Infrastructure endpoints, not part of the API contract (OpenAPI and Scalar exposure is AIS-015).
    private static readonly string[] IgnoredPrefixes = ["/health", "/alive", "/openapi", "/scalar"];

    private static readonly Dictionary<string, string> Matrix = new()
    {
        // Sign-in flows run before there is a session.
        ["POST /api/identity/auth/register"] = Anonymous,
        ["POST /api/identity/auth/login"] = Anonymous,
        ["POST /api/identity/auth/refresh"] = Anonymous,
        ["GET /api/identity/auth/confirm-email"] = Anonymous,
        ["POST /api/identity/auth/2fa/setup"] = Anonymous,
        ["POST /api/identity/auth/2fa/verify"] = Anonymous,
        ["POST /api/identity/auth/2fa/new-device"] = Anonymous,
        ["POST /api/identity/auth/forgot-password"] = Anonymous,
        ["POST /api/identity/auth/reset-password"] = Anonymous,
        ["POST /api/identity/auth/resend-email-confirmation"] = Anonymous,
        ["GET /api/identity/auth/csrf-token"] = Anonymous,
        ["POST /api/identity/auth/logout"] = Anonymous,

        // The caller's own account.
        ["POST /api/identity/auth/change-password"] = AnySignedIn,
        ["GET /api/identity/users/me"] = AnySignedIn,
        ["GET /api/identity/users/{id}"] = AdminOnly,
        ["GET /api/admin/users"] = AdminOnly,
        ["POST /api/admin/users/{id}/lock"] = AdminOnly,
        ["POST /api/admin/users/{id}/unlock"] = AdminOnly,
        ["POST /api/admin/users/{id}/reset-two-factor"] = AdminOnly,
        ["PUT /api/admin/users/{id}/roles"] = AdminOnly,

        // Master data: everyone reads, Admin and FlowUser write (AIS-003).
        ["GET /api/warehouses"] = AnySignedIn,
        ["GET /api/warehouses/{id}"] = AnySignedIn,
        ["POST /api/warehouses"] = MasterData,
        ["PUT /api/warehouses/{id}"] = MasterData,
        ["DELETE /api/warehouses/{id}"] = MasterData,
        ["GET /api/product-types"] = AnySignedIn,
        ["GET /api/product-types/{id}"] = AnySignedIn,
        ["POST /api/product-types"] = MasterData,
        ["GET /api/excise/ap-codes"] = AnySignedIn,
        ["GET /api/excise/ap-codes/{id}"] = AnySignedIn,
        ["POST /api/excise/ap-codes"] = MasterData,
        ["POST /api/excise/ap-codes/batch"] = MasterData,
        ["PUT /api/excise/ap-codes/{id}"] = MasterData,
        ["PATCH /api/excise/ap-codes/{id}/toggle-status"] = MasterData,
        ["GET /api/excise/brand-names"] = AnySignedIn,
        ["GET /api/excise/brand-names/{id}"] = AnySignedIn,
        ["POST /api/excise/brand-names"] = MasterData,
        ["POST /api/excise/brand-names/batch"] = MasterData,
        ["PUT /api/excise/brand-names/{id}"] = MasterData,
        ["PATCH /api/excise/brand-names/{id}/toggle-status"] = MasterData,
        ["GET /api/excise/cn-codes"] = AnySignedIn,
        ["GET /api/excise/cn-codes/{id}"] = AnySignedIn,
        ["POST /api/excise/cn-codes"] = MasterData,
        ["POST /api/excise/cn-codes/batch"] = MasterData,
        ["PUT /api/excise/cn-codes/{id}"] = MasterData,
        ["PATCH /api/excise/cn-codes/{id}/toggle-status"] = MasterData,

        // Flow (measurement) data.
        ["GET /api/flow/ikunks"] = FlowOnly,
        ["GET /api/flow/ikunks/{id}"] = FlowOnly,
        ["POST /api/flow/ikunks"] = FlowOnly,
        ["PUT /api/flow/ikunks/{id}"] = FlowOnly,
        ["GET /api/flow/measuring-points"] = FlowOnly,
        ["GET /api/flow/measuring-points/{id}"] = FlowOnly,
        ["POST /api/flow/measuring-points"] = FlowOnly,
        ["PUT /api/flow/measuring-points/{id}"] = FlowOnly,
        ["PUT /api/flow/measuring-points/{id}/deactivate"] = FlowOnly,
        ["GET /api/flow/measuring-points/transports"] = FlowOnly,
        ["GET /api/flow/measuring-points/flow-directions"] = FlowOnly,
        ["GET /api/flow/measuring-points-data"] = FlowOnly,
        ["GET /api/flow/measuring-points-data/{id}"] = FlowOnly,
        ["POST /api/flow/measuring-points-data"] = FlowOnly,

        // Family: records are private per user (AIS-001); any user may add a brand, only Admin deletes one.
        ["GET /api/family/warranty-records"] = AnySignedIn,
        ["GET /api/family/warranty-records/{id}"] = AnySignedIn,
        ["POST /api/family/warranty-records"] = AnySignedIn,
        ["DELETE /api/family/warranty-records/{id}"] = AnySignedIn,
        ["GET /api/family/warranty-brands"] = AnySignedIn,
        ["GET /api/family/warranty-brands/{id}"] = AnySignedIn,
        ["POST /api/family/warranty-brands"] = AnySignedIn,
        ["DELETE /api/family/warranty-brands/{id}"] = AdminOnly,
    };

    private static IEnumerable<string> ProtectedKeys => Matrix.Where(entry => entry.Value != Anonymous).Select(entry => entry.Key);

    public static TheoryData<string> ProtectedEndpoints => [.. ProtectedKeys];

    public static TheoryData<string, string> ProtectedEndpointsByRole =>
        new(ProtectedKeys.SelectMany(key => new[] { Role.Member, Role.FlowUser, Role.Admin }.Select(role => (key, role))));

    [Fact]
    public void EveryMappedEndpoint_ShouldBeInTheAccessMatrix()
    {
        // Arrange
        HashSet<string> mapped = GetMappedEndpoints().Keys.ToHashSet();

        // Act
        string[] missing = [.. mapped.Where(key => !Matrix.ContainsKey(key)).Order()];
        string[] stale = [.. Matrix.Keys.Where(key => !mapped.Contains(key)).Order()];

        // Assert
        Assert.True(missing.Length == 0, "Add these endpoints to the access matrix: " + string.Join(", ", missing));
        Assert.True(stale.Length == 0, "These matrix entries match no endpoint: " + string.Join(", ", stale));
    }

    [Fact]
    public void EndpointMetadata_ShouldMatchTheAccessMatrix()
    {
        // Arrange
        Dictionary<string, List<RouteEndpoint>> mapped = GetMappedEndpoints();
        List<string> mismatches = [];

        // Act
        foreach ((string key, string expected) in Matrix)
        {
            if (!mapped.TryGetValue(key, out List<RouteEndpoint>? endpoints))
            {
                continue;
            }

            foreach (RouteEndpoint endpoint in endpoints)
            {
                string actual = DescribeAccess(endpoint);
                if (actual != expected)
                {
                    mismatches.Add($"{key}: expected {expected}, mapped as {actual}");
                }
            }
        }

        // Assert
        Assert.Empty(mismatches);
    }

    [Theory]
    [MemberData(nameof(ProtectedEndpoints))]
    public async Task ProtectedEndpoint_ShouldReturnUnauthorized_ForAnonymousCaller(string endpoint)
    {
        // Arrange
        HttpClient client = factory.CreateClient();

        // Act
        HttpResponseMessage response = await SendAsync(client, endpoint);

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(ProtectedEndpointsByRole))]
    public async Task ProtectedEndpoint_ShouldAllowOrForbid_ByRole(string endpoint, string role)
    {
        // Arrange
        HttpClient client = await ClientForAsync(role);
        bool allowed = Matrix[endpoint] == AnySignedIn || Matrix[endpoint].Split(',').Contains(role);

        // Act
        HttpResponseMessage response = await SendAsync(client, endpoint);

        // Assert
        Assert.NotEqual(HttpStatusCode.Unauthorized, response.StatusCode);
        if (allowed)
        {
            Assert.NotEqual(HttpStatusCode.Forbidden, response.StatusCode);
        }
        else
        {
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }
    }

    private Dictionary<string, List<RouteEndpoint>> GetMappedEndpoints()
    {
        _ = factory.CreateClient();
        EndpointDataSource dataSource = factory.Services.GetRequiredService<EndpointDataSource>();
        return dataSource.Endpoints
            .OfType<RouteEndpoint>()
            .Select(endpoint => (endpoint, route: "/" + endpoint.RoutePattern.RawText!.TrimStart('/')))
            .Where(item => !IgnoredPrefixes.Any(prefix => item.route.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
            .SelectMany(item => (item.endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? ["*"])
                .Select(method => (key: $"{method} {item.route}", item.endpoint)))
            .GroupBy(item => item.key)
            .ToDictionary(group => group.Key, group => group.Select(item => item.endpoint).ToList());
    }

    private static string DescribeAccess(RouteEndpoint endpoint)
    {
        if (endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null)
        {
            return Anonymous;
        }

        string[] roles =
        [
            .. endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>()
                .Where(data => !string.IsNullOrWhiteSpace(data.Roles))
                .SelectMany(data => data.Roles!.Split(',', StringSplitOptions.TrimEntries))
                .Distinct()
        ];
        if (roles.Length > 0)
        {
            return string.Join(",", roles);
        }

        return endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Any() ? AnySignedIn : "NoAuthorization";
    }

    private async Task<HttpClient> ClientForAsync(string role) => role switch
    {
        Role.Member => await factory.CreateAuthenticatedClientWithout2FaAsync("matrixmember"),
        _ => await factory.CreateAuthenticatedClientInRoleAsync(role, $"matrix{role.ToLowerInvariant()}")
    };

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, string endpoint)
    {
        string[] parts = endpoint.Split(' ', 2);
        string url = parts[1].Replace("{id}", UnknownId, StringComparison.Ordinal);
        using HttpRequestMessage request = new(new HttpMethod(parts[0]), url);
        if (parts[0] is "POST" or "PUT" or "PATCH")
        {
            request.Content = JsonContent.Create(new { });
        }

        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }
}
