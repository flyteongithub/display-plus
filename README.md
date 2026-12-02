<h1 align="center">
  <img src="src/DisplayPlus.App/Assets/DisplayPlus.png" width="64" alt=""><br>
  Display+
</h1>

<p align="center">Display profiles for Windows. Save a multi-display setup and switch to it with one hotkey.</p>

<p align="center">
  <a href="https://github.com/flyteongithub/display-plus/releases/latest"><img alt="Download" src="https://img.shields.io/github/v/release/flyteongithub/display-plus?include_prereleases&label=download"></a>
  <a href="https://github.com/flyteongithub/display-plus/actions/workflows/ci.yml"><img alt="CI" src="https://github.com/flyteongithub/display-plus/actions/workflows/ci.yml/badge.svg"></a>
  <a href="LICENSE"><img alt="MIT licence" src="https://img.shields.io/badge/licence-MIT-green"></a>
</p>

<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/screenshot-dark.png">
    <img src="docs/screenshot-light.png" alt="Display+ showing two displays side by side in the arrangement view" width="860">
  </picture>
</p>

## Download

1. Get the `.exe` from **[Releases](https://github.com/flyteongithub/display-plus/releases/latest)**: `win-x64` for most PCs, `win-arm64` for ARM laptops.
2. Run it. Nothing to install, no admin needed. Windows 10 22H2 or 11.
3. It isn't code-signed, so on **"Windows protected your PC"** click **More info**, then **Run anyway**.

On first run it makes a profile per display plus one with everything on, bound to <kbd>Ctrl</kbd>+<kbd>Alt</kbd>+<kbd>1</kbd>, <kbd>2</kbd>, <kbd>3</kbd>... It then sits in the tray. `DisplayPlus.exe --demo` uses pretend displays.

## What it does

A profile saves, per display: on or off, main display, extend or duplicate, resolution, refresh rate, orientation, position, scaling and HDR, plus the sound output.

- Global hotkey per profile, and one that cycles through them
- Switches automatically when displays are plugged in or unplugged
- Startup profile applied when Windows starts
- Tray panel, right-click menu and a pop-up on each switch
- `DisplayPlus.exe --apply "Desk"` for scripts and Stream Deck
- Drag-to-arrange editor for everyday settings, with a 15 second undo countdown
- Brightness, contrast and input source over DDC/CI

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

Good to know:

- Displays that aren't connected are skipped. A profile never turns every display off.
- Displays are matched by port, then make and model, then name, so moving a cable doesn't break profiles.
- It remembers each display's modes while it's on, so you can edit a profile for a display that's off.
- It can't power TVs off (that needs HDMI-CEC) and DDC/CI works on most monitors but few TVs.

## Build

Needs the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```
dotnet test
dotnet run --project src/DisplayPlus.App -- --demo
```

The display tests only read your setup. See [CONTRIBUTING.md](CONTRIBUTING.md) and [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).

## Licence

[MIT](LICENSE). Not affiliated with Microsoft.
