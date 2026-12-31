using System.Reflection;

internal static class StoreIdentity
{
    internal static readonly string? ExtensionId = typeof(StoreIdentity).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>()
        .SingleOrDefault(attribute => attribute.Key == "StoreExtensionId")?.Value;

    internal static bool AcceptsOrigin(string origin) => ExtensionId is null ||
        origin == $"chrome-extension://{ExtensionId}/";
}
