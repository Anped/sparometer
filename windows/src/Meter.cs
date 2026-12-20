// SparOmeter til Windows - kommunikation med Spar'o'meter / NZR SEM16+ USB
// Protokolviden fra Hans Schous sparometer.c (GPL) og Elsparefondens COM_Class.cs (GPL v2).
// Koden her er skrevet fra bunden; intet er kopieret fra de to programmer.
// Kan bygges med den C#-compiler der følger med Windows (.NET Framework 4.x), se build.bat.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO.Ports;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace SparOmeterWin
{
    public class MeterException : Exception
    {
        public MeterException(string msg) : base(msg) { }
    }

    public enum MeterMode
    {
        Programming300,
        Programming9600,
        Manufacturer9600
    }

    /// <summary>
    /// Én forbindelse ("session") til måleren: åbner porten ved 300 baud,
    /// laver håndtryk, skifter evt. til 9600 baud, udfører kommandoer og afslutter med B0.
    /// Alle metoder er blokerende og skal kaldes fra en baggrundstråd.
    /// </summary>
    public class MeterSession : IDisposable
    {
        const char SOH = '\x01', STX = '\x02', ETX = '\x03', ACK = '\x06', NAK = '\x15';

        readonly SerialPort port;
        readonly Action<string> log;
        public string ProductId { get; private set; }
        public MeterMode Mode { get; private set; }

        public MeterSession(string portName, Action<string> log)
        {
            this.log = log ?? delegate(string s) { };
            port = new SerialPort(portName, 300, Parity.Even, 7, StopBits.One);
            port.Handshake = Handshake.None;
            port.Encoding = Encoding.GetEncoding(28591);
            port.ReadTimeout = 500;
            port.WriteTimeout = 3000;
            port.RtsEnable = true;
            port.DtrEnable = false;
        }

        public static MeterSession Open(string portName, MeterMode mode, Action<string> log)
        {
            MeterSession s = new MeterSession(portName, log);
            try
            {
                s.Start(mode);
                return s;
            }
            catch
            {
                s.Dispose();
                throw;
            }
        }

        void Start(MeterMode mode)
        {
            log("Åbner " + port.PortName + " (300 baud, 7E1)");
            try
            {
                port.Open();
            }
            catch (Exception ex)
            {
                throw new MeterException("Kan ikke åbne " + port.PortName + ": " + ex.Message);
            }
            // DTR lav og RTS høj forsyner optokobleren i kablet
            port.RtsEnable = true;
            port.DtrEnable = false;
            Thread.Sleep(150);

            string id = TryHandshake();
            if (id == null)
            {
                // Måleren kan hænge i 9600 baud fra en afbrudt session - forsøg at afslutte den
                log("Intet svar - forsøger at nulstille måleren fra 9600 baud");
                SetBaud(9600);
                Send(SOH + "B0" + ETX);
                Thread.Sleep(400);
                SetBaud(300);
                Thread.Sleep(300);
                id = TryHandshake();
            }
            if (id == null)
                throw new MeterException("Intet svar fra måleren på " + port.PortName +
                    ". Tjek at kablet sidder i, og at måleren er sat i en stikkontakt.");
            ProductId = id;
            log("Produkt-ID: " + id);

            switch (mode)
            {
                case MeterMode.Programming300: EnterMode("001", 300); break;
                case MeterMode.Programming9600: EnterMode("051", 9600); break;
                case MeterMode.Manufacturer9600: EnterMode("056", 9600); break;
            }
            Mode = mode;
        }

        string TryHandshake()
        {
            for (int attempt = 0; attempt < 2; attempt++)
            {
                Send("/?!\r\n");
                string rx = ReadUntil(delegate(string b) { return FindIdLine(b) != null; }, 3000, 0);
                string id = FindIdLine(rx);
                if (id != null) return id;
            }
            return null;
        }

        static string FindIdLine(string buf)
        {
            // Svar ser ud som "/nzr4SEM16_S_v1.12\r\n". Et evt. ekko af "/?!" ignoreres.
            Match m = Regex.Match(buf, @"/(?!\?!)([^\r\n/]{3,})\r\n");
            return m.Success ? m.Groups[1].Value : null;
        }

        void EnterMode(string code, int baud)
        {
            log("Skifter tilstand: ACK " + code + " -> " + baud + " baud");
            Send(ACK + code + "\r\n");
            // Måleren svarer typisk SOH P0 STX () ETX. Ved 9600 kommer svaret ofte som støj.
            ReadUntil(delegate(string b) { return b.IndexOf(ETX) >= 0 || b.IndexOf(ACK) >= 0; }, 1200, 0);
            Thread.Sleep(250);
            SetBaud(baud);
            Thread.Sleep(150);
            Discard();
        }

        void SetBaud(int baud)
        {
            if (port.BaudRate != baud) port.BaudRate = baud;
        }

        void Discard()
        {
            try
            {
                if (port.BytesToRead > 0)
                {
                    string junk = port.ReadExisting();
                    if (junk.Length > 0) log("  (kasseret: " + Escape(junk) + ")");
                }
                port.DiscardInBuffer();
            }
            catch { }
        }

        void Send(string data)
        {
            Discard();
            log("TX " + Escape(data));
            port.Write(data);
        }

        /// <summary>Læser indtil done() er sand, total-timeout eller (hvis idleMs>0) stilhed i idleMs.</summary>
        string ReadUntil(Func<string, bool> done, int timeoutMs, int idleMs)
        {
            return ReadUntil(done, timeoutMs, idleMs, null);
        }

        string ReadUntil(Func<string, bool> done, int timeoutMs, int idleMs, Action<int> progress)
        {
            StringBuilder sb = new StringBuilder();
            DateTime start = DateTime.Now, last = DateTime.Now;
            while (true)
            {
                int n = 0;
                try { n = port.BytesToRead; } catch { }
                if (n > 0)
                {
                    sb.Append(port.ReadExisting());
                    last = DateTime.Now;
                    if (progress != null) progress(sb.Length);
                    if (done(sb.ToString()))
                    {
                        Thread.Sleep(60); // evt. BCC-tegn efter ETX
                        try { if (port.BytesToRead > 0) sb.Append(port.ReadExisting()); } catch { }
                        break;
                    }
                }
                else
                {
                    TimeSpan total = DateTime.Now - start;
                    if (total.TotalMilliseconds > timeoutMs) break;
                    if (idleMs > 0 && sb.Length > 0 && (DateTime.Now - last).TotalMilliseconds > idleMs) break;
                    Thread.Sleep(15);
                }
            }
            string s = sb.ToString();
            if (s.Length > 0) log("RX " + Escape(s.Length > 400 ? s.Substring(0, 200) + " … (" + s.Length + " tegn) … " + s.Substring(s.Length - 100) : s));
            else log("RX (intet svar)");
            return s;
        }

        static void CheckError(string rx)
        {
            Match m = Regex.Match(rx, @"ERROR_\w+");
            if (m.Success) throw new MeterException("Måleren svarede: " + m.Value);
        }

        int Timeout(int at300, int at9600)
        {
            return port.BaudRate >= 9600 ? at9600 : at300;
        }

        /// <summary>Læser en værdi, fx Read("1.7.1") -> "0012.3*W"</summary>
        public string Read(string obis)
        {
            string pattern = Regex.Escape(obis) + @"\(([^)]*)\)";
            for (int attempt = 1; attempt <= 3; attempt++)
            {
                Send(SOH + "R1" + STX + obis + "()" + ETX);
                string rx = ReadUntil(delegate(string b)
                {
                    if (b.IndexOf("ERROR_") >= 0 && b.IndexOf(ETX) >= 0) return true;
                    int i = b.LastIndexOf(STX + obis + "(");
                    return i >= 0 && b.IndexOf(ETX, i) > 0;
                }, Timeout(4000, 1500), 0);
                CheckError(rx);
                MatchCollection mc = Regex.Matches(rx, pattern);
                for (int k = mc.Count - 1; k >= 0; k--)
                {
                    if (mc[k].Groups[1].Value.Length > 0) return mc[k].Groups[1].Value;
                }
                if (mc.Count > 0 && rx.IndexOf(STX + obis + "()") >= 0) return "";
                log("  Intet gyldigt svar på " + obis + " (forsøg " + attempt + ")");
            }
            throw new MeterException("Intet svar på kommando " + obis);
        }

        /// <summary>Skriver en værdi, fx Write("0.9.1", "235959")</summary>
        public void Write(string obis, string value)
        {
            SendExpectAck(SOH + "W1" + STX + obis + "(" + value + ")" + ETX, "Skrivning af " + obis);
        }

        /// <summary>Udfører en kommando, fx Execute("131.130", "start")</summary>
        public string Execute(string obis, string value)
        {
            for (int attempt = 1; attempt <= 3; attempt++)
            {
                Send(SOH + "E1" + STX + obis + "(" + value + ")" + ETX);
                string rx = ReadUntil(delegate(string b)
                {
                    return b.IndexOf(ACK) >= 0 || b.IndexOf(ETX) >= 0 || b.IndexOf(NAK) >= 0 || b.IndexOf('\x7f') >= 0;
                }, Timeout(4000, 2500), 800);
                CheckError(rx);
                if (rx.IndexOf(NAK) >= 0) { log("  NAK - prøver igen"); continue; }
                return rx;
            }
            throw new MeterException("Måleren afviste kommando " + obis + "(" + value + ")");
        }

        void SendExpectAck(string cmd, string what)
        {
            for (int attempt = 1; attempt <= 3; attempt++)
            {
                Send(cmd);
                string rx = ReadUntil(delegate(string b)
                {
                    return b.IndexOf(ACK) >= 0 || b.IndexOf(NAK) >= 0 || (b.IndexOf("ERROR_") >= 0 && b.IndexOf(ETX) >= 0);
                }, Timeout(4000, 1500), 0);
                CheckError(rx);
                if (rx.IndexOf(ACK) >= 0) return;
                log("  " + what + " ikke bekræftet (forsøg " + attempt + ")");
            }
            throw new MeterException(what + " blev ikke bekræftet af måleren");
        }

        /// <summary>Henter alle logdata (kræver Programming9600). Kan tage flere minutter.</summary>
        public string ReadLogData(Action<int> progressBytes)
        {
            Send(SOH + "R5" + STX + "P.01(;)" + ETX);
            string rx = ReadUntil(delegate(string b)
            {
                if (b.IndexOf("ERROR_") >= 0 && b.IndexOf(ETX) >= 0) return true;
                int i = b.IndexOf("P.0");
                return i >= 0 && b.IndexOf(ETX, i) > 0;
            }, 30 * 60 * 1000, 6000, progressBytes);
            CheckError(rx);
            if (rx.IndexOf("P.0") < 0)
                throw new MeterException("Måleren sendte ingen logdata (er logningen startet, og er der gået mindst ét interval?)");
            return rx;
        }

        public void Dispose()
        {
            try
            {
                if (port.IsOpen)
                {
                    if (ProductId != null)
                    {
                        Send(SOH + "B0" + ETX); // afslut - måleren går tilbage til 300 baud
                        Thread.Sleep(Timeout(300, 120));
                    }
                    port.Close();
                    log("Port lukket");
                }
            }
            catch { }
            port.Dispose();
        }

        public static string Escape(string s)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char c in s)
            {
                switch (c)
                {
                    case '\x01': sb.Append("<SOH>"); break;
                    case '\x02': sb.Append("<STX>"); break;
                    case '\x03': sb.Append("<ETX>"); break;
                    case '\x06': sb.Append("<ACK>"); break;
                    case '\x15': sb.Append("<NAK>"); break;
                    case '\r': sb.Append("<CR>"); break;
                    case '\n': sb.Append("<LF>"); break;
                    default:
                        if (c < 32 || c > 126) sb.Append("<" + ((int)c).ToString("X2") + ">");
                        else sb.Append(c);
                        break;
                }
            }
            return sb.ToString();
        }
    }

    // ---------------------------------------------------------------------
    // Hjælpefunktioner til værdier
    // ---------------------------------------------------------------------
    public static class MeterValue
    {
        public static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>"0012.3*W" -> 12.3 ; "230*V" -> 230</summary>
        public static double Number(string raw)
        {
            if (raw == null) return double.NaN;
            Match m = Regex.Match(raw, @"-?\d+(\.\d+)?");
            if (!m.Success) return double.NaN;
            return double.Parse(m.Value, Inv);
        }

        public static string Unit(string raw)
        {
            if (raw == null) return "";
            int i = raw.IndexOf('*');
            return i >= 0 ? raw.Substring(i + 1) : "";
        }

        /// <summary>Dato "0YYMMDD"/"YYMMDD" + tid "0HHMMSS"/"HHMMSS"</summary>
        public static DateTime? DateTimeOf(string date, string time)
        {
            string d = Digits(date), t = Digits(time);
            if (d.Length < 6 || t.Length < 6) return null;
            d = d.Substring(d.Length - 6);
            t = t.Substring(t.Length - 6);
            DateTime r;
            if (DateTime.TryParseExact(d + t, "yyMMddHHmmss", Inv, DateTimeStyles.None, out r)) return r;
            return null;
        }

        public static string Digits(string s)
        {
            if (s == null) return "";
            StringBuilder sb = new StringBuilder();
            foreach (char c in s) if (char.IsDigit(c)) sb.Append(c);
            return sb.ToString();
        }

        public static string Duration(double seconds)
        {
            if (double.IsNaN(seconds)) return "?";
            TimeSpan ts = TimeSpan.FromSeconds(seconds);
            if (ts.TotalDays >= 1) return string.Format("{0} døgn {1} t {2} min", (int)ts.TotalDays, ts.Hours, ts.Minutes);
            if (ts.TotalHours >= 1) return string.Format("{0} t {1} min", (int)ts.TotalHours, ts.Minutes);
            return string.Format("{0} min {1} s", ts.Minutes, ts.Seconds);
        }
    }

    // ---------------------------------------------------------------------
    // Logdata
    // ---------------------------------------------------------------------
    public class LogPoint
    {
        /// <summary>Lokal tid (Windows' tidszone, med sommer-/vintertid)</summary>
        public DateTime Time;
        public DateTime TimeUtc;
        public bool IsSummerTime;
        public double Watt;
        public double Ampere;
        public double Volt;
        public double WhInterval;
        public double WhAccumulated;
        public int Series;
    }

    public class LogSeries
    {
        /// <summary>Starttid som måleren angiver den (målerens vægur)</summary>
        public DateTime MeterStart;
        public DateTime StartUtc;
        /// <summary>'0' = normaltid, '1' = sommertid, ' ' = ikke angivet</summary>
        public char Season = ' ';
        public int IntervalMin;
        public string Status;
        public List<LogPoint> Points = new List<LogPoint>();
    }

    /// <summary>
    /// Omregning mellem målerens vægur og UTC. Logdata har et sæsonciffer foran tidsstemplet
    /// (VDEW-format): '0' = normaltid, '1' = sommertid. Normaltiden tages fra Windows'
    /// tidszone (Danmark: UTC+1), sommertid er én time mere.
    /// </summary>
    public static class MeterTime
    {
        public static DateTime ToUtc(DateTime meterLocal, char season)
        {
            TimeZoneInfo tz = TimeZoneInfo.Local;
            TimeSpan offset;
            if (season == '0') offset = tz.BaseUtcOffset;
            else if (season == '1') offset = tz.BaseUtcOffset + TimeSpan.FromHours(1);
            else
            {
                // Intet sæsonciffer: brug Windows' regler for den pågældende dato
                DateTime unspecified = DateTime.SpecifyKind(meterLocal, DateTimeKind.Unspecified);
                if (tz.IsInvalidTime(unspecified)) unspecified = unspecified.AddHours(1);
                offset = tz.GetUtcOffset(unspecified);
            }
            return DateTime.SpecifyKind(meterLocal - offset, DateTimeKind.Utc);
        }

        public static DateTime ToLocal(DateTime utc)
        {
            return DateTime.SpecifyKind(TimeZoneInfo.ConvertTimeFromUtc(utc, TimeZoneInfo.Local), DateTimeKind.Unspecified);
        }

        /// <summary>Entydig, også i timen der optræder to gange om efteråret</summary>
        public static bool IsSummerUtc(DateTime utc)
        {
            try { return TimeZoneInfo.Local.IsDaylightSavingTime(DateTime.SpecifyKind(utc, DateTimeKind.Utc)); }
            catch { return false; }
        }

        public static bool IsSummer(DateTime local)
        {
            try { return TimeZoneInfo.Local.IsDaylightSavingTime(DateTime.SpecifyKind(local, DateTimeKind.Local)); }
            catch { return false; }
        }
    }

    public static class LogParser
    {
        // Eksempel på rå data:
        // P.01(1150613064814)(00)(01)(3)(1.5)(W)(11.5)(A)(12.5)(V)
        // (0001.5)(00.021)(230)
        // (0047.0)(00.369)(222)
        static readonly Regex Token = new Regex(
            @"P\.\d\d\((?<ts>\d{12,13})\)\((?<st>\d*)\)\((?<iv>\d+)\)(?:\([^)]*\))*?\(V\)" +
            @"|\((?<w>\d+(?:\.\d+)?)\)[\s,]*\((?<a>\d+(?:\.\d+)?)\)[\s,]*\((?<v>\d+(?:\.\d+)?)\)",
            RegexOptions.Compiled);

        public static List<LogSeries> Parse(string raw)
        {
            List<LogSeries> result = new List<LogSeries>();
            LogSeries cur = null;
            double wh = 0;
            foreach (Match m in Token.Matches(raw))
            {
                if (m.Groups["ts"].Success)
                {
                    string ts = m.Groups["ts"].Value;
                    char season = ts.Length == 13 ? ts[0] : ' ';
                    ts = ts.Substring(ts.Length - 12);
                    DateTime start;
                    if (!DateTime.TryParseExact(ts, "yyMMddHHmmss", MeterValue.Inv, DateTimeStyles.None, out start))
                        start = new DateTime(2000, 1, 1);
                    cur = new LogSeries();
                    cur.MeterStart = start;
                    cur.Season = season;
                    cur.StartUtc = MeterTime.ToUtc(start, season);
                    cur.IntervalMin = Math.Max(1, int.Parse(m.Groups["iv"].Value, MeterValue.Inv));
                    cur.Status = m.Groups["st"].Value;
                    result.Add(cur);
                    wh = 0;
                }
                else if (cur != null)
                {
                    LogPoint p = new LogPoint();
                    p.Watt = double.Parse(m.Groups["w"].Value, MeterValue.Inv);
                    p.Ampere = double.Parse(m.Groups["a"].Value, MeterValue.Inv);
                    p.Volt = double.Parse(m.Groups["v"].Value, MeterValue.Inv);
                    // Regn i UTC, så et skift mellem sommer- og vintertid midt i en serie
                    // ikke forskyder tidspunkterne
                    p.TimeUtc = cur.StartUtc.AddMinutes(cur.Points.Count * cur.IntervalMin);
                    p.Time = MeterTime.ToLocal(p.TimeUtc);
                    p.IsSummerTime = MeterTime.IsSummerUtc(p.TimeUtc);
                    p.WhInterval = p.Watt * cur.IntervalMin / 60.0;
                    wh += p.WhInterval;
                    p.WhAccumulated = wh;
                    p.Series = result.Count;
                    cur.Points.Add(p);
                }
            }
            result.RemoveAll(delegate(LogSeries s) { return s.Points.Count == 0; });
            for (int i = 0; i < result.Count; i++)
                foreach (LogPoint p in result[i].Points) p.Series = i + 1;
            return result;
        }
    }
}
