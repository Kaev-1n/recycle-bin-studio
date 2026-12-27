using System.IO;
using System.Text.Json;

namespace RecycleBinStudio.Images;

internal static class PortableStorage
{
    public static string Root => Path.Combine(AppContext.BaseDirectory, "RecycleBinStudio-data");
    public static string LegacyRoot => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RecycleBinStudio");

    public static void MigrateLegacy(string source, string destination)
    {
        string marker = Path.Combine(destination, ".legacy-migrated");
        string oldPresets = Path.Combine(source, "Presets");
        if (File.Exists(marker) || !Directory.Exists(oldPresets)) return;
        string newPresets = Path.Combine(destination, "Presets");
        string oldIcons = Path.Combine(source, "Icons");
        string newIcons = Path.Combine(destination, "Icons");
        Directory.CreateDirectory(newPresets);
        Directory.CreateDirectory(newIcons);
        if (Directory.Exists(oldIcons))
        {
            foreach (string icon in Directory.EnumerateFiles(oldIcons, "*.ico"))
            {
                string target = Path.Combine(newIcons, Path.GetFileName(icon));
                if (!File.Exists(target)) File.Copy(icon, target);
            }
        }
        foreach (string path in Directory.EnumerateFiles(oldPresets, "*.json"))
        {
            string target = Path.Combine(newPresets, Path.GetFileName(path));
            if (File.Exists(target)) continue;
            string content = File.ReadAllText(path);
            try
            {
                var preset = JsonSerializer.Deserialize<LocalPreset>(content);
                if (preset is not null)
                {
                    string Rebase(string value)
                    {
                        if (string.IsNullOrEmpty(value) || !Path.IsPathFullyQualified(value)) return value;
                        string parent = Path.GetDirectoryName(Path.GetFullPath(value)) ?? "";
                        return parent.Equals(Path.GetFullPath(oldIcons), StringComparison.OrdinalIgnoreCase)
                            ? Path.Combine("..", "Icons", Path.GetFileName(value)) : value;
                    }
                    content = JsonSerializer.Serialize(preset with { EmptyPath = Rebase(preset.EmptyPath), FullPath = Rebase(preset.FullPath) });
                }
            }
            catch (Exception error) when (error is JsonException or ArgumentException or NotSupportedException) { }
            string pending = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try { File.WriteAllText(pending, content); File.Move(pending, target); }
            finally { File.Delete(pending); }
        }
        File.WriteAllText(marker, "Legacy themes copied; original files were left untouched.");
    }
}
