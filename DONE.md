# CoolWSL Done

## winget manifest without DisplayVersion - 2027-01-01

- `build/Export-WingetManifest.ps1` no longer writes `DisplayVersion`, because the winget schema documentation says to omit it when it equals `PackageVersion`. The manifest generated for 1.0.8 validates and is the same as the published one.

## winget 1.0.7 and 1.0.8 - 2026-12-31

- The 1.0.7 manifest with the setup EXE is merged in winget-pkgs.
- A third-party bot published 1.0.8 first, with the MSI and the shape of the 1.0.5 manifest. In Windows Sandbox winget refuses to upgrade 1.0.7 to it, because the installer type differs. The replacement manifest is merged, and `winget show` gives the setup EXE with the release's hash: https://github.com/microsoft/winget-pkgs/pull/522918.
- The replacement was tested in an elevated Windows Sandbox session with winget v1.30.320: it upgrades 1.0.7, offers no second upgrade, uninstalls, and sees a copy from the 1.0.8 MSI as up to date. A test build of a later setup EXE upgrades that MSI copy and uninstalls.

## Release v1.0.8 - 2026-12-30

- Ships the four fixes and the WiX update below. The release workflow passed its tests, the installer build and the smoke launch of the packaged app.
- The release carries exactly the setup EXE, MSI, ZIP and checksums, and the published hashes match the checksums file. The published ZIP was started and shows the whole `.wslconfig` on the first visit. The generated winget manifest validates.

## Checks in the running app after v1.0.7 - 2026-12-30

- Fixed: the `.wslconfig` viewer on the Settings page showed only the first line on the first visit.
- Fixed: the cards on a distro's Overview tab were cut off at the right edge.
- Fixed: the Tab key reached only one of the wsl.conf settings and skipped the rest.
- Fixed: the description of a setting touched its input box.
- WiX updated from 7.0.0 to 7.0.1. A test build with it upgraded 1.0.7 and uninstalled cleanly.
- The wsl.conf editor was walked through on a test distro: switching distro with unsaved edits, failed and successful saves, the overwrite question after an outside change, Save and terminate, Reload, Defaults, Verify, and a file that is not UTF-8.
- The navigation pane and status bar follow start, terminate, set default, export, shutdown all, and distros added or removed outside the app. Open terminal starts the right distro. Light, dark and system themes look right.
- Narrator reads the name and value of all 18 settings. This was checked in Windows Sandbox with a stand-in `wsl.exe`.
- WSL's own Dutch, German, French and Japanese messages are read correctly, with a stand-in `wsl.exe` that prints them.
- In Windows Sandbox without WSL the app says that WSL is not installed, and the WSL Settings button says that the app could not be opened.
- Upgrades from 1.0.5 to 1.0.7 work with the setup EXE, with the MSI and from the MSI to the setup EXE: `REINSTALLMODE` changes to `amus`, no component is disallowed, both runtime files are there, and the app starts and uninstalls. One unlogged uninstall ended with 1603 and left the app installed; the same steps, repeated twice with a log, and four other uninstalls succeeded, so the cause is unknown. If it returns, run the setup with `/uninstall /log`.
- winget v1.30.320 upgrades 1.0.5 from the MSI to 1.0.7 with the generated manifest and uninstalls it again, in an elevated Windows Sandbox session. SmartScreen stopped the unsigned setup once and was told to run it; winget's source marks files from the community repository as trusted, so this belongs to local manifests. The manifest is submitted to winget-pkgs as https://github.com/microsoft/winget-pkgs/pull/522434.
- Verified with `dotnet test` (236 passed) and on screen with the self-contained Release build.

## Release v1.0.7 - 2026-12-30

- Ships the code review fixes below. The release workflow passed its tests, the installer build and the smoke launch of the packaged app, which now opens the real window.
- The release carries exactly the setup EXE, MSI, ZIP and checksums, and the published hashes match the checksums file.

## Code review fixes after v1.0.6 - 2026-12-30

- Saving `/etc/wsl.conf` keeps the file's mode, owner and symbolic link, refuses a file that is not UTF-8, and asks before overwriting changes made outside the app.
- Unsaved edits survive a refresh without an answer from WSL; closing the window with unsaved edits asks first.
- Terminate and Restore defaults act only on the distro named in the dialog; a finished action no longer pulls the page back to an earlier distro; diagnostics belong to one distro.
- Verify compares each result with the configured value; the systemd, automount, hosts, resolv.conf, hostname, interop, user and GPU probes were replaced, and the time zone reports that it cannot tell.
- Section headers and values follow WSL's own parser in `/etc/wsl.conf` and `.wslconfig`.
- Open terminal starts the distro itself instead of a Terminal profile; missing WSL and translated WSL errors are recognised; exporting and converting distros cannot be started; a refresh loads the inventory once.
- The setting controls have names for screen readers.
- The smoke test loads the window and start page and fails when they fail; the release scripts refuse a non-empty output folder outside `artifacts/`.
- Verified on 2026-12-30 with `dotnet test` (236 passed), smoke runs of the self-contained Release build and of a build with a start page that throws, the file service and probes in Ubuntu-24.04 on a test path, and the close question in the running app. The open checks are in `TODO.md`.

## Release v1.0.6 - 2026-12-30

- CI and the release job build, test and smoke-launch the self-contained variant that ships; both completed on GitHub runners.
- The MSI sets `REINSTALLMODE=amus` on upgrade so files whose version went down with Windows App SDK 2.7.2 are kept.
- The winget setup-EXE manifest uses schema 1.28.0, `elevationRequired`, the bundle's ProductCode and an entry with the MSI UpgradeCode.
- The release carries exactly the setup EXE, MSI, ZIP and checksums.

## Project review fixes - December 2026

