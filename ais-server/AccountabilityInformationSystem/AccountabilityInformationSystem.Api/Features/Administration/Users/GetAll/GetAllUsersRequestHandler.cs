using AccountabilityInformationSystem.Api.Domain.Entities.Abstraction;
using AccountabilityInformationSystem.Api.Domain.Entities.Identity;
using AccountabilityInformationSystem.Api.Infrastructure.Data;
using Mapster;
using Microsoft.EntityFrameworkCore;

namespace AccountabilityInformationSystem.Api.Features.Administration.Users.GetAll;

/// <summary>
/// The users live in one context and their sign-in data and roles in another, so AIS-046 reads each side once and
/// joins them here: three queries, however many users there are.
/// </summary>
public sealed class GetAllUsersRequestHandler(
    ApplicationDbContext appDbContext,
    ApplicationIdentityDbContext identityDbContext,
    TimeProvider timeProvider)
{
    public async Task<Result<List<UsersListResponse>>> Handle(
        GetAllUsersRequest _,
        CancellationToken cancellationToken)
    {
        List<User> users = await appDbContext.Users
            .AsNoTracking()
            .OrderBy(u => u.Username)
            .ToListAsync(cancellationToken);

        // Only what the list shows; the password hashes stay in the database.
        var accounts = await identityDbContext.Users
            .Select(u => new { u.Id, u.EmailConfirmed, u.LockoutEnabled, u.LockoutEnd })
            .ToDictionaryAsync(u => u.Id, cancellationToken);

        var userRoles = await identityDbContext.UserRoles
            .Join(identityDbContext.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => new { ur.UserId, r.Name })
            .ToListAsync(cancellationToken);
        ILookup<string, string> rolesByUser = userRoles.ToLookup(r => r.UserId, r => r.Name ?? string.Empty);

        DateTimeOffset now = timeProvider.GetUtcNow();
        List<UsersListResponse> response = new(users.Count);
        foreach (User user in users)
        {
            string identityId = user.IdentityId ?? string.Empty;
            accounts.TryGetValue(identityId, out var account);
            response.Add(user.Adapt<UsersListResponse>() with
            {
                IsConfirmed = account?.EmailConfirmed ?? false,
                IsLocked = account is { LockoutEnabled: true } && account.LockoutEnd >= now,
                Roles = [.. rolesByUser[identityId].Order(StringComparer.Ordinal)]
            });
        }

        return Result<List<UsersListResponse>>.Success(response);
    }
}
