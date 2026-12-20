package dk.sparometer.android

import android.app.Application
import android.net.Uri
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateListOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.lifecycle.AndroidViewModel
import androidx.lifecycle.viewModelScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.delay
import kotlinx.coroutines.isActive
import kotlinx.coroutines.launch
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import kotlinx.coroutines.withContext
import java.io.File
import java.time.LocalDateTime
import java.time.ZoneOffset
import java.time.format.DateTimeFormatter

data class StatusItem(val label: String, val value: String)
data class LivePoint(val epochMs: Long, val watt: Double)

class MeterViewModel(app: Application) : AndroidViewModel(app) {
    private val link = UsbLink(app)
    private val mutex = Mutex()
    private val prefs = app.getSharedPreferences("sparometer", 0)
    private val dk = MeterValue.DK
    private val dtFmt = DateTimeFormatter.ofPattern("dd-MM-yyyy HH:mm", dk)

    // --- tilstand til brugerfladen
    var busy by mutableStateOf(false); private set
    var statusText by mutableStateOf("Sæt kablet i telefonen og måleren i en stikkontakt."); private set
    var cableText by mutableStateOf(""); private set
    var meterId by mutableStateOf<String?>(null); private set
    var errorText by mutableStateOf<String?>(null)
    var progress by mutableStateOf<Float?>(null); private set

    var liveRunning by mutableStateOf(false); private set
    var liveW by mutableStateOf(Double.NaN); private set
    var liveA by mutableStateOf(Double.NaN); private set
    var liveV by mutableStateOf(Double.NaN); private set
    var liveHz by mutableStateOf(Double.NaN); private set
    val livePoints = mutableStateListOf<LivePoint>()
    private var liveJob: Job? = null

    val statusItems = mutableStateListOf<StatusItem>()
    var intervalMin by mutableStateOf(prefs.getInt("interval", 15))
    var meterName by mutableStateOf(prefs.getString("name", "") ?: "")
    var tarifText by mutableStateOf(prefs.getString("tarif", "1,64") ?: "1,64")
    var periodIndex by mutableStateOf(0)
    var tarifKr: Double = Double.NaN; private set

    var series by mutableStateOf<List<LogSeries>>(emptyList()); private set
    var lastRaw: String? = null; private set
    var summary by mutableStateOf("Ingen data hentet endnu."); private set
    var warnings by mutableStateOf<List<String>>(emptyList()); private set

    val commLog = mutableStateListOf<String>()

    init { refreshCable() }

    fun log(s: String) {
        val line = LocalDateTime.now().format(DateTimeFormatter.ofPattern("HH:mm:ss.SSS")) + "  " + s
        viewModelScope.launch(Dispatchers.Main) {
            commLog.add(line)
            if (commLog.size > 800) repeat(commLog.size - 600) { commLog.removeAt(0) }
        }
    }

    fun refreshCable() {
        val d = link.drivers()
        cableText = if (d.isEmpty()) "Intet USB-seriel-kabel fundet" else link.describe(d.first())
    }

    private fun savePrefs() {
        prefs.edit().putInt("interval", intervalMin).putString("name", meterName).putString("tarif", tarifText).apply()
    }

    /** Kører en handling mod måleren i baggrunden. */
    private fun run(what: String, mode: MeterMode, block: suspend (MeterSession) -> Unit, after: (() -> Unit)? = null) {
        if (busy) return
        busy = true
        statusText = "$what…"
        log("=== $what ===")
        viewModelScope.launch {
            try {
                withContext(Dispatchers.IO) { session(mode) { block(it) } }
                statusText = "$what – færdig."
                after?.invoke()
            } catch (e: Exception) {
                val msg = e.message ?: e.toString()
                log("FEJL: $msg")
                statusText = "$what mislykkedes."
                errorText = msg
            } finally {
                busy = false
                progress = null
            }
        }
    }

