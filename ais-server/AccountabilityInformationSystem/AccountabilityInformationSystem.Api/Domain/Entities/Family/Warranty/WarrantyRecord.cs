using AccountabilityInformationSystem.Api.Domain.Entities.Abstraction;
using AccountabilityInformationSystem.Api.Domain.Entities.Common;
using AccountabilityInformationSystem.Api.Domain.Entities.Identity;

namespace AccountabilityInformationSystem.Api.Domain.Entities.Family.Warranty;

public sealed class WarrantyRecord : AuditableEntity, IEntity
{
    public string Id { get; set; }

    /// <summary>
    /// Id of the <see cref="User"/> who owns the record. Records are private: every query filters on it.
    /// Null only for rows created before ownership existed whose creator could not be matched; nobody can see those.
    /// </summary>
    public string? OwnerId { get; set; }
    public User? Owner { get; set; }
    public string WarrantyBrandId { get; set; }
    public WarrantyBrand WarrantyBrand { get; set; }
    public string Model { get; set; }
    public DateOnly PurchaseDate { get; set; }
    public string? ReceiptId { get; set; }
    public StorageFile? Receipt { get; set; }
    public string? FrontImageId { get; set; }
    public StorageFile? FrontImage { get; set; }
    public string? BackImageId { get; set; }
    public StorageFile? BackImage { get; set; }
    public int Duration { get; set; }
    public DateOnly EndDate => PurchaseDate.AddMonths(Duration);
    public WarrantyStatus Status => DateOnly.FromDateTime(DateTime.Today) <= EndDate ? WarrantyStatus.Active : WarrantyStatus.Deactive; 
}

public enum WarrantyStatus
{
    Active = 0,
    Deactive = 1,
}
