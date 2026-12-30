param(
    [Parameter(Mandatory = $true)][string]$InputPath,
    [ValidateRange(1, 106)][int]$SlotId = 61,
    [string]$Name = '',
    [ValidateRange(4, 60)][int]$Fps = 24,
    [string]$SuiteRoot = ''
)

$ErrorActionPreference = 'Stop'

if (-not (Test-Path $InputPath)) {
    throw "InputPath not found: $InputPath"
}

if ([string]::IsNullOrWhiteSpace($SuiteRoot)) {
    $SuiteRoot = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
}

$slotDir = Join-Path $SuiteRoot ("actions\custom\slot-{0}" -f $SlotId)
New-Item -ItemType Directory -Force -Path $slotDir | Out-Null
$sheetOut = Join-Path $slotDir 'sheet.png'

$tempFramesDir = Join-Path ([System.IO.Path]::GetTempPath()) ("sp_act_" + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $tempFramesDir | Out-Null

try {
    $item = Get-Item $InputPath
    if ($item.PSIsContainer) {
        $pngs = Get-ChildItem -Path $InputPath -Filter '*.png' | Sort-Object Name | Select-Object -First 48
        if ($pngs.Count -eq 0) {
            throw "No PNG frames found in directory: $InputPath"
        }
        $idx = 1
        foreach ($p in $pngs) {
            $normOut = Join-Path $tempFramesDir ("f_{0:D3}.png" -f $idx)
            & ffmpeg -y -hide_banner -loglevel error -i $p.FullName -vf "scale='min(280,iw)':-1,format=rgba" $normOut
            if ($LASTEXITCODE -ne 0) { throw "Failed normalizing frame $($p.FullName)" }
            $idx++
        }
    }
    else {
        & ffmpeg -y -hide_banner -loglevel error -t 3.0 -i $InputPath -vf "fps=$Fps,scale='min(280,iw)':-1,format=rgba" -frames:v 48 (Join-Path $tempFramesDir 'f_%03d.png')
        if ($LASTEXITCODE -ne 0) { throw "Failed extracting frames from $InputPath" }
    }

    $frames = Get-ChildItem -Path $tempFramesDir -Filter 'f_*.png' | Sort-Object Name
    $count = $frames.Count
    if ($count -lt 1) {
        throw "Zero frames extracted for action pack."
    }

    $cols = [int][Math]::Ceiling([Math]::Sqrt($count))
    $rows = [int][Math]::Ceiling([double]$count / [double]$cols)

    & ffmpeg -y -hide_banner -loglevel error -framerate $Fps -i (Join-Path $tempFramesDir 'f_%03d.png') -frames:v 1 -vf "format=rgba,tile=${cols}x${rows}:padding=0:margin=0:color=0x00000000" $sheetOut
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path $sheetOut)) {
        throw "Failed tiling sprite sheet."
    }

    $catalogPath = Join-Path $SuiteRoot 'actions\catalog.json'
    $relSheet = "actions/custom/slot-$SlotId/sheet.png"

    $nodeScript = @"
const fs = require('fs');
const catPath = process.argv[1];
const slotId = Number(process.argv[2]);
const relSheet = process.argv[3];
const cols = Number(process.argv[4]);
const rows = Number(process.argv[5]);
const count = Number(process.argv[6]);
const fps = Number(process.argv[7]);
const customName = process.argv[8];

const cat = JSON.parse(fs.readFileSync(catPath, 'utf8'));
const slot = cat.slots.find((s) => s.id === slotId);
if (!slot) throw new Error('Slot not found: ' + slotId);
slot.mode = 'spritesheet';
slot.spriteSheet = relSheet;
slot.cols = cols;
slot.rows = rows;
slot.frameCount = count;
slot.fps = fps;
slot.loop = true;
if (customName && customName.trim().length > 0) {
  slot.names['zh-CN'] = customName.trim();
  slot.names['en'] = customName.trim();
}
const tmp = catPath + '.tmp';
fs.writeFileSync(tmp, JSON.stringify(cat, null, 2) + '\n', 'utf8');
fs.renameSync(tmp, catPath);
"@

    & node -e $nodeScript $catalogPath $SlotId $relSheet $cols $rows $count $Fps $Name
    if ($LASTEXITCODE -ne 0) { throw "Failed updating actions/catalog.json" }

    Write-Host "Packed $count frames (${cols}x${rows}) into slot #$SlotId -> $sheetOut"
}
finally {
    Remove-Item -Recurse -Force -Path $tempFramesDir -ErrorAction SilentlyContinue
}
