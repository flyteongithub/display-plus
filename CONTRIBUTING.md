# Contributing to Display+

Thanks for wanting to help. Display+ changes how people's screens are set up, so a bad change can leave someone looking at a black screen. The rules below are there to stop that.

## Getting set up

1. Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).
2. Clone the repo and run `dotnet test`. Everything should pass before you change anything.
3. Run the app with `--demo` to work on the UI without touching your real displays.

The engine (`DisplayPlus.Core`) builds and tests on Windows, macOS and Linux. The app and the real display tests need Windows. The real display tests only read your setup, or apply exactly what's already there.

## Ground rules

- **Decisions live in the engine.** Which display is which, what mode to use and where displays go are worked out in `ProfilePlanner`, `DisplayMatcher` and `LayoutMath`. The Windows layer carries out a plan; it doesn't make choices.
- **Never turn every display off.** No setting or flag should let a plan with no enabled displays through.
- **Skip, don't fail.** A display that isn't connected is a warning, not an error. The rest of the profile still applies.
- **Every planning rule needs a test.** Add it to `PlannerTests` or `LayoutTests`, using the pretend displays in `TestDisplays`.
- **Issues get a code in `IssueCodes`.** Tests should check the code, not the wording.
- **Struct layouts are checked.** If you add or change an interop struct, add its size from the Windows SDK headers to `StructLayoutTests`.
- **Write messages for normal people.** Short, plain English and say what to do next. "LG TV isn't connected, so it's skipped." is better than "Target not available (0x80070490)".

## Testing on real hardware

Changing displays can go wrong in ways tests don't catch. Before sending a change to the Windows layer:

- Try it with the window's **Apply** button first, so the 15 second countdown can put things back.
- Try turning a display on, turning it off and changing the main display.
- If you can, try a display on HDMI and one on DisplayPort, and say what graphics card you used.

## Pull requests

- Keep them focused. One fix or feature per PR is easiest to review.
- Say what changed and why. If it touches the Windows layer, say what you tested on.
- Make sure `dotnet test` passes and the build has no warnings.

## Reporting bugs

Open an issue with your Windows version, graphics card, what's connected (and how), what you did, what you expected and what happened. Strip out anything you'd rather not share, like serial numbers.
