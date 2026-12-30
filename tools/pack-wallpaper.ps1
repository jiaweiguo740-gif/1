param(
    [Parameter(Mandatory = $true)][string]$InputPath,
    [Parameter(Mandatory = $true)][string]$SeriesId,
    [string]$Title = '',
    [string]$SuiteRoot = ''
)

$ErrorActionPreference = 'Stop'
$MaxBytes = 4194304

if (-not (Test-Path $InputPath)) {
    throw "Input file not found: $InputPath"
}

if ([string]::IsNullOrWhiteSpace($SuiteRoot)) {
    $SuiteRoot = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
}

if ($SeriesId -match '[\.\\\/]') {
    throw "Invalid SeriesId: $SeriesId"
}

if ([string]::IsNullOrWhiteSpace($Title)) {
    $Title = [System.IO.Path]::GetFileNameWithoutExtension($InputPath)
}

$seriesDir  = Join-Path $SuiteRoot "wallpapers\$SeriesId"
New-Item -ItemType Directory -Force -Path $seriesDir | Out-Null

$dynOut     = Join-Path $seriesDir 'dynamic.webp'
$staOut     = Join-Path $seriesDir 'static.webp'
$previewOut = Join-Path $seriesDir 'preview.png'

$ext = [System.IO.Path]::GetExtension($InputPath).ToLowerInvariant()
$isImage = $ext -in @('.png', '.jpg', '.jpeg', '.webp', '.bmp')

# Always produce 640w preview.png
& ffmpeg -y -hide_banner -loglevel error -i $InputPath -frames:v 1 -vf "scale='min(640,iw)':-2" $previewOut
if ($LASTEXITCODE -ne 0) { throw "Failed generating preview.png" }

# Produce <= 4 MiB static.webp
$staticProfiles = @(
    @{ W = 2560; Q = 86 },
    @{ W = 1920; Q = 76 },
    @{ W = 1600; Q = 62 },
    @{ W = 1280; Q = 48 }
)
$staticOk = $false
foreach ($sp in $staticProfiles) {
    & ffmpeg -y -hide_banner -loglevel error -i $InputPath -frames:v 1 -vf "scale='min($($sp.W),iw)':-2" -c:v libwebp -quality $sp.Q $staOut
    if ($LASTEXITCODE -eq 0 -and (Test-Path $staOut) -and ((Get-Item $staOut).Length -le $MaxBytes)) {
        $staticOk = $true
        break
    }
}
if (-not $staticOk) {
    throw "Could not compress static wallpaper under 4 MiB ceiling."
}

if ($isImage) {
    Copy-Item -Path $staOut -Destination $dynOut -Force
}
else {
    # Review Focus #3: iteratively step down animated WebP quality/scale/fps until strictly <= 4 MiB
    $animProfiles = @(
        @{ W = 1920; Fps = 30; Q = 72; Dur = 8.0 },
        @{ W = 1600; Fps = 24; Q = 56; Dur = 7.0 },
        @{ W = 1280; Fps = 20; Q = 44; Dur = 6.0 },
        @{ W = 1024; Fps = 16; Q = 34; Dur = 5.0 },
        @{ W = 854;  Fps = 14; Q = 26; Dur = 4.0 }
    )
    $animOk = $false
    foreach ($ap in $animProfiles) {
        $vf = "fps=$($ap.Fps),scale='min($($ap.W),iw)':-2:flags=lanczos"
        & ffmpeg -y -hide_banner -loglevel error -t $ap.Dur -i $InputPath -vf $vf -c:v libwebp_anim -loop 0 -an -quality $ap.Q -compression_level 4 $dynOut
        if ($LASTEXITCODE -eq 0 -and (Test-Path $dynOut) -and ((Get-Item $dynOut).Length -le $MaxBytes)) {
            $animOk = $true
            break
        }
    }
    if (-not $animOk) {
        throw "Could not compress animated WebP wallpaper under Antigravity's 4 MiB limit."
    }
}

# Register in wallpapers/registry.json via Node for clean UTF-8 JSON formatting
$regPath = Join-Path $SuiteRoot 'wallpapers\registry.json'
$nodeUpdater = @"
const fs = require('fs');
const regPath = process.argv[1];
const id = process.argv[2];
const title = process.argv[3];
const reg = fs.existsSync(regPath) ? JSON.parse(fs.readFileSync(regPath, 'utf8')) : { version: '2.0.0', series: [] };
const entry = {
  id,
  names: { 'zh-CN': title, 'zh-TW': title, en: title, ja: title, ko: title },
  preview: 'wallpapers/' + id + '/preview.png',
  dynamic: 'wallpapers/' + id + '/dynamic.webp',
  static: 'wallpapers/' + id + '/static.webp',
  fallbackHomeSvg: 'plugin-template/assets/home-star-prism.svg',
  fallbackChatSvg: 'plugin-template/assets/chat-star-prism.svg'
};
const idx = reg.series.findIndex((s) => s.id === id);
if (idx >= 0) reg.series[idx] = entry; else reg.series.push(entry);
const tmp = regPath + '.tmp';
fs.writeFileSync(tmp, JSON.stringify(reg, null, 2) + '\n', 'utf8');
fs.renameSync(tmp, regPath);
"@

& node -e $nodeUpdater $regPath $SeriesId $Title
if ($LASTEXITCODE -ne 0) { throw "Failed updating registry.json" }

Write-Host "Packed wallpaper series '$SeriesId' (dynamic=$((Get-Item $dynOut).Length)B, static=$((Get-Item $staOut).Length)B)."
