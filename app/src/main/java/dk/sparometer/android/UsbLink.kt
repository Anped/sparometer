package dk.sparometer.android

import android.app.PendingIntent
import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import android.content.IntentFilter
import android.hardware.usb.UsbDevice
import android.hardware.usb.UsbManager
import androidx.core.content.ContextCompat
import com.hoho.android.usbserial.driver.UsbSerialDriver
import com.hoho.android.usbserial.driver.UsbSerialPort
import com.hoho.android.usbserial.driver.UsbSerialProber
import kotlinx.coroutines.suspendCancellableCoroutine
import kotlin.coroutines.resume

/** Finder USB-seriel-kablet, beder om tilladelse og åbner porten. */
class UsbLink(private val context: Context) {
    private val usb = context.getSystemService(Context.USB_SERVICE) as UsbManager
    private val action = context.packageName + ".USB_PERMISSION"

    fun drivers(): List<UsbSerialDriver> = UsbSerialProber.getDefaultProber().findAllDrivers(usb)

    fun describe(d: UsbSerialDriver): String {
        val dev = d.device
        val chip = when (dev.vendorId) {
            0x067B -> "Prolific PL2303"
            0x1A86 -> "WCH CH340/CH341"
            0x0403 -> "FTDI"
            0x10C4 -> "Silicon Labs CP210x"
            else -> d.javaClass.simpleName.removeSuffix("SerialDriver")
        }
        val name = listOfNotNull(dev.manufacturerName, dev.productName).joinToString(" ").trim()
        return "$chip" + (if (name.isNotEmpty()) " – $name" else "") +
            " (%04X:%04X)".format(dev.vendorId, dev.productId)
    }

    private suspend fun ensurePermission(device: UsbDevice): Boolean {
        if (usb.hasPermission(device)) return true
        return suspendCancellableCoroutine { cont ->
            val receiver = object : BroadcastReceiver() {
                override fun onReceive(c: Context, intent: Intent) {
                    if (intent.action != action) return
                    try { context.unregisterReceiver(this) } catch (_: Exception) {}
                    val granted = intent.getBooleanExtra(UsbManager.EXTRA_PERMISSION_GRANTED, false) ||
                        usb.hasPermission(device)
                    if (cont.isActive) cont.resume(granted)
                }
            }
            ContextCompat.registerReceiver(
                context, receiver, IntentFilter(action), ContextCompat.RECEIVER_NOT_EXPORTED
            )
            val pi = PendingIntent.getBroadcast(
                context, 0, Intent(action).setPackage(context.packageName),
                PendingIntent.FLAG_MUTABLE or PendingIntent.FLAG_UPDATE_CURRENT
            )
            usb.requestPermission(device, pi)
            cont.invokeOnCancellation { try { context.unregisterReceiver(receiver) } catch (_: Exception) {} }
        }
    }

    /** Åbner første USB-seriel-port. Husk at lukke den igen. */
    suspend fun open(): Pair<UsbSerialPort, String> {
        val list = drivers()
        if (list.isEmpty()) throw MeterException(
            "Intet USB-seriel-kabel fundet. Sæt kablet i telefonen (USB-C) og prøv igen."
        )
        val driver = list.first()
        if (!ensurePermission(driver.device)) throw MeterException("Adgang til USB-kablet blev afvist.")
        val conn = usb.openDevice(driver.device)
            ?: throw MeterException("Kunne ikke åbne USB-kablet. Tag det ud og sæt det i igen.")
        val port = driver.ports.first()
        try {
            port.open(conn)
        } catch (e: Exception) {
            conn.close()
            throw MeterException("Kunne ikke åbne porten: ${e.message}")
        }
        return port to describe(driver)
    }
}