    private suspend fun session(mode: MeterMode, block: suspend (MeterSession) -> Unit) {
        mutex.withLock {
            val (port, desc) = link.open()
            withContext(Dispatchers.Main) { cableText = desc }
            try {
                MeterSession.open(port, mode, ::log).use { s ->
                    withContext(Dispatchers.Main) { meterId = s.productId }
                    block(s)
                }
            } finally {
                try { port.close() } catch (_: Exception) {}
            }
        }
    }

    // ------------------------------------------------------------- live
    fun toggleLive() {
        if (liveRunning) { liveJob?.cancel(); return }
        if (busy) return
        liveRunning = true
        busy = true
        livePoints.clear()
        statusText = "Live-måling kører…"
        log("=== Live-måling ===")
        liveJob = viewModelScope.launch(Dispatchers.IO) {
            try {
                mutex.withLock {
                    val (port, desc) = link.open()
                    withContext(Dispatchers.Main) { cableText = desc }
                    var s: MeterSession? = null
                    var failures = 0
                    try {
                        // Måleren afviser (ERROR_invalid_command) nye aflæsninger efter et stykke tid i samme
                        // forbindelse; så åbnes forbindelsen igen.
                        while (isActive) {
                            try {
                                if (s == null) {
                                    s = MeterSession.open(port, MeterMode.PROGRAMMING_9600, ::log)
                                    val id = s.productId
                                    withContext(Dispatchers.Main) { meterId = id }
                                }
                                val w = MeterValue.number(s.read("1.7.1"))
                                val a = MeterValue.number(s.read("11.7"))
                                val v = MeterValue.number(s.read("12.7"))
                                val hz = MeterValue.number(s.read("14.7"))
                                failures = 0
                                val now = System.currentTimeMillis()
                                withContext(Dispatchers.Main) {
                                    liveW = w; liveA = a; liveV = v; liveHz = hz
                                    if (!w.isNaN()) livePoints.add(LivePoint(now, w))
                                    if (livePoints.size > 7200) livePoints.removeAt(0)
                                }
                            } catch (e: MeterException) {
                                failures++
                                log("Genåbner forbindelsen (${e.message})")
                                try { s?.close() } catch (_: Exception) {}
                                s = null
                                if (failures >= 4) throw e
                                delay(300)
                            }
                        }
                    } finally {
                        try { s?.close() } catch (_: Exception) {}
                        try { port.close() } catch (_: Exception) {}
                    }
                }
            } catch (e: kotlinx.coroutines.CancellationException) {
                // stoppet af brugeren
            } catch (e: Exception) {
                log("FEJL: ${e.message}")
                withContext(Dispatchers.Main) { errorText = e.message }
            } finally {
                withContext(kotlinx.coroutines.NonCancellable + Dispatchers.Main) {
                    liveRunning = false
                    busy = false
                    statusText = "Live-måling stoppet."
                }
            }
        }
    }

    // ------------------------------------------------------------- status
    private val statusObis = listOf(
        "0.9.2" to "Dato", "0.9.1" to "Tid", "128.128" to "Navn/tekst", "0.8.4" to "Loginterval",
        "130.130" to "Logget tid", "130.128" to "Måleperiode", "1.8.1" to "Forbrug siden nulstilling",
        "1.3.1" to "Laveste effekt", "1.6.1" to "Højeste effekt", "129.128" to "Elpris (tarif)",
        "129.130" to "Pris for perioden", "129.129" to "Pris pr. år (ved nuv. effekt)",
        "130.131" to "Oppetid", "96.1.0" to "Serienummer", "0.2.0" to "Softwareversion"
    )