- INI model follows WSL's own grammar: first duplicate key wins across repeated sections, `#` comments only (also inline), WSL quoting and escapes, edited values quoted and escaped, 1 to 4 digit mount masks accepted.
- `wsl.exe` runs with `WSL_UTF8=1`; output is decoded by detection (UTF-16LE or UTF-8); stdin is UTF-8; every command has a timeout.
- A failed `/etc/wsl.conf` read is reported as a failure, not a missing file, and blocks save and restore-defaults; the backup is written before any overwrite.
- Editor state belongs to the distro it was loaded for; unsaved edits survive tab and page changes and are discarded only after confirmation; "Save and terminate" terminates only the saved distro, only after a successful save and a confirmation.
- Refreshing settings rows no longer writes keys; absent keys show WSL's default.
- Values and paths reach in-distro shell scripts as arguments, not script text.
- A machine with no distros shows an empty list; the default distro comes from the list marker, so non-English Windows works.
- wsl.conf and .wslconfig schemas match Microsoft's documentation as of 2026-10-16, including `.wslconfig` `[general]`.
- Navigation pane and status bar follow a shared status feed; unhandled exceptions are logged and shown; the Logs page loads off the UI thread; placeholder UI and `PlaceholderPage` removed.
- Release workflow uploads four named assets, refuses to overwrite an existing release, and smoke-launches the packaged app; CI runs on pushes to `main`; actions updated; Dependabot added.
- Windows App SDK 2.7.2 and Microsoft.Extensions 10.0.16; `Product` set to CoolWSL.
- `.artifacts/` and `.claude/settings.local.json` untracked; logo renamed; README, winget and code-signing docs updated.
- Verified on 2026-12-30 with `dotnet build CoolWSL.sln -c Debug --no-incremental` (0 warnings), `dotnet test` (193 passed), smoke runs of the Debug build and the self-contained Release build, and `actionlint` on both workflows. Not verified by hand in the running UI and not yet run in CI; the open checks are in `TODO.md`.

## Delivery automation update - tag release Winget artifact automation delivered

- Updated `.github/workflows/release.yml` so every stable `vX.Y.Z` tag run now generates Winget manifests from the produced checksums file via `build/Export-WingetManifest.ps1`.
- Added workflow artifact upload for generated manifests as `winget-manifests-vX.Y.Z` with 30-day retention.
- Updated `docs/winget-community.md` and `README.md` so maintainers know the manifests are generated automatically in CI and still reproducible locally.
- Verified edited files with workspace diagnostics (`get_errors`) on 2026-05-04 with no reported issues.

## Delivery automation update - community winget packaging handoff delivered

- Added `build/Export-WingetManifest.ps1` to generate community `winget-pkgs` manifests from stable release metadata and the release `.checksums.txt` file.
- Added `docs/winget-community.md` with a maintainer-focused workflow for generating manifests, validating, and submitting a PR to `microsoft/winget-pkgs`.
- Updated `README.md` with a new community Winget section and direct link to the maintainer workflow document.
- Verified `pwsh -NoProfile -File .\build\Export-WingetManifest.ps1 -Version 1.0.4 -ChecksumsFile .\artifacts\release-1.0.4-buildoutput\CoolWSL-1.0.4-win-x64.checksums.txt` on 2026-05-04, generating the expected three manifests under `artifacts/winget/manifests/t/tomcoolpxl/CoolWSL/1.0.4`.

## Delivery automation update - installer-first release artifacts delivered

- Added `build/Invoke-ReleaseInstaller.ps1` to produce stable release artifacts from a self-contained install-folder publish: MSI installer, ZIP portable package, and SHA-256 checksums file.
- Added WiX-based packaging project files (`build/CoolWSL.Installer.wixproj` and `build/CoolWSL.Installer.Package.wxs`) and wired them into the release packaging flow.
- Updated `.github/workflows/release.yml` to publish installer-first release assets (`.msi`, `.zip`, `.checksums.txt`) for stable version tags.
- Resolved WiX packaging blockers encountered during local validation (EULA acceptance, shortcut authoring, component GUID rules, and menu-folder uninstall cleanup) and retained targeted ICE suppression where Windows App SDK file metadata required it.
- Verified local end-to-end packaging on 2026-05-03 using `pwsh -NoProfile -File .\build\Invoke-ReleaseInstaller.ps1 -Version 0.1.3 -OutputDirectory artifacts\release-local-installer`, producing `CoolWSL-0.1.3-win-x64.msi`, `CoolWSL-0.1.3-win-x64.zip`, and `CoolWSL-0.1.3-win-x64.checksums.txt`.
- Updated release documentation to installer-first baseline in `README.md` and architecture decision records in `ARCHITECTURE.md`.

## Delivery automation - CI, release packaging, and winget-friendly MSIX flow delivered (historical, superseded)

- Added `.github/workflows/ci.yml` using the official GitHub Actions .NET path on `windows-latest`: `actions/checkout`, `actions/setup-dotnet` with `global.json`, solution restore/build, test execution, non-interactive smoke launch, and artifact upload for test results.
- Added `.github/workflows/release.yml` for stable `vX.Y.Z` tags. The workflow restores, tests, decodes a signing certificate from repository secrets, builds a signed Release package, uploads artifacts, and publishes assets to the matching GitHub Release with generated notes.
- Added `.github/release.yml` so GitHub-generated release notes can group labeled pull requests into stable categories instead of falling back to an unstructured changelog.
- Added `build/Invoke-ReleasePackage.ps1`, a reusable packaging entrypoint that stamps a temporary MSIX manifest, derives `X.Y.Z.0` package versions from app SemVer, exports SHA-256 sidecar files, supports signed and unsigned builds, and emits GitHub Actions outputs for downstream steps.
- Updated `CoolWSL.App/CoolWSL.App.csproj` so Release packaging can override the manifest path and defaults to a single `.msix` instead of an `.msixbundle`, which keeps the installer smaller for the repo's current x64-only delivery path.
- Updated `README.md` and `.gitignore` with the CI/release flow, required signing secrets, tag-based release command, and the winget guidance that the signed `.msix` release asset is the intended small installer.
- Fixed `CoolWSL.Tests/App/Distro/DistroSettingsViewModelTests.cs` so the superseded-load test reflects the current `SetSelectedDistro()` plus `LoadAsync()` contract instead of hanging while waiting for work that never started. This was required to make the new CI test gate pass cleanly.
- Verified `pwsh -NoProfile -File .\build\Invoke-ReleasePackage.ps1 -Version 0.1.3 -Unsigned -OutputDirectory artifacts\release-local-test` (stamped single `.msix` plus `.sha256.txt`), `dotnet test .\CoolWSL.Tests\CoolWSL.Tests.csproj -c Debug` (84 passed), and `dotnet run --project .\CoolWSL.App\CoolWSL.App.csproj -c Debug` with `COOLWSL_SMOKE_TEST=1` and `COOLWSL_SMOKE_TEST_FILE` (marker written) on 2026-05-03.

## Phase 1 - Delivery baseline and packaging decision ratified

