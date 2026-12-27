using System.IO;
using System.Windows;
using RecycleBinStudio.Images;

namespace RecycleBinStudio;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        try { PortableStorage.MigrateLegacy(PortableStorage.LegacyRoot, PortableStorage.Root); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            MessageBox.Show($"Не удалось скопировать старые темы рядом с программой. Старые файлы сохранены. {error.Message}",
                "Recycle Bin Studio", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        base.OnStartup(e);
    }
}
