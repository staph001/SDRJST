# Wijzigingen

Zet bovenaan een blok `## <versie>` voor elke nieuwe versie. De tekst onder dat kopje komt
automatisch op de downloadpagina en in de updatemelding van het programma.

## 1.0.1.23
- Opgelost: het geluid viel weg zodra je de **volumeschuif** onder 100% zette. Dezelfde fout kon ook de squelch, het notch-filter en opnamen stil maken.

### English
- Fixed: the sound disappeared as soon as you moved the **volume slider** below 100%. The same fault could also silence the squelch, the notch filter and recordings.

## 1.0.1.22
- Nieuw: een **volumeschuif** onder de knoppen **RTTY-decoder** en **Packetradio**. Daarmee zet je het geluid van de ontvanger zachter of harder; het programma onthoudt de stand.
- Opnamen en decoders houden altijd de volle geluidssterkte, ook als je het volume zachter zet.

### English
- New: a **volume slider** below the **RTTY decoder** and **Packet radio** buttons. Use it to turn the sound of the receiver down or up; the program remembers the setting.
- Recordings and decoders always keep the full sound level, even if you turn the volume down.

## 1.0.1.21
- Nieuw: **afstand in km**. Rechtsklik in het DX-cluster op een spot en kies *Afstand in km*. Er opent een venster met een **wereldbol** die laat zien hoe ver het station hemelsbreed van je af is, en in welke richting. Het kan voor het DX-station en voor de spotter. Luister je via WebSDR Twente, dan zie je ook de afstand tot die ontvanger.
- De wereldbol kun je draaien door te slepen en vergroten met het muiswiel.
- De eerste keer vraagt het programma waar je bent: kies een plaats uit de lijst of vul je locator in (bijvoorbeeld JO32). Wijzigen kan in het tabblad **Opties**. Je plaats blijft op je eigen computer.
- De plaats van een station is een schatting per land of regio. Bij grote landen kan dat honderden kilometers schelen.

### English
- New: **distance in km**. Right-click a spot in the DX cluster and choose *Distance in km*. A window opens with a **globe** that shows how far the station is from you as the crow flies, and in which direction. It works for the DX station and for the spotter. If you listen via WebSDR Twente, you also see the distance to that receiver.
- Drag the globe to turn it and use the mouse wheel to zoom.
- The first time, the program asks where you are: choose a place from the list or enter your locator (for example JO32). You can change it in the **Options** tab. Your place stays on your own computer.
- The place of a station is an estimate per country or region. In large countries it can be hundreds of kilometres off.

## 1.0.1.20
- Nieuw: **packetradio op HF**. Met de knop **Packetradio (F9)** naast de RTTY-decoder open je een venster dat packetradio (AX.25, 300 baud) meeleest: bakens, mailboxen en APRS. Er zijn knoppen voor bekende frequenties op 80, 30 en 20 meter. Precies afstemmen hoeft niet: het programma luistert naar alle tonen tegelijk. Dubbelklik op een regel om het station te loggen.
- Log je een station vanuit een decodervenster terwijl de ontvanger op LSB staat, dan klopt de frequentie nu ook.
- De waterval vult nu altijd de hele breedte. De frequentieschaal is daardoor ook rechts helemaal te zien, ook op een groot scherm of na het vergroten van het venster.
- Meer ruimte voor het DX-cluster: de HF-condities zijn compacter, en het vak is lager bij **Condities**, **Frequentie** en **Notch** dan bij **Opties**.

### English
- New: **packet radio on HF**. The **Packet radio (F9)** button next to the RTTY decoder opens a window that reads packet radio (AX.25, 300 baud): beacons, mailboxes and APRS. There are buttons for known frequencies on 80, 30 and 20 metres. Exact tuning is not needed: the program listens to all tones at once. Double-click a line to log the station.
- When you log a station from a decoder window while the receiver is on LSB, the frequency is now correct as well.
- The waterfall now always fills the full width. The frequency scale is therefore fully visible on the right as well, also on a large screen or after enlarging the window.
- More room for the DX cluster: the HF conditions are more compact, and the area is lower for **Conditions**, **Frequency** and **Notch** than for **Options**.