- Chose packaged WinUI 3 delivery using single-project MSIX and framework-dependent Windows App SDK `2.0.1`, with signed MSIX sideload as the initial install path and optional `.appinstaller` support for direct updates.
- Locked `.NET 10` LTS, planned target `net10.0-windows10.0.26100.0`, Windows 11 24H2 (build 26100), and Microsoft Store WSL `0.67.6+` as the supported baseline.
- Defined baseline behavior for WSL1 distros, Docker Desktop distros, admin-only actions, persistent app-data paths, and 30-day metadata-only log retention.
- Added `ARCHITECTURE.md` and refreshed README.md, REQUIREMENTS.md, DESIGN.md, IMPLEMENTATION_PLAN.md, and TODO.md to reflect the ratified baseline.
- Verified the decisions against current Microsoft Learn guidance for Windows App SDK deployment, Windows app distribution, Windows 11 lifecycle and build numbers, WSL commands, and WSL configuration behavior on 2026-05-01.

## Phase 2 - Buildable WinUI solution skeleton established

- Created `CoolWSL.sln` plus the initial `CoolWSL.App`, `CoolWSL.Core`, `CoolWSL.Wsl`, `CoolWSL.Configuration`, `CoolWSL.Diagnostics`, and `CoolWSL.Tests` projects.
- Wired the WinUI 3 app entry point, main window, shell page, navigation frame, and dependency injection bootstrap for the initial Windows 11 shell.
- Added baseline shared models, service-registration boundaries, and smoke tests without implementing WSL behavior yet.
- Verified `dotnet build .\CoolWSL.sln -c Debug`, `dotnet build .\CoolWSL.sln -c Release`, and `dotnet test .\CoolWSL.Tests\CoolWSL.Tests.csproj -c Release` on 2026-05-01.
- Fixed the startup crash caused by missing `XamlControlsResources`, and added an automated Debug smoke-launch mode that writes a marker file and exits cleanly after first window activation.
- Refreshed README.md with local prerequisites, build and test commands, and the non-interactive smoke-launch command.

## Phase 3 - Safe WSL execution and parsing foundation implemented

- Added the core WSL command, result, distro, and environment models plus `IWslCommandService` and `IWslDistroService` abstractions for later UI slices.
- Implemented `WslCommandService` with shell-safe argument passing via `ProcessStartInfo.ArgumentList`, stdout and stderr capture, exit code handling, timeout and cancellation handling, and metadata-only command logging.
- Implemented WSL command builders and parsers for `wsl --list --verbose`, `wsl --status`, and `wsl --version` with explicit degraded behavior for unsupported or unrecognized output.
- Added `WslErrorMapper` plain-language failure mapping and `WslDistroService` inventory and environment queries backed by the new execution layer.
- Added focused automated coverage for command building, parser fixtures, timeout handling, cancellation handling, error mapping, service registration, and WSL environment and inventory mapping.
- Verified `dotnet build .\CoolWSL.sln -c Debug` and `dotnet test .\CoolWSL.Tests\CoolWSL.Tests.csproj` on 2026-05-01.

## Phase 4 - Dashboard inventory slice delivered

- Added a read-only dashboard page, state model, refresh coordinator, and view model that load WSL environment status and distro inventory through a shared dashboard status service.
- Added dashboard UI for WSL availability, WSL version, kernel version, default WSL version, and distro inventory rows with explicit empty, unavailable, and degraded-state messaging.
- Kept refresh behavior safe by preserving existing dashboard state during reloads and ignoring superseded refresh results.
- Added focused automated coverage for healthy, unavailable, no-distro, degraded, and refresh-race dashboard states plus DI coverage for the new dashboard status service.
- Verified `dotnet build .\CoolWSL.sln -c Debug`, `dotnet test .\CoolWSL.Tests\CoolWSL.Tests.csproj`, and `dotnet run --project CoolWSL.App/CoolWSL.App.csproj -c Debug` with `COOLWSL_SMOKE_TEST=1` on 2026-05-01.
- Completed a Windows UI Automation spot check that confirmed the running dashboard exposes readable status text and a keyboard-focusable `Refresh` button.

## Phase 5 - Safe lifecycle actions delivered

- Extended `IWslDistroService`, `WslCommandFactory`, and `WslDistroService` with open-default, open-distro, start, terminate, set-default, shutdown, and in-distro execution operations while preserving shell-safe argument handling.
- Added dashboard and per-distro lifecycle controls with capability gating for running, default, and system-managed distros plus plain-language action status feedback.
- Added shared `OperationRequest` and `OperationConfirmationDialog` flows for terminate and shutdown-all confirmations with explicit target and impact text.
- Added focused automated coverage for lifecycle command construction, service execution, dashboard action refresh behavior, and DI registration.
- Verified `dotnet build .\CoolWSL.App\CoolWSL.App.csproj -c Debug`, `dotnet build .\CoolWSL.sln -c Debug`, and `dotnet test .\CoolWSL.Tests\CoolWSL.Tests.csproj` on 2026-05-01.

## Phase 6 - Per-distro overview and command runner delivered (historical, superseded)

- Added the Distros navigation surface with a per-distro header that shows name, state, WSL version, default status, management status, and lifecycle capability messaging.
- Added the per-distro command runner with run, cancel, timeout, stdout, stderr, exit code, and per-distro in-memory session history.
- Fixed the command-runner cancellation status race so a completed cancelled result is not overwritten by the transient cancelling message.
- Added focused automated coverage for successful, timed-out, and cancelled in-distro command execution flows.
- Verified `dotnet build .\CoolWSL.sln -c Debug`, `dotnet test .\CoolWSL.Tests\CoolWSL.Tests.csproj`, and a Windows UI Automation spot check that confirmed the Distros page renders and is reachable from shell navigation on 2026-05-01.

## Phase 7 - MVP diagnostics delivered (historical, page superseded by the distro Diagnostics tab)

- Added `IDiagnosticsService`, `DiagnosticsService`, `DiagnosticsSnapshot`, `DiagnosticResult`, `DiagnosticSeverity`, and `DiagnosticSummaryMapper` to collect global WSL diagnostics plus per-distro DNS and internet probes.
- Added the Diagnostics page and the per-distro diagnostics section on the Distros page with plain-language summaries, raw evidence, retry controls, and conservative handling for unsupported probe tools and degraded WSL metadata.
- Fixed the WinUI XAML compiler blocker without dropping compiled bindings by bringing all `x:Load` usages on the new pages into compliance with the documented `x:Name` requirement.
- Fixed a post-delivery runtime regression where redirected host-side `wsl.exe` query output was decoded with the wrong encoding, which caused the Dashboard, Distros, and Diagnostics pages to show degraded or empty metadata despite healthy local WSL state.
- Added focused automated coverage for diagnostics selection, default-distro fallback, warning/error mapping, and service registration.
- Verified `dotnet build .\CoolWSL.App\CoolWSL.App.csproj -c Debug`, `dotnet build .\CoolWSL.sln -c Debug`, `dotnet test .\CoolWSL.Tests\CoolWSL.Tests.csproj`, `dotnet run --project .\CoolWSL.App\CoolWSL.App.csproj -c Debug` with `COOLWSL_SMOKE_TEST=1`, and a Windows UI Automation spot check that confirmed the Diagnostics page renders and is reachable from shell navigation on 2026-05-01.

