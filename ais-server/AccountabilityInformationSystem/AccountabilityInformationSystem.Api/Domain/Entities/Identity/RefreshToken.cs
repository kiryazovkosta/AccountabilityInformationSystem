using AccountabilityInformationSystem.Api.Domain.Entities.Abstraction;
using Microsoft.AspNetCore.Identity;

namespace AccountabilityInformationSystem.Api.Domain.Entities.Identity;

public sealed class RefreshToken : IEntity
{
    public string Id { get; set; }
    public required string UserId { get; set; }
    public required string Token { get; set; }
    public required DateTime ExpiresAt { get; set; }

    /// <summary>When the user signed in. Refresh never extends a session past this plus the absolute lifetime.</summary>
    public required DateTime SessionStartedAt { get; set; }

    /// <summary>Hash of the token this one replaced, kept to detect reuse of a rotated token.</summary>
    public string? PreviousToken { get; set; }

    /// <summary>When <see cref="PreviousToken"/> was replaced.</summary>
    public DateTime? RotatedAt { get; set; }

    /// <summary>AIS-075: "Remember me" at sign-in. Without it the cookies end when the browser is closed.</summary>
    public bool Remember { get; set; }

    public IdentityUser User { get; set; }
}
