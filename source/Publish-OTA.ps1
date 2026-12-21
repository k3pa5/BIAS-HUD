[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$Exe,
      [Parameter(Mandatory=$true)][string]$DownloadUrl,
      [string]$KeyDirectory="$env:LOCALAPPDATA\BIAS-HUD-Publisher",
      [string]$Notes='',
      [string]$OutputDirectory=(Join-Path $PWD 'ota-release'))
$ErrorActionPreference='Stop'
$uri=[Uri]$DownloadUrl
if(!$uri.IsAbsoluteUri -or $uri.Scheme -ne 'https' -or $uri.IsLoopback -or $uri.UserInfo -or $uri.Fragment){throw 'Use an HTTPS release URL'}
$path=(Resolve-Path -LiteralPath $Exe).Path
$version=[Reflection.AssemblyName]::GetAssemblyName($path).Version.ToString()
if([Diagnostics.FileVersionInfo]::GetVersionInfo($path).ProductName -ne 'BIAS HUD'){throw 'Not a BIAS HUD executable'}
$file=Get-Item -LiteralPath $path
if($file.Length -le 0 -or $file.Length -gt 64MB -or $Notes.Length -gt 12000){throw 'Release exceeds limits'}
$keyFile=Join-Path $KeyDirectory 'release-key.dpapi'
Add-Type -AssemblyName System.Security
$raw=[Security.Cryptography.ProtectedData]::Unprotect([IO.File]::ReadAllBytes($keyFile),$null,[Security.Cryptography.DataProtectionScope]::CurrentUser)
$rsa=New-Object Security.Cryptography.RSACryptoServiceProvider
$rsa.PersistKeyInCsp=$false
try {
 $rsa.FromXmlString([Text.Encoding]::UTF8.GetString($raw))
 $body=@{Version=$version;Url=$DownloadUrl;Sha256=(Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash;Size=$file.Length;Notes=$Notes} | ConvertTo-Json -Compress
 $payload=[Text.Encoding]::UTF8.GetBytes($body)
 $signature=$rsa.SignData($payload,[Security.Cryptography.CryptoConfig]::MapNameToOID('SHA256'))
 $envelope=@{Payload=[Convert]::ToBase64String($payload);Signature=[Convert]::ToBase64String($signature)} | ConvertTo-Json -Compress
 New-Item -ItemType Directory -Force $OutputDirectory | Out-Null
 $out=Join-Path $OutputDirectory 'bias-update.json'
 [IO.File]::WriteAllText($out,$envelope,[Text.UTF8Encoding]::new($false))
 Write-Host "Signed manifest: $out"
 Write-Host "Release version: $version; upload the exact executable at $DownloadUrl"
} finally {$rsa.Dispose();[Array]::Clear($raw,0,$raw.Length)}
