# Publishing

1. Bump `<Version>` in `Directory.Build.props` and update `docs/RELEASE_NOTES.md`.
2. On GitHub, **Releases > Draft a new release**, tag it like `v0.4.0` and publish.
3. The **Release** workflow tests, builds the x64 and ARM64 `.exe` files and attaches them. Empty release notes are filled from `docs/RELEASE_NOTES.md`.

Optional, off until their secrets exist:

- **winget**: add a classic token with `public_repo` scope as `WINGET_TOKEN`. Each published release is then sent to microsoft/winget-pkgs as `flyteongithub.DisplayPlus` (portable, command `displayplus`). For a release from before the secret existed: Actions > winget > Run workflow.
- **Signing**: add a base64 `.pfx` as `SIGNING_CERT` and its password as `SIGNING_PASSWORD`.

`build/winget-manifests.ps1` writes the manifests; CI runs it on every push.
