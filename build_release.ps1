param(
    [switch]$SkipTests
)

$ErrorActionPreference = "Stop"

$AddonRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$SrcRoot = Join-Path $AddonRoot "src"
$ManifestPath = Join-Path $AddonRoot "AccountCataloger.txt"
$ClientDir = Join-Path $AddonRoot "Client"
$DistDir = Join-Path $AddonRoot "dist"

Write-Host "[*] Validating manifest: $ManifestPath"
$headers = @{}
$luaFiles = @()
foreach ($rawLine in Get-Content $ManifestPath -Encoding UTF8) {
    $line = $rawLine.Trim()
    if ([string]::IsNullOrWhiteSpace($line)) { continue }
    if ($line.StartsWith("##")) {
        $body = $line.Substring(2).Trim()
        $idx = $body.IndexOf(':')
        if ($idx -gt 0) {
            $headers[$body.Substring(0, $idx).Trim()] = $body.Substring($idx + 1).Trim()
        }
    }
    elseif (-not $line.StartsWith("#")) {
        $luaFiles += $line
    }
}

foreach ($req in @("Title", "Author", "Version", "AddOnVersion", "APIVersion", "SavedVariables")) {
    if (-not $headers.ContainsKey($req) -or [string]::IsNullOrWhiteSpace($headers[$req])) {
        throw "Manifest missing required directive: $req"
    }
}
if ($headers["SavedVariables"] -ne "AccountCatalogerVars") {
    throw "Unexpected SavedVariables: $($headers['SavedVariables'])"
}
foreach ($lf in $luaFiles) {
    $p = Join-Path $AddonRoot $lf
    if (-not (Test-Path $p)) {
        throw "Manifest references missing file: $lf"
    }
}

$Version = $headers["Version"]
Write-Host "[*] Manifest OK (Version $Version)"

Write-Host "[*] Checking for hardcoded personal paths & retired Python/HTML artifacts..."
$strayPy = Get-ChildItem -Path $AddonRoot -Filter "*.py" -Recurse -File
if ($strayPy.Count -gt 0) {
    throw "Found unexpected .py file(s): $($strayPy.FullName -join ', ')"
}
if (Test-Path (Join-Path $AddonRoot "AccountCataloger.html")) {
    throw "Found retired AccountCataloger.html"
}
$sensitiveRegex = '(?i)(?:C:\\\\?Users\\\\?[A-Za-z0-9_.-]+|C:/Users/[A-Za-z0-9_.-]+|/home/[A-Za-z0-9_.-]+|/Users/[A-Za-z0-9_.-]+)'
Get-ChildItem -Path $AddonRoot -Recurse -File | Where-Object {
    $_.FullName -notmatch '\\(obj|bin|dist)\\' -and $_.Extension -in @('.lua', '.cs', '.xaml', '.ps1', '.md')
} | ForEach-Object {
    $txt = Get-Content $_.FullName -Raw
    if ($txt -match $sensitiveRegex) {
        throw "Hardcoded personal path detected in $($_.FullName)"
    }
}

Write-Host "[*] Restoring solution dependencies..."
& dotnet restore (Join-Path $SrcRoot "AccountCataloger.sln")
if ($LASTEXITCODE -ne 0) { throw "dotnet restore failed" }

Write-Host "[*] Building single-file WPF Client (Release)..."
if (Test-Path $ClientDir) {
    Get-ChildItem -Path $ClientDir -Force | Remove-Item -Force -Recurse
}
& dotnet build (Join-Path $SrcRoot "AccountCatalogerClient\AccountCatalogerClient.csproj") -c Release --no-restore
if ($LASTEXITCODE -ne 0) { throw "Client Release build failed" }

$ExePath = Join-Path $ClientDir "ElderAlmanac.exe"
if (-not (Test-Path $ExePath)) {
    throw "Expected single executable missing: $ExePath"
}
$BadSidecars = Get-ChildItem -Path $ClientDir -File | Where-Object { $_.Extension -in @(".dll", ".pdb") }
if ($BadSidecars.Count -gt 0) {
    throw "Unexpected sidecar DLL/PDB files in Client/: $($BadSidecars.Name -join ', ')"
}
Get-ChildItem -Path $ClientDir -Filter "*.config" -File | Remove-Item -Force

if (-not $SkipTests) {
    Write-Host "[*] Running xUnit verification suite..."
    & dotnet test (Join-Path $SrcRoot "AccountCataloger.Tests\AccountCataloger.Tests.csproj") --no-restore
    if ($LASTEXITCODE -ne 0) { throw "Unit tests failed" }
}

Write-Host "[*] Packaging ESOUI / Minion release ZIP..."
New-Item -ItemType Directory -Path $DistDir -Force | Out-Null
$ZipName = "AccountCataloger-$Version.zip"
$ZipPath = Join-Path $DistDir $ZipName
if (Test-Path $ZipPath) { Remove-Item $ZipPath -Force }

Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = [System.IO.Compression.ZipFile]::Open($ZipPath, [System.IO.Compression.ZipArchiveMode]::Create)
try {
    $releaseRootFiles = @(
        "AccountCataloger.txt",
        "AccountCataloger.lua",
        "README.md",
        "CHANGELOG.md",
        "LICENSE"
    )
    foreach ($rel in $releaseRootFiles) {
        $full = Join-Path $AddonRoot $rel
        if (-not (Test-Path $full)) { throw "Missing release file: $full" }
        [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $full, "AccountCataloger/$rel", [System.IO.Compression.CompressionLevel]::Optimal) | Out-Null
    }

    foreach ($cf in Get-ChildItem -Path $ClientDir -File) {
        if ($cf.Extension -in @(".dll", ".pdb")) { continue }
        [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $cf.FullName, "AccountCataloger/Client/$($cf.Name)", [System.IO.Compression.CompressionLevel]::Optimal) | Out-Null
    }
}
finally {
    $zip.Dispose()
}

$zipSizeMb = [Math]::Round((Get-Item $ZipPath).Length / 1MB, 2)
Write-Host "[+] Release package ready: $ZipPath ($zipSizeMb MB)"
