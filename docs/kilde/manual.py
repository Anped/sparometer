import sys
from common import *

W = 170 * mm
st = []

# ---------------- Forside
st += [Spacer(1, 40 * mm),
       P("Spar'o'meter", "title"),
       P("SEM16+ USB energimåler med datalogger", "subtitle"),
       Spacer(1, 6 * mm),
       P("Brugermanual til måleren og programmet <b>SparOmeter til Windows</b>", "subtitle"),
       Spacer(1, 18 * mm),
       box([P("<b>Indhold</b>", "body")] + bullets([
           "1. Om produktet", "2. Tekniske data", "3. Brug af måleren uden PC",
           "4. Installation på Windows 11", "5. Programmet trin for trin",
           "6. Sådan laver du en måling med logning", "7. Eksport til Excel", "8. Sommer- og vintertid",
           "9. Batteri og ur", "10. Fejlfinding", "11. Gode råd om måling"])),
       Spacer(1, 50 * mm),
       P("Version 1.2 · december 2026", "small"),
       PageBreak()]

# ---------------- 1. Om produktet
st += [P("1. Om produktet", "h1"),
       P("Spar'o'meteret er en elmåler, der sættes mellem stikkontakten og et elektrisk apparat. Den måler, hvor meget "
         "strøm apparatet bruger, både når det er tændt og i standby, og regner forbruget om til kWh og kroner."),
       P("Din måler er <b>\"SparOmeter med kommunikation, u/jord\"</b>, varenummer <b>SEM-10-SER-UJ</b>, leveret af "
         "<b>Duelco A/S</b> og anbefalet af Elsparefonden. Varenummeret kan læses som SEM 10 (målerserien), SER (seriel "
         "kommunikation) og UJ (uden jord). Indeni er det en <b>NZR SEM16</b>-måler fra Nordwestdeutsche Zählerrevision; "
         "over USB melder den sig som <b>nzr4SEM16_S_v1.12</b>. Den svarer til NZR's SEM 16+ USB."),
       P("Kommunikationsudgaven har en indbygget <b>datalogger</b>: den gemmer effekt, strøm og spænding med et fast interval, "
         "så du bagefter kan se forbruget time for time på en PC. Måleværdier og logdata bevares, selv om måleren "
         "tages ud af stikkontakten."),
       Table([[Image("img/front.jpg", width=62 * mm, height=82.7 * mm), Image("img/skilt.jpg", width=62 * mm, height=82.7 * mm)],
              [P("Forsiden med knapperne START/STOP, TID og FUNKTION.", "caption"), P("Typeskiltet bag på måleren.", "caption")]],
             colWidths=[80 * mm, 80 * mm]),
       box([P("<b>Uden jord:</b> Typeskiltet siger <i>\"u/jord\"</i> og beskyttelsesklasse 2. Måleren fører ikke jord igennem "
              "til apparatet. Et apparat med jordstik (fx vaskemaskine, opvaskemaskine, tørretumbler, el-radiator eller "
              "stationær PC) er derfor <b>ikke jordforbundet</b>, så længe det sidder i måleren. Mål kun den slags apparater "
              "kortvarigt og under opsyn, og aldrig i vådrum eller udendørs.", "body")], "warn"),
       P("Det kan måleren vise og måle", "h2"),
       table([["Størrelse", "Enhed", "Bemærkning"],
              ["Aktuel effekt", "W", "Det apparatet bruger lige nu"],
              ["Energiforbrug", "kWh", "Siden målingen startede, 3 decimaler"],
              ["Pris for perioden", "kr", "Beregnet ud fra den indstillede elpris"],
              ["Pris pr. år", "kr", "Hvis apparatet kørte med den aktuelle effekt hele året"],
              ["Laveste og højeste effekt", "W", "Under målingen"],
              ["Strøm", "A", "3 decimaler"],
              ["Spænding", "V", ""],
              ["Frekvens", "Hz", "Normalt 50 Hz i Danmark"],
              ["Optaget tid og tændt tid", "tid", "REC TIME og ON TIME, se afsnit 3"]],
             [55 * mm, 20 * mm, 95 * mm]),
       ]