    fun readStatus() {
        val vals = linkedMapOf<String, String>()
        run("Læser status", MeterMode.PROGRAMMING_300, { s ->
            statusObis.forEachIndexed { i, (obis, _) ->
                withContext(Dispatchers.Main) { progress = (i + 1f) / statusObis.size }
                vals[obis] = try { s.read(obis) } catch (e: MeterException) { "(${e.message})" }
            }
        }) {
            statusItems.clear()
            meterId?.let { statusItems.add(StatusItem("Produkt-ID", it)) }
            val dt = MeterValue.dateTimeOf(vals["0.9.2"], vals["0.9.1"])
            if (dt != null) {
                val diff = java.time.Duration.between(LocalDateTime.now(), dt).seconds
                val note = when {
                    dt.year <= 2000 -> "  (ikke stillet – uret er nulstillet)"
                    kotlin.math.abs(diff) > 60 -> "  (afviger ${MeterValue.duration(kotlin.math.abs(diff).toDouble())})"
                    else -> "  (OK)"
                }
                statusItems.add(StatusItem("Målerens ur", dt.format(DateTimeFormatter.ofPattern("dd-MM-yyyy HH:mm:ss")) + note))
            }
            for ((obis, label) in statusObis) {
                if (obis == "0.9.2" || obis == "0.9.1") continue
                val raw = vals[obis] ?: continue
                statusItems.add(StatusItem(label, pretty(obis, raw)))
                if (raw.startsWith("(")) continue
                when (obis) {
                    "128.128" -> meterName = raw.trim()
                    "129.128" -> { tarifKr = MeterValue.number(raw); if (!tarifKr.isNaN()) tarifText = MeterValue.fmt(tarifKr, 3) }
                    "0.8.4" -> MeterValue.number(raw).let { if (it in 1.0..99.0) intervalMin = it.toInt() }
                }
            }
            savePrefs()
        }
    }

    private fun pretty(obis: String, raw: String): String {
        if (raw.startsWith("(")) return raw
        val n = MeterValue.number(raw)
        val unit = MeterValue.unit(raw)
        return when (obis) {
            "130.130", "130.131" -> if (unit.startsWith("s") && !n.isNaN()) MeterValue.duration(n) else raw
            "0.8.4" -> if (n.isNaN()) raw else "${n.toInt()} min"
            "130.128" -> if (n.isNaN()) raw else if (n == 0.0) "Valgfri (start til stop)" else "${n.toInt()} døgn"
            "129.128" -> if (n.isNaN()) raw else MeterValue.fmt(n, 3) + " kr/kWh"
            "129.129", "129.130" -> if (n.isNaN()) raw else MeterValue.fmt(n, 2) + " kr"
            else -> if (!n.isNaN() && unit.isNotEmpty()) MeterValue.fmt(n, if (n % 1.0 == 0.0) 0 else 3) + " " + unit else raw
        }
    }

    // ------------------------------------------------------------- indstillinger
    fun syncClock() = run("Stiller ur", MeterMode.PROGRAMMING_300, { it.writeClock() })

    private fun intervalString(m: Int) = "%02d*min".format(m)

    fun setInterval() {
        val m = intervalMin.coerceIn(1, 99)
        savePrefs()
        run("Sætter loginterval til $m min", MeterMode.PROGRAMMING_300, { it.write("0.8.4", intervalString(m)) })
    }

    private fun cleanText(t: String) = t.filter { it.code in 32..126 && it != '(' && it != ')' }.take(30)

    fun setName() {
        val n = cleanText(meterName)
        meterName = n
        savePrefs()
        run("Sætter navn", MeterMode.PROGRAMMING_300, { it.write("128.128", n) })
    }

    fun setTarif() {
        val v = tarifText.replace(',', '.').trim().toDoubleOrNull()
        if (v == null || v < 0 || v > 9.999) { errorText = "Skriv elprisen i kr. pr. kWh, fx 1,64 (mellem 0 og 9,999)."; return }
        savePrefs()
        run("Sætter elpris", MeterMode.PROGRAMMING_300, { it.write("129.128", String.format(java.util.Locale.ROOT, "%.3f", v)) }) {
            tarifKr = v
        }
    }

    fun setPeriod() {
        val d = listOf(1, 7, 30, 0)[periodIndex.coerceIn(0, 3)]
        run("Sætter måleperiode", MeterMode.PROGRAMMING_9600, { it.write("130.128", d.toString().padStart(2) + "*Tage") })
    }

