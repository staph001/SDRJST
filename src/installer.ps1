$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
try { [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12 } catch { }

$AppName   = 'SDR Template Jan Staphorst'
$AppVer    = '1.0.1.3'
$ExeName   = 'SdrTwente.exe'
$Dest      = Join-Path $env:LOCALAPPDATA 'Programs\SdrTwente'
$Tmp       = Join-Path $env:TEMP ('SdrTwente_install_' + [guid]::NewGuid().ToString('N'))
$LogFile   = Join-Path $env:TEMP 'SdrTwente_installatie.log'
$WV2Ver    = '1.0.2903.40'

function Stap($t)  { Write-Host ''; Write-Host ('>> ' + $t) -ForegroundColor Cyan }
function Ok($t)    { Write-Host ('   OK: ' + $t) -ForegroundColor Green }
function Info($t)  { Write-Host ('   ' + $t) }

function Download($url, $file) {
    Info ('Downloaden: ' + $url)
    $wc = New-Object Net.WebClient
    $wc.Headers.Add('User-Agent', 'SdrTwente-Installer')
    $wc.DownloadFile($url, $file)
}

function Test-WebView2 {
    $guid = '{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}'
    $keys = @(
        "HKLM:\SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate\Clients\$guid",
        "HKLM:\SOFTWARE\Microsoft\EdgeUpdate\Clients\$guid",
        "HKCU:\Software\Microsoft\EdgeUpdate\Clients\$guid"
    )
    foreach ($k in $keys) {
        try {
            $pv = (Get-ItemProperty -Path $k -Name pv -ErrorAction Stop).pv
            if ($pv -and $pv -ne '0.0.0.0') { return $pv }
        } catch { }
    }
    return $null
}

function Get-NetRelease {
    try {
        return (Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full' -Name Release -ErrorAction Stop).Release
    } catch { return 0 }
}

Start-Transcript -Path $LogFile -Force | Out-Null
try {
    Write-Host '=============================================' -ForegroundColor Yellow
    Write-Host ('   ' + $AppName + ' ' + $AppVer + '  -  installatie') -ForegroundColor Yellow
    Write-Host '=============================================' -ForegroundColor Yellow
    Write-Host ('Installatiemap: ' + $Dest)

    New-Item -ItemType Directory -Force -Path $Tmp  | Out-Null

    # Draaiende versie afsluiten (bij herinstallatie)
    Get-Process -Name 'SdrTwente' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 500
    New-Item -ItemType Directory -Force -Path $Dest | Out-Null

    # ------------------------------------------------------------------
    Stap 'Stap 1/5: .NET Framework 4.8 controleren'
    $rel = Get-NetRelease
    if ($rel -ge 461808) {
        Ok ".NET Framework is aanwezig (release $rel)."
    } else {
        Info '.NET Framework 4.8 ontbreekt en wordt nu geinstalleerd (vraagt om beheerdersrechten)...'
        $ndp = Join-Path $Tmp 'ndp48-web.exe'
        Download 'https://go.microsoft.com/fwlink/?LinkId=2085155' $ndp
        $p = Start-Process -FilePath $ndp -ArgumentList '/q','/norestart' -Verb RunAs -Wait -PassThru
        if ((Get-NetRelease) -lt 461808) {
            throw ".NET Framework 4.8 kon niet worden geinstalleerd (code $($p.ExitCode)). Herstart de pc en probeer opnieuw."
        }
        Ok '.NET Framework 4.8 geinstalleerd.'
    }

    # ------------------------------------------------------------------
    Stap 'Stap 2/5: Microsoft Edge WebView2 Runtime controleren'
    $wv = Test-WebView2
    if ($wv) {
        Ok "WebView2 Runtime is aanwezig (versie $wv)."
    } else {
        Info 'WebView2 Runtime ontbreekt en wordt nu geinstalleerd...'
        $boot = Join-Path $Tmp 'MicrosoftEdgeWebview2Setup.exe'
        Download 'https://go.microsoft.com/fwlink/p/?LinkId=2124703' $boot
        $p = Start-Process -FilePath $boot -ArgumentList '/silent','/install' -Wait -PassThru
        Start-Sleep -Seconds 2
        $wv = Test-WebView2
        if (-not $wv) {
            Info 'Opnieuw proberen met beheerdersrechten...'
            $p = Start-Process -FilePath $boot -ArgumentList '/silent','/install' -Verb RunAs -Wait -PassThru
            Start-Sleep -Seconds 2
            $wv = Test-WebView2
        }
        if (-not $wv) { throw "WebView2 Runtime kon niet worden geinstalleerd (code $($p.ExitCode))." }
        Ok "WebView2 Runtime geinstalleerd (versie $wv)."
    }

    # ------------------------------------------------------------------
    Stap 'Stap 3/5: WebView2-bibliotheken ophalen'
    $nupkg = Join-Path $Tmp 'webview2.zip'
    try {
        Download ("https://www.nuget.org/api/v2/package/Microsoft.Web.WebView2/$WV2Ver") $nupkg
    } catch {
        Info 'Vaste versie niet gelukt, nieuwste versie proberen...'
        Download 'https://www.nuget.org/api/v2/package/Microsoft.Web.WebView2' $nupkg
    }
    $pkgDir = Join-Path $Tmp 'webview2'
    Expand-Archive -Path $nupkg -DestinationPath $pkgDir -Force

    $libDir = Get-ChildItem -Path (Join-Path $pkgDir 'lib') -Directory |
              Where-Object { $_.Name -like 'net4*' } | Sort-Object Name -Descending | Select-Object -First 1
    if (-not $libDir) { throw 'WebView2-pakket bevat geen .NET Framework-bibliotheken.' }
    foreach ($dll in 'Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.WinForms.dll') {
        Copy-Item -Path (Join-Path $libDir.FullName $dll) -Destination $Dest -Force
    }

    # WebView2Loader.dll voor alle architecturen + de juiste naast de exe
    $arch = 'win-x64'
    if ($env:PROCESSOR_ARCHITECTURE -eq 'ARM64' -or $env:PROCESSOR_ARCHITEW6432 -eq 'ARM64') { $arch = 'win-arm64' }
    elseif (-not [Environment]::Is64BitOperatingSystem) { $arch = 'win-x86' }
    foreach ($a in 'win-x64','win-x86','win-arm64') {
        $src = Join-Path $pkgDir "runtimes\$a\native\WebView2Loader.dll"
        if (Test-Path $src) {
            $dst = Join-Path $Dest "runtimes\$a\native"
            New-Item -ItemType Directory -Force -Path $dst | Out-Null
            Copy-Item $src $dst -Force
            $short = $a.Substring(4)
            New-Item -ItemType Directory -Force -Path (Join-Path $Dest $short) | Out-Null
            Copy-Item $src (Join-Path $Dest $short) -Force
        }
    }
    Copy-Item (Join-Path $pkgDir "runtimes\$arch\native\WebView2Loader.dll") $Dest -Force
    Get-ChildItem $Dest -Recurse -File | Unblock-File -ErrorAction SilentlyContinue
    Ok "Bibliotheken geplaatst ($($libDir.Name), $arch)."

    # MP3-encoder (lamejs) en hulpscript voor waterval/squelch/opname
    [IO.File]::WriteAllText((Join-Path $Dest 'sdr-helpers.js'), $HelpersJs, (New-Object Text.UTF8Encoding($false)))
    [IO.File]::WriteAllText((Join-Path $Dest 'sstv.js'), $SstvJs, (New-Object Text.UTF8Encoding($false)))
    [IO.File]::WriteAllText((Join-Path $Dest 'sstv.html'), $SstvHtml, (New-Object Text.UTF8Encoding($false)))
    [IO.File]::WriteAllText((Join-Path $Dest 'ftx.js'), $FtxJs, (New-Object Text.UTF8Encoding($false)))
    [IO.File]::WriteAllText((Join-Path $Dest 'ft8.html'), $Ft8Html, (New-Object Text.UTF8Encoding($false)))
    [IO.File]::WriteAllText((Join-Path $Dest 'cw.js'), $CwJs, (New-Object Text.UTF8Encoding($false)))
    [IO.File]::WriteAllText((Join-Path $Dest 'cw.html'), $CwHtml, (New-Object Text.UTF8Encoding($false)))
    [IO.File]::WriteAllText((Join-Path $Dest 'rtty.js'), $RttyJs, (New-Object Text.UTF8Encoding($false)))
    [IO.File]::WriteAllText((Join-Path $Dest 'rtty.html'), $RttyHtml, (New-Object Text.UTF8Encoding($false)))
    [IO.File]::WriteAllText((Join-Path $Dest 'fax.js'), $FaxJs, (New-Object Text.UTF8Encoding($false)))
    [IO.File]::WriteAllText((Join-Path $Dest 'fax.html'), $FaxHtml, (New-Object Text.UTF8Encoding($false)))
    [IO.File]::WriteAllText((Join-Path $Dest 'usb-sdr.html'), $UsbHtml, (New-Object Text.UTF8Encoding($false)))

    # Driver voor de USB-dongel (RTL-SDR Blog V3/V4): rtlsdr.dll uit de release van RTL-SDR Blog.
    # Lukt dit niet, dan werkt de ontvangst via WebSDR gewoon; alleen de USB-dongel dan niet.
    try {
        $rz = Join-Path $Tmp 'rtlsdr-blog.zip'
        Download 'https://github.com/rtlsdrblog/rtl-sdr-blog/releases/latest/download/Release.zip' $rz
        $rd = Join-Path $Tmp 'rtlsdr-blog'
        Expand-Archive -Path $rz -DestinationPath $rd -Force
        $sub = 'x86'
        if ([Environment]::Is64BitOperatingSystem) { $sub = 'x64' }
        $rdll = Get-ChildItem -Path $rd -Recurse -Filter 'rtlsdr.dll' | Where-Object { $_.Directory.Name -eq $sub } | Select-Object -First 1
        if (-not $rdll) { throw 'rtlsdr.dll niet gevonden in het pakket' }
        Copy-Item $rdll.FullName (Join-Path $Dest 'rtlsdr.dll') -Force
        Unblock-File (Join-Path $Dest 'rtlsdr.dll') -ErrorAction SilentlyContinue
        Ok "Driver voor de USB-dongel geplaatst (RTL-SDR Blog, $sub)."
    } catch {
        Write-Host ('   LET OP: de driver voor de USB-dongel kon niet worden gedownload (' + $_.Exception.Message + '). Ontvangst via WebSDR werkt gewoon.') -ForegroundColor Yellow
    }
    $lameOk = $false
    foreach ($u in 'https://cdn.jsdelivr.net/npm/lamejs@1.2.1/lame.min.js', 'https://unpkg.com/lamejs@1.2.1/lame.min.js') {
        try {
            Download $u (Join-Path $Dest 'lame.min.js')
            if ((Get-Item (Join-Path $Dest 'lame.min.js')).Length -gt 50000) { $lameOk = $true; break }
        } catch { Info ('Niet gelukt: ' + $_.Exception.Message) }
    }
    if ($lameOk) { Ok 'MP3-encoder geplaatst.' }
    else {
        Remove-Item (Join-Path $Dest 'lame.min.js') -Force -ErrorAction SilentlyContinue
        Write-Host '   LET OP: MP3-encoder kon niet worden gedownload; opnamen worden als WAV opgeslagen.' -ForegroundColor Yellow
    }

    # ------------------------------------------------------------------
    Stap 'Stap 4/5: Programma bouwen'
    $srcDir = Join-Path $Dest 'bron'
    New-Item -ItemType Directory -Force -Path $srcDir | Out-Null
    $csFile  = Join-Path $srcDir 'SdrTwente.cs'
    $icoFile = Join-Path $Dest 'sdr.ico'
    [IO.File]::WriteAllText($csFile, $CsSource, (New-Object Text.UTF8Encoding($true)))
    [IO.File]::WriteAllBytes($icoFile, [Convert]::FromBase64String($IconB64))

    $fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
    if (-not (Test-Path (Join-Path $fw 'csc.exe'))) { $fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319' }
    $csc = Join-Path $fw 'csc.exe'
    if (-not (Test-Path $csc)) { throw 'De ingebouwde C#-compiler (csc.exe) is niet gevonden.' }

    $exe = Join-Path $Dest $ExeName
    $baseArgs = @(
        '/nologo', '/target:winexe', '/optimize+', '/platform:anycpu',
        "/out:$exe", "/win32icon:$icoFile",
        '/r:System.dll', '/r:System.Core.dll', '/r:System.Drawing.dll',
        '/r:System.Windows.Forms.dll', '/r:System.Web.Extensions.dll',
        '/r:System.Xml.dll', '/r:System.Xml.Linq.dll', '/r:Microsoft.VisualBasic.dll',
        ('/r:' + (Join-Path $Dest 'Microsoft.Web.WebView2.Core.dll')),
        ('/r:' + (Join-Path $Dest 'Microsoft.Web.WebView2.WinForms.dll'))
    )

    $ErrorActionPreference = 'Continue'
    $out = & $csc @baseArgs $csFile 2>&1
    if ($LASTEXITCODE -ne 0) {
        Info 'Eerste poging mislukt, opnieuw met extra verwijzingen...'
        $extra = @()
        foreach ($f in 'System.Runtime.dll','netstandard.dll','System.Threading.Tasks.dll') {
            $pth = Join-Path $fw $f
            if (Test-Path $pth) { $extra += ('/r:' + $pth) }
            $pth2 = Join-Path $fw ('WPF\' + $f)
            if (Test-Path $pth2) { $extra += ('/r:' + $pth2) }
        }
        $out = & $csc @baseArgs @extra $csFile 2>&1
    }
    $ErrorActionPreference = 'Stop'
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path $exe)) {
        $out | ForEach-Object { Write-Host $_ -ForegroundColor Red }
        throw 'Bouwen van het programma is mislukt (zie de meldingen hierboven).'
    }
    Ok "Gebouwd: $exe"

    # ------------------------------------------------------------------
    Stap 'Stap 5/5: Snelkoppelingen en verwijderprogramma'
    $shell = New-Object -ComObject WScript.Shell
    $desktop = [Environment]::GetFolderPath('Desktop')
    $startm  = [Environment]::GetFolderPath('Programs')
    foreach ($old in (Join-Path $desktop 'SDR Twente.lnk'), (Join-Path $startm 'SDR Twente.lnk'), (Join-Path $desktop 'SDR Twente Template Jan Staphorst.lnk'), (Join-Path $startm 'SDR Twente Template Jan Staphorst.lnk')) {
        Remove-Item -LiteralPath $old -Force -ErrorAction SilentlyContinue
    }
    $lnks = @((Join-Path $desktop "$AppName.lnk"), (Join-Path $startm "$AppName.lnk"))
    foreach ($l in $lnks) {
        $sc = $shell.CreateShortcut($l)
        $sc.TargetPath       = $exe
        $sc.WorkingDirectory = $Dest
        $sc.IconLocation     = "$icoFile,0"
        $sc.Description      = "$AppName $AppVer - WebSDR Universiteit Twente"
        $sc.Save()
    }
    Ok "Snelkoppeling op het bureaublad: $($lnks[0])"
    Ok "Snelkoppeling in het Startmenu: $($lnks[1])"

    # Verwijderprogramma
    $unPs = Join-Path $Dest 'verwijder.ps1'
    $unScript = @"
Get-Process -Name 'SdrTwente' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 500
Remove-Item -LiteralPath '$($lnks[0])' -Force -ErrorAction SilentlyContinue
Remove-Item -LiteralPath '$($lnks[1])' -Force -ErrorAction SilentlyContinue
Remove-Item -LiteralPath 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\SdrTwente' -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item -LiteralPath (Join-Path `$env:LOCALAPPDATA 'SdrTwente\WebView2') -Recurse -Force -ErrorAction SilentlyContinue
Set-Location `$env:TEMP
Start-Process -FilePath 'cmd.exe' -ArgumentList '/c timeout /t 2 >nul & rmdir /s /q "$Dest"' -WindowStyle Hidden
Add-Type -AssemblyName System.Windows.Forms
[System.Windows.Forms.MessageBox]::Show('$AppName is verwijderd. Je logboek en geheugenplaatsen zijn bewaard in ' + (Join-Path `$env:LOCALAPPDATA 'SdrTwente'), '$AppName') | Out-Null
"@
    [IO.File]::WriteAllText($unPs, $unScript)
    $unCmd = "powershell.exe -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File `"$unPs`""

    $reg = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\SdrTwente'
    New-Item -Path $reg -Force | Out-Null
    Set-ItemProperty -Path $reg -Name DisplayName     -Value $AppName
    Set-ItemProperty -Path $reg -Name DisplayVersion  -Value $AppVer
    Set-ItemProperty -Path $reg -Name Publisher       -Value 'Jan Staphorst'
    Set-ItemProperty -Path $reg -Name DisplayIcon     -Value $icoFile
    Set-ItemProperty -Path $reg -Name InstallLocation -Value $Dest
    Set-ItemProperty -Path $reg -Name UninstallString -Value $unCmd
    Set-ItemProperty -Path $reg -Name NoModify -Value 1 -Type DWord
    Set-ItemProperty -Path $reg -Name NoRepair -Value 1 -Type DWord
    Ok 'Verwijderen kan via Windows Instellingen > Apps.'

    Remove-Item -LiteralPath $Tmp -Recurse -Force -ErrorAction SilentlyContinue

    Write-Host ''
    Write-Host '=============================================' -ForegroundColor Green
    Write-Host '   Installatie voltooid!' -ForegroundColor Green
    Write-Host '=============================================' -ForegroundColor Green
    Write-Host 'Het programma wordt nu gestart.'
    Start-Process -FilePath $exe -WorkingDirectory $Dest
    Stop-Transcript | Out-Null
    Start-Sleep -Seconds 4
}
catch {
    Write-Host ''
    Write-Host ('FOUT: ' + $_.Exception.Message) -ForegroundColor Red
    Write-Host ''
    Write-Host "Een logbestand staat in: $LogFile"
    Write-Host 'Stuur de tekst hierboven (of het logbestand) door als je hulp nodig hebt.'
    try { Stop-Transcript | Out-Null } catch { }
    Write-Host ''
    Read-Host 'Druk op Enter om af te sluiten'
}
