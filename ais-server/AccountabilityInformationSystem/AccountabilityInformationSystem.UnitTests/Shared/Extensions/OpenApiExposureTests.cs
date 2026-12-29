using AccountabilityInformationSystem.Api.Shared.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace AccountabilityInformationSystem.UnitTests.Shared.Extensions;

public sealed class OpenApiExposureTests
{
    [Theory]
    [InlineData("Development", null, true)]
    [InlineData("Production", null, false)]
    [InlineData("Staging", null, false)]
    [InlineData("Testing", null, false)]
    [InlineData("Production", "true", true)]
    [InlineData("Development", "false", false)]
    public void IsEnabled_DefaultsToDevelopmentOnly_AndHonoursTheSetting(string environment, string? setting, bool expected)
    {
        Dictionary<string, string?> values = [];
        if (setting is not null)
        {
            values[OpenApiExposure.SettingKey] = setting;
        }

        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();

        Assert.Equal(expected, OpenApiExposure.IsEnabled(configuration, new FakeHostEnvironment(environment)));
    }

    private sealed class FakeHostEnvironment(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "ais";
        public string ContentRootPath { get; set; } = "/";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
