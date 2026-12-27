using BepInEx;

namespace HAModHelper.GamePlugin.Core;

internal static class PreloaderInstaller
{
    const string Name = "HAModHelper.Preloader.dll";

    internal static bool Install()
    {
        try
        {
            using var resource = typeof(HAMHMod).Assembly.GetManifestResourceStream(Name)
                ?? throw new InvalidDataException("Missing embedded preloader");
            using var bytes = new MemoryStream();
            resource.CopyTo(bytes);
            var path = Path.Combine(Paths.PatcherPluginPath, Name);
            var dll = bytes.ToArray();
            if (File.Exists(path) && File.ReadAllBytes(path).AsSpan().SequenceEqual(dll)) return false;

            Directory.CreateDirectory(Paths.PatcherPluginPath);
            File.WriteAllBytes(path + ".tmp", dll);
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
