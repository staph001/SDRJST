// Taal van de vensters (decoders en USB-pagina). Het programma opent elke pagina
// met ?lang=nl of ?lang=en. Bij Engels worden de vaste teksten van de pagina
// vertaald; teksten die een script zelf toont gaan door sdrT().
// Nieuwe tekst op een pagina? Zet hem dan ook hieronder. Alleen ASCII gebruiken.
(function () {
  'use strict';
  var en = /[?&]lang=en\b/.test(location.search);
  var D = {
    // algemeen
    'Afstemmen': 'Tuning', 'Kopi\u00EBren': 'Copy', 'Tekst wissen': 'Clear text', 'Opslaan als tekst...': 'Save as text...',
    'Signaal': 'Signal', 'Snelheid': 'Speed', 'Toon': 'Tone', 'Map kiezen...': 'Choose folder...', 'Map openen': 'Open folder',
    'Laatst ontvangen': 'Last received', 'Handmatig starten': 'Start manually', 'Hoger = minder tekens uit de ruis': 'Higher = fewer characters from noise',
    'Nog geen geluid ontvangen. Zet de ontvanger aan.': 'No sound received yet. Switch the receiver on.',
    // CW
    'CW-decoder': 'CW decoder', 'Sleutel (toon aan/uit)': 'Key (tone on/off)',
    'Zoekt automatisch de sterkste CW-toon': 'Automatically finds the strongest CW tone', 'toon automatisch zoeken': 'find tone automatically',
    'Afstemmen (CW):': 'Tune (CW):', 'Klik op een signaal om daarop te decoderen': 'Click a signal to decode it',
    'Klik in het spectrum op een CW-signaal om dat te volgen.': 'Click a CW signal in the spectrum to follow it.',
    'Zet de ontvanger op CW (of USB/LSB) en stem af op een telegrafiesignaal. De decoder past zich automatisch aan de toonhoogte en de seinsnelheid (5 tot 50 WPM) aan.':
      'Set the receiver to CW (or USB/LSB) and tune to a telegraphy signal. The decoder adapts automatically to the pitch and the keying speed (5 to 50 WPM).',
    // weerfax
    'Weerfax': 'Weather fax', 'Weerfax (HF-FAX)': 'Weather fax (HF-FAX)',
    'Wachten op een weerfax-uitzending (starttoon)...': 'Waiting for a weather fax transmission (start tone)...',
    'Afstemmen (USB, 1,9 kHz onder de zendfrequentie):': 'Tune (USB, 1.9 kHz below the transmit frequency):',
    'Lijnen per minuut': 'Lines per minute', 'Begint vanzelf bij de starttoon van de zender': 'Starts by itself at the start tone of the transmitter',
    'automatisch starten': 'start automatically', 'Kaart opslaan...': 'Save chart...',
    'Elke complete kaart automatisch opslaan in de gekozen map': 'Automatically save every complete chart in the chosen folder',
    'automatisch opslaan': 'save automatically', 'Kies de map waarin kaarten worden opgeslagen': 'Choose the folder where charts are saved',
    'Scheefstand': 'Slant', 'Verschuiven': 'Shift',
    'Kaart opnieuw tekenen met de ingestelde scheefstand en verschuiving': 'Redraw the chart with the slant and shift you have set', 'Opnieuw tekenen': 'Redraw',
    'Weerkaarten worden uitgezonden volgens een vast schema (zie de websites van DWD en de Met Office). Een kaart duurt ongeveer 10 tot 20 minuten. Start, uitlijning en scheefstand gaan automatisch; met de schuifjes kun je bijstellen.':
      'Weather charts are transmitted on a fixed schedule (see the websites of DWD and the Met Office). A chart takes about 10 to 20 minutes. Start, alignment and slant are automatic; use the sliders to fine-tune.',
    'Starttoon ontvangen. Wachten op de synchronisatie (phasing)...': 'Start tone received. Waiting for synchronisation (phasing)...',
    'Handmatig gestart: zoeken naar phasing-pulsen, anders direct beginnen...': 'Started manually: looking for phasing pulses, otherwise starting right away...',
    'Weerkaart compleet (stoptoon ontvangen). Wachten op de volgende...': 'Weather chart complete (stop tone received). Waiting for the next one...',
    'Weerkaart wordt ontvangen...': 'Receiving weather chart...', 'Gestopt.': 'Stopped.',
    // FT8 / FT4
    'Wachten op geluid van de ontvanger...': 'Waiting for sound from the receiver...', 'periode': 'period',
    'Audio-waterval 0-3000 Hz': 'Audio waterfall 0-3000 Hz', 'Lijst wissen': 'Clear list', 'alleen CQ tonen': 'show CQ only',
    'Dubbelklik op een regel om het station in het logboek te zetten.': 'Double-click a line to add the station to the logbook.', 'Bericht': 'Message',
    'Stem af in USB op een FT8/FT4-frequentie. De pc-klok moet op de seconde nauwkeurig staan (Windows: Instellingen > Tijd > Nu synchroniseren). De vertraging van de WebSDR wordt automatisch opgevangen.':
      'Tune to an FT8/FT4 frequency in USB. The PC clock must be accurate to the second (Windows: Settings > Time > Sync now). The delay of the WebSDR is compensated automatically.',
    'Afstemmen (USB):': 'Tune (USB):',
    // RTTY
    'RTTY-decoder': 'RTTY decoder', 'Midden': 'Centre', 'Geel naar links: space, naar rechts: mark': 'Yellow to the left: space, to the right: mark',
    'Signaal/ruis': 'Signal/noise', 'Rode streep = squelch': 'Red line = squelch', '45,45 Bd': '45.45 Bd',
    'Zoekt zelf het paar mark/space-tonen in het spectrum': 'Finds the pair of mark/space tones in the spectrum by itself', 'automatisch afstemmen': 'tune automatically',
    'Probeert normaal en omgekeerd tegelijk en kiest zelf de goede': 'Tries normal and reversed at the same time and picks the right one', 'polariteit automatisch': 'automatic polarity',
    'Mark en space omwisselen': 'Swap mark and space', 'omkeren': 'reverse', 'Na een spatie terug naar letters (Unshift On Space)': 'Back to letters after a space (Unshift On Space)',
    'Amateur (45,45 Bd / 170 Hz):': 'Amateur (45.45 Bd / 170 Hz):', 'Weerberichten DWD (50 Bd):': 'DWD weather reports (50 Bd):',
    'Klik midden tussen de twee tonen van een RTTY-signaal': 'Click midway between the two tones of an RTTY signal',
    'Klik in het spectrum midden tussen de twee tonen om dat signaal te volgen.': 'Click in the spectrum midway between the two tones to follow that signal.',
    'Zet de ontvanger op USB of LSB en stem af op een RTTY-signaal (twee tonen naast elkaar). De decoder zoekt zelf de tonen en de polariteit; kies alleen de juiste snelheid en shift.':
      'Set the receiver to USB or LSB and tune to an RTTY signal (two tones side by side). The decoder finds the tones and the polarity by itself; just choose the right speed and shift.',
    'polariteit: omgekeerd': 'polarity: reversed', 'polariteit: normaal': 'polarity: normal',
    // packetradio
    'Packetradio': 'Packet radio', 'Packetradio op HF': 'Packet radio on HF', 'Pakketten': 'Packets', 'Van': 'From', 'Naar': 'To', 'Soort': 'Type',
    'Laatste pakket': 'Last packet', 'Luistert naar pakketten...': 'Listening for packets...',
    'De decoder luistert naar alle tonen in het gele gebied': 'The decoder listens to all tones in the yellow area',
    'alleen berichten met tekst': 'only messages with text', 'Verbergt de pakketten die alleen de verbinding regelen': 'Hides the packets that only manage the connection',
    'BBS en node IW2OHX (vooral 22-08 UTC)': 'BBS and node IW2OHX (mainly 22-08 UTC)', 'BBS en node IW2OHX (vooral 08-17 UTC)': 'BBS and node IW2OHX (mainly 08-17 UTC)',
    'APRS op 30 meter: bakens met positie en korte berichten': 'APRS on 30 metres: beacons with position and short messages',
    'BBS-stations onderling': 'BBS stations among themselves', 'Network 105: gesprekken, bakens en mailboxen': 'Network 105: chats, beacons and mailboxes',
    "Decodeert gewone packetradio (AX.25, 300 baud). Je hoort korte, ratelende salvo's; elk goed ontvangen pakket komt in de lijst. Precies afstemmen hoeft niet en USB of LSB maakt niet uit. Robust Packet en IL2P worden niet gedecodeerd.":
      'Decodes ordinary packet radio (AX.25, 300 baud). You hear short, rattling bursts; every correctly received packet appears in the list. Exact tuning is not needed and USB or LSB makes no difference. Robust Packet and IL2P are not decoded.',
    // SSTV
    'SSTV-ontvangst': 'SSTV reception', 'Wachten op SSTV-signaal (VIS)...': 'Waiting for SSTV signal (VIS)...', 'Mode voor handmatig starten': 'Mode for starting manually',
    'Automatisch (VIS)': 'Automatic (VIS)', 'Start nu met de gekozen mode (als de VIS-code gemist is)': 'Start now with the chosen mode (if the VIS code was missed)',
    'Plaatje opslaan...': 'Save picture...', 'Plaatje weggooien': 'Discard picture',
    'Het getoonde plaatje weggooien (uit de lijst, en desgewenst ook het opgeslagen bestand)': 'Discard the displayed picture (from the list and, if you wish, the saved file too)',
    'Elk volledig ontvangen plaatje automatisch opslaan in de gekozen map': 'Automatically save every completely received picture in the chosen folder',
    'Automatisch opslaan': 'Save automatically', 'Kies de map waarin plaatjes worden opgeslagen': 'Choose the folder where pictures are saved', 'Toon:': 'Tone:',
    'Toonfrequentie: sync 1200 Hz, zwart 1500 Hz, wit 2300 Hz': 'Tone frequency: sync 1200 Hz, black 1500 Hz, white 2300 Hz', 'Afstemmen op SSTV-frequentie:': 'Tune to SSTV frequency:',
    'Modes: Martin M1/M2, Scottie S1/S2/DX, Robot 36/72, PD50/90/120/180. De mode wordt automatisch herkend. Stem af in USB (of LSB op 80/40 m); bij de juiste afstemming staat de toonmeter tijdens de synchronisatie op 1200 Hz.':
      'Modes: Martin M1/M2, Scottie S1/S2/DX, Robot 36/72, PD50/90/120/180. The mode is detected automatically. Tune in USB (or LSB on 80/40 m); when tuned correctly, the tone meter shows 1200 Hz during sync.',
    'Kies eerst een mode in de keuzelijst om handmatig te starten.': 'First choose a mode in the list to start manually.',
    'Ontvangst afgebroken en weggegooid. Wachten op SSTV-signaal (VIS)...': 'Reception aborted and discarded. Waiting for SSTV signal (VIS)...',
    'Er is geen plaatje om weg te gooien.': 'There is no picture to discard.',
    'Gestopt. Wachten op SSTV-signaal (VIS)...': 'Stopped. Waiting for SSTV signal (VIS)...', 'Signaal verloren. Wachten op SSTV-signaal (VIS)...': 'Signal lost. Waiting for SSTV signal (VIS)...',
    '(klik om te tonen)': '(click to view)',
    // USB-dongel
    'USB-dongel': 'USB dongle', 'Wachten op de dongel...': 'Waiting for the dongle...'
  };
  // teksten met een wisselend deel
  var R = [
    [/^Synchroniseren op de phasing-pulsen\.\.\. \((\d+) lijnen\)$/, 'Synchronising to the phasing pulses... ($1 lines)'],
    [/^Weerkaart wordt ontvangen \(uitgelijnd op (\d+) phasing-lijnen, correctie (-?\d+) ppm\)\.\.\.$/, 'Receiving weather chart (aligned to $1 phasing lines, correction $2 ppm)...'],
    [/^Weerkaart wordt ontvangen\.\.\. lijn (\d+)$/, 'Receiving weather chart... line $1'],
    [/^Onbekende VIS-code (.+) \(mode niet ondersteund\)$/, 'Unknown VIS code $1 (mode not supported)'],
    [/^Ontvangen: (.+)  lijn (\d+) \/ (\d+)$/, 'Receiving: $1  line $2 / $3'],
    [/^Ontvangen: (.+)$/, 'Receiving: $1'],
    [/^(.+) ontvangen\. Wachten op volgend beeld\.\.\.$/, '$1 received. Waiting for the next picture...'],
    [/^Automatisch opgeslagen: ([^]*)$/, 'Saved automatically: $1'],
    [/^Opgeslagen: ([^]*)$/, 'Saved: $1'],
    [/^Map: ([^]*)$/, 'Folder: $1'],
    [/^Plaatje weggegooid: ([^]*)$/, 'Picture discarded: $1'],
    [/^Kiesfrequentie (\d+),(\d+) kHz USB$/, 'Dial frequency $1.$2 kHz USB'],
    [/^(FT[48]) gekozen\. Wachten op de volgende periode\.\.\.$/, '$1 selected. Waiting for the next period...'],
    [/^(FT[48]): ontvangen\.\.\. volgende decodering over (-?\d+) s$/, '$1: receiving... next decode in $2 s'],
    [/^(FT[48]): decoderen\.\.\.$/, '$1: decoding...'],
    [/^Fout: ([^]*)$/, 'Error: $1']
  ];

  window.sdrEnglish = en;
  window.sdrT = function (t) {
    if (!en || typeof t !== 'string') return t;
    if (Object.prototype.hasOwnProperty.call(D, t)) return D[t];
    for (var i = 0; i < R.length; i++) if (R[i][0].test(t)) return t.replace(R[i][0], R[i][1]);
    return t;
  };
  if (!en) return;

  function walk(n) {
    if (n.nodeType === 3) {
      var s = n.nodeValue, k = s.replace(/\s+/g, ' ').trim();
      if (k && sdrT(k) !== k) n.nodeValue = s.match(/^\s*/)[0] + sdrT(k) + s.match(/\s*$/)[0];
      return;
    }
    if (n.nodeType !== 1 || n.tagName === 'SCRIPT' || n.tagName === 'STYLE') return;
    if (n.title) n.title = sdrT(n.title);
    for (var c = n.firstChild; c; c = c.nextSibling) walk(c);
  }
  document.documentElement.lang = 'en';
  document.title = sdrT(document.title);
  walk(document.body);
})();