# ---------------- 2. Tekniske data
st += [P("2. Tekniske data", "h1"),
       P("Værdier fra typeskiltet er markeret med *. Resten er fra NZR's datablad og manual for SEM 16+ USB.", "small"),
       table([["Egenskab", "Værdi"],
              ["Betegnelse *", "SparOmeter med kommunikation, u/jord"],
              ["Varenummer *", "SEM-10-SER-UJ (Duelco A/S)"],
              ["Indmad", "NZR SEM16, firmware nzr4SEM16_S_v1.12"],
              ["Spænding *", "230 V 50 Hz ±10 %"],
              ["Maks. belastning *", "3.600 W"],
              ["Måleområde *", "0,2–3.600 W"],
              ["Beskyttelsesklasse *", "2 (dobbeltisoleret). Ingen jordforbindelse til apparatet"],
              ["Eget forbrug *", "0,9 W. Medregnes ikke i målingen"],
              ["Arbejdstemperatur *", "+10 til +45 °C, kun indendørs og tørt"],
              ["Nøjagtighed", "1 % ±1 ciffer"],
              ["Logger", "Effekt, strøm og spænding · ca. 14.000 målepunkter · indbygget ur"],
              ["Hukommelse rækker til", "ca. 9 døgn 20 timer ved 1 min · ca. 145 døgn 20 timer ved 15 min"],
              ["Når hukommelsen er fuld", "Loggen stopper (overskriver ikke). Målingen på displayet fortsætter"],
              ["Batteri (til uret)", "Renata CR1620 lithium-knapcelle, 3 V, 16 × 2,0 mm, med loddeflige (lodret monteret). Målt i din måler"],
              ["Loginterval", "1, 2, 3, 4, 5, 6, 10, 12, 15, 20, 30 eller 60 minutter"],
              ["PC-forbindelse", "Seriel forbindelse via USB-kabel med Prolific PL2303TA-chip"],
              ["Leverandør *", "Duelco A/S, tlf. 70 10 10 07, www.duelco.dk"]],
             [55 * mm, 115 * mm]),
       Spacer(1, 3 * mm),
       P("Den gamle danske folder skrev 0,2–2.300 W og at garantien bortfaldt over 2.300 W. Typeskiltet angiver 3.600 W. "
         "Skiltet siger også, at garantien bortfalder ved indgreb i måleren. Adressen www.sparel.dk/sparometer på skiltet "
         "virker ikke længere.", "small"),
       ]

# ---------------- 3. Brug uden PC
st += [P("3. Brug af måleren uden PC", "h1"),
       P("Måleren har tre knapper: <b>FUNKTION</b>, <b>TID</b> og <b>START/STOP</b>. Den kan bruges helt uden PC."),
       P("Lav en måling", "h2")] + steps([
           "Sæt Spar'o'meteret i stikkontakten.",
           "Sæt apparatets stik i Spar'o'meteret. Målingen starter med det samme.",
           "Displayet viser den aktuelle effekt i watt og prisen pr. år, hvis apparatet kørte sådan døgnet rundt.",
           "Tryk på <b>FUNKTION</b> for at bladre mellem kWh, pris for perioden, laveste og højeste effekt, ampere, volt og aktuel effekt.",
           "Tryk på <b>TID</b> for at skifte mellem REC TIME (tid siden start) og ON TIME (den tid apparatet har brugt strøm).",
           "Hold <b>START/STOP</b> inde et par sekunder for at nulstille, når du vil lave en ny måling."]) + [
       P("Indstil elprisen", "h2")] + steps([
           "Hold <b>TID</b> og <b>FUNKTION</b> inde samtidig, til prisen blinker i displayet.",
           "<b>START/STOP</b> øger det tal, der blinker. <b>TID</b> flytter ét ciffer til venstre.",
           "Hold <b>TID</b> og <b>FUNKTION</b> inde igen for at gemme.",
       ]) + [P("Elprisen kan også sættes fra PC-programmet, hvilket er lettere.", "small"),
       P("Indstil loginterval på måleren", "h2"),
       P("Hold <b>START/STOP</b> og <b>FUNKTION</b> inde i 3 sekunder. Skift interval med <b>START/STOP</b> "
         "(1, 2, 3, 4, 5, 6, 10, 12, 15, 20, 30 eller 60 min), og hold de to knapper inde i 3 sekunder igen for at gemme. "
         "Intervallet kan også sættes fra PC-programmet."),
       P("Vælg måleperiode", "h2"),
       P("Som standard måler den i 1 døgn. Hold <b>START/STOP</b> og <b>TID</b> inde samtidig, og vælg med "
         "<b>START/STOP</b> mellem 1 døgn, 7 døgn, 30 døgn eller 0 døgn (= valgfri periode fra START til STOP). "
         "Hold de to knapper inde igen for at gemme. Ved fast periode kan målingen ikke stoppes før tid."),
       ]

