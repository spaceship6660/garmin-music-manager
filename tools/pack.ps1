param(
    [Parameter(Mandatory=$true)][string]$Root
)

# Pack release zip: exe + runtime DLLs + launcher, nothing else.
# Runs on the system PowerShell only -- no external build tools.
$ErrorActionPreference = 'Stop'
$Root = $Root.TrimEnd('\')
$bin = Join-Path $Root 'bin'
$exe = Join-Path $bin 'GarminMusicManager.exe'
if (-not (Test-Path $exe)) {
    Write-Error "missing $exe -- run build.cmd first"
    exit 2
}

$stageRoot = Join-Path $bin 'pack-stage'
if (Test-Path $stageRoot) { Remove-Item $stageRoot -Recurse -Force }
$stage = Join-Path $stageRoot 'GarminMusicManager'
$stageBin = Join-Path $stage 'bin'
New-Item -ItemType Directory -Force -Path $stageBin | Out-Null

Copy-Item $exe $stageBin
foreach ($dll in @('TagLibSharp.dll')) {
    $src = Join-Path $bin $dll
    if (-not (Test-Path $src)) {
        Write-Error "missing $src"
        exit 2
    }
    Copy-Item $src $stageBin
}

# LGPL-2.1 requires the license text to travel with the TagLib# binary.
$notice = Join-Path $Root 'THIRD-PARTY-NOTICES.txt'
if (-not (Test-Path $notice)) {
    Write-Error "missing $notice"
    exit 2
}
Copy-Item $notice $stage

# Launcher keeps its non-ASCII name; match by pattern instead of hardcoding it.
Get-ChildItem -Path $Root -Filter '*.cmd' -File |
    Where-Object { $_.Name -ne 'build.cmd' } |
    ForEach-Object { Copy-Item $_.FullName $stage }

$dist = Join-Path $Root 'dist'
New-Item -ItemType Directory -Force -Path $dist | Out-Null
$stamp = Get-Date -Format 'yyyy-MM-dd'
$zip = Join-Path $dist ("GarminMusicManager-" + $stamp + ".zip")
if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path $stage -DestinationPath $zip -Force
Remove-Item $stageRoot -Recurse -Force

$item = Get-Item $zip
Write-Output ("Packed " + $item.FullName + " (" + [math]::Round($item.Length / 1KB) + " KB)")
