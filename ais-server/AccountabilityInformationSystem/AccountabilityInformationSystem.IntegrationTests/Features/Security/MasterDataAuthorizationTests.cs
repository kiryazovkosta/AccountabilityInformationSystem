using System.Net;
using System.Net.Http.Json;
using AccountabilityInformationSystem.Api.Domain.Entities.Identity;
using AccountabilityInformationSystem.Api.Features.Family.WarrantyBrands.Create;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure;

namespace AccountabilityInformationSystem.IntegrationTests.Features.Security;

// AIS-003: warehouses, product types and excise nomenclatures are master data that only Admin and FlowUser
// may change; a warranty brand may be added by any user but only deleted by an Admin.
[Collection(AisWithAutoEmailConfirmIntegrationTestCollection.Name)]
public sealed class MasterDataAuthorizationTests(AisWithAutoEmailConfirmWebApplicationFactory factory)
{
    private const string MemberUsername = "masterdatamember";
    private const string FlowUsername = "masterdataflowuser";
    private const string UnknownId = "does-not-exist";

    public static TheoryData<string, string> MasterDataWrites => new()
    {
        { "POST", Routes.Warehouses.Base },
        { "PUT", $"{Routes.Warehouses.Base}/{UnknownId}" },
        { "DELETE", $"{Routes.Warehouses.Base}/{UnknownId}" },
        { "POST", Routes.ProductTypes.Base },
        { "POST", Routes.ExciseNoms.ApCodes.Base },
        { "POST", $"{Routes.ExciseNoms.ApCodes.Base}/batch" },
        { "PUT", $"{Routes.ExciseNoms.ApCodes.Base}/{UnknownId}" },
        { "PATCH", $"{Routes.ExciseNoms.ApCodes.Base}/{UnknownId}/toggle-status" },
        { "POST", Routes.ExciseNoms.BrandNames.Base },
        { "POST", $"{Routes.ExciseNoms.BrandNames.Base}/batch" },
        { "PUT", $"{Routes.ExciseNoms.BrandNames.Base}/{UnknownId}" },
        { "PATCH", $"{Routes.ExciseNoms.BrandNames.Base}/{UnknownId}/toggle-status" },
        { "POST", Routes.ExciseNoms.CnCodes.Base },
        { "POST", $"{Routes.ExciseNoms.CnCodes.Base}/batch" },
        { "PUT", $"{Routes.ExciseNoms.CnCodes.Base}/{UnknownId}" },
        { "PATCH", $"{Routes.ExciseNoms.CnCodes.Base}/{UnknownId}/toggle-status" }
    };

    public static TheoryData<string> MasterDataReads => new()
    {
        Routes.Warehouses.Base,
        Routes.ProductTypes.Base,
        Routes.ExciseNoms.ApCodes.Base,
        Routes.ExciseNoms.BrandNames.Base,
        Routes.ExciseNoms.CnCodes.Base,
        Routes.WarrantyBrands.Base
    };

