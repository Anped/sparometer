import sys
from common import *

W = 170 * mm
st = []

st += [Spacer(1, 40 * mm),
       P("Spar'o'meter-protokollen", "title"),
       P("Seriel kommunikation med NZR SEM16+ USB", "subtitle"),
       Spacer(1, 6 * mm),
       P("Teknisk beskrivelse af protokollen, baseret på eksisterende open source-implementeringer og verificeret mod en "
         "rigtig måler (firmware nzr4SEM16_S_v1.12) i december 2026. Version 1.1 er suppleret med VDEW-standarden for lastprofiler og NZR's brugermanual. "
         "Den testede måler er en dansk Duelco SEM-10-SER-UJ \"SparOmeter med kommunikation, u/jord\" med NZR SEM16-indmad.", "body"),
       Spacer(1, 14 * mm),
       box([P("<b>Indhold</b>", "body")] + bullets([
           "1. Overblik", "2. Fysisk lag", "3. Forløb af en session", "4. Rammeformat og kontroltegn",
           "5. Kommandoer", "6. OBIS-adresser", "7. Logdata-format", "8. Tid, sæson og tidszoner",
           "9. Observeret adfærd og faldgruber", "10. Eksempel-transskript", "11. Kilder"])),
       PageBreak()]

# 1
st += [P("1. Overblik", "h1"),
       P("Måleren taler en ASCII-protokol, der ligner <b>IEC 62056-21</b> (tidligere IEC 1107), den protokol der bruges til "
         "optisk aflæsning af elmålere. En session starter altid ved 300 baud med en identifikationsanmodning. Derefter "
         "vælger PC'en en tilstand og evt. en højere hastighed (9600 baud). Værdier adresseres med OBIS-lignende koder, "
         "fx <font face='Mono'>1.7.1</font> for aktuel effekt."),
       table([["Lag", "Indhold"],
              ["Fysisk", "USB → Prolific PL2303TA → virtuel COM-port, 7 databit, lige paritet, 1 stopbit"],
              ["Session", "Sign-on (/?!), identifikation, tilstandsvalg (ACK), kommandoer, afslutning (B0)"],
              ["Kommandoer", "R1 læs, W1 skriv, E1 udfør, R5 læs profil (logdata), B0 afbryd"],
              ["Data", "OBIS-adresse + værdi i parentes, fx <font face='Mono'>1.7.1(0050.8*W)</font>"]],
             [35 * mm, 135 * mm])]

# 2
st += [P("2. Fysisk lag", "h1"),
       table([["Parameter", "Værdi"],
              ["Grænseflade", "USB-seriel-adapter med Prolific PL2303TA (Windows: \"Prolific USB-to-Serial Comm Port\")"],
              ["Start-hastighed", "300 baud"],
              ["Høj hastighed", "9600 baud (efter tilstandsvalg)"],
              ["Tegnformat", "7 databit, lige paritet (E), 1 stopbit, dvs. 7E1"],
              ["Flowkontrol", "Ingen"],
              ["Styreledninger", "RTS = høj, DTR = lav (forsyner optokobler/interface i kablet)"],
              ["Tegnsæt", "ASCII (7 bit)"]],
             [45 * mm, 125 * mm]),
       Spacer(1, 3 * mm),
       box([P("<b>Driver:</b> Prolifics nyere Windows-drivere (3.9.x og senere) afviser PL2303TA på Windows 11, og porten kan "
              "ikke åbnes (\"A device which does not exist was specified\"). En ældre driver skal vælges manuelt.", "body")], "warn")]

