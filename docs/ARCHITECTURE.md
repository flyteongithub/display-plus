# Architecture

Display+ is split so the judgement calls (which display is which, what mode to use, where things go) can be tested properly, away from Windows and away from the UI.

```
   A profile, or the live editor's current state
          │
          ▼
   DisplayMatcher        which saved display is which connected display
          │
          ▼
   ProfilePlanner        modes, rotation, scaling, HDR, main display, a valid layout
          │
          ▼
   ApplyPlan             one target per connected display + issues (info, warning, blocker)
          │
          │   blockers stop here: nothing changes
          ▼
   DisplayWriter         1. on/off (CCD)  2. modes and layout (GDI)  3. scaling  4. HDR
          │
          ▼
   Audio                 waits for the output to appear, then makes it the default
          │
          ▼
   Read the displays again
```

## Projects

| Project | What it does | Depends on |
|---|---|---|
| `DisplayPlus.Core` | Models, profiles, planning, layout rules, display matching, hotkeys, DDC/CI capability parsing, settings storage and pretend hardware. No Windows APIs, so it builds and tests anywhere. | nothing |
| `DisplayPlus.Windows` | Reads displays (CCD paths and target names, GDI modes), carries out plans, DDC/CI through dxva2, the default sound output through Core Audio, global hotkeys, start with Windows. | Core |
| `DisplayPlus.App` | The WPF app: arrangement canvas, settings, profile editor, tray icon and panel, overlays. | Core, Windows |

## Why two display APIs

- **CCD** (`QueryDisplayConfig`, `SetDisplayConfig`) is the only proper way to switch displays on and off and to read stable identities: device paths, EDID maker and product codes. Scaling and HDR are also CCD device-info calls.
- **GDI** (`ChangeDisplaySettingsEx`) is still the most dependable way to set resolution, refresh rate, rotation, position and the main display together. Every display is queued with `CDS_NORESET`, then applied in one call so the desktop only rearranges once.

Each step is skipped when nothing about it changes, so switching to a profile that's already active does nothing at all and the screens only flicker when they have to.

## Turning displays on

`SetTopology` keeps the active paths of displays that stay on (with their modes), finds a free source on the graphics card for each display being turned on and hands the lot to `SetDisplayConfig` with `SDC_ALLOW_CHANGES`, so Windows fills in modes for the new ones. If the driver refuses, it tries again with `SDC_TOPOLOGY_SUPPLIED`, which uses whatever Windows remembers for that set of displays. The GDI step then sets the exact modes and positions.

## Duplicates

Windows duplicates displays by giving them one source between them. A snapshot records each active display's source as `SourceKey`; `DisplaySnapshot.Groups` turns that into groups of displays showing the same picture, main member first. A profile says `MirrorOf` for each duplicate. The planner links each duplicate to the display it copies, which has to be on and have its own picture, leaves duplicates out of the layout and main display choice. It also compares the wanted grouping with the current one (`ApplyPlan.GroupsDiffer`), so switching between extend and duplicate counts as a topology change even with the same displays on.

`SetTopology` gives each display with its own picture a source (keeping the current one where it can), then puts each duplicate on its main display's source. Sources can't be shared across graphics cards, so a duplicate on another card gets its own space with a note instead of failing the switch.

## Automatic switching

After every refresh `AppHost` compares a fingerprint of the connected displays (on or off) with the last one. When it changes, `AutoSwitch.Pick` chooses among profiles with automatic switching on whose displays are all connected, preferring the one that uses the most displays. Switching a profile never changes which displays are connected. Plug events are also ignored for a few seconds after any switch, so it can't loop.

## Startup profile

The Run key starts the app with `--tray`. When it does, `AppHost.SwitchAtStartupAsync` looks up `StartupSwitch.Pick` (a chosen profile that still exists, with start with Windows on). It refreshes every 2 seconds until `StartupSwitch.IsReady` (every display the profile turns on is connected) or 30 seconds pass, then applies, retrying failures until the deadline. Automatic switching is held off while it waits, and any other switch cancels it. It only shows the switch pop-up if the displays actually changed or the switch failed.

## Identity and matching

A display is a `DisplayKey`: device path, EDID maker, product code, connector instance and the monitor's own name. `DisplayMatcher` scores pairs (same path beats same model on the same port, beats same model, beats same name) and pairs them greedily, so two identical monitors stay apart by path and a monitor moved to another port is still found.

## Memory

Windows can't list modes, HDR support or scaling options for a display that's off. `DisplayMemories` records them whenever a display is on and fills them in when it's off, so a TV's profile can be edited with the TV off.

## Layout rules

`LayoutMath` keeps layouts inside Windows' rules: main display at 0,0, no overlaps, every display touching the group. `Repair` keeps the main display fixed and nudges the rest as little as possible. The editor uses the same rules while dragging (`Snap`, `Attach`) so what you see is what gets applied.

## Pretend hardware

`DemoHardware` implements the display, audio and DDC/CI interfaces with a 1440p monitor on DisplayPort and a 4K TV on HDMI. It follows plans for real, so the tests and the `--demo` and `--render-to` modes behave like the real thing. CI renders every screen with it on each push.
