$ErrorActionPreference = 'Stop'

Get-Process -Name 'StarPrismPet' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue

$targetPlugin = Join-Path $env:USERPROFILE '.gemini\config\plugins\star-prism-theme'
if (Test-Path $targetPlugin) {
    Remove-Item -Recurse -Force -Path $targetPlugin
    Write-Host "Removed plugin: $targetPlugin"
}

$runtimeDir = Join-Path $env:LOCALAPPDATA 'StarPrismSuite'
if (Test-Path $runtimeDir) {
    Remove-Item -Recurse -Force -Path $runtimeDir
    Write-Host "Removed runtime state: $runtimeDir"
}

Write-Host "Uninstalled Star Prism Suite cleanly (your original assets in wallpapers/ and actions/custom/ were preserved)."
