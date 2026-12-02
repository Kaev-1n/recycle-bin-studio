using System.IO;
using System.Text.Json;

namespace RecycleBinStudio.Images;

internal sealed record LocalPreset(string Name, string EmptyPath, string FullPath);

internal static class LocalPresets
{
    private static readonly string DirectoryPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RecycleBinStudio", "Presets");

    public static IReadOnlyList<CatalogPreset> Read()
    {
        if (!Directory.Exists(DirectoryPath))
            return [];

        return Directory.EnumerateFiles(DirectoryPath, "*.json")
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .Select(ReadPreset)
            .ToArray();
    }

    private static CatalogPreset ReadPreset(string path)
    {
        string name = Path.GetFileNameWithoutExtension(path);
        try
        {
            var preset = JsonSerializer.Deserialize<LocalPreset>(File.ReadAllText(path));
            if (preset is null || string.IsNullOrWhiteSpace(preset.Name))
                throw new InvalidDataException("В записи темы нет названия.");

            name = preset.Name;
            if (string.IsNullOrWhiteSpace(preset.EmptyPath) || string.IsNullOrWhiteSpace(preset.FullPath))
                throw new InvalidDataException("В записи темы нет пути к одному из значков.");

            var empty = PresetCatalog.Decode(Path.GetFileName(preset.EmptyPath), File.ReadAllBytes(preset.EmptyPath));
            var full = PresetCatalog.Decode(Path.GetFileName(preset.FullPath), File.ReadAllBytes(preset.FullPath));
            return new CatalogPreset("", name, "", new PresetPair(empty, full));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or
            JsonException or InvalidDataException or FormatException or NotSupportedException or
            System.Runtime.InteropServices.ExternalException)
        {
            var item = new CatalogPreset("", name, "");
            item.Update(null, "Тема недоступна", error.Message);
            return item;
        }
    }

    public static LocalPreset Save(string name, PreparedIcon empty, PreparedIcon full)
    {
        Directory.CreateDirectory(DirectoryPath);
        var preset = new LocalPreset(name, empty.Save(), full.Save());
        string path = Path.Combine(DirectoryPath, Guid.NewGuid().ToString("N"));
        string pending = path + ".tmp";
        try
        {
            File.WriteAllText(pending, JsonSerializer.Serialize(preset));
            File.Move(pending, path + ".json");
        }
        finally
        {
            File.Delete(pending);
        }

        return preset;
    }
}