    // ------------------------------------------------------------- logning
    fun startNewLog() {
        if (busy) return
        val iv = intervalMin.coerceIn(1, 99)
        val name = cleanText(meterName)
        savePrefs()
        busy = true
        statusText = "Starter ny logning…"
        viewModelScope.launch {
            try {
                withContext(Dispatchers.IO) {
                    log("=== Sletter log ===")
                    session(MeterMode.MANUFACTURER_9600) { it.execute("131.132", "zero") }
                    delay(1500)
                    log("=== Indstiller ur, interval og navn ===")
                    session(MeterMode.PROGRAMMING_300) { s ->
                        s.writeClock()
                        s.write("0.8.4", intervalString(iv))
                        if (name.isNotEmpty()) s.write("128.128", name)
                    }
                    delay(1500)
                    log("=== Starter logning ===")
                    session(MeterMode.MANUFACTURER_9600) { s ->
                        // Måleren starter selv igen efter nulstilling; NAK betyder at den allerede logger.
                        try { s.execute("131.130", "start") } catch (e: MeterException) {
                            log("Start afvist (${e.message}) – måleren logger formentlig allerede")
                        }
                    }
                }
                statusText = "Logning kører fra ${LocalDateTime.now().format(dtFmt)} med $iv min interval."
            } catch (e: Exception) {
                log("FEJL: ${e.message}")
                statusText = "Start af logning mislykkedes."
                errorText = e.message
            } finally {
                busy = false
            }
        }
    }

    fun stopLog() = run("Stopper logning", MeterMode.MANUFACTURER_9600, { it.execute("131.131", "stop") })

    fun getLogData() {
        if (busy) return
        busy = true
        statusText = "Henter logdata…"
        viewModelScope.launch {
            try {
                var expected = 0
                val raw = withContext(Dispatchers.IO) {
                    log("=== Læser logstatus ===")
                    session(MeterMode.PROGRAMMING_300) { s ->
                        try {
                            val secs = MeterValue.number(s.read("130.130"))
                            val iv = MeterValue.number(s.read("0.8.4"))
                            if (!secs.isNaN() && !iv.isNaN() && iv > 0) expected = (secs / (iv * 60) * 18 + 60).toInt()
                            val t = MeterValue.number(s.read("129.128"))
                            if (!t.isNaN()) tarifKr = t
                        } catch (e: MeterException) { log("Kunne ikke læse logstatus: ${e.message}") }
                    }
                    delay(800)
                    log("=== Henter logdata ===")
                    var result = ""
                    session(MeterMode.PROGRAMMING_9600) { s ->
                        result = s.readLogData { n ->
                            viewModelScope.launch(Dispatchers.Main) {
                                progress = if (expected > 0) (n.toFloat() / expected).coerceAtMost(1f) else null
                                statusText = "Henter logdata… " + MeterValue.fmt(n / 1024.0, 1) + " kB"
                            }
                        }
                    }
                    result
                }
                loadRaw(raw)
                try {
                    val f = File(getApplication<Application>().filesDir,
                        "logdata_" + LocalDateTime.now().format(DateTimeFormatter.ofPattern("yyyy-MM-dd_HHmmss")) + ".raw")
                    f.writeText(raw, Charsets.ISO_8859_1)
                    log("Rå data gemt: ${f.name}")
                } catch (_: Exception) {}
                statusText = "Logdata hentet."
            } catch (e: Exception) {
                log("FEJL: ${e.message}")
                statusText = "Hentning af logdata mislykkedes."
                errorText = e.message
            } finally {
                busy = false
                progress = null
            }
        }
    }

