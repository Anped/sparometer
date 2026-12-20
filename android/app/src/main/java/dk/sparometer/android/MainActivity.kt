package dk.sparometer.android

import android.content.Intent
import android.hardware.usb.UsbManager
import android.os.Bundle
import android.view.WindowManager
import androidx.activity.ComponentActivity
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.activity.result.contract.ActivityResultContracts
import androidx.activity.viewModels
import androidx.compose.foundation.Canvas
import androidx.compose.foundation.background
import androidx.compose.foundation.isSystemInDarkTheme
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.lazy.rememberLazyListState
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.Path
import androidx.compose.ui.graphics.drawscope.Stroke
import androidx.compose.ui.graphics.nativeCanvas
import androidx.compose.ui.graphics.toArgb
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import java.time.LocalDateTime
import java.time.ZoneId
import java.time.format.DateTimeFormatter

private val Blue = Color(0xFF0B5CAD)

class MainActivity : ComponentActivity() {
    private val vm: MeterViewModel by viewModels()

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        setContent {
            val dark = isSystemInDarkTheme()
            val scheme = if (dark) darkColorScheme(primary = Color(0xFF8CC1FF), secondary = Color(0xFFFFD43B))
            else lightColorScheme(primary = Blue, secondary = Color(0xFFB8860B))
            MaterialTheme(colorScheme = scheme) { App(vm) }
        }
    }

    override fun onNewIntent(intent: Intent) {
        super.onNewIntent(intent)
        if (intent.action == UsbManager.ACTION_USB_DEVICE_ATTACHED) vm.refreshCable()
    }

    override fun onResume() {
        super.onResume()
        vm.refreshCable()
    }

    fun keepScreenOn(on: Boolean) {
        if (on) window.addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)
        else window.clearFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)
    }
}

@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun App(vm: MeterViewModel) {
    var tab by remember { mutableIntStateOf(0) }
    val tabs = listOf("Live", "Status", "Logdata", "Log")
    val activity = androidx.compose.ui.platform.LocalContext.current as? MainActivity
    LaunchedEffect(vm.liveRunning, vm.busy) { activity?.keepScreenOn(vm.liveRunning || vm.busy) }

    Scaffold(
        topBar = {
            Column(Modifier.background(MaterialTheme.colorScheme.surface)) {
                TopAppBar(
                    title = {
                        Column {
                            Text("SparOmeter", fontWeight = FontWeight.Bold)
                            Text(
                                vm.meterId?.let { "✔ $it" } ?: vm.cableText,
                                fontSize = 12.sp, color = MaterialTheme.colorScheme.onSurfaceVariant, maxLines = 1
                            )
                        }
                    },
                    actions = { TextButton(onClick = { vm.refreshCable() }) { Text("Opdatér") } }
                )
                TabRow(selectedTabIndex = tab) {
                    tabs.forEachIndexed { i, t -> Tab(selected = tab == i, onClick = { tab = i }, text = { Text(t) }) }
                }
            }
        },
        bottomBar = {
            Column(Modifier.background(MaterialTheme.colorScheme.surfaceVariant).navigationBarsPadding()) {
                val p = vm.progress
                if (p != null) LinearProgressIndicator(progress = { p }, modifier = Modifier.fillMaxWidth())
                else if (vm.busy && !vm.liveRunning) LinearProgressIndicator(modifier = Modifier.fillMaxWidth())
                Text(vm.statusText, Modifier.padding(horizontal = 16.dp, vertical = 8.dp), fontSize = 13.sp)
            }
        }
    ) { pad ->
        Box(Modifier.padding(pad).fillMaxSize()) {
            when (tab) {
                0 -> LiveTab(vm)
                1 -> StatusTab(vm)
                2 -> LogTab(vm)
                3 -> CommTab(vm)
            }
        }
    }

    vm.errorText?.let { msg ->
        AlertDialog(
            onDismissRequest = { vm.errorText = null },
            confirmButton = { TextButton(onClick = { vm.errorText = null }) { Text("OK") } },
            title = { Text("SparOmeter") },
            text = { Text(msg) }
        )
    }
}

