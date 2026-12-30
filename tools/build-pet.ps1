$ErrorActionPreference = 'Stop'

$mtx = New-Object System.Threading.Mutex($false, 'Local\StarPrismPetBuildLock')
$acquired = $mtx.WaitOne(25000)
try {
    $suiteRoot = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
    $binDir    = Join-Path $suiteRoot 'bin'
    $rigDst    = Join-Path $suiteRoot 'assets\default-rig'
    $rigSrc    = Join-Path (Split-Path -Parent $suiteRoot) 'gemini-pet\assets'

    New-Item -ItemType Directory -Force -Path $binDir | Out-Null
    New-Item -ItemType Directory -Force -Path $rigDst | Out-Null

    if (Test-Path $rigSrc) {
        Get-ChildItem -Path $rigSrc -Filter '*.png' | ForEach-Object {
            $dstFile = Join-Path $rigDst $_.Name
            if (-not (Test-Path $dstFile)) {
                Copy-Item -Path $_.FullName -Destination $dstFile -Force
            }
        }
    }

    $srcItems = Get-ChildItem -Path (Join-Path $suiteRoot 'src\pet') -Filter '*.cs' | Sort-Object Name
    $outExe   = Join-Path $binDir 'StarPrismPet.exe'

    $needsBuild = -not (Test-Path $outExe)
    if (-not $needsBuild) {
        $exeTime = (Get-Item $outExe).LastWriteTimeUtc
        foreach ($s in $srcItems) {
            if ($s.LastWriteTimeUtc -gt $exeTime) {
                $needsBuild = $true
                break
            }
        }
    }

    if (-not $needsBuild) {
        Write-Host "Up-to-date: $outExe"
        exit 0
    }

    Get-Process -Name 'StarPrismPet' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 120

    $fwDir  = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
    $wpfDir = Join-Path $fwDir 'WPF'
    $csc    = Join-Path $fwDir 'csc.exe'

    if (-not (Test-Path $csc)) {
        throw "csc.exe not found at $csc"
    }

    $srcFiles = $srcItems | Select-Object -ExpandProperty FullName

    $cscArgs = @(
        '/nologo',
        '/target:winexe',
        '/optimize+',
        "/out:$outExe",
        '/r:System.dll',
        '/r:System.Core.dll',
        '/r:System.Drawing.dll',
        '/r:System.Windows.Forms.dll',
        "/r:$(Join-Path $fwDir 'System.Web.Extensions.dll')",
        "/r:$(Join-Path $fwDir 'System.Xaml.dll')",
        "/r:$(Join-Path $wpfDir 'PresentationFramework.dll')",
        "/r:$(Join-Path $wpfDir 'PresentationCore.dll')",
        "/r:$(Join-Path $wpfDir 'WindowsBase.dll')"
    ) + $srcFiles

    & $csc @cscArgs
    if ($LASTEXITCODE -ne 0) {
        throw "csc.exe failed with exit code $LASTEXITCODE"
    }

    Write-Host "Built $outExe successfully."
}
finally {
    if ($acquired) {
        $mtx.ReleaseMutex()
    }
    $mtx.Dispose()
}
