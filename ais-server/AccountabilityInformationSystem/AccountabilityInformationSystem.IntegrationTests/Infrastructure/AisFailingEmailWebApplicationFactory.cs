using AccountabilityInformationSystem.IntegrationTests.Infrastructure.Stubs;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AccountabilityInformationSystem.IntegrationTests.Infrastructure;

/// <summary>The API with an SMTP server that always fails, as when Brevo is down or misconfigured (AIS-009).</summary>
public sealed class AisFailingEmailWebApplicationFactory : AisAuthWebApplicationFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IEmailSender>();
            services.AddScoped<IEmailSender, FailingEmailSender>();
        });
    }
}

[CollectionDefinition(Name)]
public sealed class AisFailingEmailIntegrationTestCollection : ICollectionFixture<AisFailingEmailWebApplicationFactory>
{
    public const string Name = "AIS Failing Email Integration Tests";
}