## UX Phase A - Foundation styles, Mica backdrop, and slim title bar delivered

- Added an app-wide resource dictionary in `App.xaml` with spacing tokens (`SpacingXS` through `SpacingXXL`), a `CardBorderStyle` for opaque rounded card surfaces using `CardBackgroundFillColorDefaultBrush` and `CardStrokeColorDefaultBrush`, and `SecondaryTextStyle` / `TertiaryTextStyle` derived from `TextFillColorSecondaryBrush` / `TextFillColorTertiaryBrush` so de-emphasised typography no longer relies on `Opacity` (which disables ClearType subpixel rendering).
- Kept `XamlControlsResources` in `MergedDictionaries` so the documented `NavigationView` startup-crash protection from `GEMINI.md` is preserved.
- Replaced the 48 px custom-bordered title bar with a slim 32 px drag region containing a Segoe Fluent Icons accent glyph and a `CaptionTextBlockStyle` "CoolWSL" label; dropped the activation-state opacity dimming code that no longer applied.
- Replaced the hard-coded RGBA title-bar button hover and pressed colours with `SubtleFillColorSecondaryBrush` and `SubtleFillColorTertiaryBrush` resolved from the application resources, so the chrome respects light, dark, and high-contrast themes.
- Added `MicaBackdrop` (`MicaKind.Base`) to `MainWindow` behind a `MicaController.IsSupported()` guard.
- Verified `dotnet build .\CoolWSL.App\CoolWSL.App.csproj -c Debug`, `dotnet test .\CoolWSL.Tests\CoolWSL.Tests.csproj`, and `dotnet run --project .\CoolWSL.App\CoolWSL.App.csproj -c Debug` with `COOLWSL_SMOKE_TEST=1` on 2026-05-02 (UX Phase A).

## UX Phase B - Shell rebuild with distros in the rail and a persistent status bar delivered

- Rebuilt `ShellPage` with a Windows-Settings-style `NavigationView`: fixed `Dashboard` and `Diagnostics` items with Segoe Fluent Icons, a `NavigationViewItemHeader` for the dynamic `Distros` group, and a `FooterMenuItems` `Settings` entry.
- Added per-distro `NavigationViewItem`s populated on shell load from `IDashboardStatusService.GetSnapshotAsync()`. Each item is tagged with its `WslDistro` instance so the selection handler can navigate to `DistroPage` with the distro name as the navigation parameter, which `DistroPage.OnNavigatedTo` already feeds into `DistroViewModel.EnsureLoadedAsync(preferredDistroName)`.
- Removed `Logs` from the rail since it still resolves to `PlaceholderPage`; it will be reintroduced once `IAppLogger` is implemented in a later UX phase.
- Stripped `ScrollViewer.VerticalScrollMode="Disabled"` and `ScrollViewer.HorizontalScrollMode="Disabled"` from the content `Frame` so wheel events can flow through the shell once individual pages stop nesting `ListView`s in their page-level `ScrollViewer`s.
- Added a persistent bottom-of-window `StatusBar` UserControl backed by `StatusBarViewModel` (singleton) that derives `WslStatusText`, `DistroSummary`, `DefaultDistroText`, `LastRefreshedText`, and an availability-coloured indicator brush (`SystemFillColorSuccessBrush` / `SystemFillColorCautionBrush` / `SystemFillColorCriticalBrush`) from a `DashboardStatusSnapshot`.
- Updated `MainWindow` to host the status bar in a third `Auto`-height row and updated `AppServiceCollection` to register `StatusBarViewModel` and the `StatusBar` UserControl. Left `ShellViewModel` and the existing `ShellViewModelTests` untouched so the smoke test keeps asserting historical IA without blocking the new XAML.
- Verified `dotnet build .\CoolWSL.App\CoolWSL.App.csproj -c Debug`, `dotnet test .\CoolWSL.Tests\CoolWSL.Tests.csproj`, and `dotnet run --project .\CoolWSL.App\CoolWSL.App.csproj -c Debug` with `COOLWSL_SMOKE_TEST=1` on 2026-05-02 (UX Phase B).

## UX Phase C - Dashboard rebuild delivered

- Replaced the naked `Border` "cards" on `DashboardPage` with `CardBorderStyle` (opaque `CardBackgroundFillColorDefaultBrush`, 1 px stroke, 8 px corner radius) so ClearType subpixel text rendering is restored on the dashboard surfaces.
- Replaced every `Opacity="0.72"` text on the dashboard with `SecondaryTextStyle` and `TertiaryTextStyle` so de-emphasised typography no longer forces compositor rasterisation and respects high-contrast theme brushes.
- Replaced the distro inventory `ListView` with an `ItemsRepeater` (`StackLayout`, 8 px spacing) so mouse-wheel events bubble to the page-level `ScrollViewer` instead of being swallowed by a nested list scroll viewer.
- Collapsed the per-row Open / Start / Terminate / Set Default button stack into a single full-width clickable distro tile styled by a new shared `TileButtonStyle`. Clicking the tile updates the rail `NavigationView.SelectedItem` (so the rail highlights the chosen distro and `ShellPage` performs the navigation) with a `Frame.Navigate(typeof(DistroPage), name)` fallback when the rail cannot be located.
- Re-laid out the dashboard top-to-bottom: page header with refresh button and progress ring, last-refresh caption, hero status card (availability label, summary, optional warning, optional suggested next step, a divider, and the WSL / kernel / default-WSL-version detail grid), action status text, primary `AccentButtonStyle` "Open default terminal" plus regular "Shutdown all WSL" buttons (each with a Segoe Fluent glyph), distro section header and summary, optional empty-state card, and the new tile repeater.
- Each distro tile renders the distro name in `BodyStrongTextBlockStyle`, optional Default and management badges next to it, the existing capability message in `SecondaryTextStyle`, a rounded state pill backed by `ControlFillColorSecondaryBrush` + `CardStrokeColorDefaultBrush`, and the WSL version on the right. The tile button surfaces `OpenAutomationName` for screen readers.
- Removed `IsTabStop="True"` and `AllowFocusOnInteraction="True"` from the page-level `ScrollViewer` so the scroll surface is no longer a Tab stop and no longer steals focus on click. Set `HorizontalScrollMode="Disabled"` and `HorizontalScrollBarVisibility="Disabled"` since the page is vertical-only.
- Verified `dotnet build .\CoolWSL.App\CoolWSL.App.csproj -c Debug`, `dotnet test .\CoolWSL.Tests\CoolWSL.Tests.csproj`, and `dotnet run --project .\CoolWSL.App\CoolWSL.App.csproj -c Debug` with `COOLWSL_SMOKE_TEST=1` on 2026-05-02 (UX Phase C).

