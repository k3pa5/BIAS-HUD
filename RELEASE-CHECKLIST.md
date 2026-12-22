# Publication checklist — ClearSpace 0.8.3 beta

Current released tag: [v0.8.3-beta](https://github.com/k3pa5/BIAS-HUD/releases/tag/v0.8.3-beta). Public source; no redistribution license selected yet.

## Current release
- [x] Publish as a GitHub pre-release, not stable 1.0.
- [x] Windows compilation and automated regression tests.
- [x] Publish the exact EXE and SHA256SUMS.txt.
- [x] Sign and publish the OTA manifest separately; verify signature, version, size and SHA-256 using 0.8.2.
- [x] Update project screenshots and documentation to 0.8.3.
- [ ] Verify OTA connectivity and user-approved update on all supported Windows setups (network error reported).
- [ ] Verify representative real flights, unavailable telemetry, fuel estimates, DPI and clean-machine setup.
- [ ] Choose source redistribution license, clear rights to artwork and evaluate Authenticode certification.

## For the next version
1. Bump source/Version.cs and build output filenames. Run the build and tests; wait for green CI.
2. Upload the immutable EXE and SHA256SUMS.txt to a new GitHub pre-release.
3. Refresh README, documentation, release notes and real demo screenshots.
4. Sign the manifest using the retained private publisher key locally. Verify the final asset before changing the feed; see [OTA publisher guide](docs/OTA-PUBLISHER.md).
5. Confirm the full upgrade from an earlier build, including explicit confirmation, restart and preserved profiles.
6. Never commit signing keys, account tokens or private logs. No silent updates or retroactive replacement of signed assets.
7. Do not mark the release stable until release-blocking defects are resolved.

Published EXE SHA-256:
`E0E20325FC5699FCA888F73B30B44B4C55BDD2067D9B76DA20CF41F01110FEF2`
