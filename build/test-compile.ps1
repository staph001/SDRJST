# Proefbouw: compileert src/SdrTwente.cs op dezelfde manier als de installer doet.
# Zo zie je op GitHub meteen of de code foutloos bouwt, voordat iemand het installeert.
param([string]$Src = 'src', [string]$Out = 'dist\proefbouw')

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12

New-Item -ItemType Directory -Force -Path $Out | Out-Null
$Out = (Resolve-Path $Out).Path
$tmp = Join-Path $env:RUNNER_TEMP ('wv2_' + [guid]::NewGuid().ToString('N'))
if (-not $env:RUNNER_TEMP) { $tmp = Join-Path $env:TEMP ('wv2_' + [guid]::NewGuid().ToString('N')) }
New-Item -ItemType Directory -Force -Path $tmp | Out-Null

# Zelfde WebView2-versie als in installer.ps1
$wv2Ver = ([regex]::Match((Get-Content (Join-Path $Src 'installer.ps1') -Raw), "\`$WV2Ver\s*=\s*'([^']+)'")).Groups[1].Value
Write-Host "WebView2 NuGet-pakket $wv2Ver ophalen"
$nupkg = Join-Path $tmp 'webview2.zip'
Invoke-WebRequest -Uri "https://www.nuget.org/api/v2/package/Microsoft.Web.WebView2/$wv2Ver" -OutFile $nupkg -UseBasicParsing
Expand-Archive -Path $nupkg -DestinationPath (Join-Path $tmp 'pkg') -Force
$lib = Get-ChildItem -Path (Join-Path $tmp 'pkg\lib') -Directory | Where-Object { $_.Name -like 'net4*' } | Sort-Object Name -Descending | Select-Object -First 1
foreach ($dll in 'Microsoft.Web.WebView2.Core.dll', 'Microsoft.Web.WebView2.WinForms.dll') {
    Copy-Item (Join-Path $lib.FullName $dll) $Out -Force
}

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
$exe = Join-Path $Out 'SdrTwente.exe'
$cscArgs = @(
    '/nologo', '/target:winexe', '/optimize+', '/platform:anycpu', '/warnaserror-',
    "/out:$exe", ('/win32icon:' + (Join-Path $Src 'sdr.ico')),
    '/r:System.dll', '/r:System.Core.dll', '/r:System.Drawing.dll',
    '/r:System.Windows.Forms.dll', '/r:System.Web.Extensions.dll',
    '/r:System.Xml.dll', '/r:System.Xml.Linq.dll', '/r:Microsoft.VisualBasic.dll',
    ('/r:' + (Join-Path $Out 'Microsoft.Web.WebView2.Core.dll')),
    ('/r:' + (Join-Path $Out 'Microsoft.Web.WebView2.WinForms.dll')),
    (Join-Path $Src 'SdrTwente.cs')
)
Write-Host "Compileren met $csc"
$ErrorActionPreference = 'Continue'
& $csc @cscArgs 2>&1 | ForEach-Object { Write-Host $_ }
$code = $LASTEXITCODE
$ErrorActionPreference = 'Stop'
if ($code -ne 0 -or -not (Test-Path $exe)) { throw "Compileren mislukt (code $code)." }
Write-Host "Gelukt: $exe ($((Get-Item $exe).Length) bytes)"
