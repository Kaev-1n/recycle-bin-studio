using System.IO;
using System.Windows;
using System.Windows.Controls;
using RecycleBinStudio.Images;

namespace RecycleBinStudio.Views;

public partial class CatalogWindow : Window
{
    private readonly PresetCatalog catalog;
    private bool savedLoaded;
    internal CatalogPreset? SelectedPreset { get; private set; }

    internal CatalogWindow(PresetCatalog catalog)
    {
        this.catalog = catalog;
        InitializeComponent();
        Presets.ItemsSource = catalog.Items;
        Loaded += async (_, _) => await RefreshAsync();
    }

    private void SelectPreset(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is not CatalogPreset { IsReady: true } item)
            return;

        SelectedPreset = item;
        DialogResult = true;
    }

    private async void ThemeTabChanged(object sender, SelectionChangedEventArgs e)
    {
        if (e.Source != ThemeTabs || ThemeTabs.SelectedItem != SavedTab || savedLoaded)
            return;

        savedLoaded = true;
        SavedStatus.Text = "Загружаем сохранённые темы…";
        try
        {
            var themes = await Task.Run(LocalPresets.Read);
            SavedThemes.ItemsSource = themes;
            SavedStatus.Text = themes.Count == 0 ? "Здесь появятся темы, которые вы сохраните из фото." : "";
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            SavedStatus.Text = $"Не удалось прочитать сохранённые темы. {error.Message}";
            savedLoaded = false;
        }
    }

    private void ReloadSaved()
    {
        var themes = LocalPresets.Read();
        SavedThemes.ItemsSource = themes;
        SavedStatus.Text = themes.Count == 0 ? "Здесь появятся темы, которые вы сохраните из фото." : "";
    }

    private void RenameSaved(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is not CatalogPreset item) return;
        var input = new TextBox { Text = item.Name, Margin = new Thickness(12) };
        var ok = new Button { Content = "Сохранить", IsDefault = true, Margin = new Thickness(12), Padding = new Thickness(12, 4, 12, 4) };
        var panel = new StackPanel();
        panel.Children.Add(input); panel.Children.Add(ok);
        var dialog = new Window { Title = "Название темы", Owner = this, Content = panel, SizeToContent = SizeToContent.WidthAndHeight, WindowStartupLocation = WindowStartupLocation.CenterOwner, MinWidth = 320 };
        ok.Click += (_, _) => { dialog.DialogResult = true; };
        if (dialog.ShowDialog() != true) return;
        try { LocalPresets.Rename(item.Key, input.Text); ReloadSaved(); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or System.Text.Json.JsonException)
        { MessageBox.Show(this, $"Не удалось переименовать тему. {error.Message}", "Темы", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void DeleteSaved(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is not CatalogPreset item ||
            MessageBox.Show(this, $"Удалить тему «{item.Name}»?", "Темы", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try { LocalPresets.Delete(item.Key); ReloadSaved(); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
        { MessageBox.Show(this, $"Не удалось удалить тему. {error.Message}", "Темы", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private async void Retry(object sender, RoutedEventArgs e) => await RefreshAsync();

    private async Task RefreshAsync()
    {
        RetryButton.Visibility = Visibility.Collapsed;
        await catalog.LoadAsync();
        RetryButton.Visibility = catalog.Items.All(item => item.IsReady) ? Visibility.Collapsed : Visibility.Visible;
    }
}