# 3
st += [P("3. Forløb af en session", "h1")] + steps([
    "<b>Åbn porten</b> ved 300 baud, 7E1. Sæt RTS høj og DTR lav, vent ca. 150 ms.",
    "<b>Sign-on:</b> send <font face='Mono'>/?!&lt;CR&gt;&lt;LF&gt;</font>.",
    "<b>Identifikation:</b> måleren svarer <font face='Mono'>/nzr4SEM16_S_v1.12&lt;CR&gt;&lt;LF&gt;</font> (ca. 1 sekund ved 300 baud).",
    "<b>Tilstandsvalg:</b> send <font face='Mono'>&lt;ACK&gt;0 Z Y&lt;CR&gt;&lt;LF&gt;</font> (se tabel).",
    "Måleren svarer <font face='Mono'>&lt;SOH&gt;P0&lt;STX&gt;()&lt;ETX&gt;</font>. Ved skift til 9600 baud ankommer svaret ofte "
    "som støj (fx <font face='Mono'>0x7F</font>), fordi måleren allerede har skiftet hastighed.",
    "<b>Skift hastighed:</b> vent ca. 250 ms og skift PC'ens port til den valgte baudrate. Tøm inputbufferen.",
    "<b>Kommandoer:</b> send R1/W1/E1/R5-kommandoer og vent på svar.",
    "<b>Afslut:</b> send <font face='Mono'>&lt;SOH&gt;B0&lt;ETX&gt;</font>. Måleren vender tilbage til 300 baud og venter på ny sign-on."]) + [
    P("Tilstandsvalg (ACK-sekvens)", "h2"),
    table([["Sendes", "Hastighed", "Tilstand", "Bruges til"],
           ["<font face='Mono'>&lt;ACK&gt;001</font>", "300 baud", "Programmering", "Læs/skriv enkeltværdier (status, ur, interval, tekst, tarif)"],
           ["<font face='Mono'>&lt;ACK&gt;051</font>", "9600 baud", "Programmering", "Live-aflæsning, logdata (R5), måleperiode"],
           ["<font face='Mono'>&lt;ACK&gt;056</font>", "9600 baud", "Producent", "E1-kommandoer: start, stop, nulstil log"]],
          [26 * mm, 25 * mm, 31 * mm, 88 * mm]),
    P("Cifrene betyder: <b>0</b> = protokolkontrol, <b>Z</b> = baudrate-kode (0 = 300, 5 = 9600), <b>Y</b> = tilstand "
      "(1 = programmering, 6 = producentspecifik).", "small")]

# 4
st += [P("4. Rammeformat og kontroltegn", "h1"),
       table([["Tegn", "Hex", "Betydning"],
              ["SOH", "01", "Start på kommando"],
              ["STX", "02", "Start på data"],
              ["ETX", "03", "Slut på data/kommando"],
              ["ACK", "06", "Bekræftelse (og indledning til tilstandsvalg)"],
              ["NAK", "15", "Afvist"],
              ["CR LF", "0D 0A", "Linjeslut i identifikation og logdata"]],
             [25 * mm, 20 * mm, 125 * mm]),
       P("Forespørgsel", "h2"),
       codeblock("<SOH> kommando <STX> adresse ( værdi ) <ETX>\n\n"
                 "Eksempel:  <SOH>R1<STX>1.7.1()<ETX>          læs aktuel effekt\n"
                 "           <SOH>W1<STX>0.8.4(15*min)<ETX>    sæt interval til 15 min"),
       Spacer(1, 3 * mm),
       P("Svar", "h2"),
       codeblock("Data:   <STX>1.7.1(0050.8*W)<ETX>\n"
                 "OK:     <ACK>\n"
                 "Afvist: <NAK>\n"
                 "Fejl:   <STX>(ERROR_invalid_command)<ETX>"),
       Spacer(1, 3 * mm),
       P("Værdier har formen <font face='Mono'>tal*enhed</font> med foranstillede nuller, fx "
         "<font face='Mono'>00.282*A</font> eller <font face='Mono'>00000.123*kWh</font>. Nogle værdier har ingen enhed "
         "(fx tarif <font face='Mono'>0.190</font>)."),
       box([P("<b>Kontrolsum (BCC):</b> IEC 62056-21 foreskriver normalt et BCC-tegn efter ETX. Måleren accepterer kommandoer "
              "<b>uden</b> BCC, og i de observerede svar fulgte der heller ikke noget BCC. En klient bør dog tolerere et ekstra "
              "tegn efter ETX.", "body")])]

