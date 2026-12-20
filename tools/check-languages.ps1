# Checks the mod's language files against Languages\template.txt without the game: every key of a translation is one
# the template has (in the same section), and its {0} {1} placeholders are the template's. Lines a translation leaves
# out are only listed: they are said in English. Used by the GitHub checks; the full rules are in the unit tests,
# which need the game's DLLs.
#   powershell -ExecutionPolicy Bypass -File tools\check-languages.ps1
param([string]$Folder = (Join-Path (Split-Path -Parent $PSScriptRoot) "src\CWAccess\Languages"))
$ErrorActionPreference = "Stop"

function Read-LanguageFile([string]$path) {
    $sections = @{ "" = [ordered]@{} }
    $section = ""
    foreach ($raw in [IO.File]::ReadAllLines($path, [Text.Encoding]::UTF8)) {
        $line = $raw.TrimStart([char]0xFEFF).Trim()
        if ($line.Length -eq 0 -or $line.StartsWith("#")) { continue }
        if ($line.StartsWith("[") -and $line.EndsWith("]")) {
            $section = $line.Substring(1, $line.Length - 2).Trim()
            if (-not $sections.ContainsKey($section)) { $sections[$section] = [ordered]@{} }
            continue
        }
        $eq = $line.IndexOf("=")
        if ($eq -le 0) { continue }
        $sections[$section][$line.Substring(0, $eq).Trim()] = $line.Substring($eq + 1).Trim()
    }
    return $sections
}

function Get-Placeholders([string]$text) {
    return (([regex]::Matches($text, "\{(\d+)\}") | ForEach-Object { [int]$_.Groups[1].Value }) | Sort-Object -Unique) -join ","
}

$template = Read-LanguageFile (Join-Path $Folder "template.txt")
$problems = 0
foreach ($file in Get-ChildItem $Folder -Filter *.txt | Where-Object { $_.Name -ne "template.txt" }) {
    $lang = Read-LanguageFile $file.FullName
    $missing = 0
    foreach ($section in $lang.Keys) {
        foreach ($key in $lang[$section].Keys) {
            $where = if ($section) { "[$section] $key" } else { $key }
            if (-not $template.ContainsKey($section) -or -not $template[$section].Contains($key)) {
                Write-Host "$($file.Name): $where is not in template.txt"
                $problems++
                continue
            }
            $value = $lang[$section][$key]
            if ($value.Length -gt 0 -and (Get-Placeholders $value) -ne (Get-Placeholders $template[$section][$key])) {
                Write-Host "$($file.Name): $where has other {0} placeholders than English"
                $problems++
            }
        }
    }
    foreach ($section in $template.Keys) {
        foreach ($key in $template[$section].Keys) {
            if (-not $lang.ContainsKey($section) -or -not $lang[$section].Contains($key) -or $lang[$section][$key].Length -eq 0) { $missing++ }
        }
    }
    Write-Host "$($file.Name): checked; $missing lines left to English."
}
if ($problems -gt 0) { Write-Host "Language check FAILED: $problems problems."; exit 1 }
Write-Host "Language check: no problems."
exit 0