# ---------------- 4. Installation
st += [P("4. Installation på Windows 11", "h1"),
       P("Programmet <b>SparOmeter til Windows</b> ligger i mappen <i>sparOmeter\\SparOmeterWin</i>. Det skal ikke "
         "installeres: det bruger .NET Framework, som allerede er en del af Windows 11."),
       P("Den nyeste version af programmet, en Android-app til samme måler, kildekoden og denne manual kan hentes på "
         "<b>github.com/Anped/sparometer</b> under <i>Releases</i>. Alt er open source under MIT-licensen."),
       table([["Fil", "Indhold"],
              ["SparOmeter.exe", "Selve programmet. Dobbeltklik for at starte."],
              ["LÆS MIG.txt", "Kort vejledning"],
              ["src\\Meter.cs, MainForm.cs, XlsxWriter.cs", "Kildekode (kommunikation, brugerflade, Excel-eksport)"],
              ["build.bat", "Bygger SparOmeter.exe igen fra kildekoden med Windows' egen compiler"]],
             [60 * mm, 110 * mm], mono_cols=(0,)),
       P("Første start", "h2"),
       P("Programmet er ikke digitalt signeret, så Windows kan vise <i>\"Windows beskyttede din pc\"</i>. "
         "Klik på <b>Flere oplysninger</b> og derefter <b>Kør alligevel</b>."),
       P("Driver til USB-kablet", "h2"),
       P("Kablet bruger Prolific-chippen <b>PL2303TA</b>. Windows 11 installerer automatisk en ny Prolific-driver, "
         "der <b>bevidst afviser</b> denne chip. Så står der i Enhedshåndtering:"),
       codeblock("PL2303TA DO NOT SUPPORT WINDOWS 11 OR LATER, PLEASE CONTACT YOUR SUPPLIER."),
       Spacer(1, 3 * mm),
       P("Løsningen er at vælge en ældre driver:")] + steps([
           "Højreklik på Start og åbn <b>Enhedshåndtering</b>. Fold <b>Porte (COM &amp; LPT)</b> ud.",
           "Højreklik på porten og vælg <b>Opdater driver</b> → <b>Gennemse min computer efter drivere</b> → "
           "<b>Lad mig vælge på en liste</b>.",
           "Vælg en ældre Prolific-version (3.3.x–3.8.x, ikke 3.9 eller nyere). Findes der ingen, skal en ældre "
           "Prolific-driver installeres først.",
           "Tag kablet ud og ind igen. Porten skal nu hedde <b>Prolific USB-to-Serial Comm Port (COMx)</b> uden gult udråbstegn."]) + [
       box([P("Windows Update kan senere lægge den nye driver på igen. Kommer fejlen tilbage, så gentag trinene ovenfor.", "body")], "warn"),
       ]

