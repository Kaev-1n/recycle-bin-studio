using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using RecycleBinStudio.Images;
using RecycleBinStudio.Updates;

static void Check(bool value, string message) { if (!value) throw new Exception(message); }
static void Throws<T>(Action action) where T : Exception { try { action(); } catch (T) { return; } throw new Exception($"Expected {typeof(T).Name}"); }
string temp = Path.Combine(Path.GetTempPath(), "rbs-tests-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(temp);
try
{
    LocalPresets.DirectoryPath = temp;
    string icon = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../src/RecycleBinStudio/Assets/Presets/pop-cat-empty.ico"));
    string shared = Path.Combine(temp, "shared.ico");
    File.Copy(icon, shared);
    string data = JsonSerializer.Serialize(new { Name = "Old", EmptyPath = shared, FullPath = shared });
    File.WriteAllText(Path.Combine(temp, "one.json"), data);
    File.WriteAllText(Path.Combine(temp, "two.json"), data);
    File.WriteAllText(Path.Combine(temp, "broken.json"), "{");
    var items = LocalPresets.Read();
    Check(items.Count == 3 && items.Single(x => x.Key == "one").IsReady && !items.Single(x => x.Key == "broken").IsReady, "old or damaged preset");
    LocalPresets.Rename("one", "New");
    Check(LocalPresets.Read().Single(x => x.Key == "one").Name == "New", "rename");
    Throws<ArgumentException>(() => LocalPresets.Rename("one", "  "));
    LocalPresets.Delete("one");
    Check(File.Exists(shared) && File.Exists(Path.Combine(temp, "two.json")) && !File.Exists(Path.Combine(temp, "one.json")), "delete shared icon");
    File.Delete(shared);
    Check(!LocalPresets.Read().Single(x => x.Key == "two").IsReady, "missing icon");
    Throws<ArgumentException>(() => LocalPresets.Delete("../outside"));
    string legacy = Path.Combine(temp, "legacy");
    string portable = Path.Combine(temp, "portable");
    string moved = Path.Combine(temp, "moved");
    Directory.CreateDirectory(Path.Combine(legacy, "Icons"));
    Directory.CreateDirectory(Path.Combine(legacy, "Presets"));
    string legacyIcon = Path.Combine(legacy, "Icons", "shared.ico");
    File.Copy(icon, legacyIcon);
    string legacyJson = JsonSerializer.Serialize(new { Name = "Migrated", EmptyPath = legacyIcon, FullPath = legacyIcon });
    File.WriteAllText(Path.Combine(legacy, "Presets", "old.json"), legacyJson);
    PortableStorage.MigrateLegacy(legacy, portable);
    Check(File.Exists(legacyIcon) && File.Exists(Path.Combine(legacy, "Presets", "old.json")), "legacy preserved");
    Directory.Move(portable, moved);
    LocalPresets.DirectoryPath = Path.Combine(moved, "Presets");
    Check(LocalPresets.Read().Single().IsReady, "migrated theme works after moving folder");
    LocalPresets.Delete("old");
    PortableStorage.MigrateLegacy(legacy, moved);
    Check(LocalPresets.Read().Count == 0, "deleted theme is not restored");
    foreach (var arch in new[] { Architecture.X64, Architecture.Arm64 })
    {
        string name = $"RecycleBinStudio-Portable-win-{arch.ToString().ToLowerInvariant()}.exe";
        string url = $"https://github.com/Kaev-1n/recycle-bin-studio/releases/download/v2.0.2/{name}";
        string json = JsonSerializer.Serialize(new { draft = false, prerelease = false, tag_name = "v2.0.2", assets = new[] { new { name, browser_download_url = url, digest = "sha256:" + new string('a', 64), size = 10 } } });
        using var release = JsonDocument.Parse(json);
        Check(UpdateService.Parse(release.RootElement, new Version(2, 0, 1), arch) != null, "valid release");
        Check(UpdateService.Parse(release.RootElement, new Version(2, 0, 2), arch) == null, "old release");
        using var bad = JsonDocument.Parse(json.Replace(new string('a', 64), "bad"));
        Throws<InvalidDataException>(() => UpdateService.Parse(bad.RootElement, new Version(2, 0, 1), arch));
        using var missing = JsonDocument.Parse(json.Replace(name, "missing.exe"));
        Throws<InvalidDataException>(() => UpdateService.Parse(missing.RootElement, new Version(2, 0, 1), arch));
    }
    Console.WriteLine("All isolated tests passed.");
}
finally { Directory.Delete(temp, true); }
