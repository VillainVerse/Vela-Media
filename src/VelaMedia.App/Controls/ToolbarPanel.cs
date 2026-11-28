using System.Windows;
using System.Windows.Controls;

namespace VelaMedia.App.Controls;

/// <summary>
/// Lays out exactly three children as left / center / right. The center group stays centred
/// while it fits and slides left instead of overlapping the right group; the left group gets
/// whatever space remains (so its text can trim).
/// </summary>
public sealed class ToolbarPanel : Panel
{
    protected override Size MeasureOverride(Size availableSize)
    {
        if (InternalChildren.Count != 3) return default;
        var (left, center, right) = (InternalChildren[0], InternalChildren[1], InternalChildren[2]);

        center.Measure(availableSize);
        right.Measure(availableSize);

        var leftWidth = double.IsInfinity(availableSize.Width)
            ? double.PositiveInfinity
            : CenterX(availableSize.Width, center, right);
        left.Measure(new Size(leftWidth, availableSize.Height));

        var height = Math.Max(left.DesiredSize.Height, Math.Max(center.DesiredSize.Height, right.DesiredSize.Height));
        var width = double.IsInfinity(availableSize.Width)
            ? left.DesiredSize.Width + center.DesiredSize.Width + right.DesiredSize.Width
            : availableSize.Width;
        return new Size(width, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (InternalChildren.Count != 3) return finalSize;
        var (left, center, right) = (InternalChildren[0], InternalChildren[1], InternalChildren[2]);

        var centerX = CenterX(finalSize.Width, center, right);
        left.Arrange(new Rect(0, 0, centerX, finalSize.Height));
        center.Arrange(new Rect(centerX, 0, center.DesiredSize.Width, finalSize.Height));
        right.Arrange(new Rect(Math.Max(0, finalSize.Width - right.DesiredSize.Width), 0, right.DesiredSize.Width, finalSize.Height));
        return finalSize;
    }

    private static double CenterX(double width, UIElement center, UIElement right) =>
        Math.Max(0, Math.Min(
            (width - center.DesiredSize.Width) / 2,
            width - right.DesiredSize.Width - center.DesiredSize.Width));
}