# 5
st += [P("5. Kommandoer", "h1"),
       table([["Kommando", "Funktion", "Tilstand", "Svar"],
              ["R1", "Læs én værdi", "001 eller 051", "<font face='Mono'>&lt;STX&gt;adr(værdi)&lt;ETX&gt;</font>"],
              ["W1", "Skriv én værdi", "001 (051 for 130.128)", "<font face='Mono'>&lt;ACK&gt;</font>"],
              ["E1", "Udfør handling", "056", "<font face='Mono'>&lt;ACK&gt;</font> eller <font face='Mono'>&lt;NAK&gt;</font>"],
              ["R5", "Læs belastningsprofil (logdata)", "051", "Flere linjer afsluttet med <font face='Mono'>&lt;ETX&gt;</font>"],
              ["B0", "Afslut session", "alle", "Intet"]],
             [26 * mm, 52 * mm, 40 * mm, 52 * mm]),
       P("E1-handlinger", "h2"),
       table([["Forespørgsel", "Handling", "Observeret"],
              ["<font face='Mono'>E1 131.132(zero)</font>", "Slet logdata og nulstil målingen", "ACK. Loggeren starter forfra af sig selv."],
              ["<font face='Mono'>E1 131.130(start)</font>", "Start logning", "NAK, når loggeren allerede kører (efter zero eller ved opstart)."],
              ["<font face='Mono'>E1 131.131(stop)</font>", "Stop logning", "Ikke testet mod den aktuelle måler."]],
             [50 * mm, 55 * mm, 65 * mm]),
       P("R5 logdata", "h2"),
       codeblock("Hele loggen:    <SOH>R5<STX>P.01(;)<ETX>\n"
                 "Et tidsrum:     <SOH>R5<STX>P.01(ååmmddttmm;ååmmddttmm)<ETX>   (VDEW, ikke afprøvet)\n"
                 "Ingen data:     <STX>P.01(ERROR)<ETX>                         (VDEW)"),
       Spacer(1, 2 * mm),
       P("Udlæsning af et tidsrum er defineret i VDEW-Lastenheft (\"Befehl R5, Anwendungsfall Lastgang\"), hvor tidsangivelserne "
         "er på formen ZSTs11 (sæsonciffer + ååmmddttmm). Det er ikke afprøvet mod SEM16, men vil kunne gøre det muligt kun at "
         "hente nye data.", "small")]

# 6
st += [P("6. OBIS-adresser", "h1"),
       P("Kolonnen \"Eksempel\" viser rigtige svar fra måleren den 16. december 2026 med et apparat på ca. 50 W tilsluttet.", "small"),
       table([["Adresse", "Betydning", "R/W", "Eksempel"],
              ["0.9.1", "Tid (hhmmss)", "R/W", "skriv 204155"],
              ["0.9.2", "Dato (ååmmdd)", "R/W", "skriv 261216"],
              ["0.8.4", "Loginterval", "R/W", "15*min / 01*min"],
              ["128.128", "Tekst/navn (maks. 30 tegn)", "R/W", "SPAROMETER"],
              ["129.128", "Elpris kr/kWh", "R/W", "0.190"],
              ["130.128", "Måleperiode (døgn, 0 = valgfri)", "R/W", "' 1*Tage' (skrives i 9600-tilstand)"],
              ["130.130", "Logget tid", "R", "0003294*sec"],
              ["130.131", "Oppetid siden strøm på", "R", "0003295*sec"],
              ["1.7.1", "Aktuel effekt", "R", "0050.8*W"],
              ["11.7", "Aktuel strøm", "R", "00.282*A"],
              ["12.7", "Aktuel spænding", "R", "231*V"],
              ["14.7", "Frekvens", "R", "50*Hz"],
              ["1.8.1", "Energi siden nulstilling", "R", "*kWh (0,034 kWh)"],
              ["1.3.1", "Laveste effekt", "R", "2,7 W"],
              ["1.6.1", "Højeste effekt", "R", "108,4 W"],
              ["129.130", "Pris for perioden", "R", "0,01 kr"],
              ["129.129", "Pris pr. år ved aktuel effekt", "R", "92,04 kr"],
              ["96.1.0", "Serienummer", "R", "0000000000"],
              ["0.2.0", "Softwareversion", "R", "112"]],
             [22 * mm, 62 * mm, 14 * mm, 72 * mm], mono_cols=(0,)),
       Spacer(1, 3 * mm),
       P("Ukendte adresser giver <font face='Mono'>ERROR_invalid_address</font>.", "small")]

