namespace AccountabilityInformationSystem.Api.Shared.Constants;

/// <summary>What a measurement may contain (AIS-076, AIS-077, AIS-088). The decimals match the database columns.</summary>
public static class MeasurementLimits
{
    public const int TotalDigits = 18;
    public const int Decimals = 3;
    public const int DensityDecimals = 6;
    public const int TextMaxLength = 100;

    public const decimal TemperatureMin = -100;
    public const decimal TemperatureMax = 300;

    /// <summary>High enough for density in kg/m³ as well as in kg/l.</summary>
    public const decimal DensityMax = 5000;
    public const decimal AlcoholContentMax = 100;

    /// <summary>
    /// How far the end may lie in the future. One day and not zero, because a sender that leaves out the time zone
    /// can be a few hours ahead of UTC.
    /// </summary>
    public static readonly TimeSpan FutureTolerance = TimeSpan.FromDays(1);
}
