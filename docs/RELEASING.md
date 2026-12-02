# Publishing a Windows release

1. Review the version in `Directory.Build.props`, both READMEs, and `CHANGELOG.md`. Do not reuse a published tag to replace a broken binary; increment the version instead.
2. From a clean Windows x64 checkout of the intended commit, using PowerShell 7, run:

   ```powershell
   ./tools/build.ps1 -WindowsTests
   ./tools/package.ps1
   ```

   The first command requires the .NET 10 SDK, AutoHotkey v2 and an interactive desktop. CI uses the non-interactive test subset. `-DotNet` can be supplied to the build script if the SDK is not on `PATH`.
3. Check `artifacts/release/`: the ZIP has a flat executable, its runtime dependencies, start instructions, the project's MIT `LICENSE`, and separate third-party notices. The packaging script rejects missing notices, unexpected entries and detected local paths. It never packages workspace data, build logs, PDBs or the AHK interpreter.
4. Extract the archive to an empty folder and verify `AHKFolio.exe` starts with the required runtime on Windows x64. Test registration conflicts, save/return to the list, and overlay focus with trusted sample scripts. Record any untested hardware scenarios.
5. Create a GitHub Release for `v<version>` pointing to the exact tested commit. Attach both `AHKFolio-<version>-win-x64.zip` and its `.sha256` file. Include prerequisites, upgrade notes and signing status. Verify the final asset sizes and SHA-256 after upload. Do not change repository visibility as part of a release.

Before a **public** launch, confirm distribution rights for bundled components and a private reporting channel. The project's MIT license does not replace third-party notices.
