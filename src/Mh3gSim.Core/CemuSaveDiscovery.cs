using System.ComponentModel;
using System.Diagnostics;
using System.Xml;
using System.Xml.Linq;

namespace Mh3gSim.Core;

public sealed record CemuSaveSlot(string FilePath, CemuCharmInventory Inventory)
{
    public override string ToString() =>
        $"{Path.GetFileName(FilePath)}（{Path.GetFileName(Path.GetDirectoryName(FilePath))}）　{Path.GetDirectoryName(FilePath)}";
}

public static class CemuSaveDiscovery
{
    public static IEnumerable<string> InstallationFolders()
    {
        foreach (var folder in new[] { Environment.SpecialFolder.ApplicationData, Environment.SpecialFolder.LocalApplicationData })
            yield return Path.Combine(Environment.GetFolderPath(folder), "Cemu");

        // シミュレーターを Cemu の隣、またはバンドルのサブフォルダーに置いた場合。
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (int i = 0; i < 3 && dir?.Parent != null; i++, dir = dir.Parent)
            yield return dir.FullName;

        foreach (string name in new[] { "Cemu", "Cemu_release" })
        foreach (var process in Process.GetProcessesByName(name))
        {
            string? executable;
            using (process)
            {
                try { executable = process.MainModule?.FileName; }
                catch (Exception e) when (e is Win32Exception or InvalidOperationException) { continue; }
            }
            if (Path.GetDirectoryName(executable) is { } runningFolder) yield return runningFolder;
        }

        foreach (var drive in DriveInfo.GetDrives().Where(d => d.DriveType is DriveType.Fixed or DriveType.Removable))
        foreach (string parent in new[] { drive.Name, Path.Combine(drive.Name, "Games"), Path.Combine(drive.Name, "Emulators") })
        foreach (string pattern in new[] { "Cemu*", "MH3U*" })
        foreach (var installation in Directories(parent, pattern))
            yield return installation;
    }

    public static List<CemuSaveSlot> Find(IEnumerable<string> installations, string? previous, IReadOnlyList<SkillSystem> skills)
    {
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var slots = new List<CemuSaveSlot>();
        void Add(string path)
        {
            if (!File.Exists(path)) return;
            try
            {
                var full = Path.GetFullPath(path);
                if (paths.Add(full)) slots.Add(new(full, CemuCharmInventory.Read(full, skills)));
            }
            catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException) { }
        }

        if (previous != null && Path.IsPathFullyQualified(previous))
        {
            Add(previous);
            if (Path.GetFileName(previous) is "user1" or "user2" or "user3")
                for (int n = 1; n <= 3; n++) Add(Path.Combine(Path.GetDirectoryName(previous)!, $"user{n}"));
        }
        var profiles = installations.SelectMany(dir => new[] { dir, Path.Combine(dir, "portable") })
            .Distinct(StringComparer.OrdinalIgnoreCase);
        foreach (var profile in profiles)
        {
            var mlc = MlcFolder(profile);
            var users = Path.Combine(mlc, "usr", "save", "00050000", "10104d00", "user");
            foreach (var account in Directories(users, "????????").Where(a => uint.TryParse(Path.GetFileName(a),
                System.Globalization.NumberStyles.AllowHexSpecifier, null, out _)))
                for (int n = 1; n <= 3; n++) Add(Path.Combine(account, $"user{n}"));
        }
        return slots.OrderBy(s => s.FilePath, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static string MlcFolder(string profile)
    {
        var config = Path.Combine(profile, "settings.xml");
        if (File.Exists(config))
        {
            try
            {
                using var file = File.OpenRead(config);
                using var xml = XmlReader.Create(file, new XmlReaderSettings { MaxCharactersInDocument = 8 * 1024 * 1024 });
                var root = XDocument.Load(xml).Root;
                var path = (root?.Element("content") ?? root)?.Element("mlc_path")?.Value.Trim();
                if (!string.IsNullOrEmpty(path)) return Path.GetFullPath(path, profile);
            }
            catch (Exception e) when (e is XmlException or IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { }
        }
        return Path.Combine(profile, "mlc01");
    }

    private static string[] Directories(string parent, string pattern)
    {
        if (!Directory.Exists(parent)) return [];
        try { return Directory.GetDirectories(parent, pattern); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return []; }
    }
}
