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

# Taal van de meldingen: eerdere keuze in het programma (taal.txt), anders de taal van Windows
$IsNl = @('nl','fy') -contains (Get-UICulture).TwoLetterISOLanguageName
try {
    $taalFile = Join-Path $env:LOCALAPPDATA 'SdrTwente\taal.txt'
    if (Test-Path $taalFile) {
        $taal = ([IO.File]::ReadAllText($taalFile)).Trim().ToLowerInvariant()
        if ($taal -eq 'nl') { $IsNl = $true } elseif ($taal -eq 'en') { $IsNl = $false }
    }
} catch { }
function T($nl, $en) { if ($IsNl) { return $nl } else { return $en } }

function Stap($t)  { Write-Host ''; Write-Host ('>> ' + $t) -ForegroundColor Cyan }
function Ok($t)    { Write-Host ('   OK: ' + $t) -ForegroundColor Green }
function Info($t)  { Write-Host ('   ' + $t) }

function Download($url, $file) {
    Info ((T 'Downloaden: ' 'Downloading: ') + $url)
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
    Write-Host ('   ' + $AppName + ' ' + $AppVer + (T '  -  installatie' '  -  installation')) -ForegroundColor Yellow
    Write-Host '=============================================' -ForegroundColor Yellow
    Write-Host ((T 'Installatiemap: ' 'Installation folder: ') + $Dest)

    New-Item -ItemType Directory -Force -Path $Tmp  | Out-Null

    # Draaiende versie afsluiten (bij herinstallatie)
    Get-Process -Name 'SdrTwente' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 500
    New-Item -ItemType Directory -Force -Path $Dest | Out-Null

    # ------------------------------------------------------------------
    Stap (T 'Stap 1/5: .NET Framework 4.8 controleren' 'Step 1/5: Checking .NET Framework 4.8')
    $rel = Get-NetRelease
    if ($rel -ge 461808) {
        Ok (T ".NET Framework is aanwezig (release $rel)." ".NET Framework is present (release $rel).")
    } else {
        Info (T '.NET Framework 4.8 ontbreekt en wordt nu geinstalleerd (vraagt om beheerdersrechten)...' '.NET Framework 4.8 is missing and will now be installed (asks for administrator rights)...')
        $ndp = Join-Path $Tmp 'ndp48-web.exe'
        Download 'https://go.microsoft.com/fwlink/?LinkId=2085155' $ndp
        $p = Start-Process -FilePath $ndp -ArgumentList '/q','/norestart' -Verb RunAs -Wait -PassThru
        if ((Get-NetRelease) -lt 461808) {
            throw (T ".NET Framework 4.8 kon niet worden geinstalleerd (code $($p.ExitCode)). Herstart de pc en probeer opnieuw." ".NET Framework 4.8 could not be installed (code $($p.ExitCode)). Restart the PC and try again.")
        }
        Ok (T '.NET Framework 4.8 geinstalleerd.' '.NET Framework 4.8 installed.')
    }

    # ------------------------------------------------------------------
    Stap (T 'Stap 2/5: Microsoft Edge WebView2 Runtime controleren' 'Step 2/5: Checking Microsoft Edge WebView2 Runtime')
    $wv = Test-WebView2
    if ($wv) {
        Ok (T "WebView2 Runtime is aanwezig (versie $wv)." "WebView2 Runtime is present (version $wv).")
    } else {
        Info (T 'WebView2 Runtime ontbreekt en wordt nu geinstalleerd...' 'WebView2 Runtime is missing and will now be installed...')
        $boot = Join-Path $Tmp 'MicrosoftEdgeWebview2Setup.exe'
        Download 'https://go.microsoft.com/fwlink/p/?LinkId=2124703' $boot
        $p = Start-Process -FilePath $boot -ArgumentList '/silent','/install' -Wait -PassThru
        Start-Sleep -Seconds 2
        $wv = Test-WebView2
        if (-not $wv) {
            Info (T 'Opnieuw proberen met beheerdersrechten...' 'Trying again with administrator rights...')
            $p = Start-Process -FilePath $boot -ArgumentList '/silent','/install' -Verb RunAs -Wait -PassThru
            Start-Sleep -Seconds 2
            $wv = Test-WebView2
        }
        if (-not $wv) { throw (T "WebView2 Runtime kon niet worden geinstalleerd (code $($p.ExitCode))." "WebView2 Runtime could not be installed (code $($p.ExitCode)).") }
        Ok (T "WebView2 Runtime geinstalleerd (versie $wv)." "WebView2 Runtime installed (version $wv).")
    }

    # ------------------------------------------------------------------
    Stap (T 'Stap 3/5: WebView2-bibliotheken ophalen' 'Step 3/5: Downloading WebView2 libraries')
    $nupkg = Join-Path $Tmp 'webview2.zip'
    try {
        Download ("https://www.nuget.org/api/v2/package/Microsoft.Web.WebView2/$WV2Ver") $nupkg
    } catch {
        Info (T 'Vaste versie niet gelukt, nieuwste versie proberen...' 'Fixed version failed, trying the latest version...')
        Download 'https://www.nuget.org/api/v2/package/Microsoft.Web.WebView2' $nupkg
    }
    $pkgDir = Join-Path $Tmp 'webview2'
    Expand-Archive -Path $nupkg -DestinationPath $pkgDir -Force

    $libDir = Get-ChildItem -Path (Join-Path $pkgDir 'lib') -Directory |
              Where-Object { $_.Name -like 'net4*' } | Sort-Object Name -Descending | Select-Object -First 1
    if (-not $libDir) { throw (T 'WebView2-pakket bevat geen .NET Framework-bibliotheken.' 'WebView2 package contains no .NET Framework libraries.') }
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
    Ok (T "Bibliotheken geplaatst ($($libDir.Name), $arch)." "Libraries installed ($($libDir.Name), $arch).")

    # MP3-encoder (lamejs) en hulpscript voor waterval/squelch/opname
    [IO.File]::WriteAllText((Join-Path $Dest 'sdr-helpers.js'), $HelpersJs, (New-Object Text.UTF8Encoding($false)))
    [IO.File]::WriteAllText((Join-Path $Dest 'lang.js'), $LangJs, (New-Object Text.UTF8Encoding($false)))
    [IO.File]::WriteAllText((Join-Path $Dest 'sstv.js'), $SstvJs, (New-Object Text.UTF8Encoding($false)))
    [IO.File]::WriteAllText((Join-Path $Dest 'sstv.html'), $SstvHtml, (New-Object Text.UTF8Encoding($false)))
    [IO.File]::WriteAllText((Join-Path $Dest 'ftx.js'), $FtxJs, (New-Object Text.UTF8Encoding($false)))
    [IO.File]::WriteAllText((Join-Path $Dest 'ft8.html'), $Ft8Html, (New-Object Text.UTF8Encoding($false)))
    [IO.File]::WriteAllText((Join-Path $Dest 'cw.js'), $CwJs, (New-Object Text.UTF8Encoding($false)))
    [IO.File]::WriteAllText((Join-Path $Dest 'cw.html'), $CwHtml, (New-Object Text.UTF8Encoding($false)))
    [IO.File]::WriteAllText((Join-Path $Dest 'rtty.js'), $RttyJs, (New-Object Text.UTF8Encoding($false)))
    [IO.File]::WriteAllText((Join-Path $Dest 'rtty.html'), $RttyHtml, (New-Object Text.UTF8Encoding($false)))
    [IO.File]::WriteAllText((Join-Path $Dest 'packet.js'), $PacketJs, (New-Object Text.UTF8Encoding($false)))
    [IO.File]::WriteAllText((Join-Path $Dest 'packet.html'), $PacketHtml, (New-Object Text.UTF8Encoding($false)))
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
        if (-not $rdll) { throw (T 'rtlsdr.dll niet gevonden in het pakket' 'rtlsdr.dll not found in the package') }
        Copy-Item $rdll.FullName (Join-Path $Dest 'rtlsdr.dll') -Force
        Unblock-File (Join-Path $Dest 'rtlsdr.dll') -ErrorAction SilentlyContinue
        Ok (T "Driver voor de USB-dongel geplaatst (RTL-SDR Blog, $sub)." "Driver for the USB dongle installed (RTL-SDR Blog, $sub).")
    } catch {
        Write-Host ((T '   LET OP: de driver voor de USB-dongel kon niet worden gedownload (' '   NOTE: the driver for the USB dongle could not be downloaded (') + $_.Exception.Message + (T '). Ontvangst via WebSDR werkt gewoon.' '). Reception via WebSDR works normally.')) -ForegroundColor Yellow
    }
    $lameOk = $false
    foreach ($u in 'https://cdn.jsdelivr.net/npm/lamejs@1.2.1/lame.min.js', 'https://unpkg.com/lamejs@1.2.1/lame.min.js') {
        try {
            Download $u (Join-Path $Dest 'lame.min.js')
            if ((Get-Item (Join-Path $Dest 'lame.min.js')).Length -gt 50000) { $lameOk = $true; break }
        } catch { Info ((T 'Niet gelukt: ' 'Failed: ') + $_.Exception.Message) }
    }
    if ($lameOk) { Ok (T 'MP3-encoder geplaatst.' 'MP3 encoder installed.') }
    else {
        Remove-Item (Join-Path $Dest 'lame.min.js') -Force -ErrorAction SilentlyContinue
        Write-Host (T '   LET OP: MP3-encoder kon niet worden gedownload; opnamen worden als WAV opgeslagen.' '   NOTE: MP3 encoder could not be downloaded; recordings will be saved as WAV.') -ForegroundColor Yellow
    }

    # ------------------------------------------------------------------
    Stap (T 'Stap 4/5: Programma bouwen' 'Step 4/5: Building the program')
    $srcDir = Join-Path $Dest 'bron'
    New-Item -ItemType Directory -Force -Path $srcDir | Out-Null
    $csFile  = Join-Path $srcDir 'SdrTwente.cs'
    $icoFile = Join-Path $Dest 'sdr.ico'
    [IO.File]::WriteAllText($csFile, $CsSource, (New-Object Text.UTF8Encoding($true)))
    [IO.File]::WriteAllBytes($icoFile, [Convert]::FromBase64String($IconB64))

    $fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
    if (-not (Test-Path (Join-Path $fw 'csc.exe'))) { $fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319' }
    $csc = Join-Path $fw 'csc.exe'
    if (-not (Test-Path $csc)) { throw (T 'De ingebouwde C#-compiler (csc.exe) is niet gevonden.' 'The built-in C# compiler (csc.exe) was not found.') }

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
        Info (T 'Eerste poging mislukt, opnieuw met extra verwijzingen...' 'First attempt failed, trying again with extra references...')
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
        throw (T 'Bouwen van het programma is mislukt (zie de meldingen hierboven).' 'Building the program failed (see the messages above).')
    }
    Ok (T "Gebouwd: $exe" "Built: $exe")

    # ------------------------------------------------------------------
    Stap (T 'Stap 5/5: Snelkoppelingen en verwijderprogramma' 'Step 5/5: Shortcuts and uninstaller')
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
    Ok (T "Snelkoppeling op het bureaublad: $($lnks[0])" "Desktop shortcut: $($lnks[0])")
    Ok (T "Snelkoppeling in het Startmenu: $($lnks[1])" "Start menu shortcut: $($lnks[1])")

    # Verwijderprogramma
    $unPs = Join-Path $Dest 'verwijder.ps1'
    $unMsg = T 'is verwijderd. Je logboek en geheugenplaatsen zijn bewaard in ' 'has been uninstalled. Your logbook and memories have been kept in '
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
[System.Windows.Forms.MessageBox]::Show('$AppName $unMsg' + (Join-Path `$env:LOCALAPPDATA 'SdrTwente'), '$AppName') | Out-Null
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
    Ok (T 'Verwijderen kan via Windows Instellingen > Apps.' 'You can uninstall it via Windows Settings > Apps.')

    Remove-Item -LiteralPath $Tmp -Recurse -Force -ErrorAction SilentlyContinue

    Write-Host ''
    Write-Host '=============================================' -ForegroundColor Green
    Write-Host (T '   Installatie voltooid!' '   Installation complete!') -ForegroundColor Green
    Write-Host '=============================================' -ForegroundColor Green
    Write-Host (T 'Het programma wordt nu gestart.' 'The program will now start.')
    Start-Process -FilePath $exe -WorkingDirectory $Dest
    Stop-Transcript | Out-Null
    Start-Sleep -Seconds 4
}
catch {
    Write-Host ''
    Write-Host ((T 'FOUT: ' 'ERROR: ') + $_.Exception.Message) -ForegroundColor Red
    Write-Host ''
    Write-Host (T "Een logbestand staat in: $LogFile" "A log file is located at: $LogFile")
    Write-Host (T 'Stuur de tekst hierboven (of het logbestand) door als je hulp nodig hebt.' 'Send the text above (or the log file) if you need help.')
    try { Stop-Transcript | Out-Null } catch { }
    Write-Host ''
    Read-Host (T 'Druk op Enter om af te sluiten' 'Press Enter to close')
}
