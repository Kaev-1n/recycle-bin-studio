using System.Diagnostics;
using System.Windows;
using RecycleBinStudio.Updates;

namespace RecycleBinStudio.Views;

public partial class UpdatesWindow : Window
{
    internal UpdatesWindow()
    {
        InitializeComponent();
        VersionLabel.Text = $"Версия {UpdateService.VersionLabel}";
        Status.Text = "Проверьте, есть ли новая версия.";
    }

    private async void Check(object sender, RoutedEventArgs e)
    {
        CheckButton.IsEnabled = false;
        Status.Text = "Проверяем релизы GitHub…";
        try
        {
            var update = await UpdateService.CheckAsync();
            Status.Text = update is null ? "Обновлений нет." : $"Доступна версия {update.Version}. Скачайте новый файл на странице релизов.";
        }
        catch (Exception error) { Status.Text = $"Не удалось проверить обновления. {error.Message}"; }
        finally { CheckButton.IsEnabled = true; }
    }

    private void OpenReleases(object sender, RoutedEventArgs e)
    {
        try { Process.Start(new ProcessStartInfo(UpdateService.ReleasesPage) { UseShellExecute = true }); }
        catch (System.ComponentModel.Win32Exception error) { Status.Text = $"Не удалось открыть браузер. {error.Message}"; }
    }
}