# 7
st += [P("7. Logdata-format", "h1"),
       P("Svaret på R5 er en eller flere <b>serier</b>. Hver serie starter med en hovedlinje, efterfulgt af én linje pr. måling. "
         "Linjerne adskilles af CR LF, og hele svaret afsluttes med ETX. Rigtigt svar fra måleren:"),
       codeblock("<STX>P.01(0000101001500)(08)(15)(3)(1.5)(W)(11.5)(A)(12.5)(V)<CR><LF>\n"
                 "(0054.1)(00.296)(230)<CR><LF>\n"
                 "(0033.0)(00.225)(231)<CR><LF>\n"
                 "<ETX>"),
       P("Hovedlinje", "h2"),
       table([["Felt", "Eksempel", "Betydning"],
              ["P.01", "P.01", "Profil nr. 1"],
              ["Tidsstempel", "0000101001500", "13 cifre: <b>sæsonciffer</b> + ååmmddttmmss. Sæsonciffer 0 = normaltid, 1 = sommertid "
               "(VDEW ZSTs13). Her normaltid, 2000-01-01 00:15:00 = første målings tidspunkt. Et ældre eksempel fra juni, "
               "<font face='Mono'>1150613064814</font>, har sæsonciffer 1"],
              ["Status", "08", "Statusbyte, 2 hex-cifre (se nedenfor)"],
              ["Interval", "15", "Minutter mellem målinger"],
              ["Antal kanaler", "3", "Tre værdier pr. linje"],
              ["Kanal 1", "(1.5)(W)", "Effekt i W"],
              ["Kanal 2", "(11.5)(A)", "Strøm i A"],
              ["Kanal 3", "(12.5)(V)", "Spænding i V"]],
             [28 * mm, 34 * mm, 108 * mm]),
       P("Statusbyte", "h2"),
       P("Formatet svarer til VDEW-Lastenheft \"Elektronische Lastgangzähler\", hvor status sendes som hex-cifre med mest "
         "betydende bit først. VDEW definerer bl.a. følgende bits i den nederste byte:"),
       table([["Bit", "Hex", "Betydning i VDEW"],
              ["7", "80", "Hændelse: trefaset spændingsudfald"],
              ["6", "40", "Spænding vendt tilbage efter udfald"],
              ["5", "20", "Hændelse: enhedens ur er blevet stillet"],
              ["4", "10", "Hændelse: nulstilling udført"],
              ["3", "08", "Hændelse: skift mellem sommer- og vintertid"],
              ["2", "04", "Tilstand: måleværdi er fejlbehæftet"],
              ["1", "02", "Tilstand: urets backup-reserve er brugt op"],
              ["0", "01", "Tilstand: alvorlig enhedsfejl"]],
             [15 * mm, 15 * mm, 140 * mm]),
       Spacer(1, 2 * mm),
       box([P("<b>Ikke bekræftet for SEM16:</b> Måleren sendte <font face='Mono'>08</font>, da uret lige var nulstillet til "
              "01-01-2000 efter strømafbrydelse. Det passer ikke oplagt med \"skift mellem sommer- og vintertid\". NZR kan bruge "
              "bittene anderledes. Ældre eksempler har <font face='Mono'>00</font>.", "body")], "warn"),
       P("Målelinjer", "h2"),
       P("Hver linje indeholder <font face='Mono'>(effekt)(strøm)(spænding)</font>, fx <font face='Mono'>(0054.1)(00.296)(230)</font> "
         "= 54,1 W, 0,296 A, 230 V. Tidspunktet for måling nr. <i>n</i> (fra 0) er: tidsstempel + <i>n</i> × interval. "
         "Energi pr. måling i Wh = effekt × interval / 60."),
       P("Hvis loggeren er blevet genstartet eller intervallet ændret, kommer der en ny hovedlinje og en ny serie. "
         "Hovedlinjer uden målelinjer kan forekomme og bør ignoreres."),
       P("Kapacitet", "h2"),
       P("Ifølge NZR er der plads til ca. 14.000 målepunkter: ca. 9 døgn 20 timer ved 1 minuts interval og ca. 145 døgn 20 timer "
         "ved 15 minutter. Når hukommelsen er fuld, stopper lastprofilen, mens målingen fortsætter; gamle data overskrives ikke. "
         "Overførsel: ca. 20 tegn pr. måling ved 9600 baud, i praksis ca. 0,05 s pr. måling. NZR angiver op til 30 minutter "
         "for en fuld hukommelse, så en klient bør have en tilsvarende lang timeout.")]

