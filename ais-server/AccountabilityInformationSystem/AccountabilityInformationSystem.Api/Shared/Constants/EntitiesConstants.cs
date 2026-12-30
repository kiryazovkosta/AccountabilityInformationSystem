namespace AccountabilityInformationSystem.Api.Shared.Constants;

// The patterns end with \z and not with $, because $ also accepts a line break at the end (AIS-089).
public static class EntitiesConstants
{
    public const int IdMaxLength = 50;
    public const int ExciseNumberLength = 13;
    public const string ExciseNumberPattern = @"^BGNCA\d{8}\z";
    public const int NameMaxLength = 200;
    public const int FullNameMaxLength = 500;
    public const int DescriptionMaxLength = 2000;
    public const int ControlPointMaxLength = 19;
    public const string ControlPointPattern = @"^BGNCA\d{14}\z";
    public const int EnumMaxLength = 50;
    public const int OrderPositionMinValue = 0;
    public const int EmailMaxLength = 128;
    public const int FirstNameMaxLength = 100;
    public const int MiddleNameMaxLength = 100;
    public const int LastNameMaxLength = 100;

    /// <summary>
    /// Letters of any alphabet (Latin, Cyrillic, ...) with spaces, hyphens, apostrophes and dots between them,
    /// for example "Anna-Maria", "O'Brien" or "Иван". Keeps markup out of names that go into emails (AIS-008).
    /// </summary>
    public const string PersonNamePattern = @"^\p{L}[\p{L}\p{M}'’ .\-]*\z";

    public const int ImageMaxLength = 2048;
    public const int UsernameMaxLength = 128;
    public const int SecretKey2FaMaxLength = 128;
    public const int CreatedByMaxLength = 128;
    public const int ModifiedByMaxLength = 128;

    public const string DefaultSystemUser = "SystemUser";

    public const int TokenMaxlength = 1000;

    public const int ExciseDescriptionMaxLength = 1000;

    public static class ProductConstant
    {
        public const int CodeLength = 6;
        public const string CodePattern = @"^(?!000000)\d{6}\z";
    }

    public static class ApCodeConstants
    {
        public const int CodeLength = 4;
        public const string CodePattern = @"^[A-Z]\d{3}\z";
        public const int DescriptionMaxlength = 1000;
        public const string DefaultSorting = "Code ascending";
    }

    public static class BrandNameConstants
    {
        public const int CodeLength = 6;
        public const string CodePattern = @"^[A-Z]\d{5}\z";
        public const int DescriptionMaxlength = 350;
        public const string DefaultSorting = "Code ascending";
    }

    public static class CnCodeConstants
    {
        public const int CodeLength = 8;
        public const string CodePattern = @"^(?!00000000)\d{8}\z";
        public const int DescriptionMaxlength = 1000;
        public const string DefaultSorting = "Code ascending";
    }

    public sealed class WarrantyRecord
    {
        public const int ModelMaxLength = 512;
        public const int FileMaxLength = 1024;

        /// <summary>Longest warranty accepted, in months (50 years). Larger values overflow EndDate (AIS-010).</summary>
        public const int DurationMaxMonths = 600;

        public static readonly DateOnly PurchaseDateMin = new(1900, 1, 1);
        public static readonly DateOnly PurchaseDateMax = new(2999, 12, 31);
    }

    public sealed class WarrantyBrand
    {
        public const int LogoMaxLength = 2048;
    }

}
