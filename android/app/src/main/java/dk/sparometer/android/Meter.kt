package dk.sparometer.android

// Kommunikation med Spar'o'meter / NZR SEM16 (Duelco SEM-10-SER-UJ).
// Samme protokol som SparOmeter til Windows: IEC 62056-21-lignende, 300 baud 7E1,
// sign-on "/?!", tilstandsvalg med ACK, derefter evt. 9600 baud.

import com.hoho.android.usbserial.driver.UsbSerialPort
import java.io.Closeable
import java.time.Instant
import java.time.LocalDateTime
import java.time.ZoneId
import java.time.ZoneOffset
import java.time.format.DateTimeFormatter
import java.util.Locale

class MeterException(msg: String) : Exception(msg)

enum class MeterMode { PROGRAMMING_300, PROGRAMMING_9600, MANUFACTURER_9600 }

private const val SOH = '\u0001'
private const val STX = '\u0002'
private const val ETX = '\u0003'
private const val ACK = '\u0006'
private const val NAK = '\u0015'

class MeterSession private constructor(
    private val port: UsbSerialPort,
    private val log: (String) -> Unit
) : Closeable {

    var productId: String? = null
        private set
    private var baud = 300
    private val buf = ByteArray(4096)

    companion object {
        fun open(port: UsbSerialPort, mode: MeterMode, log: (String) -> Unit): MeterSession {
            val s = MeterSession(port, log)
            try {
                s.start(mode)
                return s
            } catch (e: Exception) {
                s.close()
                throw e
            }
        }

        fun escape(s: String): String {
            val sb = StringBuilder()
            for (c in s) {
                when (c) {
                    SOH -> sb.append("<SOH>"); STX -> sb.append("<STX>"); ETX -> sb.append("<ETX>")
                    ACK -> sb.append("<ACK>"); NAK -> sb.append("<NAK>")
                    '\r' -> sb.append("<CR>"); '\n' -> sb.append("<LF>")
                    else -> if (c.code < 32 || c.code > 126) sb.append("<%02X>".format(c.code)) else sb.append(c)
                }
            }
            return sb.toString()
        }
    }

    private fun start(mode: MeterMode) {
        log("Åbner porten (300 baud, 7E1)")
        setBaud(300)
        try {
            port.rts = true
            port.dtr = false
        } catch (e: Exception) {
            log("  (kunne ikke sætte RTS/DTR: ${e.message})")
        }
        Thread.sleep(150)

        var id = tryHandshake()
        if (id == null) {
            log("Intet svar – forsøger at nulstille måleren fra 9600 baud")
            setBaud(9600)
            send("${SOH}B0$ETX")
            Thread.sleep(400)
            setBaud(300)
            Thread.sleep(300)
            id = tryHandshake()
        }
        if (id == null) throw MeterException(
            "Intet svar fra måleren. Tjek at kablet sidder i, og at måleren er sat i en stikkontakt."
        )
        productId = id
        log("Produkt-ID: $id")

        when (mode) {
            MeterMode.PROGRAMMING_300 -> enterMode("001", 300)
            MeterMode.PROGRAMMING_9600 -> enterMode("051", 9600)
            MeterMode.MANUFACTURER_9600 -> enterMode("056", 9600)
        }
    }

    private fun tryHandshake(): String? {
        repeat(2) {
            send("/?!\r\n")
            val rx = readUntil({ findIdLine(it) != null }, 3000, 0)
            val id = findIdLine(rx)
            if (id != null) return id
        }
        return null
    }

    private fun findIdLine(b: String): String? =
        Regex("/(?!\\?!)([^\\r\\n/]{3,})\\r\\n").find(b)?.groupValues?.get(1)

    private fun enterMode(code: String, newBaud: Int) {
        log("Skifter tilstand: ACK $code -> $newBaud baud")
        send("$ACK$code\r\n")
        readUntil({ it.indexOf(ETX) >= 0 || it.indexOf(ACK) >= 0 }, 1200, 0)
        Thread.sleep(250)
        setBaud(newBaud)
        Thread.sleep(150)
        discard()
    }

    private fun setBaud(b: Int) {
        port.setParameters(b, 7, UsbSerialPort.STOPBITS_1, UsbSerialPort.PARITY_EVEN)
        baud = b
    }

    private fun discard() {
        val sb = StringBuilder()
        for (i in 0 until 20) {
            val n = try { port.read(buf, 20) } catch (e: Exception) { 0 }
            if (n <= 0) break
            sb.append(String(buf, 0, n, Charsets.ISO_8859_1))
        }
        if (sb.isNotEmpty()) log("  (kasseret: ${escape(sb.toString())})")
    }

    private fun send(data: String) {
        discard()
        log("TX ${escape(data)}")
        port.write(data.toByteArray(Charsets.ISO_8859_1), 3000)
    }

    private fun readUntil(
        done: (String) -> Boolean, timeoutMs: Long, idleMs: Long,
        progress: ((Int) -> Unit)? = null
    ): String {
        val sb = StringBuilder()
        val start = System.currentTimeMillis()
        var last = start
        while (true) {
            val n = try { port.read(buf, 50) } catch (e: Exception) { throw MeterException("USB-fejl: ${e.message}") }
            val now = System.currentTimeMillis()
            if (n > 0) {
                sb.append(String(buf, 0, n, Charsets.ISO_8859_1))
                last = now
                progress?.invoke(sb.length)
                if (done(sb.toString())) {
                    Thread.sleep(60) // evt. BCC efter ETX
                    val m = try { port.read(buf, 30) } catch (e: Exception) { 0 }
                    if (m > 0) sb.append(String(buf, 0, m, Charsets.ISO_8859_1))
                    break
                }
            } else {
                if (now - start > timeoutMs) break
                if (idleMs > 0 && sb.isNotEmpty() && now - last > idleMs) break
            }
        }
        val s = sb.toString()
        if (s.isEmpty()) log("RX (intet svar)")
        else if (s.length > 400) log("RX ${escape(s.take(200))} … (${s.length} tegn) … ${escape(s.takeLast(100))}")
        else log("RX ${escape(s)}")
        return s
    }

    private fun checkError(rx: String) {
        Regex("ERROR_\\w+").find(rx)?.let { throw MeterException("Måleren svarede: ${it.value}") }
    }

    private fun timeout(at300: Long, at9600: Long) = if (baud >= 9600) at9600 else at300

    /** Læser en værdi, fx read("1.7.1") -> "0050.8*W" */
    fun read(obis: String): String {
        val pattern = Regex(Regex.escape(obis) + "\\(([^)]*)\\)")
        for (attempt in 1..3) {
            send("${SOH}R1$STX$obis()$ETX")
            val rx = readUntil({ b ->
                if (b.contains("ERROR_") && b.indexOf(ETX) >= 0) true
                else {
                    val i = b.lastIndexOf("$STX$obis(")
                    i >= 0 && b.indexOf(ETX, i) > 0
                }
            }, timeout(4000, 1500), 0)
            checkError(rx)
            val matches = pattern.findAll(rx).toList()
            for (m in matches.asReversed()) if (m.groupValues[1].isNotEmpty()) return m.groupValues[1]
            if (matches.isNotEmpty() && rx.contains("$STX$obis()")) return ""
            log("  Intet gyldigt svar på $obis (forsøg $attempt)")
        }
        throw MeterException("Intet svar på kommando $obis")
    }

    fun write(obis: String, value: String) {
        for (attempt in 1..3) {
            send("${SOH}W1$STX$obis($value)$ETX")
            val rx = readUntil({ b ->
                b.indexOf(ACK) >= 0 || b.indexOf(NAK) >= 0 || (b.contains("ERROR_") && b.indexOf(ETX) >= 0)
            }, timeout(4000, 1500), 0)
            checkError(rx)
            if (rx.indexOf(ACK) >= 0) return
            log("  Skrivning af $obis ikke bekræftet (forsøg $attempt)")
        }
        throw MeterException("Skrivning af $obis blev ikke bekræftet af måleren")
    }

    fun execute(obis: String, value: String): String {
        for (attempt in 1..3) {
            send("${SOH}E1$STX$obis($value)$ETX")
            val rx = readUntil({ b ->
                b.indexOf(ACK) >= 0 || b.indexOf(ETX) >= 0 || b.indexOf(NAK) >= 0 || b.indexOf('\u007f') >= 0
            }, timeout(4000, 2500), 800)
            checkError(rx)
            if (rx.indexOf(NAK) >= 0) { log("  NAK – prøver igen"); continue }
            return rx
        }
        throw MeterException("Måleren afviste kommando $obis($value)")
    }

    /** Henter alle logdata (kræver PROGRAMMING_9600). Kan tage flere minutter. */
    fun readLogData(progress: (Int) -> Unit): String {
        send("${SOH}R5${STX}P.01(;)$ETX")
        val rx = readUntil({ b ->
            if (b.contains("ERROR_") && b.indexOf(ETX) >= 0) true
            else {
                val i = b.indexOf("P.0")
                i >= 0 && b.indexOf(ETX, i) > 0
            }
        }, 30L * 60 * 1000, 6000, progress)
        checkError(rx)
        if (!rx.contains("P.0")) throw MeterException(
            "Måleren sendte ingen logdata (er der gået mindst ét interval, siden loggen startede?)"
        )
        return rx
    }

    /** Stiller målerens ur til telefonens lokale tid. Venter tæt på midnat, så dato og tid passer sammen. */
    fun writeClock() {
        var now = LocalDateTime.now()
        if (now.toLocalTime().isAfter(java.time.LocalTime.of(23, 59, 50))) {
            log("Venter til efter midnat, så dato og tid passer sammen")
            val wait = java.time.Duration.between(now, now.toLocalDate().plusDays(1).atStartOfDay().plusSeconds(1))
            Thread.sleep(wait.toMillis())
            now = LocalDateTime.now()
        }
        write("0.9.2", now.format(DateTimeFormatter.ofPattern("yyMMdd")))
        val t = LocalDateTime.now().plusNanos(500_000_000)
        if (t.toLocalDate() != now.toLocalDate()) write("0.9.2", t.format(DateTimeFormatter.ofPattern("yyMMdd")))
        write("0.9.1", t.format(DateTimeFormatter.ofPattern("HHmmss")))
        log("Ur stillet til ${t.format(DateTimeFormatter.ofPattern("dd-MM-yyyy HH:mm:ss"))}")
    }

    override fun close() {
        try {
            if (productId != null) {
                send("${SOH}B0$ETX")
                Thread.sleep(timeout(300, 120))
            }
        } catch (_: Exception) {
        }
    }
}