# 8 Tid
st += [P("8. Tid, sæson og tidszoner", "h1"),
       P("Måleren har et realtidsur (0.9.1/0.9.2) holdt i gang af et 3 V / 125 mAh lithiumbatteri. Uret og loggens tidsstempler er "
         "<b>vægurstid</b> uden tidszone. Kun sæsoncifferet i logdata fortæller, om tiden var normaltid eller sommertid."),
       P("Anbefalet fortolkning (bruges i SparOmeter til Windows):", "body")] + steps([
           "Læs sæsoncifferet s og tidsstemplet T fra hovedlinjen.",
           "UTC-start = T − (normaltidens offset + 1 time hvis s = 1). For Danmark: T − 1 t ved s = 0, T − 2 t ved s = 1.",
           "Måling nr. n: UTC = UTC-start + n × interval. Regn aldrig videre i lokal tid, ellers bliver alt efter et tidsskift en time forkert.",
           "Vis UTC omregnet til lokal tid. Afgør sommertid ud fra UTC-tidspunktet; i timen der gentages om efteråret er lokal tid tvetydig.",
           "Mangler sæsoncifferet (12-cifret tidsstempel), brug styresystemets regler for den pågældende dato."]) + [
       P("Stil uret", "h2"),
       P("Dato og tid skrives med to separate kommandoer (<font face='Mono'>W1 0.9.2</font> og <font face='Mono'>W1 0.9.1</font>), "
         "hver ca. 0,7 s ved 300 baud. Tæt på midnat kan de to værdier komme fra hver sin dag; vent derfor, til midnat er passeret, "
         "og læg ca. ½ s til klokkeslættet for at kompensere for overførselstiden."),
       box([P("<b>Ikke afprøvet:</b> om SEM16 selv skifter mellem normaltid og sommertid. Sæsoncifferet 1 i gamle logdata fra juni "
              "tyder på det. Der er ikke fundet nogen OBIS-adresse til at sætte sæsonen.", "body")], "warn")]

# 8
st += [P("9. Observeret adfærd og faldgruber", "h1"),
       P("Følgende er observeret ved test mod den rigtige måler og er ikke beskrevet i de eksisterende kilder.")] + [
       table([["Observation", "Konsekvens for en klient"],
              ["Efter et antal R1-læsninger i samme 9600-session svarer måleren <font face='Mono'>(ERROR_invalid_command)</font>, "
               "nogle gange to gange i samme svar. Set både efter 4 læsninger + 0,5 s pause og efter 11 læsninger i træk.",
               "Ved fejl: send B0, luk porten og start en ny session. Det originale Linux-værktøj startede en ny session for hver aflæsning."],
              ["<font face='Mono'>E1 131.130(start)</font> giver NAK, når loggeren allerede kører.",
               "Behandl NAK på start som \"kører allerede\", ikke som en fejl."],
              ["Loggeren starter automatisk, når måleren får strøm, og igen efter <font face='Mono'>131.132(zero)</font>. "
               "Ved opstart var logget tid = oppetid (3294 s mod 3295 s).",
               "Der er ingen grund til at sende start efter nulstilling."],
              ["Uret nulstilles til 2000-01-01 00:00 når måleren mister strøm (backup-batteriet er formentlig brugt op).",
               "Stil dato og tid (0.9.2 og 0.9.1) før en ny logning."],
              ["Svar på tilstandsvalg til 9600 baud ankommer som støj ved 300 baud.",
               "Ignorér svaret, vent ca. 250 ms og skift hastighed."],
              ["Hvis en session afbrydes uden B0, kan måleren hænge i 9600 baud, og sign-on ved 300 baud giver intet svar.",
               "Send B0 ved 9600 baud, skift til 300 og prøv sign-on igen."]],
             [85 * mm, 85 * mm]),
       P("Timing (målt)", "h2"),
       table([["Trin", "Tid"],
              ["Sign-on til identifikation modtaget (300 baud)", "ca. 0,9 s"],
              ["Tilstandsvalg inkl. ventetid", "ca. 1,2–1,7 s"],
              ["Én R1-læsning ved 9600 baud", "ca. 0,12–0,15 s"],
              ["Én W1-skrivning ved 300 baud", "ca. 0,7 s"],
              ["Status (15 læsninger ved 300 baud)", "ca. 20 s"]],
             [110 * mm, 60 * mm])]

