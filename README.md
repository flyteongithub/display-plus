<h1 align="center">
  <img src="src/DisplayPlus.App/Assets/DisplayPlus.png" width="64" alt=""><br>
  Display+
</h1>

<p align="center">
  Display profiles for Windows. Save any multi-display setup and switch to it with one key press.<br>
  Profiles remember layout, resolution, refresh rate, HDR, scaling, duplicate or extend and sound output, not just which screens are on.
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
    <img src="docs/screenshot-light.png" alt="Display+ showing two displays side by side in the arrangement view" width="860">
  </picture>
</p>

## Download and run

1. Grab the latest `.exe` from **[Releases](https://github.com/flyteongithub/display-plus/releases/latest)**. Pick `win-x64` for almost any PC, or `win-arm64` for Snapdragon and other ARM laptops.
2. Double-click it. It's a single file with nothing to install and it doesn't need admin rights.
3. The app isn't code-signed yet, so Windows may say **"Windows protected your PC"**. Click **More info**, then **Run anyway**.

Or with winget, once the package is through review: `winget install flyteongithub.DisplayPlus`

On first run Display+ looks at what's plugged in and makes a profile for each display on its own plus one with everything on, with shortcuts <kbd>Ctrl</kbd>+<kbd>Alt</kbd>+<kbd>1</kbd>, <kbd>2</kbd>, <kbd>3</kbd> and so on. A laptop with two monitors gets **Laptop screen**, one profile per monitor and **All displays**; a monitor and a TV get **Monitor**, **TV**, **Both** and **Duplicate**, the same four choices as <kbd>Win</kbd>+<kbd>P</kbd> but with every setting kept. Rename them, change them or add your own. It then sits in the tray so the shortcuts work with the window closed.

Want to look around without touching your real displays? Run `DisplayPlus.exe --demo` for pretend hardware.

## Why

Windows forgets more than it should every time displays come and go. Dock a laptop, switch a gaming monitor over to a TV, turn off a side screen for a game or plug in a projector. Each time you can end up at 60 Hz, with the wrong scaling, the wrong main display, HDR in the wrong state, displays in the wrong order and sound going to the wrong place. <kbd>Win</kbd>+<kbd>P</kbd> only picks which screens are on. Fixing the rest means a trip through Settings every time.

Display+ saves the whole setup, for any number of displays, as a profile and puts it back exactly, in one go, from a shortcut, the tray or a script.

## What it does

**Profiles**
- Which displays are on and which one is the main display
- Extend or duplicate, per display: any display can show the same picture as another
- Resolution, refresh rate, orientation and where each display sits
- Windows scaling for each display
- HDR on or off for each display
- The sound output to switch to, like a TV's or monitor's HDMI audio or a headset
- A global shortcut for each profile, plus one shortcut that steps through them all
- Displays that aren't plugged in are skipped rather than treated as an error and a profile never turns every display off

**Switching**
- Shortcuts work from anywhere, even with the window closed
- Profiles can switch by themselves when displays are plugged in or unplugged, like docking a laptop. If several fit, the one using the most displays wins
- Pick a startup profile and Display+ switches to it when Windows starts
- A tray panel with every profile one click away plus a right-click menu
- A small pop-up confirms each switch (you can turn it off)
- `DisplayPlus.exe --apply "Desk"` switches and quits, for scripts, shortcuts and Stream Deck buttons

**Everyday display settings**
- Drag displays around to arrange them, with snapping so they always line up
- Resolution, refresh rate, orientation, scaling, HDR, duplicate or extend and the main display, for every display, in one place
- Changes wait until you press **Apply**, then a 15 second countdown puts things back if a display goes blank
- **Identify** shows a big number on each display
- **Save as profile** turns whatever's on screen (applied or not) into a profile

**Monitor controls**
- Brightness, contrast and input source over DDC/CI, on monitors that support it

<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/profile-dark.png">
    <img src="docs/profile-light.png" alt="A profile with its shortcut and sound output" width="600">
  </picture>
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/tray-dark.png">
    <img src="docs/tray-light.png" alt="The tray panel with one click per profile" width="240">
  </picture>
</p>

## Good to know

<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/duplicate-dark.png">
    <img src="docs/duplicate-light.png" alt="Two displays duplicating each other, shown as one tile marked 1 | 2" width="600">
  </picture>
</p>

- **Displays that are off.** Windows only lists a display's modes while it's on. Display+ remembers them each time a display is on, so you can set up a profile for a display that's currently off. Before it has seen one on, it offers the display's native mode.
- **Sound that comes and goes.** HDMI and DisplayPort sound outputs only appear while that display is part of the desktop. Display+ waits a few seconds for them before switching sound.
- **Moving cables.** Displays are matched by the port they're on first, then by make and model, then by name, so profiles keep working if you move a cable to another port.
- **Displays a profile doesn't know.** If you plug in something new, existing profiles leave it alone until you add it.
- **Duplicates.** A duplicate shows the picture of the display it copies, at that display's resolution. Displays on different graphics cards can't share a picture, so a duplicate across cards gets its own space instead, with a note.
- **Automatic switching.** It only reacts to displays being plugged in or unplugged, not to profiles you switch to yourself. It also waits a few seconds after any switch so a display that flickers off and on can't set it going again.
- **Startup profile.** Set it on a profile's page (When Windows starts) or in Settings. It needs Start with Windows on. Displays can be slow to appear after you sign in, so Display+ waits up to 30 seconds for the profile's displays, then switches with whatever is there. If you switch to something else yourself in that time, your choice wins.

## What it can't do

- **Switch a display's power.** Turning a display off in a profile takes it off the desktop and most monitors then go to standby by themselves. TVs usually stay on with a "no signal" screen; powering them off needs HDMI-CEC, which almost no PC graphics card exposes to Windows.
- **DDC/CI on most TVs.** Brightness and input control need the display to support DDC/CI. Most monitors do, most TVs don't.

## Roadmap

- [x] Engine: profiles, planning, layout rules and display matching
- [x] Windows layer: CCD, GDI, DDC/CI, audio, hotkeys
- [x] WPF app with tray, overlay and editor
- [x] First preview release
- [x] Duplicate (mirror) mode in profiles
- [x] Switch profiles automatically when a display is plugged in
- [x] A startup profile, switched to when Windows starts
- [ ] Code signing, so the SmartScreen warning goes away (the release workflow is ready; it needs a certificate, see [PUBLISHING.md](docs/PUBLISHING.md))
- [ ] winget package (the workflow is ready; it needs a token, see [PUBLISHING.md](docs/PUBLISHING.md))
- [ ] Per-app profiles: switch when a game or app starts and back when it closes
- [ ] Night light and colour profiles per profile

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
build/
  winget-manifests.ps1         writes winget manifests for a release
docs/
  ARCHITECTURE.md              how the pieces fit together
  PUBLISHING.md                releases, winget and code signing
```

## Contributing

Issues and pull requests are welcome. Have a read of [CONTRIBUTING.md](CONTRIBUTING.md) first.

## Licence

[MIT](LICENSE) © flyteongithub

Display+ is an independent project. It isn't affiliated with or endorsed by Microsoft.