// ------------------------------------------------------------------ Live
@Composable
fun LiveTab(vm: MeterViewModel) {
    Column(Modifier.fillMaxSize().padding(12.dp)) {
        Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            BigValue("Effekt", MeterValue.fmt(vm.liveW, 1), "W", Modifier.weight(1f), MaterialTheme.colorScheme.primary)
            BigValue("Strøm", MeterValue.fmt(vm.liveA, 3), "A", Modifier.weight(1f))
        }
        Spacer(Modifier.height(8.dp))
        Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            BigValue("Spænding", MeterValue.fmt(vm.liveV, 0), "V", Modifier.weight(1f))
            BigValue("Frekvens", MeterValue.fmt(vm.liveHz, 0), "Hz", Modifier.weight(1f))
        }
        Spacer(Modifier.height(12.dp))
        Button(
            onClick = { vm.toggleLive() },
            enabled = vm.liveRunning || !vm.busy,
            modifier = Modifier.fillMaxWidth().height(52.dp)
        ) { Text(if (vm.liveRunning) "■  Stop live-måling" else "▶  Start live-måling", fontSize = 17.sp) }
        Spacer(Modifier.height(12.dp))
        val pts = vm.livePoints.map { it.epochMs to it.watt }
        Chart(listOf(pts), Modifier.fillMaxWidth().weight(1f), "Start live-måling for at se en graf")
    }
}

@Composable
fun BigValue(label: String, value: String, unit: String, modifier: Modifier, color: Color = MaterialTheme.colorScheme.onSurface) {
    Card(modifier) {
        Column(Modifier.padding(12.dp)) {
            Text("$label ($unit)", fontSize = 13.sp, color = MaterialTheme.colorScheme.onSurfaceVariant)
            Text(value, fontSize = 32.sp, fontWeight = FontWeight.Bold, color = color)
        }
    }
}

// ------------------------------------------------------------------ Status og indstillinger
@Composable
fun StatusTab(vm: MeterViewModel) {
    val enabled = !vm.busy
    Column(Modifier.fillMaxSize().verticalScroll(rememberScrollState()).padding(12.dp)) {
        Button(onClick = { vm.readStatus() }, enabled = enabled, modifier = Modifier.fillMaxWidth()) {
            Text("Læs status fra måleren")
        }
        Text("Tager 10–20 sekunder ved 300 baud.", fontSize = 12.sp, color = MaterialTheme.colorScheme.onSurfaceVariant)
        Spacer(Modifier.height(8.dp))
        vm.statusItems.forEach { item ->
            Row(Modifier.fillMaxWidth().padding(vertical = 4.dp)) {
                Text(item.label, Modifier.weight(0.45f), fontSize = 14.sp, color = MaterialTheme.colorScheme.onSurfaceVariant)
                Text(item.value, Modifier.weight(0.55f), fontSize = 14.sp)
            }
            HorizontalDivider()
        }

        Spacer(Modifier.height(20.dp))
        Text("Indstillinger", fontWeight = FontWeight.Bold, fontSize = 18.sp)
        Spacer(Modifier.height(8.dp))
        OutlinedButton(onClick = { vm.syncClock() }, enabled = enabled, modifier = Modifier.fillMaxWidth()) {
            Text("Stil målerens ur til telefonens tid")
        }
        SettingRow(
            value = vm.intervalMin.toString(), label = "Loginterval (min)", number = true,
            onChange = { vm.intervalMin = it.filter(Char::isDigit).take(2).toIntOrNull() ?: 1 },
            enabled = enabled, onSet = { vm.setInterval() }
        )
        Text("Måleren understøtter 1, 2, 3, 4, 5, 6, 10, 12, 15, 20, 30 og 60 min.", fontSize = 12.sp,
            color = MaterialTheme.colorScheme.onSurfaceVariant)
        SettingRow(vm.meterName, "Navn (maks. 30 tegn)", false, { vm.meterName = it.take(30) }, enabled) { vm.setName() }
        SettingRow(vm.tarifText, "Elpris (kr/kWh)", true, { vm.tarifText = it }, enabled) { vm.setTarif() }
        Spacer(Modifier.height(8.dp))
        Text("Måleperiode", fontSize = 14.sp)
        val periods = listOf("1 døgn", "7 døgn", "30 døgn", "Valgfri")
        Row(verticalAlignment = Alignment.CenterVertically) {
            periods.forEachIndexed { i, p ->
                FilterChip(selected = vm.periodIndex == i, onClick = { vm.periodIndex = i }, label = { Text(p) },
                    modifier = Modifier.padding(end = 4.dp))
            }
        }
        OutlinedButton(onClick = { vm.setPeriod() }, enabled = enabled) { Text("Sæt måleperiode") }
    }
}

@Composable
fun SettingRow(value: String, label: String, number: Boolean, onChange: (String) -> Unit, enabled: Boolean, onSet: () -> Unit) {
    Row(Modifier.fillMaxWidth().padding(top = 8.dp), verticalAlignment = Alignment.CenterVertically) {
        OutlinedTextField(
            value = value, onValueChange = onChange, label = { Text(label) }, singleLine = true,
            keyboardOptions = if (number) KeyboardOptions(keyboardType = KeyboardType.Decimal) else KeyboardOptions.Default,
            modifier = Modifier.weight(1f)
        )
        Spacer(Modifier.width(8.dp))
        Button(onClick = onSet, enabled = enabled) { Text("Sæt") }
    }
}

