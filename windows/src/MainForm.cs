// SparOmeter til Windows - brugerflade
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.IO.Ports;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SparOmeterWin
{
    public class MainForm : Form
    {
        static readonly CultureInfo Dk = new CultureInfo("da-DK");
        const string AppTitle = "SparOmeter til Windows";

        // Top
        ComboBox cbPort;
        Button btnRefreshPorts, btnFind;
        Label lblConn;
        TabControl tabs;
        StatusStrip statusStrip;
        ToolStripStatusLabel stLabel;
        ToolStripProgressBar stProgress;

        // Live
        Label lblW, lblA, lblV, lblHz, lblLiveInfo;
        Button btnLive;
        ChartPanel liveChart;
        CancellationTokenSource liveCts;

        // Status
        ListView lvStatus;
        Button btnReadStatus, btnSyncClock, btnSetInterval, btnSetText, btnSetTarif, btnSetPeriod;
        NumericUpDown numInterval;
        TextBox txtText, txtTarif;
        ComboBox cbPeriod;

        // Logning
        Button btnStartLog, btnStopLog, btnGetLog, btnExportCsv, btnSaveRaw, btnOpenRaw;
        NumericUpDown numLogInterval;
        TextBox txtLogText;
        Label lblLogSummary;
        DataGridView grid;
        ChartPanel logChart;
        string lastRaw;
        List<LogSeries> lastSeries = new List<LogSeries>();
        double tarifKr = double.NaN;

        // Kommunikation
        TextBox txtLog;
        TextBox txtManualObis;
        Button btnManualRead, btnClearLog;

        public string OpenFileOnStart;
        readonly List<Control> busyControls = new List<Control>();
        bool busy;

        public MainForm()
        {
            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = AppTitle;
            Font = new Font("Segoe UI", 9.5f);
            ClientSize = new Size(1040, 700);
            MinimumSize = new Size(880, 600);
            StartPosition = FormStartPosition.CenterScreen;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            BuildTop();
            BuildTabs();
            BuildStatusStrip();

            Controls.Add(tabs);
            Controls.Add(BuildTopPanel());
            Controls.Add(statusStrip);

            RefreshPorts();
            string saved = Settings.Get("port");
            if (saved != null && cbPort.Items.Contains(saved)) cbPort.SelectedItem = saved;

            Shown += delegate
            {
                if (OpenFileOnStart == null) return;
                try { LoadRaw(File.ReadAllText(OpenFileOnStart, Encoding.GetEncoding(28591)), false); tabs.SelectedIndex = 2; }
                catch (Exception ex) { ShowError("Kunne ikke åbne " + OpenFileOnStart + ": " + ex.Message); }
            };
            FormClosing += delegate { if (liveCts != null) liveCts.Cancel(); SavePort(); };
        }

        // =================================================================
        // Opbygning af UI
        // =================================================================
        void BuildTop()
        {
            cbPort = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 110 };
            btnRefreshPorts = new Button { Text = "Opdatér", AutoSize = true };
            btnFind = new Button { Text = "Find måleren automatisk", AutoSize = true };
            lblConn = new Label { AutoSize = true, Text = "Ikke forbundet", ForeColor = Color.DimGray, Padding = new Padding(8, 6, 0, 0) };
            btnRefreshPorts.Click += delegate { RefreshPorts(); };
            btnFind.Click += async delegate { await FindMeter(); };
            busyControls.Add(btnFind);
            busyControls.Add(cbPort);
        }

        Control BuildTopPanel()
        {
            FlowLayoutPanel p = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, Padding = new Padding(8, 8, 8, 4), WrapContents = false };
            p.Controls.Add(new Label { Text = "COM-port:", AutoSize = true, Padding = new Padding(0, 6, 0, 0) });
            p.Controls.Add(cbPort);
            p.Controls.Add(btnRefreshPorts);
            p.Controls.Add(btnFind);
            p.Controls.Add(lblConn);
            return p;
        }

        void BuildStatusStrip()
        {
            statusStrip = new StatusStrip();
            stLabel = new ToolStripStatusLabel("Klar") { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
            stProgress = new ToolStripProgressBar { Visible = false, Width = 200 };
            statusStrip.Items.Add(stLabel);
            statusStrip.Items.Add(stProgress);
        }

        void BuildTabs()
        {
            tabs = new TabControl { Dock = DockStyle.Fill, Padding = new Point(14, 5) };
            tabs.TabPages.Add(BuildLiveTab());
            tabs.TabPages.Add(BuildStatusTab());
            tabs.TabPages.Add(BuildLogTab());
            tabs.TabPages.Add(BuildCommTab());
        }

        TabPage BuildLiveTab()
        {
            TabPage tp = new TabPage("Live-måling");
            TableLayoutPanel t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 3, Padding = new Padding(10) };
            for (int i = 0; i < 4; i++) t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
            t.RowStyles.Add(new RowStyle(SizeType.Absolute, 130));
            t.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            lblW = BigValue(t, 0, "Effekt", "W", Color.FromArgb(0, 110, 190));
            lblA = BigValue(t, 1, "Strøm", "A", Color.FromArgb(60, 60, 60));
            lblV = BigValue(t, 2, "Spænding", "V", Color.FromArgb(60, 60, 60));
            lblHz = BigValue(t, 3, "Frekvens", "Hz", Color.FromArgb(60, 60, 60));

            FlowLayoutPanel bar = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
            btnLive = new Button { Text = "▶  Start live-måling", AutoSize = true, Padding = new Padding(6, 2, 6, 2) };
            btnLive.Click += delegate { ToggleLive(); };
            lblLiveInfo = new Label { AutoSize = true, Padding = new Padding(10, 8, 0, 0), ForeColor = Color.DimGray,
                Text = "Aflæser effekt, strøm, spænding og frekvens ca. hvert sekund." };
            bar.Controls.Add(btnLive);
            bar.Controls.Add(lblLiveInfo);
            t.Controls.Add(bar, 0, 1);
            t.SetColumnSpan(bar, 4);

            liveChart = new ChartPanel { Dock = DockStyle.Fill, YLabel = "Watt", EmptyText = "Start live-måling for at se en graf" };
            t.Controls.Add(liveChart, 0, 2);
            t.SetColumnSpan(liveChart, 4);
            tp.Controls.Add(t);
            return tp;
        }

        Label BigValue(TableLayoutPanel t, int col, string caption, string unit, Color color)
        {
            Panel box = new Panel { Dock = DockStyle.Fill, Margin = new Padding(6), BackColor = Color.White, BorderStyle = BorderStyle.FixedSingle };
            Label cap = new Label { Text = caption + " (" + unit + ")", Dock = DockStyle.Top, Height = 28, ForeColor = Color.DimGray, Padding = new Padding(8, 6, 0, 0) };
            Label val = new Label { Text = "–", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 30f, FontStyle.Bold), ForeColor = color };
            box.Controls.Add(val);
            box.Controls.Add(cap);
            t.Controls.Add(box, col, 0);
            return val;
        }

        TabPage BuildStatusTab()
        {
            TabPage tp = new TabPage("Status og indstillinger");
            TableLayoutPanel sc = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
            sc.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52));
            sc.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48));
            sc.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            tp.Controls.Add(sc);

            // Venstre: status
            Panel left = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10) };
            btnReadStatus = new Button { Text = "Læs status fra måleren", AutoSize = true, Dock = DockStyle.Top };
            btnReadStatus.Click += async delegate { await ReadStatus(); };
            busyControls.Add(btnReadStatus);
            lvStatus = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = true, HeaderStyle = ColumnHeaderStyle.Nonclickable };
            lvStatus.Columns.Add("Egenskab", 220);
            lvStatus.Columns.Add("Værdi", 280);
            left.Controls.Add(lvStatus);
            left.Controls.Add(new Label { Height = 8, Dock = DockStyle.Top });
            left.Controls.Add(btnReadStatus);
            sc.Controls.Add(left, 0, 0);

            // Højre: indstillinger
            TableLayoutPanel r = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, Padding = new Padding(10) };
            r.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            r.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            r.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            Label head = new Label { Text = "Indstillinger", Font = new Font(Font, FontStyle.Bold), AutoSize = true, Margin = new Padding(3, 3, 3, 10) };
            r.Controls.Add(head, 0, 0); r.SetColumnSpan(head, 3);

            btnSyncClock = new Button { Text = "Sæt urets dato og tid til PC'ens", AutoSize = true };
            btnSyncClock.Click += async delegate { await SyncClock(); };
            r.Controls.Add(new Label { Text = "Ur:", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 1);
            r.Controls.Add(btnSyncClock, 1, 1); r.SetColumnSpan(btnSyncClock, 2);

            numInterval = new NumericUpDown { Minimum = 1, Maximum = 99, Value = 1, Width = 70 };
            btnSetInterval = new Button { Text = "Sæt", AutoSize = true };
            btnSetInterval.Click += async delegate { await SetInterval((int)numInterval.Value); };
            r.Controls.Add(new Label { Text = "Loginterval (min):", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 2);
            r.Controls.Add(numInterval, 1, 2);
            r.Controls.Add(btnSetInterval, 2, 2);

            txtText = new TextBox { MaxLength = 30, Dock = DockStyle.Fill };
            btnSetText = new Button { Text = "Sæt", AutoSize = true };
            btnSetText.Click += async delegate { await SetText(txtText.Text); };
            r.Controls.Add(new Label { Text = "Navn/tekst (maks 30):", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 3);
            r.Controls.Add(txtText, 1, 3);
            r.Controls.Add(btnSetText, 2, 3);

            txtTarif = new TextBox { Width = 80, Text = "1,550" };
            btnSetTarif = new Button { Text = "Sæt", AutoSize = true };
            btnSetTarif.Click += async delegate { await SetTarif(txtTarif.Text); };
            r.Controls.Add(new Label { Text = "Elpris (kr/kWh):", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 4);
            r.Controls.Add(txtTarif, 1, 4);
            r.Controls.Add(btnSetTarif, 2, 4);

            cbPeriod = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };
            cbPeriod.Items.AddRange(new object[] { "1 døgn", "7 døgn", "30 døgn", "Valgfri (start til stop)" });
            cbPeriod.SelectedIndex = 0;
            btnSetPeriod = new Button { Text = "Sæt", AutoSize = true };
            btnSetPeriod.Click += async delegate { await SetPeriod(); };
            r.Controls.Add(new Label { Text = "Måleperiode:", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 5);
            r.Controls.Add(cbPeriod, 1, 5);
            r.Controls.Add(btnSetPeriod, 2, 5);

            Label note = new Label { AutoSize = true, MaximumSize = new Size(420, 0), ForeColor = Color.DimGray, Margin = new Padding(3, 14, 3, 3),
                Text = "Hver handling åbner en kort forbindelse til måleren. Ved 300 baud tager hver aflæsning omkring et sekund, så det er normalt at status tager 10-20 sekunder." };
            r.Controls.Add(note, 0, 6); r.SetColumnSpan(note, 3);
            sc.Controls.Add(r, 1, 0);

            busyControls.AddRange(new Control[] { btnSyncClock, btnSetInterval, btnSetText, btnSetTarif, btnSetPeriod });
            return tp;
        }

        TabPage BuildLogTab()
        {
            TabPage tp = new TabPage("Logning og data");
            TableLayoutPanel t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(8) };
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            FlowLayoutPanel row1 = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = true };
            row1.Controls.Add(new Label { Text = "Ny logning – interval (min):", AutoSize = true, Padding = new Padding(0, 7, 0, 0) });
            numLogInterval = new NumericUpDown { Minimum = 1, Maximum = 99, Value = 1, Width = 60 };
            row1.Controls.Add(numLogInterval);
            row1.Controls.Add(new Label { Text = "Navn:", AutoSize = true, Padding = new Padding(8, 7, 0, 0) });
            txtLogText = new TextBox { Width = 160, MaxLength = 30 };
            row1.Controls.Add(txtLogText);
            btnStartLog = new Button { Text = "Slet gammel log og start ny", AutoSize = true };
            btnStartLog.Click += async delegate { await StartNewLog(); };
            row1.Controls.Add(btnStartLog);
            btnStopLog = new Button { Text = "Stop logning", AutoSize = true };
            btnStopLog.Click += async delegate { await StopLog(); };
            row1.Controls.Add(btnStopLog);
            t.Controls.Add(row1, 0, 0);

            FlowLayoutPanel row2 = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = true };
            btnGetLog = new Button { Text = "⬇  Hent logdata fra måleren", AutoSize = true, Font = new Font(Font, FontStyle.Bold) };
            btnGetLog.Click += async delegate { await GetLogData(); };
            btnExportCsv = new Button { Text = "Eksportér til Excel…", AutoSize = true, Enabled = false };
            btnExportCsv.Click += delegate { Export(); };
            btnSaveRaw = new Button { Text = "Gem rå data…", AutoSize = true, Enabled = false };
            btnSaveRaw.Click += delegate { SaveRaw(); };
            btnOpenRaw = new Button { Text = "Åbn gemt rå fil…", AutoSize = true };
            btnOpenRaw.Click += delegate { OpenRaw(); };
            row2.Controls.AddRange(new Control[] { btnGetLog, btnExportCsv, btnSaveRaw, btnOpenRaw });
            t.Controls.Add(row2, 0, 1);

            lblLogSummary = new Label { AutoSize = true, Padding = new Padding(3, 6, 3, 6), ForeColor = Color.FromArgb(40, 40, 40),
                Text = "Ingen data hentet endnu." };
            t.Controls.Add(lblLogSummary, 0, 2);

            TableLayoutPanel sc = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = new Padding(0) };
            sc.RowStyles.Add(new RowStyle(SizeType.Percent, 45));
            sc.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
            logChart = new ChartPanel { Dock = DockStyle.Fill, YLabel = "Watt", EmptyText = "Hent logdata for at se forbruget over tid" };
            sc.Controls.Add(logChart, 0, 0);
            grid = new DataGridView { Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
                RowHeadersVisible = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                BackgroundColor = Color.White, VirtualMode = true };
            grid.Columns.Add("serie", "Serie");
            grid.Columns.Add("tid", "Tidspunkt (dansk tid)");
            grid.Columns.Add("dst", "Sommertid");
            grid.Columns.Add("w", "Effekt (W)");
            grid.Columns.Add("a", "Strøm (A)");
            grid.Columns.Add("v", "Spænding (V)");
            grid.Columns.Add("wh", "Forbrug akk. (Wh)");
            grid.CellValueNeeded += GridCellValueNeeded;
            sc.Controls.Add(grid, 0, 1);
            t.Controls.Add(sc, 0, 3);

            tp.Controls.Add(t);
            busyControls.AddRange(new Control[] { btnStartLog, btnStopLog, btnGetLog });
            return tp;
        }

        TabPage BuildCommTab()
        {
            TabPage tp = new TabPage("Kommunikation");
            txtLog = new TextBox { Dock = DockStyle.Fill, Multiline = true, ScrollBars = ScrollBars.Both, ReadOnly = true, WordWrap = false,
                Font = new Font("Consolas", 9f), BackColor = Color.White };
            FlowLayoutPanel bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(4) };
            bar.Controls.Add(new Label { Text = "Læs OBIS-kode manuelt:", AutoSize = true, Padding = new Padding(0, 7, 0, 0) });
            txtManualObis = new TextBox { Width = 100, Text = "1.7.1" };
            btnManualRead = new Button { Text = "Læs", AutoSize = true };
            btnManualRead.Click += async delegate { await ManualRead(); };
            btnClearLog = new Button { Text = "Ryd", AutoSize = true };
            btnClearLog.Click += delegate { txtLog.Clear(); };
            bar.Controls.AddRange(new Control[] { txtManualObis, btnManualRead, btnClearLog });
            bar.Controls.Add(new Label { AutoSize = true, ForeColor = Color.DimGray, Padding = new Padding(10, 7, 0, 0),
                Text = "Fx 1.7.1 effekt · 12.7 spænding · 1.8.1 kWh · 0.9.1 tid · 0.8.4 interval" });
            tp.Controls.Add(txtLog);
            tp.Controls.Add(bar);
            busyControls.Add(btnManualRead);
            return tp;
        }

        // =================================================================
        // Fælles
        // =================================================================
        void RefreshPorts()
        {
            string sel = cbPort.SelectedItem as string;
            cbPort.Items.Clear();
            string[] ports = SerialPort.GetPortNames();
            Array.Sort(ports, delegate(string a, string b) { return PortNum(a).CompareTo(PortNum(b)); });
            foreach (string p in ports) if (!cbPort.Items.Contains(p)) cbPort.Items.Add(p);
            if (sel != null && cbPort.Items.Contains(sel)) cbPort.SelectedItem = sel;
            else if (cbPort.Items.Count > 0) cbPort.SelectedIndex = cbPort.Items.Count - 1;
            SetStatus(cbPort.Items.Count == 0
                ? "Ingen COM-porte fundet. Sæt USB-kablet i og tryk Opdatér (installér evt. driver til USB-seriel-adapteren)."
                : cbPort.Items.Count + " COM-port(e) fundet.");
        }

        static int PortNum(string p)
        {
            int n;
            return int.TryParse(MeterValue.Digits(p), out n) ? n : 0;
        }

        void SavePort()
        {
            string p = cbPort.SelectedItem as string;
            if (p != null) Settings.Set("port", p);
        }

        string SelectedPort()
        {
            string p = cbPort.SelectedItem as string;
            if (p == null) throw new MeterException("Vælg en COM-port først (eller tryk \"Find måleren automatisk\").");
            return p;
        }

        void Log(string s)
        {
            if (IsDisposed) return;
            if (InvokeRequired) { try { BeginInvoke(new Action<string>(Log), s); } catch { } return; }
            if (txtLog.TextLength > 400000) txtLog.Text = txtLog.Text.Substring(200000);
            txtLog.AppendText(DateTime.Now.ToString("HH:mm:ss.fff") + "  " + s + Environment.NewLine);
        }

        void SetStatus(string s)
        {
            if (InvokeRequired) { BeginInvoke(new Action<string>(SetStatus), s); return; }
            stLabel.Text = s;
        }

        void SetProgress(int value, int max)
        {
            if (InvokeRequired) { BeginInvoke(new Action<int, int>(SetProgress), value, max); return; }
            if (max <= 0) { stProgress.Visible = false; return; }
            stProgress.Visible = true;
            stProgress.Maximum = max;
            stProgress.Value = Math.Max(0, Math.Min(max, value));
        }

        void SetBusy(bool b)
        {
            busy = b;
            foreach (Control c in busyControls) c.Enabled = !b;
            btnLive.Enabled = !b || liveCts != null;
            UseWaitCursor = b && liveCts == null;
        }

        void Connected(string productId, string port)
        {
            if (InvokeRequired) { BeginInvoke(new Action<string, string>(Connected), productId, port); return; }
            lastProductId = productId;
            lblConn.Text = "✔ " + productId + " på " + port;
            lblConn.ForeColor = Color.ForestGreen;
            SavePort();
        }

        /// <summary>Kører en handling mod måleren i baggrunden med fejlhåndtering.</summary>
        async Task<bool> Run(string what, MeterMode mode, Action<MeterSession> action)
        {
            if (busy) return false;
            string port;
            try { port = SelectedPort(); }
            catch (Exception ex) { ShowError(ex.Message); return false; }

            SetBusy(true);
            SetStatus(what + "…");
            Log("=== " + what + " ===");
            try
            {
                await Task.Run(delegate
                {
                    using (MeterSession s = MeterSession.Open(port, mode, Log))
                    {
                        Connected(s.ProductId, port);
                        action(s);
                    }
                });
                SetStatus(what + " – færdig.");
                return true;
            }
            catch (Exception ex)
            {
                Log("FEJL: " + ex.Message);
                SetStatus(what + " mislykkedes.");
                ShowError(ex.Message);
                return false;
            }
            finally
            {
                SetProgress(0, 0);
                SetBusy(false);
            }
        }

        void ShowError(string msg)
        {
            MessageBox.Show(this, msg, AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        // =================================================================
        // Find måler
        // =================================================================
        async Task FindMeter()
        {
            if (busy) return;
            RefreshPorts();
            List<string> ports = new List<string>();
            foreach (object o in cbPort.Items) ports.Add((string)o);
            if (ports.Count == 0) { ShowError("Der er ingen COM-porte på denne PC. Sæt USB-kablet i og prøv igen."); return; }
            ports.Reverse(); // USB-adaptere får typisk de højeste numre

            SetBusy(true);
            string found = null, id = null;
            try
            {
                int i = 0;
                foreach (string p in ports)
                {
                    i++;
                    SetStatus("Leder efter måleren på " + p + " (" + i + "/" + ports.Count + ")…");
                    SetProgress(i, ports.Count);
                    string port = p;
                    string res = await Task.Run(delegate
                    {
                        try
                        {
                            using (MeterSession s = MeterSession.Open(port, MeterMode.Programming300, Log))
                                return s.ProductId;
                        }
                        catch (Exception ex) { Log(port + ": " + ex.Message); return null; }
                    });
                    if (res != null) { found = p; id = res; break; }
                }
            }
            finally
            {
                SetProgress(0, 0);
                SetBusy(false);
            }
            if (found != null)
            {
                cbPort.SelectedItem = found;
                Connected(id, found);
                SetStatus("Måleren fundet på " + found + ".");
            }
            else
            {
                SetStatus("Måleren blev ikke fundet.");
                ShowError("Måleren svarede ikke på nogen COM-port.\n\nTjek at:\n• Spar'o'meteret sidder i en stikkontakt\n• USB-kablet er sat i både PC og måler\n• Driveren til USB-kablet er installeret (se Enhedshåndtering → Porte (COM & LPT))");
            }
        }

        // =================================================================
        // Live
        // =================================================================
        void ToggleLive()
        {
            if (liveCts != null) { liveCts.Cancel(); return; }
            string port;
            try { port = SelectedPort(); }
            catch (Exception ex) { ShowError(ex.Message); return; }

            liveCts = new CancellationTokenSource();
            CancellationToken ct = liveCts.Token;
            SetBusy(true);
            btnLive.Text = "■  Stop live-måling";
            liveChart.Clear();
            SetStatus("Live-måling kører…");
            Log("=== Live-måling ===");

            Task.Run(delegate
            {
                // Måleren afviser (ERROR_invalid_command) nye aflæsninger efter en pause i samme
                // forbindelse. Derfor læses der uden pause, og forbindelsen genåbnes automatisk
                // når måleren afviser.
                MeterSession s = null;
                int failures = 0;
                try
                {
                    while (!ct.IsCancellationRequested)
                    {
                        try
                        {
                            if (s == null)
                            {
                                s = MeterSession.Open(port, MeterMode.Programming9600, Log);
                                Connected(s.ProductId, port);
                            }
                            double w = MeterValue.Number(s.Read("1.7.1"));
                            double a = MeterValue.Number(s.Read("11.7"));
                            double v = MeterValue.Number(s.Read("12.7"));
                            double hz = MeterValue.Number(s.Read("14.7"));
                            failures = 0;
                            DateTime now = DateTime.Now;
                            BeginInvoke(new Action(delegate
                            {
                                lblW.Text = w.ToString("0.0", Dk);
                                lblA.Text = a.ToString("0.000", Dk);
                                lblV.Text = v.ToString("0", Dk);
                                lblHz.Text = double.IsNaN(hz) ? "–" : hz.ToString("0.#", Dk);
                                liveChart.AddPoint(now, w, 7200);
                            }));
                        }
                        catch (MeterException ex)
                        {
                            failures++;
                            Log("Genåbner forbindelsen (" + ex.Message + ")");
                            if (s != null) { s.Dispose(); s = null; }
                            if (failures >= 4) throw;
                            ct.WaitHandle.WaitOne(300);
                        }
                    }
                }
                finally
                {
                    if (s != null) s.Dispose();
                }
            }, ct).ContinueWith(delegate(Task t)
            {
                liveCts = null;
                btnLive.Text = "▶  Start live-måling";
                SetBusy(false);
                if (t.IsFaulted)
                {
                    Exception ex = t.Exception.GetBaseException();
                    Log("FEJL: " + ex.Message);
                    SetStatus("Live-måling stoppet pga. fejl.");
                    ShowError(ex.Message);
                }
                else SetStatus("Live-måling stoppet.");
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        // =================================================================
        // Status og indstillinger
        // =================================================================
        async Task ReadStatus()
        {
            string[][] items = {
                new[] { "0.9.2", "Dato" }, new[] { "0.9.1", "Tid" }, new[] { "128.128", "Navn/tekst" },
                new[] { "0.8.4", "Loginterval" }, new[] { "130.130", "Logget tid" }, new[] { "130.128", "Måleperiode" },
                new[] { "1.8.1", "Forbrug siden nulstilling" }, new[] { "1.3.1", "Laveste effekt" }, new[] { "1.6.1", "Højeste effekt" },
                new[] { "129.128", "Elpris (tarif)" }, new[] { "129.130", "Pris for perioden" }, new[] { "129.129", "Pris pr. år (ved nuv. effekt)" },
                new[] { "130.131", "Oppetid" }, new[] { "96.1.0", "Serienummer" }, new[] { "0.2.0", "Softwareversion" } };
            Dictionary<string, string> vals = new Dictionary<string, string>();
            string pid = null;
            lvStatus.Items.Clear();
            await Run("Læser status", MeterMode.Programming300, delegate(MeterSession s)
            {
                pid = s.ProductId;
                for (int i = 0; i < items.Length; i++)
                {
                    SetProgress(i + 1, items.Length);
                    try { vals[items[i][0]] = s.Read(items[i][0]); }
                    catch (MeterException ex) { vals[items[i][0]] = "(" + ex.Message + ")"; }
                }
            });
            if (pid == null) return;

            lvStatus.BeginUpdate();
            AddStatus("Produkt-ID", pid);
            DateTime? dt = vals.ContainsKey("0.9.2") ? MeterValue.DateTimeOf(vals["0.9.2"], vals["0.9.1"]) : null;
            if (dt.HasValue)
            {
                double diff = (dt.Value - DateTime.Now).TotalSeconds;
                AddStatus("Målerens ur", dt.Value.ToString("dd-MM-yyyy HH:mm:ss", Dk) +
                    (Math.Abs(diff) > 60 ? "  (afviger " + MeterValue.Duration(Math.Abs(diff)) + " fra PC)" : "  (OK)"));
            }
            foreach (string[] it in items)
            {
                if (it[0] == "0.9.2" || it[0] == "0.9.1") continue;
                string raw;
                if (!vals.TryGetValue(it[0], out raw)) continue;
                AddStatus(it[1], Pretty(it[0], raw));
                if (it[0] == "128.128" && !raw.StartsWith("(")) { txtText.Text = raw.Trim(); txtLogText.Text = raw.Trim(); }
                if (it[0] == "129.128") { tarifKr = MeterValue.Number(raw); if (!double.IsNaN(tarifKr)) txtTarif.Text = tarifKr.ToString("0.000", Dk); }
                if (it[0] == "0.8.4") { double iv = MeterValue.Number(raw); if (iv >= 1 && iv <= 99) { numInterval.Value = (decimal)iv; numLogInterval.Value = (decimal)iv; } }
            }
            lvStatus.EndUpdate();
        }

        void AddStatus(string k, string v)
        {
            lvStatus.Items.Add(new ListViewItem(new[] { k, v }));
        }

        static string Pretty(string obis, string raw)
        {
            if (raw.StartsWith("(")) return raw;
            double n = MeterValue.Number(raw);
            string unit = MeterValue.Unit(raw);
            switch (obis)
            {
                case "130.130":
                case "130.131":
                    if (unit.StartsWith("s", StringComparison.OrdinalIgnoreCase) && !double.IsNaN(n))
                        return MeterValue.Duration(n) + "   [" + raw + "]";
                    break;
                case "0.8.4": return double.IsNaN(n) ? raw : n.ToString("0", Dk) + " min";
                case "130.128": return double.IsNaN(n) ? raw : (n == 0 ? "Valgfri (start til stop)" : n.ToString("0", Dk) + " døgn");
                case "129.128": return double.IsNaN(n) ? raw : n.ToString("0.000", Dk) + " kr/kWh";
                case "129.129":
                case "129.130": return double.IsNaN(n) ? raw : n.ToString("0.00", Dk) + " kr";
            }
            if (!double.IsNaN(n) && unit.Length > 0) return n.ToString("0.###", Dk) + " " + unit;
            return raw;
        }

        async Task SyncClock()
        {
            await Run("Sætter ur", MeterMode.Programming300, delegate(MeterSession s)
            {
                WriteClock(s);
            });
        }

        /// <summary>
        /// Stiller målerens ur til PC'ens lokale tid (dansk tid, med sommertid når den gælder).
        /// Dato og tid skrives hver for sig; tæt på midnat ventes der, så de ikke kommer fra hver sin dag.
        /// </summary>
        void WriteClock(MeterSession s)
        {
            DateTime now = DateTime.Now;
            if (now.TimeOfDay > new TimeSpan(23, 59, 50))
            {
                Log("Venter til efter midnat, så dato og tid passer sammen");
                Thread.Sleep((int)(now.Date.AddDays(1).AddSeconds(1) - now).TotalMilliseconds);
            }
            DateTime date = DateTime.Now;
            s.Write("0.9.2", date.ToString("yyMMdd", MeterValue.Inv));
            // Skrivningen tager ca. 0,7 s ved 300 baud; læg et halvt sekund til
            DateTime t = DateTime.Now.AddMilliseconds(500);
            if (t.Date != date.Date) s.Write("0.9.2", t.ToString("yyMMdd", MeterValue.Inv));
            s.Write("0.9.1", t.ToString("HHmmss", MeterValue.Inv));
            Log("Ur stillet til " + t.ToString("dd-MM-yyyy HH:mm:ss", Dk) + (MeterTime.IsSummer(t) ? " (sommertid)" : " (normaltid/vintertid)"));
        }

        static string IntervalString(int min)
        {
            return min.ToString("00", MeterValue.Inv) + "*min";
        }

        async Task SetInterval(int min)
        {
            await Run("Sætter loginterval til " + min + " min", MeterMode.Programming300, delegate(MeterSession s)
            {
                s.Write("0.8.4", IntervalString(min));
            });
        }

        static string CleanText(string t)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char c in t) if (c >= 32 && c < 127 && c != '(' && c != ')') sb.Append(c);
            string r = sb.ToString();
            return r.Length > 30 ? r.Substring(0, 30) : r;
        }

        async Task SetText(string text)
        {
            string clean = CleanText(text);
            if (clean != text) txtText.Text = clean;
            await Run("Sætter navn", MeterMode.Programming300, delegate(MeterSession s) { s.Write("128.128", clean); });
        }

        async Task SetTarif(string text)
        {
            double v;
            if (!double.TryParse(text.Replace('.', ','), NumberStyles.Number, Dk, out v) || v < 0 || v > 9.999)
            {
                ShowError("Skriv elprisen i kr. pr. kWh, fx 2,450 (mellem 0 og 9,999).");
                return;
            }
            if (await Run("Sætter elpris", MeterMode.Programming300, delegate(MeterSession s) { s.Write("129.128", v.ToString("0.000", MeterValue.Inv)); }))
                tarifKr = v;
        }

        async Task SetPeriod()
        {
            int[] days = { 1, 7, 30, 0 };
            int d = days[Math.Max(0, cbPeriod.SelectedIndex)];
            await Run("Sætter måleperiode", MeterMode.Programming9600, delegate(MeterSession s)
            {
                s.Write("130.128", d.ToString(MeterValue.Inv).PadLeft(2) + "*Tage");
            });
        }

        // =================================================================
        // Logning
        // =================================================================
        async Task StartNewLog()
        {
            if (MessageBox.Show(this, "Alle logdata i måleren slettes, og en ny logning startes med " + numLogInterval.Value +
                " minutters interval.\n\nHar du hentet de gamle data, du vil gemme?", AppTitle,
                MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;

            int iv = (int)numLogInterval.Value;
            string text = CleanText(txtLogText.Text);
            if (!await Run("Sletter log", MeterMode.Manufacturer9600, delegate(MeterSession s) { s.Execute("131.132", "zero"); })) return;
            await Task.Delay(1500);
            if (!await Run("Indstiller ur og interval", MeterMode.Programming300, delegate(MeterSession s)
            {
                WriteClock(s);
                s.Write("0.8.4", IntervalString(iv));
                if (text.Length > 0) s.Write("128.128", text);
            })) return;
            await Task.Delay(1500);
            // Måleren starter selv logningen igen efter nulstilling (og når den får strøm).
            // En NAK på start betyder derfor normalt blot, at den allerede logger.
            if (await Run("Starter logning", MeterMode.Manufacturer9600, delegate(MeterSession s)
            {
                try { s.Execute("131.130", "start"); }
                catch (MeterException ex) { Log("Start afvist (" + ex.Message + ") - måleren logger formentlig allerede"); }
            }))
            {
                SetStatus("Logning kører fra " + DateTime.Now.ToString("dd-MM-yyyy HH:mm", Dk) + " med " + iv + " min interval.");
                MessageBox.Show(this, "Logningen er startet.\n\nDu kan nu tage måleren med ud og sætte den til det apparat, du vil måle på. " +
                    "Når du vil se resultatet, sætter du måleren til PC'en igen og trykker \"Hent logdata\".", AppTitle,
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        async Task StopLog()
        {
            await Run("Stopper logning", MeterMode.Manufacturer9600, delegate(MeterSession s) { s.Execute("131.131", "stop"); });
        }

        async Task GetLogData()
        {
            string raw = null;
            int expectedBytes = 0;
            // Find først logget tid og interval, så vi kan vise fremskridt
            await Run("Læser logstatus", MeterMode.Programming300, delegate(MeterSession s)
            {
                try
                {
                    double secs = MeterValue.Number(s.Read("130.130"));
                    double iv = MeterValue.Number(s.Read("0.8.4"));
                    if (!double.IsNaN(secs) && !double.IsNaN(iv) && iv > 0)
                        expectedBytes = (int)(secs / (iv * 60) * 18 + 60);
                    tarifKr = MeterValue.Number(s.Read("129.128"));
                }
                catch (MeterException ex) { Log("Kunne ikke læse logstatus: " + ex.Message); }
            });
            await Task.Delay(800);
            bool ok = await Run("Henter logdata (kan tage et par minutter)", MeterMode.Programming9600, delegate(MeterSession s)
            {
                raw = s.ReadLogData(delegate(int n)
                {
                    if (expectedBytes > 0) SetProgress(Math.Min(n, expectedBytes), expectedBytes);
                    SetStatus("Henter logdata… " + (n / 1024.0).ToString("0.0", Dk) + " kB modtaget");
                });
            });
            if (!ok || raw == null) return;
            LoadRaw(raw, true);
        }

        void LoadRaw(string raw, bool autoSave)
        {
            List<LogSeries> series = LogParser.Parse(raw);
            lastRaw = raw;
            lastSeries = series;
            gridCache = null;
            btnSaveRaw.Enabled = true;
            btnExportCsv.Enabled = series.Count > 0;

            List<LogPoint> all = AllPoints();
            grid.RowCount = 0;
            grid.RowCount = all.Count;
            logChart.SetSeries(series);

            if (all.Count == 0)
            {
                lblLogSummary.Text = "Der blev modtaget data, men ingen målepunkter kunne aflæses. Se fanen Kommunikation.";
                return;
            }
            double sumWh = 0, minW = double.MaxValue, maxW = 0, sumW = 0;
            foreach (LogSeries s in series)
                if (s.Points.Count > 0) sumWh += s.Points[s.Points.Count - 1].WhAccumulated;
            foreach (LogPoint p in all) { sumW += p.Watt; minW = Math.Min(minW, p.Watt); maxW = Math.Max(maxW, p.Watt); }
            double avgW = sumW / all.Count;
            string price = "";
            if (!double.IsNaN(tarifKr) && tarifKr > 0)
                price = string.Format(Dk, "   ·   Pris: {0:0.00} kr   ·   Ved samme forbrug hele året: {1:0} kr/år (elpris {2:0.000} kr/kWh)",
                    sumWh / 1000 * tarifKr, avgW * 24 * 365 / 1000 * tarifKr, tarifKr);
            lblLogSummary.Text = string.Format(Dk,
                "{0} målinger i {1} serie(r)   ·   {2:dd-MM-yyyy HH:mm} – {3:dd-MM-yyyy HH:mm}   ·   Forbrug: {4:0.000} kWh   ·   Gns. {5:0.0} W (min {6:0.0} / maks {7:0.0} W){8}",
                all.Count, series.Count, all[0].Time, all[all.Count - 1].Time, sumWh / 1000, avgW, minW, maxW, price);

            List<string> notes = new List<string>();
            foreach (LogSeries ls in series)
            {
                if (ls.MeterStart.Year <= 2000) { notes.Add("Målerens ur var ikke stillet (år 2000) – tidspunkterne passer ikke med virkeligheden"); break; }
            }
            foreach (LogSeries ls in series)
            {
                if (ls.Points.Count > 1 && ls.Points[0].IsSummerTime != ls.Points[ls.Points.Count - 1].IsSummerTime)
                { notes.Add("Målingen går hen over et skift mellem sommer- og vintertid – tidspunkterne er korrigeret"); break; }
            }
            if (notes.Count > 0) lblLogSummary.Text += "\n⚠ " + string.Join("\n⚠ ", notes.ToArray());

            if (autoSave)
            {
                try
                {
                    string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "SparOmeter");
                    Directory.CreateDirectory(dir);
                    string f = Path.Combine(dir, "logdata_" + DateTime.Now.ToString("yyyy-MM-dd_HHmmss") + ".raw");
                    File.WriteAllText(f, raw, Encoding.GetEncoding(28591));
                    Log("Rå data gemt automatisk: " + f);
                    SetStatus("Logdata hentet – rå kopi gemt i Dokumenter\\SparOmeter.");
                }
                catch (Exception ex) { Log("Kunne ikke gemme rå kopi: " + ex.Message); }
            }
        }

        List<LogPoint> AllPoints()
        {
            List<LogPoint> all = new List<LogPoint>();
            foreach (LogSeries s in lastSeries) all.AddRange(s.Points);
            return all;
        }

        string lastProductId;
        List<LogPoint> gridCache;
        void GridCellValueNeeded(object sender, DataGridViewCellValueEventArgs e)
        {
            if (gridCache == null || gridCache.Count != grid.RowCount) gridCache = AllPoints();
            if (e.RowIndex >= gridCache.Count) return;
            LogPoint p = gridCache[e.RowIndex];
            switch (e.ColumnIndex)
            {
                case 0: e.Value = p.Series; break;
                case 1: e.Value = p.Time.ToString("dd-MM-yyyy HH:mm", Dk); break;
                case 2: e.Value = p.IsSummerTime ? "Ja" : "Nej"; break;
                case 3: e.Value = p.Watt.ToString("0.0", Dk); break;
                case 4: e.Value = p.Ampere.ToString("0.000", Dk); break;
                case 5: e.Value = p.Volt.ToString("0", Dk); break;
                case 6: e.Value = p.WhAccumulated.ToString("0.0", Dk); break;
            }
        }

        static readonly string[] ExportHeader = {
            "Serie", "Tidspunkt (dansk tid)", "Tidspunkt (UTC)", "Sommertid", "Effekt (W)", "Strøm (A)",
            "Spænding (V)", "Energi i interval (Wh)", "Energi akkumuleret (kWh)", "Pris akkumuleret (kr)" };

        void Export()
        {
            using (SaveFileDialog d = new SaveFileDialog())
            {
                d.Filter = "Excel-projektmappe (*.xlsx)|*.xlsx|CSV, semikolonsepareret (*.csv)|*.csv";
                string name = CleanText(txtLogText.Text).Trim();
                d.FileName = "sparometer_" + (name.Length > 0 ? name.Replace(' ', '_') + "_" : "") + DateTime.Now.ToString("yyyy-MM-dd");
                d.DefaultExt = "xlsx";
                d.AddExtension = true;
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    if (d.FileName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase)) ExportCsv(d.FileName);
                    else ExportXlsx(d.FileName);
                    SetStatus("Eksporteret til " + d.FileName);
                }
                catch (IOException ex)
                {
                    ShowError("Kunne ikke gemme filen. Er den åben i Excel?\n\n" + ex.Message);
                }
            }
        }

        bool HasTarif { get { return !double.IsNaN(tarifKr) && tarifKr > 0; } }

        void ExportXlsx(string file)
        {
            XlSheet data = new XlSheet("Målinger");
            data.FreezeHeader = true;
            data.AutoFilter = true;
            int cols = HasTarif ? ExportHeader.Length : ExportHeader.Length - 1;
            data.ColumnWidths = new double[] { 7, 19, 19, 11, 11, 11, 12, 13, 15, 13 };
            List<XlCell> h = data.AddRow();
            for (int c = 0; c < cols; c++) h.Add(new XlCell(ExportHeader[c], XlStyle.Header));
            foreach (LogSeries ls in lastSeries)
            {
                foreach (LogPoint p in ls.Points)
                {
                    List<XlCell> r = data.AddRow();
                    r.Add(new XlCell(p.Series, XlStyle.Int));
                    r.Add(new XlCell(p.Time, XlStyle.DateTime));
                    r.Add(new XlCell(p.TimeUtc, XlStyle.DateTime));
                    r.Add(new XlCell(p.IsSummerTime ? "Ja" : "Nej", XlStyle.Default));
                    r.Add(new XlCell(p.Watt, XlStyle.Dec1));
                    r.Add(new XlCell(p.Ampere, XlStyle.Dec3));
                    r.Add(new XlCell(p.Volt, XlStyle.Int));
                    r.Add(new XlCell(p.WhInterval, XlStyle.Dec2));
                    r.Add(new XlCell(p.WhAccumulated / 1000.0, XlStyle.Dec3));
                    if (HasTarif) r.Add(new XlCell(p.WhAccumulated / 1000.0 * tarifKr, XlStyle.Dec2));
                }
            }

            XlSheet info = new XlSheet("Info");
            info.ColumnWidths = new double[] { 30, 45 };
            List<LogPoint> all = AllPoints();
            double kwh = 0; foreach (LogSeries ls in lastSeries) if (ls.Points.Count > 0) kwh += ls.Points[ls.Points.Count - 1].WhAccumulated / 1000.0;
            double avg = 0; foreach (LogPoint p in all) avg += p.Watt; if (all.Count > 0) avg /= all.Count;
            AddInfo(info, "SparOmeter – eksport af logdata", null, XlStyle.Bold);
            AddInfo(info, "Eksporteret", DateTime.Now, XlStyle.DateTime);
            AddInfo(info, "Måler", lastProductId ?? "", XlStyle.Default);
            AddInfo(info, "Navn", CleanText(txtLogText.Text), XlStyle.Default);
            AddInfo(info, "Antal målinger", all.Count, XlStyle.Int);
            AddInfo(info, "Antal serier", lastSeries.Count, XlStyle.Int);
            if (all.Count > 0)
            {
                AddInfo(info, "Første måling (dansk tid)", all[0].Time, XlStyle.DateTime);
                AddInfo(info, "Sidste måling (dansk tid)", all[all.Count - 1].Time, XlStyle.DateTime);
            }
            AddInfo(info, "Samlet forbrug (kWh)", kwh, XlStyle.Dec3);
            AddInfo(info, "Gennemsnitlig effekt (W)", avg, XlStyle.Dec1);
            if (HasTarif)
            {
                AddInfo(info, "Elpris (kr/kWh)", tarifKr, XlStyle.Dec3);
                AddInfo(info, "Pris for perioden (kr)", kwh * tarifKr, XlStyle.Dec2);
                AddInfo(info, "Pris pr. år ved samme forbrug (kr)", avg * 24 * 365 / 1000 * tarifKr, XlStyle.Dec2);
            }
            for (int i = 0; i < lastSeries.Count; i++)
            {
                LogSeries ls = lastSeries[i];
                AddInfo(info, "Serie " + (i + 1), string.Format(Dk, "{0} målinger, interval {1} min, målerens starttid {2:dd-MM-yyyy HH:mm} ({3})",
                    ls.Points.Count, ls.IntervalMin, ls.MeterStart,
                    ls.Season == '1' ? "sommertid" : ls.Season == '0' ? "normaltid" : "uden sæsonangivelse"), XlStyle.Default);
            }
            info.AddRow();
            AddInfo(info, "Om tidspunkterne", "Tidspunktet er målerens registreringstidspunkt omregnet til Windows' tidszone. " +
                "UTC-kolonnen er entydig, også i timen hvor uret stilles tilbage om efteråret.", XlStyle.Default);

            XlsxWriter.Save(file, new List<XlSheet> { data, info });
        }

        static void AddInfo(XlSheet sh, string key, object value, XlStyle style)
        {
            List<XlCell> r = sh.AddRow();
            r.Add(new XlCell(key, value == null ? XlStyle.Bold : XlStyle.Bold));
            if (value != null) r.Add(new XlCell(value, style));
        }

        void ExportCsv(string file)
        {
            // Dansk Excel: semikolon som skilletegn, komma som decimaltegn, UTF-8 med BOM
            int cols = HasTarif ? ExportHeader.Length : ExportHeader.Length - 1;
            StringBuilder sb = new StringBuilder();
            string[] header = new string[cols];
            Array.Copy(ExportHeader, header, cols);
            sb.AppendLine(string.Join(";", header));
            foreach (LogPoint p in AllPoints())
            {
                List<string> f = new List<string> {
                    p.Series.ToString(Dk), p.Time.ToString("dd-MM-yyyy HH:mm", Dk), p.TimeUtc.ToString("dd-MM-yyyy HH:mm", Dk),
                    p.IsSummerTime ? "Ja" : "Nej", p.Watt.ToString("0.0", Dk), p.Ampere.ToString("0.000", Dk),
                    p.Volt.ToString("0", Dk), p.WhInterval.ToString("0.00", Dk), (p.WhAccumulated / 1000.0).ToString("0.000", Dk) };
                if (HasTarif) f.Add((p.WhAccumulated / 1000.0 * tarifKr).ToString("0.00", Dk));
                sb.AppendLine(string.Join(";", f.ToArray()));
            }
            File.WriteAllText(file, sb.ToString(), new UTF8Encoding(true));
        }

        void SaveRaw()
        {
            if (lastRaw == null) return;
            using (SaveFileDialog d = new SaveFileDialog())
            {
                d.Filter = "Rå sparometer-data (*.raw)|*.raw|Alle filer|*.*";
                d.FileName = "sparometer_" + DateTime.Now.ToString("yyyy-MM-dd") + ".raw";
                if (d.ShowDialog(this) != DialogResult.OK) return;
                File.WriteAllText(d.FileName, lastRaw, Encoding.GetEncoding(28591));
            }
        }

        void OpenRaw()
        {
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Filter = "Rå sparometer-data (*.raw;*.txt)|*.raw;*.txt|Alle filer|*.*";
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "SparOmeter");
                if (Directory.Exists(dir)) d.InitialDirectory = dir;
                if (d.ShowDialog(this) != DialogResult.OK) return;
                gridCache = null;
                LoadRaw(File.ReadAllText(d.FileName, Encoding.GetEncoding(28591)), false);
                tabs.SelectedIndex = 2;
            }
        }

        async Task ManualRead()
        {
            string obis = txtManualObis.Text.Trim();
            if (obis.Length == 0) return;
            string result = null;
            await Run("Læser " + obis, MeterMode.Programming300, delegate(MeterSession s) { result = s.Read(obis); });
            if (result != null) Log(">>> " + obis + " = " + result);
        }
    }

    // =====================================================================
    // Simpel graf (ingen eksterne afhængigheder)
    // =====================================================================
    public class ChartPanel : Panel
    {
        public string YLabel = "";
        public string EmptyText = "";
        readonly List<List<KeyValuePair<DateTime, double>>> series = new List<List<KeyValuePair<DateTime, double>>>();
        Point? mouse;
        bool utcAxis;
        static readonly CultureInfo Dk = new CultureInfo("da-DK");
        static readonly Color[] Colors = { Color.FromArgb(0, 110, 190), Color.FromArgb(220, 110, 0), Color.FromArgb(40, 150, 70), Color.FromArgb(160, 60, 160) };

        public ChartPanel()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
            BackColor = Color.White;
            MouseMove += delegate(object s, MouseEventArgs e) { mouse = e.Location; Invalidate(); };
            MouseLeave += delegate { mouse = null; Invalidate(); };
        }

        public void Clear() { series.Clear(); utcAxis = false; Invalidate(); }

        DateTime Label(DateTime t) { return utcAxis ? MeterTime.ToLocal(t) : t; }

        public void AddPoint(DateTime t, double y, int maxPoints)
        {
            if (series.Count == 0) series.Add(new List<KeyValuePair<DateTime, double>>());
            List<KeyValuePair<DateTime, double>> s = series[0];
            if (!double.IsNaN(y)) s.Add(new KeyValuePair<DateTime, double>(t, y));
            if (s.Count > maxPoints) s.RemoveAt(0);
            Invalidate();
        }

        public void SetSeries(List<LogSeries> data)
        {
            series.Clear();
            utcAxis = true; // kontinuerlig tidsakse, også hen over skift mellem sommer- og vintertid
            foreach (LogSeries ls in data)
            {
                List<KeyValuePair<DateTime, double>> s = new List<KeyValuePair<DateTime, double>>();
                foreach (LogPoint p in ls.Points) s.Add(new KeyValuePair<DateTime, double>(p.TimeUtc, p.Watt));
                series.Add(s);
            }
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle plot = new Rectangle(64, 26, Math.Max(10, Width - 84), Math.Max(10, Height - 60));

            DateTime tMin = DateTime.MaxValue, tMax = DateTime.MinValue;
            double yMax = 0;
            int n = 0;
            foreach (var s in series) foreach (var p in s)
            {
                if (p.Key < tMin) tMin = p.Key;
                if (p.Key > tMax) tMax = p.Key;
                if (p.Value > yMax) yMax = p.Value;
                n++;
            }
            using (Pen axis = new Pen(Color.FromArgb(200, 200, 200)))
            using (Brush txt = new SolidBrush(Color.FromArgb(90, 90, 90)))
            {
                if (n < 2)
                {
                    TextRenderer.DrawText(g, n == 1 ? "Venter på flere målinger…" : EmptyText, Font, ClientRectangle, Color.Gray,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                    return;
                }
                double niceMax = NiceCeil(yMax <= 0 ? 1 : yMax * 1.08);
                double span = Math.Max(1, (tMax - tMin).TotalSeconds);

                // Y-gitter
                for (int i = 0; i <= 5; i++)
                {
                    double v = niceMax * i / 5;
                    int y = plot.Bottom - (int)(plot.Height * i / 5.0);
                    g.DrawLine(axis, plot.Left, y, plot.Right, y);
                    string lbl = v.ToString(niceMax < 10 ? "0.0" : "0", Dk);
                    SizeF sz = g.MeasureString(lbl, Font);
                    g.DrawString(lbl, Font, txt, plot.Left - sz.Width - 4, y - sz.Height / 2);
                }
                g.DrawString(YLabel, Font, txt, 4, 0);

                // X-labels
                string fmt = span > 2 * 86400 ? "dd/MM HH:mm" : (span > 3600 ? "HH:mm" : "HH:mm:ss");
                for (int i = 0; i <= 5; i++)
                {
                    DateTime t = tMin.AddSeconds(span * i / 5);
                    int x = plot.Left + (int)(plot.Width * i / 5.0);
                    g.DrawLine(axis, x, plot.Bottom, x, plot.Bottom + 4);
                    string lbl = Label(t).ToString(fmt, Dk);
                    SizeF sz = g.MeasureString(lbl, Font);
                    float lx = Math.Max(0, Math.Min(Width - sz.Width, x - sz.Width / 2));
                    g.DrawString(lbl, Font, txt, lx, plot.Bottom + 6);
                }

                // Linjer
                for (int si = 0; si < series.Count; si++)
                {
                    var s = series[si];
                    if (s.Count == 0) continue;
                    PointF[] pts = new PointF[s.Count];
                    for (int i = 0; i < s.Count; i++)
                    {
                        float x = plot.Left + (float)((s[i].Key - tMin).TotalSeconds / span * plot.Width);
                        float y = plot.Bottom - (float)(s[i].Value / niceMax * plot.Height);
                        pts[i] = new PointF(x, y);
                    }
                    using (Pen pen = new Pen(Colors[si % Colors.Length], 1.8f))
                    {
                        if (pts.Length > 1) g.DrawLines(pen, pts);
                        else g.FillEllipse(new SolidBrush(pen.Color), pts[0].X - 2, pts[0].Y - 2, 4, 4);
                    }
                }

                // Hover-info
                if (mouse.HasValue && plot.Contains(mouse.Value))
                {
                    DateTime mt = tMin.AddSeconds((mouse.Value.X - plot.Left) / (double)plot.Width * span);
                    KeyValuePair<DateTime, double>? best = null;
                    double bestD = double.MaxValue;
                    foreach (var s in series) foreach (var p in s)
                    {
                        double d = Math.Abs((p.Key - mt).TotalSeconds);
                        if (d < bestD) { bestD = d; best = p; }
                    }
                    if (best.HasValue)
                    {
                        float x = plot.Left + (float)((best.Value.Key - tMin).TotalSeconds / span * plot.Width);
                        float y = plot.Bottom - (float)(best.Value.Value / niceMax * plot.Height);
                        using (Pen guide = new Pen(Color.FromArgb(150, 150, 150)) { DashStyle = DashStyle.Dot })
                            g.DrawLine(guide, x, plot.Top, x, plot.Bottom);
                        g.FillEllipse(Brushes.Black, x - 3, y - 3, 6, 6);
                        string lbl = Label(best.Value.Key).ToString("dd-MM-yyyy HH:mm:ss", Dk) + "   " + best.Value.Value.ToString("0.0", Dk) + " " + YLabel.Replace("Watt", "W");
                        SizeF sz = g.MeasureString(lbl, Font);
                        float bx = Math.Min(x + 8, plot.Right - sz.Width - 6);
                        RectangleF box = new RectangleF(bx, plot.Top + 4, sz.Width + 6, sz.Height + 4);
                        g.FillRectangle(new SolidBrush(Color.FromArgb(235, 255, 255, 255)), box);
                        g.DrawRectangle(Pens.Silver, box.X, box.Y, box.Width, box.Height);
                        g.DrawString(lbl, Font, Brushes.Black, box.X + 3, box.Y + 2);
                    }
                }
                g.DrawRectangle(axis, plot);
            }
        }

        static double NiceCeil(double v)
        {
            double p = Math.Pow(10, Math.Floor(Math.Log10(v)));
            foreach (double m in new double[] { 1, 2, 2.5, 5, 10 })
                if (m * p >= v) return m * p;
            return 10 * p;
        }
    }

    // =====================================================================
    // Små indstillinger i %APPDATA%\SparOmeter
    // =====================================================================
    public static class Settings
    {
        static string FilePath
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SparOmeter", "settings.txt"); }
        }

        public static string Get(string key)
        {
            try
            {
                if (!File.Exists(FilePath)) return null;
                foreach (string line in File.ReadAllLines(FilePath))
                    if (line.StartsWith(key + "=")) return line.Substring(key.Length + 1);
            }
            catch { }
            return null;
        }

        public static void Set(string key, string value)
        {
            try
            {
                List<string> lines = new List<string>();
                if (File.Exists(FilePath)) lines.AddRange(File.ReadAllLines(FilePath));
                lines.RemoveAll(delegate(string l) { return l.StartsWith(key + "="); });
                lines.Add(key + "=" + value);
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                File.WriteAllLines(FilePath, lines.ToArray());
            }
            catch { }
        }
    }

    static class Program
    {
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main()
        {
            try { if (Environment.OSVersion.Version.Major >= 6) SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            MainForm f = new MainForm();
            string[] args = Environment.GetCommandLineArgs();
            if (args.Length > 1 && File.Exists(args[1])) f.OpenFileOnStart = args[1];
            Application.Run(f);
        }
    }
}
