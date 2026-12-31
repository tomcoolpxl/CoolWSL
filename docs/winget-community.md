# Community Winget Packaging (winget-pkgs)

This repository publishes installer-first GitHub Releases with these assets:

- `CoolWSL-<version>-win-x64-setup.exe`
- `CoolWSL-<version>-win-x64.msi`
- `CoolWSL-<version>-win-x64.zip`
- `CoolWSL-<version>-win-x64.checksums.txt`

Use the setup EXE asset for the community Winget package. It avoids the current non-elevated Winget MSI handoff failure. The manifest generator falls back to the MSI only for older releases that do not publish the setup EXE.

## Published state

The package `tomcoolpxl.CoolWSL` is published in `microsoft/winget-pkgs` with versions 1.0.4, 1.0.5, 1.0.7 and 1.0.8, so `winget install --id tomcoolpxl.CoolWSL` works today.

Versions 1.0.4 and 1.0.5 use the MSI, not the setup EXE. Version 1.0.4 was submitted from this repository. Version 1.0.5 was submitted by a third-party update bot (winget-pkgs pull request #418401), which copied the 1.0.4 manifest shape. The published 1.0.5 installer manifest has `InstallerType: wix`, `Scope: machine`, `ElevationRequirement: elevationRequired`, the MSI asset as `InstallerUrl`, a package dependency on `Microsoft.DotNet.DesktopRuntime.10`, and the same `ProductCode` as 1.0.4 (`{5CD1B2D5-7EFF-4814-92B3-F218A7A8286D}`). The 1.0.5 build is self-contained, so the .NET runtime dependency is not needed.

Version 1.0.7 is the first with the corrected setup EXE manifest: https://github.com/microsoft/winget-pkgs/pull/522434. The winget-pkgs metadata consistency check compares each new version with the previous one and flags these changes, so its description explains them: the installer type changes from `wix` to `burn` because the setup EXE avoids the MSI handoff failure, the `Microsoft.DotNet.DesktopRuntime.10` dependency is removed because the app is self-contained, and `ProductCode` is now the setup bundle's code, which is its key in Installed apps, instead of an MSI product code. `AppsAndFeaturesEntries` also keeps an entry with `InstallerType: wix` and the MSI's `UpgradeCode`, so that winget can upgrade copies installed from the MSI.

Version 1.0.8 was published by the same update bot (winget-pkgs pull request #522632) while the pull request for 1.0.7 was still open, so it copied the 1.0.5 manifest again. winget refused to upgrade 1.0.7 to it, because the installer type differs. It was replaced on 2026-12-31 by the manifest with the setup EXE: https://github.com/microsoft/winget-pkgs/pull/522918. winget served the replacement about three hours after the merge.

The bot can submit a new release within hours and starts from a published manifest. Submit the generated manifest right after a release, and check what is published first.

## One-time setup

1. Fork `microsoft/winget-pkgs`.
2. Clone your fork locally.
3. Ensure `winget` is available on your machine.

Optional: if you enable GitHub Pages for this repo, you can later point `PublisherUrl` and `PackageUrl` to the site. It is not required for winget-pkgs submission.

## Generate manifests from a CoolWSL release

For tagged releases (`vX.Y.Z`), CI now generates `winget-manifests-<tag>` after the GitHub Release is published, deriving checksums from the live release assets.

You can still generate manifests locally when preparing or iterating before submission:

From the CoolWSL repo root:

```powershell
pwsh -NoProfile -File .\build\Export-WingetManifest.ps1 `
  -Version 1.0.4
```

The script defaults to downloading `CoolWSL-<version>-win-x64.checksums.txt` from the tagged GitHub Release so `InstallerSha256` matches the live release installer asset.

For current releases it prefers the published setup EXE and emits a `burn` manifest with `ElevationRequirement: elevationRequired` and no external .NET dependency. It reads the bundle's `ProductCode` from the setup EXE and the MSI's `UpgradeCode` from the MSI of the same release. For older MSI-only releases it falls back to the MSI, reads MSI metadata to populate `Publisher`, `PackageName`, `ProductCode`, and `AppsAndFeaturesEntries`, and validates that the MSI `ProductVersion` matches the requested `-Version`. It adds the .NET runtime dependency only when the MSI does not contain the runtime.

Optional: pass `-ChecksumsFile` to force a specific checksums file.

If you use a local checksums file, keep the matching `CoolWSL-<version>-win-x64-setup.exe` and `CoolWSL-<version>-win-x64.msi` beside it for current releases, or pass `-InstallerPath` explicitly. For older MSI-only releases, keep the matching `CoolWSL-<version>-win-x64.msi` beside the checksums file.

This generates files under:

```text
artifacts/winget/manifests/t/tomcoolpxl/CoolWSL/1.0.4/
```

Expected files:

- `tomcoolpxl.CoolWSL.yaml`
- `tomcoolpxl.CoolWSL.installer.yaml`
- `tomcoolpxl.CoolWSL.locale.en-US.yaml`

## Submit to winget-pkgs

1. Copy the generated version folder into your fork of `winget-pkgs` under:
   `manifests/t/tomcoolpxl/CoolWSL/<version>/`
2. Validate:

  ```powershell
  winget validate --manifest .\manifests\t\tomcoolpxl\CoolWSL\1.0.4
  ```

1. Commit and push your branch.
2. Open a pull request to `microsoft/winget-pkgs`.

## Recommended release checklist before opening the PR

1. Confirm the GitHub Release has all four files (`.exe`, `.msi`, `.zip`, `.checksums.txt`).
2. Confirm the setup EXE filename matches `CoolWSL-<version>-win-x64-setup.exe`.
3. Confirm the checksums file contains the setup EXE hash entry.
4. Test install from URL locally after merge (or from your branch with a local manifest) from a standard terminal. The setup EXE is machine-scope and always needs administrator rights, so expect a UAC prompt:

  ```powershell
  winget install --manifest .\manifests\t\tomcoolpxl\CoolWSL\1.0.4
  ```

## Notes

- Community package publication happens in `microsoft/winget-pkgs`, not in this repository.
- The script uses the release checksums file so the Winget `InstallerSha256` matches release artifacts exactly.
