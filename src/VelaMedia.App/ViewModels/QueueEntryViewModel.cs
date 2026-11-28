using CommunityToolkit.Mvvm.ComponentModel;
using VelaMedia.Core.Media;

namespace VelaMedia.App.ViewModels;

public sealed partial class QueueEntryViewModel(MediaItem item) : ObservableObject
{
    public MediaItem Item { get; } = item;
    public string Title => Item.Title;
    public string Source => Item.Source;

    [ObservableProperty]
    private bool _isCurrent;
}
