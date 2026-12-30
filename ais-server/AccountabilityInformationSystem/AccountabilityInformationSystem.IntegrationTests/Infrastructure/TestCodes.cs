namespace AccountabilityInformationSystem.IntegrationTests.Infrastructure;

/// <summary>Numbers for unique codes. Every test class shares the database, so random numbers can be equal.</summary>
internal static class TestCodes
{
    private static int s_last;

    public static int Next() => Interlocked.Increment(ref s_last);
}