// ---------------------------------------------------------------------
// Værdier
// ---------------------------------------------------------------------
object MeterValue {
    val DK: Locale = Locale.forLanguageTag("da-DK")

    fun number(raw: String?): Double {
        if (raw == null) return Double.NaN
        val m = Regex("-?\\d+(\\.\\d+)?").find(raw) ?: return Double.NaN
        return m.value.toDouble()
    }

    fun unit(raw: String?): String {
        if (raw == null) return ""
        val i = raw.indexOf('*')
        return if (i >= 0) raw.substring(i + 1) else ""
    }

    fun digits(s: String?): String = s?.filter { it.isDigit() } ?: ""

    fun dateTimeOf(date: String?, time: String?): LocalDateTime? {
        var d = digits(date); var t = digits(time)
        if (d.length < 6 || t.length < 6) return null
        d = d.takeLast(6); t = t.takeLast(6)
        return try {
            LocalDateTime.parse(d + t, DateTimeFormatter.ofPattern("yyMMddHHmmss"))
        } catch (e: Exception) { null }
    }

    fun duration(seconds: Double): String {
        if (seconds.isNaN()) return "?"
        val s = seconds.toLong()
        val d = s / 86400; val h = (s % 86400) / 3600; val m = (s % 3600) / 60; val sec = s % 60
        return when {
            d > 0 -> "$d døgn $h t $m min"
            h > 0 -> "$h t $m min"
            else -> "$m min $sec s"
        }
    }

