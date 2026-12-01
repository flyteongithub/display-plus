# Publishing

How a release gets built, signed and onto winget. Everything here runs in GitHub Actions; the parts that need an account or a certificate are switched off until the matching secret exists.

## Releases

Draft a release on GitHub with a tag like `v0.2.0` and publish it. The **Release** workflow tests, builds the x64 and ARM64 .exe files, signs them if signing is set up, attaches them to the release and fills in the notes from `docs/RELEASE_NOTES.md` if the release has none.

## winget

The **winget** workflow sends each published release to the [winget community repository](https://github.com/microsoft/winget-pkgs) as `flyteongithub.DisplayPlus`, so people can run:

```
winget install flyteongithub.DisplayPlus
```

To turn it on:

1. Create a classic GitHub token with only the `public_repo` scope (Settings > Developer settings > Personal access tokens > Tokens (classic)).
2. Add it to this repo as an Actions secret called `WINGET_TOKEN` (Settings > Secrets and variables > Actions).
3. To send a release that came out before the secret existed, go to Actions > winget > Run workflow and enter its tag.

[wingetcreate](https://github.com/microsoft/winget-create) forks `microsoft/winget-pkgs` under your account and opens a pull request. Microsoft's bots validate it and a moderator merges it, which usually takes a few days for a new package. Later versions go through the same way.

`build/winget-manifests.ps1` writes the manifests. It installs as a portable app with the command `displayplus`. CI runs the script on every push so it can't quietly break.

## Code signing

Unsigned apps get the "Windows protected your PC" warning until enough people have run them. Signing fixes that. Since June 2023 code signing keys have to live on hardware or in a cloud service, so most new certificates can't be exported as a file any more. The realistic options:

**Azure Artifact Signing** (Microsoft's service, called Trusted Signing until recently). A monthly subscription with identity validation. Availability for individual developers depends on your country, so check the current eligibility before signing up. Once set up, add a step like this to `.github/workflows/release.yml` just before "Attach to the release". Check the [action's README](https://github.com/Azure/artifact-signing-action) for the current version and input names:

```yaml
      - name: Sign with Artifact Signing
        uses: azure/artifact-signing-action@<version>
        with:
          azure-tenant-id: ${{ secrets.AZURE_TENANT_ID }}
          azure-client-id: ${{ secrets.AZURE_CLIENT_ID }}
          azure-client-secret: ${{ secrets.AZURE_CLIENT_SECRET }}
          endpoint: ${{ secrets.ARTIFACT_SIGNING_ENDPOINT }}
          signing-account-name: ${{ secrets.ARTIFACT_SIGNING_ACCOUNT }}
          certificate-profile-name: ${{ secrets.ARTIFACT_SIGNING_PROFILE }}
          files-folder: ${{ github.workspace }}
          files-folder-filter: exe
          file-digest: SHA256
          timestamp-rfc3161: http://timestamp.acs.microsoft.com
          timestamp-digest: SHA256
```

**SignPath Foundation.** Free signing for open source projects that meet their criteria. Apply on their site; they provide their own GitHub Action.

**A certificate you can export as a .pfx** (older certificates, or a self-signed one for testing). The Release workflow already handles this: add the file as a base64 `SIGNING_CERT` secret and its password as `SIGNING_PASSWORD`. The .exe files are then signed with SHA-256 and a timestamp. A self-signed certificate won't stop the SmartScreen warning.

To make the base64 text on Windows:

```
[Convert]::ToBase64String([IO.File]::ReadAllBytes("cert.pfx")) | Set-Clipboard
```
