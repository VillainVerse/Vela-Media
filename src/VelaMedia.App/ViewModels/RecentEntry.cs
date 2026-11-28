using System.IO;
using VelaMedia.Core.Media;

namespace VelaMedia.App.ViewModels;

public sealed record RecentEntry(string Source)
{
    private readonly MediaItem _item = new(Source);

    public string Title => _item.Title;
    public string Location => _item.IsStream ? new Uri(Source).Host : Path.GetDirectoryName(Source) ?? string.Empty;
}
