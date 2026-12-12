# Makes the key pair that signs releases. Run it once, on the computer that makes releases.
#   private key: %APPDATA%\CWAccess\update-signing-key.xml   keep it secret, back it up, never commit it
#   public key:  src\CWAccess.Installer\update-key.xml       commit it: it is built into the setup
# Setups built with the public key install an online update only when its SHA256SUMS.txt is signed with the private
# key (tools\package.ps1 does that). Losing the private key means users have to download the next setup by hand.
param([string]$KeyFile = (Join-Path $env:APPDATA "CWAccess\update-signing-key.xml"))
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$publicFile = Join-Path $root "src\CWAccess.Installer\update-key.xml"

if (Test-Path $KeyFile) { throw "$KeyFile already exists. Delete it first only if you really want a new key: setups built with the old public key will refuse updates signed with the new one." }

$rsa = New-Object System.Security.Cryptography.RSACryptoServiceProvider 3072
try {
    $rsa.PersistKeyInCsp = $false
    New-Item -ItemType Directory -Force (Split-Path $KeyFile -Parent) | Out-Null
    [IO.File]::WriteAllText($KeyFile, $rsa.ToXmlString($true), (New-Object System.Text.UTF8Encoding $false))
    [IO.File]::WriteAllText($publicFile, $rsa.ToXmlString($false), (New-Object System.Text.UTF8Encoding $false))
} finally { $rsa.Dispose() }

Write-Host "Private key written to $KeyFile"
Write-Host "  Back it up somewhere safe (a password manager or an offline drive). Never commit it or share it."
Write-Host "Public key written to $publicFile"
Write-Host "  Commit this file. Every setup built from now on checks updates against it."
