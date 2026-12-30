# CoolWSL TODO

## Current Phase

Open checks left from the December 2026 project review. The code for these is done and recorded in `DONE.md`; what remains needs a person or a real CI run.

- [ ] Walk through the wsl.conf editor in the running app on a test distro: failed read (`chmod 600 /etc/wsl.conf` no longer applies since reads run as root, so use a stopped or broken distro), distro switch with unsaved edits, Save and terminate after a failed and a successful save, Reload and Defaults on a file with `systemd=true`, defaults shown for absent keys
- [ ] Look over the UI after the Windows App SDK 2.7.2 update: title bar, navigation pane, dialogs, theme switching
- [ ] Check that the navigation pane and status bar update after start, terminate, set default, shutdown all, and after a distro is added or removed outside the app
- [ ] First push to `main`: confirm the CI workflow completes
- [ ] Next release tag: confirm the packaged-app smoke step passes and the release carries exactly the setup EXE, MSI, ZIP and checksums
- [ ] Next release: submit the setup-EXE winget manifest with the PR description from `docs/winget-community.md`
- [ ] Apply to SignPath Foundation as described in `docs/code-signing.md`; ask whether the bundled Windows App SDK runtime is acceptable
- [ ] Update WiX from 7.0.0 by hand; Dependabot does not see the `.wixproj` files
