// Maakt van de live pagina (0.4.2) de inhoud voor 0.5.0. U = {naam:[id,url]}
(c,U)=>{const log=[];const r=(a,b)=>{const n=c.split(a).length-1;if(n!==1)log.push([n,a.slice(0,50)]);c=c.replace(a,()=>b);};
const P=t=>'<!-- wp:paragraph -->\n<p>'+t+'</p>\n<!-- /wp:paragraph -->';
const LI=t=>'<!-- wp:list-item -->\n<li>'+t+'</li>\n<!-- /wp:list-item -->';
const UL=x=>'<!-- wp:list -->\n<ul class="wp-block-list">'+x.map(LI).join('\n\n')+'</ul>\n<!-- /wp:list -->';
const H3=t=>'<!-- wp:heading {"level":3} -->\n<h3 class="wp-block-heading">'+t+'</h3>\n<!-- /wp:heading -->';
const IMG=(k,alt,cap)=>'<!-- wp:image {"lightbox":{"enabled":true},"id":'+U[k][0]+',"sizeSlug":"full","linkDestination":"none"} -->\n<figure class="wp-block-image size-full"><img src="'+U[k][1]+'" alt="'+alt+'" class="wp-image-'+U[k][0]+'"/><figcaption class="wp-element-caption">'+cap+'</figcaption></figure>\n<!-- /wp:image -->';
// afbeeldingen vervangen (id en adres)
for(const k of ['banner','kaart','berichten','instellingen']){const m=c.match(new RegExp('src="([^"]*jst-aprs-'+k+'[^"]*)"[^>]*wp-image-(\\d+)'));if(!m){log.push(['geen beeld',k]);continue;}
 c=c.replaceAll(m[1],U[k][1]).replaceAll('wp-image-'+m[2],'wp-image-'+U[k][0]).replaceAll('"id":'+m[2]+',','"id":'+U[k][0]+',');}
c=c.replaceAll('0.4.2','0.5.0');
r('Bij een persoonlijk bericht knippert er een rood rondje tot je het opent.','Een rood rondje knippert bij een nieuw persoonlijk bericht, en het adresboek onthoudt met wie je berichten wisselt.');
r('Berichten, met voorbeeldgegevens','Berichten en adresboek, met voorbeeldgegevens');
r('JST APRS met het tabblad Berichten en een ontvangen bericht','JST APRS met het tabblad Berichten, het adresboek en een ontvangen bericht');
// Linux naast Windows
r('Een gratis Windows-programma voor APRS','Een gratis programma voor APRS op Windows en Linux');
r('en start JST-APRS-0.5.0.exe. Installeren is niet nodig.','en start JST-APRS-0.5.0.exe. Installeren is niet nodig. Gebruik je Linux, volg dan de <a href="#linux">stappen voor Linux</a>.');
r('Voor Windows (64-bit). Voor zenden','Voor Windows en Linux (64-bit). Voor zenden');
{const B='<!-- wp:button ',E='<!-- /wp:button -->',k=c.indexOf('>Download JST APRS 0.5.0<'),x=c.lastIndexOf(B,k),y=c.indexOf(E,k)+E.length,w=c.slice(x,y);
if(k<0||!w.includes('/downloads/JST-APRS-0.5.0.zip'))log.push(['knop',k]);
c=c.slice(0,x)+w.replace('>Download JST APRS 0.5.0<','>Download voor Windows<')+'\n\n'+w.replace('>Download JST APRS 0.5.0<','>Download voor Linux<').replace('JST-APRS-0.5.0.zip','JST-APRS-0.5.0-Linux.zip')+c.slice(y);}
r('Zipbestand van ongeveer 110 MB. Windows kan','Versie 0.5.0, zipbestanden van ongeveer 110 en 118 MB. De Linux-versie is voor Intel- en AMD-computers, niet voor de Raspberry Pi. Windows kan');
// nieuw in deze versie, bij de download
const t='<!-- wp:paragraph {"align":"center"} -->\n<p class="has-text-align-center">Werkt er iets niet?';
r(t,'<!-- wp:paragraph {"align":"center"} -->\n<p class="has-text-align-center"><strong>Nieuw in 0.5.0:</strong> een donker thema met witte letters en een donkere kaart, en een adresboek dat zichzelf vult. Je instellingen en berichten blijven bewaard.</p>\n<!-- /wp:paragraph -->\n\n'+t);
// handleiding
const i=c.indexOf('>Problemen oplossen</h3>'),a=c.lastIndexOf('<!-- wp:heading',i),j=c.indexOf('>Wat gaat er naar buiten?</h3>'),b=c.lastIndexOf('<!-- wp:heading',j);
if(i<0||j<0||b>a)log.push(['kop',i,j]);
const nieuw=[H3('Het adresboek'),UL(['Open het tabblad Berichten en klik op Adresboek. Stuur je iemand een persoonlijk bericht of krijg je er een, dan komt de roepnaam er vanzelf in.','Klik op een roepnaam om een bericht te schrijven. In het veld Aan krijg je de roepnamen uit het adresboek ook als suggestie.','Zet er een naam bij, dan zie je die ook bij de berichten.','Met Toevoegen zet je zelf een roepnaam in het adresboek, met Wissen haal je hem eruit.']),H3('Licht of donker thema'),P('Kies bij Instellingen, onder Weergave, voor Licht of voor Donker, witte letters. Het programma onthoudt je keuze.'),IMG('donker','JST APRS in het donkere thema, met witte letters en een donkere kaart','Het donkere thema, met voorbeeldgegevens'),'<!-- wp:heading {"level":3} -->\n<h3 id="linux" class="wp-block-heading">Starten op Linux</h3>\n<!-- /wp:heading -->',UL(['Pak het zipbestand uit. Klik met rechts op JST-APRS-0.5.0.AppImage, kies Eigenschappen en sta toe dat het als programma wordt uitgevoerd. In een terminal kan dat met <code>chmod +x JST-APRS-0.5.0.AppImage</code>.','Start het programma met een dubbelklik. Installeren is niet nodig.','<strong>PTT via een seriële poort:</strong> je gebruiker heeft toegang tot de poort nodig. Op Debian, Ubuntu en Mint regel je dat met <code>sudo usermod -aG dialout $USER</code>. Meld je daarna af en weer aan. Met VOX is dit niet nodig.']),H3('Bijwerken naar een nieuwe versie'),P('Sluit JST APRS, download de nieuwe versie, pak het zipbestand uit en start het nieuwe programma. Je instellingen, berichten en adresboek blijven bewaard.')].join('\n\n');
c=c.slice(0,b)+nieuw+'\n\n'+c.slice(b);
return {c,log};}
