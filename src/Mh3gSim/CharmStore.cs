using System.Text.Encodings.Web;
using System.Text.Json;
using Mh3gSim.Core;

namespace Mh3gSim;

/// <summary>装備するお守りを %APPDATA%\MH3GSkillSim\charms.json に保存する (1 つだけ。なしなら空の配列)。</summary>
internal static class CharmStore
{
    private static readonly string SettingsFolder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MH3GSkillSim");
    private static readonly string FilePath = Path.Combine(SettingsFolder, "charms.json");
    private static readonly string SaveLocationFile = Path.Combine(SettingsFolder, "cemu-save-path.txt");

    public static string? LoadSaveLocation()
    {
        try { return File.Exists(SaveLocationFile) ? File.ReadAllText(SaveLocationFile).Trim() : null; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    public static void RememberSaveLocation(string path)
    {
        Directory.CreateDirectory(SettingsFolder);
        var temp = Path.Combine(SettingsFolder, Path.GetRandomFileName());
        try
        {
            File.WriteAllText(temp, path);
            File.Move(temp, SaveLocationFile, overwrite: true);
        }
        finally { File.Delete(temp); }
    }

    private static readonly JsonSerializerOptions SaveOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // 日本語をそのまま書く
    };

    public static List<Charm> Load()
    {
        try
        {
            return File.Exists(FilePath)
                ? JsonSerializer.Deserialize<List<Charm>>(File.ReadAllText(FilePath)) ?? []
                : [];
        }
        catch (Exception exception) when (exception is IOException or JsonException)
        {
            return [];
        }
    }

    public static void Save(IEnumerable<Charm> charms)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(charms, SaveOptions));
    }
}
