# Downloads the third-party binaries the mod ships with into lib\ (not kept in git), and checks them on every run,
# also when they were already there (package.ps1 runs this before each release):
#   lib\harmony : HarmonyX and MonoMod from the BepInEx 5 x86 release (MIT), .NET 3.5 builds that run on Unity 4.
#                 The zip must have the SHA-256 written below for its version, or nothing is extracted; each file must
#                 have its own SHA-256 below.
#   lib\nvda    : NV Access's NVDA controller client, 32-bit (LGPL 2.1), renamed nvdaControllerClient32.dll; it must
#                 be signed by NV Access, and is checked before it is put into lib\nvda.
# Another BepInEx version needs its hash: add it to $bepInExHashes, or pass -BepInExSha256.
param(
    [string]$BepInExVersion = "5.4.23.2",
    [string]$NvdaVersion = "2024.4.2",
    [string]$BepInExSha256 = ""
)
$ErrorActionPreference = "Stop"
$ProgressPreference = "SilentlyContinue"
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
Add-Type -AssemblyName System.IO.Compression.FileSystem
$root = Split-Path -Parent $PSScriptRoot

# SHA-256 of BepInEx_win_x86_<version>.zip from the BepInEx GitHub release. For 5.4.23.2, the 0Harmony.dll, MonoMod and
# Mono.Cecil inside are byte for byte the ones in the mod's own 0.3.9 release.
$bepInExHashes = @{
    "5.4.23.2" = "7dd51193587a86c11a58530aeeb4789b15763cc6cf2c55e71785cef4ef214253"
}

# SHA-256 of each file the mod takes from that zip. Files already in lib\harmony are checked against these on every run
# (package.ps1 runs this script before each release), so a file changed or swapped there is never shipped.
$harmonyFileHashes = @{
    "5.4.23.2" = @{
        "0Harmony.dll"              = "1a21cc03424fc82c3dd1346905d16494536b9595ae4162228d99fb7c285c1031"
        "MonoMod.RuntimeDetour.dll" = "40e49bb314391cd7bddc2644f8553eeba92c194b940836b103df16955c464e0c"
        "MonoMod.Utils.dll"         = "9d1495f147ac93c4f81f84538c1a326e8f8a6aefc78d6289d798f3ce1162c5e9"
        "Mono.Cecil.dll"            = "7ae470288fff4a402899c254d0a76cefef55877f5c54f96e83c797cc5bb6e2f6"
    }
}
$harmonyFiles = "0Harmony.dll", "MonoMod.RuntimeDetour.dll", "MonoMod.Utils.dll", "Mono.Cecil.dll"

function Get-Zip([string]$url, [string]$name) {
    $zip = Join-Path $env:TEMP $name
    Write-Host "Downloading $url"
    Invoke-WebRequest -Uri $url -OutFile $zip -UseBasicParsing
    return $zip
}

function Extract([string]$zip, [hashtable]$map) {
    $archive = [IO.Compression.ZipFile]::OpenRead($zip)
    try {
        foreach ($e in $archive.Entries) {
            if ($map.ContainsKey($e.FullName)) {
                $dest = $map[$e.FullName]
                New-Item -ItemType Directory -Force (Split-Path $dest) | Out-Null
                [IO.Compression.ZipFileExtensions]::ExtractToFile($e, $dest, $true)
            }
        }
    } finally { $archive.Dispose() }
}

# A new, empty folder: downloaded files are checked there and only then moved into lib\.
function New-StagingFolder {
    $dir = Join-Path $env:TEMP ("CWAccess-deps-" + [Guid]::NewGuid().ToString("N"))
    New-Item -ItemType Directory -Force $dir | Out-Null
    return $dir
}

