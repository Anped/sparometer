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

## Signering

APK'en signeres med en fast nøgle, så nye versioner kan installeres oven på den gamle uden at afinstallere.
Nøglen ligger som to hemmeligheder i GitHub (*Settings → Secrets and variables → Actions*):

* `SPAROMETER_KEYSTORE`: keystore-filen (PKCS12) som base64
* `SPAROMETER_KEYSTORE_PASSWORD`: adgangskoden (bruges både til filen og nøglen, alias `sparometer`)

Mangler de, bygges en debug-udgave med en tilfældig nøgle. Forks skal lave deres egen nøgle:

    keytool -genkeypair -keystore min.p12 -storetype PKCS12 -alias sparometer -keyalg RSA -keysize 4096 -validity 36500
    base64 -w0 min.p12
