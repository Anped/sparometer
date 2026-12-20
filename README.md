# SparOmeter

Programmer og dokumentation til **Spar'o'meter med kommunikation**: den danske elmåler fra Elsparefonden/Duelco
(varenr. SEM-10-SER-UJ) med NZR SEM16+ USB indeni. Måleren sættes i en stikkontakt, og man måler et apparat
ad gangen: effekt, strøm, spænding, energi og pris, plus en log over forbruget med tidsstempler.

Det oprindelige Windows-program er gammelt, og Elsparefonden blev nedlagt i 2010. Her er nye programmer til Windows 10/11
og Android.

## Hent

Gå til **[Releases → seneste](../../releases/tag/seneste)**:

| Fil | Til |
|---|---|
| `SparOmeter-Windows.zip` | Windows 10/11. Pak ud og start `SparOmeter.exe`. Ingen installation. |
| `SparOmeter.apk` | Android 8 eller nyere med USB-OTG (USB-C). |
| `SparOmeter-Brugermanual.pdf` | Brugermanual på dansk: brug, Windows-driver, sommertid, Excel-eksport og batteri. |
| `SparOmeter-Protokolbeskrivelse.pdf` | Teknisk beskrivelse af målerens serielle protokol. |

Filerne bygges automatisk af GitHub Actions, hver gang koden ændres.

## Hvad kan programmerne

* **Live:** effekt (W), strøm (A), spænding (V) og frekvens (Hz) cirka hvert sekund, med graf.
* **Status:** læs målerens ur, interval, logget tid, kWh, min/maks effekt, elpris og serienummer. Stil uret,
  loginterval, navn, elpris og måleperiode.
* **Logdata:** start en ny log, hent alle målinger, vis graf og tabel, eksportér til Excel (`.xlsx`) eller CSV.
  Tidsstempler håndterer skift mellem sommer- og vintertid.
* **Log/Kommunikation:** al trafik til og fra måleren, nyttig til fejlsøgning.

## Kabler

Måleren har et USB-kabel med en USB-seriel-chip. Begge programmer virker med Prolific PL2303, FTDI, CH340 og CP210x.
Testet med det originale PL2303TA-kabel på Windows 11 og et FTDI FT232R USB-C-kabel på Android.

PL2303TA-kabler afvises af den nyeste Prolific-driver på Windows 11. Brugermanualen viser, hvordan man vælger
en ældre driver.

## Mapper

| Mappe | Indhold |
|---|---|
| `windows/` | C# (.NET Framework 4.x, WinForms). `build.bat` bygger med den compiler der følger med Windows. |
| `android/` | Kotlin og Jetpack Compose. Bruger [usb-serial-for-android](https://github.com/mik3y/usb-serial-for-android) (MIT). |
| `docs/` | De to PDF'er. `docs/kilde/` har Python-scripts (reportlab) og billeder, som PDF'erne laves fra. |

## Kilder og tak

Protokollen er ikke offentligt dokumenteret af producenten. Viden om den kommer fra:

* **Hans Schou: [`sparometer`](https://github.com/hanschou/sparometer)**, et kommandolinjeprogram til Linux skrevet i C
  (GPL), se også [schou.dk/linux/sparometer](https://schou.dk/linux/sparometer/). Hans Schou lavede det ud fra
  kildekoden til det oprindelige Windows-program.
* **Elsparefonden / Teknologisk Institut: det oprindelige Windows-program** (`COM_Class.cs`, `Logdata_class.cs`),
  som Elsparefonden udgav under GPL v2. Det lå på sparel.teknologisk.dk, der ikke findes mere. En kopi ligger på
  [schou.dk](https://schou.dk/linux/sparometer/download/sparometer-windows-source.zip).
* **NZR:** datablad og brugermanual til SEM 16+ / SEM 16+ USB.
* **VDEW-Lastenheft "Elektronische Lastgangzähler"** for formatet på logdata (lastprofil P.01).
* **IEC 62056-21**, som protokollen ligner.
* **Egne målinger** på en Duelco SEM-10-SER-UJ med firmware `nzr4SEM16_S_v1.12`, december 2026. Flere ting i
  protokolbeskrivelsen, fx at måleren afviser kommandoer efter en pause, er fundet her og står ikke i kilderne ovenfor.

Koden i dette repository er skrevet fra bunden. Der er ikke kopieret kode fra de to GPL-programmer; de er kun
brugt til at forstå protokollen.

Programmerne er skrevet med hjælp fra Claude (Anthropic).

## Licens

[MIT](LICENSE): du må frit bruge, ændre og dele koden og dokumenterne, også kommercielt, så længe
licensteksten følger med. Der gives ingen garanti.

*Spar'o'meter, Duelco og NZR er varemærker tilhørende deres ejere. Projektet har ingen forbindelse til dem.*
