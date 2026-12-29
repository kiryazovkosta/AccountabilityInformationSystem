using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.Repositories;

namespace AccountabilityInformationSystem.Api.Shared.Services.DataProtecting;

/// <summary>
/// Stores data protection keys in <paramref name="primary"/> (the database) and, the first time the key ring is
/// read, copies over any key that only exists in <paramref name="legacy"/> (the folder ASP.NET Core used before,
/// such as %HOME%\ASP.NET\DataProtection-Keys on Azure App Service). Without this, authenticator secrets that
/// were encrypted with the old keys could no longer be decrypted after the switch (AIS-007).
/// </summary>
public sealed partial class LegacyKeyImportingXmlRepository(
    IXmlRepository primary,
    IXmlRepository legacy,
    ILogger<LegacyKeyImportingXmlRepository> logger) : IXmlRepository
{
    private readonly Lock _gate = new();
    private volatile bool _imported;

    public IReadOnlyCollection<XElement> GetAllElements()
    {
        EnsureLegacyKeysImported();
        return primary.GetAllElements();
    }

    public void StoreElement(XElement element, string friendlyName) => primary.StoreElement(element, friendlyName);

    private void EnsureLegacyKeysImported()
    {
        if (_imported)
        {
            return;
        }

        lock (_gate)
        {
            if (_imported)
            {
                return;
            }

            HashSet<string> existing = [.. primary.GetAllElements().Select(Identify)];
            int copied = 0;
            foreach (XElement element in legacy.GetAllElements())
            {
                string identity = Identify(element);
                if (existing.Add(identity))
                {
                    primary.StoreElement(new XElement(element), FriendlyName(element));
                    copied++;
                }
            }

            if (copied > 0)
            {
                LogImported(logger, copied);
            }

            _imported = true;
        }
    }

    // Keys carry an id attribute; revocations do not, so they are compared by content.
    private static string Identify(XElement element) =>
        element.Attribute("id")?.Value is { } id ? $"key:{id}" : $"xml:{element.ToString(SaveOptions.DisableFormatting)}";

    private static string FriendlyName(XElement element) =>
        element.Attribute("id")?.Value is { } id ? $"key-{id}" : $"{element.Name.LocalName}-{Guid.NewGuid():N}";

    [LoggerMessage(Level = LogLevel.Information, Message = "Copied {Count} data protection key element(s) from the old key folder into the database.")]
    private static partial void LogImported(ILogger logger, int count);
}
