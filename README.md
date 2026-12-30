# CoolWSL

![Screenshot](./assets/screenshot.png)

CoolWSL is a desktop control center for Windows Subsystem for Linux on Windows 11. It gives you a cleaner, safer way to inspect distro state, run diagnostics, and manage common WSL tasks without memorizing command flags.

## Features

* Dashboard with WSL status, versions, and a tile for each installed distro.
* Open the default WSL terminal and shut down all running distros from the dashboard.
* A page per distro to open a terminal, start, terminate, or set it as the default.
* A structured and raw editor for each distro's `/etc/wsl.conf`, with validation, a backup before every overwrite, restore to defaults, and checks that test whether settings took effect.
* Diagnostics per distro: WSL status and version checks, plus DNS and internet probes run inside the distro.
* A Logs page with metadata-only activity history, kept for 30 days.
* The global `%UserProfile%\.wslconfig` is shown read-only. To change it, CoolWSL opens Microsoft's WSL Settings app.
* System, Light, and Dark themes.

## Requirements

* Windows 11 24H2 (build 26100) or later.
* WSL from the Microsoft Store, version 0.67.6 or later. Run `wsl --version` to check.
* An x64 PC. Arm64 is not supported.

The installers and the ZIP are self-contained, so you do not need to install .NET or the Windows App SDK.

## Install

### Winget

```powershell
winget install --id tomcoolpxl.CoolWSL
```

### GitHub Releases

Download from [GitHub Releases](https://github.com/tomcoolpxl/CoolWSL/releases). Each release has these files:

* `CoolWSL-<version>-win-x64-setup.exe` for a normal install. Use this one if you are not sure.
* `CoolWSL-<version>-win-x64.zip` for a portable copy. Extract it and run `CoolWSL.App.exe`.
* `CoolWSL-<version>-win-x64.msi` for managed deployment, for example through Intune or Group Policy.
* `CoolWSL-<version>-win-x64.checksums.txt` with the SHA-256 hash of each file.

The setup EXE and the MSI install for all users and ask for administrator rights. Uninstall CoolWSL from Settings, Apps, Installed apps.

### SmartScreen warning

The installers are not code-signed yet, so Windows SmartScreen may show "Windows protected your PC" when you run them. To continue, select "More info", check that the file name matches what you downloaded, then select "Run anyway". You can compare the file's hash with the checksums file first:

```powershell
Get-FileHash .\CoolWSL-<version>-win-x64-setup.exe -Algorithm SHA256
```

## Local Build (Brief)

Prerequisites:

* Windows 11
* .NET 10 SDK

Build and test:

```powershell
dotnet restore .\CoolWSL.sln
dotnet build .\CoolWSL.sln -c Debug
dotnet test .\CoolWSL.Tests\CoolWSL.Tests.csproj -c Debug
```

Run the app locally:

```powershell
dotnet run --project .\CoolWSL.App\CoolWSL.App.csproj -c Debug
```

Create local installer artifacts (setup EXE, MSI, and ZIP):

```powershell
pwsh -NoProfile -File .\build\Invoke-ReleaseInstaller.ps1 -Version 1.0.0 -OutputDirectory artifacts\release-local
```

Maintainers: the winget submission flow is in [`docs/winget-community.md`](docs/winget-community.md), and the code signing preparation is in [`docs/code-signing.md`](docs/code-signing.md).

## Code signing policy

Releases are not signed yet. CoolWSL is preparing to apply to SignPath Foundation for free code signing of open-source projects. Once the application is accepted, release installers will be signed and this section will carry the line: Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org).

Only files built from this repository by its GitHub Actions release workflow will be signed. Third-party files, such as the Microsoft .NET and Windows App SDK runtime files included in the installers, are not signed under this policy.

Team roles:

* Authors (committers): [tomcoolpxl](https://github.com/tomcoolpxl)
* Reviewers: [tomcoolpxl](https://github.com/tomcoolpxl)
* Approvers: [tomcoolpxl](https://github.com/tomcoolpxl)

The project has one maintainer, who holds all three roles. Every signing request will be approved by hand.

### Privacy

This program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it.

CoolWSL has no telemetry, no update check, and no network code of its own. It talks only to `wsl.exe` and to files on your PC. Its logs, settings, and backups stay under `%LocalAppData%\CoolWSL\`.

Two actions reach the network only when you choose them:

* Selecting Refresh on a distro's Diagnostics tab runs probes inside that distro: a DNS lookup of `learn.microsoft.com`, and a connection test to `https://learn.microsoft.com` with `curl` or `wget`, or `ping 1.1.1.1` when neither is installed.
* The repository and issue links on the Settings page open in your web browser.

CoolWSL includes Microsoft's .NET and Windows App SDK runtimes. Microsoft's license terms for the Windows App SDK say it may send usage data to Microsoft, as described in the [Microsoft Privacy Statement](https://aka.ms/privacy).

## License

CoolWSL is released under the [MIT License](LICENSE).
