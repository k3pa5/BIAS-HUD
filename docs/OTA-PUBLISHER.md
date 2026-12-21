# Publishing future beta updates

The bundled public key is pinned in the clean-install configuration. The manifest URL is:
https://raw.githubusercontent.com/k3pa5/BIAS-HUD/main/bias-update.json

1. Keep the existing DPAPI publisher key on the same Windows account; do not commit or share it. The private key is NOT in this package. Back it up securely in a location restricted to its owner. DPAPI protection is account-bound; copying the encrypted file to a different machine/account is not a portable recovery strategy.
2. Increase all assembly/file/informational versions in source/Version.cs and adjust the output name in build-public.cmd. Build and test the public EXE.
3. Create a GitHub pre-release tag (e.g. v0.8.1-beta). Upload the final executable and SHA256SUMS.txt. Never replace an already-signed executable in place.
4. Sign using the retained key under the original Windows account. Example (substitute actual paths and tag):

    powershell -NoProfile -ExecutionPolicy Bypass -File source/Publish-OTA.ps1 -Exe "BIAS-HUD-0.8.1-public.exe" -DownloadUrl "https://github.com/k3pa5/BIAS-HUD/releases/download/v0.8.1-beta/BIAS-HUD-0.8.1-public.exe" -KeyDirectory "PRIVATE_KEY_DIRECTORY" -OutputDirectory "manifest-staging" -Notes "Release notes"

5. Verify the signed manifest and exact binary using the executable's --ota-manifest-test option (see Ota.cs). Publish the new bias-update.json at the repository root on main after the release asset is publicly reachable.
6. Use an older beta build to confirm the launch-time check, user-approved download and version/hash checks. A same-version manifest intentionally is not offered as an update.
7. Do not add a private key to GitHub Actions. CI builds only; release signing stays local. A lost key requires a new trusted bootstrap executable.

The original 0.8.0 test build had no bundled feed. Install the public beta manually once to receive future update offers. No silent executable replacement occurs. Do not publish a feed pointing to an inaccessible release asset.