# ---------------- 5. Programmet
st += [P("5. Programmet trin for trin", "h1"),
       P("Øverst vælger du COM-port. Tryk <b>Find måleren automatisk</b>, så afprøver programmet alle porte og vælger "
         "den, hvor måleren svarer. Programmet husker porten til næste gang. Når forbindelsen er i orden, står der "
         "fx <font color='#2E7D32'>✔ nzr4SEM16_S_v1.12 på COM6</font>."),
       P("Måleren skal sidde i en stikkontakt, når den skal kommunikere med PC'en.", "small"),
       P("Live-måling", "h2"),
       P("Viser effekt, strøm, spænding og frekvens og tegner en graf, så længe målingen kører. Tryk <b>Start live-måling</b> "
         "og <b>Stop live-måling</b>. Der kan komme et kort hul i grafen, når programmet genopretter forbindelsen; det er normalt."),
       picture("img/live.jpg", 150, "Live-måling af et apparat på ca. 50 W."),
       P("Status og indstillinger", "h2"),
       P("<b>Læs status fra måleren</b> henter ur, navn, loginterval, logget tid, forbrug, laveste og højeste effekt, elpris, "
         "priser, oppetid, serienummer og softwareversion. Det tager 10–20 sekunder. I højre side kan du:"),
       ] + bullets([
           "<b>Sætte urets dato og tid til PC'ens.</b> Gør det altid før en ny måling, hvis måleren har været uden strøm: så står uret på 01-01-2000.",
           "Ændre <b>loginterval</b>. Brug en af de værdier måleren understøtter: 1, 2, 3, 4, 5, 6, 10, 12, 15, 20, 30 eller 60 min.",
           "Give måleren et <b>navn</b> (maks. 30 tegn, fx apparatets navn).",
           "Sætte <b>elprisen</b> i kr/kWh (fx 2,450).",
           "Vælge <b>måleperiode</b> (1, 7 eller 30 døgn eller valgfri)."]) + [
       picture("img/status.jpg", 150, "Status læst fra måleren. Uret står på år 2000, fordi måleren har været uden strøm."),
       P("Logning og data", "h2"),
       ] + bullets([
           "<b>Slet gammel log og start ny</b>: sletter loggen i måleren, stiller uret, sætter interval og navn. Måleren "
           "begynder selv at logge med det samme.",
           "<b>Stop logning</b>: stopper loggeren.",
           "<b>Hent logdata fra måleren</b>: henter alle målinger og viser graf, tabel, samlet forbrug i kWh, gennemsnit, "
           "min/maks og pris. En rå kopi gemmes automatisk i <i>Dokumenter\\SparOmeter</i>.",
           "<b>Eksportér til Excel</b>: gemmer en rigtig Excel-fil (.xlsx) med overskrifter. Se afsnit 7.",
           "<b>Gem rå data</b> og <b>Åbn gemt rå fil</b>: gem og genindlæs en måling. Du kan også trække en .raw-fil over SparOmeter.exe."]) + [
       picture("img/log.jpg", 150, "Logdata hentet fra måleren med 1 minuts interval. (Billedet er fra en ældre version, hvor eksportknappen hed \"Eksportér til CSV\". Den nyeste version har også en kolonne for sommertid.)"),
       P("Kommunikation", "h2"),
       P("Viser al trafik mellem PC og måler. Bruges til fejlsøgning. Her kan du også læse en enkelt værdi manuelt "
         "med en OBIS-kode, fx <font face='Mono'>1.7.1</font> for effekt. Se protokolbeskrivelsen for alle koder."),
       ]

# ---------------- 6. Måling med logning
st += [P("6. Sådan laver du en måling med logning", "h1"),
       P("Sådan finder du fx ud af, hvad en fryser, et fjernsyn eller en router bruger over et døgn:")] + steps([
           "Sæt måleren i en stikkontakt ved PC'en og forbind USB-kablet.",
           "Start programmet og tryk <b>Find måleren automatisk</b>.",
           "Hent evt. gamle data først (<b>Hent logdata</b>), hvis du vil gemme dem.",
           "Under <b>Logning og data</b>: vælg interval og skriv et navn, fx \"Fryser\". Tryk <b>Slet gammel log og start ny</b>.",
           "Tag USB-kablet ud, og flyt måleren til apparatet. Sæt den i stikkontakten og apparatet i måleren.",
           "Lad den måle så længe du ønsker.",
           "Flyt måleren tilbage til PC'en, forbind kablet og tryk <b>Hent logdata fra måleren</b>.",
           "Se resultatet, og eksportér evt. til Excel."]) + [
       P("Vælg interval efter måleperiode", "h2"),
       table([["Måleperiode", "Anbefalet interval", "Antal målinger", "Hukommelsen rækker til"],
              ["Op til et par timer", "1 min", "60 pr. time", "ca. 9 døgn"],
              ["1 døgn", "5 min", "288", "ca. 48 døgn"],
              ["1 uge", "15 min", "672", "ca. 145 døgn"],
              ["1 måned", "60 min", "720", "over 1 år"]],
             [42 * mm, 38 * mm, 40 * mm, 50 * mm]),
       Spacer(1, 3 * mm),
       box([P("<b>Godt at vide om logningen</b>", "body")] + bullets([
           "Måleren logger <b>automatisk</b>, så snart den får strøm, og starter selv forfra efter <b>Slet gammel log</b>. "
           "Der er ingen separat start-knap.",
           "Hvis måleren mister strømmen, nulstilles uret til 01-01-2000. Tidspunkterne i loggen bliver så forkerte, "
           "men målingerne er stadig gyldige.",
           "Når hukommelsen (ca. 14.000 målepunkter) er fuld, stopper loggen. Gamle data bliver ikke overskrevet.",
           "Hentning af logdata tager ca. 0,05 sekund pr. måling: 700 målinger tager under et minut. NZR angiver op til "
           "30 minutter for en helt fuld hukommelse."])),
       ]

