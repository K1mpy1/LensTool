<#
.SYNOPSIS
    Builds a self-contained single-file LensTool.exe (no .NET install needed) and packs it into a zip.
.PARAMETER CertThumbprint
    Thumbprint of a code-signing certificate in Cert:\CurrentUser\My. When given, the exe is signed
    (Authenticode, SHA-256, timestamped) before packing. Without it the exe stays unsigned.
.EXAMPLE
    .\scripts\publish.ps1
    .\scripts\publish.ps1 -CertThumbprint 0123ABCD...
#>
param(
    [string]$CertThumbprint,
    [string]$TimestampServer = 'http://timestamp.digicert.com'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$project = Join-Path $root 'src\LensTool\LensTool.csproj'
$out = Join-Path $root 'artifacts\publish'
$version = ([xml](Get-Content $project)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1

if (Test-Path $out) { Remove-Item $out -Recurse -Force }

dotnet publish $project -c Release -r win-x64 --self-contained true -o $out `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -p:EnableCompressionInSingleFile=true
if ($LASTEXITCODE -ne 0) { throw "dotnet publish завершился с кодом $LASTEXITCODE" }

# Import libraries of native packages are not needed at run time.
Get-ChildItem $out -Filter *.lib | Remove-Item

$exe = Join-Path $out 'LensTool.exe'
if ($CertThumbprint) {
    $cert = Get-Item "Cert:\CurrentUser\My\$CertThumbprint"
    $sig = Set-AuthenticodeSignature -FilePath $exe -Certificate $cert -HashAlgorithm SHA256 -TimestampServer $TimestampServer
    if ($sig.Status -ne 'Valid') { throw "Подпись не прошла проверку: $($sig.Status) $($sig.StatusMessage)" }
    Write-Host "Подписан: $($cert.Subject)"
} else {
    Write-Host 'Сертификат не указан: exe без подписи.'
}

$zip = Join-Path $root "artifacts\LensTool-$version-win-x64.zip"
if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path (Join-Path $out '*') -DestinationPath $zip
Write-Host "Готово: $zip ($([math]::Round((Get-Item $zip).Length / 1MB, 1)) МБ)"
