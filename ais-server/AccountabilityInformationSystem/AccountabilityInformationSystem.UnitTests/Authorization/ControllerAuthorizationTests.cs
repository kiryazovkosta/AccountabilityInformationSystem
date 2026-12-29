using System.Reflection;
using AccountabilityInformationSystem.Api.Domain.Entities.Identity;
using AccountabilityInformationSystem.Api.Features.Warehouses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;

namespace AccountabilityInformationSystem.UnitTests.Authorization;

/// <summary>
/// Guards the role rules on every state-changing endpoint (AIS-003, AIS-006). A new POST, PUT, PATCH or DELETE
/// action must either require a role, or be added on purpose to one of the lists below.
/// </summary>
public sealed class ControllerAuthorizationTests
{
    private static readonly HashSet<string> UnsafeMethods = ["POST", "PUT", "PATCH", "DELETE"];

    // Writes that any signed-in user may make. Each one only touches the caller's own data,
    // or (warranty brands) is a shared list that every user may add to.
    private static readonly HashSet<string> AnySignedInUserWrites =
    [
        "AuthController.ChangePassword",
        "WarrantyRecordsController.CreateWarrantyRecord",
        "WarrantyRecordsController.DeleteWarrantyRecord",
        "WarrantyBrandsController.CreateWarrantyBrand"
    ];

    // Sign-in flows, which run before the user has a session.
    private static readonly HashSet<string> AnonymousWrites =
    [
        "AuthController.ForgotPassword",
        "AuthController.Login",
        "AuthController.Logout",
        "AuthController.NewDevice",
        "AuthController.Refresh",
        "AuthController.Register",
        "AuthController.ResendEmailConfirmation",
        "AuthController.ResetPassword",
        "AuthController.SetupTwoFactor",
        "AuthController.VerifyTwoFactor"
    ];

    public static TheoryData<string> UnsafeActions => [.. GetUnsafeActions().Select(action => action.Name)];

    [Theory]
    [MemberData(nameof(UnsafeActions))]
    public void UnsafeAction_ShouldRequireARole_UnlessItIsListedOnPurpose(string actionName)
    {
        // Arrange
        ActionInfo action = GetUnsafeActions().Single(candidate => candidate.Name == actionName);

        // Act
        AccessRule rule = GetAccessRule(action);

        // Assert
        if (AnonymousWrites.Contains(actionName))
        {
            Assert.Equal(AccessRule.Anonymous, rule);
        }
        else if (AnySignedInUserWrites.Contains(actionName))
        {
            Assert.Equal(AccessRule.AnySignedInUser, rule);
        }
        else
        {
            Assert.Equal(AccessRule.RoleRequired, rule);
        }
    }

    [Fact]
    public void AllowLists_ShouldOnlyNameExistingActions()
    {
        // Arrange
        HashSet<string> existing = [.. GetUnsafeActions().Select(action => action.Name)];

        // Act
        string[] unknown = [.. AnonymousWrites.Concat(AnySignedInUserWrites).Where(name => !existing.Contains(name))];

        // Assert
        Assert.Empty(unknown);
    }

    [Theory]
    [InlineData("WarehousesController.CreateWarehouse")]
    [InlineData("WarehousesController.UpdateWarehouse")]
    [InlineData("WarehousesController.DeleteWarehouse")]
    [InlineData("ProductTypesController.CreateProductType")]
    [InlineData("ApCodesController.Create")]
    [InlineData("ApCodesController.CreateBatch")]
    [InlineData("ApCodesController.Update")]
    [InlineData("ApCodesController.ToggleStatus")]
    [InlineData("BrandNamesController.Create")]
    [InlineData("BrandNamesController.CreateBatch")]
    [InlineData("BrandNamesController.Update")]
    [InlineData("BrandNamesController.ToggleStatus")]
    [InlineData("CnCodesController.Create")]
    [InlineData("CnCodesController.CreateBatch")]
    [InlineData("CnCodesController.Update")]
    [InlineData("CnCodesController.ToggleStatus")]
    public void MasterDataWrites_ShouldBeLimitedToAdminAndFlowUser(string actionName)
    {
        // Arrange
        ActionInfo action = GetUnsafeActions().Single(candidate => candidate.Name == actionName);

        // Act
        string[] roles = GetRequiredRoles(action);

        // Assert
        Assert.Equal([Role.Admin, Role.FlowUser], roles);
    }