// ------------------------------------------------------------------ Logdata
@Composable
fun LogTab(vm: MeterViewModel) {
    var confirm by remember { mutableStateOf(false) }
    val enabled = !vm.busy
    val stamp = LocalDateTime.now().format(DateTimeFormatter.ofPattern("yyyy-MM-dd"))
    val base = "sparometer_" + (vm.meterName.trim().replace(' ', '_').ifEmpty { "data" }) + "_" + stamp

    val xlsx = rememberLauncherForActivityResult(
        ActivityResultContracts.CreateDocument("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")
    ) { it?.let(vm::exportXlsx) }
    val csv = rememberLauncherForActivityResult(ActivityResultContracts.CreateDocument("text/csv")) { it?.let(vm::exportCsv) }
    val saveRaw = rememberLauncherForActivityResult(ActivityResultContracts.CreateDocument("text/plain")) { it?.let(vm::saveRaw) }
    val openRaw = rememberLauncherForActivityResult(ActivityResultContracts.OpenDocument()) { it?.let(vm::openRaw) }

    val all = remember(vm.series) { vm.series.flatMap { it.points } }
    val dt = DateTimeFormatter.ofPattern("dd-MM HH:mm")

    LazyColumn(Modifier.fillMaxSize().padding(horizontal = 12.dp), state = rememberLazyListState()) {
        item {
            Spacer(Modifier.height(12.dp))
            Button(onClick = { vm.getLogData() }, enabled = enabled, modifier = Modifier.fillMaxWidth().height(52.dp)) {
                Text("⬇  Hent logdata fra måleren", fontSize = 16.sp)
            }
            Spacer(Modifier.height(8.dp))
            Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                OutlinedButton(onClick = { xlsx.launch("$base.xlsx") }, enabled = all.isNotEmpty(), modifier = Modifier.weight(1f)) { Text("Excel") }
                OutlinedButton(onClick = { csv.launch("$base.csv") }, enabled = all.isNotEmpty(), modifier = Modifier.weight(1f)) { Text("CSV") }
            }
            Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                OutlinedButton(onClick = { saveRaw.launch("$base.raw") }, enabled = vm.lastRaw != null, modifier = Modifier.weight(1f)) { Text("Gem rå data") }
                OutlinedButton(onClick = { openRaw.launch(arrayOf("*/*")) }, modifier = Modifier.weight(1f)) { Text("Åbn rå fil") }
            }
            Spacer(Modifier.height(8.dp))
            Text(vm.summary, fontSize = 14.sp)
            vm.warnings.forEach { Text("⚠ $it", fontSize = 13.sp, color = MaterialTheme.colorScheme.error) }
            Spacer(Modifier.height(8.dp))
            val chartSeries = vm.series.map { s -> s.points.map { it.timeUtc.toEpochMilli() to it.watt } }
            Chart(chartSeries, Modifier.fillMaxWidth().height(220.dp), "Hent logdata for at se forbruget over tid")
            Spacer(Modifier.height(16.dp))
            Text("Ny logning", fontWeight = FontWeight.Bold, fontSize = 18.sp)
            Text("Sletter loggen i måleren, stiller uret, sætter interval (${vm.intervalMin} min) og navn. " +
                "Måleren begynder selv at logge. Interval og navn ændres under Status.",
                fontSize = 13.sp, color = MaterialTheme.colorScheme.onSurfaceVariant)
            Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                Button(onClick = { confirm = true }, enabled = enabled, modifier = Modifier.weight(1f)) { Text("Slet og start ny") }
                OutlinedButton(onClick = { vm.stopLog() }, enabled = enabled, modifier = Modifier.weight(1f)) { Text("Stop logning") }
            }
            Spacer(Modifier.height(16.dp))
            if (all.isNotEmpty()) {
                Row(Modifier.fillMaxWidth().padding(vertical = 4.dp)) {
                    listOf("Tid" to 0.32f, "W" to 0.2f, "A" to 0.2f, "V" to 0.13f, "S" to 0.15f).forEach { (h, w) ->
                        Text(h, Modifier.weight(w), fontWeight = FontWeight.Bold, fontSize = 13.sp)
                    }
                }
                HorizontalDivider()
            }
        }
        items(all) { p ->
            Row(Modifier.fillMaxWidth().padding(vertical = 3.dp)) {
                Text(p.time.format(dt), Modifier.weight(0.32f), fontSize = 13.sp)
                Text(MeterValue.fmt(p.watt, 1), Modifier.weight(0.2f), fontSize = 13.sp)
                Text(MeterValue.fmt(p.ampere, 3), Modifier.weight(0.2f), fontSize = 13.sp)
                Text(MeterValue.fmt(p.volt, 0), Modifier.weight(0.13f), fontSize = 13.sp)
                Text(if (p.isSummer) "S" else "", Modifier.weight(0.15f), fontSize = 13.sp)
            }
        }
        item { Spacer(Modifier.height(24.dp)) }
    }

    if (confirm) {
        AlertDialog(
            onDismissRequest = { confirm = false },
            title = { Text("Start ny logning?") },
            text = { Text("Alle logdata i måleren slettes, og en ny logning startes med ${vm.intervalMin} minutters interval.\n\nHar du hentet de gamle data, du vil gemme?") },
            confirmButton = { TextButton(onClick = { confirm = false; vm.startNewLog() }) { Text("Slet og start") } },
            dismissButton = { TextButton(onClick = { confirm = false }) { Text("Annullér") } }
        )
    }
}