## 1.0.1.18
- De tabbladen **Condities**, **Frequentie**, **Opties** en **Notch** staan nu rechts, onder de geheugenknoppen. Daar is veel meer ruimte: de instellingen staan in kolommen naast elkaar. Sleep de lijn boven het DX-cluster om het vak groter of kleiner te maken; het programma onthoudt de hoogte.
- Het venster bij het opstarten heeft een nieuwe tekst: het programma start standaard met SDR Twente, en je kunt ook andere SDR-ontvangers toevoegen. Ben je tevreden, dan kun je via [www.sdrtemplate.nl](https://www.sdrtemplate.nl) een donatie doen.

### English
- The **Conditions**, **Frequency**, **Options** and **Notch** tabs are now on the right, below the memory buttons. There is much more room there: the settings are arranged in columns side by side. Drag the line above the DX cluster to make the area larger or smaller; the program remembers the height.
- The window at startup has a new text: the program starts with SDR Twente by default, and you can also add other SDR receivers. If you are happy with the program, you can make a donation via [www.sdrtemplate.nl](https://www.sdrtemplate.nl).

## 1.0.1.17
- Nieuw: het programma is er nu ook in het **Engels**. Met de knop **EN** (of **NL**) naast de knop *Ontvanger AAN* wissel je van taal; de keuze staat ook in het tabblad **Opties**. Het programma start daarvoor even opnieuw.
- De eerste keer volgt het programma de taal van Windows: Nederlands bij een Nederlandse Windows, anders Engels. Ook de decodervensters, de helptekst en de installer zijn vertaald.
- Je instellingen, logboek en geheugenplaatsen blijven bewaard. De namen van de mappen veranderen niet.

### English
- New: the program is now also available in **English**. Use the **EN** (or **NL**) button next to the *Receiver ON* button to switch language; you can also choose it in the **Options** tab. The program restarts briefly.
- The first time, the program follows the language of Windows: Dutch on a Dutch Windows, otherwise English. The decoder windows, help text and installer have been translated too.
- Your settings, logbook and memories are kept. The folder names do not change.

## 1.0.1.16
- Nieuw: luisteren met een eigen **USB-dongel** (RTL-SDR Blog V3 of V4) in plaats van via een WebSDR. In het tabblad **Opties** staat de keuze *Bron van de ontvangst* (WebSDR of USB-dongel) en de knop **USB-dongel koppelen**. Het adres van de WebSDR en het rolmenu blijven gewoon werken; kies je een adres, dan schakelt het programma terug naar de WebSDR.
- Met de dongel werken afstemmen, geheugenplaatsen, DX-cluster, squelch, opnemen en de decoders net als bij een WebSDR. Rechts zie je een eigen waterval van 960 kHz breed; klik op een signaal om af te stemmen. Modes: AM, LSB, USB, CW en FM.
- Eenmalig nodig: de WinUSB-driver met Zadig (uitleg in Help, F1). De installer haalt zelf de driver van RTL-SDR Blog (rtlsdr.dll) op.
- De S-meter is bij de dongel een schatting. Werkt iets niet met jouw dongel? Meld dan het type dongel, de frequentie en de foutmelding.

## 1.0.1.15
- Het programma heet nu **SDR Template Jan Staphorst**. De snelkoppelingen op het bureaublad en in het Startmenu krijgen de nieuwe naam; de oude worden opgeruimd. Je instellingen, logboek en geheugenplaatsen blijven gewoon bewaard.

## 1.0.1.14
- Nieuw: de squelch is nu een **schuif**. Je stelt zelf in vanaf welke signaalsterkte je geluid hoort (Uit, S1 t/m S9, S9+10 t/m S9+40). Het vakje naast de schuif is groen als het geluid open is en grijs als het dicht is. De decoders krijgen altijd het onbewerkte geluid.
- Nieuw: **40 geheugenplaatsen** (was 16) in een strook boven het DX-cluster, met de SAVE-knop ernaast. Je bestaande geheugenplaatsen blijven bewaard als M1 t/m M16.
- Het tabblad Geheugen heet nu **Condities** en toont de HF-condities.

## 1.0.1.13
- De datum en tijd (UTC) onder de frequentiebalk zijn feller en vetgedrukt, zodat ze beter te lezen zijn.

## 1.0.1.12
- Nieuw: het adresvak in **Opties** is nu een rolmenu. Elk adres dat je invult wordt bewaard; met het pijltje kies je een eerder gebruikte ontvanger en het programma schakelt meteen over. WebSDR Twente staat altijd bovenaan.
- Met de knop **X** naast het adres haal je een adres uit de lijst.
- Hersteld: de S-meter bleef bij sommige andere WebSDR-ontvangers op "geen meting" staan. Het programma zoekt de signaalsterkte nu beter op de pagina (ook in frames).
- "Pagina-info kopiëren" geeft nu ook informatie over de S-meter mee. Werkt de S-meter bij een ontvanger nog steeds niet, stuur die info dan op.

## 1.0.1.11
- Nieuw: in het tabblad **Opties** kun je zelf het adres van een andere SDR-ontvanger invullen (bijvoorbeeld een andere WebSDR van websdr.org). Druk op Toepassen of Enter. Het programma onthoudt het adres.
- Standaard blijft WebSDR Twente. Met de knop **Standaard (Twente)** ga je altijd terug naar Twente.
- Afstemmen, waterval, S-meter en squelch werken bij ontvangers met dezelfde WebSDR-software als Twente. Bij Twente zelf verandert er niets.

## 1.0.1.10
- Teruggedraaid: de keuze tussen WebSDR Twente en WebSDR Maasbree is weggehaald. Het programma werkt weer alleen met WebSDR Twente.
- Teruggedraaid: de instelling "Hoogte waterval" is weggehaald. Daardoor is de grijze balk onder de waterval weer weg en staat de gele afstemmarkering weer helemaal in beeld.

## 1.0.1.8
- Nieuw: een ouderwetse **S-meter** met naald onder de frequentie. Je ziet de signaalsterkte in S-punten (S1 t/m S9 en +10 t/m +60 dB), met piekstreepje en de waarde in dBm.
- Het bovenste deel rechts is nu precies zo hoog als de waterval; je ziet geen knoppen van de WebSDR-pagina meer. Het DX-cluster eronder is daardoor hoger.
- In het rechtermuismenu van het DX-cluster is "Spotter opzoeken op QRZ.com" weggehaald. Klikken op de roepnaam van de spotter opent QRZ.com nog steeds.

## 1.0.1.7
- Nieuw: in het DX-cluster zijn de roepnamen (DX en spotter) klikbaar. Een klik opent het station op QRZ.com in een eigen venster.
- In het QRZ-venster kun je ook zelf een roepnaam intypen. Het venster onthoudt je inlog bij QRZ.com.
- Afstemmen op een spot: dubbelklik op de frequentie, het land of de info.

## 1.0.1.6
- Hersteld: het RTTY-venster bleef zwart na installeren of bijwerken via GitHub. De installer van GitHub zette lege RTTY-bestanden neer.
- Het bouwen stopt voortaan met een foutmelding als er een bestand ontbreekt.

## 1.0.1.5
- Hulpvensters (SSTV, FT8, CW, RTTY, weerfax) tonen nu een melding als het laden mislukt of blijft hangen, met de reden. Dat helpt bij het opsporen van problemen, zoals een RTTY-venster dat zwart blijft.
- Duidelijkere melding bij Controleren op updates als er op GitHub nog geen versie staat.

## 1.0.1.4
- Nieuw: **RTTY-decoder** (knop onder Weerfax, sneltoets F8) in een apart venster.
  - Baudot/ITA2 met 45,45, 50, 75 of 100 baud en een shift van 85, 170, 425, 450 of 850 Hz.
  - Zoekt zelf de mark- en space-toon en kiest zelf de polariteit, zodat USB of LSB niet uitmaakt.
  - Knoppen voor de RTTY-delen van de amateurbanden en de weerberichten van DWD Pinneberg (147,3, 4583, 7646 en 10100,8 kHz).
  - Squelch, kopiëren en opslaan als tekst.

## 1.0.1.3
- Nieuw: **Controleren op updates** in het tabblad Opties. Het programma kijkt op GitHub of er een nieuwere versie is en kan zichzelf bijwerken.
- Nieuw: optie **Automatisch controleren op updates** bij het opstarten (staat standaard aan).
- Help bijgewerkt met uitleg over updates.

## 1.0.1.2
- Tabblad Notch: alleen nog het automatisch wegfilteren van fluittonen.

## 1.0.1.1
- Audio-instellingen vervangen door notchfilters tegen storingen.

## 1.0.1.0
- Geluid werkt weer als er geen filter actief is.
