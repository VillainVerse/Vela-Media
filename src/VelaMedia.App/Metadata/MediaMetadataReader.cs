using System.IO;
using System.Windows.Media.Imaging;

namespace VelaMedia.App.Metadata;

/// <summary>Reads tags with TagLib#, which covers ID3 (MP3), MP4/M4A, FLAC, OGG, WMA and more.</summary>
public sealed class MediaMetadataReader
{
    /// <summary>Tags; never throws. Artwork is loaded separately since decoding it is the expensive part.</summary>
    public MediaMetadata Read(string filePath)
    {
        try
        {
            using var file = TagLib.File.Create(filePath);
            var tag = file.Tag;
            return new MediaMetadata(
                Empty(tag.Title),
                string.Join(", ", tag.Performers.Where(p => !string.IsNullOrWhiteSpace(p))) is { Length: > 0 } artists ? artists : null,
                Empty(tag.Album),
                tag.Pictures.Any(p => p.Data.Count > 0),
                file.Properties?.Duration ?? TimeSpan.Zero);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Corrupt or unsupported files simply show no tags.
            return new MediaMetadata(null, null, null, false, TimeSpan.Zero);
        }
    }

    /// <summary>A small JPEG cover for the library index, or null when the file has no embedded picture.</summary>
    public byte[]? LoadArtworkThumbnail(string filePath, int maxSize = 96)
    {
        try
        {
            using var file = TagLib.File.Create(filePath);
            var picture = file.Tag.Pictures.FirstOrDefault(p => p.Data.Count > 0);
            if (picture is null) return null;

            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            image.DecodePixelWidth = maxSize;
            image.StreamSource = new MemoryStream(picture.Data.Data);
            image.EndInit();

            var encoder = new JpegBitmapEncoder { QualityLevel = 86 };
            encoder.Frames.Add(BitmapFrame.Create(image));
            using var output = new MemoryStream();
            encoder.Save(output);
            return output.ToArray();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }
    }

    /// <summary>A frozen image that can be handed to the UI thread, or null when there is no artwork.</summary>
    public BitmapSource? LoadArtwork(string filePath)
    {
        try
        {
            using var file = TagLib.File.Create(filePath);
            var picture = file.Tag.Pictures.FirstOrDefault(p => p.Data.Count > 0);
            if (picture is null) return null;

            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            image.StreamSource = new MemoryStream(picture.Data.Data);
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }
    }

    private static string? Empty(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
