"""Stelt het installatiebestand (.bat) samen uit de bronbestanden in src/.

Gebruik:  python build/assemble.py [bronmap] [uitvoermap]
Standaard: src  ->  dist

Het versienummer komt uit AppInfo.Version in SdrTwente.cs en wordt ook in de
installer gezet. Je hoeft het versienummer dus maar op een plek te veranderen.
"""
import base64
import os
import re
import sys

src = sys.argv[1] if len(sys.argv) > 1 else 'src'
out = sys.argv[2] if len(sys.argv) > 2 else 'dist'
root = os.path.dirname(os.path.abspath(src.rstrip('/\\')))


def read(name):
    with open(os.path.join(src, name), encoding='utf-8') as f:
        t = f.read()
    bad = [c for c in t if ord(c) > 127]
    if bad:
        sys.exit('FOUT: %s bevat niet-ASCII tekens (%r). Gebruik \\uXXXX.' % (name, bad[:5]))
    if "\n'@" in t:
        sys.exit("FOUT: %s bevat een regel die met '@ begint." % name)
    return t.replace('\r\n', '\n')


cs = read('SdrTwente.cs')
m = re.search(r'public const string Version = "([0-9.]+)"', cs)
if not m:
    sys.exit('FOUT: versienummer niet gevonden in SdrTwente.cs')
version = m.group(1)

ps = read('installer.ps1')
ps = re.sub(r"\$AppVer(\s*)= '[^']*'", lambda mm: "$AppVer" + mm.group(1) + "= '" + version + "'", ps, count=1)

parts = [
    ('CsSource', 'SdrTwente.cs'), ('HelpersJs', 'sdr-helpers.js'),
    ('LangJs', 'lang.js'),
    ('SstvJs', 'sstv.js'), ('SstvHtml', 'sstv.html'),
    ('FtxJs', 'ftx.js'), ('Ft8Html', 'ft8.html'),
    ('CwJs', 'cw.js'), ('CwHtml', 'cw.html'),
    ('RttyJs', 'rtty.js'), ('RttyHtml', 'rtty.html'),
    ('PacketJs', 'packet.js'), ('PacketHtml', 'packet.html'),
    ('FaxJs', 'fax.js'), ('FaxHtml', 'fax.html'),
    ('UsbHtml', 'usb-sdr.html'),
]
# Controle: elk bestand dat de installer wegschrijft, moet hierboven in 'parts' staan.
# Anders zou de installer een leeg bestand neerzetten (zoals een zwart RTTY-venster).
defined = set(v for v, _ in parts)
used = set(re.findall(r"WriteAllText\(\(Join-Path \$Dest '[^']+'\), \$(\w+)", ps))
missing = sorted(used - defined)
if missing:
    sys.exit('FOUT: de installer gebruikt ' + ', '.join(missing) + ' maar die staan niet in parts in build/assemble.py.')
for v, name in parts:
    if not os.path.exists(os.path.join(src, name)):
        sys.exit('FOUT: ' + name + ' ontbreekt in ' + src)

with open(os.path.join(src, 'sdr.ico'), 'rb') as f:
    b64 = base64.b64encode(f.read()).decode()
b64l = '\n'.join(b64[i:i + 120] for i in range(0, len(b64), 120))

header = ('<# : Dit is een gecombineerd batch/PowerShell-bestand. Dubbelklik om te installeren.\n'
          '@echo off\n'
          'title SDR Template Jan Staphorst ' + version + ' - installatie / installation\n'
          'powershell.exe -NoProfile -ExecutionPolicy Bypass -Command "$f=\'%~f0\'; Invoke-Expression ([IO.File]::ReadAllText($f))"\n'
          'exit /b\n'
          '#>\n')
body = header
body += "$CsSource = @'\n" + cs + "\n'@\n\n"
for var, name in parts[1:]:
    body += "$" + var + " = @'\n" + read(name) + "\n'@\n\n"
body += "$IconB64 = (@'\n" + b64l + "\n'@) -replace '\\s',''\n\n" + ps
body = body.replace('\r\n', '\n').replace('\n', '\r\n')

os.makedirs(out, exist_ok=True)
name = 'Installeer-SDR-Template-Jan-Staphorst-' + version + '.bat'
with open(os.path.join(out, name), 'w', newline='', encoding='ascii') as f:
    f.write(body)

# Release-tekst uit CHANGELOG.md (het blok onder "## <versie>")
notes = ''
cl = os.path.join(root, 'CHANGELOG.md')
if os.path.exists(cl):
    with open(cl, encoding='utf-8') as f:
        text = f.read()
    mm = re.search(r'^## +v?' + re.escape(version) + r'\b[^\n]*\n(.*?)(?=^## |\Z)', text, re.S | re.M)
    if mm:
        notes = mm.group(1).strip()
if not notes:
    notes = 'Versie ' + version
notes += ('\n\n**Installeren:** download `' + name + '` hieronder en dubbelklik erop. '
          'Heb je het programma al, dan kun je ook in het tabblad Opties op *Controleren op updates* klikken.'
          '\n\n**Installing:** download `' + name + '` below and double-click it. '
          'If you already have the program, you can also click *Check for updates* in the Options tab.')
with open(os.path.join(out, 'release-notes.md'), 'w', encoding='utf-8') as f:
    f.write(notes + '\n')

print('versie', version)
print('bestand', os.path.join(out, name))
gh = os.environ.get('GITHUB_OUTPUT')
if gh:
    with open(gh, 'a') as f:
        f.write('version=' + version + '\n')
        f.write('installer=' + os.path.join(out, name) + '\n')
