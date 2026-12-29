using System.Xml.Linq;
using AccountabilityInformationSystem.Api.Shared.Services.DataProtecting;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace AccountabilityInformationSystem.UnitTests.Services;

// AIS-007: data protection keys move to the database, and keys from the old folder are copied in.
public sealed class DataProtectionKeyStoreTests
{
    [Fact]
    public void GetAllElements_ShouldCopyLegacyKeysIntoThePrimaryStore()
    {
        // Arrange
        ListXmlRepository primary = new();
        ListXmlRepository legacy = new(Key("k1"), Key("k2"));
        LegacyKeyImportingXmlRepository repository = new(primary, legacy, NullLogger<LegacyKeyImportingXmlRepository>.Instance);

        // Act
        IReadOnlyCollection<XElement> all = repository.GetAllElements();

        // Assert
        Assert.Equal(["k1", "k2"], all.Select(element => element.Attribute("id")!.Value).Order());
        Assert.Equal(2, primary.Stored.Count);
        Assert.Equal(["key-k1", "key-k2"], primary.Stored.Select(item => item.FriendlyName).Order());
    }

    [Fact]
    public void GetAllElements_ShouldNotCopyAKeyThePrimaryStoreAlreadyHas()
    {
        // Arrange
        ListXmlRepository primary = new(Key("k1"));
        ListXmlRepository legacy = new(Key("k1"), Key("k2"));
        LegacyKeyImportingXmlRepository repository = new(primary, legacy, NullLogger<LegacyKeyImportingXmlRepository>.Instance);

        // Act
        IReadOnlyCollection<XElement> all = repository.GetAllElements();

        // Assert
        Assert.Equal(2, all.Count);
        Assert.Single(primary.Stored);
    }

    [Fact]
    public void GetAllElements_ShouldImportOnlyOnce()
    {
        // Arrange
        ListXmlRepository primary = new();
        ListXmlRepository legacy = new(Key("k1"));
        LegacyKeyImportingXmlRepository repository = new(primary, legacy, NullLogger<LegacyKeyImportingXmlRepository>.Instance);

        // Act
        repository.GetAllElements();
        legacy.Add(Key("k2"));
        repository.GetAllElements();

        // Assert
        Assert.Equal(1, legacy.Reads);
        Assert.Single(primary.Stored);
    }

    [Fact]
    public void GetAllElements_ShouldCopyRevocations_ByContent()
    {
        // Arrange
        XElement revocation = new("revocation", new XAttribute("version", 1), new XElement("revocationDate", "2026-01-01"));
        ListXmlRepository primary = new();
        ListXmlRepository legacy = new(revocation, new XElement(revocation));
        LegacyKeyImportingXmlRepository repository = new(primary, legacy, NullLogger<LegacyKeyImportingXmlRepository>.Instance);

        // Act
        repository.GetAllElements();

        // Assert
        Assert.Single(primary.Stored);
        Assert.StartsWith("revocation-", primary.Stored[0].FriendlyName, StringComparison.Ordinal);
    }

    [Fact]
    public void StoreElement_ShouldWriteToThePrimaryStoreOnly()
    {
        // Arrange
        ListXmlRepository primary = new();
        ListXmlRepository legacy = new();
        LegacyKeyImportingXmlRepository repository = new(primary, legacy, NullLogger<LegacyKeyImportingXmlRepository>.Instance);

        // Act
        repository.StoreElement(Key("new"), "key-new");

        // Assert
        Assert.Single(primary.Stored);
        Assert.Empty(legacy.GetAllElements());
    }

    [Fact]
    public void ResolveLegacyDirectory_ShouldPreferTheSetting()
    {
        // Arrange
        IConfiguration configuration = Config(("DataProtection:LegacyKeysDirectory", "/custom/keys"));

        // Act
        string? directory = DataProtectionKeyStore.ResolveLegacyDirectory(configuration, Env(("HOME", "/home"), ("WEBSITE_INSTANCE_ID", "x")));

        // Assert
        Assert.Equal("/custom/keys", directory);
    }

    [Fact]
    public void ResolveLegacyDirectory_ShouldUseTheAppServiceFolder_OnAzure()
    {
        // Act
        string? directory = DataProtectionKeyStore.ResolveLegacyDirectory(Config(), Env(("HOME", "/home"), ("WEBSITE_INSTANCE_ID", "abc")));

        // Assert
        Assert.Equal(Path.Combine("/home", "ASP.NET", "DataProtection-Keys"), directory);
    }

    [Fact]
    public void ResolveLegacyDirectory_ShouldUseTheUserFolder_InLocalDevelopment()
    {
        // Act
        string? windows = DataProtectionKeyStore.ResolveLegacyDirectory(Config(), Env(("LOCALAPPDATA", @"C:\Users\me\AppData\Local")));
        string? unix = DataProtectionKeyStore.ResolveLegacyDirectory(Config(), Env(("HOME", "/home/me")));

        // Assert
        Assert.Equal(Path.Combine(@"C:\Users\me\AppData\Local", "ASP.NET", "DataProtection-Keys"), windows);
        Assert.Equal(Path.Combine("/home/me", ".aspnet", "DataProtection-Keys"), unix);
    }

    [Fact]
    public void ResolveLegacyDirectory_ShouldReturnNull_WithoutAnyHint()
    {
        Assert.Null(DataProtectionKeyStore.ResolveLegacyDirectory(Config(), Env()));
    }

    private static XElement Key(string id) =>
        new("key", new XAttribute("id", id), new XAttribute("version", 1));

    private static IConfiguration Config(params (string Key, string Value)[] values) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(values.Select(value => new KeyValuePair<string, string?>(value.Key, value.Value)))
            .Build();

    private static Func<string, string?> Env(params (string Name, string Value)[] variables) =>
        name => variables.FirstOrDefault(variable => variable.Name == name).Value;

    private sealed class ListXmlRepository(params XElement[] initial) : IXmlRepository
    {
        private readonly List<XElement> _elements = [.. initial];

        public List<(XElement Element, string FriendlyName)> Stored { get; } = [];

        public int Reads { get; private set; }

        public void Add(XElement element) => _elements.Add(element);

        public IReadOnlyCollection<XElement> GetAllElements()
        {
            Reads++;
            return [.. _elements];
        }

        public void StoreElement(XElement element, string friendlyName)
        {
            _elements.Add(element);
            Stored.Add((element, friendlyName));
        }
    }
}