    [Theory]
    [MemberData(nameof(MasterDataWrites))]
    public async Task MasterDataWrite_ShouldReturnForbidden_ForMember(string method, string url)
    {
        // Arrange
        HttpClient client = await factory.CreateAuthenticatedClientWithout2FaAsync(MemberUsername);

        // Act
        HttpResponseMessage response = await SendEmptyJsonAsync(client, method, url);

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(MasterDataWrites))]
    public async Task MasterDataWrite_ShouldReturnUnauthorized_ForAnonymousCaller(string method, string url)
    {
        // Arrange
        HttpClient client = factory.CreateClient();

        // Act
        HttpResponseMessage response = await SendEmptyJsonAsync(client, method, url);

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(MasterDataWrites))]
    public async Task MasterDataWrite_ShouldPassAuthorization_ForFlowUser(string method, string url)
    {
        // Arrange
        HttpClient client = await factory.CreateAuthenticatedClientInRoleAsync(Role.FlowUser, FlowUsername);

        // Act
        HttpResponseMessage response = await SendEmptyJsonAsync(client, method, url);

        // Assert: the empty body or unknown id is rejected by validation or lookup, not by authorization.
        Assert.NotEqual(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.NotEqual(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.True(
            response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.NotFound,
            $"{method} {url} returned {(int)response.StatusCode}");
    }

    [Theory]
    [MemberData(nameof(MasterDataWrites))]
    public async Task MasterDataWrite_ShouldPassAuthorization_ForAdmin(string method, string url)
    {
        // Arrange
        HttpClient client = await factory.CreateAuthenticatedClientInRoleAsync(Role.Admin);

        // Act
        HttpResponseMessage response = await SendEmptyJsonAsync(client, method, url);

        // Assert
        Assert.True(
            response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.NotFound,
            $"{method} {url} returned {(int)response.StatusCode}");
    }

    [Theory]
    [MemberData(nameof(MasterDataReads))]
    public async Task MasterDataRead_ShouldSucceed_ForMember(string url)
    {
        // Arrange
        HttpClient client = await factory.CreateAuthenticatedClientWithout2FaAsync(MemberUsername);

        // Act
        HttpResponseMessage response = await client.GetAsync(url, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task CreateWarrantyBrand_ShouldSucceed_ForMember()
    {
        // Arrange
        HttpClient client = await factory.CreateAuthenticatedClientWithout2FaAsync(MemberUsername);

        // Act
        HttpResponseMessage response = await CreateBrandAsync(client);

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task DeleteWarrantyBrand_ShouldReturnForbidden_ForMember_AndKeepTheBrand()
    {
        // Arrange
        HttpClient member = await factory.CreateAuthenticatedClientWithout2FaAsync(MemberUsername);
        string brandId = await CreateBrandIdAsync(member);

        // Act
        HttpResponseMessage response = await member.DeleteAsync(
            Routes.WarrantyBrands.Delete(brandId),
            TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        HttpResponseMessage stillThere = await member.GetAsync(
            $"{Routes.WarrantyBrands.Base}/{brandId}",
            TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, stillThere.StatusCode);
    }

    [Fact]
    public async Task DeleteWarrantyBrand_ShouldReturnForbidden_ForFlowUser()
    {
        // Arrange
        HttpClient flowUser = await factory.CreateAuthenticatedClientInRoleAsync(Role.FlowUser, FlowUsername);
        string brandId = await CreateBrandIdAsync(flowUser);

        // Act
        HttpResponseMessage response = await flowUser.DeleteAsync(
            Routes.WarrantyBrands.Delete(brandId),
            TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task DeleteWarrantyBrand_ShouldSucceed_ForAdmin_WhenAMemberCreatedIt()
    {
        // Arrange
        HttpClient member = await factory.CreateAuthenticatedClientWithout2FaAsync(MemberUsername);
        HttpClient admin = await factory.CreateAuthenticatedClientInRoleAsync(Role.Admin);
        string brandId = await CreateBrandIdAsync(member);

        // Act
        HttpResponseMessage response = await admin.DeleteAsync(
            Routes.WarrantyBrands.Delete(brandId),
            TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Member_ShouldStillBeForbidden_AfterSigningInAgain()
    {
        // Arrange: a second sign-in must not pick up a role the user does not have.
        await factory.CreateAuthenticatedClientWithout2FaAsync(MemberUsername);
        HttpClient client = await factory.CreateAuthenticatedClientWithout2FaAsync(MemberUsername);

        // Act
        HttpResponseMessage response = await SendEmptyJsonAsync(client, "POST", Routes.Warehouses.Base);

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private static async Task<HttpResponseMessage> SendEmptyJsonAsync(HttpClient client, string method, string url)
    {
        using HttpRequestMessage request = new(new HttpMethod(method), url);
        if (method != "DELETE")
        {
            request.Content = JsonContent.Create(new { });
        }

        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private static async Task<HttpResponseMessage> CreateBrandAsync(HttpClient client)
    {
        using StringContent nameContent = new($"Authz Brand {Guid.NewGuid():N}");
        using MultipartFormDataContent content = new()
        {
            { nameContent, nameof(CreateWarrantyBrandRequest.Name) }
        };

        return await client.PostAsync(Routes.WarrantyBrands.Base, content, TestContext.Current.CancellationToken);
    }

    private static async Task<string> CreateBrandIdAsync(HttpClient client)
    {
        HttpResponseMessage response = await CreateBrandAsync(client);
        response.EnsureSuccessStatusCode();
        BrandIdResponse brand = (await response.Content.ReadFromJsonAsync<BrandIdResponse>(TestContext.Current.CancellationToken))!;
        return brand.Id;
    }

    private sealed record BrandIdResponse(string Id);
}
