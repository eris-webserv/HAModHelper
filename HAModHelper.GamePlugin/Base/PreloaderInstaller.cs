using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using BepInEx;

namespace HAModHelper.GamePlugin.Core;

internal static class PreloaderInstaller
{
    const string Name = "HAModHelper.Preloader.dll";

    static Version? ReadVersion(Stream stream)
    {
        using var pe = new PEReader(stream, PEStreamOptions.LeaveOpen);
        if (!pe.HasMetadata) return null;
        var reader = pe.GetMetadataReader();
        foreach (var handle in reader.CustomAttributes)
        {
            var attr = reader.GetCustomAttribute(handle);
            if (attr.Constructor.Kind != HandleKind.MemberReference) continue;
            var parent = reader.GetMemberReference((MemberReferenceHandle)attr.Constructor).Parent;
            if (parent.Kind != HandleKind.TypeReference) continue;
            var type = reader.GetTypeReference((TypeReferenceHandle)parent);
            if (!reader.StringComparer.Equals(type.Name, "PatcherPluginInfoAttribute")) continue;
            var data = reader.GetBlobReader(attr.Value);
            if (data.ReadUInt16() != 1 || data.ReadSerializedString() != "HAModHelper.ModFilter") continue;
            data.ReadSerializedString();
            return Version.TryParse(data.ReadSerializedString(), out var version) ? version : null;
        }
        return null;
    }

    internal static bool Install()
    {
        try
        {
            using var resource = typeof(HAMHMod).Assembly.GetManifestResourceStream(Name)
                ?? throw new InvalidDataException("Missing embedded preloader");
            var bundled = ReadVersion(resource) ?? throw new InvalidDataException("Invalid embedded preloader");
            var path = Path.Combine(Paths.PatcherPluginPath, Name);
            if (File.Exists(path))
            {
                try
                {
                    using var installed = File.OpenRead(path);
                    if (ReadVersion(installed) >= bundled) return false;
                }
                catch (BadImageFormatException) { }
            }

            Directory.CreateDirectory(Paths.PatcherPluginPath);
            resource.Position = 0;
            using (var temp = File.Create(path + ".tmp")) resource.CopyTo(temp);
            File.Move(path + ".tmp", path, true);
            HAMHLog.Info("[HAMH] Installed the preloader (check your screen)");
            return true;
        }
        catch (Exception e)
        {
            HAMHLog.Error($"[HAMH] Could not install mod filter: {e}");
            return false;
        }
    }
}
