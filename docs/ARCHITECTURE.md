# Architecture

The judgement calls (which display is which, what mode, where it goes) are plain .NET in `DisplayPlus.Core`, so they're unit tested away from Windows and the UI.

```
profile or editor state
  -> DisplayMatcher     which saved display is which connected one
  -> ProfilePlanner     modes, rotation, scaling, HDR, main display, valid layout
  -> ApplyPlan          one target per display + issues; blockers stop here
  -> DisplayWriter      1. on/off (CCD)  2. modes + layout (GDI)  3. scaling  4. HDR
  -> Audio              wait for the output, make it default
  -> re-read displays
```

| Project | Does | Depends on |
|---|---|---|
| `DisplayPlus.Core` | Models, profiles, planning, layout, matching, hotkeys, DDC/CI parsing, settings, pretend hardware | nothing |
| `DisplayPlus.Windows` | CCD/GDI display APIs, DDC/CI (dxva2), Core Audio, hotkeys, start with Windows | Core |
| `DisplayPlus.App` | WPF UI, tray, overlays | Core, Windows |

## Two display APIs

- **CCD** (`QueryDisplayConfig`/`SetDisplayConfig`): turning displays on/off, stable identities (device path, EDID), scaling and HDR.
- **GDI** (`ChangeDisplaySettingsEx`): resolution, refresh, rotation, position and main display, queued with `CDS_NORESET` and applied in one call.
- Steps with nothing to change are skipped, so re-applying the active profile does nothing.

Turning displays on: `SetTopology` keeps active paths, finds a free source per new display and calls `SetDisplayConfig` with `SDC_ALLOW_CHANGES`, falling back to `SDC_TOPOLOGY_SUPPLIED`. GDI then sets exact modes.

## Duplicates

Duplicated displays share one source. `DisplaySnapshot.Groups` builds the groups; a profile marks duplicates with `MirrorOf`. The planner leaves them out of layout and main display choice, and `ApplyPlan.GroupsDiffer` makes extend/duplicate changes count as a topology change. Sources can't be shared across graphics cards, so a cross-card duplicate gets its own space with a note.

## Switching on its own

- **Plug events:** `AppHost` fingerprints connected displays after each refresh. On change, `AutoSwitch.Pick` picks the eligible profile using the most displays. Ignored for a few seconds after any switch so it can't loop.
- **Startup:** the Run key starts `--tray`. `StartupSwitch` waits (refresh every 2 s, up to 30 s) until the profile's displays are connected, then applies. Any manual switch cancels it.

## Matching and memory

- A display is a `DisplayKey` (device path, EDID maker and product, connector instance, name). `DisplayMatcher` scores pairs: same path > same model on same port > same model > same name.
- Windows can't list modes, HDR or scaling for a display that's off, so `DisplayMemories` records them while it's on.

## Layout

`LayoutMath`: main display at 0,0, no overlaps, all displays touching. `Repair` moves the others as little as possible. The editor uses the same rules (`Snap`, `Attach`).

## Pretend hardware

`DemoHardware` (a 1440p DisplayPort monitor and a 4K HDMI TV) follows plans for real. Used by tests, `--demo` and `--render-to`, which CI uses to render every screen on each push.