# Throws unless every Harmony file in $folder is the one from the BepInEx zip of this version (when its hashes are known).
function Test-HarmonyFiles([string]$folder) {
    $known = $harmonyFileHashes[$BepInExVersion]
    if (-not $known) {
        Write-Warning "No file hashes are known for BepInEx ${BepInExVersion}: the files in $folder were not checked. Add them to `$harmonyFileHashes in fetch-deps.ps1."
        return
    }
    foreach ($f in $harmonyFiles) {
        $path = Join-Path $folder $f
        if (-not (Test-Path $path)) { throw "$path is missing." }
        $actual = (Get-FileHash -Algorithm SHA256 -LiteralPath $path).Hash
        if ($actual -ne $known[$f]) { throw "$path is not the $f of BepInEx $BepInExVersion (SHA-256 $actual). Delete lib\harmony and run this script again." }
    }
}

# Throws unless the NVDA controller client at $path is signed by NV Access.
function Test-NvdaSignature([string]$path) {
    $sig = Get-AuthenticodeSignature $path
    if ($sig.Status -ne "Valid" -or $sig.SignerCertificate.Subject -notlike "*NV Access*") { throw "$path is not signed by NV Access. Delete lib\nvda and run this script again." }
}

$harmony = Join-Path $root "lib\harmony"
$harmonyPresent = $true
foreach ($f in $harmonyFiles) { if (-not (Test-Path (Join-Path $harmony $f))) { $harmonyPresent = $false } }
if (-not $harmonyPresent) {
    $expected = $BepInExSha256
    if (-not $expected) { $expected = $bepInExHashes[$BepInExVersion] }
    if (-not $expected) { throw "No SHA-256 is known for BepInEx $BepInExVersion. Add it to `$bepInExHashes in fetch-deps.ps1, or pass -BepInExSha256." }
    $zip = Get-Zip "https://github.com/BepInEx/BepInEx/releases/download/v$BepInExVersion/BepInEx_win_x86_$BepInExVersion.zip" "BepInEx_win_x86_$BepInExVersion.zip"
    $actual = (Get-FileHash -Algorithm SHA256 -LiteralPath $zip).Hash
    if ($actual -ne $expected) {
        Remove-Item $zip
        throw "BepInEx_win_x86_$BepInExVersion.zip is not the expected file: its SHA-256 is $actual, expected $expected. Nothing was extracted."
    }
    $staging = New-StagingFolder
    try {
        $map = @{}
        foreach ($f in $harmonyFiles) { $map["BepInEx/core/$f"] = Join-Path $staging $f }
        Extract $zip $map
        Test-HarmonyFiles $staging
        New-Item -ItemType Directory -Force $harmony | Out-Null
        foreach ($f in $harmonyFiles) { Move-Item -Force (Join-Path $staging $f) (Join-Path $harmony $f) }
    } finally {
        Remove-Item $zip -ErrorAction SilentlyContinue
        Remove-Item $staging -Recurse -Force -ErrorAction SilentlyContinue
    }
    Write-Host "Harmony extracted to $harmony"
}
# Also files that were already there: they are what the release ships.
Test-HarmonyFiles $harmony

$nvda = Join-Path $root "lib\nvda"
$nvdaDll = Join-Path $nvda "nvdaControllerClient32.dll"
if (-not (Test-Path $nvdaDll)) {
    $zip = Get-Zip "https://download.nvaccess.org/releases/$NvdaVersion/nvda_${NvdaVersion}_controllerClient.zip" "nvda_controllerClient.zip"
    $staging = New-StagingFolder
    try {
        # Checked in the staging folder: a client that is not NV Access's never reaches lib\nvda.
        Extract $zip @{ "x86/nvdaControllerClient.dll" = (Join-Path $staging "nvdaControllerClient32.dll"); "license.txt" = (Join-Path $staging "license.txt") }
        Test-NvdaSignature (Join-Path $staging "nvdaControllerClient32.dll")
        New-Item -ItemType Directory -Force $nvda | Out-Null
        Move-Item -Force (Join-Path $staging "license.txt") (Join-Path $nvda "license.txt")
        Move-Item -Force (Join-Path $staging "nvdaControllerClient32.dll") $nvdaDll
    } finally {
        Remove-Item $zip -ErrorAction SilentlyContinue
        Remove-Item $staging -Recurse -Force -ErrorAction SilentlyContinue
    }
    Write-Host "NVDA controller client extracted to $nvda"
}
# Also a client that was already there.
Test-NvdaSignature $nvdaDll
Write-Host "Dependencies ready."
