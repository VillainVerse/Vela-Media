using System.Windows;
using VelaMedia.App.Interop;

namespace VelaMedia.App;

public partial class OpenUrlWindow : Window
{
    public OpenUrlWindow(bool darkTitleBar)
    {
        InitializeComponent();
        SourceInitialized += (_, _) => TitleBarTheme.Apply(this, darkTitleBar);
        Loaded += (_, _) => UrlBox.Focus();
    }

    /// <summary>The URL to play, once Play was pressed.</summary>
    public string? Url { get; private set; }

    private void Play_Click(object sender, RoutedEventArgs e)
    {
        var text = UrlBox.Text.Trim();
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) || uri.IsFile)
        {
            ErrorText.Visibility = Visibility.Visible;
            return;
        }

        Url = text;
        DialogResult = true;
    }
}
