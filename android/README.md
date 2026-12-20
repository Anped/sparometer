# SparOmeter til Android

Android-app til Spar'o'meter med kommunikation (Duelco SEM-10-SER-UJ / NZR SEM16).
Forbind måleren til telefonen med et USB-C-seriel-kabel (CH340, FTDI, CP210x eller Prolific PL2303).

* **Live** – effekt, strøm, spænding og frekvens med graf
* **Status** – læs målerens status; stil ur, interval, navn, elpris og måleperiode
* **Logdata** – hent logdata, graf og tabel, eksport til Excel (.xlsx) eller CSV, start/stop logning
* **Log** – al kommunikation med måleren (fejlsøgning)

APK-filen bygges automatisk af GitHub Actions og ligger under *Releases → seneste*.

Protokollen er beskrevet i *SparOmeter Protokolbeskrivelse.pdf*. Bygget på
[usb-serial-for-android](https://github.com/mik3y/usb-serial-for-android) (MIT).
