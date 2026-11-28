using System.Windows.Input;
using VelaMedia.Core.Input;

namespace VelaMedia.App.Input;

/// <summary>Effective key bindings: the defaults with the user's overrides applied on top.</summary>
public sealed class ShortcutService
{
    private readonly Dictionary<(Key Key, ModifierKeys Modifiers), PlayerCommand> _bindings = [];
    private readonly List<Shortcut> _overrides;

    public ShortcutService(IReadOnlyList<Shortcut>? overrides)
    {
        Current = this;
        _overrides = [.. overrides ?? []];
        Rebuild();
    }

    /// <summary>The instance the UI reads bindings and tooltips from.</summary>
    public static ShortcutService? Current { get; private set; }

    /// <summary>Raised after an override is assigned or reset, so labels can refresh.</summary>
    public event EventHandler? Changed;

    /// <summary>Only the user's own bindings; this is what gets persisted.</summary>
    public IReadOnlyList<Shortcut> Overrides => _overrides;

    public bool TryGetCommand(Key key, ModifierKeys modifiers, out PlayerCommand command) =>
        _bindings.TryGetValue((key, modifiers), out command);

    /// <summary>The primary key that currently triggers the command, if any.</summary>
    public Shortcut? GestureFor(PlayerCommand command)
    {
        foreach (var (key, bound) in _bindings)
            if (bound == command)
                return new Shortcut(command, KeyInterop.VirtualKeyFromKey(key.Key), ToShortcutModifiers(key.Modifiers));
        return null;
    }

    public PlayerCommand? CommandFor(Shortcut shortcut) =>
        _bindings.TryGetValue((KeyInterop.KeyFromVirtualKey(shortcut.Key), ToModifiers(shortcut.Modifiers)), out var command)
            ? command
            : null;

    /// <summary>
    /// Binds <paramref name="shortcut"/> to its command, replacing that command's previous key and any
    /// other command's use of the new key. Returns the command that lost its key, if any.
    /// </summary>
    public PlayerCommand? Assign(Shortcut shortcut)
    {
        var displaced = CommandFor(shortcut);
        if (displaced == shortcut.Command) return null;

        if (displaced is { } lost) RemoveOverride(DefaultKeyOf(lost));
        RemoveOverride(DefaultKeyOf(shortcut.Command));
        _overrides.Add(shortcut);
        Rebuild();
        Changed?.Invoke(this, EventArgs.Empty);
        return displaced;
    }

    public void Reset()
    {
        _overrides.Clear();
        Rebuild();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void RemoveOverride(Shortcut? shortcut)
    {
        if (shortcut is not null) _overrides.RemoveAll(o => o.Command == shortcut.Command);
    }

    /// <summary>The command's default primary key, as an override that hides it.</summary>
    private static Shortcut? DefaultKeyOf(PlayerCommand command) =>
        DefaultShortcuts.For(command).FirstOrDefault();

    private void Rebuild()
    {
        _bindings.Clear();
        foreach (var shortcut in DefaultShortcuts.All) _bindings[ToKey(shortcut)] = shortcut.Command;

        // An override replaces the command's primary default entirely (so the old key stops working).
        foreach (var group in DefaultShortcuts.All.GroupBy(s => s.Command))
        {
            var overrides = _overrides.Where(o => o.Command == group.Key).ToList();
            if (overrides.Count == 0) continue;
            foreach (var removed in group.Select(ToKey)) _bindings.Remove(removed);
            foreach (var shortcut in overrides) _bindings[ToKey(shortcut)] = shortcut.Command;
        }
    }

    private static (Key, ModifierKeys) ToKey(Shortcut shortcut) =>
        (KeyInterop.KeyFromVirtualKey(shortcut.Key), ToModifiers(shortcut.Modifiers));

    public static ShortcutModifiers ToShortcutModifiers(ModifierKeys modifiers)
    {
        var result = ShortcutModifiers.None;
        if (modifiers.HasFlag(ModifierKeys.Control)) result |= ShortcutModifiers.Control;
        if (modifiers.HasFlag(ModifierKeys.Alt)) result |= ShortcutModifiers.Alt;
        if (modifiers.HasFlag(ModifierKeys.Shift)) result |= ShortcutModifiers.Shift;
        if (modifiers.HasFlag(ModifierKeys.Windows)) result |= ShortcutModifiers.Windows;
        return result;
    }

    private static ModifierKeys ToModifiers(ShortcutModifiers modifiers)
    {
        var result = ModifierKeys.None;
        if (modifiers.HasFlag(ShortcutModifiers.Control)) result |= ModifierKeys.Control;
        if (modifiers.HasFlag(ShortcutModifiers.Alt)) result |= ModifierKeys.Alt;
        if (modifiers.HasFlag(ShortcutModifiers.Shift)) result |= ModifierKeys.Shift;
        if (modifiers.HasFlag(ShortcutModifiers.Windows)) result |= ModifierKeys.Windows;
        return result;
    }
}
