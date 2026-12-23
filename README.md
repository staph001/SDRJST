# SDR Template Jan Staphorst

Windows-programma voor de WebSDR van de Universiteit Twente (http://websdr.ewi.utwente.nl:8901/).

Wat het kan:
- de ontvanger bedienen met een afstemknop, knoppen voor de modes en 16 geheugenplaatsen;
- alleen de waterval met de gele afstemmarkering tonen, met daaronder het DX-cluster en de HF-propagatie;
- squelch, opnemen als MP3 en fluittonen automatisch wegfilteren;
- een logboek met import en export;
- aparte vensters voor SSTV, FT8/FT4, CW, RTTY, packetradio en weerfax.

## Installeren

1. Download de nieuwste versie: **[Installeer-SDR-Twente.bat](https://github.com/staph001/SDRJST/releases/latest/download/Installeer-SDR-Twente.bat)**
   (of kijk op de pagina **[Releases](https://github.com/staph001/SDRJST/releases/latest)**).
2. Dubbelklik op het gedownloade bestand. De installer haalt alles op wat nodig is en maakt een snelkoppeling op het bureaublad.

Heb je het programma al? Klik dan in het tabblad **Opties** op **Controleren op updates**.

## Een nieuwe versie uitbrengen

1. Pas de code aan in `src/`.
2. Verhoog het versienummer in `src/SdrTwente.cs`, bij `public const string Version = "..."`.
3. Zet bovenaan `CHANGELOG.md` een blok `## <nieuwe versie>` met wat er nieuw is.
4. Ga naar het tabblad **Actions**, kies **Nieuwe versie uitbrengen** en klik op **Run workflow**.

GitHub doet daarna de rest:
- het stelt de installer samen;
- het controleert of het programma foutloos compileert;
- het publiceert de nieuwe versie onder Releases.

Alle geïnstalleerde programma's zien de nieuwe versie bij de volgende updatecontrole.

## Mappen

| Map | Inhoud |
|---|---|
| `src/` | Broncode: `SdrTwente.cs` (het programma), de JavaScript- en HTML-bestanden van de decoders, `installer.ps1` en het pictogram |
| `build/` | `assemble.py` maakt de .bat-installer; `test-compile.ps1` doet een proefbouw |
| `.github/workflows/` | **Proefbouw** (bij elke wijziging) en **Nieuwe versie uitbrengen** (handmatig) |

Lokaal een installer maken: `python build/assemble.py src dist`