## UX Phase D - Distro detail rebuild delivered

- Rebuilt `DistroPage` as a `Grid` with a fixed header row and a star-sized content row that hosts a `Pivot`. The header always shows the page title, and an `x:Load`-gated sub-header reveals the selected distro name in `SubtitleTextBlockStyle`, a rounded state pill, and the WSL version, default, and management labels in `SecondaryTextStyle`.
- Removed the in-page distro `ComboBox`. Distro selection now happens through the rail (Phase B) and the Dashboard tile (Phase C); landing on the page without a parameter still falls back to the default-or-first distro through the existing `DistroViewModel.EnsureLoadedAsync` resolution.
- Moved every lifecycle action into the Overview pivot as a settings-card row using `CardBorderStyle`. Each row pairs a Segoe Fluent glyph, a `BodyStrongTextBlockStyle` heading, a `SecondaryTextStyle` description, and a state-aware action button (`AccentButtonStyle` Open, regular Start, regular Terminate with capability gating, regular Set default). The capability message from `DistroCapabilityHelper` renders below the rows so reduced-feature distros surface their reasoning in plain language.
- Rebuilt the command runner inside the Terminal pivot as three vertically-stacked `CardBorderStyle` panels: an input panel (command `TextBox`, timeout `NumberBox`, accent Run button with `Ctrl+Enter`, regular Cancel button with `Escape`, status text, and exit code), a Standard output panel (Consolas `TextBox` plus copy and clear toolbar buttons backed by a new `CommandRunnerViewModel.ClearOutput()` method and `Windows.ApplicationModel.DataTransfer.Clipboard`), and a Standard error panel coloured with `SystemFillColorCriticalBrush` for both the heading icon and the body text.
- Moved session history into a collapsible `Expander` whose content is an `ItemsRepeater` so the list virtualises through `StackLayout` instead of materialising every entry. Each entry tile shows the command in Consolas, the status label and exit code label in `SecondaryTextStyle`, a Reuse button, and the `StartedAt` timestamp in `TertiaryTextStyle`. Reuse now calls `StartBringIntoView()` on the input box before focusing it so the user is dropped at the top of the Terminal pivot ready to press Run.
- Added a Configuration pivot with a placeholder card pointing at implementation Phase 9 so the slot exists in the IA without bringing in the editor itself.
- Moved per-distro diagnostics into the Diagnostics pivot. The pivot keeps the existing `DistroPageDiagnosticsViewModel` wiring; the rendering is now an `ItemsRepeater` of `CardBorderStyle` cards with a rounded severity pill, a Consolas command-text label, and the optional details, suggested next step, command text, and raw output blocks gated by their existing `Has*` properties.
- Replaced every page-level `ListView` with `ItemsRepeater` so wheel events bubble through the surrounding `ScrollViewer` instead of being captured by an inner list scroll viewer. Removed `IsTabStop`/`AllowFocusOnInteraction` from each pivot's `ScrollViewer` and set them to vertical-only.
- Added `CommandRunnerViewModel.ClearOutput()` so the Terminal pivot's clear toolbar button can reset stdout, stderr, and the exit code without touching private setters.
- Verified `dotnet build .\CoolWSL.App\CoolWSL.App.csproj -c Debug`, `dotnet test .\CoolWSL.Tests\CoolWSL.Tests.csproj`, and `dotnet run --project .\CoolWSL.App\CoolWSL.App.csproj -c Debug` with `COOLWSL_SMOKE_TEST=1` on 2026-05-02 (UX Phase D).

## Text rendering fix - Mica removal and Opacity sweep delivered

- Removed `MicaBackdrop` (added in UX Phase A) from `MainWindow`. Mica forces the window root onto a transparent backdrop, which pushes WinUI text rendering into the alpha-composited path and disables ClearType subpixel anti-aliasing - the proximate cause of the page-specific softness reported during UX Phase D.
- Set the `MainWindow` root `Grid` and the slim title bar row to `ApplicationPageBackgroundThemeBrush` so every text surface in the app now sits on an opaque solid theme colour rather than a translucent backdrop. ClearType is restored on light, dark, and high-contrast themes.
- Removed the now-unused `Microsoft.UI.Composition.SystemBackdrops` import and `ConfigureSystemBackdrop()` method from `MainWindow.xaml.cs`.
- Swept the remaining `Opacity="0.72"` attributes (one in `OperationConfirmationDialog`, three on `DiagnosticsPage`) and replaced them with `TextFillColorSecondaryBrush` / `SecondaryTextStyle`. `Opacity` on a `UIElement` forces the subtree into a compositor surface and was contributing to the same alpha-path text rendering. The repository now has zero `Opacity=` attributes in `CoolWSL.App`.
- Verified `dotnet build .\CoolWSL.App\CoolWSL.App.csproj -c Debug`, `dotnet test .\CoolWSL.Tests\CoolWSL.Tests.csproj`, and `dotnet run --project .\CoolWSL.App\CoolWSL.App.csproj -c Debug` with `COOLWSL_SMOKE_TEST=1` on 2026-05-02.

## UX Phase E - Diagnostics consolidation delivered

