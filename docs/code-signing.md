# Code Signing with SignPath Foundation

CoolWSL releases are not code-signed yet, so Windows SmartScreen warns when users run the setup EXE or the MSI. The chosen route is SignPath Foundation, which gives free code signing certificates to open-source projects. The certificate is issued to SignPath Foundation, which acts as the publisher, and its private key stays in SignPath's hardware security module. SignPath does not ask for personal identification; it checks that each signed binary was built from this repository.

This file records what the maintainer has to do to apply, what the repository already meets, what is still missing, and how the release workflow changes after acceptance. It is based on SignPath's pages as read on 2026-12-30. Read the terms again before applying, because they can change.

## How to apply

The application is a web form at https://signpath.org/apply. The form is loaded by a script and could not be read without a browser, so its exact fields are not listed here. Fill it in by hand in a browser. Expect to give the repository URL, the project's home and download pages, and a short description of the project.

After acceptance, SignPath creates an organization for the project on SignPath.io. The maintainer then links the GitHub repository, installs the SignPath GitHub App, sets up the project, artifact configuration and signing policy, and creates an API token for CI.

## Conditions and the state of this repository

The project must not contain malware or potentially unwanted programs. CoolWSL meets this.

Every component must use an OSI-approved license, with no commercial dual licensing. CoolWSL is MIT-licensed.

The project must not contain proprietary components, although system libraries may be included in signed packages. This is an open question for CoolWSL. The installers and the ZIP are self-contained, so they ship the .NET runtime, which is MIT-licensed, and the Windows App SDK runtime, which comes under Microsoft's proprietary license terms (the `license.txt` in the `Microsoft.WindowsAppSDK` 2.0.1 NuGet package). Ask SignPath in the application whether the bundled Windows App SDK runtime counts as a system library. If it does not, the fallback is a framework-dependent build that installs the Windows App SDK runtime as a separate dependency.

The project must be actively maintained, already released in the form that will be signed, and its functions must be described on the download page. CoolWSL has stable releases up to v1.0.5 with a setup EXE, an MSI and a ZIP, and the README describes the features.

Only the project's own binaries may be signed, built by the team that owns the repository. Upstream binaries must not be signed under this subscription. For CoolWSL that means signing `CoolWSL.App.exe`, the `CoolWSL.*.dll` files, the MSI and the setup EXE, and leaving the Microsoft runtime files as they are; they are already signed by Microsoft.

The software must not be a hacking tool, must not compromise privacy or security, must warn before it changes system configuration, and must offer uninstallation when it has an installer. CoolWSL sends no data of its own; the README's privacy section describes the diagnostics probes and the Microsoft runtime terms. Terminate, shutdown, revert and restore-defaults ask for confirmation. The setup EXE and the MSI register in Installed apps and can be uninstalled there. One known gap from the code review touches the system-change rule: "Save and terminate" terminates the distro after a failed save without asking. Fix that before applying.

All team members must use multi-factor authentication for both SignPath and GitHub. This could not be checked from here: the GitHub API did not report the two-factor status of the `tomcoolpxl` account. The maintainer must confirm that GitHub two-factor authentication is on and turn on MFA for the SignPath.io account when it is created.

The team must define authors, reviewers and approvers. The README's "Code signing policy" section names `tomcoolpxl` for all three roles. This is met.

The home page must carry a code signing policy, under the name "Code signing policy", with the line "Free code signing provided by SignPath.io, certificate by SignPath Foundation", the team roles, and a privacy policy. The download or release page must also use the term "Code signing policy". The README now has the section, written for today's state: it says signing is planned and quotes the required line as what will appear once signing starts. After acceptance, change that paragraph so it states the line as fact. The GitHub release notes do not mention the policy yet; that is part of the workflow changes below.

File metadata must be restricted in the SignPath artifact configuration: the product name must be the project name, and all files in one release must carry the same product version. The version part is met, because `COOLWSL_VERSION` stamps every assembly in a release build. The product name is missing: no project sets `Product`, so each assembly reports its own assembly name as the product. Set `Product` to `CoolWSL` in `Directory.Build.props`, and use the same name in the MSI and bundle metadata.

The project must accept SignPath's technical constraints without workarounds, including builds that can be verified and manual approval of every release, and must help SignPath with any investigation.

## Build requirements

SignPath checks that the binary came from a GitHub Actions run of this repository. For open-source projects it requires that every job leading up to the signing request ran on GitHub-hosted runners. The release workflow runs on `windows-latest`, so this is met.

The unsigned files must be uploaded as a workflow artifact with `actions/upload-artifact` v4 or later before the signing request. The release workflow already uses `actions/upload-artifact`. By default the artifact is a ZIP, so the SignPath artifact configuration must start with a `<zip-file>` root element.

SignPath can also enforce pipeline policies. One blocks signing of re-run builds, which matches a known problem here: re-running a release today overwrites the published assets and changes hashes already given to winget. Another requires that the built branch is covered by GitHub branch rulesets, such as required pull requests. The `main` branch has no rulesets and no branch protection today, so turning on that policy would need rulesets first. With one maintainer pushing directly to `main`, that is a workflow change to decide on before applying.

## Release workflow after acceptance

Signing happens in CI only, through `signpath/github-action-submit-signing-request@v3`. It needs the repository secret for a SignPath API token with submitter rights, plus the organization ID, project slug, signing policy slug, and the ID of the uploaded artifact. It waits for the request to finish and can download the signed files into the workspace.

The order of the build changes, because each layer has to be signed before it is packed into the next one. The app files are published, uploaded and signed first. The MSI is then built from the signed files and signed. The WiX Burn setup EXE is signed in two parts: its engine is detached with `wix burn detach`, signed, and put back with `wix burn reattach`, and then the whole bundle is signed. Every round is a separate signing request, and each one waits for the maintainer to approve it by hand on SignPath.io.

The checksums file and the winget manifest must be computed from the signed files, after the last signing step, because signing changes the hashes. The release notes should include a link to the README's "Code signing policy" section. Re-running a release should be refused rather than overwriting signed assets.

## Sources

* SignPath Foundation terms: https://signpath.org/terms
* SignPath Foundation application form: https://signpath.org/apply
* SignPath Foundation home page: https://signpath.org/
* SignPath GitHub trusted build system: https://docs.signpath.io/trusted-build-systems/github
* SignPath artifact metadata restrictions: https://about.signpath.io/documentation/artifact-configuration/reference#metadata-restrictions
* SignPath GitHub pipeline policies: https://signpath.io/documentation/pipeline-policies/github
* SignPath signing action: https://github.com/SignPath/github-action-submit-signing-request
* WiX signing of MSI packages and Burn bundles: https://docs.firegiant.com/wix/tools/signing/
