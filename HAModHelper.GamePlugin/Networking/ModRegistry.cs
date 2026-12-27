using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Text.Json;
using BepInEx;

namespace HAModHelper.GamePlugin.Networking.Systems;

internal sealed record RegistryMod(long Build, string Id, string Name, string Version, string Author,
    string Summary, string Side, bool Icon, int Size, string Sha256, string Notes)
{
    internal string SideLabel => Side == "both" ? "Both sides" : "Client only";
    internal string FilePath => Path.Combine(Paths.PluginPath, $"registry.{Id}.dll");
}

internal static class ModRegistry
{
    static readonly HttpClient Client = new(new HttpClientHandler { AllowAutoRedirect = false })
    {
        BaseAddress = new Uri("https://hamp-mods.erisws.com/v1/"),
        Timeout = TimeSpan.FromSeconds(30),
        MaxResponseContentBufferSize = 16 * 1024 * 1024
    };

    internal static async Task<RegistryMod[]> List(CancellationToken token)
    {
        var data = await Client.GetByteArrayAsync("mods", token);
        var mods = JsonSerializer.Deserialize<RegistryMod[]>(data, JsonSerializerOptions.Web)
            ?? throw new InvalidDataException();
        return mods.Where(Valid).ToArray();
    }

    static bool Valid(RegistryMod mod) =>
        mod.Build > 0 && mod.Size is > 0 and <= 16 * 1024 * 1024 &&
        mod.Sha256 is { Length: 64 } && mod.Side is "client" or "both" &&
        mod.Id is { Length: > 0 and <= 120 } && char.IsAsciiLetterOrDigit(mod.Id[0]) &&
        mod.Id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.') &&
        !mod.Id.StartsWith("HAModHelper", StringComparison.OrdinalIgnoreCase) &&
        !mod.Id.StartsWith("BepInEx", StringComparison.OrdinalIgnoreCase);

    internal static async Task<string> Description(RegistryMod mod, CancellationToken token)
    {
        var data = await Client.GetByteArrayAsync($"mods/{mod.Id}", token);
        using var doc = JsonDocument.Parse(data);
        return doc.RootElement.GetProperty("description").GetString() ?? "";
    }

    internal static Task<byte[]> Icon(RegistryMod mod, CancellationToken token) =>
        Client.GetByteArrayAsync($"builds/{mod.Build}/icon", token);

    internal static async Task Download(RegistryMod mod, string temp, CancellationToken token)
    {
        if (!Valid(mod)) throw new InvalidDataException("Invalid build.");
        var bytes = await Client.GetByteArrayAsync($"builds/{mod.Build}/dll", token);
        if (bytes.Length != mod.Size || Convert.ToHexStringLower(SHA256.HashData(bytes)) != mod.Sha256)
            throw new InvalidDataException("Checksum mismatch.");
        VerifyPlugin(bytes, mod.Id);
        await File.WriteAllBytesAsync(temp, bytes, token);
    }

    static void VerifyPlugin(byte[] bytes, string id)
    {
        using var pe = new PEReader(new MemoryStream(bytes));
        var reader = pe.GetMetadataReader();
        bool found = false;
        foreach (var handle in reader.CustomAttributes)
        {
            var attr = reader.GetCustomAttribute(handle);
            if (attr.Parent.Kind != HandleKind.TypeDefinition || attr.Constructor.Kind != HandleKind.MemberReference)
                continue;
            var parent = reader.GetMemberReference((MemberReferenceHandle)attr.Constructor).Parent;
            if (parent.Kind != HandleKind.TypeReference) continue;
            var type = reader.GetTypeReference((TypeReferenceHandle)parent);
            if (!reader.StringComparer.Equals(type.Namespace, "BepInEx") ||
                !reader.StringComparer.Equals(type.Name, "BepInPlugin")) continue;
            var data = reader.GetBlobReader(attr.Value);
            if (found || data.ReadUInt16() != 1 || data.ReadSerializedString() != id)
                throw new InvalidDataException("Plugin GUID mismatch.");
            found = true;
        }
        if (!found) throw new InvalidDataException("Not a BepInEx plugin.");
    }
}
