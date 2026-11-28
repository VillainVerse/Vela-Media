using System.Reflection;
using System.Windows;
using VelaMedia.App.Interop;

namespace VelaMedia.App;

public partial class AboutWindow : Window
{
    public AboutWindow(bool darkTitleBar)
    {
        InitializeComponent();

        var assembly = typeof(AboutWindow).Assembly;
        VersionText.Text = $"Version {assembly.GetName().Version?.ToString(3) ?? "1.0.0"}";
        CopyrightText.Text = assembly.GetCustomAttribute<AssemblyCopyrightAttribute>()?.Copyright ?? "";
        SourceInitialized += (_, _) => TitleBarTheme.Apply(this, darkTitleBar);
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