    fun loadRaw(raw: String) {
        lastRaw = raw
        val s = LogParser.parse(raw)
        series = s
        val all = s.flatMap { it.points }
        if (all.isEmpty()) {
            summary = "Der blev modtaget data, men ingen målinger kunne aflæses. Se fanen Kommunikation."
            warnings = emptyList(); return
        }
        val kwh = s.sumOf { it.points.last().whAccumulated } / 1000.0
        val avg = all.sumOf { it.watt } / all.size
        val sb = StringBuilder()
        sb.append("${all.size} målinger i ${s.size} serie(r)\n")
        sb.append("${all.first().time.format(dtFmt)} – ${all.last().time.format(dtFmt)}\n")
        sb.append("Forbrug: ${MeterValue.fmt(kwh, 3)} kWh · Gns. ${MeterValue.fmt(avg, 1)} W ")
        sb.append("(min ${MeterValue.fmt(all.minOf { it.watt }, 1)} / maks ${MeterValue.fmt(all.maxOf { it.watt }, 1)} W)")
        if (hasTarif) {
            sb.append("\nPris: ${MeterValue.fmt(kwh * tarifKr, 2)} kr · Hele året ved samme forbrug: ")
            sb.append("${MeterValue.fmt(avg * 24 * 365 / 1000 * tarifKr, 0)} kr (elpris ${MeterValue.fmt(tarifKr, 3)} kr/kWh)")
        }
        summary = sb.toString()
        val w = mutableListOf<String>()
        if (s.any { it.meterStart.year <= 2000 }) w.add("Målerens ur var ikke stillet (år 2000) – tidspunkterne passer ikke med virkeligheden.")
        if (s.any { it.points.size > 1 && it.points.first().isSummer != it.points.last().isSummer })
            w.add("Målingen går hen over et skift mellem sommer- og vintertid – tidspunkterne er korrigeret.")
        warnings = w
    }

    val hasTarif get() = !tarifKr.isNaN() && tarifKr > 0

    // ------------------------------------------------------------- eksport
    private val header = listOf(
        "Serie", "Tidspunkt (dansk tid)", "Tidspunkt (UTC)", "Sommertid", "Effekt (W)", "Strøm (A)",
        "Spænding (V)", "Energi i interval (Wh)", "Energi akkumuleret (kWh)", "Pris akkumuleret (kr)"
    )

    fun exportXlsx(uri: Uri) {
        try {
            val cols = if (hasTarif) header.size else header.size - 1
            val data = XlSheet("Målinger").apply {
                freezeHeader = true; autoFilter = true
                columnWidths = doubleArrayOf(7.0, 19.0, 19.0, 11.0, 11.0, 11.0, 12.0, 13.0, 15.0, 13.0)
                addRow().apply { header.take(cols).forEach { add(XlCell(it, XlStyle.HEADER)) } }
                for (ls in series) for (p in ls.points) addRow().apply {
                    add(XlCell(p.series, XlStyle.INT))
                    add(XlCell(p.time, XlStyle.DATETIME))
                    add(XlCell(LocalDateTime.ofInstant(p.timeUtc, ZoneOffset.UTC), XlStyle.DATETIME))
                    add(XlCell(if (p.isSummer) "Ja" else "Nej"))
                    add(XlCell(p.watt, XlStyle.DEC1))
                    add(XlCell(p.ampere, XlStyle.DEC3))
                    add(XlCell(p.volt, XlStyle.INT))
                    add(XlCell(p.whInterval, XlStyle.DEC2))
                    add(XlCell(p.whAccumulated / 1000.0, XlStyle.DEC3))
                    if (hasTarif) add(XlCell(p.whAccumulated / 1000.0 * tarifKr, XlStyle.DEC2))
                }
            }
            val all = series.flatMap { it.points }
            val kwh = series.sumOf { it.points.lastOrNull()?.whAccumulated ?: 0.0 } / 1000.0
            val avg = if (all.isEmpty()) 0.0 else all.sumOf { it.watt } / all.size
            val info = XlSheet("Info").apply {
                columnWidths = doubleArrayOf(30.0, 45.0)
                fun kv(k: String, v: Any?, st: XlStyle = XlStyle.DEFAULT) = addRow().apply {
                    add(XlCell(k, XlStyle.BOLD)); if (v != null) add(XlCell(v, st))
                }
                kv("SparOmeter – eksport af logdata", null)
                kv("Eksporteret", LocalDateTime.now(), XlStyle.DATETIME)
                kv("Måler", meterId ?: "")
                kv("Navn", meterName)
                kv("Antal målinger", all.size, XlStyle.INT)
                kv("Antal serier", series.size, XlStyle.INT)
                if (all.isNotEmpty()) {
                    kv("Første måling (dansk tid)", all.first().time, XlStyle.DATETIME)
                    kv("Sidste måling (dansk tid)", all.last().time, XlStyle.DATETIME)
                }
                kv("Samlet forbrug (kWh)", kwh, XlStyle.DEC3)
                kv("Gennemsnitlig effekt (W)", avg, XlStyle.DEC1)
                if (hasTarif) {
                    kv("Elpris (kr/kWh)", tarifKr, XlStyle.DEC3)
                    kv("Pris for perioden (kr)", kwh * tarifKr, XlStyle.DEC2)
                    kv("Pris pr. år ved samme forbrug (kr)", avg * 24 * 365 / 1000 * tarifKr, XlStyle.DEC2)
                }
                series.forEachIndexed { i, ls ->
                    kv("Serie ${i + 1}", "${ls.points.size} målinger, interval ${ls.intervalMin} min, målerens starttid " +
                        ls.meterStart.format(dtFmt) + " (" + when (ls.season) { '1' -> "sommertid"; '0' -> "normaltid"; else -> "uden sæsonangivelse" } + ")")
                }
            }
            getApplication<Application>().contentResolver.openOutputStream(uri)?.use { XlsxWriter.write(it, listOf(data, info)) }
            statusText = "Eksporteret til Excel."
        } catch (e: Exception) {
            errorText = "Kunne ikke gemme filen: ${e.message}"
        }
    }

