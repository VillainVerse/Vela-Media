using System.IO;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using VelaMedia.Core.Formatting;
using VelaMedia.Core.Library;
using VelaMedia.Core.Media;

namespace VelaMedia.App.ViewModels;

public enum LibraryGroupMode
{
    Songs,
    Artists,
    Albums,
    Folders,
}

public enum LibraryFilter
{
    All,
    Music,
    Videos,
}

public enum LibrarySort
{
    Title,
    Artist,
    Duration,
    Newest,
}

/// <summary>A library row. Grouping and subtitle change with the selected browse mode.</summary>
public sealed class LibraryEntryViewModel(LibraryEntry entry) : ObservableObject
{
    private LibraryGroupMode _mode;

    public LibraryEntry Entry { get; } = entry;
    public string Title => Entry.Title;
    public string Source => Entry.Path;
    public string Icon => Entry.Kind == MediaKind.Video ? "Film" : "MusicNote";
    public BitmapSource? Artwork { get; } = DecodeArtwork(entry.Artwork);
    public bool HasArtwork => Artwork is not null;

    public string DurationText => Entry.DurationSeconds > 0
        ? TimeFormatter.Format(TimeSpan.FromSeconds(Entry.DurationSeconds))
        : "";

    public string GroupKey => _mode switch
    {
        LibraryGroupMode.Artists => Entry.ArtistLabel,
        LibraryGroupMode.Albums => Entry.AlbumLabel,
        LibraryGroupMode.Folders => Entry.FolderName,
        _ => "",
    };

    public string Subtitle => _mode switch
    {
        LibraryGroupMode.Songs => $"{Entry.ArtistLabel} · {Entry.AlbumLabel}",
        LibraryGroupMode.Artists => Entry.AlbumLabel,
        LibraryGroupMode.Albums => Entry.ArtistLabel,
        _ => Entry.Folder,
    };

    public void ApplyMode(LibraryGroupMode mode)
    {
        if (_mode == mode) return;
        _mode = mode;
        OnPropertyChanged(nameof(GroupKey));
        OnPropertyChanged(nameof(Subtitle));
    }

    private static BitmapSource? DecodeArtwork(byte[]? data)
    {
        if (data is not { Length: > 0 }) return null;
        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.StreamSource = new MemoryStream(data);
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }
    }
}

internal static class LibraryJump
{
    /// <summary>The A–Z bucket for a title; anything that isn't a Latin letter falls under '#'.</summary>
    public static char LetterFor(string title)
    {
        var trimmed = title.TrimStart();
        if (trimmed.Length == 0) return '#';
        var letter = char.ToUpperInvariant(trimmed[0]);
        return letter is >= 'A' and <= 'Z' ? letter : '#';
    }
}
