param([string]$Build='BIAS-HUD-0.8.3-public.exe')
$ErrorActionPreference = 'Stop'
$exe = Join-Path (Split-Path $PSScriptRoot -Parent) $Build
if (!(Test-Path -LiteralPath $exe)) { throw 'Run build.cmd first.' }
$testRoot = Join-Path $PSScriptRoot ('test-' + [Guid]::NewGuid().ToString('N').Substring(0,8))
New-Item -ItemType Directory -Path (Join-Path $testRoot 'Profiles') -Force | Out-Null
$cfg = Join-Path $testRoot 'Profiles\BIAS.cfg'
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'fixture.cfg') -Destination $cfg
function Invoke-Check([string[]]$arguments) {
  $proc = Start-Process -FilePath $exe -ArgumentList $arguments -Wait -PassThru -WindowStyle Hidden
  if ($proc.ExitCode -ne 0) { throw ('Test failed: ' + ($arguments -join ' ')) }
}
Invoke-Check @('--ota-test')
Invoke-Check @('--motion-test')
Invoke-Check @('--tray-test', ('"' + $testRoot + '"'))
Invoke-Check @('--preset-suite', ('"' + $testRoot + '\presets"'))
Invoke-Check @('--test', ('"' + $cfg + '"'))
Invoke-Check @('--flight-test', ('"' + $testRoot + '"'))
Invoke-Check @('--hud-test', ('"' + $cfg + '"'), ('"' + $testRoot + '\overlay.png"'))
Invoke-Check @('--hud-styles-test', ('"'+$cfg+'"'), ('"'+$testRoot+'\styles"'))
Invoke-Check @('--ui-test', ('"' + $testRoot + '"'), ('"' + $testRoot + '\hud.png"'), 'ru-RU')
foreach ($code in @('en-US','ru-RU','zh-CN','de-DE','fr-FR','es-ES','pt-BR','pl-PL')) {
  Invoke-Check @('--pages-test', ('"' + $testRoot + '"'), ('"' + $testRoot + '\pages"'), $code)
}
foreach ($code in @("ru-RU","de-DE","zh-CN")) { Invoke-Check @("--compact-pages-test", ('"' + $testRoot + '"'), ('"' + $testRoot + '\compact"'), $code) }
if (Get-Command python -ErrorAction SilentlyContinue) { & python (Join-Path $PSScriptRoot 'test_api.py') $exe; if ($LASTEXITCODE -ne 0) { throw 'API simulation failed' } }
Write-Host "PASS. Logs and rendered tabs: $testRoot"