# 9
st += [KeepTogether([P("10. Eksempel-transskript", "h1"), P("Live-aflæsning fra testen 16-12-2026 (tidsstempler i sekunder):"),
       codeblock(
           "20.35.12.998  TX /?!<CR><LF>\n"
           "20.35.13.928  RX /nzr4SEM16_S_v1.12<CR><LF>\n"
           "20.35.13.929  TX <ACK>051<CR><LF>\n"
           "20.35.15.147  RX ~?                       (støj: svar ved forkert hastighed)\n"
           "              -- skift til 9600 baud --\n"
           "20.35.15.581  TX <SOH>R1<STX>1.7.1()<ETX>\n"
           "20.35.15.708  RX <STX>1.7.1(0050.8*W)<ETX>\n"
           "20.35.15.709  TX <SOH>R1<STX>11.7()<ETX>\n"
           "20.35.15.831  RX <STX>11.7(00.282*A)<ETX>\n"
           "20.35.15.831  TX <SOH>R1<STX>12.7()<ETX>\n"
           "20.35.15.968  RX <STX>12.7(231*V)<ETX>\n"
           "20.35.15.969  TX <SOH>R1<STX>14.7()<ETX>\n"
           "20.35.16.089  RX <STX>14.7(50*Hz)<ETX>\n"
           "20.35.16.579  TX <SOH>R1<STX>1.7.1()<ETX>\n"
           "20.35.16.717  RX <STX>(ERROR_invalid_command)<ETX><STX>(ERROR_invalid_command)<ETX>\n"
           "20.35.16.718  TX <SOH>B0<ETX>")]),
       Spacer(1, 3 * mm),
       P("Nulstilling af log, opsætning og start:"),
       codeblock(
           "TX <ACK>056<CR><LF>                       (producent-tilstand, 9600)\n"
           "TX <SOH>E1<STX>131.132(zero)<ETX>     RX <ACK>\n"
           "TX <SOH>B0<ETX>\n"
           "   -- ny session, <ACK>001 (300 baud) --\n"
           "TX <SOH>W1<STX>0.9.2(261216)<ETX>     RX <ACK>\n"
           "TX <SOH>W1<STX>0.9.1(204155)<ETX>     RX <ACK>\n"
           "TX <SOH>W1<STX>0.8.4(01*min)<ETX>     RX <ACK>\n"
           "TX <SOH>W1<STX>128.128(SPAROMETER)<ETX> RX <ACK>\n"
           "TX <SOH>B0<ETX>\n"
           "   -- ny session, <ACK>056 --\n"
           "TX <SOH>E1<STX>131.130(start)<ETX>    RX <NAK>   (logger allerede)")]

# 10
st += [P("11. Kilder", "h1")] + bullets([
    "Hans Schou: <i>sparometer.c</i> og <i>msparometer</i> (GPL), kommandolinjeværktøj til Linux. github.com/hanschou/sparometer og schou.dk/linux/sparometer",
    "Elsparefonden / Teknologisk Institut: det oprindelige Windows-program, <i>COM_Class.cs</i> og <i>Logdata_class.cs</i> (GPL v2). Kildekoden lå på sparel.teknologisk.dk og findes nu som schou.dk/linux/sparometer/download/sparometer-windows-source.zip",
    "NZR: datablad SEM16+ USB, version 12/2017, og brugermanual SEM 16+ / SEM 16+ USB (ManualsLib).",
    "VDEW-Lastenheft \"Elektronische Lastgangzähler\", version 2.1.2: lastprofil P.01, tidsstempel ZSTs, statusord, R5.",
    "Egne målinger med SparOmeter til Windows og Android mod en Duelco SEM-10-SER-UJ (NZR SEM16), firmware nzr4SEM16_S_v1.12, december 2026.",
    "IEC 62056-21: Electricity metering – Data exchange for meter reading, tariff and load control – Direct local data exchange."])

build(sys.argv[1] if len(sys.argv) > 1 else "SparOmeter Protokolbeskrivelse.pdf", st, "Spar'o'meter – Protokolbeskrivelse",
      "Spar'o'meter SEM16+ USB · Protokolbeskrivelse")
print("ok")
