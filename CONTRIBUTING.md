# Contributing

Run `dotnet test` before and after your change, and use `--demo` for UI work. The engine (`DisplayPlus.Core`) tests run anywhere; the app and display tests need Windows.

Rules, because a bad change can leave someone with a black screen:

- Decisions live in the engine (`ProfilePlanner`, `DisplayMatcher`, `LayoutMath`). The Windows layer only carries out a plan.
- Never let a plan turn every display off.
- A missing display is a warning, not an error.
- Every planning rule gets a test in `PlannerTests` or `LayoutTests`.
- Issues get a code in `IssueCodes`; tests check the code, not the wording.
- New or changed interop structs get their SDK size in `StructLayoutTests`.
- Messages are short, plain English and say what to do next.

Before changing the Windows layer, try it with **Apply** (15 second undo), turning a display on and off and changing the main display. Say which graphics card you tested on.