- Reframed the original "rebuild Diagnostics page" plan as a removal: the per-distro Diagnostics pivot already calls `IDiagnosticsService.GetSnapshotAsync(distroName)`, which returns the full result set including the global checks (`wsl --status`, `wsl --version`, inventory, default distro, host note). Keeping a separate sidebar destination would have duplicated the same data on a second surface, which the user explicitly did not want.
- Removed the `Diagnostics` `NavigationViewItem` from `ShellPage.xaml` and the `"Diagnostics"` switch arm from `ShellPage.OnSelectionChanged`. Dashboard and Settings remain the only fixed global destinations beside the dynamic Distros group.
- Deleted `Views/DiagnosticsPage.xaml`, `Views/DiagnosticsPage.xaml.cs`, and `ViewModels/DiagnosticsViewModel.cs`. Removed the `DiagnosticsViewModel` and `DiagnosticsPage` registrations from `AppServiceCollection`.
- Deleted `Tests/App/Diagnostics/DiagnosticsViewModelTests.cs` (and its now-empty folder) and removed the `DiagnosticsViewModel` assertion from `ServiceRegistrationTests`. Left `AppSection.Diagnostics`, `ShellViewModel`, and `ShellViewModelTests` untouched per the UX Phase B note that those preserve historical IA without blocking the rebuild.
- Left `IDiagnosticsService`, `DiagnosticsService`, all diagnostic models, and `DistroPageDiagnosticsViewModel` untouched. The per-distro Diagnostics pivot continues to render every result the old page used to show, including the global ones, with the selected distro as context.
- Updated `REQUIREMENTS.md` (User Experience Model, Global Destinations, MVP Shell Navigation, MVP Diagnostics, Diagnostics UX, MVP Acceptance Criteria), `ARCHITECTURE.md` (ADR 0002 Decision and Delivery Implications), and `DESIGN.md` (Overview, Honest diagnostics principle, Shell Navigation, Health Summary, Diagnostics Pivot subsection) to describe Diagnostics as living only inside the per-distro pivot. Removed the standalone `## Diagnostics` section from `DESIGN.md` and folded its severity-grouped triage layout into the per-distro Diagnostics Pivot description.
- Verified `dotnet build .\CoolWSL.sln -c Debug`, `dotnet test .\CoolWSL.Tests\CoolWSL.Tests.csproj` (49 passed), and `dotnet run --project .\CoolWSL.App\CoolWSL.App.csproj -c Debug` with `COOLWSL_SMOKE_TEST=1` (exit 0) on 2026-05-02 (UX Phase E).

## UX Phase F - Settings and Logs pages delivered

- Replaced the `Settings` `PlaceholderPage` route with a real `SettingsPage` registered in DI and reached from the shell footer. The page uses Windows-Settings-style `Expander` groups for WSL, Appearance, Behaviour, Diagnostics, Logs, and About, with card surfaces, Fluent icons, refresh support, repository/issue links, and safe global WSL actions.
- Added `SettingsViewModel` so the Settings page loads live WSL status, default distro, installed/running distro counts, last-refresh text, and action status through the existing `IDashboardStatusService` and `IWslDistroService` boundaries.
- Reintroduced `Logs` in the shell footer and added a real `LogsPage` with refresh, level filtering, text search, empty state, and an `ItemsRepeater` log list. The page is backed by `LogsViewModel` and no longer uses `PlaceholderPage`.
- Replaced the default `NullAppLogger` registration with `FileAppLogger`, a metadata-only `IAppLogger` / `IAppLogReader` implementation that writes JSON-line daily log files under `%LocalAppData%\CoolWSL\Logs`, keeps command output out of the log, prunes files older than the 30-day retention window, and returns newest entries first for the Logs page.
- Added `AppLogEntry`, `IAppLogReader`, and `LogEntryRow`, updated service-registration coverage for `IAppLogReader`, `LogsViewModel`, and `SettingsViewModel`, and added focused `FileAppLoggerTests` for metadata storage and newest-first ordering.
- Replaced the remaining `PlaceholderPage` `<ScrollView>` with the app-standard vertical `<ScrollViewer>` so any future placeholder route keeps the same mouse-wheel and focus behavior as the rebuilt pages.
- Updated `REQUIREMENTS.md`, `ARCHITECTURE.md`, and `DESIGN.md` so the documented shell and requirements now describe Dashboard, Logs, Settings, and dynamic distro entries as the current fixed navigation model.
- Verified `dotnet build .\CoolWSL.App\CoolWSL.App.csproj -c Debug --no-restore -m:1 /p:UseSharedCompilation=false`, `dotnet test .\CoolWSL.Tests\CoolWSL.Tests.csproj --no-restore -m:1 /p:UseSharedCompilation=false` (51 passed), and `dotnet run --project .\CoolWSL.App\CoolWSL.App.csproj -c Debug --no-restore --no-build` with `COOLWSL_SMOKE_TEST=1` on 2026-05-02 (UX Phase F).

## Phase 8 - Raw global WSL configuration editor delivered (historical, superseded)

- Added `IWslGlobalConfigService` and `WslGlobalConfigService` for `%UserProfile%\.wslconfig` read, conservative validation, backup-before-overwrite save, and missing-file handling.
- Added raw `.wslconfig` editing to the Settings WSL section with file path, existence state, create-file draft, save, revert, validation output, backup path output, and restart-required messaging that does not automatically shut down WSL.
- Kept raw text as the source of truth so comments, unknown sections, unknown keys, ordering, and whitespace are preserved on save unless the user changes them.
- Added metadata logging for successful global config saves without logging file contents.
- Added automated coverage for valid config parsing, malformed syntax, unknown-key preservation warnings, missing-file reads, raw serialization without normalization, backup creation, malformed save blocking, Settings revert behavior, and save disabling for malformed editor content.
- Verified current WSL configuration behavior against Microsoft Learn's WSL advanced settings documentation on 2026-05-02: `.wslconfig` lives under the user profile, applies globally to WSL 2, and changes require WSL restart/shutdown semantics.
- Verified `dotnet build .\CoolWSL.App\CoolWSL.App.csproj -c Debug --no-restore -m:1 /p:UseSharedCompilation=false`, `dotnet test .\CoolWSL.Tests\CoolWSL.Tests.csproj --no-restore -m:1 /p:UseSharedCompilation=false -v:q` (60 passed), and `dotnet run --project .\CoolWSL.App\CoolWSL.App.csproj -c Debug --no-restore --no-build` with `COOLWSL_SMOKE_TEST=1` on 2026-05-02.

## Phase E1.6 - Runtime validation probes and global summary card

- Implemented `ProbeAsync` in `WslDistroConfigService` running explicit verification commands via `wsl --exec`.
- Updated `DistroSettingsViewModel` to orchestrate validation probe execution and apply results to `DistroSettingsRowViewModel`.
- Added the Global WSL settings summary card at the top of the Settings pivot with read-only indicators and a fallback handoff to the official WSL Settings app.

## Phase E1.7 - Polish and smoke verification

- Verified all `dotnet build` and `dotnet test` output passes clean on 2026-05-02.
- Verified `dotnet run --project .\CoolWSL.App\CoolWSL.App.csproj -c Debug` with `COOLWSL_SMOKE_TEST=1` finishes successfully on 2026-05-02.

## UX fix pass - layout stability, clearer distro labels, and settings simplification delivered