    fun fmt(v: Double, decimals: Int): String =
        if (v.isNaN()) "–" else String.format(DK, "%.${decimals}f", v)
}

// ---------------------------------------------------------------------
// Tid: målerens vægur <-> UTC, med VDEW-sæsonciffer ('0' normaltid, '1' sommertid)
// ---------------------------------------------------------------------
object MeterTime {
    private val zone: ZoneId get() = ZoneId.systemDefault()

    fun toUtc(meterLocal: LocalDateTime, season: Char): Instant {
        val rules = zone.rules
        val standard: ZoneOffset = rules.getStandardOffset(meterLocal.toInstant(ZoneOffset.UTC))
        val offset: ZoneOffset = when (season) {
            '0' -> standard
            '1' -> ZoneOffset.ofTotalSeconds(standard.totalSeconds + 3600)
            else -> rules.getOffset(meterLocal) // uden sæsonciffer: zonens regler
        }
        return meterLocal.toInstant(offset)
    }

    fun toLocal(utc: Instant): LocalDateTime = LocalDateTime.ofInstant(utc, zone)

    fun isSummer(utc: Instant): Boolean = zone.rules.isDaylightSavings(utc)
}

// ---------------------------------------------------------------------
// Logdata
// ---------------------------------------------------------------------
data class LogPoint(
    val time: LocalDateTime,
    val timeUtc: Instant,
    val isSummer: Boolean,
    val watt: Double,
    val ampere: Double,
    val volt: Double,
    val whInterval: Double,
    val whAccumulated: Double,
    var series: Int
)