    [Fact]
    public void DeleteWarrantyBrand_ShouldBeLimitedToAdmin()
    {
        // Arrange
        ActionInfo action = GetUnsafeActions().Single(candidate => candidate.Name == "WarrantyBrandsController.DeleteWarrantyBrand");

        // Act
        string[] roles = GetRequiredRoles(action);

        // Assert
        Assert.Equal([Role.Admin], roles);
    }

    [Theory]
    [InlineData("WarehousesController")]
    [InlineData("ProductTypesController")]
    [InlineData("ApCodesController")]
    [InlineData("BrandNamesController")]
    [InlineData("CnCodesController")]
    [InlineData("WarrantyBrandsController")]
    public void MasterDataReads_ShouldStayOpenToAnySignedInUser(string controllerName)
    {
        // Arrange
        Type controller = GetControllers().Single(type => type.Name == controllerName);
        MethodInfo[] reads =
        [
            .. GetActions(controller).Where(method =>
                GetHttpMethods(method).Contains("GET", StringComparer.OrdinalIgnoreCase))
        ];

        // Act
        AccessRule[] rules = [.. reads.Select(method => GetAccessRule(new ActionInfo(controller, method)))];

        // Assert
        Assert.NotEmpty(reads);
        Assert.All(rules, rule => Assert.Equal(AccessRule.AnySignedInUser, rule));
    }

    private static IEnumerable<Type> GetControllers() =>
        typeof(WarehousesController).Assembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false } && typeof(ControllerBase).IsAssignableFrom(type));

    private static IEnumerable<MethodInfo> GetActions(Type controller) =>
        controller.GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Where(method => method.GetCustomAttributes<HttpMethodAttribute>(inherit: true).Any());

    private static IEnumerable<string> GetHttpMethods(MethodInfo method) =>
        method.GetCustomAttributes<HttpMethodAttribute>(inherit: true).SelectMany(attribute => attribute.HttpMethods);

    private static IEnumerable<ActionInfo> GetUnsafeActions() =>
        GetControllers()
            .SelectMany(controller => GetActions(controller).Select(method => new ActionInfo(controller, method)))
            .Where(action => GetHttpMethods(action.Method).Any(verb => UnsafeMethods.Contains(verb.ToUpperInvariant())));

    private static IEnumerable<object> GetAuthorizationAttributes(ActionInfo action) =>
        action.Method.GetCustomAttributes(inherit: true)
            .Concat(action.Controller.GetCustomAttributes(inherit: true));

    private static AccessRule GetAccessRule(ActionInfo action)
    {
        object[] attributes = [.. GetAuthorizationAttributes(action)];
        if (attributes.OfType<IAllowAnonymous>().Any())
        {
            return AccessRule.Anonymous;
        }

        if (GetRequiredRoles(action).Length > 0)
        {
            return AccessRule.RoleRequired;
        }

        return attributes.OfType<IAuthorizeData>().Any() ? AccessRule.AnySignedInUser : AccessRule.NoAuthorization;
    }

    private static string[] GetRequiredRoles(ActionInfo action) =>
    [
        .. GetAuthorizationAttributes(action)
            .OfType<IAuthorizeData>()
            .Where(data => !string.IsNullOrWhiteSpace(data.Roles))
            .SelectMany(data => data.Roles!.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            .Distinct()
    ];

    private enum AccessRule
    {
        NoAuthorization,
        Anonymous,
        AnySignedInUser,
        RoleRequired
    }

    private sealed record ActionInfo(Type Controller, MethodInfo Method)
    {
        public string Name => $"{Controller.Name}.{Method.Name}";
    }
}
