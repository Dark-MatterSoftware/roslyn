# VB.Next Visual Studio Preview — Unsigned Distribution & Verification Notice

## Independent Community Project
VB.Next is an independent community effort by **Dark Matter Software**, built as a fork of Roslyn ([https://github.com/dotnet/roslyn](https://github.com/dotnet/roslyn)) and published at [https://github.com/Dark-MatterSoftware/roslyn](https://github.com/Dark-MatterSoftware/roslyn).

VB.Next is **not** affiliated with, endorsed by, sponsored by, or supported by Microsoft Corporation.

## Unsigned Preview Policy
- All binaries, Visual Studio extension payloads (VSIX), tools (`HostCompatScan.exe`), and PowerShell scripts in this preview distribution are **unsigned**.
- No Authenticode or VSIX publisher certificate has been applied.
- Windows SmartScreen, PowerShell execution policy, or Visual Studio may display warnings indicating that the files or extensions are from an unknown/unsigned publisher.
- Future code signing (Authenticode / VSIX) remains subject to formal review prior to any stable release.

## Integrity Verification vs. Cryptographic Signing
- This distribution includes `SHA256SUMS.txt`, a sibling `.sha256` file for the payload archive, and an internal `bundle-manifest.json` containing per-file SHA-256 digests.
- Verifying SHA-256 hashes confirms **file integrity** (that downloaded files were not corrupted in transit and match the published checksums). It does **not** constitute cryptographic publisher signing.
- Similarly, local compatibility-testing approval records (`-HostApprovalPath`) use SHA-256 hashes solely to detect local drift or tampering between `host-approval.json` and `install-state.json` / `host-pin.json`, **not** as authenticated publisher approval.

## Distribution Direction
- **Primary Channel:** GitHub Releases ([https://github.com/Dark-MatterSoftware/roslyn/releases](https://github.com/Dark-MatterSoftware/roslyn/releases)).
- **Visual Studio Marketplace:** Deferred for preview releases.
- **Licensing:** Upstream MIT License (`LICENSE.txt`), attribution notice (`NOTICE.md`), and third-party notices (`THIRD-PARTY-NOTICES.txt`) are included in full.

## Support
Report all VB.Next issues at [https://github.com/Dark-MatterSoftware/roslyn/issues](https://github.com/Dark-MatterSoftware/roslyn/issues). Do not report VB.Next issues to Microsoft.