- Stabilized the main page content hosts by centering the Dashboard, Settings, Logs, and Distro-page pivot content inside named width-bound containers, which removes the prior drift between unconstrained and max-width layouts.
- Replaced raw per-distro WSL version integers with explicit `WSL 1` / `WSL 2` labels so the dashboard tiles and distro header no longer show stray standalone numbers.
- Hardened dashboard distro-tile navigation by tagging each tile with the distro name and using that explicit target for both rail selection and direct `DistroPage` fallback navigation.
- Reworked per-distro configuration verification so probe results render in plain language, show evidence when available, and clear automatically on reload or edit instead of leaving stale `NotEffective` text behind.
- Simplified the global WSL settings surface so the Settings page now shows `.wslconfig` read-only when present, states clearly when the file is missing, and routes editing through the official WSL Settings app instead of exposing create, revert, and save controls in CoolWSL.
- Removed the redundant Diagnostics and Logs cards from Settings so those workflows remain in their dedicated destinations rather than being duplicated on the global settings surface.
- Verified the updated global-settings guidance against Microsoft Learn on 2026-05-03, which recommends using the WSL Settings app for `.wslconfig` changes and confirms that `.wslconfig` applies to WSL 2 only and takes effect after WSL restarts.
- Verified `dotnet test .\CoolWSL.Tests\CoolWSL.Tests.csproj -c Debug --filter "FullyQualifiedName~DashboardStateTests|FullyQualifiedName~DistroSelectionItemTests"`, `dotnet test .\CoolWSL.Tests\CoolWSL.Tests.csproj -c Debug --filter "FullyQualifiedName~SettingsViewModelTests|FullyQualifiedName~DistroSettingsViewModelTests|FullyQualifiedName~DistroSettingsRowViewModelTests"`, and `dotnet run --project .\CoolWSL.App\CoolWSL.App.csproj -c Debug --no-build` with `COOLWSL_SMOKE_TEST=1` on 2026-05-03.

## UX fix pass - wider settings-style layouts, theme selection, and title-bar polish delivered

- Standardized the effective content width envelope for Settings and the Distro page so the header, Overview cards, Settings cards, and Diagnostics cards all use the same wider centered host instead of narrower mixed widths.
- Rebuilt the Distro header inside the same width-bound host as the page content so the `Distros` heading and refresh affordance align left like the Dashboard header rather than appearing visually centered.
- Standardized settings control widths with a shared `SettingsValueControlWidth` resource and right-aligned the per-distro structured-editor controls, global Settings theme picker, timeout field, and toggles to match the Windows Terminal settings layout style more closely.
- Added persisted System, Light, and Dark theme selection backed by a new local `ThemePreferenceService`, wired the active selection into the Settings Appearance card, and applied the chosen theme to the main window root on startup and on change.
- Updated the custom title-bar button foreground and hover colours to track the active light or dark theme so minimize, maximize, and close remain legible when the window is active instead of falling back to black on dark surfaces.
- Switched the WSL Settings handoff to launch the installed app through its registered `shell:AppsFolder` identity after confirming the local Start-menu registration exposed `WSL Settings` under `shell:AppsFolder\{6D809377-6AF0-444B-8957-A3773F02200E}\WSL\wslsettings\wslsettings.exe`.
- Followed up the Distro page layout pass by removing a null-sensitive compiled binding to `SelectedDistro.Name` in the Settings pivot header; the page now binds to the safe `HeaderName` property so distro content can render while selection is still being established.
- Verified `dotnet test .\CoolWSL.Tests\CoolWSL.Tests.csproj -c Debug --filter "FullyQualifiedName~SettingsViewModelTests|FullyQualifiedName~ServiceRegistrationTests"`, `dotnet run --project .\CoolWSL.App\CoolWSL.App.csproj -c Debug --no-build` with `COOLWSL_SMOKE_TEST=1`, and the registered WSL Settings shell launch command on 2026-05-03.

## Code review remediation - CODE_REVIEW findings resolved

- Reordered `WslCommandService` redirected output reads ahead of stdin writes so large stdin payloads cannot deadlock behind unread stdout/stderr, and added focused stdin regression coverage.
- Updated `DistroSettingsViewModel` to cancel superseded loads via the existing refresh-coordination pattern, reject stale completions, reuse one shared global-summary and capability-loading path across load and save, and replace the nested WSL Settings launcher fallback with an ordered loop.
- Preserved raw quoted INI values in the document model, added an explicit unquoted semantic value for validation and structured-editor consumers, and tightened serialization to reuse `RawLine` only when an entry is unchanged.
- Reduced localized distro-state degradation by combining `wsl.exe --list --verbose` with `wsl.exe --list --running --quiet` so running and stopped states can still be inferred when verbose state labels are localized.
- Verified `dotnet test .\CoolWSL.Tests\CoolWSL.Tests.csproj -c Debug` (77 passed) and `dotnet run --project .\CoolWSL.App\CoolWSL.App.csproj -c Debug --no-build` with `COOLWSL_SMOKE_TEST=1` on 2026-05-02.

## UX hotfix - distro detail rendering and dashboard card navigation delivered

- Replaced the async selection gates on `DistroPage` that used `x:Load` with live `Visibility` bindings so the page now reacts when `DistroViewModel.EnsureLoadedAsync(preferredDistroName)` selects a distro after navigation instead of leaving the empty-state card visible.
- Kept the per-distro header labels, warning/action status blocks, empty-state card, overview/settings/diagnostics pivot, and settings validation/restart panels in the visual tree so they can switch immediately when the selected distro changes.
- Hardened `DashboardPage.OnDistroTileClick` so clicking a distro card still opens the detail page when the matching shell rail item is already selected, instead of silently no-oping on a same-item `SelectedItem` assignment.
- Fixed the rail-selection crash by changing `WslConfigKeyCard` so its settings value column uses a `GridLength` resource (`SettingsValueColumnWidth`) instead of reusing the `Double`-typed `SettingsValueControlWidth` resource on `ColumnDefinition.Width`, which was throwing a runtime `XamlParseException` when `DistroPage` was constructed.
- Added `DistroPageXamlTests` to block the invalid `ColumnDefinition.Width="{StaticResource SettingsValueControlWidth}"` pattern from returning.
- Verified `dotnet test .\CoolWSL.Tests\CoolWSL.Tests.csproj -c Debug --filter "FullyQualifiedName~DistroPageXamlTests|FullyQualifiedName~DistroViewModelTests"`, `dotnet build .\CoolWSL.App\CoolWSL.App.csproj -c Debug --no-restore`, and a live runtime rail-click check that kept the process alive and rendered the distro page on 2026-05-03.

## UX hotfix - card width unification, settings button reorder, defaults flow, terminal cursor, and logs Clear delivered

