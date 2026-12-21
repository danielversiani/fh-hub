# Makes the photo DualSense's pictures for the app (app/src/ForzaPaddock.App/Pad/Art/) from the owner's HTML
# overlay, with what ships with Windows (Windows PowerShell 5.1 and its C# compiler; no Python or packages):
#   powershell -ExecutionPolicy Bypass -File tools/pad-art/convert.ps1 -Html "<folder>\PS5 Overlay Standalone v9.html"
# -Out picks another folder (to compare before replacing); -Quality the JPEG's quality (94 by default: 2x zoomed crops show
# no difference from the PNG; PSNR 45.5 dB where the photo shows, about 0.86 MB for the seven pictures).
# The same HTML and quality give the same files. See PadArtConvert.cs for what it does.
param(
    [Parameter(Mandatory = $true)][string]$Html,
    [string]$Out = '',
    [int]$Quality = 94
)
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
if ($Out -eq '') { $Out = Join-Path $here '..\..\app\src\ForzaPaddock.App\Pad\Art' }
$Out = [System.IO.Path]::GetFullPath($Out)
$Html = [System.IO.Path]::GetFullPath($Html)
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition (Get-Content -Raw -Encoding UTF8 (Join-Path $here 'PadArtConvert.cs'))
[PadArtConvert]::Run($Html, $Out, $Quality)
Write-Host "Written to $Out"