// ------------------------------------------------------------------ Kommunikation
@Composable
fun CommTab(vm: MeterViewModel) {
    val state = rememberLazyListState()
    LaunchedEffect(vm.commLog.size) { if (vm.commLog.isNotEmpty()) state.scrollToItem(vm.commLog.size - 1) }
    LazyColumn(Modifier.fillMaxSize().padding(8.dp), state = state) {
        items(vm.commLog) { Text(it, fontFamily = FontFamily.Monospace, fontSize = 11.sp) }
    }
}

// ------------------------------------------------------------------ Graf
@Composable
fun Chart(series: List<List<Pair<Long, Double>>>, modifier: Modifier, empty: String) {
    val pts = series.flatten()
    val ink = MaterialTheme.colorScheme.onSurfaceVariant
    val grid = MaterialTheme.colorScheme.outlineVariant
    val colors = listOf(MaterialTheme.colorScheme.primary, Color(0xFFDC6E00), Color(0xFF289646), Color(0xFFA03CA0))
    Card(modifier) {
        if (pts.size < 2) {
            Box(Modifier.fillMaxSize(), contentAlignment = Alignment.Center) {
                Text(if (pts.size == 1) "Venter på flere målinger…" else empty, color = ink, fontSize = 13.sp)
            }
            return@Card
        }
        val tMin = pts.minOf { it.first }; val tMax = pts.maxOf { it.first }
        val span = (tMax - tMin).coerceAtLeast(1)
        val yMax = niceCeil((pts.maxOf { it.second }).coerceAtLeast(1.0) * 1.08)
        val fmt = when {
            span > 2 * 86_400_000L -> DateTimeFormatter.ofPattern("dd/MM HH:mm")
            span > 3_600_000L -> DateTimeFormatter.ofPattern("HH:mm")
            else -> DateTimeFormatter.ofPattern("HH:mm:ss")
        }
        Canvas(Modifier.fillMaxSize().padding(8.dp)) {
            val left = 56f; val bottom = size.height - 36f; val top = 8f; val right = size.width - 8f
            val paint = android.graphics.Paint().apply { color = ink.toArgb(); textSize = 28f; isAntiAlias = true }
            for (i in 0..4) {
                val y = bottom - (bottom - top) * i / 4f
                drawLine(grid, Offset(left, y), Offset(right, y), 1f)
                val v = yMax * i / 4
                drawContext.canvas.nativeCanvas.drawText(
                    MeterValue.fmt(v, if (yMax < 10) 1 else 0), 4f, y + 10f, paint
                )
            }
            for (i in 0..3) {
                val t = tMin + span * i / 3
                val x = left + (right - left) * i / 3f
                val label = java.time.Instant.ofEpochMilli(t).atZone(ZoneId.systemDefault()).format(fmt)
                val w = paint.measureText(label)
                drawContext.canvas.nativeCanvas.drawText(label, (x - w / 2).coerceIn(0f, size.width - w), size.height - 4f, paint)
            }
            series.forEachIndexed { si, s ->
                if (s.isEmpty()) return@forEachIndexed
                val path = Path()
                s.forEachIndexed { i, (t, v) ->
                    val x = left + (right - left) * ((t - tMin).toFloat() / span)
                    val y = bottom - (bottom - top) * (v / yMax).toFloat()
                    if (i == 0) path.moveTo(x, y) else path.lineTo(x, y)
                }
                drawPath(path, colors[si % colors.size], style = Stroke(width = 4f))
            }
        }
    }
}

private fun niceCeil(v: Double): Double {
    val p = Math.pow(10.0, Math.floor(Math.log10(v)))
    for (m in doubleArrayOf(1.0, 2.0, 2.5, 5.0, 10.0)) if (m * p >= v) return m * p
    return 10 * p
}
