using VelaMedia.Core.Input;

namespace VelaMedia.Core.Tests;

public sealed class DefaultShortcutsTests
{
    [Fact]
    public void NoKeyIsBoundTwice()
    {
        var duplicates = DefaultShortcuts.All
            .GroupBy(s => (s.Key, s.Modifiers))
            .Where(g => g.Count() > 1)
            .ToList();

        Assert.Empty(duplicates);
    }

    [Fact]
    public void EveryOverrideableCommandHasADefault()
    {
        Assert.Equal(Enum.GetValues<PlayerCommand>().Order(), DefaultShortcuts.Commands.Order());
    }

    [Fact]
    public void CommandsKeepTheirDocumentedPrimaryKeys()
    {
        Assert.Equal(0x4F, DefaultShortcuts.For(PlayerCommand.OpenFile).First().Key);
        Assert.Equal(ShortcutModifiers.Control, DefaultShortcuts.For(PlayerCommand.OpenFile).First().Modifiers);
        Assert.Equal(0x20, DefaultShortcuts.For(PlayerCommand.TogglePlayPause).First().Key);
        Assert.Equal(0x1B, DefaultShortcuts.For(PlayerCommand.ExitFullscreen).First().Key);
        Assert.Contains(DefaultShortcuts.For(PlayerCommand.ToggleFullscreen), s => s.Key == 0x7A);
    }
}
