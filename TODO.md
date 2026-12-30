# CoolWSL TODO

## Current Phase

Open checks left from the December 2026 project review. The code for these is done and recorded in `DONE.md`; what remains needs a person or a real CI run.

- [ ] Walk through the wsl.conf editor in the running app on a test distro: failed read (`chmod 600 /etc/wsl.conf` no longer applies since reads run as root, so use a stopped or broken distro), distro switch with unsaved edits, Save and terminate after a failed and a successful save, Reload and Defaults on a file with `systemd=true`, defaults shown for absent keys
- [ ] Try the code-review fixes that need a person or another machine: install message on a Windows 11 without WSL, error messages on a Windows in another language, setting names with Narrator, the overwrite question after changing `/etc/wsl.conf` outside the app, and Open terminal for a distro whose Terminal profile was renamed
- [ ] Look over the UI after the Windows App SDK 2.7.2 update: title bar, navigation pane, dialogs, theme switching
- [ ] Check that the navigation pane and status bar update after start, terminate, set default, shutdown all, and after a distro is added or removed outside the app
- [ ] Upgrade test with administrator rights: with the published 1.0.5 installed, run the 1.0.6 setup EXE with `/log`, check the MSI log shows REINSTALLMODE changing to `amus` and no "Disallowing installation of component", check `Microsoft.WinUI.dll` and `Microsoft.InteractiveExperiences.Projection.dll` exist in `C:\Program Files\CoolWSL`, and start the app; repeat with the bare MSI
- [ ] winget upgrade test on a machine with 1.0.5 installed from the MSI: `winget upgrade --manifest` with the generated 1.0.6 manifest from a non-elevated terminal, as described in `docs/winget-community.md`
- [ ] v1.0.6 is published: submit the setup-EXE winget manifest (artifact `winget-manifests-v1.0.6` of the release run) with the PR description from `docs/winget-community.md`
- [ ] Apply to SignPath Foundation as described in `docs/code-signing.md`; ask whether the bundled Windows App SDK runtime is acceptable
- [ ] Update WiX from 7.0.0 by hand; Dependabot does not see the `.wixproj` files
