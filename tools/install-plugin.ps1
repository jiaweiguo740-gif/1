$ErrorActionPreference = 'Stop'

$suiteRoot = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$buildScript = Join-Path $suiteRoot 'tools\build-pet.ps1'
$genWpScript = Join-Path $suiteRoot 'tools\generate-default-wallpapers.py'

# 1. Ensure StarPrismPet.exe is built
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File $buildScript
if ($LASTEXITCODE -ne 0) { throw "Pet build failed." }

# 2. Ensure default dynamic.webp & static.webp exist
$dynWebp = Join-Path $suiteRoot 'wallpapers\star-prism\dynamic.webp'
$staWebp = Join-Path $suiteRoot 'wallpapers\star-prism\static.webp'
if (-not (Test-Path $dynWebp) -or -not (Test-Path $staWebp)) {
    & python $genWpScript
    if ($LASTEXITCODE -ne 0) { throw "Default wallpaper generation failed." }
}

# 3. Deploy plugin-template to ~/.gemini/config/plugins/star-prism-theme
$pluginsRoot = Join-Path $env:USERPROFILE '.gemini\config\plugins'
$targetDir   = Join-Path $pluginsRoot 'star-prism-theme'
$templateDir = Join-Path $suiteRoot 'plugin-template'

New-Item -ItemType Directory -Force -Path $targetDir | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $targetDir 'assets') | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $targetDir 'themes') | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $targetDir 'hooks') | Out-Null

Copy-Item -Path (Join-Path $templateDir 'plugin.json') -Destination (Join-Path $targetDir 'plugin.json') -Force
Copy-Item -Path (Join-Path $templateDir 'assets\*') -Destination (Join-Path $targetDir 'assets') -Force
Copy-Item -Path (Join-Path $templateDir 'themes\*.json') -Destination (Join-Path $targetDir 'themes') -Force
Copy-Item -Path (Join-Path $templateDir 'hooks\pet-bridge.mjs') -Destination (Join-Path $targetDir 'hooks\pet-bridge.mjs') -Force

# Copy default dynamic.webp & static.webp into plugin assets and wire star-prism-dark/crystal to dynamic.webp!
Copy-Item -Path $dynWebp -Destination (Join-Path $targetDir 'assets\active-star-prism-dynamic-home.webp') -Force
Copy-Item -Path $staWebp -Destination (Join-Path $targetDir 'assets\active-star-prism-static-home.webp') -Force

# 4. Resolve exact node.exe path for hooks.json so cmd /c never misses PATH
$nodeCmd = Get-Command node -ErrorAction Stop
$nodeExe = $nodeCmd.Source

$finalizeScript = Join-Path $suiteRoot 'tools\finalize-install.mjs'
& node $finalizeScript (Join-Path $templateDir 'hooks.json') (Join-Path $targetDir 'hooks.json') $nodeExe $targetDir
if ($LASTEXITCODE -ne 0) { throw "Failed writing installed hooks.json" }

Write-Host "Installed official plugin to: $targetDir"
Write-Host "Open customization://star-prism-theme in Antigravity and click Apply under Themes!"