st += [P("7. Eksport til Excel", "h1"),
       P("<b>Eksportér til Excel…</b> under <i>Logning og data</i> gemmer en Excel-projektmappe (.xlsx). Filen åbner direkte i "
         "Excel med rigtige datoer og tal, så du kan lave grafer, summer og pivottabeller uden at rette noget."),
       P("Arket \"Målinger\"", "h2"),
       P("Første række er overskrifter i fed skrift. Rækken bliver stående øverst, når du ruller, og der er filter på alle kolonner."),
       table([["Kolonne", "Indhold"],
              ["Serie", "Nummer på måleserien. Ny serie, hvis loggen er genstartet eller intervallet ændret"],
              ["Tidspunkt (dansk tid)", "Dato og klokkeslæt i dansk tid, med sommertid når den gælder"],
              ["Tidspunkt (UTC)", "Samme tidspunkt i UTC. Entydig, også i timen der kommer to gange om efteråret"],
              ["Sommertid", "Ja / Nej"],
              ["Effekt (W)", "Gennemsnitlig effekt i intervallet"],
              ["Strøm (A)", ""],
              ["Spænding (V)", ""],
              ["Energi i interval (Wh)", "Effekt × interval"],
              ["Energi akkumuleret (kWh)", "Samlet forbrug fra seriens start"],
              ["Pris akkumuleret (kr)", "Kun med, hvis elprisen er læst fra måleren"]],
             [52 * mm, 118 * mm]),
       P("Arket \"Info\"", "h2"),
       P("Måler, navn, antal målinger, første og sidste måling, samlet forbrug, gennemsnitlig effekt, elpris, pris for perioden, "
         "pris pr. år og en linje pr. måleserie med interval og målerens starttid."),
       P("CSV i stedet", "h2"),
       P("Vælg <i>CSV, semikolonsepareret</i> i gem-dialogen for en tekstfil med de samme kolonner. Den bruger semikolon og "
         "decimalkomma og passer til dansk Excel."),
       ]

st += [P("8. Sommer- og vintertid", "h1"),
       P("Måleren gemmer tidspunkter i sit eget ur, og hver måleserie har et <b>sæsonciffer</b>, der fortæller, om uret gik "
         "efter normaltid (vintertid) eller sommertid. Programmet bruger det til at regne alle tidspunkter om til korrekt dansk tid:"),
       ] + bullets([
           "<b>Om efteråret</b> (uret stilles fra 03:00 til 02:00) kommer timen 02:00–03:00 to gange. Begge vises; kolonnen "
           "<i>Sommertid</i> og UTC-tiden skelner dem. Grafen tegnes uden knæk.",
           "<b>Om foråret</b> (uret stilles fra 02:00 til 03:00) springes 02:00–03:00 over.",
           "Går en måling hen over et skift, skriver programmet en advarsel over grafen: "
           "<i>\"Målingen går hen over et skift mellem sommer- og vintertid – tidspunkterne er korrigeret\"</i>.",
           "Når programmet stiller målerens ur, bruges PC'ens tid (dansk tid, med sommertid når den gælder). Er det tæt på midnat, "
           "venter programmet et øjeblik, så dato og klokkeslæt ikke kommer fra hver sin dag."]) + [
       box([P("<b>Ikke afprøvet:</b> om måleren selv skifter mellem sommer- og vintertid. Gamle logdata fra juni har sæsoncifferet "
              "for sommertid, hvilket tyder på det. Er du i tvivl, så stil uret igen efter et tidsskift, før du starter en ny måling.", "body")], "warn"),
       ]

