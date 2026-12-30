# CoolWSL TODO

## Current Phase

The checks left from the December 2026 project review are done and recorded in `DONE.md`. What remains needs the maintainer or another machine.

- [ ] Submit the winget manifest for 1.0.8 (artifact `winget-manifests-v1.0.8` of the release run, kept for 30 days) once the pull request for 1.0.7 is merged
- [ ] Follow the winget-pkgs pull request for 1.0.7 until it is merged, then run `winget upgrade --id tomcoolpxl.CoolWSL` from a non-elevated terminal on a PC with 1.0.5; the sandbox test ran elevated, so the administrator prompt was not part of it
- [ ] Send the SignPath Foundation application with the answers in `docs/code-signing.md`; it needs the maintainer's name, a CAPTCHA and agreement to their terms
- [ ] Start CoolWSL once on a Windows in another language without WSL and check that it says WSL is not installed; the translated messages of an installed WSL are tested
