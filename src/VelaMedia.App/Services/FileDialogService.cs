using System.IO;
using System.Windows;
using VelaMedia.Core.Media;
using Microsoft.Win32;

namespace VelaMedia.App.Services;

public sealed class FileDialogService : IFileDialogService
{
    public IReadOnlyList<string> PickMediaFiles(string? initialFolder)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Open media",
            Filter = MediaFileTypes.BuildDialogFilter(),
            Multiselect = true,
            InitialDirectory = ExistingFolder(initialFolder),
        };

        return dialog.ShowDialog(Application.Current.MainWindow) == true ? dialog.FileNames : [];
    }

    public string? PickSubtitleFile(string? initialFolder)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Add subtitle file",
            Filter = MediaFileTypes.BuildSubtitleDialogFilter(),
            InitialDirectory = ExistingFolder(initialFolder),
        };

        return dialog.ShowDialog(Application.Current.MainWindow) == true ? dialog.FileName : null;
    }

    public string? PickFolder(string? initialFolder)
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Choose a screenshot folder",
            InitialDirectory = ExistingFolder(initialFolder),
        };

        return dialog.ShowDialog(Application.Current.MainWindow) == true ? dialog.FolderName : null;
    }

    private static string ExistingFolder(string? folder) =>
        folder is not null && Directory.Exists(folder) ? folder : string.Empty;
}
