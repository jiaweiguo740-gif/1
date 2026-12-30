import os
import subprocess
import sys
import tempfile

SUITE_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
OUT_DIR = os.path.join(SUITE_ROOT, "wallpapers", "star-prism")

PS_RENDER_SCRIPT = r"""
param(
    [string]$FramesDir,
    [string]$StaticPng,
    [string]$PreviewPng
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

function Draw-StarPrismFrame([string]$outPath, [int]$w, [int]$h, [double]$phase) {
    $bmp = New-Object System.Drawing.Bitmap($w, $h, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias

    $rect = New-Object System.Drawing.Rectangle(0, 0, $w, $h)
    $bgBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        $rect,
        [System.Drawing.Color]::FromArgb(255, 13, 16, 36),
        [System.Drawing.Color]::FromArgb(255, 8, 10, 23),
        45.0
    )
    $g.FillRectangle($bgBrush, $rect)
    $bgBrush.Dispose()

    # Drifting pink & gold heterochromia nebula glows
    $dx = [Math]::Sin($phase * [Math]::PI * 2.0) * ($w * 0.035)
    $dy = [Math]::Cos($phase * [Math]::PI * 2.0) * ($h * 0.025)

    $nebulaSpecs = @(
        @{ X = $w * 0.28 + $dx; Y = $h * 0.34 + $dy; R = $w * 0.36; C = [System.Drawing.Color]::FromArgb(74, 244, 143, 177) },
        @{ X = $w * 0.72 - $dx; Y = $h * 0.30 - $dy; R = $w * 0.34; C = [System.Drawing.Color]::FromArgb(64, 255, 213, 128) },
        @{ X = $w * 0.52;       Y = $h * 0.62 + $dy; R = $w * 0.38; C = [System.Drawing.Color]::FromArgb(52, 124, 224, 255) }
    )

    foreach ($n in $nebulaSpecs) {
        $gp = New-Object System.Drawing.Drawing2D.GraphicsPath
        $rx = [float]($n.X - $n.R)
        $ry = [float]($n.Y - $n.R * 0.7)
        $rw = [float]($n.R * 2.0)
        $rh = [float]($n.R * 1.4)
        $gp.AddEllipse($rx, $ry, $rw, $rh)
        $pgb = New-Object System.Drawing.Drawing2D.PathGradientBrush($gp)
        $pgb.CenterColor = $n.C
        $pgb.SurroundColors = @([System.Drawing.Color]::FromArgb(0, 10, 12, 26))
        $g.FillPath($pgb, $gp)
        $pgb.Dispose()
        $gp.Dispose()
    }

    # Constellation ring
    $ringPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(38, 190, 208, 255), 1.6)
    $ringR = [float]($h * 0.34)
    $g.DrawEllipse($ringPen, [float]($w * 0.5 - $ringR), [float]($h * 0.42 - $ringR), [float]($ringR * 2), [float]($ringR * 2))
    $ringPen.Dispose()

    # Shattered floating glass prism shards
    $rng = New-Object System.Random(202612)
    $shardColors = @(
        [System.Drawing.Color]::FromArgb(58, 124, 224, 255),
        [System.Drawing.Color]::FromArgb(54, 244, 143, 177),
        [System.Drawing.Color]::FromArgb(50, 255, 213, 128),
        [System.Drawing.Color]::FromArgb(46, 201, 182, 255)
    )
    $edgePen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(85, 255, 255, 255), 1.1)

    for ($i = 0; $i -lt 16; $i++) {
        $bx = ($rng.NextDouble() * 0.84 + 0.08) * $w
        $by = ($rng.NextDouble() * 0.76 + 0.08) * $h
        $sz = ($rng.NextDouble() * 0.045 + 0.025) * $w
        $bob = [Math]::Sin(($phase + $i * 0.13) * [Math]::PI * 2.0) * ($h * 0.018)
        $rot = ($i * 0.42) + [Math]::Sin(($phase + $i * 0.09) * [Math]::PI * 2.0) * 0.12

        $pts = New-Object 'System.Drawing.PointF[]' 3
        for ($k = 0; $k -lt 3; $k++) {
            $a = $rot + $k * 2.094
            $rScale = if ($k -eq 0) { 1.15 } else { 0.78 }
            $pts[$k] = New-Object System.Drawing.PointF(
                [float]($bx + [Math]::Cos($a) * $sz * $rScale),
                [float]($by + $bob + [Math]::Sin($a) * $sz * $rScale)
            )
        }
        $sb = New-Object System.Drawing.SolidBrush($shardColors[$i % $shardColors.Count])
        $g.FillPolygon($sb, $pts)
        $g.DrawPolygon($edgePen, $pts)
        $sb.Dispose()
    }
    $edgePen.Dispose()

    # Twinkling stars
    for ($s = 0; $s -lt 42; $s++) {
        $sx = ($rng.NextDouble() * 0.94 + 0.03) * $w
        $sy = ($rng.NextDouble() * 0.88 + 0.05) * $h
        $tw = 0.45 + 0.55 * [Math]::Sin(($phase * 2.0 + $s * 0.21) * [Math]::PI * 2.0)
        $alpha = [int][Math]::Max(35, [Math]::Min(245, $tw * 235))
        $rad = [float](1.6 + ($s % 3) * 1.1)
        $starBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb($alpha, 255, 244, 224))
        $g.FillEllipse($starBrush, [float]($sx - $rad), [float]($sy - $rad), [float]($rad * 2), [float]($rad * 2))
        $starBrush.Dispose()
    }

    $g.Dispose()
    $bmp.Save($outPath, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
}

Draw-StarPrismFrame -outPath $StaticPng -w 2560 -h 1440 -phase 0.15
Draw-StarPrismFrame -outPath $PreviewPng -w 640 -h 360 -phase 0.15

$totalFrames = 48
for ($f = 0; $f -lt $totalFrames; $f++) {
    $p = [double]$f / [double]$totalFrames
    $frameFile = Join-Path $FramesDir ("frame_{0:D3}.png" -f $f)
    Draw-StarPrismFrame -outPath $frameFile -w 1280 -h 720 -phase $p
}
"""


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    dyn_webp = os.path.join(OUT_DIR, "dynamic.webp")
    sta_webp = os.path.join(OUT_DIR, "static.webp")
    prv_png = os.path.join(OUT_DIR, "preview.png")

    with tempfile.TemporaryDirectory(prefix="sp_wp_gen_") as tmp:
        ps_file = os.path.join(tmp, "render.ps1")
        static_png = os.path.join(tmp, "static_2k.png")
        frames_dir = os.path.join(tmp, "frames")
        os.makedirs(frames_dir, exist_ok=True)

        with open(ps_file, "w", encoding="utf-8") as f:
            f.write(PS_RENDER_SCRIPT)

        subprocess.run(
            [
                "powershell.exe",
                "-NoProfile",
                "-ExecutionPolicy",
                "Bypass",
                "-File",
                ps_file,
                "-FramesDir",
                frames_dir,
                "-StaticPng",
                static_png,
                "-PreviewPng",
                prv_png,
            ],
            check=True,
        )

        # Encode 2K static.webp (<= 4 MiB)
        subprocess.run(
            [
                "ffmpeg",
                "-y",
                "-hide_banner",
                "-loglevel",
                "error",
                "-i",
                static_png,
                "-c:v",
                "libwebp",
                "-quality",
                "86",
                sta_webp,
            ],
            check=True,
        )

        # Encode seamless looping dynamic.webp (<= 4 MiB)
        subprocess.run(
            [
                "ffmpeg",
                "-y",
                "-hide_banner",
                "-loglevel",
                "error",
                "-framerate",
                "24",
                "-i",
                os.path.join(frames_dir, "frame_%03d.png"),
                "-c:v",
                "libwebp_anim",
                "-loop",
                "0",
                "-an",
                "-quality",
                "75",
                "-compression_level",
                "4",
                dyn_webp,
            ],
            check=True,
        )

    print("Generated default Star Prism wallpapers:", dyn_webp, sta_webp, prv_png)


if __name__ == "__main__":
    main()
