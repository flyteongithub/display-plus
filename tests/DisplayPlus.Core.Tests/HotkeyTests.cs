using DisplayPlus.Core.Hotkeys;
using DisplayPlus.Core.Profiles;

namespace DisplayPlus.Core.Tests;

public class HotkeyTests
{
    [Theory]
    [InlineData("Ctrl+Alt+1", HotkeyModifiers.Control | HotkeyModifiers.Alt, 0x31)]
    [InlineData("ctrl+shift+F5", HotkeyModifiers.Control | HotkeyModifiers.Shift, 0x74)]
    [InlineData("Win+Alt+T", HotkeyModifiers.Win | HotkeyModifiers.Alt, 0x54)]
    [InlineData("Control+Num0", HotkeyModifiers.Control, 0x60)]
    [InlineData("F13", HotkeyModifiers.None, 0x7C)]
    [InlineData("Ctrl++", HotkeyModifiers.Control, 0xBB)]
    [InlineData("Alt + PageUp", HotkeyModifiers.Alt, 0x21)]
    public void Parses(string text, HotkeyModifiers modifiers, int key)
    {
        Assert.True(Hotkey.TryParse(text, out var hotkey));
        Assert.Equal(new Hotkey(modifiers, key), hotkey);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Ctrl+")]
    [InlineData("Hyper+A")]
    [InlineData("Ctrl+NotAKey")]
    public void RejectsNonsense(string text) => Assert.False(Hotkey.TryParse(text, out _));

    [Fact]
    public void FormatsInAFixedOrder()
    {
        var hotkey = new Hotkey(HotkeyModifiers.Win | HotkeyModifiers.Shift | HotkeyModifiers.Alt | HotkeyModifiers.Control, 0x44);
        Assert.Equal("Ctrl+Alt+Shift+Win+D", hotkey.ToString());
    }

    [Theory]
    [InlineData("Ctrl+Alt+1")]
    [InlineData("Shift+Win+Left")]
    [InlineData("Ctrl+Num*")]
    [InlineData("Alt+`")]
    [InlineData("Ctrl+=")]
    public void RoundTrips(string text) => Assert.Equal(text, Hotkey.Parse(text).ToString());

    [Theory]
    [InlineData("A")]
    [InlineData("Shift+A")]
    [InlineData("F5")]
    public void PlainTypingKeysAreNotAllowed(string text) => Assert.False(Hotkey.Parse(text).IsValid);

    [Theory]
    [InlineData("Ctrl+Alt+1")]
    [InlineData("Win+F1")]
    [InlineData("F20")]
    public void ProperShortcutsAreAllowed(string text) => Assert.True(Hotkey.Parse(text).IsValid);

    [Fact]
    public void ModifierOnAItsOwnIsNotAShortcut() =>
        Assert.False(new Hotkey(HotkeyModifiers.Control, 0x11).IsValid);

    [Fact]
    public void SavesAsReadableText()
    {
        var settings = new AppSettings { CycleHotkey = Hotkey.Parse("Ctrl+Alt+0") };
        var json = SettingsStore.Serialize(settings);
        Assert.Contains("\"Ctrl+Alt+0\"", json);
        Assert.Equal(settings.CycleHotkey, SettingsStore.Deserialize(json).CycleHotkey);
    }
}
