# OTA publication — BIAS HUD

Current production feed: https://raw.githubusercontent.com/k3pa5/BIAS-HUD/main/bias-update.json

**Current public beta:** 0.8.3.0 ClearSpace. Its signed manifest points to the immutable 0.8.3 beta EXE and was verified with the previous 0.8.2 client. End-to-end network checks may still fail on some systems; direct GitHub download is the supported fallback. Do not treat package signature verification as a successful live OTA installation.

## Next release
1. Retain the existing DPAPI publisher key on the original Windows account. Never commit, upload or share it. A copied DPAPI-encrypted file is not a portable recovery strategy.
2. Bump the assembly/file/informational versions in source/Version.cs and adjust the output name in both build scripts. Build and verify CI.
3. Create a new GitHub pre-release, upload the exact executable and SHA256SUMS.txt. Do not replace an already-signed binary in place.
4. From a normal developer PowerShell in a trusted working directory, review the checked-in source/Publish-OTA.ps1 and run it according to your organization's execution policy. Supply the actual executable path, release download URL, private key directory, output directory and notes. If Windows blocks script execution, do not disable system-wide protections; use an authorized, reviewed script execution method.
5. Verify the output manifest and the exact binary via the old client's `--ota-manifest-test` option (see Ota.cs). Publish only the validated bias-update.json at the root of main after confirming the new HTTPS release asset is reachable.
6. Test from an older client: feed reachability, version comparison, user confirmation, download, hash/signature validation and restart. Same-version updates are intentionally not offered.
7. Never put the private key in GitHub Actions. A lost key requires a new trusted bootstrap installer. The released EXE is not Authenticode-signed.

CI builds and verifies; it does not automatically sign OTA updates. The 0.8.3 publisher workflow was a one-time release operation, not a template for future releases.

## Русская памятка
Сначала новый релиз и проверенный EXE, затем подпись манифеста локальным ключом, затем публикация манифеста. Не изменяйте подписанный файл EXE после публикации. При сетевой ошибке в клиенте скачайте актуальную сборку вручную из Releases и проверьте SHA-256. Не храните ключ в репозитории и не отключайте системные ограничения безопасности.
