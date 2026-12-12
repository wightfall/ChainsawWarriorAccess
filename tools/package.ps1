# Builds everything, runs the tests and makes the release files in dist\:
#   ChainsawWarriorAccess-v<version>.zip   the CWAccess folder and CWAccess-Setup.exe, to extract into the game folder
#   CWAccess-Setup-v<version>.exe          installer / updater with the same files built in (works offline)
#   SHA256SUMS.txt, SHA256SUMS.txt.sig     checksums of the two files above, signed: the setup installs an online
#                                          update only when these match (upload all four files to the release)
# Needs the game installed (the mod compiles against its DLLs), and the signing key made by tools\new-signing-key.ps1
# (%APPDATA%\CWAccess\update-signing-key.xml, or the file named by -SigningKey or $env:CWACCESS_SIGNING_KEY).
param([string]$GameDir = "", [switch]$SkipTests, [string]$SigningKey = "")
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

& (Join-Path $PSScriptRoot "fetch-deps.ps1")

# "D:\Games\Chainsaw Warrior\" would end the quoted -p:GameDir argument with \" and give MSBuild a stray quote.
if ($GameDir) { $GameDir = $GameDir.TrimEnd('\', '/') }

# Checked before anything is built: a release without signed checksums cannot be installed by the setup's updater.
if (-not $SigningKey) { $SigningKey = $env:CWACCESS_SIGNING_KEY }
if (-not $SigningKey) { $SigningKey = Join-Path $env:APPDATA "CWAccess\update-signing-key.xml" }
$publicKeyFile = Join-Path $root "src\CWAccess.Installer\update-key.xml"
if (-not (Test-Path $publicKeyFile)) { throw "src\CWAccess.Installer\update-key.xml is missing. Run tools\new-signing-key.ps1 once." }
if (-not (Test-Path $SigningKey)) { throw "The signing key $SigningKey is missing. Restore it from your backup (or run tools\new-signing-key.ps1 if you never made one)." }

[xml]$props = Get-Content (Join-Path $root "Directory.Build.props")
$version = $props.Project.PropertyGroup.Version
$entry = Get-Content (Join-Path $root "src\CWAccess\Entry.cs") -Raw
if ($entry -notmatch "Version = `"$([regex]::Escape($version))`"") { throw "Entry.Version does not match Directory.Build.props ($version)." }

$extra = @("-c", "Release", "-p:DeployToGame=false")
if ($GameDir) { $extra += "-p:GameDir=$GameDir" }
foreach ($p in "CWAccess.Boot", "CWAccess", "CWAccess.SpeechHost") {
    dotnet build "src\$p\$p.csproj" @extra
    if ($LASTEXITCODE -ne 0) { throw "Build of $p failed." }
}
if (-not $SkipTests) {
    # The same game folder as the builds: the tests compile against it and read the game's files from it.
    $testArgs = @("-c", "Release")
    if ($GameDir) { $testArgs += "-p:GameDir=$GameDir" }
    dotnet test "tests\CWAccess.Tests\CWAccess.Tests.csproj" @testArgs
    if ($LASTEXITCODE -ne 0) { throw "Tests failed." }
}

$dist = Join-Path $root "dist"
if (Test-Path $dist) { Remove-Item $dist -Recurse -Force }
$out = Join-Path $dist "CWAccess"
New-Item -ItemType Directory -Force (Join-Path $out "Languages") | Out-Null
$files = @(
    "src\CWAccess\bin\Release\net35\CWAccess.dll",
    "src\CWAccess.Boot\bin\Release\net35\CWAccess.Boot.dll",
    "src\CWAccess.SpeechHost\bin\Release\net472\CWAccess.SpeechHost.exe",
    "lib\harmony\0Harmony.dll",
    "lib\harmony\MonoMod.RuntimeDetour.dll",
    "lib\harmony\MonoMod.Utils.dll",
    "lib\harmony\Mono.Cecil.dll",
    "lib\nvda\nvdaControllerClient32.dll"
)
foreach ($f in $files) { Copy-Item (Join-Path $root $f) $out }
Copy-Item (Join-Path $root "src\CWAccess\Languages\*.txt") (Join-Path $out "Languages")
New-Item -ItemType Directory -Force (Join-Path $out "Languages\game") | Out-Null
Copy-Item (Join-Path $root "src\CWAccess\Languages\game\*.txt") (Join-Path $out "Languages\game")
Copy-Item (Join-Path $root "README.md") (Join-Path $out "CWAccess-README.md")
Copy-Item (Join-Path $root "LICENSE") (Join-Path $out "LICENSE.txt")
Copy-Item (Join-Path $root "THIRD-PARTY-NOTICES.md") (Join-Path $out "THIRD-PARTY-NOTICES.md")
Copy-Item (Join-Path $root "lib\nvda\license.txt") (Join-Path $out "NVDA-controller-client-license.txt")

# Entries are written one by one with "/" separators (CreateFromDirectory on Windows PowerShell 5 uses "\",
# which other unzip tools turn into odd file names).
function Write-Zip([string]$zipPath, [string]$topFile = "") {
    $archive = [IO.Compression.ZipFile]::Open($zipPath, [IO.Compression.ZipArchiveMode]::Create)
    try {
        if ($topFile) {
            [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $topFile, (Split-Path $topFile -Leaf), [IO.Compression.CompressionLevel]::Optimal) | Out-Null
        }
        foreach ($f in Get-ChildItem $out -File -Recurse) {
            $rel = $f.FullName.Substring($out.Length + 1).Replace("\", "/")
            [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $f.FullName, "CWAccess/" + $rel, [IO.Compression.CompressionLevel]::Optimal) | Out-Null
        }
    } finally { $archive.Dispose() }
}

# 1. The payload (everything but the setup), built into the setup program.
$payload = Join-Path $dist "payload.zip"
Write-Zip $payload
dotnet build "src\CWAccess.Installer\CWAccess.Installer.csproj" @extra "-p:PayloadZip=$payload"
if ($LASTEXITCODE -ne 0) { throw "Build of the setup failed." }
$setup = Join-Path $root "src\CWAccess.Installer\bin\Release\net472\CWAccess-Setup.exe"

# 2. The release zip: the payload, and the setup at the top next to the CWAccess folder. Not inside CWAccess: the
#    updaters of 0.1 and 0.2 run from CWAccess\CWAccess-Setup.exe and stop with an error when the zip replaces it.
$zip = Join-Path $dist "ChainsawWarriorAccess-v$version.zip"
Write-Zip $zip $setup
Copy-Item $setup (Join-Path $dist "CWAccess-Setup-v$version.exe")
Remove-Item $payload

& (Join-Path $PSScriptRoot "check-binaries.ps1") -Folder $dist
if ($LASTEXITCODE -ne 0) { throw "Do not publish: a program file in dist looks modified." }

# 3. Signed checksums of the release files ("hash  name", as sha256sum writes them).
$sumsLines = foreach ($f in Get-ChildItem $dist -File | Sort-Object Name) {
    "{0}  {1}" -f (Get-FileHash $f.FullName -Algorithm SHA256).Hash.ToLowerInvariant(), $f.Name
}
$sumsFile = Join-Path $dist "SHA256SUMS.txt"
[IO.File]::WriteAllText($sumsFile, (($sumsLines -join "`n") + "`n"), (New-Object System.Text.UTF8Encoding $false))
$sumsBytes = [IO.File]::ReadAllBytes($sumsFile)
$sha256 = [Security.Cryptography.HashAlgorithmName]::SHA256
$pkcs1 = [Security.Cryptography.RSASignaturePadding]::Pkcs1
$signer = [Security.Cryptography.RSA]::Create()
try {
    $signer.FromXmlString([IO.File]::ReadAllText($SigningKey))
    $sig = $signer.SignData($sumsBytes, $sha256, $pkcs1)
} finally { $signer.Dispose() }
# The signature must check out against the public key built into the setup, or every update would be refused.
$checker = [Security.Cryptography.RSA]::Create()
try {
    $checker.FromXmlString([IO.File]::ReadAllText($publicKeyFile))
    if (-not $checker.VerifyData($sumsBytes, $sig, $sha256, $pkcs1)) { throw "The signing key does not belong to src\CWAccess.Installer\update-key.xml. Do not publish." }
} finally { $checker.Dispose() }
[IO.File]::WriteAllBytes((Join-Path $dist "SHA256SUMS.txt.sig"), $sig)

foreach ($line in $sumsLines) { Write-Host $line }
Write-Host "Upload all four files in dist to the GitHub release: the zip, the setup, SHA256SUMS.txt and SHA256SUMS.txt.sig."
