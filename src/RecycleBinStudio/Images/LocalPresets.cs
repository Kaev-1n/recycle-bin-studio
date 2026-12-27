using System.IO;
using System.Text.Json;

namespace RecycleBinStudio.Images;

internal sealed record LocalPreset(string Name, string EmptyPath, string FullPath);

internal static class LocalPresets
{
    internal static string DirectoryPath { get; set; } = Path.Combine(PortableStorage.Root, "Presets");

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

            string emptyPath = Path.GetFullPath(preset.EmptyPath, DirectoryPath);
            string fullPath = Path.GetFullPath(preset.FullPath, DirectoryPath);
            var empty = PresetCatalog.Decode(Path.GetFileName(emptyPath), File.ReadAllBytes(emptyPath));
            var full = PresetCatalog.Decode(Path.GetFileName(fullPath), File.ReadAllBytes(fullPath));
            return new CatalogPreset(Path.GetFileNameWithoutExtension(path), name, "", new PresetPair(empty, full)) { IsLocal = true };
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or
            JsonException or InvalidDataException or FormatException or NotSupportedException or
            System.Runtime.InteropServices.ExternalException)
        {
            var item = new CatalogPreset(Path.GetFileNameWithoutExtension(path), name, "") { IsLocal = true };
            item.Update(null, "Тема недоступна", error.Message);
            return item;
        }
    }

    private static string EntryPath(string id)
    {
        if (string.IsNullOrWhiteSpace(id) || id != Path.GetFileName(id) || id.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new ArgumentException("Некорректный идентификатор темы.");
        return Path.Combine(DirectoryPath, id + ".json");
    }

    public static void Rename(string id, string name)
    {
        name = name.Trim();
        if (name.Length == 0) throw new ArgumentException("Введите название темы.");
        string path = EntryPath(id);
        var preset = JsonSerializer.Deserialize<LocalPreset>(File.ReadAllText(path))
            ?? throw new InvalidDataException("Не удалось прочитать тему.");
        string pending = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(pending, JsonSerializer.Serialize(preset with { Name = name }));
            File.Move(pending, path, true);
        }
        finally { File.Delete(pending); }
    }

    public static void Delete(string id) => File.Delete(EntryPath(id));

    public static LocalPreset Save(string name, PreparedIcon empty, PreparedIcon full)
    {
        Directory.CreateDirectory(DirectoryPath);
        var preset = new LocalPreset(name, Path.GetRelativePath(DirectoryPath, empty.Save()), Path.GetRelativePath(DirectoryPath, full.Save()));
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
