# CoolWSL TODO

## Current Phase

The checks left from the December 2026 project review are done and recorded in `DONE.md`. What remains needs the maintainer or another machine.

- [ ] Follow https://github.com/microsoft/winget-pkgs/pull/522918, which replaces the update bot's 1.0.8 manifest, until it is merged, then run `winget upgrade --id tomcoolpxl.CoolWSL` from a non-elevated terminal on a PC with 1.0.5; the sandbox test ran elevated, so the administrator prompt was not part of it
- [ ] Leave `DisplayVersion` out of the manifest that `build/Export-WingetManifest.ps1` generates, as the winget moderator advised; for 1.0.8 the line was removed by hand
- [ ] Send the SignPath Foundation application with the answers in `docs/code-signing.md`; it needs the maintainer's name, a CAPTCHA and agreement to their terms
- [ ] Start CoolWSL once on a Windows in another language without WSL and check that it says WSL is not installed; the translated messages of an installed WSL are tested
