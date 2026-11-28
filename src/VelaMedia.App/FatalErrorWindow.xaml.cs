using System.Diagnostics;
using System.Windows;

namespace VelaMedia.App;

public partial class FatalErrorWindow : Window
{
    private readonly string _folder;

    public FatalErrorWindow(string logFile, string folder, string? detail)
    {
        InitializeComponent();
        _folder = folder;
        LogPathText.Text = logFile;
        if (!string.IsNullOrWhiteSpace(detail))
        {
            DetailText.Text = detail.Length > 320 ? detail[..317] + "..." : detail;
            DetailText.Visibility = Visibility.Visible;
        }
    }

    private void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo(_folder) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
