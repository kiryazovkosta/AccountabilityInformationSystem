namespace AccountabilityInformationSystem.IntegrationTests.Infrastructure;

/// <summary>Same app with tiny per-IP rate limits, so AuthRateLimitingTests can hit them quickly (AIS-004).</summary>
public sealed class AisLowRateLimitWebApplicationFactory : AisAuthWebApplicationFactory
{
    public const int CredentialLimit = 3;
    public const int EmailLimit = 2;

    protected override int CredentialPermitLimit => CredentialLimit;

    protected override int EmailPermitLimit => EmailLimit;
}

[CollectionDefinition(Name)]
public sealed class AisLowRateLimitIntegrationTestCollection : ICollectionFixture<AisLowRateLimitWebApplicationFactory>
{
    public const string Name = "AIS Low Rate Limit Integration Tests";
}
