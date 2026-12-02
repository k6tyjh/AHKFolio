# Security and privacy

AHKFolio launches local AutoHotkey scripts with the permissions of the user who starts the manager. Importing a script does not execute it; running it or triggering its hotkey does. **The manager is not a sandbox.** Only run scripts and interpreters you trust. Do not run as administrator just to register a shortcut.

## Report privately

Please report suspected vulnerabilities against the current release or `main`. Older releases do not receive separately maintained fixes. In GitHub's **Security** tab, use **Report a vulnerability** if the button is available. Otherwise ask **@k6tyjh** for a private contact channel without including technical details in the request. Do not publish a vulnerability, private script, or personal log in an issue.

Include the affected versions, the conditions required, observed impact, and whether the issue affects the manager itself or a script it launched. Remove usernames, local paths, script contents and workplace information from logs and screenshots. `workspace.json` contains real script paths and shortcut assignments; do not attach it unredacted.

## Downloads

Use the ZIP attached to this repository's Releases, not a re-upload. Compare its SHA-256 hash with the release checksum. A checksum detects a damaged or different download; it is **not** a publisher signature. The first Windows release is unsigned and does not bundle an interpreter.
