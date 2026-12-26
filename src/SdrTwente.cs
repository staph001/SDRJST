// SDR Twente Ontvanger - bedient de WebSDR van de Universiteit Twente.
// Geschreven in C# 5 zodat de ingebouwde Windows-compiler (csc.exe van
// .NET Framework 4.x) het kan bouwen; er is geen Visual Studio of SDK nodig.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Xml.Linq;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

[assembly: System.Reflection.AssemblyTitle("SDR Template Jan Staphorst")]
[assembly: System.Reflection.AssemblyProduct("SDR Template Jan Staphorst")]
[assembly: System.Reflection.AssemblyDescription("Bediening van de WebSDR van de Universiteit Twente")]
[assembly: System.Reflection.AssemblyVersion("1.0.1.2")]
[assembly: System.Reflection.AssemblyFileVersion("1.0.1.2")]

namespace SdrTwente
{
    // Naam en versie van het softwarepakket. Bij elke verbetering wordt de versie opgehoogd.
    internal static class AppInfo
    {
        public const string Name = "SDR Template Jan Staphorst";
        public const string Version = "1.0.1.22";
        public const string Website = "https://www.sdrtemplate.nl";
        public static string Title { get { return Name + " " + Version; } }
    }

    // ======================================================================
    // Taal: Nederlands of Engels. Elke zichtbare tekst staat in de code als
    // Lang.T("Nederlandse tekst", "English text").
    // De keuze staat in taal.txt ("nl" of "en"); zonder dat bestand volgt het
    // programma de taal van Windows (Nederlands of Fries -> nl, anders en).
    // De taal ligt vast zolang het programma draait; wisselen = herstarten.
    // ======================================================================
    internal static class Lang
    {
        private static readonly bool _en = Detect();
        public static bool IsEnglish { get { return _en; } }
        public static string Code { get { return _en ? "en" : "nl"; } }
        private static string SettingFile
        {
            get
            {
                return Path.Combine(Path.Combine(Environment.GetFolderPath(
                    Environment.SpecialFolder.LocalApplicationData), "SdrTwente"), "taal.txt");
            }
        }

        private static bool Detect()
        {
            try
            {
                if (File.Exists(SettingFile))
                {
                    string v = File.ReadAllText(SettingFile).Trim().ToLowerInvariant();
                    if (v == "nl") return false;
                    if (v == "en") return true;
                }
            }
            catch (Exception) { }
            string ui = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            return ui != "nl" && ui != "fy";
        }

        public static string T(string nl, string en) { return _en ? en : nl; }

        public static bool Save(string code)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(SettingFile));
                File.WriteAllText(SettingFile, code);
                return true;
            }
            catch (Exception) { return false; }
        }

        // Releasetekst: het deel onder "### English" is Engels, de rest Nederlands.
        public static string Notes(string body)
        {
            int i = body.IndexOf("### English", StringComparison.OrdinalIgnoreCase);
            if (i < 0) return body;
            if (!_en) return body.Substring(0, i).Trim();
            string en = body.Substring(i + 11).Trim();
            int j = en.IndexOf("**Installeren", StringComparison.Ordinal);
            return (j >= 0 ? en.Substring(0, j) : en).Trim();
        }
    }

    // ======================================================================
    // Controle op updates via GitHub Releases (github.com/staph001/SDRJST)
    // ======================================================================
    internal static class Updater
    {
        public const string Repo = "staph001/SDRJST";
        public static string ReleasesPage { get { return "https://github.com/" + Repo + "/releases"; } }
        private static string SettingFile { get { return Path.Combine(Util.DataDir, "update.txt"); } }

        public static bool AutoCheck
        {
            get
            {
                try { if (File.Exists(SettingFile)) return File.ReadAllText(SettingFile).Trim() != "auto=0"; }
                catch (Exception) { }
                return true;
            }
            set
            {
                try { Directory.CreateDirectory(Util.DataDir); File.WriteAllText(SettingFile, value ? "auto=1" : "auto=0"); }
                catch (Exception) { }
            }
        }

        private class ReleaseInfo
        {
            public string Version = "";
            public string Notes = "";
            public string AssetUrl = "";
            public string AssetName = "";
            public string Error = "";
            public bool NoReleases;
        }

        private static Version ParseVersion(string s)
        {
            s = (s ?? "").Trim().TrimStart('v', 'V');
            Version v;
            return Version.TryParse(s, out v) ? v : new Version(0, 0);
        }

        private static ReleaseInfo Fetch()
        {
            var r = new ReleaseInfo();
            try
            {
                try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; } catch (Exception) { }
                string json;
                using (var wc = new WebClient())
                {
                    wc.Encoding = Encoding.UTF8;
                    wc.Headers.Add("User-Agent", "SdrTwente/" + AppInfo.Version);
                    wc.Headers.Add("Accept", "application/vnd.github+json");
                    json = wc.DownloadString("https://api.github.com/repos/" + Repo + "/releases/latest");
                }
                var d = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json);
                r.Version = Convert.ToString(d["tag_name"]).Trim().TrimStart('v', 'V');
                object body;
                if (d.TryGetValue("body", out body) && body != null) r.Notes = Convert.ToString(body);
                object assets;
                if (d.TryGetValue("assets", out assets) && assets is System.Collections.ArrayList)
                {
                    foreach (var o in (System.Collections.ArrayList)assets)
                    {
                        var a = o as Dictionary<string, object>;
                        if (a == null) continue;
                        string name = Convert.ToString(a["name"]);
                        if (name.EndsWith(".bat", StringComparison.OrdinalIgnoreCase))
                        {
                            r.AssetName = name;
                            r.AssetUrl = Convert.ToString(a["browser_download_url"]);
                            break;
                        }
                    }
                }
            }
            catch (WebException ex)
            {
                var hr = ex.Response as HttpWebResponse;
                if (hr != null && hr.StatusCode == HttpStatusCode.NotFound) r.NoReleases = true;
                else r.Error = ex.Message;
            }
            catch (Exception ex) { r.Error = ex.Message; }
            return r;
        }

        // silent = automatische controle bij het opstarten: alleen melden als er iets nieuws is
        public static async Task CheckAsync(Form owner, bool silent)
        {
            ReleaseInfo r = await Task.Run(() => Fetch());
            if (owner.IsDisposed) return;
            if (r.Error.Length > 0)
            {
                if (!silent)
                    MessageBox.Show(owner, Lang.T("Controleren op updates is niet gelukt.\n\n", "Checking for updates failed.\n\n") + r.Error,
                        AppInfo.Title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (r.NoReleases)
            {
                if (!silent)
                    MessageBox.Show(owner, Lang.T("Er staat op GitHub (", "There is no version under Releases on GitHub yet (") + Repo + Lang.T(") nog geen versie onder Releases.\n\nJe gebruikt versie ", ").\n\nYou are using version ") + AppInfo.Version + ".",
                        AppInfo.Title, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (ParseVersion(r.Version) <= ParseVersion(AppInfo.Version))
            {
                if (!silent)
                    MessageBox.Show(owner, Lang.T("Je gebruikt de nieuwste versie (", "You are using the latest version (") + AppInfo.Version + Lang.T(").\nNieuwste versie op GitHub: ", ").\nLatest version on GitHub: ") + r.Version + ".",
                        AppInfo.Title, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string notes = Lang.Notes(r.Notes.Trim());
            if (notes.Length > 600) notes = notes.Substring(0, 600) + "...";
            string msg = Lang.T("Er is een nieuwe versie beschikbaar: ", "A new version is available: ") + r.Version + Lang.T("\nJe gebruikt nu versie ", "\nYou are now using version ") + AppInfo.Version + ".\n\n" +
                (notes.Length > 0 ? Lang.T("Wat is er nieuw:\n", "What's new:\n") + notes + "\n\n" : "") +
                (r.AssetUrl.Length > 0
                    ? Lang.T("Nu bijwerken? Het programma wordt afgesloten, de nieuwe versie wordt ge\u00EFnstalleerd en daarna weer gestart.\nJe logboek, geheugenplaatsen en instellingen blijven bewaard.", "Update now? The program will close, the new version will be installed and then start again.\nYour logbook, memories and settings are kept.")
                    : Lang.T("Wil je de downloadpagina openen?", "Do you want to open the download page?"));
            if (MessageBox.Show(owner, msg, AppInfo.Title, MessageBoxButtons.YesNo, MessageBoxIcon.Information) != DialogResult.Yes) return;

            if (r.AssetUrl.Length == 0) { OpenReleasesPage(); return; }

            string file = null;
            string err = null;
            Cursor old = owner.Cursor;
            owner.Cursor = Cursors.WaitCursor;
            try
            {
                string dir = Path.Combine(Path.GetTempPath(), "SdrTwente-update");
                Directory.CreateDirectory(dir);
                file = Path.Combine(dir, r.AssetName);
                string url = r.AssetUrl;
                string target = file;
                await Task.Run(() =>
                {
                    using (var wc = new WebClient())
                    {
                        wc.Headers.Add("User-Agent", "SdrTwente/" + AppInfo.Version);
                        wc.DownloadFile(url, target);
                    }
                });
            }
            catch (Exception ex) { err = ex.Message; }
            owner.Cursor = old;
            if (err != null)
            {
                if (MessageBox.Show(owner, Lang.T("Downloaden van de update is mislukt:\n", "Downloading the update failed:\n") + err + Lang.T("\n\nDe downloadpagina openen?", "\n\nOpen the download page?"),
                        AppInfo.Title, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
                    OpenReleasesPage();
                return;
            }
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(file)
                {
                    UseShellExecute = true,
                    WorkingDirectory = Path.GetDirectoryName(file),
                });
                Application.Exit();
            }
            catch (Exception ex)
            {
                MessageBox.Show(owner, Lang.T("De installatie kon niet worden gestart:\n", "The installation could not be started:\n") + ex.Message + Lang.T("\n\nHet bestand staat in:\n", "\n\nThe file is located at:\n") + file,
                    AppInfo.Title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        public static void OpenReleasesPage()
        {
            try { System.Diagnostics.Process.Start(ReleasesPage); } catch (Exception) { }
        }
    }

    // ======================================================================
    // Melding bij het opstarten
    // ======================================================================
    public class StartupNotice : Form
    {
        private readonly Timer _timer;
        private int _left = 20;
        private readonly Button _ok;

        public StartupNotice(Icon icon)
        {
            Text = AppInfo.Title;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false; MaximizeBox = false; ShowInTaskbar = false;
            ClientSize = new Size(540, 322);
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Color.FromArgb(32, 36, 44);
            ForeColor = Color.Gainsboro;
            if (icon != null) Icon = icon;

            var pic = new PictureBox { Left = 20, Top = 22, Width = 64, Height = 64, SizeMode = PictureBoxSizeMode.Zoom };
            try { if (icon != null) pic.Image = new Icon(icon, 64, 64).ToBitmap(); } catch (Exception) { }
            Controls.Add(pic);

            Controls.Add(new Label
            {
                Text = Lang.T("Welkom bij SDR Template", "Welcome to SDR Template"),
                Left = 100, Top = 20, Width = 420, Height = 28,
                Font = new Font("Segoe UI", 13f, FontStyle.Bold),
                ForeColor = Color.FromArgb(150, 190, 255),
            });
            Controls.Add(new Label
            {
                Text = Lang.T("Het programma start standaard met SDR Twente, de WebSDR-ontvanger van de Universiteit Twente in Enschede.\n\nJe kunt ook andere SDR-ontvangers toevoegen: vul het adres in op het tabblad Opties, onder de geheugenknoppen.",
                              "By default the program starts with SDR Twente, the WebSDR receiver of the University of Twente in Enschede, the Netherlands.\n\nYou can also add other SDR receivers: enter the address in the Options tab, below the memory buttons."),
                Left = 100, Top = 54, Width = 420, Height = 104,
            });
            Controls.Add(new Label
            {
                Text = Lang.T("Ben je tevreden over het programma?", "Are you happy with the program?"),
                Left = 100, Top = 164, Width = 420, Height = 22,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                ForeColor = Color.FromArgb(255, 190, 110),
            });
            Controls.Add(new Label
            {
                Text = Lang.T("Wil je dan een donatie doen? Dat kan via de website:", "Would you like to make a donation? You can do so on the website:"),
                Left = 100, Top = 188, Width = 420, Height = 22,
            });
            var link = new LinkLabel
            {
                Text = "www.sdrtemplate.nl",
                Left = 100, Top = 212, Width = 420, Height = 24,
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                LinkColor = Color.FromArgb(120, 180, 255), ActiveLinkColor = Color.White,
                VisitedLinkColor = Color.FromArgb(120, 180, 255),
            };
            link.LinkClicked += (s, e) =>
            {
                // niet meer vanzelf sluiten terwijl de gebruiker op de website kijkt
                _timer.Stop();
                _ok.Text = "OK";
                try { System.Diagnostics.Process.Start(AppInfo.Website); } catch (Exception) { }
            };
            Controls.Add(link);
            Controls.Add(new Label
            {
                Text = AppInfo.Title,
                Left = 100, Top = 282, Width = 310, Height = 20,
                ForeColor = Color.Gray, Font = new Font("Segoe UI", 8.5f),
            });

            _ok = new Button
            {
                Text = "OK (" + _left + ")", Left = 430, Top = 274, Width = 90, Height = 30,
                DialogResult = DialogResult.OK,
                FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(30, 110, 200), ForeColor = Color.White,
            };
            _ok.FlatAppearance.BorderSize = 0;
            Controls.Add(_ok);
            AcceptButton = _ok;
            CancelButton = _ok;
            ActiveControl = _ok;

            _timer = new Timer { Interval = 1000 };
            _timer.Tick += (s, e) =>
            {
                _left--;
                if (_left <= 0) { _timer.Stop(); Close(); }
                else _ok.Text = "OK (" + _left + ")";
            };
            Shown += (s, e) => _timer.Start();
            FormClosed += (s, e) => _timer.Stop();
        }
    }

    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }

    // ======================================================================
    // Gegevens
    // ======================================================================
    internal class Preset
    {
        public string Naam;
        public double Khz;
        public string Mode;
        public Preset(string naam, double khz, string mode) { Naam = naam; Khz = khz; Mode = mode; }
    }

    internal class MemorySlot
    {
        public bool Used;
        public decimal Khz;
        public string Mode = "am";
        public string Name = "";
    }

    public class LogEntry
    {
        public DateTime Utc;
        public decimal Khz;
        public string Mode = "am";
        public string Station = "";
        public string Land = "";
        public string Signaal = "";
        public string Opmerking = "";
    }

    internal static class Util
    {
        public static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        public static readonly string[] Modes = { "am", "amsync", "lsb", "usb", "cw", "fm" };

        public static readonly string DataDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SdrTwente");

        public static string ModeLabel(string m)
        {
            return m == "amsync" ? "AM-sync" : (m ?? "").ToUpperInvariant();
        }

        public static string ModeFromLabel(string label)
        {
            string m = (label ?? "").Trim().ToLowerInvariant().Replace("-", "");
            return Array.IndexOf(Modes, m) >= 0 ? m : "am";
        }

        public static string Khz(decimal v)
        {
            return v.ToString("0.00", Inv);
        }

        public static string CsvQuote(string s)
        {
            if (s == null) s = "";
            if (s.IndexOfAny(new[] { ';', '"', '\n', '\r' }) >= 0)
                return "\"" + s.Replace("\"", "\"\"") + "\"";
            return s;
        }

        public static List<List<string>> ParseCsv(string text)
        {
            var rows = new List<List<string>>();
            var row = new List<string>();
            var sb = new StringBuilder();
            bool inQ = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (inQ)
                {
                    if (c == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"') { sb.Append('"'); i++; }
                        else inQ = false;
                    }
                    else sb.Append(c);
                }
                else if (c == '"') inQ = true;
                else if (c == ';') { row.Add(sb.ToString()); sb.Clear(); }
                else if (c == '\r') { }
                else if (c == '\n')
                {
                    row.Add(sb.ToString()); sb.Clear();
                    rows.Add(row); row = new List<string>();
                }
                else sb.Append(c);
            }
            if (sb.Length > 0 || row.Count > 0) { row.Add(sb.ToString()); rows.Add(row); }
            return rows;
        }

        public static string AskText(IWin32Window owner, string title, string prompt, string value)
        {
            using (var f = new Form())
            {
                f.Text = title;
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.StartPosition = FormStartPosition.CenterParent;
                f.MinimizeBox = false; f.MaximizeBox = false;
                f.ClientSize = new Size(360, 120);
                f.Font = new Font("Segoe UI", 9.5f);
                var lbl = new Label { Text = prompt, Left = 12, Top = 12, Width = 336 };
                var tb = new TextBox { Text = value ?? "", Left = 12, Top = 38, Width = 336 };
                var ok = new Button { Text = "OK", Left = 186, Top = 78, Width = 78, DialogResult = DialogResult.OK };
                var cancel = new Button { Text = Lang.T("Annuleren", "Cancel"), Left = 270, Top = 78, Width = 78, DialogResult = DialogResult.Cancel };
                f.Controls.AddRange(new Control[] { lbl, tb, ok, cancel });
                f.AcceptButton = ok; f.CancelButton = cancel;
                return f.ShowDialog(owner) == DialogResult.OK ? tb.Text.Trim() : null;
            }
        }
    }

    // ======================================================================
    // Logboek (opslag in CSV, te openen in Excel)
    // ======================================================================
    public static class Logbook
    {
        public static readonly List<LogEntry> Entries = new List<LogEntry>();
        public static event EventHandler Changed;

        public static string FilePath
        {
            get { return Path.Combine(Util.DataDir, "logboek.csv"); }
        }

        private static readonly string Header = Lang.T("Datum/tijd (UTC);Frequentie (kHz);Mode;Station;Land/taal;Signaal;Opmerkingen", "Date/time (UTC);Frequency (kHz);Mode;Station;Country/language;Signal;Remarks");

        private static readonly string[] DateFormats =
        {
            "yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd HH:mm", "yyyy-MM-dd H:mm:ss", "yyyy-MM-dd H:mm",
            "d-M-yyyy H:mm:ss", "d-M-yyyy H:mm", "dd-MM-yyyy HH:mm:ss", "dd-MM-yyyy HH:mm",
            "d/M/yyyy H:mm:ss", "d/M/yyyy H:mm", "M/d/yyyy H:mm:ss", "M/d/yyyy H:mm",
        };

        public static List<LogEntry> ParseCsvText(string text)
        {
            var list = new List<LogEntry>();
            var rows = Util.ParseCsv(text);
            foreach (var r in rows)
            {
                if (r.Count < 3 || r[0].Trim().StartsWith("Datum")) continue;
                DateTime dt;
                if (!DateTime.TryParseExact(r[0].Trim(), DateFormats, Util.Inv, DateTimeStyles.None, out dt)) continue;
                var e = new LogEntry();
                e.Utc = dt;
                decimal k;
                decimal.TryParse(r[1].Trim().Replace(',', '.'), NumberStyles.Float, Util.Inv, out k);
                e.Khz = k;
                e.Mode = Util.ModeFromLabel(r[2]);
                e.Station = r.Count > 3 ? r[3] : "";
                e.Land = r.Count > 4 ? r[4] : "";
                e.Signaal = r.Count > 5 ? r[5] : "";
                e.Opmerking = r.Count > 6 ? r[6] : "";
                list.Add(e);
            }
            return list;
        }

        public static void Load()
        {
            Entries.Clear();
            try
            {
                if (!File.Exists(FilePath)) return;
                Entries.AddRange(ParseCsvText(File.ReadAllText(FilePath, Encoding.UTF8)));
            }
            catch (Exception) { }
        }

        private static string Key(LogEntry e)
        {
            return e.Utc.ToString("yyyyMMddHHmm", Util.Inv) + "|" + e.Khz.ToString("0.00", Util.Inv) + "|" +
                   (e.Station ?? "").Trim().ToLowerInvariant();
        }

        // Leest een (eerder geexporteerd) CSV-logboek in; dubbele regels worden overgeslagen.
        public static int Import(string path, out int skipped, out int total)
        {
            var incoming = ParseCsvText(File.ReadAllText(path, Encoding.UTF8));
            var known = new HashSet<string>(Entries.Select(x => Key(x)));
            int added = 0;
            skipped = 0;
            total = incoming.Count;
            foreach (var e in incoming)
            {
                if (known.Add(Key(e))) { Entries.Add(e); added++; }
                else skipped++;
            }
            if (added > 0) Save();
            return added;
        }

        public static void Save()
        {
            WriteCsv(FilePath, Entries);
            if (Changed != null) Changed(null, EventArgs.Empty);
        }

        public static void WriteCsv(string path, IEnumerable<LogEntry> list)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var sb = new StringBuilder();
            sb.Append(Header).Append("\r\n");
            foreach (var e in list.OrderBy(x => x.Utc))
            {
                sb.Append(e.Utc.ToString("yyyy-MM-dd HH:mm:ss", Util.Inv)).Append(';')
                  .Append(e.Khz.ToString("0.00", Util.Inv)).Append(';')
                  .Append(Util.ModeLabel(e.Mode)).Append(';')
                  .Append(Util.CsvQuote(e.Station)).Append(';')
                  .Append(Util.CsvQuote(e.Land)).Append(';')
                  .Append(Util.CsvQuote(e.Signaal)).Append(';')
                  .Append(Util.CsvQuote(e.Opmerking)).Append("\r\n");
            }
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
        }
    }

    // ======================================================================
    // Draaiknop
    // ======================================================================
    public delegate void KnobStepHandler(object sender, int steps);

    public class TuningKnob : Control
    {
        public event KnobStepHandler Stepped;
        public int DetentsPerTurn = 40;

        private double _angle;
        private double _accum;
        private bool _dragging;
        private double _lastMouseAngle;
        private double _wheelAccum;

        public TuningKnob()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable | ControlStyles.SupportsTransparentBackColor, true);
            TabStop = true;
            Cursor = Cursors.Hand;
            Size = new Size(150, 150);
        }

        private double StepDeg { get { return 360.0 / DetentsPerTurn; } }

        private double AngleOf(Point p)
        {
            double cx = Width / 2.0, cy = Height / 2.0;
            return Math.Atan2(p.Y - cy, p.X - cx) * 180.0 / Math.PI;
        }

        private void Rotate(double deg)
        {
            _angle = (_angle + deg) % 360.0;
            _accum += deg;
            int n = (int)(_accum / StepDeg);
            if (n != 0)
            {
                _accum -= n * StepDeg;
                if (Stepped != null) Stepped(this, n);
            }
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            Focus();
            _dragging = true;
            Capture = true;
            _lastMouseAngle = AngleOf(e.Location);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!_dragging) return;
            double a = AngleOf(e.Location);
            double d = a - _lastMouseAngle;
            if (d > 180) d -= 360;
            if (d < -180) d += 360;
            _lastMouseAngle = a;
            Rotate(d);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _dragging = false;
            Capture = false;
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            var f = FindForm();
            if (f != null && Form.ActiveForm == f) Focus();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            _wheelAccum += e.Delta / 120.0;
            int n = (int)_wheelAccum;
            if (n != 0)
            {
                _wheelAccum -= n;
                Rotate(n * StepDeg);
            }
        }

        protected override bool IsInputKey(Keys keyData)
        {
            switch (keyData & Keys.KeyCode)
            {
                case Keys.Up: case Keys.Down: case Keys.Left: case Keys.Right:
                case Keys.PageUp: case Keys.PageDown:
                    return true;
            }
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Right) Rotate(StepDeg);
            else if (e.KeyCode == Keys.Down || e.KeyCode == Keys.Left) Rotate(-StepDeg);
            else if (e.KeyCode == Keys.PageUp) Rotate(10 * StepDeg);
            else if (e.KeyCode == Keys.PageDown) Rotate(-10 * StepDeg);
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float size = Math.Min(Width, Height) - 4;
            float cx = Width / 2f, cy = Height / 2f;
            float rOuter = size / 2f;
            float rKnob = rOuter * 0.78f;

            // schaalstreepjes
            using (var tick = new Pen(Color.FromArgb(110, 120, 140), 1.5f))
            using (var tickBig = new Pen(Color.FromArgb(150, 190, 255), 2f))
            {
                for (int i = 0; i < DetentsPerTurn; i++)
                {
                    double a = (i * StepDeg - 90) * Math.PI / 180.0;
                    bool big = i % 5 == 0;
                    float r1 = rOuter - (big ? 9 : 5), r2 = rOuter - 1;
                    g.DrawLine(big ? tickBig : tick,
                        cx + (float)(Math.Cos(a) * r1), cy + (float)(Math.Sin(a) * r1),
                        cx + (float)(Math.Cos(a) * r2), cy + (float)(Math.Sin(a) * r2));
                }
            }

            // schaduw
            using (var sh = new SolidBrush(Color.FromArgb(90, 0, 0, 0)))
                g.FillEllipse(sh, cx - rKnob + 3, cy - rKnob + 5, rKnob * 2, rKnob * 2);

            // knop
            var rect = new RectangleF(cx - rKnob, cy - rKnob, rKnob * 2, rKnob * 2);
            using (var br = new LinearGradientBrush(rect, Color.FromArgb(120, 128, 142), Color.FromArgb(38, 42, 50), 60f))
                g.FillEllipse(br, rect);
            using (var rim = new Pen(Focused ? Color.FromArgb(30, 140, 255) : Color.FromArgb(20, 22, 28), Focused ? 3f : 2f))
                g.DrawEllipse(rim, rect);

            // grip-putjes die meedraaien
            using (var dimple = new SolidBrush(Color.FromArgb(70, 0, 0, 0)))
            {
                for (int i = 0; i < 16; i++)
                {
                    double a = (_angle + i * 22.5 - 90) * Math.PI / 180.0;
                    float rr = rKnob * 0.86f;
                    float px = cx + (float)(Math.Cos(a) * rr), py = cy + (float)(Math.Sin(a) * rr);
                    g.FillEllipse(dimple, px - 3, py - 3, 6, 6);
                }
            }

            // binnenkap
            float rCap = rKnob * 0.62f;
            var cap = new RectangleF(cx - rCap, cy - rCap, rCap * 2, rCap * 2);
            using (var br = new LinearGradientBrush(cap, Color.FromArgb(60, 66, 78), Color.FromArgb(105, 112, 126), 60f))
                g.FillEllipse(br, cap);

            // wijzer
            double ia = (_angle - 90) * Math.PI / 180.0;
            float ir = rKnob * 0.48f;
            float ix = cx + (float)(Math.Cos(ia) * ir), iy = cy + (float)(Math.Sin(ia) * ir);
            using (var ind = new SolidBrush(Color.FromArgb(80, 255, 120)))
                g.FillEllipse(ind, ix - 6, iy - 6, 12, 12);
        }
    }

    // ----------------------------------------------------------------------
    // Ouderwetse analoge S-meter (verlichte wijzerplaat met naald)
    // Schaal volgens IARU Regio 1 (HF): S9 = -73 dBm, 6 dB per S-punt, daarboven +10 t/m +60 dB.
    // ----------------------------------------------------------------------
    public class SMeter : Control
    {
        private const double S9Pos = 0.62;          // deel van de schaal tot en met S9
        private const double ArcHalf = 42.0;        // halve boog in graden

        private bool _active;
        private bool _hasValue;
        private double _dbm = -140;
        private double _target;                     // 0..1
        private double _pos;                        // 0..1, naald
        private double _peak;                       // 0..1
        private DateTime _peakTime = DateTime.MinValue;
        private readonly Timer _anim;

        public SMeter()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Size = new Size(290, 96);
            _anim = new Timer { Interval = 30 };
            _anim.Tick += (s, e) => Step();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _anim.Dispose();
            base.Dispose(disposing);
        }

        // Ontvanger aan/uit: bij uit gaat het lampje uit en zakt de naald naar nul
        public bool Active
        {
            get { return _active; }
            set
            {
                if (_active == value) return;
                _active = value;
                if (!value) { _hasValue = false; _target = 0; }
                _anim.Start();
                Invalidate();
            }
        }

        public void SetDbm(double dbm)
        {
            _dbm = dbm;
            _hasValue = true;
            _target = DbmToPos(dbm);
            if (_target >= _peak) { _peak = _target; _peakTime = DateTime.Now; }
            _anim.Start();
        }

        public void SetNoValue()
        {
            if (!_hasValue && _target == 0) return;
            _hasValue = false;
            _target = 0;
            _anim.Start();
            Invalidate();
        }

        public static double DbmToPos(double dbm)
        {
            if (dbm <= -73)
                return Math.Max(0, (dbm + 127.0) / 54.0) * S9Pos;
            return S9Pos + Math.Min(60.0, dbm + 73.0) / 60.0 * (1 - S9Pos);
        }

        public static string SText(double dbm)
        {
            if (dbm <= -73)
            {
                int s = (int)Math.Round((dbm + 127.0) / 6.0);
                return "S" + Math.Max(0, Math.Min(9, s));
            }
            return "S9+" + (int)Math.Round(dbm + 73.0);
        }

        private void Step()
        {
            double d = _target - _pos;
            // snel omhoog, langzaam terug, zoals een echte meter
            _pos += d * (d > 0 ? 0.45 : 0.10);
            if ((DateTime.Now - _peakTime).TotalSeconds > 2.0 && _peak > _pos)
                _peak = Math.Max(_pos, _peak - 0.01);
            if (Math.Abs(d) < 0.002 && (_peak <= _pos + 0.002 || !_hasValue))
            {
                _pos = _target;
                if (!_hasValue) _peak = _pos;
                _anim.Stop();
            }
            Invalidate();
        }

        private PointF OnArc(float cx, float cy, float r, double pos)
        {
            double a = (-ArcHalf + pos * 2 * ArcHalf) * Math.PI / 180.0;
            return new PointF(cx + (float)(Math.Sin(a) * r), cy - (float)(Math.Cos(a) * r));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.Clear(Parent != null ? Parent.BackColor : Color.FromArgb(30, 33, 40));

            var outer = new Rectangle(0, 0, Width - 1, Height - 1);
            var face = Rectangle.Inflate(outer, -5, -5);

            // behuizing
            using (var path = Rounded(outer, 8))
            using (var br = new LinearGradientBrush(outer, Color.FromArgb(70, 72, 78), Color.FromArgb(20, 21, 24), 90f))
                g.FillPath(br, path);

            // wijzerplaat: warm verlicht als de ontvanger aan staat
            Color c1 = _active ? Color.FromArgb(255, 236, 178) : Color.FromArgb(150, 140, 112);
            Color c2 = _active ? Color.FromArgb(232, 190, 104) : Color.FromArgb(110, 100, 78);
            using (var path = Rounded(face, 5))
            {
                using (var br = new PathGradientBrush(path))
                {
                    br.CenterPoint = new PointF(face.X + face.Width / 2f, face.Y + face.Height * 0.35f);
                    br.CenterColor = c1;
                    br.SurroundColors = new[] { c2 };
                    g.FillPath(br, path);
                }
                g.SetClip(path);
            }

            float cx = face.X + face.Width / 2f;
            float cy = face.Bottom + face.Height * 0.95f;   // draaipunt onder de wijzerplaat
            float r = cy - face.Y - 20;                     // straal van de schaalboog

            Color ink = Color.FromArgb(30, 26, 20);
            Color red = Color.FromArgb(200, 30, 25);
            float arcDeg = (float)(2 * ArcHalf);
            var arcRect = new RectangleF(cx - r, cy - r, 2 * r, 2 * r);
            float start = -90f - (float)ArcHalf;
            using (var pBlack = new Pen(ink, 1.6f))
                g.DrawArc(pBlack, arcRect, start, (float)(arcDeg * S9Pos));
            using (var pRed = new Pen(red, 4f))
                g.DrawArc(pRed, new RectangleF(cx - r + 2, cy - r + 2, 2 * r - 4, 2 * r - 4),
                          start + (float)(arcDeg * S9Pos), (float)(arcDeg * (1 - S9Pos)));

            using (var fNum = new Font("Arial", 8.5f, FontStyle.Bold))
            using (var fSmall = new Font("Arial", 7.5f, FontStyle.Bold))
            using (var bInk = new SolidBrush(ink))
            using (var bRed = new SolidBrush(red))
            using (var pTick = new Pen(ink, 1.4f))
            using (var pTickR = new Pen(red, 1.6f))
            {
                var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                for (int s = 0; s <= 9; s++)
                {
                    double p = s / 9.0 * S9Pos;
                    bool major = (s % 2 == 1) || s == 9;
                    g.DrawLine(pTick, OnArc(cx, cy, r, p), OnArc(cx, cy, r - (major ? 9 : 5), p));
                    if (major && s > 0)
                    {
                        var t = OnArc(cx, cy, r + 9, p);
                        g.DrawString(s.ToString(), fNum, bInk, t, sf);
                    }
                }
                for (int db = 10; db <= 60; db += 10)
                {
                    double p = S9Pos + db / 60.0 * (1 - S9Pos);
                    bool major = db % 20 == 0;
                    g.DrawLine(pTickR, OnArc(cx, cy, r, p), OnArc(cx, cy, r - (major ? 9 : 5), p));
                    if (major) g.DrawString("+" + db, fSmall, bRed, OnArc(cx, cy, r + 9, p), sf);
                }
                g.DrawString("S", fNum, bInk, new PointF(face.X + 10, face.Y + 10), sf);
                g.DrawString("dB", fSmall, bRed, new PointF(face.Right - 12, face.Y + 10), sf);

                // uitlezing onderin
                string read = !_active ? Lang.T("ontvanger uit", "receiver off")
                            : !_hasValue ? Lang.T("geen meting", "no reading")
                            : SText(_dbm) + "   " + Math.Round(_dbm).ToString(CultureInfo.InvariantCulture) + " dBm";
                using (var fRead = new Font("Arial", 7.5f))
                using (var bRead = new SolidBrush(Color.FromArgb(_active ? 120 : 90, 60, 50, 35)))
                    g.DrawString(read, fRead, bRead, new PointF(cx, face.Bottom - 10), sf);
                g.DrawString("SIGNAL", fSmall, bInk, new PointF(cx, face.Y + face.Height * 0.52f), sf);
            }

            // piekwaarde: klein rood streepje
            if (_active && _hasValue && _peak > _pos + 0.01)
                using (var pp = new Pen(Color.FromArgb(170, red), 2f))
                    g.DrawLine(pp, OnArc(cx, cy, r - 1, _peak), OnArc(cx, cy, r - 12, _peak));

            // naald met schaduw
            PointF tip = OnArc(cx, cy, r + 2, _pos);
            PointF baseP = OnArc(cx, cy, r * 0.55f, _pos);
            using (var ps = new Pen(Color.FromArgb(60, 0, 0, 0), 2.5f))
                g.DrawLine(ps, baseP.X + 2, baseP.Y + 2, tip.X + 2, tip.Y + 2);
            using (var pn = new Pen(Color.FromArgb(25, 20, 18), 1.8f))
                g.DrawLine(pn, baseP, tip);

            // glanzend glas
            g.ResetClip();
            var glass = new Rectangle(face.X, face.Y, face.Width, face.Height / 2);
            using (var path = Rounded(glass, 5))
            using (var br = new LinearGradientBrush(glass, Color.FromArgb(70, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f))
                g.FillPath(br, path);
            // donkere afdekstrip onderaan waaronder het draaipunt zit
            var cover = new Rectangle(face.X, face.Bottom - 4, face.Width, 4);
            using (var br = new SolidBrush(Color.FromArgb(40, 30, 25, 20)))
                g.FillRectangle(br, cover);
        }

        private static GraphicsPath Rounded(Rectangle r, int rad)
        {
            var p = new GraphicsPath();
            int d = rad * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    // ======================================================================
    // Venster: station loggen / bewerken
    // ======================================================================
    public class LogEntryDialog : Form
    {
        private readonly LogEntry _entry;
        private TextBox _tbTime, _tbStation, _tbLand, _tbNote;
        private NumericUpDown _numKhz;
        private ComboBox _cmbMode, _cmbSignal;

        public LogEntryDialog(LogEntry entry, bool isNew)
        {
            _entry = entry;
            Text = isNew ? Lang.T("Station loggen", "Log station") : Lang.T("Logboekregel bewerken", "Edit log entry");
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false; MaximizeBox = false;
            ClientSize = new Size(460, 430);
            Font = new Font("Segoe UI", 9.5f);

            var t = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 8,
                Padding = new Padding(12),
            };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            Controls.Add(t);

            _tbTime = new TextBox { Text = entry.Utc.ToString("yyyy-MM-dd HH:mm:ss", Util.Inv), Dock = DockStyle.Fill };
            _numKhz = new NumericUpDown { Minimum = 0, Maximum = 30000, DecimalPlaces = 2, Value = entry.Khz, Dock = DockStyle.Fill };
            _cmbMode = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
            foreach (var m in Util.Modes) _cmbMode.Items.Add(Util.ModeLabel(m));
            _cmbMode.SelectedItem = Util.ModeLabel(entry.Mode);
            _tbStation = new TextBox { Text = entry.Station, Dock = DockStyle.Fill };
            _tbLand = new TextBox { Text = entry.Land, Dock = DockStyle.Fill };
            _cmbSignal = new ComboBox { Text = entry.Signaal, Dock = DockStyle.Fill };
            _cmbSignal.Items.AddRange(new object[] { "55555", "45444", "44444", "35433", "34333", "23322", "59", "57", "55", "53" });
            _cmbSignal.Text = entry.Signaal;
            _tbNote = new TextBox
            {
                Text = (entry.Opmerking ?? "").Replace("\n", "\r\n").Replace("\r\r", "\r"),
                Multiline = true, ScrollBars = ScrollBars.Vertical, AcceptsReturn = true, Dock = DockStyle.Fill,
            };

            AddRow(t, 0, Lang.T("Datum/tijd (UTC)", "Date/time (UTC)"), _tbTime, 32);
            AddRow(t, 1, Lang.T("Frequentie (kHz)", "Frequency (kHz)"), _numKhz, 32);
            AddRow(t, 2, "Mode", _cmbMode, 32);
            AddRow(t, 3, "Station", _tbStation, 32);
            AddRow(t, 4, Lang.T("Land / taal", "Country / language"), _tbLand, 32);
            AddRow(t, 5, Lang.T("Signaal (SINPO/RST)", "Signal (SINPO/RST)"), _cmbSignal, 32);
            AddRow(t, 6, Lang.T("Opmerkingen", "Remarks"), _tbNote, 0);

            var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill, Height = 40 };
            var ok = new Button { Text = Lang.T("Opslaan", "Save"), Width = 100, Height = 30, DialogResult = DialogResult.OK };
            var cancel = new Button { Text = Lang.T("Annuleren", "Cancel"), Width = 100, Height = 30, DialogResult = DialogResult.Cancel };
            buttons.Controls.Add(cancel);
            buttons.Controls.Add(ok);
            t.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
            t.Controls.Add(buttons, 0, 7);
            t.SetColumnSpan(buttons, 2);

            CancelButton = cancel;
            ok.Click += (s, e) => { if (!Commit()) DialogResult = DialogResult.None; };
            Shown += (s, e) => _tbStation.Focus();
        }

        private static void AddRow(TableLayoutPanel t, int row, string label, Control c, int height)
        {
            t.RowStyles.Add(height > 0 ? new RowStyle(SizeType.Absolute, height) : new RowStyle(SizeType.Percent, 100));
            t.Controls.Add(new Label { Text = label, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, row);
            t.Controls.Add(c, 1, row);
        }

        private bool Commit()
        {
            DateTime dt;
            if (!DateTime.TryParseExact(_tbTime.Text.Trim(), new[] { "yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd HH:mm" },
                    Util.Inv, DateTimeStyles.None, out dt))
            {
                MessageBox.Show(this, Lang.T("Gebruik voor datum/tijd het formaat jjjj-mm-dd uu:mm:ss", "Use the format yyyy-mm-dd hh:mm:ss for date/time"), Lang.T("Ongeldige tijd", "Invalid time"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            _entry.Utc = dt;
            _entry.Khz = _numKhz.Value;
            _entry.Mode = Util.ModeFromLabel(Convert.ToString(_cmbMode.SelectedItem));
            _entry.Station = _tbStation.Text.Trim();
            _entry.Land = _tbLand.Text.Trim();
            _entry.Signaal = _cmbSignal.Text.Trim();
            _entry.Opmerking = _tbNote.Text.Trim().Replace("\r\n", "\n");
            return true;
        }
    }

    // ======================================================================
    // Venster: logboek
    // ======================================================================
    public class LogbookForm : Form
    {
        private readonly MainForm _main;
        private DataGridView _grid;
        private TextBox _tbSearch;
        private Label _lblCount;

        public LogbookForm(MainForm main)
        {
            _main = main;
            Text = Lang.T("Logboek - ", "Logbook - ") + AppInfo.Title;
            Size = new Size(1120, 560);
            MinimumSize = new Size(700, 300);
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Segoe UI", 9.5f);
            Icon = main.Icon;

            var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, Padding = new Padding(6) };
            bar.Controls.Add(MakeBtn(Lang.T("Huidige frequentie loggen", "Log current frequency"), 190, (s, e) => _main.LogCurrentStation(this)));
            bar.Controls.Add(MakeBtn(Lang.T("Bewerken", "Edit"), 90, (s, e) => EditSelected()));
            bar.Controls.Add(MakeBtn(Lang.T("Verwijderen", "Delete"), 100, (s, e) => DeleteSelected()));
            bar.Controls.Add(MakeBtn(Lang.T("Afstemmen", "Tune"), 100, (s, e) => TuneSelected()));
            bar.Controls.Add(MakeBtn(Lang.T("Exporteren...", "Export..."), 110, (s, e) => Export()));
            bar.Controls.Add(MakeBtn(Lang.T("Importeren...", "Import..."), 110, (s, e) => Import()));
            bar.Controls.Add(new Label { Text = Lang.T("Zoeken:", "Search:"), AutoSize = true, Margin = new Padding(14, 8, 2, 0) });
            _tbSearch = new TextBox { Width = 180, Margin = new Padding(2, 5, 2, 0) };
            _tbSearch.TextChanged += (s, e) => Reload();
            bar.Controls.Add(_tbSearch);

            _lblCount = new Label { Dock = DockStyle.Bottom, Height = 24, Padding = new Padding(8, 4, 0, 0), ForeColor = Color.DimGray };

            _grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = true,
                RowHeadersVisible = false,
                AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None,
                BackgroundColor = Color.White,
            };
            _grid.Columns.Add("tijd", Lang.T("Datum/tijd (UTC)", "Date/time (UTC)"));
            _grid.Columns.Add("khz", "kHz");
            _grid.Columns.Add("mode", "Mode");
            _grid.Columns.Add("station", "Station");
            _grid.Columns.Add("land", Lang.T("Land / taal", "Country / language"));
            _grid.Columns.Add("sig", Lang.T("Signaal", "Signal"));
            _grid.Columns.Add("opm", Lang.T("Opmerkingen", "Remarks"));
            _grid.Columns["tijd"].Width = 140;
            _grid.Columns["khz"].Width = 80;
            _grid.Columns["khz"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            _grid.Columns["khz"].DefaultCellStyle.Format = "0.00";
            _grid.Columns["mode"].Width = 70;
            _grid.Columns["station"].Width = 170;
            _grid.Columns["land"].Width = 110;
            _grid.Columns["sig"].Width = 70;
            _grid.Columns["opm"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _grid.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) TuneSelected(); };
            _grid.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Delete) { DeleteSelected(); e.Handled = true; }
                else if (e.KeyCode == Keys.Enter) { EditSelected(); e.Handled = true; }
            };

            Controls.Add(_grid);
            Controls.Add(bar);
            Controls.Add(_lblCount);

            EventHandler onChanged = (s, e) => { if (!IsDisposed) Reload(); };
            Logbook.Changed += onChanged;
            FormClosed += (s, e) => Logbook.Changed -= onChanged;
            Reload();
        }

        private static Button MakeBtn(string text, int w, EventHandler click)
        {
            var b = new Button { Text = text, Width = w, Height = 30 };
            b.Click += click;
            return b;
        }

        public void Reload()
        {
            string q = _tbSearch.Text.Trim().ToLowerInvariant();
            _grid.Rows.Clear();
            int shown = 0;
            foreach (var e in Logbook.Entries.OrderByDescending(x => x.Utc))
            {
                if (q.Length > 0)
                {
                    string all = (e.Station + " " + e.Land + " " + e.Signaal + " " + e.Opmerking + " " +
                                  Util.Khz(e.Khz) + " " + Util.ModeLabel(e.Mode)).ToLowerInvariant();
                    if (!all.Contains(q)) continue;
                }
                int i = _grid.Rows.Add(e.Utc.ToString("yyyy-MM-dd HH:mm", Util.Inv), e.Khz, Util.ModeLabel(e.Mode),
                    e.Station, e.Land, e.Signaal, (e.Opmerking ?? "").Replace("\n", " / "));
                _grid.Rows[i].Tag = e;
                shown++;
            }
            _lblCount.Text = shown + Lang.T(" van ", " of ") + Logbook.Entries.Count + Lang.T(" vermeldingen   -   bestand: ", " entries   -   file: ") + Logbook.FilePath;
        }

        private List<LogEntry> Selected()
        {
            var list = new List<LogEntry>();
            foreach (DataGridViewRow r in _grid.SelectedRows)
            {
                var e = r.Tag as LogEntry;
                if (e != null) list.Add(e);
            }
            return list;
        }

        private void EditSelected()
        {
            var sel = Selected();
            if (sel.Count == 0) return;
            using (var d = new LogEntryDialog(sel[0], false))
            {
                if (d.ShowDialog(this) == DialogResult.OK) Logbook.Save();
            }
        }

        private void DeleteSelected()
        {
            var sel = Selected();
            if (sel.Count == 0) return;
            if (MessageBox.Show(this, sel.Count + Lang.T(" regel(s) verwijderen uit het logboek?", " entry/entries: delete from the logbook?"), Lang.T("Verwijderen", "Delete"),
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            foreach (var e in sel) Logbook.Entries.Remove(e);
            Logbook.Save();
        }

        private void TuneSelected()
        {
            var sel = Selected();
            if (sel.Count == 0) return;
            _main.TuneTo(sel[0].Khz, sel[0].Mode);
        }

        private void Import()
        {
            using (var dlg = new OpenFileDialog())
            {
                dlg.Title = Lang.T("Logboek importeren", "Import logbook");
                dlg.Filter = Lang.T("CSV-bestand (*.csv)|*.csv|Alle bestanden (*.*)|*.*", "CSV file (*.csv)|*.csv|All files (*.*)|*.*");
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    int skipped, total;
                    int added = Logbook.Import(dlg.FileName, out skipped, out total);
                    MessageBox.Show(this,
                        total + Lang.T(" regel(s) gevonden in het bestand.\n", " entry/entries found in the file.\n") +
                        added + Lang.T(" toegevoegd aan het logboek.\n", " added to the logbook.\n") +
                        skipped + Lang.T(" overgeslagen (stonden er al in).", " skipped (already present)."),
                        Lang.T("Importeren", "Import"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, Lang.T("Importeren mislukt: ", "Import failed: ") + ex.Message, Lang.T("Fout", "Error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void Export()
        {
            using (var dlg = new SaveFileDialog())
            {
                dlg.Filter = Lang.T("CSV-bestand (Excel)|*.csv", "CSV file (Excel)|*.csv");
                dlg.FileName = Lang.T("logboek-sdr-twente-", "logbook-sdr-twente-") + DateTime.Now.ToString("yyyyMMdd") + ".csv";
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    Logbook.WriteCsv(dlg.FileName, Logbook.Entries);
                    MessageBox.Show(this, Lang.T("Logboek opgeslagen als:\n", "Logbook saved as:\n") + dlg.FileName, Lang.T("Exporteren", "Export"),
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, Lang.T("Opslaan mislukt: ", "Saving failed: ") + ex.Message, Lang.T("Fout", "Error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }
    }

    // ======================================================================
    // Gedeelde opmaak voor de donkere vensters
    // ======================================================================
    internal static class Theme
    {
        public static readonly Color Bg = Color.FromArgb(28, 31, 38);
        public static readonly Color Header = Color.FromArgb(40, 45, 56);
        public static readonly Color Text = Color.Gainsboro;
        public static readonly Color Dim = Color.FromArgb(140, 146, 160);
        public static readonly Color Title = Color.FromArgb(150, 190, 255);
        public static readonly Color Good = Color.FromArgb(40, 140, 70);
        public static readonly Color Fair = Color.FromArgb(200, 140, 30);
        public static readonly Color Poor = Color.FromArgb(170, 50, 50);

        public static Button SmallButton(string text, int w)
        {
            var b = new Button
            {
                Text = text, Width = w, Height = 24,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(55, 60, 72),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 8.5f),
                Margin = new Padding(4, 3, 0, 0),
            };
            b.FlatAppearance.BorderColor = Color.FromArgb(80, 86, 100);
            return b;
        }

        public static Color ConditionColor(string c)
        {
            string s = (c ?? "").Trim().ToLowerInvariant();
            if (s == "good") return Good;
            if (s == "fair") return Fair;
            if (s == "poor") return Poor;
            return Color.FromArgb(70, 75, 88);
        }

        public static string ConditionNl(string c)
        {
            string s = (c ?? "").Trim().ToLowerInvariant();
            if (s == "good") return Lang.T("Goed", "Good");
            if (s == "fair") return Lang.T("Redelijk", "Fair");
            if (s == "poor") return Lang.T("Slecht", "Poor");
            if (s == "band closed") return Lang.T("Gesloten", "Closed");
            return c ?? "";
        }

        public static void StyleGrid(DataGridView g)
        {
            g.BackgroundColor = Bg;
            g.BorderStyle = BorderStyle.None;
            g.GridColor = Color.FromArgb(50, 55, 66);
            g.EnableHeadersVisualStyles = false;
            g.ColumnHeadersDefaultCellStyle.BackColor = Header;
            g.ColumnHeadersDefaultCellStyle.ForeColor = Title;
            g.ColumnHeadersDefaultCellStyle.SelectionBackColor = Header;
            g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
            g.DefaultCellStyle.BackColor = Bg;
            g.DefaultCellStyle.ForeColor = Text;
            g.DefaultCellStyle.SelectionBackColor = Color.FromArgb(30, 110, 200);
            g.DefaultCellStyle.SelectionForeColor = Color.White;
            g.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(33, 37, 45);
            g.RowHeadersVisible = false;
            g.ReadOnly = true;
            g.AllowUserToAddRows = false;
            g.AllowUserToDeleteRows = false;
            g.AllowUserToResizeRows = false;
            g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            g.MultiSelect = false;
            g.RowTemplate.Height = 20;
        }
    }

    internal class BufferedPanel : Panel
    {
        public BufferedPanel()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
        }
    }

    // ======================================================================
    // HF-condities (HamQSL.com, N0NBH) - compacte weergave in het tabblad Condities
    // ======================================================================
    public class HfConditionsView : Control
    {
        private const string FeedUrl = "https://www.hamqsl.com/solarxml.php";
        private const string PageUrl = "https://www.hamqsl.com/solar.html";

        private readonly List<string[]> _bands = new List<string[]>();   // naam, dag, nacht
        private string _updated = "";
        private string _error;
        private bool _busy;
        private readonly Timer _timer;
        private readonly Font _fTitle = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        private readonly Font _fLabel = new Font("Segoe UI", 8.5f);
        private readonly Font _fBand = new Font("Segoe UI", 9f, FontStyle.Bold);
        private readonly Font _fSmall = new Font("Segoe UI", 7.5f);

        public HfConditionsView()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Size = new Size(284, 132);
            Cursor = Cursors.Hand;

            var menu = new ContextMenuStrip();
            menu.Items.Add(Lang.T("Vernieuwen", "Refresh"), null, async (s, e) => await RefreshAsync());
            menu.Items.Add(Lang.T("HamQSL.com openen", "Open HamQSL.com"), null, (s, e) => OpenSite());
            ContextMenuStrip = menu;

            // HamQSL werkt de gegevens hooguit eens per uur bij; elk half uur ophalen is ruim voldoende.
            _timer = new Timer { Interval = 30 * 60 * 1000 };
            _timer.Tick += async (s, e) => await RefreshAsync();
            HandleCreated += async (s, e) => { _timer.Start(); await RefreshAsync(); };
        }

        private static void OpenSite()
        {
            try { System.Diagnostics.Process.Start(PageUrl); } catch (Exception) { }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button == MouseButtons.Left && e.Y < 20) OpenSite();
        }

        public async Task RefreshAsync()
        {
            if (_busy) return;
            _busy = true;
            try
            {
                string xml;
                using (var wc = new WebClient())
                {
                    wc.Encoding = Encoding.UTF8;
                    wc.Headers.Add("User-Agent", "SdrTwente-Ontvanger");
                    xml = await wc.DownloadStringTaskAsync(new Uri(FeedUrl));
                }
                var doc = XDocument.Parse(xml.Trim());
                var sd = doc.Root.Element("solardata");
                if (sd == null) throw new Exception(Lang.T("onverwacht formaat", "unexpected format"));
                var upd = sd.Element("updated");
                _updated = upd != null ? upd.Value.Trim() : "";

                _bands.Clear();
                var cc = sd.Element("calculatedconditions");
                if (cc != null)
                {
                    foreach (var b in cc.Elements("band"))
                    {
                        string name = (string)b.Attribute("name") ?? "";
                        string time = ((string)b.Attribute("time") ?? "").ToLowerInvariant();
                        string[] row = _bands.FirstOrDefault(r => r[0] == name);
                        if (row == null) { row = new[] { name, "", "" }; _bands.Add(row); }
                        if (time == "day") row[1] = b.Value.Trim(); else row[2] = b.Value.Trim();
                    }
                }
                _error = null;
            }
            catch (Exception ex)
            {
                _error = Lang.T("Niet beschikbaar: ", "Not available: ") + ex.Message;
            }
            _busy = false;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var title = new SolidBrush(Theme.Title))
            using (var dim = new SolidBrush(Theme.Dim))
            using (var white = new SolidBrush(Color.White))
            {
                int x = 0, y = 2;
                g.DrawString(Lang.T("HF-condities", "HF conditions"), _fTitle, title, x, y);
                // bron en tijd rechts naast de titel, dat scheelt een regel hoogte
                float tx = x + g.MeasureString(Lang.T("HF-condities", "HF conditions"), _fTitle).Width + 6;
                using (var one = new StringFormat(StringFormatFlags.NoWrap) { Trimming = StringTrimming.EllipsisCharacter })
                    g.DrawString(Lang.T("bron: HamQSL.com", "source: HamQSL.com") + (_updated.Length > 0 ? "  \u00B7  " + _updated : ""),
                        _fSmall, dim, new RectangleF(tx, y + 3, Math.Max(10, Width - tx), 15), one);
                y += 20;
                const int cBand = 76;
                // cellen groeien mee met de breedte en hoogte van het vlak
                int cCell = Math.Max(98, (Width - cBand - 8) / 2);
                const int h = 23;
                g.DrawString("Band", _fLabel, dim, x, y);
                g.DrawString(Lang.T("Dag", "Day"), _fLabel, dim, x + cBand, y);
                g.DrawString(Lang.T("Nacht", "Night"), _fLabel, dim, x + cBand + cCell + 6, y);
                y += 18;

                if (_bands.Count == 0)
                {
                    g.DrawString(_error ?? Lang.T("Laden...", "Loading..."), _fLabel, dim, new RectangleF(x, y, Width - 4, 40));
                }
                else
                {
                    var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                    foreach (var b in _bands)
                    {
                        g.DrawString(b[0], _fBand, white, x, y + (h - 4 - _fBand.Height) / 2);
                        for (int i = 0; i < 2; i++)
                        {
                            var rect = new Rectangle(x + cBand + i * (cCell + 6), y, cCell, h - 4);
                            using (var br = new SolidBrush(Theme.ConditionColor(b[1 + i])))
                                g.FillRectangle(br, rect);
                            g.DrawString(Theme.ConditionNl(b[1 + i]), _fLabel, white, rect, sf);
                        }
                        y += h;
                    }
                    sf.Dispose();
                }
            }
        }
    }

    // ======================================================================
    // Helpvenster
    // ======================================================================
    public class HelpForm : Form
    {
        // Regels met "# " zijn kopjes, "- " zijn opsommingen, lege regel = witregel.
        private static readonly string[] HelpText =
        {
            "# " + AppInfo.Title,
            Lang.T("Met dit programma luister je naar de WebSDR-ontvanger van de Universiteit Twente (http://websdr.ewi.utwente.nl:8901/). Het programma bedient de ontvanger, houdt een logboek bij en toont een DX-cluster en de HF-condities.", "With this program you listen to the WebSDR receiver of the University of Twente (http://websdr.ewi.utwente.nl:8901/). The program controls the receiver, keeps a logbook and shows a DX cluster and the HF conditions."),
            "",
            Lang.T("# Ontvanger aan en uit", "# Receiver on and off"),
            Lang.T("- Druk op de groene knop \"Ontvanger AAN\" om verbinding te maken. Het geluid start vanzelf.", "- Press the green button \"Receiver ON\" to connect. The sound starts by itself."),
            Lang.T("- Druk op de rode knop \"Ontvanger UIT\" om de verbinding te verbreken.", "- Press the red button \"Receiver OFF\" to disconnect."),
            Lang.T("- Rechtsboven zie je de waterval met de frequentieschaal. De gele markering laat zien waar je bent afgestemd.", "- At the top right you see the waterfall with the frequency scale. The yellow marker shows where you are tuned."),
            Lang.T("- Je kunt ook in de waterval klikken om af te stemmen; het bedieningspaneel loopt dan mee.", "- You can also click in the waterfall to tune; the control panel follows."),
            "",
            Lang.T("# Afstemmen", "# Tuning"),
            Lang.T("- Draaiknop: sleep met de muis rond de knop, gebruik het scrollwiel, of de pijltjestoetsen (PageUp/PageDown = 10 stappen).", "- Tuning knob: drag around the knob with the mouse, use the scroll wheel, or the arrow keys (PageUp/PageDown = 10 steps)."),
            Lang.T("- Stapgrootte: kies naast de knop hoe groot een stap is (10 Hz tot 100 kHz). Met < en > ga je \u00E9\u00E9n stap.", "- Step size: choose next to the knob how large one step is (10 Hz to 100 kHz). With < and > you move one step."),
            Lang.T("- Tabblad Frequentie: typ een frequentie in kHz en druk op Enter of Afstemmen. Daar staan ook snelle stappen en voorkeuzezenders.", "- Frequency tab: type a frequency in kHz and press Enter or Tune. You will also find quick steps and preset stations there."),
            Lang.T("- Modulatie: kies AM, AM-sync, LSB, USB, CW of FM.", "- Modulation: choose AM, AM-sync, LSB, USB, CW or FM."),
            "",
            Lang.T("# Volume", "# Volume"),
            Lang.T("- Met de schuif \"Volume\", onder de knoppen RTTY-decoder en Packetradio, zet je het geluid zachter of harder. Helemaal links is uit, helemaal rechts is de volle geluidssterkte. Het programma onthoudt de stand.", "- With the \"Volume\" slider, below the RTTY decoder and Packet radio buttons, you turn the sound down or up. Far left is off, far right is the full sound level. The program remembers the setting."),
            Lang.T("- Een opname en de decoders krijgen altijd de volle geluidssterkte, ook als je het volume zachter zet.", "- A recording and the decoders always get the full sound level, even if you turn the volume down."),
            "",
            "# Squelch",
            Lang.T("- Met de schuif \"Squelch\" stel je in vanaf welke signaalsterkte je geluid hoort: helemaal links is uit, daarna S1 t/m S9 en S9+10 t/m S9+40.", "- With the \"Squelch\" slider you set the signal strength from which you hear sound: far left is off, then S1 to S9 and S9+10 to S9+40."),
            Lang.T("- Blijft het signaal op de S-meter onder de gekozen stand, dan wordt het stil. Het vakje naast de schuif is groen als het geluid open is en grijs als het dicht is.", "- If the signal on the S-meter stays below the chosen level, the sound is muted. The box next to the slider is green when the sound is open and grey when it is closed."),
            Lang.T("- Tip: zet de schuif net boven de naald bij alleen ruis. Dan gaat het geluid open zodra er een station doorkomt.", "- Tip: set the slider just above the needle when there is only noise. The sound then opens as soon as a station comes through."),
            Lang.T("- De decoders (SSTV, FT8, CW, RTTY, packet, weerfax) krijgen altijd het onbewerkte geluid. Een opname neemt op wat je hoort.", "- The decoders (SSTV, FT8, CW, RTTY, packet, weather fax) always receive the unprocessed sound. A recording captures what you hear."),
            Lang.T("- Kan het programma bij een andere ontvanger geen S-meter lezen, dan wordt de squelch van de WebSDR zelf gebruikt (alleen aan/uit). Het vakje is dan blauw.", "- If the program cannot read an S-meter on another receiver, the WebSDR's own squelch is used (on/off only). The box is then blue."),
            "",
            Lang.T("# Opnemen (MP3)", "# Recording (MP3)"),
            Lang.T("- Druk op \"Opnemen (MP3)\" om het geluid op te nemen; de knop telt de tijd mee.", "- Press \"Record (MP3)\" to record the sound; the button shows the elapsed time."),
            Lang.T("- Druk op \"Stop\" en kies waar je het bestand wilt opslaan. Standaard: Muziek\\SDR Twente opnamen.", "- Press \"Stop\" and choose where to save the file. Default: Music\\SDR Twente opnamen."),
            Lang.T("- In de bestandsnaam staan frequentie, mode en UTC-tijd.", "- The file name contains the frequency, mode and UTC time."),
            "",
            "# S-meter",
            Lang.T("- Onder de frequentie staat een ouderwetse S-meter. De naald toont de signaalsterkte die de WebSDR meet binnen het doorlaatfilter.", "- Below the frequency there is an old-fashioned S-meter. The needle shows the signal strength that the WebSDR measures within the passband filter."),
            Lang.T("- Schaal volgens IARU Regio 1: S9 = -73 dBm, elk S-punt is 6 dB. Boven S9 loopt de schaal in rood door tot +60 dB.", "- Scale according to IARU Region 1: S9 = -73 dBm, each S-unit is 6 dB. Above S9 the scale continues in red up to +60 dB."),
            Lang.T("- Het rode streepje is de piekwaarde van de laatste twee seconden. Onderin staat de waarde ook in cijfers (bijv. S7  -85 dBm).", "- The red line is the peak value of the last two seconds. The value is also shown in figures at the bottom (e.g. S7  -85 dBm)."),
            Lang.T("- Staat er 'geen meting', dan geeft de WebSDR-pagina (nog) geen signaalsterkte door; wacht even of zet de ontvanger uit en aan.", "- If it says 'no reading', the WebSDR page is not (yet) reporting a signal strength; wait a moment or switch the receiver off and on."),
            "",
            Lang.T("# Geheugenplaatsen", "# Memories"),
            Lang.T("- De 40 geheugentoetsen staan rechts, onder de waterval.", "- The 40 memory buttons are on the right, below the waterfall."),
            Lang.T("- Druk op SAVE (of Ctrl+S) en klik daarna op een plaats M1 t/m M40. Frequentie en mode worden opgeslagen; je kunt een naam geven.", "- Press SAVE (or Ctrl+S) and then click a slot M1 to M40. Frequency and mode are stored; you can give it a name."),
            Lang.T("- Klik op een gevulde plaats om erop af te stemmen.", "- Click a filled slot to tune to it."),
            Lang.T("- Rechtsklik op een plaats om de naam te wijzigen of de plaats te wissen. Esc annuleert SAVE.", "- Right-click a slot to change its name or clear it. Esc cancels SAVE."),
            "",
            Lang.T("# Condities, Frequentie, Opties en Notch", "# Conditions, Frequency, Options and Notch"),
            Lang.T("- Deze tabbladen staan rechts, onder de geheugentoetsen. Sleep de lijn tussen de tabbladen en het DX-cluster om ze groter of kleiner te maken; het programma onthoudt de hoogte.", "- These tabs are on the right, below the memory buttons. Drag the line between the tabs and the DX cluster to make them larger or smaller; the program remembers the height."),
            Lang.T("- Zet je in Opties het rechterdeel uit, dan staan de tabbladen links onder de knoppen.", "- If you switch off the right-hand side in Options, the tabs are on the left, below the buttons."),
            "",
            Lang.T("# HF-condities", "# HF conditions"),
            Lang.T("- In het tabblad Condities staan de HF-condities van HamQSL.com voor dag en nacht: Goed (groen), Redelijk (oranje), Slecht (rood).", "- The Conditions tab shows the HF conditions from HamQSL.com for day and night: Good (green), Fair (orange), Poor (red)."),
            Lang.T("- Ze worden elk half uur ververst. Rechtsklik voor Vernieuwen of om HamQSL.com te openen.", "- They are refreshed every half hour. Right-click to refresh or to open HamQSL.com."),
            "",
            Lang.T("# DX-cluster", "# DX cluster"),
            Lang.T("- Rechtsonder staan de nieuwste spots van het DX-cluster DXSummit (tot 30 MHz). De lijst ververst elke minuut.", "- At the bottom right are the latest spots from the DXSummit DX cluster (up to 30 MHz). The list refreshes every minute."),
            Lang.T("- Dubbelklik op een spot (op de frequentie, het land of de info): de ontvanger gaat direct naar die frequentie. De mode (CW, LSB, USB...) wordt automatisch gekozen uit de spottekst of het bandplan.", "- Double-click a spot (on the frequency, country or info): the receiver goes straight to that frequency. The mode (CW, LSB, USB...) is chosen automatically from the spot text or the band plan."),
            Lang.T("- Klik op een blauwe roepnaam (DX of spotter): er opent een venster met dat station op QRZ.com. Klik je daarna op een andere roepnaam, dan verschijnt die in hetzelfde venster. Bovenin kun je ook zelf een roepnaam intypen.", "- Click a blue callsign (DX or spotter): a window opens with that station on QRZ.com. If you then click another callsign, it appears in the same window. You can also type a callsign yourself at the top."),
            Lang.T("- Log in het QRZ-venster \u00E9\u00E9n keer in bij QRZ.com (een gratis account is genoeg) om meer gegevens te zien; het venster onthoudt je inlog.", "- Log in to QRZ.com once in the QRZ window (a free account is enough) to see more details; the window remembers your login."),
            Lang.T("- Rechtsklik op een spot voor: Afstemmen, Afstemmen en loggen (het logvenster opent dan ingevuld met roepnaam, land en info), DX opzoeken op QRZ.com, of Roepnaam kopi\u00EBren.", "- Right-click a spot for: Tune, Tune and log (the log window then opens with callsign, country and info filled in), Look up DX on QRZ.com, or Copy callsign."),
            Lang.T("- Rechtsklik op een spot en kies Afstand in km: een venster met een wereldbol toont hoe ver het DX-station of de spotter hemelsbreed van je af is. De eerste keer kies je je plaats of vul je je locator in; wijzigen kan in het tabblad Opties. De plaats blijft op je eigen computer.", "- Right-click a spot and choose Distance in km: a window with a globe shows how far the DX station or the spotter is from you as the crow flies. The first time you choose your place or enter your locator; you can change it in the Options tab. The place stays on your own computer."),
            Lang.T("- De plaats van een station is een schatting per land of regio; bij grote landen kan dat honderden kilometers schelen.", "- The place of a station is an estimate per country or region; in large countries it can be hundreds of kilometres off."),
            Lang.T("- Het bovenste deel rechts past zich vanzelf aan zodat je alleen de waterval ziet; het DX-cluster krijgt de rest. Sleep je de scheidingslijn zelf, dan blijft die staan tot je het programma opnieuw start.", "- The upper part on the right adjusts itself so that you only see the waterfall; the DX cluster gets the rest. If you drag the divider yourself, it stays there until you restart the program."),
            Lang.T("- Met de keuzelijst bovenaan filter je op band.", "- Use the drop-down list at the top to filter by band."),
            "",
            Lang.T("# SSTV-ontvangst (plaatjes)", "# SSTV reception (pictures)"),
            Lang.T("- Klik op de paarse knop SSTV-plaatjes (of F4): er opent een apart venster dat SSTV-plaatjes ontvangt.", "- Click the purple SSTV pictures button (or F4): a separate window opens that receives SSTV pictures."),
            Lang.T("- Ondersteunde modes: Martin M1/M2, Scottie S1/S2/DX, Robot 36/72, PD50/90/120/180. De mode wordt automatisch herkend aan de VIS-code aan het begin van een uitzending.", "- Supported modes: Martin M1/M2, Scottie S1/S2/DX, Robot 36/72, PD50/90/120/180. The mode is detected automatically from the VIS code at the start of a transmission."),
            Lang.T("- Met de knoppen in het venster stem je direct af op gangbare SSTV-frequenties, bijv. 14230 kHz USB (20 m) of 3735 kHz LSB (80 m).", "- With the buttons in the window you tune directly to common SSTV frequencies, e.g. 14230 kHz USB (20 m) or 3735 kHz LSB (80 m)."),
            Lang.T("- De toonmeter helpt bij het afstemmen: tijdens de synchronisatiepulsen hoort hij op 1200 Hz te staan.", "- The tone meter helps with tuning: during the sync pulses it should be at 1200 Hz."),
            Lang.T("- Heb je het begin van een uitzending gemist? Kies de mode in de keuzelijst en klik op Handmatig starten.", "- Missed the start of a transmission? Choose the mode in the list and click Start manually."),
            Lang.T("- Plaatje opslaan: kies zelf de plaats en het formaat (PNG of JPG). Met Automatisch opslaan wordt elk volledig plaatje bewaard in de gekozen map.", "- Save picture: choose the location and format (PNG or JPG) yourself. With Save automatically, every complete picture is stored in the chosen folder."),
            Lang.T("- Met Map kiezen... bepaal je in welke map de plaatjes komen (standaard Afbeeldingen\\SDR Twente SSTV). Het programma onthoudt de map.", "- With Choose folder... you decide which folder the pictures go to (default Pictures\\SDR Twente SSTV). The program remembers the folder."),
            Lang.T("- Plaatje weggooien: haalt het getoonde plaatje uit de lijst; was het al opgeslagen, dan vraagt het programma of het bestand ook naar de Prullenbak mag. Tijdens de ontvangst breekt deze knop het plaatje af.", "- Discard picture: removes the displayed picture from the list; if it was already saved, the program asks whether the file may also go to the Recycle Bin. During reception this button aborts the picture."),
            Lang.T("- Rechts in het venster staan de laatst ontvangen plaatjes; klik erop om ze opnieuw te bekijken of op te slaan.", "- The most recently received pictures are on the right of the window; click one to view or save it again."),
            "",
            Lang.T("# FT8 / FT4 decoderen", "# Decoding FT8 / FT4"),
            Lang.T("- Klik op de knop FT8 / FT4 (of F5): er opent een apart venster dat FT8- en FT4-berichten decodeert, zoals WSJT-X.", "- Click the FT8 / FT4 button (or F5): a separate window opens that decodes FT8 and FT4 messages, like WSJT-X."),
            Lang.T("- Kies bovenaan FT8 of FT4 en stem met de knoppen af op een FT8/FT4-frequentie (bijv. 14074 kHz USB voor FT8 op 20 m).", "- Choose FT8 or FT4 at the top and use the buttons to tune to an FT8/FT4 frequency (e.g. 14074 kHz USB for FT8 on 20 m)."),
            Lang.T("- Elke periode (FT8: 15 s, FT4: 7,5 s) verschijnen de ontvangen berichten met UTC-tijd, signaalsterkte (dB), tijdverschil (DT) en audiofrequentie (Hz). CQ-oproepen zijn groen.", "- Every period (FT8: 15 s, FT4: 7.5 s) the received messages appear with UTC time, signal strength (dB), time difference (DT) and audio frequency (Hz). CQ calls are green."),
            Lang.T("- Bovenaan staat een audio-waterval van 0 tot 3000 Hz; gedecodeerde stations worden daarin met hun roepnaam gemarkeerd.", "- At the top is an audio waterfall from 0 to 3000 Hz; decoded stations are marked in it with their callsign."),
            Lang.T("- Dubbelklik op een bericht: het station gaat in het logboek, met frequentie (kiesfrequentie + audiotoon), signaal en het bericht als opmerking.", "- Double-click a message: the station goes into the logbook, with frequency (dial frequency + audio tone), signal and the message as a remark."),
            Lang.T("- Belangrijk: de pc-klok moet goed gelijk staan (Windows-instellingen > Tijd > Nu synchroniseren). De vertraging van de WebSDR (1 a 3 seconden) wordt automatisch opgevangen; je ziet die terug als DT.", "- Important: the PC clock must be accurate (Windows Settings > Time > Sync now). The delay of the WebSDR (1 to 3 seconds) is compensated automatically; you will see it as DT."),
            Lang.T("- Met Opslaan als tekst bewaar je de lijst met berichten (standaardmap: Documenten\\SDR Twente FT8).", "- With Save as text you save the list of messages (default folder: Documents\\SDR Twente FT8)."),
            "",
            Lang.T("# CW-decoder (morse)", "# CW decoder (Morse)"),
            Lang.T("- Klik op CW-decoder (of F6): er opent een venster dat telegrafie omzet naar tekst.", "- Click CW decoder (or F6): a window opens that converts telegraphy to text."),
            Lang.T("- Stem af op een CW-signaal; met de knoppen ga je naar de CW-delen van de amateurbanden (mode CW).", "- Tune to a CW signal; the buttons take you to the CW segments of the amateur bands (mode CW)."),
            Lang.T("- De decoder zoekt zelf de toonhoogte en past zich aan de seinsnelheid aan (ongeveer 5 tot 50 WPM). Het groene lampje knippert mee met de morse.", "- The decoder finds the pitch itself and adapts to the keying speed (about 5 to 50 WPM). The green light flashes along with the Morse code."),
            Lang.T("- Zijn er meerdere signalen? Klik in het spectrum op het signaal dat je wilt volgen (automatisch zoeken gaat dan uit).", "- Several signals at once? Click the signal you want to follow in the spectrum (automatic search is then switched off)."),
            Lang.T("- Met het squelch-schuifje voorkom je tekens uit de ruis. Met Opslaan als tekst bewaar je de ontvangen tekst.", "- The squelch slider prevents characters from noise. With Save as text you save the received text."),
            "",
            Lang.T("# RTTY-decoder (radioteletype)", "# RTTY decoder (radioteletype)"),
            Lang.T("- Klik op RTTY-decoder (of F8): er opent een venster dat RTTY (Baudot) omzet naar tekst.", "- Click RTTY decoder (or F8): a window opens that converts RTTY (Baudot) to text."),
            Lang.T("- Met de knoppen ga je naar de RTTY-delen van de amateurbanden (45,45 baud, shift 170 Hz) of naar de weerberichten van DWD Pinneberg (147,3, 4583, 7646 en 10100,8 kHz; 50 baud). Snelheid en shift worden dan vanzelf goed gezet.", "- The buttons take you to the RTTY segments of the amateur bands (45.45 baud, shift 170 Hz) or to the weather reports of DWD Pinneberg (147.3, 4583, 7646 and 10100.8 kHz; 50 baud). Speed and shift are then set automatically."),
            Lang.T("- De decoder zoekt zelf de twee tonen (mark en space) en kiest zelf of de polariteit normaal of omgekeerd is. Je hoeft dus niet te letten op USB of LSB.", "- The decoder finds the two tones (mark and space) itself and chooses whether the polarity is normal or reversed. So you do not need to worry about USB or LSB."),
            Lang.T("- Zijn er meerdere signalen? Klik in het spectrum midden tussen de twee tonen van het signaal dat je wilt volgen (automatisch afstemmen gaat dan uit).", "- Several signals at once? Click in the spectrum midway between the two tones of the signal you want to follow (automatic tuning is then switched off)."),
            Lang.T("- Met het squelch-schuifje voorkom je tekens uit de ruis. Met Opslaan als tekst bewaar je de ontvangen tekst (standaardmap: Documenten\\SDR Twente RTTY).", "- The squelch slider prevents characters from noise. With Save as text you save the received text (default folder: Documents\\SDR Twente RTTY)."),
            "",
            Lang.T("# Packetradio op HF", "# Packet radio on HF"),
            Lang.T("- Klik op Packetradio (of F9): er opent een venster dat packetradio (AX.25, 300 baud) meeleest: bakens, mailboxen (BBS) en APRS.", "- Click Packet radio (or F9): a window opens that reads packet radio (AX.25, 300 baud): beacons, mailboxes (BBS) and APRS."),
            Lang.T("- Met de knoppen in het venster stem je af op bekende packetfrequenties op 80, 30 en 20 meter. Packet klinkt als korte, ratelende salvo's; het kan minuten stil zijn.", "- The buttons in the window tune to known packet frequencies on 80, 30 and 20 metres. Packet sounds like short, rattling bursts; it can be silent for minutes."),
            Lang.T("- Precies afstemmen hoeft niet: de decoder luistert naar alle tonen tussen 400 en 2600 Hz tegelijk. USB of LSB maakt ook niet uit.", "- Exact tuning is not needed: the decoder listens to all tones between 400 and 2600 Hz at once. USB or LSB makes no difference either."),
            Lang.T("- Alleen pakketten zonder fouten komen in de lijst. Dubbelklik op een regel om het station te loggen.", "- Only packets without errors appear in the list. Double-click a line to log the station."),
            Lang.T("- Robust Packet en IL2P zijn andere soorten packet; die worden niet gedecodeerd.", "- Robust Packet and IL2P are other kinds of packet; they are not decoded."),
            Lang.T("- Met Opslaan als tekst bewaar je de lijst (standaardmap: Documenten\\SDR Twente Packet).", "- With Save as text you save the list (default folder: Documents\\SDR Twente Packet)."),
            "",
            Lang.T("# Weerfax (weerkaarten)", "# Weather fax (weather charts)"),
            Lang.T("- Klik op Weerfax (of F7): er opent een venster dat weerkaarten (HF-FAX) ontvangt.", "- Click Weather fax (or F7): a window opens that receives weather charts (HF-FAX)."),
            Lang.T("- Met de knoppen stem je af op de weerfax-zenders van DWD Pinneberg (3855, 7880, 13882,5 kHz) en Northwood (2618,5, 4610, 8040, 11086,5 kHz). Het programma stemt automatisch 1,9 kHz lager af in USB.", "- The buttons tune to the weather fax transmitters of DWD Pinneberg (3855, 7880, 13882.5 kHz) and Northwood (2618.5, 4610, 8040, 11086.5 kHz). The program automatically tunes 1.9 kHz lower in USB."),
            Lang.T("- Een kaart begint vanzelf bij de starttoon, wordt uitgelijnd op de synchronisatiepulsen (inclusief correctie van scheefstand) en stopt bij de stoptoon. Een kaart duurt ongeveer 10 tot 20 minuten.", "- A chart starts by itself at the start tone, is aligned to the sync pulses (including slant correction) and stops at the stop tone. A chart takes about 10 to 20 minutes."),
            Lang.T("- Staat de kaart toch scheef of verschoven, stel dan Scheefstand en Verschuiven bij en klik op Opnieuw tekenen.", "- If the chart is still slanted or shifted, adjust Slant and Shift and click Redraw."),
            Lang.T("- Met Kaart opslaan bewaar je de kaart als PNG of JPG; met Automatisch opslaan gaat elke kaart naar de gekozen map (Map kiezen..., standaard Afbeeldingen\\SDR Twente Weerfax).", "- With Save chart you save the chart as PNG or JPG; with Save automatically every chart goes to the chosen folder (Choose folder..., default Pictures\\SDR Twente Weerfax)."),
            Lang.T("- De zenders werken volgens een vast schema; dat vind je op de websites van DWD en de Met Office.", "- The transmitters follow a fixed schedule, which you can find on the websites of DWD and the Met Office."),
            "",
            Lang.T("# Logboek", "# Logbook"),
            Lang.T("- Druk op \"Station loggen\" (F2). Frequentie, mode en UTC-tijd worden automatisch ingevuld; jij vult station, land, signaal en opmerkingen in.", "- Press \"Log station\" (F2). Frequency, mode and UTC time are filled in automatically; you fill in station, country, signal and remarks."),
            Lang.T("- \"Logboek\" (F3) opent het logboekvenster. Daar kun je zoeken, bewerken (Enter), verwijderen (Delete) en met een dubbelklik op een regel afstemmen.", "- \"Logbook\" (F3) opens the logbook window. There you can search, edit (Enter), delete (Delete) and tune by double-clicking an entry."),
            Lang.T("- Exporteren: slaat het logboek op als CSV-bestand (te openen in Excel).", "- Export: saves the logbook as a CSV file (can be opened in Excel)."),
            Lang.T("- Importeren: leest een eerder ge\u00EBxporteerd CSV-bestand weer in. Regels die al in het logboek staan worden overgeslagen.", "- Import: reads a previously exported CSV file back in. Entries that are already in the logbook are skipped."),
            "",
            Lang.T("# Fluittonen wegfilteren", "# Filtering out whistles"),
            Lang.T("- In het tabblad Notch (naast Opties) zet je Fluittonen automatisch wegfilteren aan.", "- In the Notch tab (next to Options) you switch on Filter out whistles automatically."),
            Lang.T("- Het programma zoekt dan zelf een storende, constante fluittoon (bijvoorbeeld een draaggolf) en filtert die weg; je ziet op welke frequentie. Is de toon weg, dan gaat het filter na een paar seconden vanzelf uit.", "- The program then looks for an annoying, constant whistle (for example a carrier) and filters it out; you can see on which frequency. When the tone is gone, the filter switches itself off after a few seconds."),
            Lang.T("- Staat het uit, dan gaat het geluid ongewijzigd naar de luidspreker. De decoders (SSTV, FT8, CW, weerfax) krijgen altijd het onbewerkte geluid.", "- When it is off, the sound goes to the speaker unchanged. The decoders (SSTV, FT8, CW, weather fax) always receive the unprocessed sound."),
            "",
            Lang.T("# Opties", "# Options"),
            Lang.T("- Adres van de SDR-ontvanger: standaard WebSDR Twente (http://websdr.ewi.utwente.nl:8901/). Je kunt hier het adres van een andere WebSDR invullen en op Toepassen (of Enter) drukken. Met Standaard (Twente) ga je terug naar Twente. Het programma onthoudt het adres.", "- Address of the SDR receiver: WebSDR Twente by default (http://websdr.ewi.utwente.nl:8901/). You can enter the address of another WebSDR here and press Apply (or Enter). Default (Twente) takes you back to Twente. The program remembers the address."),
            Lang.T("- Eerder gebruikte adressen staan in het rolmenu (klik op het pijltje naast het adres). Kies er een en het programma schakelt meteen over. Met de knop X haal je het gekozen adres uit de lijst.", "- Previously used addresses are in the drop-down list (click the arrow next to the address). Choose one and the program switches immediately. The X button removes the selected address from the list."),
            Lang.T("- Afstemmen, waterval bijsnijden, S-meter en squelch werken bij WebSDR-ontvangers met dezelfde software als Twente (PA3FWM, zie websdr.org). Bij een ander soort ontvanger zet je zo nodig Alleen waterval + afstemmarkering uit.", "- Tuning, waterfall cropping, S-meter and squelch work with WebSDR receivers that use the same software as Twente (PA3FWM, see websdr.org). For another type of receiver, switch off Show only waterfall + marker if necessary."),
            Lang.T("- Geluid dempen (mute): het geluid gaat uit, opnemen blijft werken.", "- Mute sound: the sound is switched off, recording continues to work."),
            Lang.T("- Toon rechterdeel: verbergt of toont waterval en DX-cluster (compact venster).", "- Show right-hand side: hides or shows the waterfall and DX cluster (compact window)."),
            Lang.T("- Alleen waterval + afstemmarkering: zet uit om de volledige WebSDR-pagina te zien.", "- Show only waterfall + marker: switch off to see the complete WebSDR page."),
            Lang.T("- Rand boven/onder: toon meer of minder van de pagina rond de waterval (in pixels).", "- Margin top/bottom: show more or less of the page around the waterfall (in pixels)."),
            Lang.T("- Pagina herladen: laadt de WebSDR-pagina opnieuw.", "- Reload page: loads the WebSDR page again."),
            Lang.T("- Map met logboek / opnamen openen.", "- Open logbook folder / recordings folder."),
            Lang.T("- Pagina-info kopi\u00EBren: handig bij problemen met de weergave van de waterval.", "- Copy page info: useful if there are problems displaying the waterfall."),
            "",
            Lang.T("# USB-dongel (RTL-SDR Blog V3 / V4)", "# USB dongle (RTL-SDR Blog V3 / V4)"),
            Lang.T("- Je kunt ook luisteren met een eigen RTL-SDR-dongel in een USB-poort, in plaats van via een WebSDR op internet. Dat werkt met de RTL-SDR Blog V3 en V4 (en de meeste andere RTL-SDR-sticks met een R820T- of R828D-tuner).", "- You can also listen with your own RTL-SDR dongle in a USB port instead of via a WebSDR on the internet. This works with the RTL-SDR Blog V3 and V4 (and most other RTL-SDR sticks with an R820T or R828D tuner)."),
            Lang.T("- Eenmalig: installeer de WinUSB-driver. Download Zadig (zadig.akeo.ie), steek de dongel in, kies in Zadig Options > List All Devices, kies \"Bulk-In, Interface (Interface 0)\" (of \"RTL2838UHIDIR\"), zorg dat rechts WinUSB staat en klik op Replace Driver. Heb je SDR# al eens met deze dongel gebruikt, dan is dit al gebeurd.", "- Once only: install the WinUSB driver. Download Zadig (zadig.akeo.ie), plug in the dongle, choose Options > List All Devices in Zadig, select \"Bulk-In, Interface (Interface 0)\" (or \"RTL2838UHIDIR\"), make sure WinUSB is shown on the right and click Replace Driver. If you have used SDR# with this dongle before, this has already been done."),
            Lang.T("- Ga naar het tabblad Opties en klik op USB-dongel koppelen. Het programma zoekt de dongel, laat zien welke het is en schakelt over. Daarna kun je met de keuze Bron van de ontvangst wisselen tussen WebSDR en USB-dongel. Kies je een WebSDR-adres, dan schakelt het programma ook terug naar de WebSDR.", "- Go to the Options tab and click Connect USB dongle. The program looks for the dongle, shows which one it is and switches over. After that you can switch between WebSDR and USB dongle with Reception source. If you choose a WebSDR address, the program also switches back to the WebSDR."),
            Lang.T("- Afstemmen, geheugenplaatsen, DX-cluster, squelch, opnemen en alle decoders werken met de dongel net als met een WebSDR. In de waterval (960 kHz breed) klik je op een signaal om erop af te stemmen; de gele streep is je afstemming.", "- Tuning, memories, DX cluster, squelch, recording and all decoders work with the dongle just as with a WebSDR. In the waterfall (960 kHz wide) you click a signal to tune to it; the yellow line is where you are tuned."),
            Lang.T("- Versterking: begin rond 30 dB. Hoort of ziet de waterval veel storing of spookstations, zet hem lager. Bij de V3 onder 24 MHz (direct sampling) heeft de versterking geen invloed.", "- Gain: start around 30 dB. If you hear a lot of interference or see ghost stations in the waterfall, turn it down. With the V3 below 24 MHz (direct sampling) the gain has no effect."),
            Lang.T("- HF: de V4 heeft een ingebouwde upconverter en ontvangt HF zonder extra instellingen. De V3 gebruikt onder 24 MHz direct sampling; dat werkt, maar sterke zenders kunnen op een tweede plek terugkomen.", "- HF: the V4 has a built-in upconverter and receives HF without extra settings. The V3 uses direct sampling below 24 MHz; that works, but strong stations may reappear in a second place."),
            Lang.T("- Bias-tee: zet 4,5 V op de antenne-ingang voor een actieve antenne of voorversterker. Alleen aanzetten als je antenne daarom vraagt.", "- Bias tee: puts 4.5 V on the antenna input for an active antenna or preamplifier. Only switch it on if your antenna requires it."),
            Lang.T("- De S-meter is bij de dongel een schatting (de dongel is niet geijkt).", "- With the dongle the S-meter is an estimate (the dongle is not calibrated)."),
            Lang.T("- De dongel kan maar door een programma tegelijk gebruikt worden. Sluit SDR#, SDR++ en dergelijke als je de dongel hier gebruikt.", "- The dongle can only be used by one program at a time. Close SDR#, SDR++ and the like when you use the dongle here."),
            "",
            "# Updates",
            Lang.T("- Controleren op updates (tabblad Opties): kijkt op GitHub (github.com/staph001/SDRJST) of er een nieuwere versie is.", "- Check for updates (Options tab): checks on GitHub (github.com/staph001/SDRJST) whether there is a newer version."),
            Lang.T("- Is er een nieuwe versie, dan zie je wat er nieuw is en kun je meteen bijwerken. Het programma sluit, de nieuwe versie wordt ge\u00EFnstalleerd en daarna weer gestart. Logboek, geheugenplaatsen en instellingen blijven bewaard.", "- If there is a new version, you see what is new and can update right away. The program closes, the new version is installed and then starts again. Logbook, memories and settings are kept."),
            Lang.T("- Automatisch controleren op updates: controleert bij elke start en meldt het alleen als er iets nieuws is.", "- Check for updates automatically: checks at every start and only tells you when there is something new."),
            "",
            Lang.T("# Taal", "# Language"),
            Lang.T("- Met de knop EN naast de knop Ontvanger AAN zet je het programma in het Engels (en met NL weer terug). De keuze staat ook in het tabblad Opties. Het programma start daarvoor opnieuw.", "- The NL button next to the Receiver ON button switches the program to Dutch (and EN switches it back). The choice is also in the Options tab. The program restarts to do this."),
            Lang.T("- De eerste keer volgt het programma de taal van Windows. Mappen zoals SDR Twente opnamen houden in beide talen dezelfde naam.", "- The first time, the program follows the language of Windows. Folders such as SDR Twente opnamen (recordings) keep the same name in both languages."),
            "",
            Lang.T("# Sneltoetsen", "# Keyboard shortcuts"),
            "- F1  Help",
            Lang.T("- F2  Station loggen", "- F2  Log station"),
            Lang.T("- F3  Logboek openen", "- F3  Open logbook"),
            Lang.T("- F4  SSTV-venster openen", "- F4  Open SSTV window"),
            Lang.T("- F5  FT8/FT4-venster openen", "- F5  Open FT8/FT4 window"),
            Lang.T("- F6  CW-decoder openen", "- F6  Open CW decoder"),
            Lang.T("- F7  Weerfax openen", "- F7  Open weather fax"),
            Lang.T("- F8  RTTY-decoder openen", "- F8  Open RTTY decoder"),
            Lang.T("- F9  Packetradio openen", "- F9  Open packet radio"),
            Lang.T("- Ctrl+S  Opslaan in geheugen (SAVE),  Esc  SAVE annuleren", "- Ctrl+S  Store in memory (SAVE),  Esc  cancel SAVE"),
            Lang.T("- Pijltjes / PageUp / PageDown  afstemmen (als de draaiknop geselecteerd is)", "- Arrow keys / PageUp / PageDown  tune (when the tuning knob is selected)"),
            "",
            Lang.T("# Bestanden", "# Files"),
            Lang.T("- Logboek, geheugen en instellingen: %LOCALAPPDATA%\\SdrTwente", "- Logbook, memories and settings: %LOCALAPPDATA%\\SdrTwente"),
            Lang.T("- Opnamen: Muziek\\SDR Twente opnamen", "- Recordings: Music\\SDR Twente opnamen"),
            Lang.T("- SSTV-plaatjes: Afbeeldingen\\SDR Twente SSTV", "- SSTV pictures: Pictures\\SDR Twente SSTV"),
            Lang.T("- Weerkaarten: Afbeeldingen\\SDR Twente Weerfax", "- Weather charts: Pictures\\SDR Twente Weerfax"),
            Lang.T("- CW-teksten: Documenten\\SDR Twente CW,  FT8-lijsten: Documenten\\SDR Twente FT8", "- CW texts: Documents\\SDR Twente CW,  FT8 lists: Documents\\SDR Twente FT8"),
            Lang.T("- Verwijderen van het programma: Windows Instellingen > Apps. Je logboek en geheugen blijven bewaard.", "- Uninstalling the program: Windows Settings > Apps. Your logbook and memories are kept."),
            "",
            Lang.T("# Bronnen", "# Sources"),
            Lang.T("- WebSDR: Universiteit Twente (PA3FWM), http://websdr.ewi.utwente.nl:8901/", "- WebSDR: University of Twente (PA3FWM), http://websdr.ewi.utwente.nl:8901/"),
            Lang.T("- HF-condities: HamQSL.com (N0NBH)", "- HF conditions: HamQSL.com (N0NBH)"),
            Lang.T("- DX-cluster: DXSummit.fi", "- DX cluster: DXSummit.fi"),
            Lang.T("- Wereldkaart: Natural Earth", "- World map: Natural Earth"),
        };

        public HelpForm(Icon icon)
        {
            Text = "Help - " + AppInfo.Title;
            Size = new Size(760, 680);
            MinimumSize = new Size(420, 300);
            StartPosition = FormStartPosition.CenterParent;
            if (icon != null) Icon = icon;

            var rtb = new RichTextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                BorderStyle = BorderStyle.None,
                BackColor = Color.White,
                DetectUrls = true,
                Font = new Font("Segoe UI", 10f),
            };
            rtb.LinkClicked += (s, e) => { try { System.Diagnostics.Process.Start(e.LinkText); } catch (Exception) { } };

            var fHead = new Font("Segoe UI", 12f, FontStyle.Bold);
            var fBody = new Font("Segoe UI", 10f);
            foreach (var line in HelpText)
            {
                if (line.StartsWith("# "))
                {
                    rtb.SelectionFont = fHead;
                    rtb.SelectionColor = Color.FromArgb(30, 80, 160);
                    rtb.SelectionBullet = false;
                    rtb.AppendText(line.Substring(2) + "\n");
                }
                else if (line.StartsWith("- "))
                {
                    rtb.SelectionFont = fBody;
                    rtb.SelectionColor = Color.Black;
                    rtb.SelectionBullet = true;
                    rtb.SelectionIndent = 8;
                    rtb.AppendText(line.Substring(2) + "\n");
                }
                else
                {
                    rtb.SelectionFont = fBody;
                    rtb.SelectionColor = Color.Black;
                    rtb.SelectionBullet = false;
                    rtb.SelectionIndent = 0;
                    rtb.AppendText(line + "\n");
                }
            }
            rtb.SelectionStart = 0;
            rtb.ScrollToCaret();

            var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 44, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8) };
            var close = new Button { Text = Lang.T("Sluiten", "Close"), Width = 100, Height = 28, DialogResult = DialogResult.Cancel };
            close.Click += (s, e) => Close();
            bottom.Controls.Add(close);
            CancelButton = close;

            var pad = new Panel { Dock = DockStyle.Fill, Padding = new Padding(14, 10, 6, 0), BackColor = Color.White };
            pad.Controls.Add(rtb);
            Controls.Add(pad);
            Controls.Add(bottom);
        }
    }

    // ======================================================================
    // Venster: station opzoeken op QRZ.com (onthoudt de inlog bij QRZ)
    // ======================================================================
    public class QrzForm : Form
    {
        private readonly WebView2 _web;
        private readonly TextBox _txtCall;
        private readonly Label _lblStatus;
        private bool _ready;
        private string _pending;
        private string _current = "";
        private DateTime _currentAt = DateTime.MinValue;

        public QrzForm(Icon icon)
        {
            Text = Lang.T("Station opzoeken op QRZ.com - ", "Look up station on QRZ.com - ") + AppInfo.Title;
            Size = new Size(1100, 820);
            MinimumSize = new Size(640, 480);
            StartPosition = FormStartPosition.CenterScreen;
            if (icon != null) Icon = icon;
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = new Font("Segoe UI", 9f);

            var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 38, BackColor = Theme.Header, Padding = new Padding(6, 4, 6, 0), WrapContents = false };
            var btnBack = Theme.SmallButton(Lang.T("\u25C0 Terug", "\u25C0 Back"), 74);
            btnBack.Click += (s, e) => { if (_ready && _web.CoreWebView2.CanGoBack) _web.CoreWebView2.GoBack(); };
            bar.Controls.Add(btnBack);
            bar.Controls.Add(new Label { Text = Lang.T("Roepnaam:", "Callsign:"), AutoSize = true, ForeColor = Theme.Dim, Margin = new Padding(10, 8, 4, 0) });
            _txtCall = new TextBox { Width = 120, CharacterCasing = CharacterCasing.Upper, Margin = new Padding(0, 5, 4, 0),
                                     BackColor = Color.FromArgb(20, 22, 28), ForeColor = Color.White, BorderStyle = BorderStyle.FixedSingle };
            _txtCall.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Lookup(_txtCall.Text, true); } };
            bar.Controls.Add(_txtCall);
            var btnFind = Theme.SmallButton(Lang.T("Opzoeken", "Look up"), 80);
            btnFind.Click += (s, e) => Lookup(_txtCall.Text, true);
            bar.Controls.Add(btnFind);
            var btnBrowser = Theme.SmallButton(Lang.T("In browser openen", "Open in browser"), 130);
            btnBrowser.Click += (s, e) =>
            {
                try
                {
                    string url = _ready && _web.CoreWebView2 != null ? _web.CoreWebView2.Source : "https://www.qrz.com/";
                    System.Diagnostics.Process.Start(url);
                }
                catch (Exception) { }
            };
            bar.Controls.Add(btnBrowser);
            _lblStatus = new Label { AutoSize = true, ForeColor = Theme.Dim, Margin = new Padding(12, 8, 0, 0),
                                     Text = Lang.T("Log rechtsboven op de QRZ-pagina in voor alle gegevens; het venster onthoudt je inlog.", "Log in at the top right of the QRZ page for all details; the window remembers your login.") };
            bar.Controls.Add(_lblStatus);

            _web = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.White };
            Controls.Add(_web);
            Controls.Add(bar);
            Load += async (s, e) => await InitAsync();
        }

        // DXSummit-spotters zien er soms uit als "PA3JST-#" of "DL1ABC-@": alleen de roepnaam houden
        public static string CleanCall(string call)
        {
            call = (call ?? "").Trim().ToUpperInvariant();
            int dash = call.IndexOf('-');
            if (dash > 0) call = call.Substring(0, dash);
            var sb = new StringBuilder();
            foreach (char c in call) if ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '/') sb.Append(c);
            return sb.ToString().Trim('/');
        }

        public void Lookup(string call, bool force)
        {
            call = CleanCall(call);
            if (call.Length < 3) return;
            // een dubbelklik op de roepnaam geeft twee klikken: niet twee keer laden
            if (!force && call == _current && (DateTime.Now - _currentAt).TotalSeconds < 3) return;
            _current = call; _currentAt = DateTime.Now;
            _txtCall.Text = call;
            Text = call + Lang.T(" op QRZ.com - ", " on QRZ.com - ") + AppInfo.Title;
            string url = "https://www.qrz.com/db/" + Uri.EscapeDataString(call);
            if (_ready) _web.CoreWebView2.Navigate(url);
            else _pending = url;
        }

        private async Task InitAsync()
        {
            try
            {
                var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(Util.DataDir, "WebView2-qrz"));
                await _web.EnsureCoreWebView2Async(env);
                _web.CoreWebView2.Settings.IsStatusBarEnabled = true;
                // links die een nieuw venster willen openen, gewoon in dit venster tonen
                _web.CoreWebView2.NewWindowRequested += (s, e) =>
                {
                    e.Handled = true;
                    try { _web.CoreWebView2.Navigate(e.Uri); } catch (Exception) { }
                };
                _web.CoreWebView2.NavigationCompleted += (s, e) =>
                {
                    if (!e.IsSuccess)
                        _lblStatus.Text = Lang.T("QRZ.com is niet bereikbaar (", "QRZ.com cannot be reached (") + e.WebErrorStatus + Lang.T("). Controleer de internetverbinding.", "). Check the internet connection.");
                };
                _ready = true;
                _web.CoreWebView2.Navigate(_pending ?? "https://www.qrz.com/");
                _pending = null;
            }
            catch (Exception ex)
            {
                _lblStatus.Text = Lang.T("Venster kon niet starten: ", "Window could not be started: ") + ex.Message;
            }
        }
    }

    // ======================================================================
    // Afstand in km: plaats van de gebruiker, rekenwerk en wereldbol
    // ======================================================================
    internal static class Geo
    {
        private const double Rad = Math.PI / 180.0;

        public static double DistanceKm(double lat1, double lon1, double lat2, double lon2)
        {
            double a = Math.Pow(Math.Sin((lat2 - lat1) * Rad / 2), 2) +
                       Math.Cos(lat1 * Rad) * Math.Cos(lat2 * Rad) * Math.Pow(Math.Sin((lon2 - lon1) * Rad / 2), 2);
            return 6371.0 * 2 * Math.Asin(Math.Min(1.0, Math.Sqrt(a)));
        }

        // Richting (graden vanaf het noorden) van punt 1 naar punt 2
        public static double Bearing(double lat1, double lon1, double lat2, double lon2)
        {
            double d = (lon2 - lon1) * Rad;
            double y = Math.Sin(d) * Math.Cos(lat2 * Rad);
            double x = Math.Cos(lat1 * Rad) * Math.Sin(lat2 * Rad) - Math.Sin(lat1 * Rad) * Math.Cos(lat2 * Rad) * Math.Cos(d);
            return (Math.Atan2(y, x) / Rad + 360.0) % 360.0;
        }

        public static string Compass(double deg)
        {
            string[] nl = { "noord", "noordoost", "oost", "zuidoost", "zuid", "zuidwest", "west", "noordwest" };
            string[] en = { "north", "north-east", "east", "south-east", "south", "south-west", "west", "north-west" };
            int i = (int)Math.Round(deg / 45.0) % 8;
            return Lang.T(nl[i], en[i]);
        }

        // Punt op de kortste weg (grootcirkel) tussen 1 en 2; f loopt van 0 tot 1
        public static void Between(double lat1, double lon1, double lat2, double lon2, double f, out double lat, out double lon)
        {
            double d = DistanceKm(lat1, lon1, lat2, lon2) / 6371.0;
            if (d < 1e-6 || Math.PI - d < 1e-6) { lat = f < 0.5 ? lat1 : lat2; lon = f < 0.5 ? lon1 : lon2; return; }
            double a = Math.Sin((1 - f) * d) / Math.Sin(d), b = Math.Sin(f * d) / Math.Sin(d);
            double x = a * Math.Cos(lat1 * Rad) * Math.Cos(lon1 * Rad) + b * Math.Cos(lat2 * Rad) * Math.Cos(lon2 * Rad);
            double y = a * Math.Cos(lat1 * Rad) * Math.Sin(lon1 * Rad) + b * Math.Cos(lat2 * Rad) * Math.Sin(lon2 * Rad);
            double z = a * Math.Sin(lat1 * Rad) + b * Math.Sin(lat2 * Rad);
            lat = Math.Atan2(z, Math.Sqrt(x * x + y * y)) / Rad;
            lon = Math.Atan2(y, x) / Rad;
        }

        // Locator (JO32 of JO32kf) naar het midden van dat vak
        public static bool ParseLocator(string text, out double lat, out double lon)
        {
            lat = 0; lon = 0;
            string s = (text ?? "").Trim().ToUpperInvariant();
            if (s.Length != 4 && s.Length != 6) return false;
            if (s[0] < 'A' || s[0] > 'R' || s[1] < 'A' || s[1] > 'R') return false;
            if (s[2] < '0' || s[2] > '9' || s[3] < '0' || s[3] > '9') return false;
            lon = (s[0] - 'A') * 20 - 180 + (s[2] - '0') * 2;
            lat = (s[1] - 'A') * 10 - 90 + (s[3] - '0');
            if (s.Length == 4) { lon += 1; lat += 0.5; return true; }
            if (s[4] < 'A' || s[4] > 'X' || s[5] < 'A' || s[5] > 'X') return false;
            lon += (s[4] - 'A') / 12.0 + 1 / 24.0;
            lat += (s[5] - 'A') / 24.0 + 1 / 48.0;
            return true;
        }

        public static string ToLocator(double lat, double lon)
        {
            double x = Math.Max(0, Math.Min(359.9999, lon + 180)), y = Math.Max(0, Math.Min(179.9999, lat + 90));
            int a = (int)(x / 20), b = (int)(y / 10);
            int c = (int)((x - a * 20) / 2), d = (int)(y - b * 10);
            int e = (int)((x - a * 20 - c * 2) * 12), f = (int)((y - b * 10 - d) * 24);
            return "" + (char)('A' + a) + (char)('A' + b) + (char)('0' + c) + (char)('0' + d) +
                   (char)('a' + Math.Min(23, e)) + (char)('a' + Math.Min(23, f));
        }

        // De plaats van een station is een schatting per land of regio: afronden op 10 km
        public static string KmText(double km)
        {
            if (km < 100) return Lang.T("minder dan 100 km", "less than 100 km");
            var ci = CultureInfo.GetCultureInfo(Lang.IsEnglish ? "en-GB" : "nl-NL");
            return Lang.T("ca. ", "approx. ") + (Math.Round(km / 10.0) * 10).ToString("#,0", ci) + " km";
        }
    }

    // Plaats van de gebruiker; staat alleen op deze computer, in plaats.txt ("JO22nc;Utrecht").
    internal static class HomeLocation
    {
        private static string SettingFile { get { return Path.Combine(Util.DataDir, "plaats.txt"); } }
        public static string Locator = "";
        public static string Place = "";
        public static double Lat, Lon;
        public static bool IsSet { get { return Locator.Length > 0; } }

        public static string Text
        {
            get
            {
                if (!IsSet) return Lang.T("nog niet ingevuld", "not set yet");
                return Place.Length > 0 ? Place + " (" + Locator + ")" : Locator;
            }
        }

        static HomeLocation()
        {
            try
            {
                if (!File.Exists(SettingFile)) return;
                string[] p = File.ReadAllText(SettingFile).Trim().Split(new[] { ';' }, 2);
                Apply(p[0], p.Length > 1 ? p[1] : "");
            }
            catch (Exception) { }
        }

        private static bool Apply(string locator, string place)
        {
            double la, lo;
            if (!Geo.ParseLocator(locator, out la, out lo)) return false;
            string s = locator.Trim();
            Locator = s.Substring(0, 4).ToUpperInvariant() + s.Substring(4).ToLowerInvariant();
            Place = (place ?? "").Trim();
            Lat = la; Lon = lo;
            return true;
        }

        public static bool Set(string locator, string place)
        {
            if (!Apply(locator, place)) return false;
            try { Directory.CreateDirectory(Util.DataDir); File.WriteAllText(SettingFile, Locator + ";" + Place); }
            catch (Exception) { }
            return true;
        }
    }

    // Venster: waar ben je? (plaats kiezen of locator invullen)
    public class LocationForm : Form
    {
        // naam|breedte|lengte
        private static readonly string[] Places =
        {
            "Alkmaar (NL)|52.63|4.75", "Almere (NL)|52.37|5.22", "Amersfoort (NL)|52.16|5.39", "Amsterdam (NL)|52.37|4.90",
            "Apeldoorn (NL)|52.21|5.97", "Arnhem (NL)|51.98|5.91", "Assen (NL)|52.99|6.56", "Breda (NL)|51.59|4.78",
            "Den Bosch (NL)|51.69|5.30", "Den Haag (NL)|52.08|4.31", "Den Helder (NL)|52.96|4.76", "Deventer (NL)|52.25|6.16",
            "Doetinchem (NL)|51.97|6.29", "Dordrecht (NL)|51.81|4.67", "Drachten (NL)|53.11|6.10", "Eindhoven (NL)|51.44|5.48",
            "Emmen (NL)|52.79|6.90", "Enschede (NL)|52.22|6.90", "Goes (NL)|51.50|3.89", "Gouda (NL)|52.01|4.71",
            "Groningen (NL)|53.22|6.57", "Haarlem (NL)|52.38|4.64", "Heerenveen (NL)|52.96|5.92", "Heerlen (NL)|50.89|5.98",
            "Hengelo (NL)|52.27|6.79", "Hilversum (NL)|52.22|5.18", "Hoogeveen (NL)|52.73|6.48", "Hoorn (NL)|52.64|5.06",
            "Leeuwarden (NL)|53.20|5.80", "Leiden (NL)|52.16|4.49", "Lelystad (NL)|52.52|5.47", "Maastricht (NL)|50.85|5.69",
            "Meppel (NL)|52.70|6.19", "Middelburg (NL)|51.50|3.61", "Nijmegen (NL)|51.84|5.86", "Roermond (NL)|51.19|5.99",
            "Rotterdam (NL)|51.92|4.48", "Sneek (NL)|53.03|5.66", "Terneuzen (NL)|51.34|3.83", "Texel (NL)|53.06|4.80",
            "Tilburg (NL)|51.56|5.09", "Utrecht (NL)|52.09|5.12", "Venlo (NL)|51.37|6.17", "Zwolle (NL)|52.52|6.09",
            "Antwerpen (BE)|51.22|4.40", "Brugge (BE)|51.21|3.22", "Brussel / Brussels (BE)|50.85|4.35", "Gent (BE)|51.05|3.72",
            "Hasselt (BE)|50.93|5.34", "Li\u00E8ge (BE)|50.63|5.57", "Luxembourg (LU)|49.61|6.13",
            "Berlin (DE)|52.52|13.41", "Bremen (DE)|53.08|8.80", "Dresden (DE)|51.05|13.74", "Frankfurt (DE)|50.11|8.68",
            "Hamburg (DE)|53.55|9.99", "Hannover (DE)|52.37|9.73", "K\u00F6ln (DE)|50.94|6.96", "Leipzig (DE)|51.34|12.37",
            "M\u00FCnchen (DE)|48.14|11.58", "M\u00FCnster (DE)|51.96|7.63", "Stuttgart (DE)|48.78|9.18",
            "Belfast (GB)|54.60|-5.93", "Birmingham (GB)|52.48|-1.90", "Cardiff (GB)|51.48|-3.18", "Edinburgh (GB)|55.95|-3.19",
            "London (GB)|51.51|-0.13", "Manchester (GB)|53.48|-2.24", "Dublin (IE)|53.35|-6.26",
            "Bordeaux (FR)|44.84|-0.58", "Lille (FR)|50.63|3.06", "Lyon (FR)|45.76|4.84", "Marseille (FR)|43.30|5.37",
            "Paris (FR)|48.86|2.35", "Barcelona (ES)|41.39|2.17", "Las Palmas (ES)|28.12|-15.43", "Madrid (ES)|40.42|-3.70",
            "M\u00E1laga (ES)|36.72|-4.42", "Valencia (ES)|39.47|-0.38", "Lisboa (PT)|38.72|-9.14", "Porto (PT)|41.15|-8.61",
            "Milano (IT)|45.46|9.19", "Napoli (IT)|40.85|14.27", "Roma (IT)|41.90|12.50", "Bern (CH)|46.95|7.45",
            "Z\u00FCrich (CH)|47.38|8.54", "Wien (AT)|48.21|16.37", "Innsbruck (AT)|47.27|11.40", "Praha (CZ)|50.08|14.44",
            "Bratislava (SK)|48.15|17.11", "Budapest (HU)|47.50|19.04", "Ljubljana (SI)|46.06|14.51", "Zagreb (HR)|45.81|15.98",
            "Beograd (RS)|44.79|20.45", "Sarajevo (BA)|43.86|18.41", "Bucure\u0219ti (RO)|44.43|26.10", "Sofia (BG)|42.70|23.32",
            "Athens (GR)|37.98|23.73", "Istanbul (TR)|41.01|28.98", "Ankara (TR)|39.93|32.86", "Nicosia (CY)|35.19|33.38",
            "Valletta (MT)|35.90|14.51", "Warszawa (PL)|52.23|21.01", "Gda\u0144sk (PL)|54.35|18.65", "Krak\u00F3w (PL)|50.06|19.94",
            "Kyiv (UA)|50.45|30.52", "Moscow (RU)|55.76|37.62", "Vilnius (LT)|54.69|25.28", "Riga (LV)|56.95|24.11",
            "Tallinn (EE)|59.44|24.75", "Helsinki (FI)|60.17|24.94", "Stockholm (SE)|59.33|18.07", "G\u00F6teborg (SE)|57.71|11.97",
            "Oslo (NO)|59.91|10.75", "Bergen (NO)|60.39|5.32", "K\u00F8benhavn (DK)|55.68|12.57", "Aarhus (DK)|56.16|10.20",
            "Reykjav\u00EDk (IS)|64.15|-21.94", "T\u00F3rshavn (FO)|62.01|-6.77",
            "New York (US)|40.71|-74.01", "Chicago (US)|41.88|-87.63", "Dallas (US)|32.78|-96.80", "Denver (US)|39.74|-104.99",
            "Los Angeles (US)|34.05|-118.24", "Miami (US)|25.76|-80.19", "Seattle (US)|47.61|-122.33", "Honolulu (US)|21.31|-157.86",
            "Toronto (CA)|43.65|-79.38", "Vancouver (CA)|49.28|-123.12", "Mexico City (MX)|19.43|-99.13",
            "Willemstad (CW)|12.11|-68.93", "Oranjestad (AW)|12.52|-70.03", "Kralendijk (BQ)|12.15|-68.27", "Paramaribo (SR)|5.85|-55.20",
            "Bogot\u00E1 (CO)|4.71|-74.07", "Lima (PE)|-12.05|-77.04", "Santiago (CL)|-33.45|-70.67",
            "Buenos Aires (AR)|-34.60|-58.38", "S\u00E3o Paulo (BR)|-23.55|-46.63", "Rio de Janeiro (BR)|-22.91|-43.17",
            "Casablanca (MA)|33.57|-7.59", "Cairo (EG)|30.04|31.24", "Nairobi (KE)|-1.29|36.82", "Lagos (NG)|6.52|3.38",
            "Cape Town (ZA)|-33.92|18.42", "Johannesburg (ZA)|-26.20|28.05", "Tel Aviv (IL)|32.09|34.78", "Dubai (AE)|25.20|55.27",
            "Mumbai (IN)|19.08|72.88", "New Delhi (IN)|28.61|77.21", "Bangkok (TH)|13.76|100.50", "Singapore (SG)|1.35|103.82",
            "Jakarta (ID)|-6.21|106.85", "Manila (PH)|14.60|120.98", "Hong Kong (HK)|22.32|114.17", "Beijing (CN)|39.90|116.41",
            "Shanghai (CN)|31.23|121.47", "Seoul (KR)|37.57|126.98", "Tokyo (JP)|35.68|139.69", "Osaka (JP)|34.69|135.50",
            "Perth (AU)|-31.95|115.86", "Melbourne (AU)|-37.81|144.96", "Sydney (AU)|-33.87|151.21", "Brisbane (AU)|-27.47|153.03",
            "Auckland (NZ)|-36.85|174.76", "Wellington (NZ)|-41.29|174.78",
        };

        private class PlaceItem
        {
            public string Name;
            public string Locator;
            public override string ToString() { return Name; }
        }

        private readonly ComboBox _cmbPlace;
        private readonly TextBox _txtLoc;
        private readonly Label _lblMsg;
        private bool _filling;

        public LocationForm(Icon icon)
        {
            Text = Lang.T("Waar ben je? - ", "Where are you? - ") + AppInfo.Name;
            if (icon != null) Icon = icon;
            ClientSize = new Size(420, 262);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.Bg; ForeColor = Theme.Text;
            Font = new Font("Segoe UI", 9f);

            Controls.Add(new Label { Left = 16, Top = 12, Width = 390, Height = 38,
                Text = Lang.T("Kies de plaats waar je bent, of een stad in de buurt. Daarmee rekent het programma de afstand tot een station uit.",
                              "Choose the place where you are, or a city nearby. The program uses it to work out the distance to a station.") });
            Controls.Add(new Label { Left = 16, Top = 60, Width = 110, Height = 20, Text = Lang.T("Plaats:", "Place:") });
            _cmbPlace = new ComboBox { Left = 130, Top = 57, Width = 270, DropDownStyle = ComboBoxStyle.DropDownList, MaxDropDownItems = 20 };
            var items = new List<PlaceItem>();
            foreach (string p in Places)
            {
                string[] f = p.Split('|');
                items.Add(new PlaceItem { Name = f[0], Locator = Geo.ToLocator(double.Parse(f[1], Util.Inv), double.Parse(f[2], Util.Inv)) });
            }
            // de eigen taalgroep bovenaan: in het Nederlands eerst Nederland en Belgie, daarna de rest
            Func<PlaceItem, int> rank = x => Lang.IsEnglish ? 0 : (x.Name.EndsWith("(NL)") ? 0 : (x.Name.EndsWith("(BE)") ? 1 : 2));
            foreach (var it in items.OrderBy(rank).ThenBy(x => x.Name, StringComparer.CurrentCulture)) _cmbPlace.Items.Add(it);
            Controls.Add(_cmbPlace);

            Controls.Add(new Label { Left = 16, Top = 96, Width = 110, Height = 20, Text = Lang.T("Of je locator:", "Or your locator:") });
            _txtLoc = new TextBox { Left = 130, Top = 93, Width = 90, MaxLength = 6 };
            Controls.Add(_txtLoc);
            Controls.Add(new Label { Left = 228, Top = 96, Width = 180, Height = 20, ForeColor = Theme.Dim, Text = Lang.T("bijv. JO32 of JO32kf", "e.g. JO32 or JO32kf") });

            _lblMsg = new Label { Left = 16, Top = 126, Width = 390, Height = 36, ForeColor = Color.FromArgb(255, 170, 90) };
            Controls.Add(_lblMsg);
            Controls.Add(new Label { Left = 16, Top = 166, Width = 390, Height = 36, ForeColor = Theme.Dim,
                Text = Lang.T("Je plaats blijft op deze computer en wordt nergens naartoe gestuurd. Wijzigen kan altijd in het tabblad Opties.",
                              "Your place stays on this computer and is not sent anywhere. You can change it at any time in the Options tab.") });

            var ok = Theme.SmallButton(Lang.T("Opslaan", "Save"), 100);
            ok.SetBounds(192, 218, 100, 28);
            ok.Click += (s, e) => Save();
            var cancel = Theme.SmallButton(Lang.T("Annuleren", "Cancel"), 100);
            cancel.SetBounds(300, 218, 100, 28);
            cancel.DialogResult = DialogResult.Cancel;
            Controls.Add(ok); Controls.Add(cancel);
            AcceptButton = ok; CancelButton = cancel;

            _filling = true;
            if (HomeLocation.IsSet)
            {
                _txtLoc.Text = HomeLocation.Locator;
                for (int i = 0; i < _cmbPlace.Items.Count; i++)
                    if (((PlaceItem)_cmbPlace.Items[i]).Name == HomeLocation.Place) _cmbPlace.SelectedIndex = i;
            }
            _filling = false;
            _cmbPlace.SelectedIndexChanged += (s, e) =>
            {
                var it = _cmbPlace.SelectedItem as PlaceItem;
                if (_filling || it == null) return;
                _filling = true; _txtLoc.Text = it.Locator; _filling = false;
                _lblMsg.Text = "";
            };
            _txtLoc.TextChanged += (s, e) =>
            {
                if (_filling) return;
                _filling = true; _cmbPlace.SelectedIndex = -1; _filling = false;   // zelf een locator getypt
                _lblMsg.Text = "";
            };
        }

        private void Save()
        {
            var it = _cmbPlace.SelectedItem as PlaceItem;
            if (it == null && _txtLoc.Text.Trim().Length == 0)
            {
                _lblMsg.Text = Lang.T("Kies eerst een plaats of vul je locator in.", "First choose a place or enter your locator.");
                return;
            }
            if (!HomeLocation.Set(_txtLoc.Text, it != null ? it.Name : ""))
            {
                _lblMsg.Text = Lang.T("Dit is geen geldige locator. Een locator heeft 4 of 6 tekens, bijvoorbeeld JO32 of JO32kf.",
                                      "This is not a valid locator. A locator has 4 or 6 characters, for example JO32 or JO32kf.");
                _txtLoc.Focus();
                return;
            }
            DialogResult = DialogResult.OK;
        }
    }

    // Wereldbol: slepen = draaien, muiswiel = in- en uitzoomen
    internal class EarthView : Control
    {
        private const double Rad = Math.PI / 180.0;
        private const int TexW = 2048, TexH = 1024;
        private static byte[] _land;                 // landkaart: 0 = water, 255 = land
        private static List<PointF[]> _shapes;       // kustlijnen en grenzen (x = lengte, y = breedte)
        private Bitmap _globe;
        private bool _dirty = true;
        private double _lat0 = 30, _lon0 = 5, _zoom = 1;
        private Point _dragFrom;
        private double _dragLat, _dragLon;
        private bool _drag;
        private bool _hasRoute, _hasRx;
        private double _lat1, _lon1, _lat2, _lon2, _latR, _lonR;
        private string _name1 = "", _name2 = "", _nameR = "";

        public EarthView()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            BackColor = Color.FromArgb(14, 16, 22);
            Cursor = Cursors.SizeAll;
        }

        public void SetRoute(double lat1, double lon1, string name1, double lat2, double lon2, string name2)
        {
            _lat1 = lat1; _lon1 = lon1; _name1 = name1;
            _lat2 = lat2; _lon2 = lon2; _name2 = name2;
            _hasRoute = true;
            ResetView();
        }

        public void SetReceiver(bool show, double lat, double lon, string name)
        {
            _hasRx = show; _latR = lat; _lonR = lon; _nameR = name;
            Invalidate();
        }

        // Beide punten in beeld, met het midden van de route voorop
        public void ResetView()
        {
            if (!_hasRoute) return;
            Geo.Between(_lat1, _lon1, _lat2, _lon2, 0.5, out _lat0, out _lon0);
            _zoom = 1;
            _dirty = true;
            Invalidate();
        }

        private double Radius { get { return Math.Max(20, Math.Min(Width, Height) / 2.0 - 12) * _zoom; } }

        private static void LoadMap()
        {
            if (_land != null) return;
            var shapes = Decode(WorldMap.Land);
            var lakes = Decode(WorldMap.Lakes);
            var tex = new byte[TexW * TexH];
            using (var bmp = new Bitmap(TexW, TexH, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.Black);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    using (var pen = new Pen(Color.White, 1f))   // dicht de naden tussen buurlanden
                        foreach (var p in shapes) { var q = ToTexture(p); g.FillPolygon(Brushes.White, q); g.DrawPolygon(pen, q); }
                    foreach (var p in lakes) g.FillPolygon(Brushes.Black, ToTexture(p));
                }
                var data = bmp.LockBits(new Rectangle(0, 0, TexW, TexH), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                var row = new int[TexW];
                for (int y = 0; y < TexH; y++)
                {
                    Marshal.Copy(new IntPtr(data.Scan0.ToInt64() + (long)y * data.Stride), row, 0, TexW);
                    for (int x = 0; x < TexW; x++) tex[y * TexW + x] = (byte)(row[x] & 255);
                }
                bmp.UnlockBits(data);
            }
            shapes.AddRange(lakes);
            _shapes = shapes;
            _land = tex;
        }

        private static PointF[] ToTexture(PointF[] p)
        {
            var q = new PointF[p.Length];
            for (int i = 0; i < p.Length; i++) q[i] = new PointF((p[i].X + 180f) / 360f * TexW, (90f - p[i].Y) / 180f * TexH);
            return q;
        }

        // Vormen staan als verschillen in tienden van graden, 5 bits per teken; een punt scheidt de vormen
        private static List<PointF[]> Decode(string text)
        {
            const string abc = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz-_";
            var map = new int[128];
            for (int i = 0; i < abc.Length; i++) map[abc[i]] = i;
            var list = new List<PointF[]>();
            foreach (string s in text.Split('.'))
            {
                var pts = new List<PointF>();
                int x = 0, y = 0, n = 0, shift = 0;
                bool isX = true;
                foreach (char c in s)
                {
                    int d = map[c];
                    n |= (d & 31) << shift; shift += 5;
                    if ((d & 32) != 0) continue;
                    int v = (n & 1) != 0 ? -((n + 1) >> 1) : n >> 1;
                    n = 0; shift = 0;
                    if (isX) x += v;
                    else { y += v; pts.Add(new PointF(x / 10f, y / 10f)); }
                    isX = !isX;
                }
                if (pts.Count > 2) list.Add(pts.ToArray());
            }
            return list;
        }

        private bool Project(double lat, double lon, out PointF p)
        {
            double sa = Math.Sin(lat * Rad), ca = Math.Cos(lat * Rad), d = (lon - _lon0) * Rad;
            double s0 = Math.Sin(_lat0 * Rad), c0 = Math.Cos(_lat0 * Rad), cd = Math.Cos(d), r = Radius;
            p = new PointF((float)(Width / 2.0 + r * ca * Math.Sin(d)), (float)(Height / 2.0 - r * (c0 * sa - s0 * ca * cd)));
            return s0 * sa + c0 * ca * cd > 0;
        }

        private void RenderGlobe()
        {
            LoadMap();
            int w = Width, h = Height;
            if (_globe == null || _globe.Width != w || _globe.Height != h)
            {
                if (_globe != null) _globe.Dispose();
                _globe = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            }
            double r = Radius, s0 = Math.Sin(_lat0 * Rad), c0 = Math.Cos(_lat0 * Rad);
            int bg = BackColor.ToArgb();
            var row = new int[w];
            var data = _globe.LockBits(new Rectangle(0, 0, w, h), System.Drawing.Imaging.ImageLockMode.WriteOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            for (int py = 0; py < h; py++)
            {
                double y = (h / 2.0 - py - 0.5) / r;
                for (int px = 0; px < w; px++)
                {
                    double x = (px + 0.5 - w / 2.0) / r, rr = x * x + y * y;
                    if (rr >= 1) { row[px] = bg; continue; }
                    double z = Math.Sqrt(1 - rr);
                    double lat = Math.Asin(Math.Max(-1, Math.Min(1, z * s0 + y * c0)));
                    double lon = _lon0 * Rad + Math.Atan2(x, z * c0 - y * s0);
                    double u = (lon / (2 * Math.PI) + 0.5) * TexW - 0.5, v = (0.5 - lat / Math.PI) * TexH - 0.5;
                    int iu = (int)Math.Floor(u), iv = (int)Math.Floor(v);
                    double fu = u - iu, fv = v - iv;
                    int u0 = iu & (TexW - 1), u1 = (iu + 1) & (TexW - 1);
                    int v0 = Math.Max(0, Math.Min(TexH - 1, iv)) * TexW, v1 = Math.Max(0, Math.Min(TexH - 1, iv + 1)) * TexW;
                    double m = ((_land[v0 + u0] * (1 - fu) + _land[v0 + u1] * fu) * (1 - fv) +
                                (_land[v1 + u0] * (1 - fu) + _land[v1 + u1] * fu) * fv) / 255.0;
                    // licht van linksboven, donkerder naar de rand
                    double li = 0.45 + 0.6 * Math.Max(0, -0.35 * x + 0.4 * y + 0.85 * z);
                    double edge = Math.Min(1, (1 - Math.Sqrt(rr)) * r);
                    int cr = Mix(26 + (92 - 26) * m, li, edge, BackColor.R);
                    int cg = Mix(66 + (140 - 66) * m, li, edge, BackColor.G);
                    int cb = Mix(120 + (84 - 120) * m, li, edge, BackColor.B);
                    row[px] = unchecked((int)0xFF000000) | (cr << 16) | (cg << 8) | cb;
                }
                Marshal.Copy(row, 0, new IntPtr(data.Scan0.ToInt64() + (long)py * data.Stride), w);
            }
            _globe.UnlockBits(data);
            using (var g = Graphics.FromImage(_globe))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var grid = new Pen(Color.FromArgb(28, 255, 255, 255), 1f))
                {
                    for (int lon = -180; lon < 180; lon += 30) DrawPath(g, grid, 61, i => new PointF(lon, -90 + i * 3));
                    for (int lat = -60; lat <= 60; lat += 30) DrawPath(g, grid, 121, i => new PointF(-180 + i * 3, lat));
                }
                using (var coast = new Pen(Color.FromArgb(120, 18, 30, 34), 1f))
                    foreach (var s in _shapes) { var sh = s; DrawPath(g, coast, sh.Length + 1, i => sh[i % sh.Length]); }
            }
            _dirty = false;
        }

        private static int Mix(double c, double light, double edge, int back)
        {
            return Math.Max(0, Math.Min(255, (int)(Math.Min(255, c * light) * edge + back * (1 - edge))));
        }

        // Tekent alleen het deel dat aan de voorkant van de bol ligt
        private void DrawPath(Graphics g, Pen pen, int count, Func<int, PointF> at)
        {
            var run = new List<PointF>();
            var prev = new PointF();
            for (int i = 0; i < count; i++)
            {
                PointF ll = at(i), p;
                bool front = Project(ll.Y, ll.X, out p);
                // de knip in de kaart op 180 graden en bij de zuidpool is geen kustlijn
                bool seam = i > 0 && ((Math.Abs(ll.X) > 179.9 && Math.Abs(prev.X) > 179.9 && count != 61) || (ll.Y < -89.9 && prev.Y < -89.9));
                if (!front || seam)
                {
                    if (run.Count > 1) g.DrawLines(pen, run.ToArray());
                    run.Clear();
                }
                if (front) run.Add(p);
                prev = ll;
            }
            if (run.Count > 1) g.DrawLines(pen, run.ToArray());
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width < 40 || Height < 40) return;
            var g = e.Graphics;
            if (_dirty || _globe == null || _globe.Width != Width || _globe.Height != Height) RenderGlobe();
            g.DrawImageUnscaled(_globe, 0, 0);
            if (!_hasRoute) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            Func<int, PointF> route = i =>
            {
                double la, lo;
                Geo.Between(_lat1, _lon1, _lat2, _lon2, i / 100.0, out la, out lo);
                return new PointF((float)lo, (float)la);
            };
            using (var glow = new Pen(Color.FromArgb(70, 255, 190, 60), 7f)) DrawPath(g, glow, 101, route);
            using (var line = new Pen(Color.FromArgb(255, 205, 80), 2.5f)) DrawPath(g, line, 101, route);

            PointF p1, p2, pr;
            bool f1 = Project(_lat1, _lon1, out p1), f2 = Project(_lat2, _lon2, out p2);
            bool leftIs1 = p1.X <= p2.X;
            if (_hasRx && Project(_latR, _lonR, out pr) && Far(pr, p1, 14) && Far(pr, p2, 14))
            {
                bool free = Far(pr, p1, 46) && Far(pr, p2, 46);
                Dot(g, pr, 4, Color.FromArgb(190, 200, 215));
                if (free) DrawTag(g, pr, _nameR, Color.FromArgb(205, 212, 225), pr.X < Width / 2f);
            }
            if (f1) { Dot(g, p1, 6, Color.FromArgb(90, 220, 130)); DrawTag(g, p1, _name1, Color.FromArgb(150, 240, 175), leftIs1); }
            if (f2) { Dot(g, p2, 6, Color.FromArgb(255, 110, 90)); DrawTag(g, p2, _name2, Color.FromArgb(255, 190, 175), !leftIs1); }
        }

        private static bool Far(PointF a, PointF b, float d)
        {
            return (a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y) > d * d;
        }

        private static void Dot(Graphics g, PointF p, float r, Color c)
        {
            using (var b = new SolidBrush(c)) g.FillEllipse(b, p.X - r, p.Y - r, 2 * r, 2 * r);
            using (var pen = new Pen(Color.FromArgb(20, 22, 28), 1.5f)) g.DrawEllipse(pen, p.X - r, p.Y - r, 2 * r, 2 * r);
        }

        private void DrawTag(Graphics g, PointF p, string text, Color c, bool left)
        {
            using (var f = new Font("Segoe UI", 9.5f, FontStyle.Bold))
            {
                var sz = g.MeasureString(text, f);
                float x = left ? p.X - sz.Width - 14 : p.X + 12;
                x = Math.Max(4, Math.Min(Width - sz.Width - 6, x));
                float y = Math.Max(4, Math.Min(Height - sz.Height - 4, p.Y - sz.Height / 2));
                using (var b = new SolidBrush(Color.FromArgb(190, 16, 19, 26))) g.FillRectangle(b, x - 1, y - 1, sz.Width + 2, sz.Height + 2);
                using (var b = new SolidBrush(c)) g.DrawString(text, f, b, x, y);
            }
        }

        protected override void OnResize(EventArgs e) { _dirty = true; base.OnResize(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            if (e.Button == MouseButtons.Left) { _drag = true; _dragFrom = e.Location; _dragLat = _lat0; _dragLon = _lon0; }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_drag)
            {
                double k = 1 / Radius / Rad;
                _lat0 = Math.Max(-90, Math.Min(90, _dragLat + (e.Y - _dragFrom.Y) * k));
                _lon0 = _dragLon - (e.X - _dragFrom.X) * k / Math.Max(0.3, Math.Cos(_lat0 * Rad));
                _dirty = true; Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e) { _drag = false; base.OnMouseUp(e); }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            _zoom = Math.Max(1.0, Math.Min(6.0, _zoom * (e.Delta > 0 ? 1.2 : 1 / 1.2)));
            _dirty = true; Invalidate();
            base.OnMouseWheel(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _globe != null) { _globe.Dispose(); _globe = null; }
            base.Dispose(disposing);
        }
    }

    // Venster: afstand tot een station, met wereldbol
    public class DistanceForm : Form
    {
        private readonly Label _lblCall, _lblKm, _lblMore, _lblHome;
        private readonly EarthView _earth;
        private string _call = "", _country = "", _rxName = "";
        private double _lat, _lon, _rxLat, _rxLon;
        private bool _hasRx;

        public event EventHandler HomeChanged;

        public DistanceForm(Icon icon)
        {
            Text = Lang.T("Afstand - ", "Distance - ") + AppInfo.Title;
            if (icon != null) Icon = icon;
            ClientSize = new Size(560, 700);
            MinimumSize = new Size(440, 480);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Bg; ForeColor = Theme.Text;
            Font = new Font("Segoe UI", 9f);
            KeyPreview = true;
            KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) Close(); };

            var top = new Panel { Dock = DockStyle.Top, Height = 118, BackColor = Theme.Header };
            _lblCall = new Label { Left = 14, Top = 8, Width = 530, Height = 24, AutoEllipsis = true, ForeColor = Theme.Title, Font = new Font("Segoe UI", 11.5f, FontStyle.Bold), Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right };
            _lblKm = new Label { Left = 12, Top = 32, Width = 530, Height = 40, ForeColor = Color.White, Font = new Font("Segoe UI", 20f, FontStyle.Bold), Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right };
            _lblMore = new Label { Left = 14, Top = 74, Width = 530, Height = 40, ForeColor = Theme.Text, Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right };
            top.Size = new Size(560, 118);
            top.Controls.Add(_lblCall); top.Controls.Add(_lblKm); top.Controls.Add(_lblMore);

            var bottom = new Panel { Dock = DockStyle.Bottom, Size = new Size(560, 82), BackColor = Theme.Header };
            _lblHome = new Label { Left = 14, Top = 10, Width = 300, Height = 20, AutoEllipsis = true, Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right };
            var btnHome = Theme.SmallButton(Lang.T("Plaats wijzigen", "Change place"), 116);
            btnHome.SetBounds(322, 6, 116, 26);
            btnHome.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnHome.Click += (s, e) => ChangeHome();
            var btnReset = Theme.SmallButton(Lang.T("Beeld terug", "Reset view"), 104);
            btnReset.SetBounds(444, 6, 104, 26);
            btnReset.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnReset.Click += (s, e) => _earth.ResetView();
            bottom.Controls.Add(_lblHome); bottom.Controls.Add(btnHome); bottom.Controls.Add(btnReset);
            bottom.Controls.Add(new Label { Left = 14, Top = 38, Width = 534, Height = 38, ForeColor = Theme.Dim, Font = new Font("Segoe UI", 8f), Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right,
                Text = Lang.T("Hemelsbreed. De plaats van het station is een schatting per land of regio.\nSleep om de wereldbol te draaien, muiswiel om te zoomen.",
                              "As the crow flies. The station's place is an estimate per country or region.\nDrag to turn the globe, use the mouse wheel to zoom.") });

            _earth = new EarthView { Dock = DockStyle.Fill };
            Controls.Add(_earth);
            Controls.Add(top);
            Controls.Add(bottom);
        }

        public void ShowStation(string call, string country, double lat, double lon, bool hasRx, double rxLat, double rxLon, string rxName)
        {
            _call = call; _country = country ?? ""; _lat = lat; _lon = lon;
            _hasRx = hasRx; _rxLat = rxLat; _rxLon = rxLon; _rxName = rxName;
            Fill();
        }

        private void Fill()
        {
            Text = Lang.T("Afstand tot ", "Distance to ") + _call + " - " + AppInfo.Title;
            _lblCall.Text = _call + (_country.Length > 0 ? "  -  " + _country : "");
            _lblKm.Text = Geo.KmText(Geo.DistanceKm(HomeLocation.Lat, HomeLocation.Lon, _lat, _lon));
            double b = Geo.Bearing(HomeLocation.Lat, HomeLocation.Lon, _lat, _lon);
            string more = Lang.T("van jouw plaats, richting ", "from your place, direction ") + Geo.Compass(b) +
                          " (" + ((int)Math.Round(b) % 360).ToString(Util.Inv) + "\u00B0)";
            if (_hasRx) more += "\n" + Geo.KmText(Geo.DistanceKm(_rxLat, _rxLon, _lat, _lon)) + Lang.T(" van de ontvanger (", " from the receiver (") + _rxName + ")";
            _lblMore.Text = more;
            _lblHome.Text = Lang.T("Jouw plaats: ", "Your place: ") + HomeLocation.Text;
            _earth.SetReceiver(_hasRx, _rxLat, _rxLon, _rxName);
            _earth.SetRoute(HomeLocation.Lat, HomeLocation.Lon, Lang.T("Jij", "You"), _lat, _lon, _call);
        }

        private void ChangeHome()
        {
            using (var f = new LocationForm(Icon))
                if (f.ShowDialog(this) != DialogResult.OK) return;
            Fill();
            if (HomeChanged != null) HomeChanged(this, EventArgs.Empty);
        }
    }

    // Vereenvoudigde wereldkaart, gemaakt van Natural Earth 1:110m (publiek domein)
    internal static class WorldMap
    {
        public const string Lakes =
            "qY2WX112UKMM2A64803J9L34774003JBN5RFH0D4U6.xz1sX1K88HOd14D959Md1Y1.xd2uc1LGs1FW2MM5J5N3j1NX13L0b1A12W13.jn1YRD0CAW148164A049D5V2.zp1gQA1OCI0E4I2HBZ1DD" +
            "3N6._t1WUSIW13CDM115853781375236b15PA8An1HB6J3SK.cL2470FFH6593D093584Y1AAK8.qIec1MCW1D895105H0357004BE.in1cT41F5t1414139115913JDC6C6024G8y138124.eJh55" +
            "228563ABA5G485A4W18H19414H55GD2BCN.YMz876357I5O6A0Q7C26A92L673H4P40.u8Wb115B5F106MA.jo1uG300641.Xr1-672961860.cNk71244600731.hh1XAB826I96931.Z-1cX1J43" +
            "464144640356039E1.gM-c1EJ55D194E0LG388116A784HAC1.Zc2wP07943A.pf2if157V105X19AA30T7B4GEn16i3G21F7q12.na2ya1R714g1Gq15.r_1ea1817DPH2821863CEA.do1mSCF55" +
            "F29E2D990FB55K52F916C80IVCM4984425Y27.jr1uSE1DL18759F076D0BBBB37C1K8QAGHD12KK";
        public const string Land =
            "mm3XA09P718.gl3zA64651BD1921A86.hm3_93B0A.cLJi2f12BSJ9N2BC53X1EV83FBL7B055J1N6D15QBGH4f1I9OBC5e1A0KM5K620C7C.j5gH0Z1X202n1J1394Tj205528i1248886SSMAO62" +
            "6GY1064C00C.ti2qUt1SZ18BI2CNA3GNE0AAA0CX1EX1a1TIBAd1HTMJ6J00y5w2Fg1EU1-1EE7E46AE1W1HSE2FO486O1k2Fm11Q9R9a13e26KBMAJ8C8e12c1FM2Y19-143CI4W170HCGG0AKj1K" +
            "2MOEQ1K9SLH9c131JSGOD5DIDMEEI2Mw13Q929FBE919b1DR1L6TZ1NDR1F71BL3PFJL7F1NU1IX1S4c17Y1Hk1Ds131F6JELUJG6AM9UDCW18MECE1EDINEOM9I5UE6s17I4g1H67a100H6NI3GBS" +
            "CKMC8W2X27Di1LW15E58FE3852NRDX15NHX11h14n11FDP7p1j1G4Y1Qe1GU2I9HBCb1Q9Y14KM2DC7NB_1JNFD21Ia1Gr13DC0S76D354FDDND315Z20VJ57b10916Bh2N78KU9Y1JA247238915A" +
            "b2SH5T6F3r1C523C7007.lq1Yd1E8S003N9D0.xn1mj1LA2882k11a1B05.bo1wc18680437B72.lw1yk1B7R2N4AAS4.pw1km1l1234e10E3.ly1en1O735T3F49808.Zt1mk1p289MJ8f12L888e" +
            "11M5e10I755O5C3u11W14g20K767D3R5P4.nb2ym1S355b15R6G8.hb2en1Q3t1304K4.tY1YW1NTE8C555I586K75DE4AN9F71D44G34NHB0EAJ4x1016C874GCKW1ECG6A0.jq1se1k1B09G2E7H" +
            "5T6B8l1J7AP1GAAY1E049A4.dn1ej1K6e2H29c16KDm17I7IHZ19m1BU5UHU05DX1NN8VKP11Bu1PCJ5Dh2Ko1R27r18f1CNA66v1K05v13H8EEk24568AOKBGTAf16E4LEH0F895Z13d26h28F8K8" +
            "R05KGIK8q16FBGDIGq1AY1L1B.Xx1gk1m23THN3LFL2BG0AAA.vi2ol1i2Sw121DF7t17V3.zo2uX1K25LGF70B8HG1A06.zX2on1-29MHV2V6j12K6N4.bj2gU91X1858H616L45A06q19IFK7.zh" +
            "2mk1k23g1Df2JPD07p1998j1Ce1a1JC.hZ2il1c1449B9Z23n17T036g1Av23R4SKI6u17a1BY10RII8M1.nY2sj1M7IX1c2J17V1C755d28x17r25BAP6H1NGi14S0Q4d14b2198k18V0X16UMs1C" +
            "K397k16Q9OAI7GHA8DKI2.t-1kj1LEM8O3a1465J9W173HX17H2D6n1G06.pY2Wk1Q0G3HBTE.nz1-l1G70B9DV1L40AV01EM0U6S0._x1io1E6K274k12QBY27GBO7R5Z1Dj20LA26G6b10L6BA.d" +
            "v1cp1y28U8O1M5GC-14e20w12i43m2713p3Hi10l2HX1Fr17x11S1D3G9H5V597R543Y1003r1Bp16v13Z241Aa149EE2q19PEX14G8a1466R87Cc23W18p30Z18d1E._k1ag1D5L03A8AI4G5.by1" +
            "kh1E7D5P6F1R8W1E.fe1cVW13M703Z16._d1iT67Y139770N856.ti2qUeH008804B61s1BG4U5I6c2R69A2478113K9AX1JT87i2O5CA2c1068W1Ka2026E4EOGE63E4850RGHz1LDF0B69801663" +
            "15v17F5U463R5D00455613DDF16968D07FN4E983I194BD2E50H616PDFJ5DB909715X1N7B3D4DGT8V0L5B51921876Ne16ELQ74J9PGd10N38H317273D0DCH1D4T5l1X1570D6F71TC9MTc1D8F" +
            "0BFF6B69KTOX1009t10h2O24l133ABC9216f1C1CJKFS04NO3G9A4G0I5G8I4a13SBQ24U7AH66.ZX3oCCBHB343C4604.lX3WD735622.tY3oD67105036.pZ3yD1554.Xe3ub1G127B1P8.t_2ea" +
            "1C1A5b1H963A.Zu2oh10x5K0K5ULe1IC9UHY1Z1Y1D0B99TE5INGBIn12N6f1Kr1CR1z1IL34Df2F3AAKM656PBDBRDE9HFf1D57T959N7D0t1HX1514-1QO2A8SCKC2ECCN554B7BA557AJ7B01C4" +
            "6B8P3TE1CD88CGA6AU0G8G0E63894E8X1355D6T3R678PCe2IG019g10FCN8X1IR8CAa10OA6AK8w1CI1UCU5G784Y1113W13K2W39Q4.fh3yd1y19F5N8H132.qs1uUFDF01J99d16DZ1n1BIX1D5" +
            "2BD498b20R8B31BX16B137b1H9D5058P23G902KNEv13HIp1Op1B2f290DED6N375146838N67IB606K10EI4G14I3EJ1F4f1B942ABCF0FEAG34EMMB2Eg1MU0a2LM8W12OB66S06AVEI836K6DE8" +
            "6i28A4o18I8a136LK6Q719K0o1K75QFi1n1CAQBU6A3ABE387Q2.WZ1wP1g2q1Cq1NIHw14OD1JA04FQ16760AEQEC461HDG7E6O9PFN2164AR5FNF259G34DBLP60Cj1IZ1O9K74J1741GRCX1J49" +
            ".au2p1e2POJ4BW1B69H14DIBCLC007E353M715D136b16POBGPARB2FF5V4.i_2f28529557KJGD644QD.o-2p3L990RC26S16A29C0GE1CC2430B5B91.uW3f3ON77HK3G42.au2p10X4HGJ435P0" +
            "8GE65M9Gb1IF0TK59713GFAM6E016T07CH47AS4A6W178d1MBGMMCI0W1D.ak2n529DDF50A8C.yp2f41G8E4509.sf2o2BHEH19MHN15D0HHD1J7T16L77CD296N77AT21Q969G1I2ICE2DE9E4C1" +
            "CAA2I5G4AS888M.ym2t1M56FFAF0P04C.gl2h2D438K247.-l2i12BC1271F921D89517C5Q4G.wi2IO0KE23FJD3J4n133DIHC8a1809947BH7KP35IN0BB576AGJ73628DC2KD52p1B3766I3K70" +
            "5E8EGs1IEG5.ch2j6PEI4A58513.wh2f5W1819T5R208G4.-f2d5C247l158AA266.wZ2_327c1168a178DU3OBL7LAd10f1CL1Z183AH0EKO1.eX2LANE1AD3N1VL0FIPGNSPg1FIDW1HE9GZ1Y11" +
            "Ai15-1z1M0GDCFE97F.xg1xW1GNSBS599H0B6V0._Z1xI9Z10J353LQH3DE719HPT9d13L24B3F49B5L3H8752JE5A86BH5FB7TH0FB5DKDK37HNBBNH7776LE9h267C0ED0561MG86E1AAG6Q1CA4" +
            "189468783M843QAc1C65K0IEE0GCK0I547Y1CM1I6IEKEC58460Y1MA6K16GIQ5CD8GO0e1b1G1i1N47JTg17G2IG4IA4AB0FVJ.xg1xW10j1W1057F5L2Z18PCJAROe2PAA6EK8.lh1_AAD2DC77J" +
            "Kn1E4255JL90X13567DBDJ5H2HBL8X1630HBJ0FDD0H6JB59b14P734L8757A327932B5P9F295DF72L65E00D8BY25H0PB3HV6j1O7E6C9C1Y18KMGT6IG6Y1O7Ag1D65PB4CY2AC7g182a1-25U6" +
            "G1OCQGy35-1A4.gIv26d1CBAN72V55D675h1IB642LF2DIF43AB5F27AL006F2P30O580O3KN0289013B17F94J5BIBQv10L316424E846168A02583SU0G8KMK266g1AO2Q8AC6SDU58EA1MAE346" +
            "82Y11CF81Q667GD0N81LL9X10D553D1969.WQX1BG0g2MSE2IEQ0k2w20c1S686801RHn1Tt1d1l1b2p1.mOz2RK1Ch2g10MMa19Y19CQQA30987E0OFU368IA87E0HL0f2CFD75751DX1.iFa5LG2" +
            "MBC1E763I708G186634ESI11u2O00e1k706J332J8NIB9BD155Bh1271F7JB9BN755J0H5W1981E2G9003B0452BJPB1FC73159303J034D05152DGD1BRB5.yEeC2l2H2DR4355277F804H8505D1" +
            "97DLH9P027HDP77635F1267M949A4AQ0BI0Q7E28B20C98AQOI2QCo1FI3W1KA.vi1gC0H334505Z1473B628Y15869808B246.vi1eB0636442MW1545C015A0A77794F09334517D54.sl3ki1Q8" +
            "0DL0.sUWT9BH3JJIH1DMNFB70DCH658J4B1TCj1813PIN8FAE4GG98S806H328A6I2463C8A06f16BAF3N87CF21664BAd139KK08654D424JG461AJ49134J67K96865IEC14MAJAy1c18ATE8CHE" +
            "EILMIGVE4Ec2GY1Bs13i2NG70DL9V5v2GD3W1D2Tg1B2ABAE6m1BG6BEk1KI1I5CEFCACDCs17C9N10BE5W144Cm3SG1JBO1E6c12U8MBOCLCC6w15a3REAJA16N288BMa1IEIE4s134BJFE56D3RM" +
            "B9Db1RM186M66AIABA8EL23AGKPGa1E3EA2AB7JM19EY18g10a19HG1KY14y22FCOCM0e1Aq1464s12G3i1Ac104AK8m18Y15R5k1149K4w10i19G739v2Ls17I4ADA6W14W2349q212Eg21W1BABB" +
            "7OFW17KKW17Y16c17E6Y11FIS8q5BIBq1Fm24e11G71FO5S4e21c12a1HO6FEA8-15g12w19S70l2P9P2I9CFA52755Z14f2Fx1R77REp1F98H9R45DNJ27M31RJ17F87X1B7LT35LRH7EJg2ASIC0" +
            "8W16c2i1a1GGUN1BHp1LFQp17n1VGDf250ET4P9x12X25j4r2W11ABK3CAM1SL2HFJ1N7VTR7DX2v1RBB0BARD173EA04O5II6O3EK6MIQV5H7T07INEX187IRg1j1Ep13F9A50997HJ09RBN8N1L8" +
            "TDh17h14VKJ2h15R83Gf16L8LJ8BHDn16DAJ0H6Z2PR5BCP178D49C94T5PCB9h1o1PG86n1JJ02AP8J55MZ14H7n1793h2775EDJ545H7W1D59R055NCV1L7Z2MT0f1L1DLCDL439FGDG0CB19.qw" +
            "1qo1g16e1Bk1H5Hf11t14X18FEP4.eW2on1q1B57n37c1Q.us2ol1s10e29FFf20V3d1EAC.qy2Yl1o13L7V2b1866.kt2yj1I8Q2S725.WSio1c2445U8U373h1311N3L4C8.cE-X1x124AS6U5.k" +
            "X1Yk1m1I5Ak1AY2EY22Y18e12E7D5Z4Hz1JTJVH4Hc1Fh2258Z161AK41Ce1G.gv2oX18J1HUt1T6BRIL0DFCBD3G0g14E2SBI2SIA78A4.fj3Wg11BE55Gs13e1HJ9V11H73H0f1C3AJ2N19648N3" +
            "A9B70m2.rl3gi1P10EK2S5.yKuS64K3GBK237L3P9B448J6MC.hn1uGO003L3.pm1yGG73D322A.xm1uF608H09513C76.dc1hW1OCG5C8G935R578H9.k9wn186U2w2Ln179FH39FN0f1CI6T6d1I" +
            "FGu16A5.kJmh1n198EP8T79DJ9J6P1NCN51Db145BH0_1_16757J2DJ2PC95NPNBCd1NR3PA7M5k1ICs1Ic1Ks2Y2u2e1i1AW11UGc10a14-1DP5.aHYo1TBv11v1434R2L8-16S3K6.kFsm1h19Z1" +
            "6E4B8g1487.dTqp1a2Cc20Q6c70-3Fb17t51A3c22-15c16G7L9q4Ey13C7x2H_13k11d1P0NOBT1X15c194HL0QHh11O775t13QD07d1895S3QB6FX13d1I6BNBo21h3Vn27J7RJh1DZ29HD0D9BV" +
            "F8FJZ1R1TId10HADKX1O9E3IRI8ED8KOU6884Gp1BN61E8Ay13p1IJ1F6MIp1g1P808r1Cl40v1Iy28p24j1828s4K88r16G8c2EU29Ak38-10M5q1As3Dl1A.Yh1hUE5I33BV1.ak2n524G6M261h" +
            "1J.cAxHAA8547M3A0IA0g2IL1B45E2KE4AA4I7G0E44GC2CKIGSEa13Ef11RF25D05CBC24AE05V59HBNX1b1X1D7V913B293L4J1b19B790765298011G7E640E.aIZI659F913571DEMK86.bf2g" +
            "Km1413i2Nu100AY10UNAJC5G5CGG0E7Ub1ALUB82BV3b149APQZ1M389y1GC8AY1a1AS06309B93D417N54705B3213b100990MH15N09F231BNMPCb19p2ULEV878LCDM62164606DSl1m1H8142C" +
            "LG3EB0JMJa128F851B6174NSR47204BOLIb109A0GHBB5Cb1Q1QNG13HABCA0880ADEB6._Z1xIC2KF80a1LCD996B7BLBF491HAD1BC.hX1ZL5CAABEZ1M70JGB1m1k1W1K0G9C936Y174D37W1D6" +
            "73J40S5A640C8O3CB6184Cd105O403QB6B0LA78L2LI2a1P1RF55h100UFBH07CB04ABC7I6408C61A6Gg1KI0AW23C760EE228B20Cc10868H44CBG226O828E604H21Q7640U564a1A8816A0431" +
            "76367573F8JC9A0OCQ10EI0K76685A068IY180Gj1A32DFF65a110JGCw1JA93BO6c19U0UFQLE5I087AZ17X1b1d1Rd1515D2b17h1573PJP1JH93BL0T7F7L5LFHJ1D2B7TD9LZ1VN7J.jh1x6O0" +
            "66SGQ21Z1MHM187M9C0C54P306Ne103B27C54B7N0B5306HAr139H7X114N07FBEP6FHD3Jo18KB81E9ECM7G48168A0W146.rh1r2H0f1J5F29B507538HCB39C08BI0GC0T81C2GV350V7925378" +
            "FHV93JA18f2g1FE7G26b2-3RM689K6EGC275525G189CA2CEIO8MK6E3E62SNCJG1A481C0G7DJ61.vf1Q337I75b100BC117D10D854B9_19A52EKF8B07293F2BKRO51HC51F258NC16821A66A2" +
            "GM764C3I443I7A2A81465C24C1EE824OCAC024G1W1O806535D3HL7PA18D0J87c10EHY14837H1DAN99C9.hm1k5136B3572199I44HE9135B513AB73913C135238D47013126E3408826703A06" +
            "3UA66C0I7.np1W67107435D943628JA7A2533DA2E3266E3A0A54469.fq1w633F831D411d1a1244382661AA04463CC68A3Q835275D0N7J.zp1i9P794HJ54339029555036522832B1HC6614Q" +
            "KK1I4K0C3.xt1W9IB84833DB2VA.pv1Y92C14AGO026LIA00Ac101b160E3JB27JJL4.rt1aB24416C40431F3J9B50.zb1e32577Z1953T630852PI103D517N715F1BC5KBAAA9O2E8I74X13DIb" +
            "10780K7E926A2GIME41591670B998F806G760GO818886DE1E905e10A7G1C604m12F569G0G92FA083FB0767H52953.fZ1c1F0NB90BA7K4G685854283490DG641AI65808GCE7CD0980KF3HB5" +
            "1D8F6029.XY1k1B4H00D92DI1A507G2EC64IO324G0K39H2D8B.fW1q2HX15790765574486I7C1EAIM7MF.y3-UA5S39D1D539223FB07A2670567756DA317HBb16T51BN3LA73Z1878AC4e1Z1W" +
            "1T81EQ4Y155OI9k1G6GI44580OHA2MB.k5qQE84F7F745E.Zl134D5DLJN7DH1BB97AF2166618AE3A79BA441I64CQ18OCOB67G162.jf1oBE533F0B10A22.lm1oBE1A345J3LA26.jp1mEY11I5" +
            "87K2a1PI315G0E713D3t10EA76B0763CB0N8P47484J2D97035H0OI.mJzDZ14BAF25K72LMHW1Y13US6228C8G207I0W1F1d29F.iIvDRDHFBJB13FD3F0H89339JDD1362CHM0y1K00c2k1887C8" +
            "M4IVML816JG1.kClF0f2H990L4387699DG7EFW21a1HOFc1FI1GA4Q2C7q22E9m11q1CM5TD78j170b2J0.jAm87G9684MW1A1K4OBOR6N652507J1D6j10N31GI1G8G3A436D37695.b7u71E565O" +
            "842CK5K424o204E32Jk5W10c4t269K72BM20j1BD1Bh1575P134B1H737F79994551DFF05572BD5189135L25606504CDIL9F891.rAaD66k203U4AK21o1Y200Ui2l1V0Kj5413Dn2013J3B6701" +
            "B73NSNCJ392770C4A4I5U2A.s1-3F35E2k1341ABE2AQI6660G94J3723FJ3B.g9gE4VGHBn11PNH9PA70BC17F30DM30FBP8H1B791NA939078J8J3DL1HFA50550EN608BE0IC286i162CCE0k1S" +
            "8w1e1a2c1W19A9.s1-30i14CGK14483C2QEMK4K787A0A4O9A2C8I2Q7GC40EL408739FFFf1B79PB7BA71B951DVZ1BF2HQDE.Y9Y88D0PCHP039A9A38LHT0TIRA50PVAb10t124G7C947C06EW1" +
            "62CA82C9C8AQC8Gg1GG4A7806.Iy619CD29431j16DF3585M4I381U7A06.0y605892T473H29AJz1NH6287I4M8G5u1._4i6M146A227E6MF66A0E54R7F3L8H17X14N3b1B2QJG481A26200CA69" +
            "O26.n8y7O5K205A2G7MAEH3B6005653115AN950B70375034289CD31K9EF093FHHK963E528AK6.jAu7O4a100F71B379BA70.d5w40F37KF1PP8Z1QBE6CIK82AB17436048.d8o5GIA4G0AD2J6" +
            "2HJ5BJA9A.h3m61C6806GG2E66A384MMI8C243E00HCD07O50D559137n212RD69055.aHe3X12H774L9927DT6REJF0DR4B99H1E96HS0UGOG24685Q8IE18Q0IAEMA8E227CB1LW1N05MJ6BE5.o" +
            "Bc21B9N1R5JLJ7J0F37NL74169057DADBFKGC7CK82AA9I16A0S9CAO54D15A2AO1W192CAICA.Y7k1Y106JE2639NAB0R59H29A19J78BFBX1c1BKEg1a12.W6k1Y100NT092.cJb5g1H896F7L4F" +
            "575HA5x1F2DF1B71751TRX14B6D2F3PS0W2g101e18105M089G1C649G3EHG11M53HC6i1586E62.mKt5I3CF6P5F6P60858D2P935DBC1E4A087451LG6I683G8M5G.qLb7E2O5K266C0M8GC492Z" +
            "249DRBBf1Hp1h11DAF4F403R431797d1H75274119D05O2MDg1KOAG2e2VGH01My1GC962831VCB6EA41Q7E76505Q.YKrG39B1BC06482660A1.a8_2733D315GEC.s7v3M4w10CPCHK6A38GC224" +
            "A017O04J0N670NY142d1f100_1QRZ17l12DAp21B8D2L71CCk1AQIM2E0CFU6C9Y19C.YJl16JJL900O5AC16C.gMkK35523B413313A2079VBY166AW1E4.iMwKD3IU804797.-Uv7CL2N675F5C3" +
            "54F17531Hj1f4X1DRCDi10E2GA208AE2E9M0I8Oc18SO6A1881AE2C6A.aMsJ912444324C61.jAm8M046E5E44593F4F7H2.-5-I7a1TO1GCC6G3I4AM8E109G8239909631HD949C049831DRJ0H" +
            ".j5aH0SW1Gc186AO82EA2A8Q448547W17EKAM4W1EY26A3K8K083E0394H5FBB2FUNEr11v177CD0989A4G98BZ2b1v1d1R7L11CJ85A.cMeK46M7e1M8Nh1DKJ99F1BDL48Y1.eW1aF4205G4S1g1" +
            "e16N901B4393079Jx1A.uVmF1E6A62653N50.WUuI8RD13AH2EK.mOaK7Oi1K8O1GUKM185A4CNE52BB73DEJO9AF1D6009CBP4DJb12t1e1TE.mY1cE6OA4342CA08DC5Q5GH6303Pb1925F0F90B" +
            "55DB0750793B0L5Lk1y1KEe1.cZ1YG386621.me3z9CB5158.ee3v93MA54F.aW2q75OEGQ4I1G7AEI74D1NX1D8BJ1H7F2.uX2-8H2P3DF6NH8H04GH01LFj10FE0CZ1A9C3A957B11AF831763AJ" +
            "M3B1C2CEe1CI7I1KHQ648ITi184AME2MC852BE05L2HKC63C246G1EF2JGF1H.aZ2y8H89DF8682IFG1KDGF235B154JB1I6MD01C76MK23A01MA4KX1O08HB555OBUf1ED6D.o-1uCLBD19L73Uh1" +
            "7H53IP2J8HJd11G6E7C2M7A9o17GZ1NN66Q3IFO46B4DG1G830EA618460MG3AG0ACG1CQEE30C6418C06BA30VJF1NM44JC35FO9G407.cX2o6I8K27CY1E2O3E4K5EDETg1NC66C67IN0JY1A4a1" +
            "2GCA7I31B87M3RHFH3DY1l1IBCF8b11X1d1Pd1Z17C6E.qn2mQ4372DD0DLDL71BIB13L1799194731494AC126CLAc1OEE85I01AU88C.yk2oNA28AM224IN6B0N79H3F7H11A4G9KG4.ys1wUK4a" +
            "2QI5K0E9o15IE7CMKM7g154FS7i16K1W1Ji13i18UEM7O2NZ147C4K3G8G7ID15j10D5DDT7J9V6BBAFRFN7T0V7L996N0TCJ4P3_149C9IB4NCp16588ODGR8HA.wy1sH27530BD4PD2BBF099FF4" +
            "0L352795BW1303B9A6C80AIn161E70F87BEBB537C53BAT17b130F99RDNNX1P07b1D5F6f17H0X1B17F65H57B75HIHm1FS9c1HS7c19c2RBD2PO8856LICEi103G9A1GD8MMO1q1-10EICFA7C7I" +
            "A8W13M4IGMN1F8909D24Lm1PB97HW2RS3C9u150UC42JI7E4W112E76G2g1SG5EAAD77.-v1uD0D742FBU7CH0275B9411D49U4CB648C6DC8CG7802Do159H705BA94C40.gv1iH851DV2D3H804E" +
            "EA6Q5.Yt1kH0TH0b16BAR4_1S8IKEm1L69W1B.qm1cMHFL3V497GTG9HB0Dp1z1N2LLE72FA94Fh10BDF45GDEX358MSC18741IH87C9AW19M4A366C1Q82GACG026G261860C8CC67CK06618AA5I" +
            "A8a2CE76F.of1iNW17G66168C06A88A315611F87UGY1145Z2B976H992755J08BB57B0B75L015F09B1FP7B25594L3VAII1EF27UAA94Ee1K7G24AQ84GI428.ig1cNCM3EF46AG1GOS63925807" +
            "5J41BK2Q5c124H82C32JX12TF782G5226947759B05752F5.ii1kQ48C2Y152CC4S7c20A7E333V957P17DJ4X1D4355b11P6J12CK386G1QGNAD5F8IE.wW1aQ86O4E5EDW103AY1KSB2F83K283A" +
            "Ja1Nk1H0BF617H33FP739F1J81GD0NIF2LAZ10DBH33E4MF66ED04IK5G8DC5AF31F.iUsIBC0A502E9GNADK4EC81CD6Ne1465ME6EFC3e1I6579C9606DI3E9U3U624I4ECa10M9G1OHE02FDd1A" +
            "3998TG12DHHILI72H8327RB7Ln2C7Q92Z1BN6JGJ6Ri191D6.gMkK8MA838701GGI0A83M6Q3O8W129B932F7Np2f1.YTeO717G70VG2838S2C733A755I7.y6wa1QO6OBA1QEKK16858W2W2I06Cc" +
            "132EC0w1N2T67X15JD4Bd2X1DREDK9HLL57X19HN2BFN05I.qHaZ1K543A2K32935KF13E36375J0AJH15309P25473X2AZ15085AC45OK0K86AG818.yJoW1e14C95325G18BO7G4C9g1505794B3" +
            "5H19517F1B5J1F50BPA53X1608J1LP947394628E024221G0BI5406VEp1F96P2731694AE415AIGA2269Ia16g3B0A64.sEsX16NB3GZ11591HF69NAN1B398739CF008D2359406D2967C285A58" +
            "645Cc2MK325m21A1.qAYU17B0439FH095h1836J331L2742862A526W12G30G628AE5K8Y17.wDeUA325B3LRR1L7H4JA786C34C028I5k1AC6M5.qGaUI6W1D0563CHF05001DF180INQ.qHkSS30" +
            "593523NRAV9r127C4432739618B416B8G4MSK8Q1A5K664E1OP0H.oGuY127F759J7J056922CT63GM6s1223A1.YH-Z1A58JX1BJA9214r11L50GACI8GFG04GI4Q9.mHcb123DB6H75F0PAH32C5" +
            "1D61Cq18.w8qX16B536769178BD0f1F6FMB79510FF4V11596R433F02EAER49608344E3MC0466I3844G043EA5KG3C407M317W1A.cEqR47s11W1AS9B75D6BH2J509H1D8F5D01E964C869818." +
            "kGYM15T104N448A5W1013.iEwPE0G6E7I20AA35D31N2N3EBL19A334BC973KF09H469B18HD0F8BUHK068A266404.WSeN9376L2f15N7P4L57409B95A88B1H4DBT1FAL237D3JCL0BKDAAGBAMI" +
            "U28Ec11OCO6Y10-1Lg12OAK2K94717MBD56L35.gGaQK6I127I533N175F95C426E.aDmP7D793204B8184K14168A2362872L.iAYTK9I362CD7574V290335437c1Z1I711n1KFE429808B25756" +
            "08E042E1048228.W6sT17I30793D23790349790FC9108GC14W1244.u3gV430751322C.y3uV3D301BHA91NI7036o18.g4kX1475H35B04LNEJ3D0A6IUS8.p5cQE869Q269953R718B5B853557" +
            "057594912S92362E884K.r4cN06AE766C7C824SA65AP15AD70E78SEw23W1187a1784M9O40BHDP3LX18BB73DD3DDj10JF92BI.x3sX14DFHZ1BR2GM9Kg1O4939.qd3bDQL73b1QFKA0.gb3n66" +
            "5D07C.Yb3_533DI3C60.oa3b6L23428E3.uZ3_469PE7842.cY3h485B27804.ok3XPHNF798AG5CL828E62S7INQ9E80C9E56HEJ2E854FG5C1C8A19TF25529.Yg3dRSMAE664AEA8FG84709TV8" +
            "9F0F5HX1PDH0B6L236AGQK.gy2lPC12N751F56DDH2BG1EBG0AY17.wk2ZKb1F9HT1H4R3B950JBR2VG0CE60Y19K3M7K783GDOA77IGD0AFS8Q1C8E2D8Eg1ME0c1EW16QU2IEI8HA47A6AA32EGI" +
            "A4068104K6QLO13CAG84168CC6A1I40AF6C4ODG362C5O6A9DH5027DJ25g1NEBG545I5E6Gm13Q6K168S86692B4127692J6DE6GF174H29616H196Dm1R13CD8J8489444Le1Z14F0NAF9t1BX1F" +
            "7Rr15X1B7L0H7LFRC2A93HDx1GBC7Q98J26A3E9DH3CC2C8A1EFHB57FF80CLM44x1MZ11l1D.ap1s43JP97G3S8W1E9.ka2iBF61IA8Y1647775B.co1kQ1CE6HY1o1CEa1e15AA2KG0GE824DI9S" +
            "7EF7N67q15OBC3AHABW23Q4K3UBO0A5MAW18U0O8SG9GCCW15KAU8EEE6k1026HEF8F7J4B338Oa1O7SC0AIKA80A96GAq14k1DSf18HY17OD8HU0I8W16HP5LDJN4H56H3N9009BC7BT729H076DD" +
            "b1NR5F7J5AA38GCBAd1JBBJ199CBG309G3MEI7E02BR39BH99DK98JQX10FB34BC57VB1l1d2t1X1L1B976B7R9J37L905E68R671L4782CH498FBZ11J72L901CF3NA6GB43KL32OKG0W1945CX12" +
            "889ED9F6f1RF174P695DD1GB3j16VC5AB4JCF673l1Q3ME10A7A2GLOV85GHE1KB4713I6634KAE4K38EQ268W1A.ai2eFLl19G1GCIGGA5.m6gTC142K445S51947F2F50F69I9AFMFG06553o1L2" +
            "337BAF29BG719919F714I44DKZ1OD2X1MDA5KPATD28945E865806A3A0A843A048E1A4.e9wNE25F2539F8b1C4A.k5oPA6CD1P9075760O3C.c6iY1B3F47A0K8CI2OA195545A13752FD.u7YZ1" +
            "69BFLC18.x3sX1R44A3AI2KB.z1iX14CDCN4568856B90K9A6KGGe10LJg123FHHK1KPE1IVO31B9569F9R0X1594B9H2D5B4UKI4V458M6BA4E.X9of13DMDPDh2Hn2AK8h1Aa1406f14CEW12UDU" +
            "CQ5W1A.WTcQ61EB80GCKNA163F17N530950BA8A5671ND0EH8669844B844Q5229A.wScOB49838406380.WPaR24k17UBC2K367C353A911P6V5JAJ12A3C.mh2-79GI1653H.qi2e6462CC03BGI" +
            "1HJPBE.Wl2e52N5H7K796F57NC5E6AB85792DB368GOE69G64AE01GG9.Yg2w5PHa1e1AK4F.ki2iB176D3FB73F4FK0Q91B6319FA7C37DCH396286456179C3S872W16IC0C566.ei2a71AC5C00" +
            "7LF.kk2q76NF66H950E523CC108BGI1.o-1Y442G729C268ID8B2f1856H05D1f1W11ABC1I7A2E.sf2o2d147L779RF3H691B9B2D3DA1EE5G44GW18OSA946804MEEAG80A927UB17D049.ce2i3" +
            "3L70359A.q8YTG1a1845F5177103D231D04238.yHch13DW1DHFMLDHID7BUD79x1b1Z11Z2BBCJ64K7I8CICy1Q18RA581Uv1OC6OBQ2K5KAAEU8Q7.aEsUDFL6B5j19H60A24G2ECE2A7C4O2.i9" +
            "-VA5E105A346E107G0A9D357F113X18J7Z1I5Gg1G.uMW918Ci166E2ACIf1c1Rc1Z15370TW1H8D034B3BA5F.su2mOHJ0L7F499DP7Z11RLD60GZ13L9N0KFDVB9984IB67EK6ACKAEEe16M3Ka1" +
            "E9e1SEO3O8CM4AR.iw2mRE84LR5HJVE9LL03KAEM2Ci1ML.uo2-KACC38AE545BB76935BB6.ha1pC690RK384E58VE4839p1HFF1f18KU38h1OF2b1Y18Y1AIs14I9.mW1yBMj1D53Fp1HHDF097Z" +
            "15BBT15C2CDS420K88186A85S2U167A4EMI8.yLiIM3CEG2AAJKi1EO5UDu1d1u1349E28HSJ0LCF6360CVy1944ADDd1x1Jv17H7DL9358T2R1765927779O96BI5GDE72DK0QBMJCBQZ1o190.jU" +
            "tm1e14U3Q98B4H_1Bl27l10P848g16I6.jf1bo1u21QGK75959r22N6.bk1ni1a126A2OAAI2C7OX1479Fj15P0A8j15F608.z_1zi1C4i27M2C9x20J4.pi2Xk148o17O4TBR2.nl2zj1E6q1D.fc" +
            "3Zn1C8c13Y1B69b11P6.mm3zq10f3_W700g3ICa17U8S7U8w14y1Do5Fw16s23m15i3C48l46F8r144AEE3Aj2I-22U5a2CG878r1Ap36t1M5MS7Y24G7W12g2GU2087866Q4C5s18s12g2EU1S2S3" +
            "s14u13o30i1AQ3k1AW1JK6O7o17s16s27A8NEN2B8BMy25K587S0k28K3Q2IEG7M3Q2G7g27OGK7S2Y1BQ2g1Ak28UA6A38NU0828GG485G88s1QKEC6K0q2QC377R9F4F1R9951707A5V5Z1L37ID" +
            "W19ST672HEN19NDP3LDh3HF7Z4167U3Y1BL5X12R51FO547O7i11a3HY37e2DUFy2Ii2Co10w27C8S6q12Y6KNE06r33582GA4-18m1CI8W4Co18o1Ca1C68L488E8-1Ee1MO0A7O008A8M167O1o1" +
            "6M0A7M6i3GSCG3K2QFO488K4Q087G8a22i13MBw24Y3GG6MIK385I3K0SBM668e1Ag16m1EI1W1CI0I428I6s18c13G329SBO1UBK0Y1Cu19e10GL0319Z1B27O037JFG5O1M4IGOCGGg28GGE8g2M" +
            "m20E6AEGFI3w22W15w16K1-1W1S7e1Hc11g16UCc14e1FM0c19O1M2SCI2e13a12a13e18m246IC547EFI3m34m11E537C5i19g29M0E6o1Fm13A7c1Bo33W2BE517Z1VP1B7P3b1LBD1HOLc1189d" +
            "37H939HDQ7A7g1De3HA9w13I7u14.kK-L46G0I6D92151.kK-LK160J79238.h1WM8D8V6337P397911DN759b17VF1X1B053X105F519NRL5RBFh110AEG066EIG6M8EC6EKA8I2g1a13QASCCa1I" +
            "KY1E0C9K2.YNuDj700m45G6E388AQ0m1DOCI2E36948W15A4CX1DX153FGDU11a1f2W1h1310D.qFuD0d1N007z4i2Z1H9AVA7CFA937A0ABE880W14I7QA40ISK2EO5O1Q7AHk1BM9KE5G68GAC2S" +
            "367Y156579475D6F.yTW5t1x1P0HDD135D078H957T4NGD0780A94BM74DIB26CA0Ai186COCAAa1O36GC9C4a1BUVDH29G04335MRW2N.mQw780644507B5835B34F01A.oUa70b1LTH0_1OLS466" +
            "CKLA0.cLJz10J7326c1CKEC720O86E3U4C8ABAX1LZ1.WJL8B0BH05BB26O6641.qBqQH8b1a1486344A0I1U359A717F7.WEkQA52D73V576186C.uBsSG6C1C725C327A5844133435327A7753B" +
            "F14AJC99LE6228986A7086.oCqQ5114792532DA4EA6MB.yCcQ1678EEA7A339.nc1u6G20FH13266.eJc2FE58P572FOD65CLK06NGC6CSE2EF6162E043K004A42684GBC2KQ1C36C004A01F2DA" +
            "76V35905BC1A94783CLb1X1T3D4";
    }

    // ======================================================================
    // Venster: DX-cluster (spots van DXSummit.fi)
    // ======================================================================
    internal class DxSpot
    {
        public DateTime Utc;
        public decimal Khz;
        public string Dx = "";
        public string Spotter = "";
        public string Country = "";
        public string Info = "";
        // plaats volgens DXSummit (schatting per land of regio); NaN = onbekend
        public double DxLat = double.NaN, DxLon = double.NaN, DeLat = double.NaN, DeLon = double.NaN;
    }

    public class DxClusterView : UserControl
    {
        private static readonly string[] Urls =
        {
            "https://www.dxsummit.fi/api/v1/spots?limit=300",
            "http://www.dxsummit.fi/api/v1/spots?limit=300",
        };

        private static readonly string[] BandNames = { Lang.T("Alle (0-30 MHz)", "All (0-30 MHz)"), "160 m", "80 m", "60 m", "40 m", "30 m", "20 m", "17 m", "15 m", "12 m", "10 m" };
        private static readonly decimal[,] BandRanges =
        {
            { 0m, 30000m }, { 1800m, 2000m }, { 3500m, 3800m }, { 5250m, 5450m }, { 7000m, 7300m }, { 10100m, 10150m },
            { 14000m, 14350m }, { 18068m, 18168m }, { 21000m, 21450m }, { 24890m, 24990m }, { 28000m, 29700m },
        };

        private readonly MainForm _main;
        private readonly DataGridView _grid;
        private readonly ComboBox _cmbBand;
        private readonly Label _lblInfo;
        private readonly Timer _timer;
        private List<DxSpot> _spots = new List<DxSpot>();
        private bool _busy;

        public DxClusterView(MainForm main)
        {
            _main = main;
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = new Font("Segoe UI", 9f);

            var head = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 30, BackColor = Theme.Header, Padding = new Padding(4, 0, 0, 0), WrapContents = false };
            head.Controls.Add(new Label { Text = Lang.T("DX-cluster (DXSummit)", "DX cluster (DXSummit)"), AutoSize = true, ForeColor = Theme.Title, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), Margin = new Padding(2, 7, 8, 0) });
            _cmbBand = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 120, Margin = new Padding(4, 4, 0, 0) };
            _cmbBand.Items.AddRange(BandNames);
            _cmbBand.SelectedIndex = 0;
            _cmbBand.SelectedIndexChanged += (s, e) => Fill();
            head.Controls.Add(_cmbBand);
            var btn = Theme.SmallButton(Lang.T("Vernieuwen", "Refresh"), 84);
            btn.Click += async (s, e) => await RefreshAsync();
            head.Controls.Add(btn);

            _lblInfo = new Label { Dock = DockStyle.Bottom, Height = 20, ForeColor = Theme.Dim, Padding = new Padding(6, 3, 0, 0), Font = new Font("Segoe UI", 8f),
                                   Text = Lang.T("Klik op een roepnaam voor QRZ.com; dubbelklik op een spot om af te stemmen.", "Click a callsign for QRZ.com; double-click a spot to tune.") };

            _grid = new DataGridView { Dock = DockStyle.Fill };
            Theme.StyleGrid(_grid);
            _grid.Columns.Add("tijd", "UTC");
            _grid.Columns.Add("khz", "kHz");
            _grid.Columns.Add("dx", "DX");
            _grid.Columns.Add("land", Lang.T("Land", "Country"));
            _grid.Columns.Add("info", "Info");
            _grid.Columns.Add("de", "Spotter");
            _grid.Columns["tijd"].Width = 44;
            _grid.Columns["khz"].Width = 72;
            _grid.Columns["khz"].DefaultCellStyle.Format = "0.0";
            _grid.Columns["khz"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            _grid.Columns["dx"].Width = 80;
            _grid.Columns["dx"].DefaultCellStyle.Font = new Font("Segoe UI", 9f, FontStyle.Bold | FontStyle.Underline);
            _grid.Columns["dx"].DefaultCellStyle.ForeColor = LinkColor;
            _grid.Columns["dx"].ToolTipText = Lang.T("Klik op een roepnaam om het station op QRZ.com op te zoeken", "Click a callsign to look up the station on QRZ.com");
            _grid.Columns["land"].Width = 150;
            _grid.Columns["info"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _grid.Columns["de"].Width = 80;
            _grid.Columns["de"].DefaultCellStyle.Font = new Font("Segoe UI", 9f, FontStyle.Underline);
            _grid.Columns["de"].DefaultCellStyle.ForeColor = LinkColor;
            _grid.Columns["de"].ToolTipText = Lang.T("Klik op de spotter om die op QRZ.com op te zoeken", "Click the spotter to look them up on QRZ.com");
            _grid.ShowCellToolTips = true;
            // klik op een roepnaam (DX of spotter): opzoeken op QRZ.com
            _grid.CellClick += (s, e) =>
            {
                if (e.RowIndex < 0 || !IsCallColumn(e.ColumnIndex)) return;
                var v = _grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Value;
                if (v != null) _main.OpenQrz(Convert.ToString(v));
            };
            _grid.CellMouseEnter += (s, e) => { _grid.Cursor = e.RowIndex >= 0 && IsCallColumn(e.ColumnIndex) ? Cursors.Hand : Cursors.Default; };
            _grid.MouseLeave += (s, e) => { _grid.Cursor = Cursors.Default; };
            // dubbelklik elders in de regel: afstemmen (op een roepnaam opent de klik al QRZ.com)
            _grid.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0 && !IsCallColumn(e.ColumnIndex)) TuneSelected(false); };
            _grid.CellMouseDown += (s, e) =>
            {
                if (e.Button == MouseButtons.Right && e.RowIndex >= 0)
                {
                    _grid.ClearSelection();
                    _grid.Rows[e.RowIndex].Selected = true;
                }
            };
            var menu = new ContextMenuStrip();
            menu.Items.Add(Lang.T("Afstemmen", "Tune"), null, (s, e) => TuneSelected(false));
            menu.Items.Add(Lang.T("Afstemmen en loggen...", "Tune and log..."), null, (s, e) => TuneSelected(true));
            menu.Items.Add(Lang.T("DX opzoeken op QRZ.com", "Look up DX on QRZ.com"), null, (s, e) =>
            {
                var sp = Selected();
                if (sp != null) _main.OpenQrz(sp.Dx);
            });
            menu.Items.Add(Lang.T("Roepnaam kopi\u00EBren", "Copy callsign"), null, (s, e) =>
            {
                var sp = Selected();
                if (sp != null) { try { Clipboard.SetText(sp.Dx); } catch (Exception) { } }
            });
            menu.Items.Add(new ToolStripSeparator());
            var miDx = menu.Items.Add("", null, (s, e) =>
            {
                var sp = Selected();
                if (sp != null) _main.ShowDistance(sp.Dx, sp.Country, sp.DxLat, sp.DxLon);
            });
            var miDe = menu.Items.Add("", null, (s, e) =>
            {
                var sp = Selected();
                if (sp != null) _main.ShowDistance(sp.Spotter, "", sp.DeLat, sp.DeLon);
            });
            menu.Opening += (s, e) =>
            {
                var sp = Selected();
                miDx.Text = Lang.T("Afstand in km tot ", "Distance in km to ") + (sp != null ? QrzForm.CleanCall(sp.Dx) : "DX");
                miDe.Text = Lang.T("Afstand in km tot spotter ", "Distance in km to spotter ") + (sp != null ? QrzForm.CleanCall(sp.Spotter) : "");
                miDx.Enabled = sp != null && !double.IsNaN(sp.DxLat);
                miDe.Enabled = sp != null && !double.IsNaN(sp.DeLat);
            };
            _grid.ContextMenuStrip = menu;

            Controls.Add(_grid);
            Controls.Add(head);
            Controls.Add(_lblInfo);

            _timer = new Timer { Interval = 60 * 1000 };
            _timer.Tick += async (s, e) => await RefreshAsync();
            Load += async (s, e) => { _timer.Start(); await RefreshAsync(); };
        }

        public async Task RefreshAsync()
        {
            if (_busy) return;
            _busy = true;
            string json = null;
            Exception last = null;
            foreach (var url in Urls)
            {
                try
                {
                    using (var wc = new WebClient())
                    {
                        wc.Encoding = Encoding.UTF8;
                        wc.Headers.Add("User-Agent", "SdrTwente-Ontvanger");
                        json = await wc.DownloadStringTaskAsync(new Uri(url + "&refresh=" + DateTime.UtcNow.Ticks / 10000000L));
                    }
                    break;
                }
                catch (Exception ex) { last = ex; }
            }

            if (json == null)
            {
                _lblInfo.Text = Lang.T("DX-cluster niet bereikbaar: ", "DX cluster cannot be reached: ") + (last != null ? last.Message : "?");
                _busy = false;
                return;
            }

            try
            {
                var list = new List<DxSpot>();
                var ser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                var arr = ser.DeserializeObject(json) as object[];
                if (arr != null)
                {
                    foreach (var o in arr)
                    {
                        var d = o as Dictionary<string, object>;
                        if (d == null) continue;
                        var sp = new DxSpot();
                        object v;
                        if (d.TryGetValue("frequency", out v) && v != null) sp.Khz = Convert.ToDecimal(v, CultureInfo.InvariantCulture);
                        if (sp.Khz <= 0 || sp.Khz > 30000) continue;   // buiten het bereik van de WebSDR
                        if (d.TryGetValue("dx_call", out v) && v != null) sp.Dx = v.ToString();
                        if (d.TryGetValue("de_call", out v) && v != null) sp.Spotter = v.ToString();
                        if (d.TryGetValue("dx_country", out v) && v != null) sp.Country = v.ToString();
                        if (d.TryGetValue("info", out v) && v != null) sp.Info = v.ToString();
                        ReadPlace(d, "dx_latitude", "dx_longitude", out sp.DxLat, out sp.DxLon);
                        ReadPlace(d, "de_latitude", "de_longitude", out sp.DeLat, out sp.DeLon);
                        DateTime t;
                        if (d.TryGetValue("time", out v) && v != null &&
                            DateTime.TryParse(v.ToString(), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out t))
                            sp.Utc = t;
                        list.Add(sp);
                    }
                }
                _spots = list.OrderByDescending(s => s.Utc).ToList();
                Fill();
            }
            catch (Exception ex)
            {
                _lblInfo.Text = Lang.T("Kon de spots niet lezen: ", "Could not read the spots: ") + ex.Message;
            }
            _busy = false;
        }

        private void Fill()
        {
            int bi = Math.Max(0, _cmbBand.SelectedIndex);
            decimal lo = BandRanges[bi, 0], hi = BandRanges[bi, 1];

            string keepDx = null;
            var cur = Selected();
            if (cur != null) keepDx = cur.Dx + "|" + cur.Khz;
            int firstRow = _grid.FirstDisplayedScrollingRowIndex;

            _grid.Rows.Clear();
            int n = 0;
            foreach (var s in _spots)
            {
                if (s.Khz < lo || s.Khz > hi) continue;
                int i = _grid.Rows.Add(s.Utc == DateTime.MinValue ? "" : s.Utc.ToString("HH:mm"), s.Khz, s.Dx, s.Country, s.Info, s.Spotter);
                _grid.Rows[i].Tag = s;
                if (keepDx != null && keepDx == s.Dx + "|" + s.Khz) { _grid.ClearSelection(); _grid.Rows[i].Selected = true; }
                if (++n >= 200) break;
            }
            if (keepDx == null) _grid.ClearSelection();
            if (firstRow > 0 && firstRow < _grid.Rows.Count) { try { _grid.FirstDisplayedScrollingRowIndex = firstRow; } catch (Exception) { } }
            _lblInfo.Text = n + Lang.T(" spots  |  bijgewerkt ", " spots  |  updated ") + DateTime.UtcNow.ToString("HH:mm") + Lang.T(" UTC  |  klik op roepnaam = QRZ.com, dubbelklik = afstemmen", " UTC  |  click callsign = QRZ.com, double-click = tune");
        }

        private static readonly Color LinkColor = Color.FromArgb(120, 180, 255);

        private bool IsCallColumn(int col)
        {
            if (col < 0 || col >= _grid.Columns.Count) return false;
            string n = _grid.Columns[col].Name;
            return n == "dx" || n == "de";
        }

        // Let op: DXSummit geeft de lengtegraad met west als plus; hier omgekeerd naar oost = plus.
        private static void ReadPlace(Dictionary<string, object> d, string latName, string lonName, out double lat, out double lon)
        {
            lat = double.NaN; lon = double.NaN;
            object a, b;
            if (!d.TryGetValue(latName, out a) || !d.TryGetValue(lonName, out b) || a == null || b == null) return;
            double la, lo;
            if (!double.TryParse(Convert.ToString(a, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out la)) return;
            if (!double.TryParse(Convert.ToString(b, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out lo)) return;
            if ((la == 0 && lo == 0) || Math.Abs(la) > 90 || Math.Abs(lo) > 180) return;   // onbekend
            lat = la; lon = -lo;
        }

        private DxSpot Selected()
        {
            if (_grid.SelectedRows.Count == 0) return null;
            return _grid.SelectedRows[0].Tag as DxSpot;
        }

        private void TuneSelected(bool log)
        {
            var s = Selected();
            if (s == null) return;
            string mode = GuessMode(s.Khz, s.Info);
            _main.TuneTo(s.Khz, mode);
            if (log) _main.LogStation(this, s.Khz, mode, s.Dx, s.Country, s.Info + (s.Spotter.Length > 0 ? Lang.T(" (spot door ", " (spotted by ") + s.Spotter + ")" : ""));
        }

        // DXSummit geeft geen mode mee: afleiden uit de info-tekst of het bandplan.
        public static string GuessMode(decimal khz, string info)
        {
            var tokens = new HashSet<string>(
                (info ?? "").ToUpperInvariant().Split(new[] { ' ', ',', ';', '.', '/', '-', '(', ')', ':', '!' }, StringSplitOptions.RemoveEmptyEntries));
            if (tokens.Contains("CW")) return "cw";
            foreach (var dig in new[] { "FT8", "FT4", "RTTY", "PSK", "PSK31", "PSK63", "JS8", "DIGI", "JT65", "JT9", "SSTV", "OLIVIA", "MFSK", "VARAC", "FT8/FT4" })
                if (tokens.Contains(dig)) return "usb";
            if (tokens.Contains("LSB")) return "lsb";
            if (tokens.Contains("USB")) return "usb";
            if (tokens.Contains("AM")) return "am";
            if (tokens.Contains("FM")) return "fm";
            if (tokens.Contains("SSB")) return khz < 10000 ? "lsb" : "usb";

            decimal[] ft8 = { 1840m, 3573m, 5357m, 7074m, 10136m, 14074m, 18100m, 21074m, 24915m, 28074m, 3575m, 7047.5m, 14080m, 21140m, 28180m };
            foreach (var f in ft8) if (Math.Abs(khz - f) <= 3m) return "usb";

            decimal[,] cw =
            {
                { 1800m, 1838m }, { 3500m, 3570m }, { 7000m, 7040m }, { 10100m, 10130m }, { 14000m, 14070m },
                { 18068m, 18095m }, { 21000m, 21070m }, { 24890m, 24915m }, { 28000m, 28070m },
            };
            for (int i = 0; i < cw.GetLength(0); i++)
                if (khz >= cw[i, 0] && khz < cw[i, 1]) return "cw";

            if (khz >= 5250m && khz <= 5450m) return "usb";
            if (khz < 1800m) return "am";
            return khz < 10000m ? "lsb" : "usb";
        }
    }

    // ======================================================================
    // Hulpvenster met een eigen webpagina (SSTV en FT8/FT4).
    // De decoders draaien in sstv.html / ft8.html; audio komt van de WebSDR-aftap.
    // ======================================================================
    public class ToolForm : Form
    {
        private readonly MainForm _main;
        private readonly WebView2 _web;
        private readonly string _htmlFile;
        private readonly string _envFolder;
        private string _saveDir;
        private bool _ready;
        private readonly Label _status;
        private readonly Timer _watch;
        private string _stage = Lang.T("starten", "starting");

        public static string SstvDir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "SDR Twente SSTV"); }
        }
        public static string CwDir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "SDR Twente CW"); }
        }
        public static string RttyDir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "SDR Twente RTTY"); }
        }
        public static string PacketDir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "SDR Twente Packet"); }
        }
        public static string FaxDir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "SDR Twente Weerfax"); }
        }
        public static string Ft8Dir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "SDR Twente FT8"); }
        }

        public ToolForm(MainForm main, Icon icon, string title, string htmlFile, string envFolder, string saveDir)
        {
            _main = main;
            _htmlFile = htmlFile;
            _envFolder = envFolder;
            _saveDir = saveDir;
            try
            {
                if (File.Exists(DirSettingFile))
                {
                    string d = File.ReadAllText(DirSettingFile).Trim();
                    if (d.Length > 0 && Directory.Exists(d)) _saveDir = d;
                }
            }
            catch (Exception) { }
            Text = title + " - " + AppInfo.Title;
            Size = new Size(1100, 780);
            MinimumSize = new Size(640, 480);
            StartPosition = FormStartPosition.CenterScreen;
            if (icon != null) Icon = icon;
            BackColor = Color.FromArgb(28, 31, 38);

            _web = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.FromArgb(28, 31, 38) };
            Controls.Add(_web);
            // melding over het venster heen zolang de pagina niet geladen is (of als er iets misgaat)
            _status = new Label
            {
                Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = Color.Gainsboro, BackColor = Color.FromArgb(28, 31, 38),
                Font = new Font("Segoe UI", 11f), Text = title + Lang.T(" wordt geladen...", " is loading..."),
                Padding = new Padding(40),
            };
            _status.Click += (s, e) => { if (_ready) _status.Visible = false; };
            Controls.Add(_status);
            _status.BringToFront();
            _watch = new Timer { Interval = 12000 };
            _watch.Tick += (s, e) =>
            {
                _watch.Stop();
                if (!_ready)
                    ShowStatus(Lang.T("Het venster laadt niet: het blijft hangen bij \"", "The window is not loading: it is stuck at \"") + _stage + "\".\n\n" +
                        Lang.T("Sluit dit venster en open het opnieuw. Helpt dat niet, maak dan een schermafdruk van deze melding.", "Close this window and open it again. If that does not help, take a screenshot of this message."));
            };
            Load += async (s, e) => { _watch.Start(); await InitAsync(); };
            FormClosed += (s, e) => { _watch.Stop(); _watch.Dispose(); };
        }

        private void ShowStatus(string text)
        {
            if (IsDisposed) return;
            _status.Text = text + (_ready ? Lang.T("\n\n(Klik om deze melding te sluiten.)", "\n\n(Click to close this message.)") : "");
            _status.Visible = true;
            _status.BringToFront();
        }

        private string DirSettingFile
        {
            get { return Path.Combine(Util.DataDir, "map-" + _envFolder + ".txt"); }
        }

        private static string UniquePath(string dir, string name, string ext)
        {
            string p = Path.Combine(dir, name + ext);
            for (int i = 2; File.Exists(p) && i < 1000; i++) p = Path.Combine(dir, name + "_" + i + ext);
            return p;
        }

        private void ChooseDir()
        {
            using (var dlg = new FolderBrowserDialog())
            {
                dlg.Description = Lang.T("Kies de map waarin de afbeeldingen worden opgeslagen (ook bij automatisch opslaan):", "Choose the folder where the pictures are saved (also when saving automatically):");
                dlg.ShowNewFolderButton = true;
                try { Directory.CreateDirectory(_saveDir); dlg.SelectedPath = _saveDir; } catch (Exception) { }
                if (dlg.ShowDialog(this) != DialogResult.OK || string.IsNullOrEmpty(dlg.SelectedPath)) return;
                _saveDir = dlg.SelectedPath;
                try
                {
                    Directory.CreateDirectory(Util.DataDir);
                    File.WriteAllText(DirSettingFile, _saveDir);
                }
                catch (Exception) { }
                Post("dir:" + _saveDir);
                Post(Lang.T("info:Afbeeldingen worden voortaan opgeslagen in: ", "info:Pictures will now be saved in: ") + _saveDir);
            }
        }

        private void DeleteFile(string path)
        {
            try
            {
                string full = Path.GetFullPath(path);
                string ext = Path.GetExtension(full).ToLowerInvariant();
                if (!File.Exists(full) || (ext != ".png" && ext != ".jpg" && ext != ".jpeg")) return;
                if (MessageBox.Show(this, Lang.T("Het plaatje is uit de lijst gehaald.\n\nOok het opgeslagen bestand naar de Prullenbak verplaatsen?\n\n", "The picture has been removed from the list.\n\nAlso move the saved file to the Recycle Bin?\n\n") + full,
                        Lang.T("Plaatje weggooien", "Discard picture"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(full,
                    Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                    Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
                Post(Lang.T("info:Bestand naar de Prullenbak verplaatst: ", "info:File moved to the Recycle Bin: ") + full);
            }
            catch (Exception ex)
            {
                Post(Lang.T("info:Verwijderen mislukt: ", "info:Deleting failed: ") + ex.Message);
            }
        }

        private async Task InitAsync()
        {
            try
            {
                _stage = Lang.T("WebView2 starten", "starting WebView2");
                var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(Util.DataDir, _envFolder));
                _stage = Lang.T("WebView2 koppelen", "connecting WebView2");
                await _web.EnsureCoreWebView2Async(env);
                _web.CoreWebView2.ProcessFailed += (s, e) =>
                {
                    _ready = false;
                    ShowStatus(Lang.T("Het venster is vastgelopen (", "The window has crashed (") + e.ProcessFailedKind + Lang.T(").\n\nSluit dit venster en open het opnieuw.", ").\n\nClose this window and open it again."));
                };
                _web.CoreWebView2.Settings.IsStatusBarEnabled = false;
                _web.CoreWebView2.WebMessageReceived += OnMessage;
                _web.CoreWebView2.NavigationCompleted += (s, e) =>
                {
                    _ready = e.IsSuccess;
                    if (_ready) { _status.Visible = false; Post("dir:" + _saveDir); }
                    else ShowStatus(Lang.T("De pagina ", "The page ") + _htmlFile + Lang.T(" kon niet worden geladen (", " could not be loaded (") + e.WebErrorStatus + ").");
                };
                _stage = Lang.T("pagina laden", "loading page");
                string html = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, _htmlFile);
                if (File.Exists(html))
                    _web.CoreWebView2.Navigate(new Uri(html).AbsoluteUri + "?lang=" + Lang.Code);
                else
                    _web.CoreWebView2.NavigateToString("<body style='background:#1c1f26;color:#ddd;font-family:Segoe UI'>" +
                        "<h3>" + _htmlFile + Lang.T(" ontbreekt</h3><p>Voer het installatiebestand opnieuw uit.</p></body>", " is missing</h3><p>Run the installation file again.</p></body>"));
            }
            catch (Exception ex)
            {
                ShowStatus(Lang.T("Venster kon niet starten (", "Window could not be started (") + _stage + "):\n" + ex.Message);
            }
        }

        // audio van de WebSDR doorgeven: "<tag>:<samplefrequentie>:<base64>"
        public void PushAudio(string msg)
        {
            if (!_ready || IsDisposed) return;
            try { _web.CoreWebView2.PostWebMessageAsString(msg); } catch (Exception) { }
        }

        private void Post(string msg)
        {
            try { if (_ready) _web.CoreWebView2.PostWebMessageAsString(msg); } catch (Exception) { }
        }

        private static byte[] DataUrlBytes(string dataUrl)
        {
            int i = dataUrl.IndexOf("base64,", StringComparison.Ordinal);
            return Convert.FromBase64String(i >= 0 ? dataUrl.Substring(i + 7) : dataUrl);
        }

        private static string SafeName(string name)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            return name.Length == 0 ? Lang.T("bestand", "file") : name;
        }

        private void OnMessage(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            string m;
            try { m = e.TryGetWebMessageAsString(); } catch (Exception) { return; }
            if (m == null) return;

            if (m.StartsWith("jserror:"))
            {
                ShowStatus(Lang.T("Fout in ", "Error in ") + _htmlFile + ":\n" + m.Substring(8) + Lang.T("\n\nMaak een schermafdruk van deze melding.", "\n\nTake a screenshot of this message."));
                return;
            }

            if (m.StartsWith("save:") || m.StartsWith("autosave:"))
            {
                bool auto = m.StartsWith("autosave:");
                string rest = m.Substring(auto ? 9 : 5);
                int bar = rest.IndexOf('|');
                if (bar < 0) return;
                string name = SafeName(rest.Substring(0, bar));
                byte[] png;
                try { png = DataUrlBytes(rest.Substring(bar + 1)); } catch (Exception) { return; }
                try
                {
                    Directory.CreateDirectory(_saveDir);
                    if (auto)
                    {
                        string path = UniquePath(_saveDir, name, ".png");
                        File.WriteAllBytes(path, png);
                        Post("autosaved:" + rest.Substring(0, bar) + "|" + path);
                        return;
                    }
                    using (var dlg = new SaveFileDialog())
                    {
                        dlg.Title = Lang.T("Afbeelding opslaan", "Save picture");
                        dlg.InitialDirectory = _saveDir;
                        dlg.FileName = name + ".png";
                        dlg.Filter = Lang.T("PNG-afbeelding (*.png)|*.png|JPEG-afbeelding (*.jpg)|*.jpg", "PNG image (*.png)|*.png|JPEG image (*.jpg)|*.jpg");
                        if (dlg.ShowDialog(this) != DialogResult.OK) return;
                        if (dlg.FilterIndex == 2 || dlg.FileName.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase))
                        {
                            using (var ms = new MemoryStream(png))
                            using (var img = Image.FromStream(ms))
                                img.Save(dlg.FileName, System.Drawing.Imaging.ImageFormat.Jpeg);
                        }
                        else File.WriteAllBytes(dlg.FileName, png);
                        Post("saved:" + dlg.FileName);
                    }
                }
                catch (Exception ex) { Post(Lang.T("info:Opslaan mislukt: ", "info:Saving failed: ") + ex.Message); }
            }
            else if (m.StartsWith("savetext:"))
            {
                string rest = m.Substring(9);
                int bar = rest.IndexOf('|');
                if (bar < 0) return;
                try
                {
                    Directory.CreateDirectory(_saveDir);
                    using (var dlg = new SaveFileDialog())
                    {
                        dlg.Title = Lang.T("Lijst opslaan", "Save list");
                        dlg.InitialDirectory = _saveDir;
                        dlg.FileName = SafeName(rest.Substring(0, bar)) + ".txt";
                        dlg.Filter = Lang.T("Tekstbestand (*.txt)|*.txt", "Text file (*.txt)|*.txt");
                        if (dlg.ShowDialog(this) != DialogResult.OK) return;
                        File.WriteAllText(dlg.FileName, rest.Substring(bar + 1), new UTF8Encoding(true));
                        Post(Lang.T("info:Opgeslagen: ", "info:Saved: ") + dlg.FileName);
                    }
                }
                catch (Exception ex) { Post(Lang.T("info:Opslaan mislukt: ", "info:Saving failed: ") + ex.Message); }
            }
            else if (m.StartsWith("tune:"))
            {
                string[] p = m.Split(':');
                decimal khz;
                if (p.Length >= 3 && decimal.TryParse(p[1], NumberStyles.Float, Util.Inv, out khz))
                {
                    _main.TuneTo(khz, p[2]);
                    Post(Lang.T("info:Afgestemd op ", "info:Tuned to ") + Util.Khz(khz) + " kHz " + Util.ModeLabel(p[2]) + ".");
                }
            }
            else if (m.StartsWith("log:"))
            {
                // log:<audio-Hz>|<FT8/FT4>|<roepnaam>|<signaal>|<bericht>
                string[] p = m.Substring(4).Split(new[] { '|' }, 5);
                if (p.Length < 5) return;
                int hz;
                int.TryParse(p[0], NumberStyles.Integer, Util.Inv, out hz);
                decimal khz = _main.CurrentKhz + (_main.CurrentMode == "lsb" ? -hz : hz) / 1000m;     // kiesfrequentie + audiotoon (LSB: min)
                _main.LogStation(this, Math.Round(khz, 2), _main.CurrentMode, p[2], "", p[4], p[3]);
            }
            else if (m == "choosedir")
            {
                ChooseDir();
            }
            else if (m.StartsWith("delete:"))
            {
                DeleteFile(m.Substring(7));
            }
            else if (m == "opendir")
            {
                try
                {
                    Directory.CreateDirectory(_saveDir);
                    System.Diagnostics.Process.Start("explorer.exe", "\"" + _saveDir + "\"");
                }
                catch (Exception) { }
            }
        }
    }

    // ======================================================================
    // Hoofdvenster
    // ======================================================================
    // ------------------------------------------------------------------
    // USB-dongel (RTL-SDR Blog V3 / V4) via rtlsdr.dll van RTL-SDR Blog
    // ------------------------------------------------------------------
    internal static class RtlNative
    {
        private const string Dll = "rtlsdr.dll";
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern uint rtlsdr_get_device_count();
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern int rtlsdr_get_device_usb_strings(uint index, byte[] manufact, byte[] product, byte[] serial);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern int rtlsdr_open(out IntPtr dev, uint index);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern int rtlsdr_close(IntPtr dev);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern int rtlsdr_get_tuner_type(IntPtr dev);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern int rtlsdr_get_tuner_gains(IntPtr dev, int[] gains);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern int rtlsdr_set_tuner_gain_mode(IntPtr dev, int manual);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern int rtlsdr_set_tuner_gain(IntPtr dev, int gain);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern int rtlsdr_set_agc_mode(IntPtr dev, int on);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern int rtlsdr_set_sample_rate(IntPtr dev, uint rate);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern int rtlsdr_set_center_freq(IntPtr dev, uint freq);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern int rtlsdr_set_freq_correction(IntPtr dev, int ppm);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern int rtlsdr_set_bias_tee(IntPtr dev, int on);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern int rtlsdr_get_direct_sampling(IntPtr dev);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern int rtlsdr_reset_buffer(IntPtr dev);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern int rtlsdr_read_sync(IntPtr dev, byte[] buf, int len, out int nRead);

        public static string Str(byte[] b)
        {
            int n = Array.IndexOf(b, (byte)0);
            if (n < 0) n = b.Length;
            return Encoding.ASCII.GetString(b, 0, n).Trim();
        }

        public static string TunerName(int t)
        {
            switch (t)
            {
                case 1: return "E4000";
                case 2: return "FC0012";
                case 3: return "FC0013";
                case 4: return "FC2580";
                case 5: return "R820T";
                case 6: return "R828D";
                default: return Lang.T("onbekend", "unknown");
            }
        }

        // Herkent de dongel aan de USB-teksten die RTL-SDR Blog in de EEPROM zet.
        public static string ModelName(string manufact, string product, int tuner)
        {
            if (product.IndexOf("Blog V4L", StringComparison.OrdinalIgnoreCase) >= 0) return "RTL-SDR Blog V4L";
            if (product.IndexOf("Blog V4", StringComparison.OrdinalIgnoreCase) >= 0) return "RTL-SDR Blog V4";
            if (manufact.IndexOf("RTLSDRBlog", StringComparison.OrdinalIgnoreCase) >= 0) return "RTL-SDR Blog V3";
            return "RTL-SDR (tuner " + TunerName(tuner) + ")";
        }

        // Uitleg bij een foutcode van rtlsdr_open (libusb-codes).
        public static string OpenError(int r)
        {
            switch (r)
            {
                case -3: return Lang.T("Geen toegang tot de dongel (fout -3). Installeer de WinUSB-driver met Zadig, of start het programma opnieuw.", "No access to the dongle (error -3). Install the WinUSB driver with Zadig, or restart the program.");
                case -4: return Lang.T("De dongel is losgekoppeld (fout -4).", "The dongle has been disconnected (error -4).");
                case -5: return Lang.T("De dongel is niet gevonden (fout -5).", "The dongle was not found (error -5).");
                case -6: return Lang.T("De dongel is al in gebruik door een ander programma, bijvoorbeeld SDR# of SDR++ (fout -6). Sluit dat programma eerst.", "The dongle is already in use by another program, for example SDR# or SDR++ (error -6). Close that program first.");
                case -12: return Lang.T("De dongel heeft nog niet de juiste driver (fout -12). Installeer de WinUSB-driver met Zadig (zie Help).", "The dongle does not have the right driver yet (error -12). Install the WinUSB driver with Zadig (see Help).");
                default: return Lang.T("De dongel kon niet worden geopend (fout ", "The dongle could not be opened (error ") + r + Lang.T("). Controleer de WinUSB-driver (Zadig) en of geen ander programma de dongel gebruikt.", "). Check the WinUSB driver (Zadig) and whether another program is using the dongle.");
            }
        }
    }

    // Informatie over een gevonden dongel
    internal class UsbDongleInfo
    {
        public string Model = "";
        public string Tuner = "";
        public int[] Gains = new int[0];   // in tienden van dB
        public string Error;               // null = gelukt
    }

    // Signaalbewerking: 8-bit IQ op 960 kHz -> mengen -> decimeren naar 48 kHz -> demoduleren -> geluid.
    // Bevat geen aanroepen naar de dongel, zodat het los te testen is.
    internal class UsbDsp
    {
        public const int InRate = 960000;
        public const int AudioRate = 48000;
        public const int FftSize = 1024;

        private static readonly float[] Lut = MakeLut();
        private static float[] MakeLut()
        {
            var t = new float[256];
            for (int i = 0; i < 256; i++) t[i] = (i - 127.4f) / 128f;
            return t;
        }

        // decimeerfilters: 960k -> 192k (/5) -> 48k (/4)
        private readonly Fir _decA = new Fir(Lowpass(31, 30000.0 / 960000.0, 0), 5);   // cutoff 30 kHz bij 960 kHz
        private readonly Fir _decB = new Fir(Lowpass(63, 12000.0 / 192000.0, 0), 4);           // cutoff 12 kHz bij 192 kHz
        private Fir _chan;
        private string _mode = "";

        // menger (NCO)
        private double _rotRe = 1, _rotIm = 0, _stepRe = 1, _stepIm = 0;
        private double _offsetHz = double.NaN;

        // demodulatie
        private float _prevRe, _prevIm;   // FM
        private float _dc;                 // AM gelijkspanning
        private float _lp;                 // FM laagdoorlaat
        private double _cwPh;              // CW toon
        private float _env = 0.01f;        // AGC
        private int _hang;
        private double _pwr;               // kanaalvermogen (S-meter)
        private int _pwrN;

        // waterval
        private readonly float[] _fRe = new float[FftSize], _fIm = new float[FftSize];
        private readonly double[] _acc = new double[FftSize];
        private static readonly float[] Win = MakeWindow();
        private int _fftFill = -1, _fftCount, _specGap;
        private byte[] _specLine;

        public double LastDbfs = -150;

        private static float[] MakeWindow()
        {
            var w = new float[FftSize];
            for (int i = 0; i < FftSize; i++) w[i] = (float)(0.5 - 0.5 * Math.Cos(2 * Math.PI * i / (FftSize - 1)));
            return w;
        }

        // windowed-sinc laagdoorlaatfilter; cutoff als fractie van de samplefrequentie, shift in fractie (complexe verschuiving)
        public static float[] Lowpass(int n, double cutoff, double shift)
        {
            return MakeTaps(n, cutoff, shift)[0];
        }

        // [0] = reeel deel, [1] = imaginair deel van de filtercoefficienten
        public static float[][] MakeTaps(int n, double cutoff, double shift)
        {
            var re = new float[n];
            var im = new float[n];
            double sum = 0;
            var h = new double[n];
            int m = n - 1;
            for (int i = 0; i < n; i++)
            {
                double x = i - m / 2.0;
                double s = Math.Abs(x) < 1e-9 ? 2 * cutoff : Math.Sin(2 * Math.PI * cutoff * x) / (Math.PI * x);
                double w = 0.42 - 0.5 * Math.Cos(2 * Math.PI * i / m) + 0.08 * Math.Cos(4 * Math.PI * i / m);   // Blackman
                h[i] = s * w;
                sum += h[i];
            }
            for (int i = 0; i < n; i++)
            {
                double x = i - m / 2.0;
                double v = h[i] / sum;
                re[i] = (float)(v * Math.Cos(2 * Math.PI * shift * x));
                im[i] = (float)(v * Math.Sin(2 * Math.PI * shift * x));
            }
            return new float[][] { re, im };
        }

        // Kanaalfilter per mode (bij 48 kHz)
        private static Fir ChannelFilter(string mode)
        {
            double fs = AudioRate;
            switch (mode)
            {
                case "usb": return new Fir(MakeTaps(255, 1250 / fs, 1550 / fs), 1);     // 300..2800 Hz
                case "lsb": return new Fir(MakeTaps(255, 1250 / fs, -1550 / fs), 1);
                case "cw": return new Fir(MakeTaps(383, 250 / fs, 0), 1);               // 500 Hz breed
                case "fm": return new Fir(MakeTaps(127, 6000 / fs, 0), 1);
                default: return new Fir(MakeTaps(191, 4500 / fs, 0), 1);               // AM: 9 kHz breed
            }
        }

        // offsetHz = afgestemde frequentie min middenfrequentie van de dongel
        public void SetTune(double offsetHz, string mode)
        {
            if (mode != _mode)
            {
                _mode = mode;
                _chan = ChannelFilter(mode);
                _env = 0.01f; _hang = 0; _dc = 0; _lp = 0;
            }
            if (offsetHz != _offsetHz)
            {
                _offsetHz = offsetHz;
                double w = -2 * Math.PI * offsetHz / InRate;
                _stepRe = Math.Cos(w);
                _stepIm = Math.Sin(w);
            }
        }

        // Verwerkt n bytes (n/2 IQ-paren). Geeft het aantal geluidssamples terug dat in audio[] is gezet.
        public int Process(byte[] iq, int n, short[] audio)
        {
            if (_chan == null) SetTune(0, "am");
            int outN = 0;
            double rr = _rotRe, ri = _rotIm, sr = _stepRe, si = _stepIm;
            float aRe, aIm, bRe, bIm, cRe, cIm;
            for (int k = 0; k + 1 < n; k += 2)
            {
                float xr = Lut[iq[k]], xi = Lut[iq[k + 1]];

                // waterval: elke ~25 ms een blok van 1024 samples
                if (_fftFill >= 0)
                {
                    _fRe[_fftFill] = xr * Win[_fftFill];
                    _fIm[_fftFill] = xi * Win[_fftFill];
                    if (++_fftFill == FftSize) { FinishFft(); _fftFill = -1; _specGap = 0; }
                }
                else if (++_specGap >= InRate / 40) _fftFill = 0;

                // mengen naar 0 Hz
                float mr = (float)(xr * rr - xi * ri);
                float mi = (float)(xr * ri + xi * rr);
                double t = rr * sr - ri * si;
                ri = rr * si + ri * sr;
                rr = t;

                if (!_decA.Push(mr, mi, out aRe, out aIm)) continue;
                if (!_decB.Push(aRe, aIm, out bRe, out bIm)) continue;
                _chan.Push(bRe, bIm, out cRe, out cIm);
                audio[outN++] = Demod(cRe, cIm);
            }
            // rotor normaliseren tegen afronding
            double mag = Math.Sqrt(rr * rr + ri * ri);
            _rotRe = rr / mag;
            _rotIm = ri / mag;
            if (_pwrN > 0)
            {
                LastDbfs = 10 * Math.Log10(_pwr / _pwrN + 1e-20);
                _pwr = 0; _pwrN = 0;
            }
            return outN;
        }

        private short Demod(float re, float im)
        {
            _pwr += re * re + im * im;
            _pwrN++;
            float y;
            switch (_mode)
            {
                case "fm":
                    {
                        // fasedetector; 5 kHz zwaai geeft volle schaal
                        float dr = re * _prevRe + im * _prevIm;
                        float di = im * _prevRe - re * _prevIm;
                        _prevRe = re; _prevIm = im;
                        float f = (float)Math.Atan2(di, dr) * (AudioRate / (2f * (float)Math.PI * 5000f));
                        _lp += (f - _lp) * 0.33f;   // ca. 3 kHz laagdoorlaat / de-emphasis
                        y = _lp * 0.8f;
                        return Clip(y);
                    }
                case "usb":
                case "lsb":
                    y = re;
                    break;
                case "cw":
                    {
                        // signaal op de afstemfrequentie wordt een toon van 700 Hz
                        _cwPh += 2 * Math.PI * 700 / AudioRate;
                        if (_cwPh > Math.PI) _cwPh -= 2 * Math.PI;
                        y = (float)(re * Math.Cos(_cwPh) - im * Math.Sin(_cwPh));
                        break;
                    }
                default:
                    {
                        // AM (ook AM-sync): omhullende min gelijkspanning
                        float a = (float)Math.Sqrt(re * re + im * im);
                        _dc += (a - _dc) * 0.0005f;
                        y = a - _dc;
                        break;
                    }
            }
            return Clip(Agc(y));
        }

        // automatische versterking: snel omlaag, na 0,3 s langzaam omhoog
        private float Agc(float y)
        {
            const float target = 0.3f, maxGain = 3000f;
            float a = Math.Abs(y);
            if (a > _env) { _env += (a - _env) * 0.05f; _hang = AudioRate * 3 / 10; }
            else if (_hang > 0) _hang--;
            else _env *= 0.99997f;
            float env = Math.Max(_env, target / maxGain);
            return y * (target / env);
        }

        private static short Clip(float y)
        {
            if (y > 0.98f) y = 0.98f;
            else if (y < -0.98f) y = -0.98f;
            return (short)(y * 32767);
        }

        private void FinishFft()
        {
            var re = (float[])_fRe.Clone();
            var im = (float[])_fIm.Clone();
            Fft(re, im);
            for (int i = 0; i < FftSize; i++) _acc[i] += re[i] * re[i] + im[i] * im[i];
            if (++_fftCount < 4) return;
            // 0 = laagste frequentie (midden - 480 kHz), FftSize-1 = hoogste
            var line = new byte[FftSize];
            double norm = 1.0 / (_fftCount * (FftSize * 0.375) * FftSize);
            for (int i = 0; i < FftSize; i++)
            {
                int src = (i + FftSize / 2) % FftSize;
                double db = 10 * Math.Log10(_acc[src] * norm + 1e-20);
                int v = (int)Math.Round((db + 140) * 2);
                line[i] = (byte)(v < 0 ? 0 : (v > 255 ? 255 : v));
                _acc[src] = 0;
            }
            _fftCount = 0;
            _specLine = line;
        }

        // nieuwe watervallijn (dB = waarde/2 - 140), of null
        public byte[] TakeSpectrum()
        {
            var l = _specLine;
            _specLine = null;
            return l;
        }

        private static void Fft(float[] re, float[] im)
        {
            int n = re.Length;
            for (int i = 1, j = 0; i < n; i++)
            {
                int bit = n >> 1;
                for (; (j & bit) != 0; bit >>= 1) j ^= bit;
                j ^= bit;
                if (i < j)
                {
                    float t = re[i]; re[i] = re[j]; re[j] = t;
                    t = im[i]; im[i] = im[j]; im[j] = t;
                }
            }
            for (int len = 2; len <= n; len <<= 1)
            {
                double ang = -2 * Math.PI / len;
                float wr = (float)Math.Cos(ang), wi = (float)Math.Sin(ang);
                for (int i = 0; i < n; i += len)
                {
                    float cr = 1, ci = 0;
                    for (int j = 0; j < len / 2; j++)
                    {
                        int a = i + j, b = i + j + len / 2;
                        float vr = re[b] * cr - im[b] * ci;
                        float vi = re[b] * ci + im[b] * cr;
                        re[b] = re[a] - vr; im[b] = im[a] - vi;
                        re[a] += vr; im[a] += vi;
                        float t = cr * wr - ci * wi;
                        ci = cr * wi + ci * wr;
                        cr = t;
                    }
                }
            }
        }

        // FIR-filter voor complexe samples met (optioneel) complexe coefficienten en decimatie
        private class Fir
        {
            private readonly float[] _hr, _hi;
            private readonly float[] _xr, _xi;
            private readonly int _n, _dec;
            private readonly bool _complex;
            private int _pos, _cnt;

            public Fir(float[] taps, int dec) : this(new float[][] { taps, null }, dec) { }

            public Fir(float[][] taps, int dec)
            {
                _hr = taps[0];
                _hi = taps[1];
                _n = _hr.Length;
                _complex = false;
                if (_hi != null)
                    for (int i = 0; i < _n; i++) if (Math.Abs(_hi[i]) > 1e-9f) { _complex = true; break; }
                _xr = new float[2 * _n];
                _xi = new float[2 * _n];
                _dec = dec;
            }

            public bool Push(float re, float im, out float oRe, out float oIm)
            {
                _pos = _pos == 0 ? _n - 1 : _pos - 1;
                _xr[_pos] = _xr[_pos + _n] = re;
                _xi[_pos] = _xi[_pos + _n] = im;
                if (++_cnt < _dec) { oRe = oIm = 0; return false; }
                _cnt = 0;
                float sr = 0, si = 0;
                int p = _pos;
                if (_complex)
                {
                    for (int k = 0; k < _n; k++, p++)
                    {
                        sr += _xr[p] * _hr[k] - _xi[p] * _hi[k];
                        si += _xr[p] * _hi[k] + _xi[p] * _hr[k];
                    }
                }
                else
                {
                    for (int k = 0; k < _n; k++, p++)
                    {
                        sr += _xr[p] * _hr[k];
                        si += _xi[p] * _hr[k];
                    }
                }
                oRe = sr; oIm = si;
                return true;
            }
        }
    }

    // Leest de dongel uit in een eigen thread en levert geluid, watervallijnen en signaalsterkte.
    // Alle aanroepen naar de dongel gebeuren in die thread (behalve openen en sluiten).
    internal class UsbReceiver
    {
        public const int SpanHz = UsbDsp.InRate;
        private const int ReadLen = 65536;           // ca. 34 ms bij 960 kHz
        private const int OffsetHz = 150000;         // afgestemde frequentie ligt naast het midden (geen DC-piek)

        private IntPtr _dev = IntPtr.Zero;
        private System.Threading.Thread _thread;
        private volatile bool _stop;
        private readonly UsbDsp _dsp = new UsbDsp();
        private readonly object _lock = new object();

        private long _tunedHz = 198000;
        private string _mode = "am";
        private int _gain = -1;      // tienden van dB, -1 = automatisch
        private int _ppm;
        private bool _bias;
        private bool _dirtyFreq = true, _dirtyGain = true, _dirtyPpm = true, _dirtyBias = true;
        private long _centerHz;
        private int[] _gains = new int[0];

        public string Model = "";
        public string Tuner = "";
        public volatile bool DirectSampling;
        public int ActualGain;       // tienden van dB (laatst ingesteld)

        // gebeurtenissen (komen uit de leesthread)
        public event Action<short[], int> Audio;                 // samples, aantal
        public event Action<long, long, byte[]> Spectrum;        // midden (Hz), afgestemd (Hz), lijn
        public event Action<double> Level;                       // geschat dBm
        public event Action<string> Failed;

        public bool Running { get { return _thread != null; } }
        public long CenterHz { get { return System.Threading.Interlocked.Read(ref _centerHz); } }

        // Zoekt de eerste dongel, opent hem kort en leest gegevens uit.
        public static UsbDongleInfo Probe()
        {
            var info = new UsbDongleInfo();
            try
            {
                uint count = RtlNative.rtlsdr_get_device_count();
                if (count == 0)
                {
                    info.Error = Lang.T("Geen RTL-SDR-dongel gevonden.\n\nZit de dongel in een USB-poort? Is de WinUSB-driver met Zadig geinstalleerd? (zie Help)", "No RTL-SDR dongle found.\n\nIs the dongle plugged into a USB port? Has the WinUSB driver been installed with Zadig? (see Help)");
                    return info;
                }
                IntPtr dev;
                int r = RtlNative.rtlsdr_open(out dev, 0);
                if (r < 0 || dev == IntPtr.Zero)
                {
                    info.Error = RtlNative.OpenError(r);
                    return info;
                }
                try { Describe(dev, info); }
                finally { RtlNative.rtlsdr_close(dev); }
            }
            catch (DllNotFoundException)
            {
                info.Error = Lang.T("Het bestand rtlsdr.dll ontbreekt in de programmamap.\nVoer het installatiebestand opnieuw uit (het haalt de RTL-SDR Blog-driver op).", "The file rtlsdr.dll is missing from the program folder.\nRun the installation file again (it downloads the RTL-SDR Blog driver).");
            }
            catch (BadImageFormatException)
            {
                info.Error = Lang.T("Het bestand rtlsdr.dll past niet bij deze Windows-versie (32/64 bit).\nVoer het installatiebestand opnieuw uit.", "The file rtlsdr.dll does not match this Windows version (32/64 bit).\nRun the installation file again.");
            }
            catch (Exception ex)
            {
                info.Error = Lang.T("Fout bij het zoeken van de dongel: ", "Error while looking for the dongle: ") + ex.Message;
            }
            return info;
        }

        private static void Describe(IntPtr dev, UsbDongleInfo info)
        {
            var m = new byte[256]; var p = new byte[256]; var s = new byte[256];
            RtlNative.rtlsdr_get_device_usb_strings(0, m, p, s);
            int tuner = RtlNative.rtlsdr_get_tuner_type(dev);
            info.Tuner = RtlNative.TunerName(tuner);
            info.Model = RtlNative.ModelName(RtlNative.Str(m), RtlNative.Str(p), tuner);
            int n = RtlNative.rtlsdr_get_tuner_gains(dev, null);
            if (n > 0)
            {
                var g = new int[n];
                RtlNative.rtlsdr_get_tuner_gains(dev, g);
                info.Gains = g;
            }
        }

        // Opent de dongel en start het uitlezen. Geeft null bij succes, anders een foutmelding.
        public string Start()
        {
            if (Running) return null;
            var info = new UsbDongleInfo();
            try
            {
                if (RtlNative.rtlsdr_get_device_count() == 0)
                    return Lang.T("Geen RTL-SDR-dongel gevonden.\n\nZit de dongel in een USB-poort? Is de WinUSB-driver met Zadig geinstalleerd? (zie Help)", "No RTL-SDR dongle found.\n\nIs the dongle plugged into a USB port? Has the WinUSB driver been installed with Zadig? (see Help)");
                IntPtr dev;
                int r = RtlNative.rtlsdr_open(out dev, 0);
                if (r < 0 || dev == IntPtr.Zero) return RtlNative.OpenError(r);
                _dev = dev;
                Describe(dev, info);
                Model = info.Model;
                Tuner = info.Tuner;
                _gains = info.Gains;
                RtlNative.rtlsdr_set_agc_mode(dev, 0);                 // RTL-AGC uit (werkt niet goed op de V4)
                r = RtlNative.rtlsdr_set_sample_rate(dev, (uint)UsbDsp.InRate);
                if (r < 0) { Close(); return Lang.T("De dongel accepteert de samplefrequentie niet (fout ", "The dongle does not accept the sample rate (error ") + r + ")."; }
            }
            catch (DllNotFoundException)
            {
                Close();
                return Lang.T("Het bestand rtlsdr.dll ontbreekt in de programmamap.\nVoer het installatiebestand opnieuw uit (het haalt de RTL-SDR Blog-driver op).", "The file rtlsdr.dll is missing from the program folder.\nRun the installation file again (it downloads the RTL-SDR Blog driver).");
            }
            catch (BadImageFormatException)
            {
                Close();
                return Lang.T("Het bestand rtlsdr.dll past niet bij deze Windows-versie (32/64 bit).\nVoer het installatiebestand opnieuw uit.", "The file rtlsdr.dll does not match this Windows version (32/64 bit).\nRun the installation file again.");
            }
            catch (Exception ex)
            {
                Close();
                return Lang.T("Fout bij openen van de dongel: ", "Error opening the dongle: ") + ex.Message;
            }
            lock (_lock) { _dirtyFreq = _dirtyGain = _dirtyPpm = _dirtyBias = true; _centerHz = 0; }
            _stop = false;
            _thread = new System.Threading.Thread(Run) { IsBackground = true, Name = "RTL-SDR", Priority = System.Threading.ThreadPriority.AboveNormal };
            _thread.Start();
            return null;
        }

        public void Stop()
        {
            var t = _thread;
            if (t == null) return;
            _stop = true;
            try { t.Join(2000); } catch (Exception) { }
            _thread = null;
            Close();
        }

        private void Close()
        {
            if (_dev == IntPtr.Zero) return;
            try
            {
                if (_bias) RtlNative.rtlsdr_set_bias_tee(_dev, 0);
                RtlNative.rtlsdr_close(_dev);
            }
            catch (Exception) { }
            _dev = IntPtr.Zero;
        }

        public void SetFrequency(long hz, string mode)
        {
            lock (_lock) { _tunedHz = hz; _mode = mode; _dirtyFreq = true; }
        }

        public void SetGain(int tenthsDb) { lock (_lock) { _gain = tenthsDb; _dirtyGain = true; } }
        public void SetPpm(int ppm) { lock (_lock) { _ppm = ppm; _dirtyPpm = true; } }
        public void SetBias(bool on) { lock (_lock) { _bias = on; _dirtyBias = true; } }

        // Middenfrequentie van de dongel: alleen verzetten als de afgestemde frequentie buiten beeld raakt.
        public static long ChooseCenter(long tuned, long center)
        {
            long d = tuned - center;
            if (center > 0 && Math.Abs(d) >= 20000 && Math.Abs(d) <= 430000) return center;
            return tuned + OffsetHz;
        }

        private void ApplyPending()
        {
            long tuned; string mode; bool df, dg, dp, db; int gain, ppm; bool bias;
            lock (_lock)
            {
                tuned = _tunedHz; mode = _mode; gain = _gain; ppm = _ppm; bias = _bias;
                df = _dirtyFreq; dg = _dirtyGain; dp = _dirtyPpm; db = _dirtyBias;
                _dirtyFreq = _dirtyGain = _dirtyPpm = _dirtyBias = false;
            }
            if (dp)
            {
                RtlNative.rtlsdr_set_freq_correction(_dev, ppm);   // -2 = al zo ingesteld
                _centerHz = 0;                                      // opnieuw afstemmen
                df = true;
            }
            if (db) RtlNative.rtlsdr_set_bias_tee(_dev, bias ? 1 : 0);
            if (dg)
            {
                if (gain < 0 || _gains.Length == 0)
                {
                    RtlNative.rtlsdr_set_tuner_gain_mode(_dev, 0);
                    ActualGain = -1;
                }
                else
                {
                    int best = _gains[0];
                    foreach (int g in _gains) if (Math.Abs(g - gain) < Math.Abs(best - gain)) best = g;
                    RtlNative.rtlsdr_set_tuner_gain_mode(_dev, 1);
                    RtlNative.rtlsdr_set_tuner_gain(_dev, best);
                    ActualGain = best;
                }
            }
            if (df)
            {
                long c = ChooseCenter(tuned, _centerHz);
                if (c != _centerHz)
                {
                    int r = RtlNative.rtlsdr_set_center_freq(_dev, (uint)c);
                    System.Threading.Interlocked.Exchange(ref _centerHz, c);
                    DirectSampling = RtlNative.rtlsdr_get_direct_sampling(_dev) > 0;
                    if (r < 0) { var f = Failed; if (f != null) f(Lang.T("De dongel kan niet afstemmen op ", "The dongle cannot tune to ") + (c / 1000) + Lang.T(" kHz (fout ", " kHz (error ") + r + ")."); }
                }
                _dsp.SetTune(tuned - c, mode);
            }
        }

        private void Run()
        {
            var buf = new byte[ReadLen];
            var audio = new short[ReadLen / 2 / 20 + 16];
            try
            {
                ApplyPending();
                RtlNative.rtlsdr_reset_buffer(_dev);
                int errors = 0;
                while (!_stop)
                {
                    ApplyPending();
                    int got;
                    int r = RtlNative.rtlsdr_read_sync(_dev, buf, ReadLen, out got);
                    if (r < 0 || got <= 0)
                    {
                        if (++errors >= 5) { var f = Failed; if (f != null) f(Lang.T("De verbinding met de dongel is verbroken (fout ", "The connection to the dongle was lost (error ") + r + Lang.T("). Is hij losgetrokken?", "). Has it been unplugged?")); return; }
                        System.Threading.Thread.Sleep(50);
                        continue;
                    }
                    errors = 0;
                    int n = _dsp.Process(buf, got, audio);
                    var a = Audio;
                    if (a != null && n > 0)
                    {
                        var copy = new short[n];
                        Array.Copy(audio, copy, n);
                        a(copy, n);
                    }
                    var line = _dsp.TakeSpectrum();
                    var sp = Spectrum;
                    if (line != null && sp != null)
                    {
                        long tuned;
                        lock (_lock) tuned = _tunedHz;
                        sp(CenterHz, tuned, line);
                    }
                    var lv = Level;
                    if (lv != null) lv(EstimateDbm(_dsp.LastDbfs));
                }
            }
            catch (Exception ex)
            {
                var f = Failed;
                if (f != null) f(Lang.T("Fout bij het uitlezen van de dongel: ", "Error reading from the dongle: ") + ex.Message);
            }
        }

        // Ruwe schatting van de signaalsterkte in dBm (de dongel is niet geijkt).
        private double EstimateDbm(double dbfs)
        {
            double g = DirectSampling ? 0 : (ActualGain < 0 ? 30 : ActualGain / 10.0);
            return dbfs - g - 10;
        }
    }

    public class MainForm : Form
    {
        // Standaard: WebSDR Twente. In het tabblad Opties kan de gebruiker een ander adres invullen.
        private const string DefaultUrl = "http://websdr.ewi.utwente.nl:8901/";
        private string _sdrUrl = LoadSdrUrl();
        private string BaseUrl { get { return _sdrUrl; } }
        private bool IsDefaultSdr { get { return string.Equals(_sdrUrl, DefaultUrl, StringComparison.OrdinalIgnoreCase); } }
        private string SdrName
        {
            get
            {
                if (_usbMode) return _usbModel.Length > 0 ? _usbModel : Lang.T("USB-dongel (RTL-SDR)", "USB dongle (RTL-SDR)");
                return IsDefaultSdr ? "WebSDR Twente" : SdrHost(_sdrUrl);
            }
        }
        private ComboBox _tbSdrUrl;
        private const int MemoryCount = 40;
        private static readonly CultureInfo Inv = Util.Inv;
        private static readonly string[] Modes = Util.Modes;

        private static readonly Preset[] Presets =
        {
            new Preset("BBC Radio 4 - 198 kHz AM",      198.0,  "am"),
            new Preset(Lang.T("Lange golf NDB - 300 kHz CW", "Longwave NDB - 300 kHz CW"),   300.0,  "cw"),
            new Preset(Lang.T("Middengolf - 747 kHz AM", "Medium wave - 747 kHz AM"),       747.0,  "am"),
            new Preset("160 m - 1840 kHz LSB",         1840.0,  "lsb"),
            new Preset("80 m - 3650 kHz LSB",          3650.0,  "lsb"),
            new Preset("80 m FT8 - 3573 kHz USB",      3573.0,  "usb"),
            new Preset("60 m - 5360 kHz USB",          5360.0,  "usb"),
            new Preset(Lang.T("49 m omroep - 6070 kHz AM", "49 m broadcast - 6070 kHz AM"),    6070.0,  "am"),
            new Preset("40 m - 7100 kHz LSB",          7100.0,  "lsb"),
            new Preset("40 m FT8 - 7074 kHz USB",      7074.0,  "usb"),
            new Preset(Lang.T("41 m omroep - 7300 kHz AM", "41 m broadcast - 7300 kHz AM"),    7300.0,  "am"),
            new Preset(Lang.T("31 m omroep - 9500 kHz AM", "31 m broadcast - 9500 kHz AM"),    9500.0,  "am"),
            new Preset(Lang.T("Tijdsein - 10000 kHz AM", "Time signal - 10000 kHz AM"),     10000.0,  "am"),
            new Preset("30 m CW - 10110 kHz",         10110.0,  "cw"),
            new Preset("20 m - 14200 kHz USB",        14200.0,  "usb"),
            new Preset("20 m FT8 - 14074 kHz USB",    14074.0,  "usb"),
            new Preset("17 m - 18130 kHz USB",        18130.0,  "usb"),
            new Preset("15 m - 21250 kHz USB",        21250.0,  "usb"),
            new Preset("CB 27 MHz - 27185 kHz FM",    27185.0,  "fm"),
            new Preset("10 m - 28500 kHz USB",        28500.0,  "usb"),
        };

        private static readonly string[] StepNames = { "10 Hz", "100 Hz", "500 Hz", "1 kHz", "5 kHz", "9 kHz", "10 kHz", "100 kHz" };
        private static readonly decimal[] StepValues = { 0.01m, 0.1m, 0.5m, 1m, 5m, 9m, 10m, 100m };

        private static readonly Color BgDark = Color.FromArgb(32, 36, 44);
        private static readonly Color BtnDark = Color.FromArgb(55, 60, 72);
        private static readonly Color Accent = Color.FromArgb(30, 110, 200);
        private static readonly Color Orange = Color.FromArgb(215, 120, 30);

        private WebView2 _web;
        private Button _btnPower;
        private NumericUpDown _numFreq;
        private Label _lblFreqDisplay;
        private Label _lblUtc;
        private Label _lblStatus;
        private ComboBox _cmbPreset;
        private ComboBox _cmbStep;
        private CheckBox _chkMute;
        private CheckBox _chkShowSite;
        private CheckBox _chkCrop;
        private NumericUpDown _numCropTop;
        private NumericUpDown _numCropBottom;
        private TrackBar _trkSquelch;
        private Label _lblSquelch;
        private TrackBar _trkVolume;
        private Label _lblVolume;
        private Button _btnRec;
        private int _squelchLevel;          // 0 = uit, 1..9 = S1..S9, 10..13 = S9+10..S9+40
        private bool _squelchOpen = true;   // geluid komt door (melding van de pagina)
        private bool _siteSquelch;          // geen S-meter: de aan/uit-squelch van de WebSDR wordt gebruikt
        private Panel _memStrip;
        private TabControl _tabs;           // Condities, Frequentie, Opties, Notch
        private SplitContainer _lowSplit;   // onder de geheugentoetsen: tabbladen boven, DX-cluster onder
        private int _tabsHeight;            // door de gebruiker gesleepte hoogte bij Opties (0 = automatisch)
        private int _tabsHeightSmall;       // idem bij Condities, Frequentie en Notch
        private bool _tabsDragging;
        private bool _sqLoading;
        private Timer _cropTimer;
        private bool _recording;
        private FileStream _recStream;
        private string _recPath;
        private bool _recWav;
        private int _recRate = 48000;
        private long _recBytes;
        private DateTime _recStart;
        private Timer _recTimer;
        private Timer _recEndTimer;
        private SplitContainer _rightSplit;
        private bool _userSizedSplit;
        private SMeter _smeter;
        private Timer _smeterTimer;
        private bool _smeterBusy;
        private HfConditionsView _hf;
        private HelpForm _helpForm;
        private QrzForm _qrzForm;

        public void OpenQrz(string call)
        {
            if (_qrzForm == null || _qrzForm.IsDisposed)
            {
                _qrzForm = new QrzForm(Icon);
                _qrzForm.FormClosed += (s, e) => { _qrzForm = null; };
                _qrzForm.Show();
            }
            else
            {
                if (_qrzForm.WindowState == FormWindowState.Minimized) _qrzForm.WindowState = FormWindowState.Normal;
                _qrzForm.Activate();
            }
            _qrzForm.Lookup(call, false);
        }

        private DistanceForm _distForm;
        private Label _lblHome;

        public void ShowDistance(string call, string country, double lat, double lon)
        {
            if (double.IsNaN(lat) || double.IsNaN(lon)) return;
            if (!HomeLocation.IsSet && !AskHome()) return;
            if (_distForm == null || _distForm.IsDisposed)
            {
                _distForm = new DistanceForm(Icon);
                _distForm.FormClosed += (s, e) => { _distForm = null; };
                _distForm.HomeChanged += (s, e) => UpdateHomeLabel();
            }
            // alleen van WebSDR Twente is de plaats bekend; de dongel staat bij de gebruiker zelf
            _distForm.ShowStation(QrzForm.CleanCall(call), country, lat, lon, !_usbMode && IsDefaultSdr, 52.239, 6.857, "WebSDR Twente");
            if (!_distForm.Visible) _distForm.Show();
            if (_distForm.WindowState == FormWindowState.Minimized) _distForm.WindowState = FormWindowState.Normal;
            _distForm.Activate();
        }

        private bool AskHome()
        {
            using (var f = new LocationForm(Icon))
                if (f.ShowDialog(this) != DialogResult.OK) return false;
            UpdateHomeLabel();
            return true;
        }

        private void UpdateHomeLabel()
        {
            if (_lblHome != null) _lblHome.Text = HomeLocation.Text;
        }

        private ToolForm _sstvForm;
        private ToolForm _ft8Form;
        private ToolForm _cwForm;
        private ToolForm _rttyForm;
        private ToolForm _packetForm;
        private ToolForm _faxForm;
        private DxClusterView _dx;
        private RadioButton[] _modeButtons;
        private SplitContainer _split;
        private TuningKnob _knob;
        private Button _btnSave;
        private Button[] _memButtons;
        private ToolTip _tips;
        private LogbookForm _logForm;

        private Timer _pollTimer;
        private Timer _tuneTimer;
        private Timer _clockTimer;

        private readonly MemorySlot[] _memories = new MemorySlot[MemoryCount];
        private bool _storeMode;
        private bool _receiverOn;
        private bool _webReady;
        private bool _pageLoaded;
        private bool _updatingFromPage;
        private bool _polling;
        private DateTime _lastUserChange = DateTime.MinValue;
        private string _currentMode = "am";

        // USB-dongel (RTL-SDR Blog V3 / V4): bron van de ontvangst naast de WebSDR
        private bool _usbMode;
        private UsbReceiver _usb;
        private int _usbGain = -1;          // tienden van dB, -1 = automatisch
        private int _usbPpm;
        private bool _usbBias;
        private volatile float _usbDbm = float.NaN;
        private long _usbLastCenter;
        private string _usbModel = "";
        private RadioButton _rbSrcWeb;
        private RadioButton _rbSrcUsb;
        private Label _lblUsb;
        private ComboBox _cmbUsbGain;
        private NumericUpDown _numUsbPpm;
        private CheckBox _chkUsbBias;
        private bool _usbLoading;
        // versterkingsstappen van de R820T/R828D-tuner (tienden van dB); na koppelen die van de dongel zelf
        private int[] _usbGains = { 0, 9, 14, 27, 37, 77, 87, 125, 144, 157, 166, 197, 207, 229, 254, 280, 297, 328, 338, 364, 372, 386, 402, 421, 434, 439, 445, 480, 496 };

        public MainForm()
        {
            Text = AppInfo.Title;
            MinimumSize = new Size(360, 700);
            Size = new Size(1440, 920);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 9.5f);
            KeyPreview = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            for (int i = 0; i < MemoryCount; i++) _memories[i] = new MemorySlot();
            _tips = new ToolTip();

            BuildUi();
            LoadSettings();
            LoadUsbSettings();
            UpdateSquelchLabel();
            LoadMemories();
            LoadAudioSettings();
            Logbook.Load();
            RefreshMemoryButtons();

            _pollTimer = new Timer();
            _pollTimer.Interval = 700;
            _pollTimer.Tick += async (s, e) =>
            {
                if (_polling) return;
                _polling = true;
                try { await PollPageAsync(); }
                finally { _polling = false; }
            };

            // Bundelt snelle draaibewegingen tot maximaal ~7 afstemopdrachten per seconde
            _tuneTimer = new Timer();
            _tuneTimer.Interval = 150;
            _tuneTimer.Tick += async (s, e) =>
            {
                _tuneTimer.Stop();
                await TuneAsync();
            };

            _clockTimer = new Timer();
            _clockTimer.Interval = 1000;
            _clockTimer.Tick += (s, e) => { _lblUtc.Text = "UTC " + DateTime.UtcNow.ToString("yyyy-MM-dd  HH:mm:ss", Inv); };
            _clockTimer.Start();

            // S-meter vijf keer per seconde bijwerken
            _smeterTimer = new Timer { Interval = 200 };
            _smeterTimer.Tick += async (s, e) =>
            {
                if (_smeterBusy) return;
                _smeterBusy = true;
                try { await UpdateSmeterAsync(); }
                finally { _smeterBusy = false; }
            };
            _smeterTimer.Start();

            _cropTimer = new Timer { Interval = 700 };
            _cropTimer.Tick += async (s, e) => { _cropTimer.Stop(); await ApplyCropAsync(); };

            _recTimer = new Timer { Interval = 1000 };
            _recTimer.Tick += (s, e) => UpdateRecButton();
            _recEndTimer = new Timer { Interval = 3000 };
            _recEndTimer.Tick += (s, e) => { _recEndTimer.Stop(); FinishRecording(true); };

            Shown += (s, e) =>
            {
                using (var n = new StartupNotice(Icon)) n.ShowDialog(this);
                if (Updater.AutoCheck)
                {
                    var t = new Timer { Interval = 4000 };
                    t.Tick += async (s2, e2) => { t.Stop(); t.Dispose(); await Updater.CheckAsync(this, true); };
                    t.Start();
                }
            };

            Load += async (s, e) =>
            {
                try { _split.SplitterDistance = 320; } catch (Exception) { }
                // waterval: iets meer dan een kwart van de hoogte; daaronder propagatie en DX-cluster
                try { _rightSplit.SplitterDistance = (int)(_rightSplit.Height * 0.28); } catch (Exception) { }
                try { _rightSplit.Panel1MinSize = 120; } catch (Exception) { }
                LayoutMemoryStrip();
                await InitWebViewAsync();
            };
            FormClosing += (s, e) =>
            {
                if (_recording) FinishRecording(false);
                StopUsb();
                SaveUsbSettings();
                SaveSettings();
                SaveAudioSettings();
                SaveMemories();
            };
            KeyDown += OnFormKeyDown;
        }

        // ------------------------------------------------------------------
        // Publieke functies (gebruikt door het logboekvenster)
        // ------------------------------------------------------------------
        public decimal CurrentKhz { get { return _numFreq.Value; } }
        public string CurrentMode { get { return _currentMode; } }

        public async void TuneTo(decimal khz, string mode)
        {
            if (khz < _numFreq.Minimum) khz = _numFreq.Minimum;
            if (khz > _numFreq.Maximum) khz = _numFreq.Maximum;
            _updatingFromPage = true;
            _numFreq.Value = khz;
            if (Array.IndexOf(Modes, mode) >= 0) { _currentMode = mode; SelectModeButton(mode); }
            _updatingFromPage = false;
            _lastUserChange = DateTime.Now;
            if (!_receiverOn) SetStatus(Lang.T("Ingesteld op ", "Set to ") + Util.Khz(khz) + Lang.T(" kHz. Zet de ontvanger aan om te luisteren.", " kHz. Switch the receiver on to listen."));
            await TuneAsync();
        }

        public void LogCurrentStation(IWin32Window owner)
        {
            LogStation(owner, _numFreq.Value, _currentMode, "", "", "");
        }

        public void LogStation(IWin32Window owner, decimal khz, string mode, string station, string land, string note, string signaal = "")
        {
            var entry = new LogEntry
            {
                Utc = DateTime.UtcNow,
                Khz = khz,
                Mode = mode,
                Station = station ?? "",
                Land = land ?? "",
                Opmerking = note ?? "",
                Signaal = signaal ?? "",
            };
            using (var d = new LogEntryDialog(entry, true))
            {
                if (d.ShowDialog(owner ?? this) == DialogResult.OK)
                {
                    Logbook.Entries.Add(entry);
                    try
                    {
                        Logbook.Save();
                        SetStatus(Lang.T("Gelogd: ", "Logged: ") + Util.Khz(entry.Khz) + " kHz " + Util.ModeLabel(entry.Mode) +
                                  (entry.Station.Length > 0 ? " - " + entry.Station : "") + ".");
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show(this, Lang.T("Logboek opslaan mislukt: ", "Saving the logbook failed: ") + ex.Message, Lang.T("Fout", "Error"),
                            MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
            }
        }

        private async Task OpenSstvAsync()
        {
            if (_sstvForm == null || _sstvForm.IsDisposed)
            {
                _sstvForm = new ToolForm(this, Icon, Lang.T("SSTV-ontvangst", "SSTV reception"), "sstv.html", "WebView2-sstv", ToolForm.SstvDir);
                _sstvForm.FormClosed += async (s, e) =>
                {
                    _sstvForm = null;
                    if (_webReady && _pageLoaded) await RunJsAsync("window.__sdrFeed ? window.__sdrFeed('sstv', false) : ''");
                };
                _sstvForm.Show();
            }
            else
            {
                if (_sstvForm.WindowState == FormWindowState.Minimized) _sstvForm.WindowState = FormWindowState.Normal;
                _sstvForm.Activate();
            }
            await EnableSstvFeedAsync();
            if (!_receiverOn) SetStatus(Lang.T("SSTV-venster geopend. Zet de ontvanger aan en stem af op een SSTV-frequentie.", "SSTV window opened. Switch the receiver on and tune to an SSTV frequency."));
        }

        private async Task EnableSstvFeedAsync()
        {
            if (!_webReady || !_pageLoaded) return;
            if (_sstvForm != null) await RunJsAsync("window.__sdrFeed ? window.__sdrFeed('sstv', true) : 'noscript'");
            if (_ft8Form != null) await RunJsAsync("window.__sdrFeed ? window.__sdrFeed('ft8', true) : 'noscript'");
            if (_cwForm != null) await RunJsAsync("window.__sdrFeed ? window.__sdrFeed('cw', true) : 'noscript'");
            if (_rttyForm != null) await RunJsAsync("window.__sdrFeed ? window.__sdrFeed('rtty', true) : 'noscript'");
            if (_packetForm != null) await RunJsAsync("window.__sdrFeed ? window.__sdrFeed('packet', true) : 'noscript'");
            if (_faxForm != null) await RunJsAsync("window.__sdrFeed ? window.__sdrFeed('fax', true) : 'noscript'");
        }

        private async Task OpenCwAsync()
        {
            if (_cwForm == null || _cwForm.IsDisposed)
            {
                _cwForm = new ToolForm(this, Icon, Lang.T("CW-decoder", "CW decoder"), "cw.html", "WebView2-cw", ToolForm.CwDir);
                _cwForm.Size = new Size(1100, 700);
                _cwForm.FormClosed += async (s, e) =>
                {
                    _cwForm = null;
                    if (_webReady && _pageLoaded) await RunJsAsync("window.__sdrFeed ? window.__sdrFeed('cw', false) : ''");
                };
                _cwForm.Show();
            }
            else
            {
                if (_cwForm.WindowState == FormWindowState.Minimized) _cwForm.WindowState = FormWindowState.Normal;
                _cwForm.Activate();
            }
            await EnableSstvFeedAsync();
            if (!_receiverOn) SetStatus(Lang.T("CW-venster geopend. Zet de ontvanger aan en stem af op een telegrafiesignaal (mode CW).", "CW window opened. Switch the receiver on and tune to a telegraphy signal (mode CW)."));
        }

        private async Task OpenRttyAsync()
        {
            if (_rttyForm == null || _rttyForm.IsDisposed)
            {
                _rttyForm = new ToolForm(this, Icon, Lang.T("RTTY-decoder", "RTTY decoder"), "rtty.html", "WebView2-rtty", ToolForm.RttyDir);
                _rttyForm.Size = new Size(1150, 720);
                _rttyForm.FormClosed += async (s, e) =>
                {
                    _rttyForm = null;
                    if (_webReady && _pageLoaded) await RunJsAsync("window.__sdrFeed ? window.__sdrFeed('rtty', false) : ''");
                };
                _rttyForm.Show();
            }
            else
            {
                if (_rttyForm.WindowState == FormWindowState.Minimized) _rttyForm.WindowState = FormWindowState.Normal;
                _rttyForm.Activate();
            }
            await EnableSstvFeedAsync();
            if (!_receiverOn) SetStatus(Lang.T("RTTY-venster geopend. Zet de ontvanger aan en stem af op een RTTY-signaal (USB of LSB).", "RTTY window opened. Switch the receiver on and tune to an RTTY signal (USB or LSB)."));
        }

        private async Task OpenPacketAsync()
        {
            if (_packetForm == null || _packetForm.IsDisposed)
            {
                _packetForm = new ToolForm(this, Icon, Lang.T("Packetradio op HF", "Packet radio on HF"), "packet.html", "WebView2-packet", ToolForm.PacketDir);
                _packetForm.Size = new Size(1150, 720);
                _packetForm.FormClosed += async (s, e) =>
                {
                    _packetForm = null;
                    if (_webReady && _pageLoaded) await RunJsAsync("window.__sdrFeed ? window.__sdrFeed('packet', false) : ''");
                };
                _packetForm.Show();
            }
            else
            {
                if (_packetForm.WindowState == FormWindowState.Minimized) _packetForm.WindowState = FormWindowState.Normal;
                _packetForm.Activate();
            }
            await EnableSstvFeedAsync();
            if (!_receiverOn) SetStatus(Lang.T("Packetvenster geopend. Zet de ontvanger aan en kies in het venster een frequentie.", "Packet window opened. Switch the receiver on and choose a frequency in the window."));
        }

        private async Task OpenFaxAsync()
        {
            if (_faxForm == null || _faxForm.IsDisposed)
            {
                _faxForm = new ToolForm(this, Icon, Lang.T("Weerfax", "Weather fax"), "fax.html", "WebView2-fax", ToolForm.FaxDir);
                _faxForm.FormClosed += async (s, e) =>
                {
                    _faxForm = null;
                    if (_webReady && _pageLoaded) await RunJsAsync("window.__sdrFeed ? window.__sdrFeed('fax', false) : ''");
                };
                _faxForm.Show();
            }
            else
            {
                if (_faxForm.WindowState == FormWindowState.Minimized) _faxForm.WindowState = FormWindowState.Normal;
                _faxForm.Activate();
            }
            await EnableSstvFeedAsync();
            if (!_receiverOn) SetStatus(Lang.T("Weerfax-venster geopend. Zet de ontvanger aan en kies een weerfax-zender.", "Weather fax window opened. Switch the receiver on and choose a weather fax transmitter."));
        }

        private async Task OpenFt8Async()
        {
            if (_ft8Form == null || _ft8Form.IsDisposed)
            {
                _ft8Form = new ToolForm(this, Icon, "FT8 / FT4", "ft8.html", "WebView2-ft8", ToolForm.Ft8Dir);
                _ft8Form.FormClosed += async (s, e) =>
                {
                    _ft8Form = null;
                    if (_webReady && _pageLoaded) await RunJsAsync("window.__sdrFeed ? window.__sdrFeed('ft8', false) : ''");
                };
                _ft8Form.Show();
            }
            else
            {
                if (_ft8Form.WindowState == FormWindowState.Minimized) _ft8Form.WindowState = FormWindowState.Normal;
                _ft8Form.Activate();
            }
            await EnableSstvFeedAsync();
            if (!_receiverOn) SetStatus(Lang.T("FT8/FT4-venster geopend. Zet de ontvanger aan en stem af op een FT8-frequentie (USB).", "FT8/FT4 window opened. Switch the receiver on and tune to an FT8 frequency (USB)."));
        }

        // Andere taal kiezen: vragen, bewaren en het programma opnieuw starten.
        // Instellingen, geheugen en een lopende opname worden bij het sluiten bewaard.
        private bool SwitchLanguage(string code)
        {
            string q = code == "en"
                ? "Switch to English?\n\nThe program will restart."
                : "Overschakelen naar Nederlands?\n\nHet programma start opnieuw.";
            if (_recording) q += code == "en" ? "\nThe current recording will be stopped and saved." : "\nDe lopende opname wordt gestopt en opgeslagen.";
            if (MessageBox.Show(this, q, "Taal / Language", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return false;
            if (!Lang.Save(code))
            {
                MessageBox.Show(this, Lang.T("De taalkeuze kon niet worden opgeslagen.", "The language choice could not be saved."),
                    "Taal / Language", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            Application.Restart();
            return true;
        }

        private void OpenHelp()
        {
            if (_helpForm == null || _helpForm.IsDisposed)
            {
                _helpForm = new HelpForm(Icon);
                _helpForm.Show(this);
            }
            else
            {
                if (_helpForm.WindowState == FormWindowState.Minimized) _helpForm.WindowState = FormWindowState.Normal;
                _helpForm.Activate();
            }
        }

        private void OpenLogbook()
        {
            if (_logForm == null || _logForm.IsDisposed)
            {
                _logForm = new LogbookForm(this);
                _logForm.Show(this);
            }
            else
            {
                if (_logForm.WindowState == FormWindowState.Minimized) _logForm.WindowState = FormWindowState.Normal;
                _logForm.Activate();
            }
        }

        private void OnFormKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.F1) { OpenHelp(); e.Handled = true; }
            else if (e.KeyCode == Keys.F2) { LogCurrentStation(this); e.Handled = true; }
            else if (e.KeyCode == Keys.F3) { OpenLogbook(); e.Handled = true; }
            else if (e.KeyCode == Keys.F4) { OpenSstvAsync(); e.Handled = true; }
            else if (e.KeyCode == Keys.F5) { OpenFt8Async(); e.Handled = true; }
            else if (e.KeyCode == Keys.F6) { OpenCwAsync(); e.Handled = true; }
            else if (e.KeyCode == Keys.F7) { OpenFaxAsync(); e.Handled = true; }
            else if (e.KeyCode == Keys.F8) { OpenRttyAsync(); e.Handled = true; }
            else if (e.KeyCode == Keys.F9) { OpenPacketAsync(); e.Handled = true; }
            else if (e.Control && e.KeyCode == Keys.S) { SetStoreMode(!_storeMode); e.Handled = true; }
            else if (e.KeyCode == Keys.Escape && _storeMode) { SetStoreMode(false); e.Handled = true; }
        }

        // ------------------------------------------------------------------
        // Gebruikersinterface
        // ------------------------------------------------------------------
        private void BuildUi()
        {
            _split = new SplitContainer();
            _split.Dock = DockStyle.Fill;
            _split.FixedPanel = FixedPanel.Panel1;
            _split.Panel1.BackColor = BgDark;
            Controls.Add(_split);

            // -- tabbladen: staan rechts onder de geheugentoetsen (zie PlaceTabs) --
            var tabs = new TabControl { Dock = DockStyle.Fill, Padding = new Point(16, 6) };
            _tabs = tabs;
            var tabMem = new TabPage(Lang.T("Condities", "Conditions")) { BackColor = BgDark, ForeColor = Color.Gainsboro };
            var tabFreq = new TabPage(Lang.T("Frequentie", "Frequency")) { BackColor = BgDark, ForeColor = Color.Gainsboro };
            var tabOpt = new TabPage(Lang.T("Opties", "Options")) { BackColor = BgDark, ForeColor = Color.Gainsboro };
            tabs.TabPages.Add(tabMem);
            tabs.TabPages.Add(tabFreq);
            tabs.TabPages.Add(tabOpt);
            var tabAudio = new TabPage("Notch") { BackColor = BgDark, ForeColor = Color.Gainsboro };
            tabs.TabPages.Add(tabAudio);

            // -- linkerkant: altijd zichtbaar -----------------------------
            var top = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(10, 10, 10, 4),
                BackColor = BgDark,
                ForeColor = Color.Gainsboro,
            };
            _split.Panel1.Controls.Add(top);

            _btnPower = new Button
            {
                Text = Lang.T("\u25B6  Ontvanger AAN", "\u25B6  Receiver ON"),
                Width = 190, Height = 52,
                Font = new Font("Segoe UI", 11.5f, FontStyle.Bold),
                BackColor = Color.FromArgb(40, 140, 70),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Margin = new Padding(0, 0, 4, 0),
            };
            _btnPower.FlatAppearance.BorderSize = 0;
            _btnPower.Click += (s, e) => TogglePower();
            var btnHelp = new Button
            {
                Text = "?", Width = 48, Height = 52,
                Font = new Font("Segoe UI", 16f, FontStyle.Bold),
                BackColor = Color.FromArgb(55, 60, 72), ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat, Margin = Padding.Empty,
            };
            btnHelp.FlatAppearance.BorderSize = 0;
            btnHelp.Click += (s, e) => OpenHelp();
            _tips.SetToolTip(btnHelp, Lang.T("Help en uitleg (F1)", "Help and explanation (F1)"));
            var powerRow = new FlowLayoutPanel { Width = 290, Height = 52, Margin = new Padding(0, 0, 0, 8) };
            powerRow.Controls.Add(_btnPower);
            // taalknop: toont de taal waarnaar je overschakelt
            var btnLang = new Button
            {
                Text = Lang.IsEnglish ? "NL" : "EN", Width = 44, Height = 52,
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                BackColor = Color.FromArgb(55, 60, 72), ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat, Margin = new Padding(0, 0, 4, 0),
            };
            btnLang.FlatAppearance.BorderSize = 0;
            btnLang.Click += (s, e) => SwitchLanguage(Lang.IsEnglish ? "nl" : "en");
            _tips.SetToolTip(btnLang, Lang.IsEnglish ? "Overschakelen naar Nederlands" : "Switch to English");
            powerRow.Controls.Add(btnLang);
            powerRow.Controls.Add(btnHelp);
            top.Controls.Add(powerRow);

            _lblFreqDisplay = new Label
            {
                Width = 290, Height = 46,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Consolas", 18f, FontStyle.Bold),
                BackColor = Color.Black,
                ForeColor = Color.FromArgb(80, 255, 120),
                Margin = Padding.Empty,
            };
            top.Controls.Add(_lblFreqDisplay);

            _lblUtc = new Label
            {
                Width = 290, Height = 20,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Consolas", 9.75f, FontStyle.Bold),
                BackColor = Color.Black,
                ForeColor = Color.FromArgb(150, 255, 175),
                Margin = new Padding(0, 0, 0, 6),
                Text = "UTC",
            };
            top.Controls.Add(_lblUtc);

            // analoge S-meter
            _smeter = new SMeter { Width = 290, Height = 96, Margin = new Padding(0, 0, 0, 6) };
            _tips.SetToolTip(_smeter, Lang.T("S-meter: signaalsterkte van de WebSDR (S9 = -73 dBm, 6 dB per S-punt).", "S-meter: signal strength of the WebSDR (S9 = -73 dBm, 6 dB per S-unit)."));
            top.Controls.Add(_smeter);

            // draaiknop + stapgrootte
            var knobRow = new FlowLayoutPanel { Width = 290, Height = 154, Margin = Padding.Empty };
            _knob = new TuningKnob { Margin = new Padding(0, 0, 8, 0), BackColor = BgDark };
            _knob.Stepped += (s, n) => StepFrequency(n);
            _tips.SetToolTip(_knob, Lang.T("Draai met de muis (slepen), het scrollwiel of de pijltjestoetsen.", "Turn with the mouse (drag), the scroll wheel or the arrow keys."));
            knobRow.Controls.Add(_knob);

            var knobSide = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, Width = 128, Height = 150, Margin = Padding.Empty };
            knobSide.Controls.Add(new Label { Text = Lang.T("Stapgrootte", "Step size"), Width = 124, Height = 20, ForeColor = Color.FromArgb(150, 190, 255), Margin = new Padding(0, 14, 0, 0) });
            _cmbStep = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 124 };
            _cmbStep.Items.AddRange(StepNames);
            _cmbStep.SelectedIndex = 3;
            knobSide.Controls.Add(_cmbStep);
            var fine = new FlowLayoutPanel { Width = 128, Height = 36, Margin = new Padding(0, 6, 0, 0) };
            var bDown = MakeButton("<", 58); bDown.Margin = new Padding(0, 0, 4, 0);
            var bUp = MakeButton(">", 58); bUp.Margin = Padding.Empty;
            bDown.Click += (s, e) => StepFrequency(-1);
            bUp.Click += (s, e) => StepFrequency(1);
            fine.Controls.Add(bDown); fine.Controls.Add(bUp);
            knobSide.Controls.Add(fine);
            knobSide.Controls.Add(new Label { Text = Lang.T("Draai, scroll of\ngebruik pijltjes", "Turn, scroll or\nuse arrow keys"), Width = 124, Height = 36, ForeColor = Color.Gray, Font = new Font("Segoe UI", 8f) });
            knobRow.Controls.Add(knobSide);
            top.Controls.Add(knobRow);

            // modulatie
            var modePanel = new FlowLayoutPanel { Width = 290, Height = 66, Margin = new Padding(0, 4, 0, 4) };
            _modeButtons = new RadioButton[Modes.Length];
            for (int i = 0; i < Modes.Length; i++)
            {
                string m = Modes[i];
                var rb = new RadioButton
                {
                    Text = Util.ModeLabel(m),
                    Appearance = Appearance.Button,
                    TextAlign = ContentAlignment.MiddleCenter,
                    Width = 90, Height = 28,
                    Margin = new Padding(0, 0, 4, 4),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = BtnDark,
                    ForeColor = Color.White,
                    Tag = m,
                    Checked = (m == _currentMode),
                };
                rb.FlatAppearance.CheckedBackColor = Accent;
                rb.CheckedChanged += async (s, e) =>
                {
                    var r = (RadioButton)s;
                    if (!r.Checked || _updatingFromPage) return;
                    _currentMode = (string)r.Tag;
                    _lastUserChange = DateTime.Now;
                    await TuneAsync();
                };
                _modeButtons[i] = rb;
                modePanel.Controls.Add(rb);
            }
            top.Controls.Add(modePanel);

            // logboekknoppen
            var logRow = new FlowLayoutPanel { Width = 290, Height = 38, Margin = new Padding(0, 0, 0, 2) };
            var btnLog = new Button
            {
                Text = Lang.T("Station loggen (F2)", "Log station (F2)"),
                Width = 176, Height = 34,
                FlatStyle = FlatStyle.Flat,
                BackColor = Orange,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Margin = new Padding(0, 0, 4, 0),
            };
            btnLog.FlatAppearance.BorderSize = 0;
            btnLog.Click += (s, e) => LogCurrentStation(this);
            _tips.SetToolTip(btnLog, Lang.T("Slaat frequentie, mode en tijd (UTC) automatisch op; jij vult station en opmerkingen in.", "Stores frequency, mode and time (UTC) automatically; you fill in station and remarks."));
            var btnBook = MakeButton(Lang.T("Logboek (F3)", "Logbook (F3)"), 108);
            btnBook.Height = 34;
            btnBook.Margin = Padding.Empty;
            btnBook.Click += (s, e) => OpenLogbook();
            logRow.Controls.Add(btnLog);
            logRow.Controls.Add(btnBook);
            top.Controls.Add(logRow);

            // squelch-schuif: Uit, S1..S9, S9+10..S9+40
            var sqRow = new FlowLayoutPanel { Width = 290, Height = 32, Margin = new Padding(0, 2, 0, 0), WrapContents = false };
            sqRow.Controls.Add(new Label
            {
                Text = "Squelch", Width = 58, Height = 28,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = Color.Gainsboro, Margin = Padding.Empty,
            });
            _trkSquelch = new TrackBar
            {
                Minimum = 0, Maximum = 13, TickFrequency = 1, SmallChange = 1, LargeChange = 1,
                AutoSize = false, Width = 160, Height = 30,
                BackColor = BgDark, Margin = Padding.Empty,
            };
            _lblSquelch = new Label
            {
                Width = 70, Height = 28,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Consolas", 10f, FontStyle.Bold),
                BackColor = Color.Black, Margin = new Padding(2, 1, 0, 0),
            };
            var sqDelay = new Timer { Interval = 250 };
            sqDelay.Tick += async (s, e) => { sqDelay.Stop(); await ApplySquelchAsync(false); };
            _trkSquelch.ValueChanged += (s, e) =>
            {
                _squelchLevel = _trkSquelch.Value;
                _squelchOpen = true;
                UpdateSquelchLabel();
                if (_sqLoading) return;
                sqDelay.Stop(); sqDelay.Start();
            };
            string sqTip = Lang.T("Squelch: het geluid gaat pas open als het signaal op de S-meter boven deze stand komt.\n", "Squelch: the sound only opens when the signal on the S-meter rises above this level.\n") +
                           Lang.T("Helemaal links = uit. Groen = geluid open, grijs = dicht (alleen ruis).", "Far left = off. Green = sound open, grey = closed (noise only).");
            _tips.SetToolTip(_trkSquelch, sqTip);
            _tips.SetToolTip(_lblSquelch, sqTip);
            sqRow.Controls.Add(_trkSquelch);
            sqRow.Controls.Add(_lblSquelch);
            top.Controls.Add(sqRow);

            var audioRow = new FlowLayoutPanel { Width = 290, Height = 38, Margin = new Padding(0, 2, 0, 2) };
            _btnRec = new Button
            {
                Width = 290, Height = 34,
                FlatStyle = FlatStyle.Flat, ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Margin = Padding.Empty,
            };
            _btnRec.FlatAppearance.BorderSize = 0;
            _btnRec.Click += async (s, e) => await ToggleRecordAsync();
            _tips.SetToolTip(_btnRec, Lang.T("Neemt het geluid van de ontvanger op als MP3-bestand.", "Records the sound of the receiver as an MP3 file."));
            audioRow.Controls.Add(_btnRec);
            top.Controls.Add(audioRow);

            var digiRow = new FlowLayoutPanel { Width = 290, Height = 34, Margin = new Padding(0, 0, 0, 2) };
            var btnSstv = new Button
            {
                Text = Lang.T("SSTV-plaatjes (F4)", "SSTV pictures (F4)"), Width = 143, Height = 30,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                BackColor = Color.FromArgb(90, 60, 130), ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat, Margin = new Padding(0, 0, 4, 0),
            };
            btnSstv.FlatAppearance.BorderSize = 0;
            btnSstv.Click += async (s, e) => await OpenSstvAsync();
            _tips.SetToolTip(btnSstv, Lang.T("SSTV-ontvangst: plaatjes ontvangen en opslaan", "SSTV reception: receive and save pictures"));
            var btnFt8 = new Button
            {
                Text = "FT8 / FT4 (F5)", Width = 143, Height = 30,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                BackColor = Color.FromArgb(40, 110, 120), ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat, Margin = Padding.Empty,
            };
            btnFt8.FlatAppearance.BorderSize = 0;
            btnFt8.Click += async (s, e) => await OpenFt8Async();
            _tips.SetToolTip(btnFt8, Lang.T("FT8- en FT4-berichten decoderen", "Decode FT8 and FT4 messages"));
            digiRow.Controls.Add(btnSstv);
            digiRow.Controls.Add(btnFt8);
            top.Controls.Add(digiRow);

            var digiRow2 = new FlowLayoutPanel { Width = 290, Height = 34, Margin = new Padding(0, 0, 0, 2) };
            var btnCw = new Button
            {
                Text = Lang.T("CW-decoder (F6)", "CW decoder (F6)"), Width = 143, Height = 30,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                BackColor = Color.FromArgb(120, 95, 40), ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat, Margin = new Padding(0, 0, 4, 0),
            };
            btnCw.FlatAppearance.BorderSize = 0;
            btnCw.Click += async (s, e) => await OpenCwAsync();
            _tips.SetToolTip(btnCw, Lang.T("Morse (CW) omzetten naar tekst", "Convert Morse code (CW) to text"));
            var btnFax = new Button
            {
                Text = Lang.T("Weerfax (F7)", "Weather fax (F7)"), Width = 143, Height = 30,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                BackColor = Color.FromArgb(50, 90, 140), ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat, Margin = Padding.Empty,
            };
            btnFax.FlatAppearance.BorderSize = 0;
            btnFax.Click += async (s, e) => await OpenFaxAsync();
            _tips.SetToolTip(btnFax, Lang.T("Weerkaarten (HF-FAX) ontvangen en opslaan", "Receive and save weather charts (HF-FAX)"));
            digiRow2.Controls.Add(btnCw);
            digiRow2.Controls.Add(btnFax);
            top.Controls.Add(digiRow2);

            var digiRow3 = new FlowLayoutPanel { Width = 290, Height = 34, Margin = new Padding(0, 0, 0, 2) };
            var btnRtty = new Button
            {
                Text = Lang.T("RTTY-decoder (F8)", "RTTY decoder (F8)"), Width = 143, Height = 30,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                BackColor = Color.FromArgb(130, 60, 70), ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat, Margin = new Padding(0, 0, 4, 0),
            };
            btnRtty.FlatAppearance.BorderSize = 0;
            btnRtty.Click += async (s, e) => await OpenRttyAsync();
            _tips.SetToolTip(btnRtty, Lang.T("Radioteletype (RTTY) omzetten naar tekst: amateurs en weerberichten van DWD", "Convert radioteletype (RTTY) to text: amateurs and DWD weather reports"));
            var btnPacket = new Button
            {
                Text = Lang.T("Packetradio (F9)", "Packet radio (F9)"), Width = 143, Height = 30,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                BackColor = Color.FromArgb(55, 115, 65), ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat, Margin = Padding.Empty,
            };
            btnPacket.FlatAppearance.BorderSize = 0;
            btnPacket.Click += async (s, e) => await OpenPacketAsync();
            _tips.SetToolTip(btnPacket, Lang.T("Packetradio op HF (AX.25, 300 baud) meelezen", "Read packet radio on HF (AX.25, 300 baud)"));
            digiRow3.Controls.Add(btnRtty);
            digiRow3.Controls.Add(btnPacket);
            top.Controls.Add(digiRow3);

            // volumeschuif, onder de RTTY- en packetknop
            var volRow = new FlowLayoutPanel { Width = 290, Height = 32, Margin = new Padding(0, 2, 0, 0), WrapContents = false };
            volRow.Controls.Add(new Label
            {
                Text = "Volume", Width = 58, Height = 28,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = Color.Gainsboro, Margin = Padding.Empty,
            });
            _trkVolume = new TrackBar
            {
                Minimum = 0, Maximum = 100, Value = 100, TickFrequency = 10, SmallChange = 5, LargeChange = 10,
                AutoSize = false, Width = 160, Height = 30,
                BackColor = BgDark, Margin = Padding.Empty,
            };
            _lblVolume = new Label
            {
                Width = 70, Height = 28,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Consolas", 10f, FontStyle.Bold),
                BackColor = Color.Black, Margin = new Padding(2, 1, 0, 0),
            };
            // hooguit elke 60 ms doorgeven, zodat het geluid tijdens het slepen meeloopt
            var volDelay = new Timer { Interval = 60 };
            volDelay.Tick += async (s, e) => { volDelay.Stop(); await ApplyVolumeAsync(); };
            _trkVolume.ValueChanged += (s, e) => { UpdateVolumeLabel(); volDelay.Start(); };
            string volTip = Lang.T("Volume van de ontvanger. Opnamen en decoders houden altijd de volle geluidssterkte.", "Volume of the receiver. Recordings and decoders always keep the full sound level.");
            _tips.SetToolTip(_trkVolume, volTip);
            _tips.SetToolTip(_lblVolume, volTip);
            volRow.Controls.Add(_trkVolume);
            volRow.Controls.Add(_lblVolume);
            top.Controls.Add(volRow);
            UpdateVolumeLabel();
            UpdateSquelchLabel();
            UpdateRecButton();

            // -- tabblad Condities (HF-condities) --------------------------
            // de geheugentoetsen staan nu rechts, boven het DX-cluster (BuildMemoryStrip)
            var memPanel = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(6), AutoScroll = true };
            _hf = new HfConditionsView { BackColor = BgDark, Margin = Padding.Empty };
            _tips.SetToolTip(_hf, Lang.T("HF-condities van HamQSL.com. Rechtsklik: vernieuwen of website openen.", "HF conditions from HamQSL.com. Right-click: refresh or open website."));
            memPanel.Controls.Add(_hf);
            memPanel.Resize += (s, e) =>
            {
                _hf.Size = new Size(Math.Max(284, Math.Min(460, memPanel.ClientSize.Width - 24)), 132);
            };
            tabMem.Controls.Add(memPanel);

            // -- tabblad Frequentie ---------------------------------------
            var fTab = MakeTabFlow(tabFreq);
            var fPanel = MakeColumn(fTab);
            fPanel.Controls.Add(MakeHeader(Lang.T("Frequentie invoeren (kHz)", "Enter frequency (kHz)")));
            var freqRow = new FlowLayoutPanel { Width = 290, Height = 36, Margin = Padding.Empty };
            _numFreq = new NumericUpDown
            {
                Minimum = 0, Maximum = 30000, DecimalPlaces = 2, Increment = 1, Value = 198,
                Width = 160, Font = new Font("Consolas", 12f),
            };
            _numFreq.KeyDown += async (s, e) =>
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; _lastUserChange = DateTime.Now; await TuneAsync(); }
            };
            var btnTune = MakeButton(Lang.T("Afstemmen", "Tune"), 110);
            btnTune.Click += async (s, e) => { _lastUserChange = DateTime.Now; await TuneAsync(); };
            freqRow.Controls.Add(_numFreq);
            freqRow.Controls.Add(btnTune);
            fPanel.Controls.Add(freqRow);

            fPanel.Controls.Add(MakeHeader(Lang.T("Snelle stappen", "Quick steps")));
            var stepRow = new FlowLayoutPanel { Width = 290, Height = 34, Margin = Padding.Empty };
            foreach (var st in new[] { -10m, -1m, -0.1m, 0.1m, 1m, 10m })
                stepRow.Controls.Add(MakeStepButton(st));
            fPanel.Controls.Add(stepRow);

            fPanel = MakeColumn(fTab);
            fPanel.Controls.Add(MakeHeader(Lang.T("Voorkeuze / banden", "Presets / bands")));
            _cmbPreset = new ComboBox { Width = 284, DropDownStyle = ComboBoxStyle.DropDownList };
            foreach (var p in Presets) _cmbPreset.Items.Add(p.Naam);
            _cmbPreset.SelectedIndexChanged += (s, e) =>
            {
                if (_cmbPreset.SelectedIndex < 0) return;
                var p = Presets[_cmbPreset.SelectedIndex];
                TuneTo((decimal)p.Khz, p.Mode);
            };
            fPanel.Controls.Add(_cmbPreset);

            // -- tabblad Opties -------------------------------------------
            // kolommen naast elkaar; past dat niet in de breedte, dan komen ze onder elkaar
            var oTab = MakeTabFlow(tabOpt);
            var oPanel = MakeColumn(oTab);
            oPanel.Controls.Add(MakeHeader("Taal / Language"));
            var cmbLang = new ComboBox { Width = 284, DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(0, 0, 0, 8) };
            cmbLang.Items.Add("Nederlands");
            cmbLang.Items.Add("English");
            cmbLang.SelectedIndex = Lang.IsEnglish ? 1 : 0;
            cmbLang.SelectionChangeCommitted += (s, e) =>
            {
                string code = cmbLang.SelectedIndex == 1 ? "en" : "nl";
                if (code == Lang.Code) return;
                BeginInvoke(new Action(() =>
                {
                    if (!SwitchLanguage(code)) cmbLang.SelectedIndex = Lang.IsEnglish ? 1 : 0;
                }));
            };
            oPanel.Controls.Add(cmbLang);
            oPanel.Controls.Add(MakeHeader(Lang.T("Bron van de ontvangst", "Reception source")));
            _rbSrcWeb = new RadioButton { Text = Lang.T("WebSDR (adres hieronder)", "WebSDR (address below)"), Width = 284, Height = 22, ForeColor = Color.Gainsboro, Checked = true };
            _rbSrcUsb = new RadioButton { Text = Lang.T("USB-dongel (RTL-SDR Blog V3 / V4)", "USB dongle (RTL-SDR Blog V3 / V4)"), Width = 284, Height = 22, ForeColor = Color.Gainsboro };
            _rbSrcUsb.CheckedChanged += (s, e) => { if (!_usbLoading) SetSource(_rbSrcUsb.Checked); };
            _tips.SetToolTip(_rbSrcWeb, Lang.T("Luisteren via een WebSDR op internet (standaard WebSDR Twente).", "Listen via a WebSDR on the internet (WebSDR Twente by default)."));
            _tips.SetToolTip(_rbSrcUsb, Lang.T("Luisteren met een eigen RTL-SDR-dongel in een USB-poort van deze computer.", "Listen with your own RTL-SDR dongle in a USB port of this computer."));
            oPanel.Controls.Add(_rbSrcWeb);
            oPanel.Controls.Add(_rbSrcUsb);
            oPanel.Controls.Add(new Label { Text = Lang.T("Adres van de SDR-ontvanger:", "Address of the SDR receiver:"), AutoSize = true, ForeColor = Color.Gainsboro, Margin = new Padding(3, 6, 0, 2) });
            var urlBox = new FlowLayoutPanel { Width = 284, Height = 26, Margin = new Padding(0), WrapContents = false };
            _tbSdrUrl = new ComboBox { DropDownStyle = ComboBoxStyle.DropDown, Width = 252, Margin = new Padding(0, 1, 4, 0), MaxDropDownItems = 15 };
            FillSdrUrlList(true);
            _tbSdrUrl.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; ApplySdrUrl(_tbSdrUrl.Text); } };
            _tbSdrUrl.SelectionChangeCommitted += (s, e) =>
            {
                var item = _tbSdrUrl.SelectedItem as string;
                if (item != null) BeginInvoke(new Action(() => ApplySdrUrl(item)));
            };
            _tips.SetToolTip(_tbSdrUrl, Lang.T("Standaard: ", "Default: ") + DefaultUrl + Lang.T(" (WebSDR Twente).\nJe kunt ook een andere WebSDR invullen, bijvoorbeeld van websdr.org.\nDruk op Enter of Toepassen. Eerder gebruikte adressen kies je met het pijltje.", " (WebSDR Twente).\nYou can also enter another WebSDR, for example from websdr.org.\nPress Enter or Apply. Use the arrow to choose previously used addresses."));
            urlBox.Controls.Add(_tbSdrUrl);
            var btnUrlDel = MakeButton("X", 28);
            btnUrlDel.Margin = new Padding(0);
            btnUrlDel.Height = 23;
            btnUrlDel.Click += (s, e) => RemoveSdrUrl(_tbSdrUrl.Text);
            _tips.SetToolTip(btnUrlDel, Lang.T("Haal dit adres uit de lijst. WebSDR Twente blijft altijd in de lijst staan.", "Remove this address from the list. WebSDR Twente always stays in the list."));
            urlBox.Controls.Add(btnUrlDel);
            oPanel.Controls.Add(urlBox);
            var urlRow = new FlowLayoutPanel { Width = 284, Height = 32, Margin = new Padding(0, 2, 0, 8) };
            var btnUrlApply = MakeButton(Lang.T("Toepassen", "Apply"), 139);
            btnUrlApply.Margin = new Padding(0, 0, 6, 0);
            btnUrlApply.Click += (s, e) => ApplySdrUrl(_tbSdrUrl.Text);
            urlRow.Controls.Add(btnUrlApply);
            var btnUrlDefault = MakeButton(Lang.T("Standaard (Twente)", "Default (Twente)"), 139);
            btnUrlDefault.Margin = new Padding(0);
            btnUrlDefault.Click += (s, e) => ApplySdrUrl(DefaultUrl);
            urlRow.Controls.Add(btnUrlDefault);
            oPanel.Controls.Add(urlRow);
            BuildUsbOptions(MakeColumn(oTab));
            oPanel = MakeColumn(oTab);
            oPanel.Controls.Add(MakeHeader(Lang.T("Geluid en weergave", "Sound and display")));
            _chkMute = new CheckBox { Text = Lang.T("Geluid dempen (mute)", "Mute sound"), Width = 284, ForeColor = Color.Gainsboro };
            _chkMute.CheckedChanged += (s, e) => { if (_webReady) _web.CoreWebView2.IsMuted = _chkMute.Checked; };
            oPanel.Controls.Add(_chkMute);
            _chkShowSite = new CheckBox { Text = Lang.T("Toon rechterdeel (SDR, propagatie, DX)", "Show right-hand side (SDR, DX)"), Width = 284, Checked = true, ForeColor = Color.Gainsboro };
            _chkShowSite.CheckedChanged += (s, e) =>
            {
                _split.Panel2Collapsed = !_chkShowSite.Checked;
                PlaceTabs();
                if (!_chkShowSite.Checked) Width = 360;
                else if (Width < 1000) Width = 1440;
            };
            oPanel.Controls.Add(_chkShowSite);
            _chkCrop = new CheckBox { Text = Lang.T("Alleen waterval + afstemmarkering tonen", "Show only waterfall + marker"), Width = 284, Checked = true, ForeColor = Color.Gainsboro };
            _chkCrop.CheckedChanged += async (s, e) => await ApplyCropAsync();
            _tips.SetToolTip(_chkCrop, Lang.T("Toont van de WebSDR-pagina alleen de waterval met de frequentieschaal en de gele afstemmarkering.\nZet uit om de volledige pagina te zien.", "Shows only the waterfall of the WebSDR page, with the frequency scale and the yellow tuning marker.\nSwitch off to see the complete page."));
            oPanel.Controls.Add(_chkCrop);
            var cropRow = new FlowLayoutPanel { Width = 284, Height = 30, Margin = new Padding(0, 2, 0, 0) };
            cropRow.Controls.Add(new Label { Text = Lang.T("Rand boven", "Margin top"), AutoSize = true, ForeColor = Color.Gainsboro, Margin = new Padding(0, 6, 2, 0) });
            _numCropTop = new NumericUpDown { Minimum = -100, Maximum = 300, Value = 0, Width = 52 };
            cropRow.Controls.Add(_numCropTop);
            cropRow.Controls.Add(new Label { Text = Lang.T("onder", "bottom"), AutoSize = true, ForeColor = Color.Gainsboro, Margin = new Padding(8, 6, 2, 0) });
            _numCropBottom = new NumericUpDown { Minimum = -100, Maximum = 300, Value = 0, Width = 52 };
            cropRow.Controls.Add(_numCropBottom);
            cropRow.Controls.Add(new Label { Text = "px", AutoSize = true, ForeColor = Color.Gray, Margin = new Padding(2, 6, 0, 0) });
            EventHandler cropChanged = (s, e) => { if (_cropTimer != null) { _cropTimer.Stop(); _cropTimer.Start(); } };
            _numCropTop.ValueChanged += cropChanged;
            _numCropBottom.ValueChanged += cropChanged;
            _tips.SetToolTip(_numCropTop, Lang.T("Meer (of minder) van de pagina boven de waterval tonen.", "Show more (or less) of the page above the waterfall."));
            _tips.SetToolTip(_numCropBottom, Lang.T("Meer (of minder) van de pagina onder de frequentieschaal tonen.", "Show more (or less) of the page below the frequency scale."));
            oPanel.Controls.Add(cropRow);
            var btnInfo = MakeButton(Lang.T("Pagina-info kopi\u00EBren (bij problemen)", "Copy page info (for problems)"), 284);
            btnInfo.Margin = new Padding(0, 4, 0, 0);
            btnInfo.Click += async (s, e) => await CopyPageInfoAsync();
            oPanel.Controls.Add(btnInfo);
            var btnReload = MakeButton(Lang.T("Pagina herladen", "Reload page"), 284);
            btnReload.Margin = new Padding(0, 8, 0, 8);
            btnReload.Click += (s, e) => { if (_receiverOn) NavigateTuned(); };
            oPanel.Controls.Add(btnReload);
            oPanel = MakeColumn(oTab);
            oPanel.Controls.Add(MakeHeader(Lang.T("Updates en mappen", "Updates and folders")));
            var btnUpd = MakeButton(Lang.T("Controleren op updates", "Check for updates"), 284);
            btnUpd.Margin = new Padding(0, 0, 0, 2);
            btnUpd.Click += async (s, e) =>
            {
                btnUpd.Enabled = false;
                btnUpd.Text = Lang.T("Bezig met controleren...", "Checking...");
                await Updater.CheckAsync(this, false);
                btnUpd.Text = Lang.T("Controleren op updates", "Check for updates");
                btnUpd.Enabled = true;
            };
            _tips.SetToolTip(btnUpd, Lang.T("Kijkt op GitHub (", "Checks on GitHub (") + Updater.Repo + Lang.T(") of er een nieuwere versie is.", ") whether there is a newer version."));
            oPanel.Controls.Add(btnUpd);
            var chkUpd = new CheckBox { Text = Lang.T("Automatisch controleren op updates", "Check for updates automatically"), Width = 284, ForeColor = Color.Gainsboro, Checked = Updater.AutoCheck };
            chkUpd.CheckedChanged += (s, e) => Updater.AutoCheck = chkUpd.Checked;
            _tips.SetToolTip(chkUpd, Lang.T("Controleert bij elke start of er een nieuwe versie is en meldt het alleen als dat zo is.", "Checks at every start whether there is a new version and only tells you if there is."));
            oPanel.Controls.Add(chkUpd);
            var lnkRel = new LinkLabel { Text = Lang.T("Alle versies op GitHub", "All versions on GitHub"), AutoSize = true, LinkColor = Color.FromArgb(120, 180, 255), Margin = new Padding(3, 2, 0, 8) };
            lnkRel.LinkClicked += (s, e) => Updater.OpenReleasesPage();
            oPanel.Controls.Add(lnkRel);
            var btnFolder = MakeButton(Lang.T("Map met logboek openen", "Open logbook folder"), 284);
            btnFolder.Margin = Padding.Empty;
            btnFolder.Click += (s, e) =>
            {
                try { Directory.CreateDirectory(Util.DataDir); System.Diagnostics.Process.Start("explorer.exe", "\"" + Util.DataDir + "\""); }
                catch (Exception) { }
            };
            oPanel.Controls.Add(btnFolder);
            var btnRecDir = MakeButton(Lang.T("Map met opnamen openen", "Open recordings folder"), 284);
            btnRecDir.Margin = new Padding(0, 4, 0, 0);
            btnRecDir.Click += (s, e) =>
            {
                try { Directory.CreateDirectory(RecDir); System.Diagnostics.Process.Start("explorer.exe", "\"" + RecDir + "\""); }
                catch (Exception) { }
            };
            oPanel.Controls.Add(btnRecDir);
            oPanel.Controls.Add(new Label
            {
                Text = AppInfo.Name + Lang.T("\nVersie ", "\nVersion ") + AppInfo.Version,
                Width = 284, Height = 40, ForeColor = Color.FromArgb(150, 190, 255), Margin = new Padding(0, 12, 0, 0),
            });
            oPanel = MakeColumn(oTab);
            oPanel.Controls.Add(MakeHeader(Lang.T("Jouw plaats (voor afstand in km)", "Your place (for distance in km)")));
            _lblHome = new Label { Text = HomeLocation.Text, Width = 284, Height = 20, AutoEllipsis = true, ForeColor = Color.Gainsboro, Margin = new Padding(3, 2, 0, 2) };
            oPanel.Controls.Add(_lblHome);
            var btnPlace = MakeButton(Lang.T("Plaats wijzigen", "Change place"), 284);
            btnPlace.Margin = new Padding(0, 0, 0, 10);
            btnPlace.Click += (s, e) => AskHome();
            _tips.SetToolTip(btnPlace, Lang.T("Rechtsklik op een spot in het DX-cluster om de afstand tot dat station te zien.", "Right-click a spot in the DX cluster to see the distance to that station."));
            oPanel.Controls.Add(btnPlace);
            oPanel.Controls.Add(new Label
            {
                Text = Lang.T("Sneltoetsen:\nF1  help\nF2  station loggen\nF3  logboek openen\nF4  SSTV-venster\nF5  FT8/FT4-venster\nF6  CW-decoder\nF7  Weerfax\nF8  RTTY-decoder\nF9  packetradio\nCtrl+S  opslaan in geheugen\nEsc  opslaan annuleren", "Keyboard shortcuts:\nF1  help\nF2  log station\nF3  open logbook\nF4  SSTV window\nF5  FT8/FT4 window\nF6  CW decoder\nF7  weather fax\nF8  RTTY decoder\nF9  packet radio\nCtrl+S  store in memory\nEsc  cancel storing"),
                Width = 284, Height = 230, ForeColor = Color.Gray, Margin = Padding.Empty,
            });
            BuildAudioTab(tabAudio);

            // statusregel onderaan het linkerpaneel
            _lblStatus = new Label
            {
                Dock = DockStyle.Bottom, Height = 54,
                Text = Lang.T("Ontvanger staat uit.", "Receiver is off."),
                ForeColor = Color.Silver,
                BackColor = Color.FromArgb(24, 27, 33),
                Padding = new Padding(8, 6, 8, 4),
            };
            _split.Panel1.Controls.Add(_lblStatus);

            // rechts boven: SDR-pagina (t/m de waterval), rechts onder: propagatie + DX-cluster
            _rightSplit = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal,
                BackColor = Color.FromArgb(50, 55, 66),
                SplitterWidth = 5,
            };
            _split.Panel2.Controls.Add(_rightSplit);
            // alleen slepen door de gebruiker telt; dan passen we de hoogte niet meer automatisch aan
            _rightSplit.SplitterMoving += (s, e) => { _userSizedSplit = true; };

            _web = new WebView2();
            _web.Dock = DockStyle.Fill;
            _web.DefaultBackgroundColor = Color.FromArgb(20, 20, 24);
            _rightSplit.Panel1.Controls.Add(_web);
            _web.Resize += (s, e) => { if (_cropTimer != null && _pageLoaded) { _cropTimer.Stop(); _cropTimer.Start(); } };

            _dx = new DxClusterView(this) { Dock = DockStyle.Fill };
            _lowSplit = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal,
                FixedPanel = FixedPanel.Panel1,
                BackColor = Color.FromArgb(50, 55, 66),
                SplitterWidth = 5,
            };
            _lowSplit.Panel1.BackColor = BgDark;
            _lowSplit.Panel2.Controls.Add(_dx);
            _lowSplit.Resize += (s, e) => FitTabs();
            _lowSplit.SplitterMoving += (s, e) => { _tabsDragging = true; };
            _lowSplit.SplitterMoved += (s, e) =>
            {
                if (_tabsDragging)
                {
                    if (OptionsTabOpen) _tabsHeight = _lowSplit.SplitterDistance;
                    else _tabsHeightSmall = _lowSplit.SplitterDistance;
                }
                _tabsDragging = false;
            };
            _tabs.SelectedIndexChanged += (s, e) => FitTabs();
            BuildMemoryStrip();
            _rightSplit.Panel2.Controls.Add(_lowSplit);
            _rightSplit.Panel2.Controls.Add(_memStrip);
            _lowSplit.BringToFront();   // vult de ruimte onder de geheugentoetsen
            PlaceTabs();
        }

        private const int TabsHeight = 292, TabsHeightSmall = 190, TabsMin = 120, DxMin = 110;
        private bool OptionsTabOpen { get { return _tabs.SelectedIndex == 2; } }

        // De tabbladen staan onder de geheugentoetsen. Is het rechterdeel verborgen,
        // dan komen ze links onder de knoppen, zodat de opties bereikbaar blijven.
        private void PlaceTabs()
        {
            if (_lowSplit == null) return;
            Control home = _chkShowSite.Checked ? _lowSplit.Panel1 : _split.Panel1;
            if (_tabs.Parent == home) return;
            home.Controls.Add(_tabs);
            _tabs.BringToFront();
        }

        // Hoogte van de tabbladen: wat de gebruiker heeft gesleept, anders ruim genoeg voor
        // alle opties. De andere tabbladen zijn lager, zodat er meer DX-cluster te zien is.
        private void FitTabs()
        {
            int room = _lowSplit.Height - _lowSplit.SplitterWidth;
            if (room < TabsMin + DxMin) return;
            int dragged = OptionsTabOpen ? _tabsHeight : _tabsHeightSmall;
            int want = dragged > 0 ? dragged : Math.Min(OptionsTabOpen ? TabsHeight : TabsHeightSmall, room * 62 / 100);
            want = Math.Max(TabsMin, Math.Min(room - DxMin, want));
            if (want == _lowSplit.SplitterDistance) return;
            try { _lowSplit.SplitterDistance = want; } catch (Exception) { }
        }

        // Inhoud van een tabblad: kolommen naast elkaar, met schuifbalk als het niet past
        private static FlowLayoutPanel MakeTabFlow(TabPage tab)
        {
            var f = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(8, 6, 0, 6), AutoScroll = true };
            // te smal voor twee kolommen: alles onder elkaar in plaats van opzij schuiven
            f.Resize += (s, e) =>
            {
                bool single = f.ClientSize.Width < 640;
                foreach (Control c in f.Controls)
                    if (f.GetFlowBreak(c) != single) f.SetFlowBreak(c, single);
            };
            tab.Controls.Add(f);
            return f;
        }

        private static FlowLayoutPanel MakeColumn(FlowLayoutPanel parent)
        {
            var c = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown, WrapContents = false,
                AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(0, 0, 24, 8),
            };
            parent.Controls.Add(c);
            return c;
        }

        // 40 geheugentoetsen in een strook boven het DX-cluster, met SAVE links ernaast.
        // Breed venster: 2 rijen van 20; smaller venster: 4 rijen van 10.
        private const int MemBtnH = 38, MemGap = 3, MemPad = 4, MemSaveW = 78;

        private void BuildMemoryStrip()
        {
            _memStrip = new Panel { Dock = DockStyle.Top, Height = 2 * MemBtnH + MemGap + 2 * MemPad, BackColor = BgDark };

            _btnSave = new Button
            {
                FlatStyle = FlatStyle.Flat,
                BackColor = Accent,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            };
            _btnSave.FlatAppearance.BorderSize = 0;
            _btnSave.Click += (s, e) => SetStoreMode(!_storeMode);
            _tips.SetToolTip(_btnSave, Lang.T("Druk op SAVE en klik daarna op een geheugenplaats (sneltoets Ctrl+S).\nRechtsklik op een geheugenplaats: opslaan, naam wijzigen of wissen.", "Press SAVE and then click a memory slot (shortcut Ctrl+S).\nRight-click a memory slot: store, rename or clear."));
            _memStrip.Controls.Add(_btnSave);

            _memButtons = new Button[MemoryCount];
            for (int i = 0; i < MemoryCount; i++)
            {
                int idx = i;
                var b = new Button
                {
                    FlatStyle = FlatStyle.Flat,
                    BackColor = BtnDark,
                    ForeColor = Color.White,
                    Font = new Font("Segoe UI", 8f),
                    Margin = Padding.Empty,
                };
                b.FlatAppearance.BorderColor = Color.FromArgb(80, 86, 100);
                b.Click += (s, e) => OnMemoryClick(idx);
                var menu = new ContextMenuStrip();
                menu.Items.Add(Lang.T("Huidige frequentie hier opslaan", "Store current frequency here"), null, (s, e) => StoreMemory(idx));
                menu.Items.Add(Lang.T("Naam wijzigen...", "Rename..."), null, (s, e) => RenameMemory(idx));
                menu.Items.Add(Lang.T("Wissen", "Clear"), null, (s, e) => ClearMemory(idx));
                b.ContextMenuStrip = menu;
                _memButtons[i] = b;
                _memStrip.Controls.Add(b);
            }
            SetStoreMode(false);
            _memStrip.Resize += (s, e) => LayoutMemoryStrip();
            LayoutMemoryStrip();
        }

        private bool _memLayoutBusy;

        private void LayoutMemoryStrip()
        {
            if (_memStrip == null || _memLayoutBusy) return;
            _memLayoutBusy = true;
            try
            {
                int avail = _memStrip.ClientSize.Width - 2 * MemPad - MemSaveW - MemGap;
                int cols = (avail - 19 * MemGap) / 20 >= 62 ? 20 : 10;
                int rows = (MemoryCount + cols - 1) / cols;
                int bw = Math.Max(30, (avail - (cols - 1) * MemGap) / cols);
                int h = rows * MemBtnH + (rows - 1) * MemGap + 2 * MemPad;
                if (_memStrip.Height != h) _memStrip.Height = h;

                _btnSave.SetBounds(MemPad, MemPad, MemSaveW, h - 2 * MemPad);
                int x0 = MemPad + MemSaveW + MemGap;
                for (int i = 0; i < _memButtons.Length; i++)
                {
                    int r = i / cols, c = i % cols;
                    _memButtons[i].SetBounds(x0 + c * (bw + MemGap), MemPad + r * (MemBtnH + MemGap), bw, MemBtnH);
                }
                // onder de geheugentoetsen moeten de tabbladen en een stuk DX-cluster zichtbaar blijven
                if (_rightSplit != null)
                {
                    int min = h + TabsMin + DxMin + 5;
                    if (_rightSplit.Panel2MinSize != min && _rightSplit.Height > min + _rightSplit.Panel1MinSize + _rightSplit.SplitterWidth)
                    {
                        try { _rightSplit.Panel2MinSize = min; } catch (Exception) { }
                    }
                }
            }
            finally { _memLayoutBusy = false; }
        }

        private static Label MakeHeader(string text)
        {
            return new Label
            {
                Text = text, Width = 284, Height = 22,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(150, 190, 255),
                Margin = new Padding(0, 4, 0, 2),
            };
        }

        private static Button MakeButton(string text, int width)
        {
            var b = new Button
            {
                Text = text, Width = width, Height = 30,
                FlatStyle = FlatStyle.Flat,
                BackColor = BtnDark,
                ForeColor = Color.White,
            };
            b.FlatAppearance.BorderColor = Color.FromArgb(80, 86, 100);
            return b;
        }

        private Button MakeStepButton(decimal step)
        {
            string label = (step > 0 ? "+" : "-") + Math.Abs(step).ToString("0.###", Inv);
            var b = MakeButton(label, 44);
            b.Margin = new Padding(0, 0, 3, 0);
            b.Font = new Font("Segoe UI", 8.5f);
            b.Click += (s, e) => ChangeFrequency(step);
            return b;
        }

        private void SelectModeButton(string mode)
        {
            foreach (var rb in _modeButtons)
                rb.Checked = ((string)rb.Tag == mode);
        }

        // ------------------------------------------------------------------
        // Afstemmen via knop / stappen
        // ------------------------------------------------------------------
        private decimal StepSize
        {
            get
            {
                int i = _cmbStep.SelectedIndex;
                return (i >= 0 && i < StepValues.Length) ? StepValues[i] : 1m;
            }
        }

        private void StepFrequency(int steps)
        {
            decimal step = StepSize;
            decimal v = _numFreq.Value + steps * step;
            // netjes op het raster van de stapgrootte uitlijnen
            v = Math.Round(v / step, 0, MidpointRounding.AwayFromZero) * step;
            SetFrequencyAndSchedule(v);
        }

        private void ChangeFrequency(decimal delta)
        {
            SetFrequencyAndSchedule(_numFreq.Value + delta);
        }

        private void SetFrequencyAndSchedule(decimal v)
        {
            if (v < _numFreq.Minimum) v = _numFreq.Minimum;
            if (v > _numFreq.Maximum) v = _numFreq.Maximum;
            _numFreq.Value = v;
            _lastUserChange = DateTime.Now;
            UpdateDisplay();
            if (!_tuneTimer.Enabled) _tuneTimer.Start();
        }

        // ------------------------------------------------------------------
        // Geheugenplaatsen
        // ------------------------------------------------------------------
        private void SetStoreMode(bool on)
        {
            _storeMode = on;
            _btnSave.BackColor = on ? Orange : Accent;
            _btnSave.Text = on ? Lang.T("Kies een\nplaats...\n(Esc)", "Choose\na slot...\n(Esc)") : "SAVE\n(Ctrl+S)";
            foreach (var b in _memButtons)
                b.FlatAppearance.BorderColor = on ? Orange : Color.FromArgb(80, 86, 100);
            if (on) SetStatus(Lang.T("Klik op een geheugenplaats om ", "Click a memory slot to store ") + Util.Khz(_numFreq.Value) + " kHz " + Util.ModeLabel(_currentMode) + Lang.T(" op te slaan.", "."));
        }

        private void OnMemoryClick(int idx)
        {
            if (_storeMode)
            {
                StoreMemory(idx);
                return;
            }
            var m = _memories[idx];
            if (!m.Used)
            {
                SetStatus("M" + (idx + 1) + Lang.T(" is leeg. Druk eerst op SAVE en klik dan op deze plaats.", " is empty. Press SAVE first and then click this slot."));
                return;
            }
            TuneTo(m.Khz, m.Mode);
            SetStatus("M" + (idx + 1) + Lang.T(" opgeroepen: ", " recalled: ") + Util.Khz(m.Khz) + " kHz " + Util.ModeLabel(m.Mode) +
                      (m.Name.Length > 0 ? " (" + m.Name + ")" : "") + ".");
        }

        private void StoreMemory(int idx)
        {
            SetStoreMode(false);
            var m = _memories[idx];
            string name = Util.AskText(this, Lang.T("Geheugenplaats M", "Memory M") + (idx + 1),
                Lang.T("Naam voor ", "Name for ") + Util.Khz(_numFreq.Value) + " kHz " + Util.ModeLabel(_currentMode) + Lang.T(" (mag leeg blijven):", " (may be left empty):"),
                m.Used ? m.Name : "");
            if (name == null) { SetStatus(Lang.T("Opslaan geannuleerd.", "Storing cancelled.")); return; }
            m.Used = true;
            m.Khz = _numFreq.Value;
            m.Mode = _currentMode;
            m.Name = name.Replace(";", ",");
            RefreshMemoryButtons();
            SaveMemories();
            SetStatus(Lang.T("Opgeslagen in M", "Stored in M") + (idx + 1) + ": " + Util.Khz(m.Khz) + " kHz " + Util.ModeLabel(m.Mode) + ".");
        }

        private void RenameMemory(int idx)
        {
            var m = _memories[idx];
            if (!m.Used) return;
            string name = Util.AskText(this, Lang.T("Geheugenplaats M", "Memory M") + (idx + 1), Lang.T("Nieuwe naam:", "New name:"), m.Name);
            if (name == null) return;
            m.Name = name.Replace(";", ",");
            RefreshMemoryButtons();
            SaveMemories();
        }

        private void ClearMemory(int idx)
        {
            _memories[idx] = new MemorySlot();
            RefreshMemoryButtons();
            SaveMemories();
            SetStatus("M" + (idx + 1) + Lang.T(" gewist.", " cleared."));
        }

        private void RefreshMemoryButtons()
        {
            for (int i = 0; i < MemoryCount; i++)
            {
                var m = _memories[i];
                var b = _memButtons[i];
                if (m.Used)
                {
                    string line1 = m.Name.Length > 0 ? m.Name : ("M" + (i + 1) + " " + Util.ModeLabel(m.Mode));
                    if (line1.Length > 10) line1 = line1.Substring(0, 10);
                    b.Text = line1 + "\n" + m.Khz.ToString("0.##", Inv);
                    b.BackColor = Color.FromArgb(45, 75, 110);
                    _tips.SetToolTip(b, "M" + (i + 1) + ": " + Util.Khz(m.Khz) + " kHz " + Util.ModeLabel(m.Mode) +
                        (m.Name.Length > 0 ? "\n" + m.Name : ""));
                }
                else
                {
                    b.Text = "M" + (i + 1) + Lang.T("\n(leeg)", "\n(empty)");
                    b.BackColor = BtnDark;
                    _tips.SetToolTip(b, "M" + (i + 1) + Lang.T(" is leeg", " is empty"));
                }
            }
        }

        private string MemoryFile { get { return Path.Combine(Util.DataDir, "geheugen.txt"); } }

        private void LoadMemories()
        {
            try
            {
                if (!File.Exists(MemoryFile)) return;
                foreach (var line in File.ReadAllLines(MemoryFile, Encoding.UTF8))
                {
                    var p = line.Split(';');
                    int idx;
                    decimal khz;
                    if (p.Length < 3 || !int.TryParse(p[0], out idx) || idx < 0 || idx >= MemoryCount) continue;
                    if (!decimal.TryParse(p[1], NumberStyles.Float, Inv, out khz)) continue;
                    _memories[idx] = new MemorySlot
                    {
                        Used = true, Khz = khz, Mode = Util.ModeFromLabel(p[2]), Name = p.Length > 3 ? p[3] : "",
                    };
                }
            }
            catch (Exception) { }
        }

        private void SaveMemories()
        {
            try
            {
                Directory.CreateDirectory(Util.DataDir);
                var lines = new List<string>();
                for (int i = 0; i < MemoryCount; i++)
                {
                    var m = _memories[i];
                    if (m.Used) lines.Add(i + ";" + m.Khz.ToString("0.00", Inv) + ";" + m.Mode + ";" + m.Name);
                }
                File.WriteAllLines(MemoryFile, lines, new UTF8Encoding(true));
            }
            catch (Exception) { }
        }

        // ------------------------------------------------------------------
        // WebView2 / WebSDR
        // ------------------------------------------------------------------
        private async Task InitWebViewAsync()
        {
            try
            {
                Directory.CreateDirectory(Util.DataDir);
                var options = new CoreWebView2EnvironmentOptions();
                options.AdditionalBrowserArguments = "--autoplay-policy=no-user-gesture-required";
                var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(Util.DataDir, "WebView2"), options);
                await _web.EnsureCoreWebView2Async(env);

                _web.CoreWebView2.Settings.IsStatusBarEnabled = false;
                _web.CoreWebView2.IsMuted = _chkMute.Checked;
                // hulpscripts: MP3-encoder (lamejs), audio-aftap, waterval-bijsnijden, squelch
                string appDir = AppDomain.CurrentDomain.BaseDirectory;
                string lamePath = Path.Combine(appDir, "lame.min.js");
                string helpPath = Path.Combine(appDir, "sdr-helpers.js");
                if (File.Exists(lamePath))
                    await _web.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync(File.ReadAllText(lamePath));
                if (File.Exists(helpPath))
                    await _web.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync(File.ReadAllText(helpPath));
                _web.CoreWebView2.WebMessageReceived += OnWebMessage;

                _web.CoreWebView2.NavigationStarting += (s, e) =>
                {
                    _pageLoaded = false;
                    if (_recording)
                    {
                        FinishRecording(false);
                        SetStatus(Lang.T("Opname gestopt omdat de pagina opnieuw geladen werd. Opgeslagen: ", "Recording stopped because the page was reloaded. Saved: ") + _recPath);
                    }
                };
                _web.CoreWebView2.NavigationCompleted += async (s, e) =>
                {
                    _pageLoaded = e.IsSuccess && _receiverOn;
                    if (_receiverOn)
                        SetStatus(e.IsSuccess
                            ? Lang.T("Verbonden met ", "Connected to ") + SdrName + "."
                            : Lang.T("Kon de WebSDR niet bereiken (", "Could not reach the WebSDR (") + e.WebErrorStatus + Lang.T("). Controleer je internetverbinding.", "). Check your internet connection."));
                    if (_pageLoaded)
                    {
                        await ApplyVolumeAsync();
                        // de waterval wordt pas na het laden opgebouwd: een paar keer bijsnijden
                        await Task.Delay(1500);
                        await ApplyCropAsync();
                        _siteSquelch = false;
                        await ApplySquelchAsync(true);
                        await ApplyAudioAsync();
                        await EnableSstvFeedAsync();
                        await Task.Delay(3000);
                        await ApplyCropAsync();
                    }
                };
                _webReady = true;
                _web.CoreWebView2.NavigateToString(IdleHtml(SdrName));
            }
            catch (WebView2RuntimeNotFoundException)
            {
                MessageBox.Show(this,
                    Lang.T("De Microsoft Edge WebView2 Runtime is niet gevonden.\n\n", "The Microsoft Edge WebView2 Runtime was not found.\n\n") +
                    Lang.T("Voer het installatiebestand opnieuw uit, of installeer hem via\n", "Run the installation file again, or install it from\n") +
                    "https://go.microsoft.com/fwlink/p/?LinkId=2124703",
                    Lang.T("WebView2 ontbreekt", "WebView2 is missing"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, Lang.T("Fout bij starten van de browsercomponent:\n", "Error starting the browser component:\n") + ex.Message,
                    Lang.T("Fout", "Error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void TogglePower()
        {
            if (!_webReady)
            {
                SetStatus(Lang.T("Browsercomponent is nog niet klaar, even geduld...", "The browser component is not ready yet, please wait..."));
                return;
            }
            _receiverOn = !_receiverOn;

            if (_receiverOn)
            {
                if (_usbMode && !StartUsb())
                {
                    _receiverOn = false;
                    return;
                }
                _btnPower.Text = Lang.T("\u25A0  Ontvanger UIT", "\u25A0  Receiver OFF");
                _btnPower.BackColor = Color.FromArgb(170, 50, 50);
                SetStatus(_usbMode ? SdrName + Lang.T(" starten...", ": starting...") : Lang.T("Verbinden met ", "Connecting to ") + BaseUrl + " ...");
                NavigateTuned();
                if (!_usbMode) _pollTimer.Start();
            }
            else
            {
                _pollTimer.Stop();
                _pageLoaded = false;
                _btnPower.Text = Lang.T("\u25B6  Ontvanger AAN", "\u25B6  Receiver ON");
                _btnPower.BackColor = Color.FromArgb(40, 140, 70);
                if (_recording) FinishRecording(true);
                StopUsb();
                try { _web.ZoomFactor = 1.0; } catch (Exception) { }
                _web.CoreWebView2.NavigateToString(IdleHtml(SdrName));
                SetStatus(Lang.T("Ontvanger staat uit.", "Receiver is off."));
            }
            UpdateDisplay();
        }

        // ------------------------------------------------------------------
        // Waterval bijsnijden (alleen waterval + schaal met gele afstemmarkering)
        // ------------------------------------------------------------------
        private string CropCall()
        {
            return "window.__sdrCrop ? window.__sdrCrop(true," +
                   ((int)_numCropTop.Value).ToString(Inv) + "," + ((int)_numCropBottom.Value).ToString(Inv) + ") : 'noscript'";
        }

        private async Task CopyPageInfoAsync()
        {
            if (!_webReady || !_pageLoaded) { SetStatus(Lang.T("Zet eerst de ontvanger aan.", "Switch the receiver on first.")); return; }
            string r = await RunJsAsync("window.__sdrInfo ? window.__sdrInfo() : 'hulpscript ontbreekt'");
            try
            {
                Clipboard.SetText(AppInfo.Title + "\n" + (r ?? Lang.T("(leeg)", "(empty)")));
                MessageBox.Show(this, Lang.T("De pagina-informatie staat op het klembord.\nPlak deze (Ctrl+V) in je bericht als de waterval niet goed wordt getoond.", "The page information is on the clipboard.\nPaste it (Ctrl+V) in your message if the waterfall is not displayed correctly."),
                    AppInfo.Title, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex) { SetStatus(Lang.T("Kopieren mislukt: ", "Copying failed: ") + ex.Message); }
        }

        // ------------------------------------------------------------------
        // Tabblad Notch: fluittonen automatisch wegfilteren
        // (uitgevoerd in de geluidsketen van de WebSDR-pagina)
        // ------------------------------------------------------------------
        private CheckBox _chkAutoNotch;
        private Label _lblAuto;
        private bool _audioLoading;

        private void BuildAudioTab(TabPage tab)
        {
            var flow = MakeTabFlow(tab);
            var p = MakeColumn(flow);
            p.Controls.Add(MakeHeader(Lang.T("Fluittonen wegfilteren", "Filter out whistles")));
            _chkAutoNotch = new CheckBox { Text = Lang.T("Fluittonen automatisch wegfilteren", "Filter out whistles automatically"), Width = 284, ForeColor = Color.Gainsboro };
            _chkAutoNotch.CheckedChanged += async (s, e) =>
            {
                UpdateAudioLabels();
                if (!_audioLoading) await ApplyAudioAsync();
            };
            _tips.SetToolTip(_chkAutoNotch, Lang.T("Zoekt zelf een constante fluittoon (draaggolf) en filtert die weg. Verdwijnt de toon, dan gaat het filter na een paar seconden vanzelf uit.", "Looks for a constant whistle (carrier) by itself and filters it out. When the tone disappears, the filter switches itself off after a few seconds."));
            p.Controls.Add(_chkAutoNotch);
            _lblAuto = new Label { Width = 284, Height = 20, ForeColor = Color.FromArgb(80, 255, 120), Font = new Font("Segoe UI", 8.5f) };
            p.Controls.Add(_lblAuto);
            p = MakeColumn(flow);
            p.Controls.Add(new Label
            {
                Text = Lang.T("Het programma zoekt zelf een storende, constante fluittoon en filtert die weg. Is de toon verdwenen, dan gaat het filter na een paar seconden vanzelf uit.\n\nDe decoders (SSTV, FT8, CW, weerfax) krijgen altijd het onbewerkte geluid.", "The program looks for an annoying, constant whistle by itself and filters it out. When the tone is gone, the filter switches itself off after a few seconds.\n\nThe decoders (SSTV, FT8, CW, weather fax) always receive the unprocessed sound."),
                Width = 284, Height = 118, ForeColor = Color.Silver, Font = new Font("Segoe UI", 8.5f), Margin = new Padding(0, 6, 0, 0),
            });
            UpdateAudioLabels();
        }

        private void UpdateAudioLabels()
        {
            if (_lblAuto == null) return;
            if (!_chkAutoNotch.Checked) _lblAuto.Text = "";
            else if (_lblAuto.Text.Length == 0) _lblAuto.Text = Lang.T("Zoeken naar een fluittoon...", "Looking for a whistle...");
        }

        // melding van de pagina: "notch:<Hz>" (0 = geen fluittoon gevonden)
        private void OnAutoNotch(string hz)
        {
            if (_lblAuto == null || !_chkAutoNotch.Checked) return;
            _lblAuto.Text = hz == "0" ? Lang.T("Zoeken naar een fluittoon...", "Looking for a whistle...") : Lang.T("Fluittoon weggefilterd op ", "Whistle filtered out at ") + hz + " Hz";
        }

        private async Task ApplyAudioAsync()
        {
            if (!_webReady || !_pageLoaded || _chkAutoNotch == null) return;
            await RunJsAsync("window.__sdrAudio ? window.__sdrAudio({\"auto\":" + (_chkAutoNotch.Checked ? "true" : "false") + ",\"n1\":false,\"n2\":false}) : 'noscript'");
        }

        private string AudioFile { get { return Path.Combine(Util.DataDir, "notch.txt"); } }

        private void LoadAudioSettings()
        {
            _audioLoading = true;
            try
            {
                if (File.Exists(AudioFile))
                    foreach (var line in File.ReadAllLines(AudioFile))
                        if (line.Trim() == "auto=1") _chkAutoNotch.Checked = true;
            }
            catch (Exception) { }
            _audioLoading = false;
            UpdateAudioLabels();
        }

        private void SaveAudioSettings()
        {
            try
            {
                Directory.CreateDirectory(Util.DataDir);
                File.WriteAllText(AudioFile, "auto=" + (_chkAutoNotch.Checked ? "1" : "0"));
            }
            catch (Exception) { }
        }

        private async Task ApplyCropAsync()
        {
            if (!_webReady || !_pageLoaded) return;
            if (_usbMode)
            {
                // eigen pagina: niets bij te snijden
                try { _web.ZoomFactor = 1.0; } catch (Exception) { }
                return;
            }
            if (!_chkCrop.Checked)
            {
                await RunJsAsync("window.__sdrCrop ? window.__sdrCrop(false) : 'noscript'");
                try { _web.ZoomFactor = 1.0; } catch (Exception) { }
                return;
            }
            string r = await RunJsAsync(CropCall());
            if (r == "noscript")
            {
                SetStatus(Lang.T("Hulpscript ontbreekt; voer de installatie opnieuw uit.", "Helper script is missing; run the installation again."));
                return;
            }
            if (r == null || r.IndexOf('|') < 0) return;   // waterval nog niet opgebouwd

            string[] p = r.Split('|');
            double bandH, innerH, bandW, innerW;
            if (p.Length < 4 ||
                !double.TryParse(p[0], NumberStyles.Float, Inv, out bandH) ||
                !double.TryParse(p[1], NumberStyles.Float, Inv, out innerH) ||
                !double.TryParse(p[2], NumberStyles.Float, Inv, out bandW) ||
                !double.TryParse(p[3], NumberStyles.Float, Inv, out innerW) ||
                bandH <= 0 || innerH <= 0 || bandW <= 0 || innerW <= 0) return;

            double zoom = _web.ZoomFactor;
            if (zoom <= 0) zoom = 1.0;
            double scale = _web.Height / (innerH * zoom);   // schermpixels per CSS-pixel bij zoom 1
            if (scale <= 0) return;
            // Alleen de breedte bepaalt de zoom, zodat de schaal altijd van links tot rechts in beeld is.
            // De hoogte volgt daarna (FitWaterfallPanel); is het vlak te laag, dan houdt het
            // hulpscript de schaal in beeld en valt de bovenkant van de waterval weg.
            double want = Math.Max(0.3, Math.Min(4.0, _web.Width / ((bandW + 4) * scale)));
            if (Math.Abs(want - zoom) > 0.004)
            {
                try { _web.ZoomFactor = want; } catch (Exception) { }
                await Task.Delay(600);
                await RunJsAsync(CropCall());
            }
            FitWaterfallPanel(bandH * scale * want);
        }

        // Maakt het bovenste deel rechts precies zo hoog als de waterval, zodat er geen knoppen
        // van de WebSDR-pagina onder zichtbaar zijn; het DX-cluster krijgt de ruimte die overblijft.
        // Doet niets meer zodra de gebruiker de scheidingslijn zelf heeft versleept.
        private void FitWaterfallPanel(double bandScreenH)
        {
            if (_userSizedSplit || _rightSplit == null || bandScreenH <= 0) return;
            int want = (int)Math.Ceiling(bandScreenH) + 2;
            int max = _rightSplit.Height - _rightSplit.Panel2MinSize - _rightSplit.SplitterWidth;
            want = Math.Max(_rightSplit.Panel1MinSize, Math.Min(max, want));
            if (Math.Abs(want - _rightSplit.SplitterDistance) < 3) return;
            try { _rightSplit.SplitterDistance = want; } catch (Exception) { }
        }

        // ------------------------------------------------------------------
        // Squelch
        // ------------------------------------------------------------------
        // stand van de schuif -> tekst ("Uit", "S5", "S9+20") en drempel in dBm (S9 = -73 dBm, 6 dB per S-punt)
        private static string SquelchText(int level)
        {
            if (level <= 0) return Lang.T("Uit", "Off");
            if (level <= 9) return "S" + level;
            return "S9+" + ((level - 9) * 10);
        }

        private static int SquelchDbm(int level)
        {
            if (level <= 9) return -73 - 6 * (9 - level);
            return -73 + (level - 9) * 10;
        }

        private void UpdateSquelchLabel()
        {
            if (_lblSquelch == null) return;
            _lblSquelch.Text = SquelchText(_squelchLevel);
            if (_squelchLevel <= 0) _lblSquelch.ForeColor = Color.FromArgb(150, 150, 150);
            else if (_siteSquelch) _lblSquelch.ForeColor = Color.FromArgb(120, 180, 255);
            else _lblSquelch.ForeColor = _squelchOpen ? Color.FromArgb(80, 255, 120) : Color.FromArgb(110, 110, 110);
        }

        // melding van de pagina: "sq:1" open, "sq:0" dicht, "sq:none" geen S-meter te lezen
        private async void OnSquelchMessage(string v)
        {
            if (v == "none")
            {
                if (_squelchLevel <= 0 || _siteSquelch) return;
                // geen S-meter: dan de squelch van de WebSDR zelf aanzetten (alleen aan/uit)
                string r = await RunJsAsync("window.__sdrSquelch ? window.__sdrSquelch(true) : 'noscript'");
                _siteSquelch = r != null && (r.StartsWith("ok") || r == "fn");
                _squelchOpen = true;
                UpdateSquelchLabel();
                SetStatus(_siteSquelch
                    ? Lang.T("Deze ontvanger heeft geen S-meter die het programma kan lezen. De squelch van de WebSDR zelf staat nu aan (alleen aan/uit).", "This receiver has no S-meter that the program can read. The WebSDR's own squelch is now on (on/off only).")
                    : Lang.T("Squelch werkt niet bij deze ontvanger: geen S-meter en geen squelch-schakelaar gevonden.", "Squelch does not work with this receiver: no S-meter and no squelch switch found."));
                return;
            }
            _squelchOpen = v != "0";
            UpdateSquelchLabel();
        }

        private void UpdateVolumeLabel()
        {
            int v = _trkVolume.Value;
            _lblVolume.Text = v == 0 ? Lang.T("Uit", "Off") : v + "%";
            _lblVolume.ForeColor = v == 0 ? Color.FromArgb(150, 150, 150) : Color.FromArgb(80, 255, 120);
        }

        // Kwadratisch: zo klinkt de helft van de schuif ook ongeveer half zo hard
        private async Task ApplyVolumeAsync()
        {
            if (!_receiverOn || !_pageLoaded) return;   // wordt toegepast zodra de pagina geladen is
            double g = _trkVolume.Value / 100.0;
            await RunJsAsync("window.__sdrVolume ? window.__sdrVolume(" + (g * g).ToString("0.####", Inv) + ") : 'noscript'");
        }

        private async Task ApplySquelchAsync(bool quiet)
        {
            UpdateSquelchLabel();
            if (!_receiverOn || !_pageLoaded)
            {
                if (!quiet) SetStatus(_squelchLevel > 0
                    ? Lang.T("Squelch op ", "Squelch at ") + SquelchText(_squelchLevel) + Lang.T("; wordt toegepast zodra de ontvanger aan staat.", "; will be applied when the receiver is on.")
                    : Lang.T("Squelch uit.", "Squelch off."));
                return;
            }
            // eigen squelch op de S-meter; de aan/uit-squelch van de WebSDR zelf uit
            string arg = _squelchLevel > 0 ? SquelchDbm(_squelchLevel).ToString(Inv) : "null";
            string r = await RunJsAsync("window.__sdrSquelchLevel ? window.__sdrSquelchLevel(" + arg + ") : 'noscript'");
            if (_siteSquelch || _squelchLevel <= 0)
            {
                await RunJsAsync("window.__sdrSquelch ? window.__sdrSquelch(false) : 'noscript'");
                _siteSquelch = false;
            }
            if (_squelchLevel <= 0) _squelchOpen = true;
            UpdateSquelchLabel();
            if (quiet) return;
            if (r == "noscript" || r == null)
                SetStatus(Lang.T("Squelch kon niet worden ingesteld (hulpscript niet geladen).", "Squelch could not be set (helper script not loaded)."));
            else
                SetStatus(_squelchLevel > 0
                    ? Lang.T("Squelch op ", "Squelch at ") + SquelchText(_squelchLevel) + " (" + SquelchDbm(_squelchLevel) + Lang.T(" dBm): zwakkere signalen en ruis worden stil.", " dBm): weaker signals and noise are muted.")
                    : Lang.T("Squelch uit.", "Squelch off."));
        }

        // ------------------------------------------------------------------
        // Audio-opname (MP3)
        // ------------------------------------------------------------------
        private static string RecDir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyMusic), "SDR Twente opnamen"); }
        }

        private void UpdateRecButton()
        {
            if (_recording)
            {
                TimeSpan t = DateTime.Now - _recStart;
                _btnRec.Text = "\u25A0 Stop  " + ((int)t.TotalMinutes).ToString("00") + ":" + t.Seconds.ToString("00");
                _btnRec.BackColor = Color.FromArgb(200, 40, 40);
            }
            else
            {
                _btnRec.Text = Lang.T("\u25CF Opnemen (MP3)", "\u25CF Record (MP3)");
                _btnRec.BackColor = Color.FromArgb(120, 45, 45);
            }
        }

        private async Task ToggleRecordAsync()
        {
            if (_recording)
            {
                await RunJsAsync("window.__sdrRec ? window.__sdrRec.stop() : 'noscript'");
                _recEndTimer.Stop();
                _recEndTimer.Start();   // vangnet als het eindbericht niet aankomt
                SetStatus(Lang.T("Opname wordt afgerond...", "Finishing recording..."));
                return;
            }
            if (!_receiverOn || !_pageLoaded)
            {
                SetStatus(Lang.T("Zet eerst de ontvanger aan en wacht tot je geluid hoort.", "Switch the receiver on first and wait until you hear sound."));
                return;
            }
            string r = await RunJsAsync("window.__sdrRec ? window.__sdrRec.start(128) : 'noscript'");
            if (r == null || r == "noscript")
            {
                SetStatus(Lang.T("Opnemen is niet beschikbaar (hulpscript ontbreekt). Voer de installatie opnieuw uit.", "Recording is not available (helper script missing). Run the installation again."));
                return;
            }
            if (r == "notap")
            {
                SetStatus(Lang.T("Nog geen geluid van de WebSDR ontvangen. Wacht tot je geluid hoort en probeer opnieuw.", "No sound received from the WebSDR yet. Wait until you hear sound and try again."));
                return;
            }
            string[] p = r.Split(':');
            if (p.Length < 2)
            {
                SetStatus(Lang.T("Opnemen mislukt: ", "Recording failed: ") + r);
                return;
            }
            _recWav = p[0] == "wav";
            if (!int.TryParse(p[1], NumberStyles.Integer, Inv, out _recRate) || _recRate <= 0) _recRate = 48000;

            string fileError = null;

            try
            {
                Directory.CreateDirectory(RecDir);
                string name = "SDR_Twente_" + Util.Khz(_numFreq.Value) + "kHz_" + Util.ModeLabel(_currentMode) + "_" +
                              DateTime.UtcNow.ToString("yyyy-MM-dd_HHmm", Inv) + "UTC";
                _recPath = Path.Combine(RecDir, name + (_recWav ? ".wav" : ".mp3"));
                _recStream = new FileStream(_recPath, FileMode.Create, FileAccess.Write);
                if (_recWav) _recStream.Write(new byte[44], 0, 44);   // plaats voor WAV-kop
            }
            catch (Exception ex)
            {
                fileError = ex.Message;
            }
            if (fileError != null)
            {
                // await mag in C# 5 niet binnen een catch-blok staan
                await RunJsAsync("window.__sdrRec ? window.__sdrRec.stop() : ''");
                SetStatus(Lang.T("Kan opnamebestand niet maken: ", "Cannot create recording file: ") + fileError);
                return;
            }
            _recBytes = 0;
            _recStart = DateTime.Now;
            _recording = true;
            _recTimer.Start();
            UpdateRecButton();
            SetStatus(_recWav
                ? Lang.T("Opname loopt (WAV, MP3-encoder niet beschikbaar)...", "Recording (WAV, MP3 encoder not available)...")
                : Lang.T("Opname loopt (MP3, 128 kbit/s)...", "Recording (MP3, 128 kbit/s)..."));
        }

        private void OnWebMessage(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            string m;
            try { m = e.TryGetWebMessageAsString(); }
            catch (Exception) { return; }
            if (m == null) return;

            if (m.StartsWith("usbtune:"))
            {
                decimal khz;
                if (_usbMode && decimal.TryParse(m.Substring(8), NumberStyles.Float, Inv, out khz))
                    SetFrequencyAndSchedule(khz);
                return;
            }
            if (m == "usbready")
            {
                SendUsbInfo();
                return;
            }
            if (m.StartsWith("notch:"))
            {
                OnAutoNotch(m.Substring(6));
                return;
            }
            if (m.StartsWith("sq:"))
            {
                OnSquelchMessage(m.Substring(3));
                return;
            }
            if (m.StartsWith("sstv:"))
            {
                if (_sstvForm != null && !_sstvForm.IsDisposed) _sstvForm.PushAudio(m);
                return;
            }
            if (m.StartsWith("ft8:"))
            {
                if (_ft8Form != null && !_ft8Form.IsDisposed) _ft8Form.PushAudio(m);
                return;
            }
            if (m.StartsWith("cw:"))
            {
                if (_cwForm != null && !_cwForm.IsDisposed) _cwForm.PushAudio(m);
                return;
            }
            if (m.StartsWith("rtty:"))
            {
                if (_rttyForm != null && !_rttyForm.IsDisposed) _rttyForm.PushAudio(m);
                return;
            }
            if (m.StartsWith("packet:"))
            {
                if (_packetForm != null && !_packetForm.IsDisposed) _packetForm.PushAudio(m);
                return;
            }
            if (m.StartsWith("fax:"))
            {
                if (_faxForm != null && !_faxForm.IsDisposed) _faxForm.PushAudio(m);
                return;
            }
            if (m.StartsWith("rec:"))
            {
                if (!_recording || _recStream == null) return;
                try
                {
                    byte[] b = Convert.FromBase64String(m.Substring(4));
                    _recStream.Write(b, 0, b.Length);
                    _recBytes += b.Length;
                }
                catch (Exception) { }
            }
            else if (m == "recend")
            {
                if (_recording) FinishRecording(true);
            }
        }

        private void FinishRecording(bool askSave)
        {
            if (!_recording) return;
            _recording = false;
            _recTimer.Stop();
            _recEndTimer.Stop();
            TimeSpan dur = DateTime.Now - _recStart;
            try
            {
                if (_recWav) WriteWavHeader(_recStream, _recBytes, _recRate);
                _recStream.Close();
            }
            catch (Exception) { }
            _recStream = null;
            UpdateRecButton();

            if (_recBytes == 0)
            {
                try { File.Delete(_recPath); } catch (Exception) { }
                SetStatus(Lang.T("De opname was leeg en is verwijderd.", "The recording was empty and has been deleted."));
                return;
            }

            if (askSave)
            {
                using (var dlg = new SaveFileDialog())
                {
                    dlg.Title = Lang.T("Opname opslaan", "Save recording");
                    dlg.InitialDirectory = RecDir;
                    dlg.FileName = Path.GetFileName(_recPath);
                    dlg.Filter = _recWav ? Lang.T("WAV-audio (*.wav)|*.wav", "WAV audio (*.wav)|*.wav") : Lang.T("MP3-audio (*.mp3)|*.mp3", "MP3 audio (*.mp3)|*.mp3");
                    if (dlg.ShowDialog(this) == DialogResult.OK &&
                        !string.Equals(dlg.FileName, _recPath, StringComparison.OrdinalIgnoreCase))
                    {
                        try
                        {
                            if (File.Exists(dlg.FileName)) File.Delete(dlg.FileName);
                            File.Move(_recPath, dlg.FileName);
                            _recPath = dlg.FileName;
                        }
                        catch (Exception ex)
                        {
                            MessageBox.Show(this, Lang.T("Verplaatsen mislukt: ", "Moving failed: ") + ex.Message + Lang.T("\n\nDe opname staat in:\n", "\n\nThe recording is located at:\n") + _recPath,
                                Lang.T("Opname", "Recording"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        }
                    }
                }
            }
            SetStatus(Lang.T("Opname opgeslagen (", "Recording saved (") + ((int)dur.TotalMinutes).ToString("00") + ":" + dur.Seconds.ToString("00") + "): " + _recPath);
        }

        private static void WriteWavHeader(Stream s, long dataLen, int rate)
        {
            s.Seek(0, SeekOrigin.Begin);
            using (var w = new BinaryWriter(s, Encoding.ASCII, true))
            {
                w.Write(Encoding.ASCII.GetBytes("RIFF"));
                w.Write((int)(36 + dataLen));
                w.Write(Encoding.ASCII.GetBytes("WAVE"));
                w.Write(Encoding.ASCII.GetBytes("fmt "));
                w.Write(16);
                w.Write((short)1);          // PCM
                w.Write((short)1);          // mono
                w.Write(rate);
                w.Write(rate * 2);          // bytes per seconde
                w.Write((short)2);          // block align
                w.Write((short)16);         // bits per sample
                w.Write(Encoding.ASCII.GetBytes("data"));
                w.Write((int)dataLen);
            }
        }

        private void NavigateTuned()
        {
            if (_usbMode)
            {
                string page = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "usb-sdr.html");
                if (File.Exists(page)) _web.CoreWebView2.Navigate(new Uri(page).AbsoluteUri + "?lang=" + Lang.Code);
                else _web.CoreWebView2.NavigateToString(IdleHtml(Lang.T("Het bestand usb-sdr.html ontbreekt. Voer de installatie opnieuw uit.", "The file usb-sdr.html is missing. Run the installation again.")));
                return;
            }
            _web.CoreWebView2.Navigate(BaseUrl + "?tune=" + FreqString() + _currentMode);
        }

        private async Task TuneAsync()
        {
            UpdateDisplay();
            if (!_receiverOn || !_webReady) return;

            if (_usbMode)
            {
                if (_usb != null) _usb.SetFrequency(CurrentHz, _currentMode);
                SendUsbInfo();
                SetStatus(Lang.T("Afgestemd op ", "Tuned to ") + FreqString() + " kHz " + Util.ModeLabel(_currentMode) + " (" + SdrName + ").");
                return;
            }

            if (!_pageLoaded)
            {
                NavigateTuned();
                return;
            }

            string js =
                "(function(f,m){try{" +
                "var ok=false;" +
                "if(typeof setfreqb==='function'){setfreqb(f);ok=true;}" +
                "else if(typeof setfreq==='function'){setfreq(f);ok=true;}" +
                "if(typeof set_mode==='function'){set_mode(m);}else{ok=false;}" +
                "return ok?'ok':'nofunc';" +
                "}catch(e){return 'err:'+e;}})(" + FreqString() + ",'" + _currentMode + "')";

            string result = await RunJsAsync(js);
            if (result != "ok")
            {
                SetStatus(Lang.T("Pagina wordt opnieuw geladen op ", "Reloading page at ") + FreqString() + " kHz " + Util.ModeLabel(_currentMode) + ".");
                NavigateTuned();
            }
            else
            {
                SetStatus(Lang.T("Afgestemd op ", "Tuned to ") + FreqString() + " kHz " + Util.ModeLabel(_currentMode) + ".");
            }
        }

        private async Task UpdateSmeterAsync()
        {
            bool on = _receiverOn && _pageLoaded && _webReady;
            _smeter.Active = _receiverOn;
            if (!on) return;
            if (_usbMode)
            {
                float d = _usbDbm;
                if (float.IsNaN(d)) _smeter.SetNoValue(); else _smeter.SetDbm(d);
                return;
            }
            string r = await RunJsAsync("window.__sdrSmeter ? window.__sdrSmeter() : 'noscript'");
            double dbm;
            if (r != null && double.TryParse(r, NumberStyles.Float, Inv, out dbm) && dbm > -200 && dbm < 50)
                _smeter.SetDbm(dbm);
            else
                _smeter.SetNoValue();
        }

        private async Task PollPageAsync()
        {
            if (!_receiverOn || !_pageLoaded || !_webReady || _usbMode) return;
            if (_numFreq.Focused || _tuneTimer.Enabled) return;
            if ((DateTime.Now - _lastUserChange).TotalMilliseconds < 1500) return;

            const string js =
                "(function(){try{" +
                "var f=(typeof nominalfreq==='function')?nominalfreq():'';" +
                "var m=(typeof mode!=='undefined')?String(mode).toLowerCase():'';" +
                "return String(f)+'|'+m;" +
                "}catch(e){return '|';}})()";

            string raw = await RunJsAsync(js);
            if (string.IsNullOrEmpty(raw) || raw.IndexOf('|') < 0) return;
            if ((DateTime.Now - _lastUserChange).TotalMilliseconds < 1500) return;

            string[] parts = raw.Split('|');
            _updatingFromPage = true;
            try
            {
                double fd;
                if (double.TryParse(parts[0], NumberStyles.Float, Inv, out fd))
                {
                    decimal khz = Math.Round((decimal)fd, 2);
                    if (khz >= _numFreq.Minimum && khz <= _numFreq.Maximum && khz != _numFreq.Value)
                        _numFreq.Value = khz;
                }
                string ms = parts.Length > 1 ? parts[1] : "";
                if (Array.IndexOf(Modes, ms) >= 0 && ms != _currentMode)
                {
                    _currentMode = ms;
                    SelectModeButton(ms);
                }
            }
            catch (Exception) { }
            finally
            {
                _updatingFromPage = false;
                UpdateDisplay();
            }
        }

        private async Task<string> RunJsAsync(string js)
        {
            string json;
            try
            {
                json = await _web.CoreWebView2.ExecuteScriptAsync(js);
            }
            catch (Exception ex)
            {
                return "err:" + ex.Message;
            }
            if (string.IsNullOrEmpty(json) || json == "null") return null;
            try
            {
                object o = new JavaScriptSerializer().DeserializeObject(json);
                return o == null ? null : Convert.ToString(o, Inv);
            }
            catch (Exception)
            {
                return json;
            }
        }

        // ------------------------------------------------------------------
        // Hulpfuncties
        // ------------------------------------------------------------------
        private string FreqString()
        {
            return _numFreq.Value.ToString("0.##", Inv);
        }

        private void UpdateDisplay()
        {
            _lblFreqDisplay.Text = Util.Khz(_numFreq.Value) + " kHz  " + Util.ModeLabel(_currentMode);
            _lblFreqDisplay.ForeColor = _receiverOn ? Color.FromArgb(80, 255, 120) : Color.FromArgb(70, 90, 75);
        }

        private void SetStatus(string text)
        {
            _lblStatus.Text = text;
        }

        // ------------------------------------------------------------------
        // USB-dongel (RTL-SDR Blog V3 / V4)
        // ------------------------------------------------------------------
        private long CurrentHz { get { return (long)Math.Round(_numFreq.Value * 1000m); } }

        private void BuildUsbOptions(FlowLayoutPanel oPanel)
        {
            oPanel.Controls.Add(MakeHeader(Lang.T("USB-dongel (RTL-SDR Blog V3 / V4)", "USB dongle (RTL-SDR Blog V3 / V4)")));
            var btnUsb = MakeButton(Lang.T("USB-dongel koppelen", "Connect USB dongle"), 284);
            btnUsb.Margin = new Padding(0, 0, 0, 2);
            btnUsb.Click += (s, e) => ConnectUsb();
            _tips.SetToolTip(btnUsb, Lang.T("Zoekt een RTL-SDR-dongel in een USB-poort en schakelt de ontvangst over naar de dongel.\nTerug naar de WebSDR: kies hierboven WebSDR, of kies een adres.", "Looks for an RTL-SDR dongle in a USB port and switches reception to the dongle.\nBack to the WebSDR: choose WebSDR above, or choose an address."));
            oPanel.Controls.Add(btnUsb);
            _lblUsb = new Label
            {
                Width = 284, Height = 32, ForeColor = Color.Gray, Font = new Font("Segoe UI", 8.5f),
                Text = _usbModel.Length > 0 ? Lang.T("Laatst gebruikt: ", "Last used: ") + _usbModel + "." : Lang.T("Nog niet gekoppeld.", "Not connected yet."),
            };
            oPanel.Controls.Add(_lblUsb);

            var gainRow = new FlowLayoutPanel { Width = 284, Height = 28, Margin = new Padding(0), WrapContents = false };
            gainRow.Controls.Add(new Label { Text = Lang.T("Versterking:", "Gain:"), Width = 110, Height = 22, ForeColor = Color.Gainsboro, TextAlign = ContentAlignment.MiddleLeft });
            _cmbUsbGain = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150, MaxDropDownItems = 20 };
            _cmbUsbGain.SelectedIndexChanged += (s, e) =>
            {
                if (_usbLoading) return;
                int i = _cmbUsbGain.SelectedIndex;
                _usbGain = i <= 0 ? -1 : _usbGains[i - 1];
                if (_usb != null) _usb.SetGain(_usbGain);
                SaveUsbSettings();
                SendUsbInfo();
            };
            _tips.SetToolTip(_cmbUsbGain, Lang.T("Versterking van de tuner. Begin rond 30 dB; bij een lange antenne of veel storing lager.\nBij de V3 onder 24 MHz (direct sampling) heeft dit geen invloed.", "Gain of the tuner. Start around 30 dB; lower with a long antenna or a lot of interference.\nWith the V3 below 24 MHz (direct sampling) this has no effect."));
            gainRow.Controls.Add(_cmbUsbGain);
            oPanel.Controls.Add(gainRow);
            FillUsbGains();

            var ppmRow = new FlowLayoutPanel { Width = 284, Height = 28, Margin = new Padding(0), WrapContents = false };
            ppmRow.Controls.Add(new Label { Text = Lang.T("Correctie (ppm):", "Offset (ppm):"), Width = 110, Height = 22, ForeColor = Color.Gainsboro, TextAlign = ContentAlignment.MiddleLeft });
            _numUsbPpm = new NumericUpDown { Minimum = -200, Maximum = 200, Value = Math.Max(-200, Math.Min(200, _usbPpm)), Width = 60 };
            _numUsbPpm.ValueChanged += (s, e) =>
            {
                if (_usbLoading) return;
                _usbPpm = (int)_numUsbPpm.Value;
                if (_usb != null) _usb.SetPpm(_usbPpm);
                SaveUsbSettings();
            };
            _tips.SetToolTip(_numUsbPpm, Lang.T("Frequentiecorrectie van het kristal. De V3 en V4 hebben een nauwkeurig kristal (TCXO): meestal 0 laten.", "Frequency correction of the crystal. The V3 and V4 have an accurate crystal (TCXO): usually leave at 0."));
            ppmRow.Controls.Add(_numUsbPpm);
            oPanel.Controls.Add(ppmRow);

            _chkUsbBias = new CheckBox { Text = Lang.T("Bias-tee aan (4,5 V op de antenne-ingang)", "Bias tee on (4.5 V on antenna input)"), Width = 284, ForeColor = Color.Gainsboro, Checked = _usbBias };
            _chkUsbBias.CheckedChanged += (s, e) =>
            {
                if (_usbLoading) return;
                if (_chkUsbBias.Checked &&
                    MessageBox.Show(this,
                        Lang.T("De bias-tee zet 4,5 volt op de antenne-ingang, voor een actieve antenne of voorversterker.\n\n", "The bias tee puts 4.5 volts on the antenna input, for an active antenna or preamplifier.\n\n") +
                        Lang.T("Zet hem alleen aan als je antenne daarom vraagt. Bij een antenne die gelijkstroom kortsluit ", "Only switch it on if your antenna requires it. With an antenna that short-circuits direct current ") +
                        Lang.T("(bijvoorbeeld een gesloten loop of een balun met een spoel) kan de dongel warm worden.\n\nBias-tee aanzetten?", "(for example a closed loop or a balun with a coil) the dongle may get hot.\n\nSwitch on the bias tee?"),
                        Lang.T("Bias-tee", "Bias tee"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                {
                    _usbLoading = true;
                    _chkUsbBias.Checked = false;
                    _usbLoading = false;
                    return;
                }
                _usbBias = _chkUsbBias.Checked;
                if (_usb != null) _usb.SetBias(_usbBias);
                SaveUsbSettings();
            };
            oPanel.Controls.Add(_chkUsbBias);
            oPanel.Controls.Add(new Label
            {
                Text = Lang.T("Eenmalig nodig: de WinUSB-driver met Zadig (zie Help, F1).", "Needed once: the WinUSB driver with Zadig (see Help, F1)."),
                Width = 284, Height = 36, ForeColor = Color.Gray, Font = new Font("Segoe UI", 8f), Margin = new Padding(0, 2, 0, 8),
            });
            SyncSourceButtons();
        }

        private void FillUsbGains()
        {
            if (_cmbUsbGain == null) return;
            _usbLoading = true;
            _cmbUsbGain.Items.Clear();
            _cmbUsbGain.Items.Add(Lang.T("Automatisch", "Automatic"));
            int sel = 0;
            for (int i = 0; i < _usbGains.Length; i++)
            {
                _cmbUsbGain.Items.Add((_usbGains[i] / 10.0).ToString("0.0", Inv) + " dB");
                // dichtstbijzijnde stap bij de bewaarde versterking
                if (_usbGain >= 0 && (sel == 0 || Math.Abs(_usbGains[i] - _usbGain) < Math.Abs(_usbGains[sel - 1] - _usbGain))) sel = i + 1;
            }
            _cmbUsbGain.SelectedIndex = sel;
            if (sel > 0) _usbGain = _usbGains[sel - 1];
            _usbLoading = false;
        }

        private void SyncSourceButtons()
        {
            if (_rbSrcUsb == null) return;
            _usbLoading = true;
            _rbSrcUsb.Checked = _usbMode;
            _rbSrcWeb.Checked = !_usbMode;
            _usbLoading = false;
        }

        // Schakelt tussen WebSDR en USB-dongel. Staat de ontvanger aan, dan gaat hij met de nieuwe bron verder.
        private void SetSource(bool usb)
        {
            if (usb == _usbMode) { SyncSourceButtons(); return; }
            bool wasOn = _receiverOn;
            if (wasOn) TogglePower();
            _usbMode = usb;
            SyncSourceButtons();
            SaveUsbSettings();
            if (wasOn)
            {
                TogglePower();
                if (!_receiverOn && usb)
                {
                    // dongel startte niet: terug naar de WebSDR
                    _usbMode = false;
                    SyncSourceButtons();
                    SaveUsbSettings();
                    TogglePower();
                }
            }
            else if (_webReady)
            {
                _web.CoreWebView2.NavigateToString(IdleHtml(SdrName));
                SetStatus(_usbMode
                    ? Lang.T("Bron: USB-dongel. Druk op Ontvanger AAN om te luisteren.", "Source: USB dongle. Press Receiver ON to listen.")
                    : Lang.T("Bron: WebSDR (", "Source: WebSDR (") + BaseUrl + Lang.T("). Druk op Ontvanger AAN om te luisteren.", "). Press Receiver ON to listen."));
            }
        }

        // Knop "USB-dongel koppelen": dongel zoeken, tonen wat er gevonden is en overschakelen.
        private void ConnectUsb()
        {
            UsbDongleInfo info;
            if (_usb != null && _usb.Running)
            {
                info = new UsbDongleInfo { Model = _usb.Model, Tuner = _usb.Tuner };
            }
            else
            {
                Cursor = Cursors.WaitCursor;
                try { info = UsbReceiver.Probe(); }
                finally { Cursor = Cursors.Default; }
            }
            if (info.Error != null)
            {
                _lblUsb.Text = Lang.T("Niet gekoppeld: dongel niet gevonden of niet te openen.", "Not connected: dongle not found or cannot be opened.");
                _lblUsb.ForeColor = Color.FromArgb(230, 130, 90);
                SetStatus(Lang.T("USB-dongel niet gekoppeld.", "USB dongle not connected."));
                MessageBox.Show(this, info.Error, Lang.T("USB-dongel", "USB dongle"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            _usbModel = info.Model;
            if (info.Gains.Length > 0)
            {
                _usbGains = info.Gains;
                FillUsbGains();
            }
            _lblUsb.Text = Lang.T("Gekoppeld: ", "Connected: ") + info.Model + " (tuner " + info.Tuner + ").";
            _lblUsb.ForeColor = Color.FromArgb(80, 255, 120);
            SaveUsbSettings();
            if (!_usbMode) SetSource(true);
            if (!_receiverOn) TogglePower();
            if (_receiverOn && _usbMode) SetStatus(Lang.T("Gekoppeld met ", "Connected to ") + info.Model + Lang.T(". Je luistert nu via de USB-dongel.", ". You are now listening via the USB dongle."));
        }

        private bool StartUsb()
        {
            if (_usb == null)
            {
                _usb = new UsbReceiver();
                _usb.Audio += OnUsbAudio;
                _usb.Spectrum += OnUsbSpectrum;
                _usb.Level += d => { _usbDbm = (float)d; };
                _usb.Failed += msg =>
                {
                    try { BeginInvoke(new Action(() => OnUsbFailed(msg))); } catch (Exception) { }
                };
            }
            _usb.SetGain(_usbGain);
            _usb.SetPpm(_usbPpm);
            _usb.SetBias(_usbBias);
            _usb.SetFrequency(CurrentHz, _currentMode);
            Cursor = Cursors.WaitCursor;
            string err;
            try { err = _usb.Start(); }
            finally { Cursor = Cursors.Default; }
            if (err != null)
            {
                if (_lblUsb != null)
                {
                    _lblUsb.Text = Lang.T("Niet gekoppeld: dongel niet gevonden of niet te openen.", "Not connected: dongle not found or cannot be opened.");
                    _lblUsb.ForeColor = Color.FromArgb(230, 130, 90);
                }
                SetStatus(Lang.T("USB-dongel kon niet worden gestart.", "USB dongle could not be started."));
                MessageBox.Show(this, err, Lang.T("USB-dongel", "USB dongle"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            _usbModel = _usb.Model;
            _usbLastCenter = 0;
            if (_lblUsb != null)
            {
                _lblUsb.Text = Lang.T("Gekoppeld: ", "Connected: ") + _usb.Model + " (tuner " + _usb.Tuner + ").";
                _lblUsb.ForeColor = Color.FromArgb(80, 255, 120);
            }
            return true;
        }

        private void StopUsb()
        {
            if (_usb != null) _usb.Stop();
            _usbDbm = float.NaN;
        }

        private void OnUsbFailed(string msg)
        {
            if (_receiverOn && _usbMode) TogglePower();
            if (_lblUsb != null)
            {
                _lblUsb.Text = Lang.T("Verbinding met de dongel verbroken.", "Connection to the dongle lost.");
                _lblUsb.ForeColor = Color.FromArgb(230, 130, 90);
            }
            SetStatus(msg);
            MessageBox.Show(this, msg, Lang.T("USB-dongel", "USB dongle"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        // geluid (uit de leesthread) -> pagina
        private void OnUsbAudio(short[] a, int n)
        {
            if (!_pageLoaded) return;
            var b = new byte[n * 2];
            Buffer.BlockCopy(a, 0, b, 0, n * 2);
            PostUsb("a:" + Convert.ToBase64String(b));
        }

        // watervallijn (uit de leesthread) -> pagina, plus signaalsterkte voor de squelch
        private void OnUsbSpectrum(long center, long tuned, byte[] line)
        {
            if (!_pageLoaded) return;
            PostUsb("w:" + center.ToString(Inv) + ":" + tuned.ToString(Inv) + ":" + Convert.ToBase64String(line));
            float d = _usbDbm;
            if (!float.IsNaN(d)) PostUsb("m:" + d.ToString("0.0", Inv));
            if (center != _usbLastCenter)
            {
                _usbLastCenter = center;
                try { BeginInvoke(new Action(SendUsbInfo)); } catch (Exception) { }
            }
        }

        private void PostUsb(string msg)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try
            {
                BeginInvoke(new Action(() =>
                {
                    try { if (_webReady && _pageLoaded && _usbMode) _web.CoreWebView2.PostWebMessageAsString(msg); }
                    catch (Exception) { }
                }));
            }
            catch (Exception) { }
        }

        private static void UsbPassBand(string mode, out int width, out int shift)
        {
            switch (mode)
            {
                case "usb": width = 2500; shift = 1550; break;
                case "lsb": width = 2500; shift = -1550; break;
                case "cw": width = 500; shift = 0; break;
                case "fm": width = 12000; shift = 0; break;
                default: width = 9000; shift = 0; break;
            }
        }

        // informatieregel en doorlaatband op de pagina bijwerken
        private void SendUsbInfo()
        {
            if (!_usbMode || !_pageLoaded || !_webReady) return;
            string g = _usbGain < 0 ? Lang.T("automatisch", "automatic") : (_usbGain / 10.0).ToString("0.0", Inv) + " dB";
            bool ds = _usb != null && _usb.DirectSampling;
            int w, sh;
            UsbPassBand(_currentMode, out w, out sh);
            try
            {
                _web.CoreWebView2.PostWebMessageAsString("i:" + SdrName + "  |  " + FreqString() + " kHz " + Util.ModeLabel(_currentMode) +
                    Lang.T("  |  versterking ", "  |  gain ") + (ds ? Lang.T("n.v.t. (direct sampling)", "n/a (direct sampling)") : g) + Lang.T("  |  klik in de waterval om af te stemmen", "  |  click in the waterfall to tune"));
                _web.CoreWebView2.PostWebMessageAsString("f:" + w.ToString(Inv) + ":" + sh.ToString(Inv));
            }
            catch (Exception) { }
        }

        private static string UsbFile { get { return Path.Combine(Util.DataDir, "usb-dongel.txt"); } }

        private void LoadUsbSettings()
        {
            try
            {
                if (!File.Exists(UsbFile)) return;
                foreach (var line in File.ReadAllLines(UsbFile))
                {
                    int k = line.IndexOf('=');
                    if (k <= 0) continue;
                    string key = line.Substring(0, k).Trim(), v = line.Substring(k + 1).Trim();
                    int n;
                    if (key == "bron") _usbMode = v == "usb";
                    else if (key == "gain" && int.TryParse(v, NumberStyles.Integer, Inv, out n)) _usbGain = n;
                    else if (key == "ppm" && int.TryParse(v, NumberStyles.Integer, Inv, out n)) _usbPpm = Math.Max(-200, Math.Min(200, n));
                    else if (key == "bias") _usbBias = v == "1";
                    else if (key == "model") _usbModel = v;
                }
            }
            catch (Exception) { }
            _usbLoading = true;
            if (_numUsbPpm != null) _numUsbPpm.Value = _usbPpm;
            if (_chkUsbBias != null) _chkUsbBias.Checked = _usbBias;
            _usbLoading = false;
            if (_lblUsb != null && _usbModel.Length > 0) _lblUsb.Text = Lang.T("Laatst gebruikt: ", "Last used: ") + _usbModel + ".";
            FillUsbGains();
            SyncSourceButtons();
        }

        private void SaveUsbSettings()
        {
            try
            {
                Directory.CreateDirectory(Util.DataDir);
                File.WriteAllLines(UsbFile, new[]
                {
                    "bron=" + (_usbMode ? "usb" : "web"),
                    "gain=" + _usbGain.ToString(Inv),
                    "ppm=" + _usbPpm.ToString(Inv),
                    "bias=" + (_usbBias ? "1" : "0"),
                    "model=" + _usbModel,
                });
            }
            catch (Exception) { }
        }

        private static string IdleHtml(string name)
        {
            return "<html><body style='background:#141418;color:#888;font-family:Segoe UI;" +
                   "display:flex;align-items:center;justify-content:center;height:95vh'>" +
                   "<div style='text-align:center'><h2>" + System.Net.WebUtility.HtmlEncode(name) + "</h2>" +
                   Lang.T("<p>Druk op <b>Ontvanger AAN</b> om te gaan luisteren.</p></div></body></html>", "<p>Press <b>Receiver ON</b> to start listening.</p></div></body></html>");
        }

        // ------------------------------------------------------------------
        // Adres van de SDR-ontvanger (eigen bestand, zodat instellingen.txt niet verandert)
        // ------------------------------------------------------------------
        private static string SdrUrlFile { get { return Path.Combine(Util.DataDir, "ontvanger.txt"); } }

        // Maakt van wat de gebruiker intypt een net adres, bv. "websdr.ewi.utwente.nl:8901"
        // wordt "http://websdr.ewi.utwente.nl:8901/". Geeft null bij een ongeldig adres.
        private static string NormalizeSdrUrl(string text)
        {
            string t = (text ?? "").Trim();
            if (t.Length == 0) return null;
            if (t.IndexOf("://", StringComparison.Ordinal) < 0) t = "http://" + t;
            Uri u;
            if (!Uri.TryCreate(t, UriKind.Absolute, out u)) return null;
            if (u.Scheme != Uri.UriSchemeHttp && u.Scheme != Uri.UriSchemeHttps) return null;
            if (string.IsNullOrEmpty(u.Host)) return null;
            return u.GetLeftPart(UriPartial.Path);
        }

        private static string SdrHost(string url)
        {
            Uri u;
            if (Uri.TryCreate(url, UriKind.Absolute, out u)) return u.IsDefaultPort ? u.Host : u.Host + ":" + u.Port;
            return url;
        }

        private static string LoadSdrUrl()
        {
            try
            {
                if (File.Exists(SdrUrlFile))
                {
                    string line = File.ReadAllText(SdrUrlFile).Trim();
                    if (line.StartsWith("url=", StringComparison.OrdinalIgnoreCase))
                    {
                        string u = NormalizeSdrUrl(line.Substring(4));
                        if (u != null) return u;
                    }
                }
            }
            catch (Exception) { }
            return DefaultUrl;
        }

        // Lijst met eerder gebruikte adressen (rolmenu), in ontvangers.txt: een adres per regel,
        // het laatst gebruikte bovenaan. WebSDR Twente staat altijd als eerste in het rolmenu.
        private static string SdrUrlListFile { get { return Path.Combine(Util.DataDir, "ontvangers.txt"); } }
        private const int MaxSdrUrls = 20;

        private static List<string> LoadSdrUrlList()
        {
            var list = new List<string>();
            try
            {
                if (File.Exists(SdrUrlListFile))
                {
                    foreach (string line in File.ReadAllLines(SdrUrlListFile))
                    {
                        string u = NormalizeSdrUrl(line);
                        if (u == null || string.Equals(u, DefaultUrl, StringComparison.OrdinalIgnoreCase)) continue;
                        if (list.FindIndex(x => string.Equals(x, u, StringComparison.OrdinalIgnoreCase)) >= 0) continue;
                        list.Add(u);
                        if (list.Count >= MaxSdrUrls) break;
                    }
                }
            }
            catch (Exception) { }
            return list;
        }

        private static void SaveSdrUrlList(List<string> list)
        {
            try
            {
                Directory.CreateDirectory(Util.DataDir);
                if (list.Count == 0) { if (File.Exists(SdrUrlListFile)) File.Delete(SdrUrlListFile); }
                else File.WriteAllLines(SdrUrlListFile, list.ToArray());
            }
            catch (Exception) { }
        }

        private void FillSdrUrlList(bool addCurrent = false)
        {
            if (_tbSdrUrl == null) return;
            var list = LoadSdrUrlList();
            // het huidige adres (uit ontvanger.txt) hoort ook in de lijst
            if (addCurrent && !IsDefaultSdr && list.FindIndex(x => string.Equals(x, _sdrUrl, StringComparison.OrdinalIgnoreCase)) < 0)
            {
                list.Insert(0, _sdrUrl);
                SaveSdrUrlList(list);
            }
            _tbSdrUrl.BeginUpdate();
            _tbSdrUrl.Items.Clear();
            _tbSdrUrl.Items.Add(DefaultUrl);
            foreach (string u in list) _tbSdrUrl.Items.Add(u);
            _tbSdrUrl.EndUpdate();
            _tbSdrUrl.Text = _sdrUrl;
        }

        private void RememberSdrUrl(string u)
        {
            if (string.Equals(u, DefaultUrl, StringComparison.OrdinalIgnoreCase)) { FillSdrUrlList(); return; }
            var list = LoadSdrUrlList();
            list.RemoveAll(x => string.Equals(x, u, StringComparison.OrdinalIgnoreCase));
            list.Insert(0, u);
            if (list.Count > MaxSdrUrls) list.RemoveRange(MaxSdrUrls, list.Count - MaxSdrUrls);
            SaveSdrUrlList(list);
            FillSdrUrlList();
        }

        private void RemoveSdrUrl(string text)
        {
            string u = NormalizeSdrUrl(text);
            if (u == null) { _tbSdrUrl.Text = _sdrUrl; return; }
            if (string.Equals(u, DefaultUrl, StringComparison.OrdinalIgnoreCase))
            {
                SetStatus(Lang.T("WebSDR Twente blijft altijd in de lijst staan.", "WebSDR Twente always stays in the list."));
                return;
            }
            var list = LoadSdrUrlList();
            list.RemoveAll(x => string.Equals(x, u, StringComparison.OrdinalIgnoreCase));
            SaveSdrUrlList(list);
            bool current = string.Equals(u, _sdrUrl, StringComparison.OrdinalIgnoreCase);
            SetStatus(SdrHost(u) + Lang.T(" is uit de lijst gehaald.", " has been removed from the list."));
            if (current) ApplySdrUrl(DefaultUrl); // het gebruikte adres weg: terug naar Twente
            else FillSdrUrlList();
        }

        private void ApplySdrUrl(string text)
        {
            string u = NormalizeSdrUrl(text);
            if (u == null)
            {
                MessageBox.Show(this,
                    Lang.T("Dit is geen geldig adres.\n\nVoorbeeld: ", "This is not a valid address.\n\nExample: ") + DefaultUrl,
                    Lang.T("Adres SDR-ontvanger", "Address of SDR receiver"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _tbSdrUrl.Text = _sdrUrl;
                return;
            }
            RememberSdrUrl(u);
            _tbSdrUrl.Text = u;
            if (string.Equals(u, _sdrUrl, StringComparison.OrdinalIgnoreCase))
            {
                if (_usbMode) SetSource(false);   // zelfde adres gekozen: terug naar de WebSDR
                return;
            }
            _sdrUrl = u;
            try
            {
                Directory.CreateDirectory(Util.DataDir);
                if (IsDefaultSdr) { if (File.Exists(SdrUrlFile)) File.Delete(SdrUrlFile); }
                else File.WriteAllText(SdrUrlFile, "url=" + _sdrUrl);
            }
            catch (Exception) { }
            if (_usbMode)
            {
                SetSource(false);                 // ander adres gekozen: terug naar de WebSDR
                return;
            }
            if (!_webReady) return;
            if (_receiverOn)
            {
                SetStatus(Lang.T("Verbinden met ", "Connecting to ") + BaseUrl + " ...");
                NavigateTuned();
            }
            else
            {
                _web.CoreWebView2.NavigateToString(IdleHtml(SdrName));
                SetStatus(Lang.T("Ontvanger staat uit. Adres: ", "Receiver is off. Address: ") + BaseUrl);
            }
        }

        private string SettingsFile { get { return Path.Combine(Util.DataDir, "instellingen.txt"); } }

        private void LoadSettings()
        {
            try
            {
                if (File.Exists(SettingsFile))
                {
                    string[] parts = File.ReadAllText(SettingsFile).Trim().Split(';');
                    decimal f;
                    if (parts.Length >= 2 &&
                        decimal.TryParse(parts[0], NumberStyles.Float, Inv, out f) &&
                        f >= _numFreq.Minimum && f <= _numFreq.Maximum)
                    {
                        _numFreq.Value = f;
                        if (Array.IndexOf(Modes, parts[1]) >= 0)
                        {
                            _currentMode = parts[1];
                            _updatingFromPage = true;
                            SelectModeButton(_currentMode);
                            _updatingFromPage = false;
                        }
                    }
                    if (parts.Length >= 3) _chkMute.Checked = (parts[2] == "1");
                    int st;
                    if (parts.Length >= 4 && int.TryParse(parts[3], out st) && st >= 0 && st < StepNames.Length)
                        _cmbStep.SelectedIndex = st;
                    if (parts.Length >= 5) _chkCrop.Checked = (parts[4] != "0");
                    // squelch: vanaf 1.0.1.14 de stand van de schuif in veld 9; oude aan/uit-stand wordt S3
                    int sq;
                    if (parts.Length >= 9 && int.TryParse(parts[8], out sq)) _squelchLevel = Math.Max(0, Math.Min(13, sq));
                    else if (parts.Length >= 6 && parts[5] == "1") _squelchLevel = 3;
                    _sqLoading = true;
                    _trkSquelch.Value = _squelchLevel;
                    _sqLoading = false;
                    int ct, cb;
                    if (parts.Length >= 8 && int.TryParse(parts[6], out ct) && int.TryParse(parts[7], out cb))
                    {
                        _numCropTop.Value = Math.Max(_numCropTop.Minimum, Math.Min(_numCropTop.Maximum, ct));
                        _numCropBottom.Value = Math.Max(_numCropBottom.Minimum, Math.Min(_numCropBottom.Maximum, cb));
                    }
                    int th;
                    if (parts.Length >= 10 && int.TryParse(parts[9], out th) && th >= TabsMin) _tabsHeight = th;
                    if (parts.Length >= 11 && int.TryParse(parts[10], out th) && th >= TabsMin) _tabsHeightSmall = th;
                    int vol;
                    if (parts.Length >= 12 && int.TryParse(parts[11], out vol)) _trkVolume.Value = Math.Max(0, Math.Min(100, vol));
                }
            }
            catch (Exception) { }
            UpdateDisplay();
        }

        private void SaveSettings()
        {
            try
            {
                Directory.CreateDirectory(Util.DataDir);
                File.WriteAllText(SettingsFile,
                    FreqString() + ";" + _currentMode + ";" + (_chkMute.Checked ? "1" : "0") + ";" + _cmbStep.SelectedIndex + ";" + (_chkCrop.Checked ? "1" : "0") + ";" + (_squelchLevel > 0 ? "1" : "0") + ";" + (int)_numCropTop.Value + ";" + (int)_numCropBottom.Value + ";" + _squelchLevel + ";" + _tabsHeight + ";" + _tabsHeightSmall + ";" + _trkVolume.Value);
            }
            catch (Exception) { }
        }
    }
}
