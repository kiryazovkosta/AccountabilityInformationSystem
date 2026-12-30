using AccountabilityInformationSystem.Api.Domain.Entities.Abstraction;
using AccountabilityInformationSystem.Api.Domain.Entities.Identity;
using AccountabilityInformationSystem.Api.Features.Administration.Users.ChangeRoles;
using AccountabilityInformationSystem.Api.Features.Administration.Users.GetAll;
using AccountabilityInformationSystem.Api.Features.Administration.Users.Lock;
using AccountabilityInformationSystem.Api.Features.Administration.Users.ResetTwoFactor;
using AccountabilityInformationSystem.Api.Features.Administration.Users.Unlock;
using AccountabilityInformationSystem.Api.Shared;
using AccountabilityInformationSystem.Api.Shared.Extensions;
using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace AccountabilityInformationSystem.Api.Features.Administration.Users;

[Route("api/admin/users")]
[ApiVersion("1.0")]
[Authorize(Roles = $"{Role.Admin}")]
public sealed class UsersController(IMessageBus bus) : ApiController
{
    [HttpGet]

    public async Task<IActionResult> GetAllUsers(CancellationToken cancellationToken)
    {
        Result<List<UsersListResponse>> result = await bus.InvokeAsync<Result<List<UsersListResponse>>>(
            new GetAllUsersRequest(), cancellationToken);
        return result.ToActionResult();
    }

    // AIS-070: each action ends the sessions of the user and is written to the security log.
    [HttpPost("{id}/lock")]
    public Task<IActionResult> LockUser(string id, CancellationToken cancellationToken) =>
        SendAsync(new LockUserRequest(id), cancellationToken);

    [HttpPost("{id}/unlock")]
    public Task<IActionResult> UnlockUser(string id, CancellationToken cancellationToken) =>
        SendAsync(new UnlockUserRequest(id), cancellationToken);

    [HttpPost("{id}/reset-two-factor")]
    public Task<IActionResult> ResetTwoFactor(string id, CancellationToken cancellationToken) =>
        SendAsync(new ResetTwoFactorRequest(id), cancellationToken);

    [HttpPut("{id}/roles")]
    public async Task<IActionResult> ChangeRoles(
        string id,
        ChangeUserRolesRequest request,
        IValidator<ChangeUserRolesRequest> validator,
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        return await SendAsync(request with { UserId = id }, cancellationToken);
    }

    private async Task<IActionResult> SendAsync(object request, CancellationToken cancellationToken)
    {
        Result result = await bus.InvokeAsync<Result>(request, cancellationToken);
        return result.ToActionResult();
    }
}