class LogSeries(
    val meterStart: LocalDateTime,
    val startUtc: Instant,
    val season: Char,
    val intervalMin: Int,
    val status: String
) {
    val points = mutableListOf<LogPoint>()
}

object LogParser {
    // P.01(0000101001500)(08)(15)(3)(1.5)(W)(11.5)(A)(12.5)(V)
    // (0054.1)(00.296)(230)
    private val token = Regex(
        "P\\.\\d\\d\\((\\d{12,13})\\)\\((\\d*)\\)\\((\\d+)\\)(?:\\([^)]*\\))*?\\(V\\)" +
            "|\\((\\d+(?:\\.\\d+)?)\\)[\\s,]*\\((\\d+(?:\\.\\d+)?)\\)[\\s,]*\\((\\d+(?:\\.\\d+)?)\\)"
    )

    fun parse(raw: String): List<LogSeries> {
        val result = mutableListOf<LogSeries>()
        var cur: LogSeries? = null
        var wh = 0.0
        for (m in token.findAll(raw)) {
            val ts = m.groups[1]?.value
            if (ts != null) {
                val season = if (ts.length == 13) ts[0] else ' '
                val t12 = ts.takeLast(12)
                val start = try {
                    LocalDateTime.parse(t12, DateTimeFormatter.ofPattern("yyMMddHHmmss"))
                } catch (e: Exception) { LocalDateTime.of(2000, 1, 1, 0, 0) }
                val iv = (m.groups[3]?.value?.toIntOrNull() ?: 1).coerceAtLeast(1)
                cur = LogSeries(start, MeterTime.toUtc(start, season), season, iv, m.groups[2]?.value ?: "")
                result.add(cur)
                wh = 0.0
            } else if (cur != null) {
                val w = m.groups[4]!!.value.toDouble()
                val a = m.groups[5]!!.value.toDouble()
                val v = m.groups[6]!!.value.toDouble()
                val utc = cur.startUtc.plusSeconds(cur.points.size.toLong() * cur.intervalMin * 60)
                val whI = w * cur.intervalMin / 60.0
                wh += whI
                cur.points.add(
                    LogPoint(MeterTime.toLocal(utc), utc, MeterTime.isSummer(utc), w, a, v, whI, wh, result.size)
                )
            }
        }
        result.removeAll { it.points.isEmpty() }
        result.forEachIndexed { i, s -> s.points.forEach { p -> p.series = i + 1 } }
        return result
    }
}
