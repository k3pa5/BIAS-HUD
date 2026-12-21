[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$Feed,
      [string]$KeyDirectory="$env:LOCALAPPDATA\BIAS-HUD-Publisher",
      [string]$OutputDirectory=(Join-Path $PWD 'ota-publisher'))
$ErrorActionPreference='Stop'
$uri=[Uri]$Feed
if(!$uri.IsAbsoluteUri -or $uri.Scheme -ne 'https' -or $uri.IsLoopback -or $uri.UserInfo -or $uri.Fragment){throw 'Use a public HTTPS feed URL'}
New-Item -ItemType Directory -Force $KeyDirectory,$OutputDirectory | Out-Null
$keyFile=Join-Path $KeyDirectory 'release-key.dpapi'
$config=Join-Path $OutputDirectory 'ota-config.json'
if((Test-Path -LiteralPath $keyFile) -or (Test-Path -LiteralPath $config)){throw 'Key or config exists. Do not overwrite your publisher key.'}
Add-Type -AssemblyName System.Security
$rsa=New-Object System.Security.Cryptography.RSACryptoServiceProvider(3072)
$rsa.PersistKeyInCsp=$false
try {
 $private=[Text.Encoding]::UTF8.GetBytes($rsa.ToXmlString($true))
 $protected=[Security.Cryptography.ProtectedData]::Protect($private,$null,[Security.Cryptography.DataProtectionScope]::CurrentUser)
 [IO.File]::WriteAllBytes($keyFile,$protected)
 [Array]::Clear($private,0,$private.Length)
 $json=@{Feed=$Feed;PublicKey=$rsa.ToXmlString($false)} | ConvertTo-Json -Compress
 [IO.File]::WriteAllText($config,$json,[Text.UTF8Encoding]::new($false))
 Write-Host "Public configuration: $config"
 Write-Host "PRIVATE key (keep off GitHub): $keyFile"
} finally {$rsa.Dispose()}
