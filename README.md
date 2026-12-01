<h1 align="center">
  <img src="src/DisplayPlus.App/Assets/DisplayPlus.png" width="64" alt=""><br>
  Display+
</h1>

<p align="center">
  Switch between your monitor, your TV or both with one key press.<br>
  Profiles remember resolution, refresh rate, HDR, scaling and sound output, not just which screen is on.
</p>

<p align="center">
  <a href="https://github.com/flyteongithub/display-plus/releases/latest"><img alt="Download" src="https://img.shields.io/github/v/release/flyteongithub/display-plus?include_prereleases&label=download"></a>
  <a href="https://github.com/flyteongithub/display-plus/actions/workflows/ci.yml"><img alt="CI" src="https://github.com/flyteongithub/display-plus/actions/workflows/ci.yml/badge.svg"></a>
  <img alt="Windows 10 and 11" src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4">
  <a href="LICENSE"><img alt="MIT licence" src="https://img.shields.io/badge/licence-MIT-green"></a>
</p>

<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/screenshot-dark.png">
    <img src="docs/screenshot-light.png" alt="Display+ showing a 1440p monitor and a 4K TV side by side" width="860">
  </picture>
</p>

## Download and run

1. Grab the latest `.exe` from **[Releases](https://github.com/flyteongithub/display-plus/releases/latest)**. Pick `win-x64` for almost any PC, or `win-arm64` for Snapdragon and other ARM laptops.
2. Double-click it. It's a single file with nothing to install and it doesn't need admin rights.
3. The app isn't code-signed yet, so Windows may say **"Windows protected your PC"**. Click **More info**, then **Run anyway**.

On first run Display+ looks at what's plugged in and makes a profile for each display on its own plus one with everything on. With a monitor and a TV that's **Monitor**, **TV** and **Both** on <kbd>Ctrl</kbd>+<kbd>Alt</kbd>+<kbd>1</kbd>, <kbd>2</kbd> and <kbd>3</kbd>. It then sits in the tray so the shortcuts work with the window closed.

Want to look around without touching your real displays? Run `DisplayPlus.exe --demo` for pretend hardware.

## Why

<kbd>Win</kbd>+<kbd>P</kbd> can turn a second screen on or off, but that's all it does. Switch from a 360 Hz monitor to a TV and back and you can end up at 60 Hz, with the wrong scaling, HDR in the wrong state and sound still going to the wrong place. Fixing it means a trip through Settings every time.

Display+ saves the whole setup as a profile and puts it back exactly, in one go, from a shortcut, the tray or a script.

## What it does

**Profiles**
- Which displays are on and which one is the main display
- Resolution, refresh rate, orientation and where each display sits
- Windows scaling for each display
- HDR on or off for each display
- The sound output to switch to, like the TV's HDMI audio
- A global shortcut for each profile, plus one shortcut that steps through them all
- Displays that aren't plugged in are skipped rather than treated as an error and a profile never turns every display off

**Switching**
- Shortcuts work from anywhere, even with the window closed
- A tray panel with every profile one click away plus a right-click menu
- A small pop-up confirms each switch (you can turn it off)
- `DisplayPlus.exe --apply "TV"` switches and quits, for scripts, shortcuts and Stream Deck buttons

**Everyday display settings**
- Drag displays around to arrange them, with snapping so they always line up
- Resolution, refresh rate, orientation, scaling, HDR and the main display, for every display, in one place
- Changes wait until you press **Apply**, then a 15 second countdown puts things back if a display goes blank
- **Identify** shows a big number on each display
- **Save as profile** turns whatever's on screen (applied or not) into a profile

**Monitor controls**
- Brightness, contrast and input source over DDC/CI, on monitors that support it

<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/profile-dark.png">
    <img src="docs/profile-light.png" alt="The TV profile with its shortcut and sound output" width="600">
  </picture>
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/tray-dark.png">
    <img src="docs/tray-light.png" alt="The tray panel with one click per profile" width="240">
  </picture>
</p>

## Good to know

- **Displays that are off.** Windows only lists a display's modes while it's on. Display+ remembers them each time a display is on, so you can set up a TV's profile while it's off. Before that it offers the TV's native mode.
- **TV sound.** A TV's HDMI sound output only appears once the TV is part of the desktop. Display+ waits a few seconds for it before switching.
- **Moving cables.** Displays are matched by the port they're on first, then by make and model, then by name, so profiles keep working if you move a cable to another port.
- **Displays a profile doesn't know.** If you plug in something new, existing profiles leave it alone until you add it.

## What it can't do

- **Turn a TV on or off.** That needs HDMI-CEC, which almost no PC graphics card exposes to Windows. Display+ switches the TV in and out of the desktop, not its power.
- **DDC/CI on most TVs.** Brightness and input control need the display to support DDC/CI. Most monitors do, most TVs don't.
- **Duplicate (mirror) mode.** Profiles extend the desktop. Mirroring is on the roadmap.

## Roadmap

- [x] Engine: profiles, planning, layout rules and display matching
- [x] Windows layer: CCD, GDI, DDC/CI, audio, hotkeys
- [x] WPF app with tray, overlay and editor
- [ ] First preview release
- [ ] Duplicate (mirror) mode in profiles
- [ ] Switch profiles automatically when a display is plugged in
- [ ] Code signing, so the SmartScreen warning goes away
- [ ] winget package

## Requirements

- Windows 10 (22H2) or Windows 11, x64 or ARM64
- HDR switching needs an HDR display and a recent graphics driver. Windows 11 24H2 and later is the most reliable.

## Building from source

You'll need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```
git clone https://github.com/flyteongithub/display-plus.git
cd display-plus
dotnet test
dotnet run --project src/DisplayPlus.App -- --demo
```

The engine tests run on any OS. The app and the real display tests need Windows. The display tests only read your setup; the one that applies anything applies exactly what's already there.

To build the single-file .exe yourself:

```
dotnet publish src/DisplayPlus.App -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

## Project layout

```
src/
  DisplayPlus.Core/            the engine: models, profiles, planning, layout, hotkeys, pretend hardware
  DisplayPlus.Windows/         talks to Windows: CCD and GDI display APIs, DDC/CI, audio, hotkeys
  DisplayPlus.App/             the WPF app, tray and overlays
tests/
  DisplayPlus.Core.Tests/      unit tests for the engine
  DisplayPlus.Windows.Tests/   struct layouts and read-only tests on real displays
docs/
  ARCHITECTURE.md              how the pieces fit together
```

## Contributing

Issues and pull requests are welcome. Have a read of [CONTRIBUTING.md](CONTRIBUTING.md) first.

## Licence

[MIT](LICENSE) © flyteongithub

Display+ is an independent project. It isn't affiliated with or endorsed by Microsoft.