- Unified card horizontal size across the app by switching `DashboardPage`, `LogsPage`, and `SettingsPage` `StackPanel` padding from `32` to `12,32,12,32`, switching the `DistroPage` header `StackPanel` padding from `32,32,32,8` to `12,32,12,8`, zeroing the side margins on `DistroPivot` (`0,8,0,0`), and bringing the empty-state `Border` margin in line (`12,12,12,32`) so cards in Dashboard, Logs, Settings, distro Overview, distro Settings, and distro Diagnostics now share the wider distro Settings card width.
- Left-aligned the Distros tab title (`kali-linux`, running state, WSL2 badge, default and last-refreshed labels) with the cards by moving the header onto the same `12` horizontal padding the pivot content uses.
- Fixed the structured-settings switch alignment in `WslConfigKeyCard` by collapsing the `OnContent`/`OffContent` strings, dropping `MinWidth` to `0`, and stretching the host `StackPanel` so the toggle knob now sits flush with the right edge of the column instead of appearing centred inside the right-aligned area.
- Reordered the per-distro Settings pivot button affordances: removed the bottom Revert/Save row, added two `[Defaults | Revert | Save]` rows (one before the Verify/Reload card, one before the Raw editor card), and converted the bottom card into a backup-path-only surface that hides itself when no backup exists.
- Added a Defaults flow that deletes `/etc/wsl.conf` for the selected distro after backing it up under `%LocalAppData%\CoolWSL\Backups\WslDistroConfig`. Implemented end-to-end via a new `IWslDistroFileService.DeleteAsync`, `IWslDistroConfigService.RestoreDefaultsAsync` (record `WslDistroConfigDeleteResult`), and `DistroSettingsViewModel.RestoreDefaultsAsync`, with strong confirmation through `OperationConfirmationDialog`. Revert now also confirms via the same dialog before discarding edits.
- Stopped the hamburger pane-toggle from grabbing initial focus by setting `IsSelected="True"` on the Dashboard `NavigationViewItem` in `ShellPage.xaml` and focusing the selected item programmatically in `OnLoaded`.
- Renamed the WSL Settings hand-off button text and `AutomationProperties.Name` from "Open official WSL Settings" to "WSL Settings" on both the per-distro Settings card and the global Settings card.
- Renamed the dashboard and global-settings primary action from "Open default terminal" to "Open default WSL terminal" (text and `AutomationProperties.Name`).
- Added a Clear button left of Refresh on the Logs page and made the page show only entries since the current CoolWSL launch by tracking a `sessionStart` watermark in `FileAppLogger`, exposing `IAppLogReader.ClearDisplayedEntries()`, and filtering `GetEntries` by that watermark. Clear simply advances the watermark to "now"; on-disk retention is unchanged.
- Fixed the per-distro Open terminal cursor-shape mismatch by routing `WslDistroService.OpenDistroAsync` through `wt.exe -p "<distroName>"` first so the user's Windows Terminal profile (and its cursor settings) is engaged, falling back to `wsl.exe --distribution <name>` only if Windows Terminal is unavailable. Added `WslCommandFactory.CreateOpenDistroInWindowsTerminalCommand`.
- Expanded the `/etc/wsl.conf` setting descriptions in `WslDistroConfigSchema.Current` from one sentence to one to three plain-language sentences each (boot.systemd, boot.command, boot.protectBinfmt, automount.enabled/mountFsTab/root/options, network.generateHosts/generateResolvConf/hostname, interop.enabled/appendWindowsPath, user.default, gpu.enabled, time.useWindowsTimezone) so the structured-editor cards explain when and why to flip each setting. Description `TextBlock` already wraps via `WrapWholeWords` so no XAML change was needed.
- Verified `dotnet build .\CoolWSL.App\CoolWSL.App.csproj -c Debug` (after a clean of `bin/Debug` and `obj/Debug` across `CoolWSL.App`, `CoolWSL.Core`, `CoolWSL.Wsl`, `CoolWSL.Configuration`, and `CoolWSL.Diagnostics` because the solution-level build had left stale dependency DLLs in the App's `win-x64` output directory) and `dotnet test .\CoolWSL.sln -c Debug` (83 passed) on 2026-05-03.

## UX hotfix follow-up - viewport-bound card widths and terminal profile launch delivered

- Corrected the follow-up by removing the nested parent card around Distro Settings structured rows, so `WslConfigKeyCard` rows are top-level cards instead of narrower cards inside a card. Added a XAML regression test for this.
- Corrected selected-distro Windows Terminal launch to use a dedicated `UseShellExecute=false` start path for `wt.exe`, so `ProcessStartInfo.ArgumentList` is definitely passed to Windows Terminal before falling back to `wsl.exe`.
- Verified `dotnet build .\CoolWSL.App\CoolWSL.App.csproj -c Debug --no-restore -m:1 /p:UseSharedCompilation=false`, `dotnet test .\CoolWSL.Tests\CoolWSL.Tests.csproj --no-restore -m:1 /p:UseSharedCompilation=false -v:q` (85 passed), and the non-interactive CoolWSL smoke launch marker on 2026-05-03.

- Removed the leading icon offset from the Distro header so `Distros`, the selected distro name, running state, WSL version, default label, and last-refreshed text all start on the same left edge as the cards.

## UX hotfix - in-app logo placements refined

- Restored the shell rail in `ShellPage` to its original state by removing the experimental leading logo block and returning the initial fallback selection path to the first menu item.

## UX hotfix - About version metadata normalized

- Set a repo-wide default version of `0.1.0` in `Directory.Build.props` so SDK-style projects stop falling back to the implicit `1.0.0` default.
- Disabled `IncludeSourceRevisionInInformationalVersion` so the .NET SDK no longer appends the Git commit hash to `AssemblyInformationalVersion` for repository builds.
- Added a `COOLWSL_VERSION` MSBuild/environment override so CI or release builds can stamp a newer app version without editing project files.
- Hardened the Settings About version display so any future SemVer build metadata suffix after `+` is trimmed from the user-facing label.
- Verified `dotnet build .\CoolWSL.App\CoolWSL.App.csproj -c Debug --no-restore` and confirmed the generated `CoolWSL.App.AssemblyInfo.cs` now emits `AssemblyInformationalVersion("0.1.0")` on 2026-05-03.
- Kept the CoolWSL logo in the Dashboard header and Settings About section, but restyled the Dashboard logo to render as a larger plain transparent image instead of a bordered tile so it reads as artwork rather than an app icon.
- Left the Settings About logo block in place as the larger product identity surface.
- Verified `dotnet build .\CoolWSL.App\CoolWSL.App.csproj -c Debug --no-restore -m:1 /p:UseSharedCompilation=false` and a `COOLWSL_SMOKE_TEST=1` startup run that wrote the smoke marker and logged no fresh `Application Error` events for `CoolWSL.App.exe` on 2026-05-03.