    fun exportCsv(uri: Uri) {
        try {
            val cols = if (hasTarif) header.size else header.size - 1
            val sb = StringBuilder("\uFEFF")
            sb.append(header.take(cols).joinToString(";")).append("\r\n")
            for (ls in series) for (p in ls.points) {
                val f = mutableListOf(
                    p.series.toString(), p.time.format(dtFmt),
                    LocalDateTime.ofInstant(p.timeUtc, ZoneOffset.UTC).format(dtFmt),
                    if (p.isSummer) "Ja" else "Nej", MeterValue.fmt(p.watt, 1), MeterValue.fmt(p.ampere, 3),
                    MeterValue.fmt(p.volt, 0), MeterValue.fmt(p.whInterval, 2), MeterValue.fmt(p.whAccumulated / 1000.0, 3)
                )
                if (hasTarif) f.add(MeterValue.fmt(p.whAccumulated / 1000.0 * tarifKr, 2))
                sb.append(f.joinToString(";")).append("\r\n")
            }
            getApplication<Application>().contentResolver.openOutputStream(uri)?.use { it.write(sb.toString().toByteArray(Charsets.UTF_8)) }
            statusText = "Eksporteret til CSV."
        } catch (e: Exception) {
            errorText = "Kunne ikke gemme filen: ${e.message}"
        }
    }

    fun saveRaw(uri: Uri) {
        val raw = lastRaw ?: return
        try {
            getApplication<Application>().contentResolver.openOutputStream(uri)?.use { it.write(raw.toByteArray(Charsets.ISO_8859_1)) }
            statusText = "Rå data gemt."
        } catch (e: Exception) { errorText = "Kunne ikke gemme filen: ${e.message}" }
    }

    fun openRaw(uri: Uri) {
        try {
            val raw = getApplication<Application>().contentResolver.openInputStream(uri)?.use {
                String(it.readBytes(), Charsets.ISO_8859_1)
            } ?: return
            loadRaw(raw)
            statusText = "Rå fil indlæst."
        } catch (e: Exception) { errorText = "Kunne ikke åbne filen: ${e.message}" }
    }
}