st += [P("9. Batteri og ur", "h1"),
       P("Måleren har en indbygget lithium-knapcelle, der holder uret i gang, når måleren er taget ud af stikkontakten. "
         "Logdata, elpris og andre indstillinger ligger i en hukommelse, der ikke bruger batteriet."),
       Table([[Image("img/batteri.jpg", width=55 * mm, height=73.3 * mm),
               [P("<b>Batteriet i din måler</b>", "body")] + bullets([
                   "Type: <b>CR1620</b> (Renata, Swiss Made)",
                   "Mål: 16 mm diameter × 2,0 mm",
                   "Spænding: 3 V nominelt, ca. 60–75 mAh",
                   "Monteret lodret med to punktsvejsede loddeflige",
                   "Målt 16-12-2026: <b>2,05 V</b>, dvs. brugt op"])]],
             colWidths=[60 * mm, 110 * mm], style=[("VALIGN", (0, 0), (-1, -1), "TOP")]),
       P("NZR's datablad for SEM 16+ USB nævner 3 V / 125 mAh. Den danske Duelco-udgave har altså en mindre celle.", "small"),
       P("Hvor længe holder et nyt batteri?", "h2"),
       P("Batteriet bruges kun, når måleren er uden strøm. Når den sidder i en stikkontakt, hviler batteriet. Det præcise "
         "strømforbrug til uret er ikke oplyst, men et realtidsur bruger typisk omkring 1 µA eller mindre. Med 60–75 mAh giver "
         "det et overslag på <b>5–10 år</b>, hvis måleren mest ligger i en skuffe, og længere, hvis den ofte sidder i stikkontakten. "
         "En lithium-knapcelle mister også ca. 1 % om året af sig selv, så efter omkring 10 år er den under alle omstændigheder ved "
         "at være brugt. Måleren er anbefalet af Elsparefonden, som blev nedlagt i 2010, så det gamle batteri har holdt i mange år."),
       P("Tjek om batteriet er brugt op", "h2")] + steps([
           "Tryk <b>Sæt urets dato og tid til PC'ens</b> under <i>Status og indstillinger</i>.",
           "Tag måleren ud af stikkontakten i et par minutter.",
           "Sæt den i igen og tryk <b>Læs status fra måleren</b>.",
           "Viser <i>Målerens ur</i> stadig den rigtige tid, er batteriet i orden. Står der 01-01-2000, er batteriet brugt op."]) + [
       P("Har du et multimeter, kan du også måle direkte på fligene, når kabinettet er åbent: en frisk celle giver ca. 3,0–3,2 V; "
         "under 2,5 V er den brugt op.", "small"),
       KeepTogether([P("Polaritet: hvilken vej batteriet vender", "h2"),
       picture("img/polaritet.jpg", 120, "Batteriet set ovenfra med kabinettet åbent. Rød: plus-siden. Blå: minus-siden.")]),
       table([["Pol", "Sådan kendes den", "Placering i måleren"],
              ["<b>+ Plus</b>", "Den store, flade side med teksten (SWISS MADE, CR1620)", "Vender ind mod printets midte, væk fra de grå kondensatorer"],
              ["<b>− Minus</b>", "Den mindre side med en hævet kant/ring rundt om", "Vender mod de to grå kondensatorer"]],
             [24 * mm, 66 * mm, 80 * mm]),
       Spacer(1, 3 * mm),
       box([P("<b>Kontrollér før du lodder:</b> Placeringen er aflæst på billeder af din måler. Tag dit eget billede, før du "
              "fjerner den gamle celle, og sæt evt. en tusch-prik på printet ved plus-fligen. Mål med multimeter på den nye celle, "
              "når den er loddet i: rød pind på fligen på tekstsiden og sort på den anden skal give ca. +3 V. Vender batteriet forkert, "
              "kan uret ikke gå, og i værste fald kan cellen blive varm.", "body")], "warn"),
       Spacer(1, 3 * mm),
       P("Skift batteriet selv", "h2"),
       P("Batteriet er ikke beregnet til at blive skiftet af brugeren, men kan du lodde, kan det lade sig gøre. Køb en "
         "<b>CR1620 med loddeflige</b> (\"CR1620 with solder tabs\"), helst til lodret montering. Mål afstanden mellem fligene "
         "på printet, og sammenlign med databladet, før du bestiller."),
       ] + bullets([
           "<b>Måleren sidder direkte på 230 V.</b> Åbn den kun, når den har været ude af stikkontakten et stykke tid.",
           "Tag et billede af, hvilken vej cellen vender, før du fjerner den. Plus-siden er den store flade side med teksten.",
           "<b>Lod aldrig direkte på selve cellen</b>: varmen kan få en lithiumcelle til at lække eller eksplodere. De gamle "
           "flige er punktsvejsede og kan ikke genbruges. Lod kun på fligene, og hurtigt.",
           "Findes der ikke en med flige, kan en lille holder til CR1620 forbindes til loddepunkterne med korte ledninger. "
           "Den skal sidde fast og isoleret fra 230 V-delen af printet.",
           "Sørg for at ingen ledninger kommer i klemme, og at kabinettet lukker helt tæt, før måleren sættes i stikkontakten igen.",
           "NZR skriver, at en beskadiget måler ikke kan repareres af brugeren. Du gør det på eget ansvar.",
           "Efter skiftet: stil uret fra programmet."]) + [
       P("Uden batteri virker måleren fortsat. Du skal bare stille uret, hver gang den har været uden strøm, ellers får loggen "
         "tidspunkter fra år 2000.", "small"),
       ]

