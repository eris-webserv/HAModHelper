using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using HAModHelper.GamePlugin.Core;

namespace HAModHelper.GamePlugin.Networking.Systems;

internal sealed record HelperRelease(string Version, string Sha256, string Signature)
{
    const string Id = "HAModHelper.GamePlugin";
    const string PublicKey = "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEYgKfdS0okjy0p598sVrp7FhMIJeRRBiZpQDR8XDY+rmsTTOOyBa1rGH+x6S2luCSe6No4ezMfCqXW/aj3UPAqw==";
    static readonly HttpClient Client = new(new HttpClientHandler { AllowAutoRedirect = false })
    {
        BaseAddress = new Uri("https://hamp-mods.erisws.com/v1/hamh/"),
        Timeout = TimeSpan.FromSeconds(30),
        MaxResponseContentBufferSize = 16 * 1024 * 1024
    };

    internal static async Task<HelperRelease?> Check(CancellationToken token)
    {
        var bytes = await Client.GetByteArrayAsync("latest", token);
        var release = JsonSerializer.Deserialize<HelperRelease>(bytes, JsonSerializerOptions.Web)
            ?? throw new InvalidDataException();
        release.Verify();
        var current = typeof(HAMHMod).Assembly.GetName().Version!;
        return System.Version.Parse(release.Version) > current ? release : null;
    }

    void Verify()
    {
        using var key = ECDsa.Create();
        key.ImportSubjectPublicKeyInfo(Convert.FromBase64String(PublicKey), out _);
        var message = Encoding.UTF8.GetBytes($"{Id}\n{Version}\n{Sha256}");
        if (Sha256.Length != 64 || !Sha256.All(Uri.IsHexDigit) ||
            !key.VerifyData(message, Convert.FromHexString(Signature), HashAlgorithmName.SHA256,
                DSASignatureFormat.Rfc3279DerSequence))
            throw new InvalidDataException("Untrusted HAMH release.");
    }

    internal async Task<byte[]> Download(CancellationToken token)
    {
        Verify();
        var data = await Client.GetByteArrayAsync($"{Sha256}.dll", token);
        Validate(data);
        return data;
    }

    internal void Validate(byte[] data)
    {
        if (Convert.ToHexStringLower(SHA256.HashData(data)) != Sha256)
            throw new InvalidDataException("HAMH checksum failed.");
        using var pe = new PEReader(new MemoryStream(data));
        var metadata = pe.GetMetadataReader();
        var assembly = metadata.GetAssemblyDefinition();
        if (metadata.GetString(assembly.Name) != Id || assembly.Version.ToString(3) != Version)
            throw new InvalidDataException("Unexpected HAMH assembly or version.");
    }

    internal void Install(byte[] data)
    {
        Verify();
        Validate(data);
        var file = typeof(HAMHMod).Assembly.Location;
        if (!Path.GetFullPath(file).StartsWith(Path.GetFullPath(BepInEx.Paths.PluginPath).TrimEnd('/') + "/",
                StringComparison.Ordinal) || Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(file))) != HAMHMod.AssemblyHash)
            throw new IOException("Plugin changed on disk. Restart first.");
        var temp = file + ".next";
        var backup = file + ".previous";
        try
        {
            File.WriteAllBytes(temp, data);
            Validate(File.ReadAllBytes(temp));
            File.Copy(file, backup, true);
            File.Move(temp, file, true);
        }
        finally { File.Delete(temp); }
    }
}
