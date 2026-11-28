namespace VelaMedia.App.Services;

public interface IFileDialogService
{
    IReadOnlyList<string> PickMediaFiles(string? initialFolder);

    string? PickSubtitleFile(string? initialFolder);

    string? PickFolder(string? initialFolder);
}