# ---------------- 10. Fejlfinding
st += [P("10. Fejlfinding", "h1"),
       table([["Problem", "Årsag og løsning"],
              ["Ingen COM-porte vises", "Kablet er ikke sat i, eller driveren mangler. Sæt kablet i og tryk <b>Opdatér</b>."],
              ["\"PL2303TA DO NOT SUPPORT WINDOWS 11\"", "Vælg en ældre Prolific-driver (afsnit 4)."],
              ["\"A device which does not exist was specified\"", "Porten findes i Windows, men driveren virker ikke. Samme løsning som ovenfor."],
              ["\"Intet svar fra måleren\"", "Måleren skal sidde i en stikkontakt. Tjek at den rigtige COM-port er valgt."],
              ["\"The write timed out\"", "Den valgte port er ikke måleren (ofte en Bluetooth-port). Vælg en anden."],
              ["ERROR_invalid_command under live-måling", "Normalt. Måleren afviser gentagne aflæsninger; programmet genåbner selv forbindelsen."],
              ["Forkerte datoer i loggen (år 2000)", "Uret er nulstillet efter strømafbrydelse. Stil uret før næste måling, og tjek batteriet (afsnit 9)."],
              ["Tidspunkter forskudt en time", "Målerens ur er ikke stillet efter et tidsskift. Stil uret og start en ny måling."],
              ["\"Kunne ikke gemme filen. Er den åben i Excel?\"", "Luk filen i Excel og eksportér igen."],
              ["\"Måleren sendte ingen logdata\"", "Der er endnu ikke gået et helt interval siden loggen blev startet."],
              ["Windows blokerer programmet", "Klik <b>Flere oplysninger</b> → <b>Kør alligevel</b>."]],
             [62 * mm, 108 * mm]),
       ]

# ---------------- 8. Gode råd
st += [P("11. Gode råd om måling", "h1")] + bullets([
    "Mål apparater, der kører hele tiden (køleskab, fryser, router, tv i standby), i mindst et døgn. Så kommer alle "
    "tænd/sluk-perioder med.",
    "Apparater der bruges en gang ad gangen (vaskemaskine, elkedel), måles bedst for én hel brug.",
    "Brug \"Pris pr. år\" til at finde de største standby-syndere.",
    "Kontrollér at elprisen i måleren passer med din aktuelle pris, ellers bliver prisberegningerne forkerte.",
    "Belast aldrig måleren med mere end 3.600 W.",
    "Måleren har ikke jord: mål kun apparater med jordstik kortvarigt og under opsyn (se afsnit 1)."]) + [
    Spacer(1, 8 * mm),
    P("Kilder: typeskiltet på din måler (Duelco SEM-10-SER-UJ), NZR datablad SEM16+ USB (12/2017), NZR brugermanual SEM 16+ / SEM 16+ USB, dansk Sparometer-folder "
      "(S.L. Electric) og målinger foretaget med din måler december 2026.", "small")]

build(sys.argv[1] if len(sys.argv) > 1 else "SparOmeter Brugermanual.pdf", st, "Spar'o'meter – Brugermanual",
      "Spar'o'meter SEM16+ USB · Brugermanual")
print("ok")
