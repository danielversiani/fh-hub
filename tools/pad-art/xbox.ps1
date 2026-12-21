# Makes the photo Xbox looks' pictures for the app (app/src/ForzaPaddock.App/Pad/Art/xbox-*.jpg and xbox-*-alpha.png)
# from the two Xbox Elite Series 2 product photos (sources in app/THIRD_PARTY_NOTICES.md), with what ships with Windows
# (Windows PowerShell 5.1 and its C# compiler; no Python or packages):
#   powershell -ExecutionPolicy Bypass -File tools/pad-art/xbox.ps1 -Black "<folder>\xbox-black.jpg" -White "<folder>\xbox-white.jpg"
# -Out picks another folder (to compare before replacing); -Quality the JPEG's quality (92 by default); -BlackWidth the
# black one's width after the crop (1600 px by default: enough for a box as tall as a 1080p screen); -Preview a folder for
# the cut-outs over grey, white and near-black, to look at. The same photos and options give the same files: the
# calibration (app/src/ForzaPaddock.Core/Pad/XboxPhoto.cs) is measured on them. See XboxArtConvert.cs for what it does.
param(
    [Parameter(Mandatory = $true)][string]$Black,
    [Parameter(Mandatory = $true)][string]$White,
    [string]$Out = '',
    [int]$Quality = 92,
    [int]$BlackWidth = 1600,
    [string]$Preview = ''
)
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
if ($Out -eq '') { $Out = Join-Path $here '..\..\app\src\ForzaPaddock.App\Pad\Art' }
$Out = [System.IO.Path]::GetFullPath($Out)
$Black = [System.IO.Path]::GetFullPath($Black)
$White = [System.IO.Path]::GetFullPath($White)
if ($Preview -ne '') {
    $Preview = [System.IO.Path]::GetFullPath($Preview)
    New-Item -ItemType Directory -Force $Preview | Out-Null
}
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition (Get-Content -Raw -Encoding UTF8 (Join-Path $here 'XboxArtConvert.cs'))
[XboxArtConvert]::Run($Black, $White, $Out, $Quality, $BlackWidth, $Preview)
Write-Host "Written to $Out"
