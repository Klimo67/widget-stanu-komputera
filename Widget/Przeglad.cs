// Okno „Przegląd komputera”: lista z zielonymi, żółtymi i czerwonymi kropkami.
// Tylko sprawdza. Naprawianie odbywa się w oknach, które otwierają przyciski.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using System.Xml;
using Microsoft.Win32;

class Punkt
{
    public string Tytul, Stan = "sprawdzam…", Guzik; public Ocena Ocena = Ocena.Trwa; public MethodInvoker Akcja; public Action<Punkt> Sprawdz;
    public bool Ukryj; // np. bateria w komputerze stacjonarnym
    public void Ustal(Ocena o, string s) { Ocena = o; Stan = s; }
}

static class Przeglad
{
    [DllImport("kernel32.dll")] static extern ulong GetTickCount64();

    static Ocena Gorsza(Ocena a, Ocena b) { return a > b ? a : b; }

    static void WolneMiejsce(Punkt p)
    {
        Ocena o = Ocena.Dobrze; List<string> l = new List<string>();
        foreach (string d in Sprzet.Dyski)
            try
            {
                DriveInfo i = new DriveInfo(d); double w = i.AvailableFreeSpace / 1073741824.0, r = i.TotalSize / 1073741824.0;
                o = Gorsza(o, OcenaMiejsca.Dla(d, w, r)); l.Add(d + ": " + Math.Floor(w) + " z " + Math.Round(r) + " GB");
            }
            catch { }
        p.Ustal(l.Count == 0 ? Ocena.Nieznane : o, l.Count == 0 ? "nie udało się sprawdzić" : string.Join(", ", l.ToArray()));
    }

    static void Dysk(Punkt p)
    {
        List<StanDysku> l = Zdrowie.Odczytaj(); if (l.Count == 0) { p.Ustal(Ocena.Nieznane, "ten komputer nie podaje takich danych"); return; }
        Ocena o = Ocena.Dobrze; List<string> t = new List<string>();
        foreach (StanDysku s in l)
        {
            bool zly = Zdrowie.Problem(s) != null; if (zly) o = Ocena.Zle;
            t.Add(s.Litery + " " + (zly ? "zgłasza problem, zrób kopię plików" : "dobre" + (s.TylkoOcena ? "" : ", zużycie " + s.Zuzycie + "%")));
        }
        p.Ustal(o, string.Join("\n", t.ToArray()));
    }

    // Stan w Centrum zabezpieczeń: bit 0x1000 = włączony, 0x10 = nieaktualny.
    public static void OcenAntywirus(Punkt p, List<KeyValuePair<string, int>> l)
    {
        if (l.Count == 0) { p.Ustal(Ocena.Nieznane, "nie udało się sprawdzić"); return; }
        string stary = null;
        foreach (KeyValuePair<string, int> a in l)
            if ((a.Value & 0x1000) != 0)
            {
                if ((a.Value & 0x10) == 0) { p.Ustal(Ocena.Dobrze, a.Key + ": włączony i aktualny"); return; }
                stary = a.Key;
            }
        if (stary != null) p.Ustal(Ocena.Uwaga, stary + ": włączony, ale nieaktualny"); else p.Ustal(Ocena.Zle, "WYŁĄCZONY");
    }

    static List<KeyValuePair<string, int>> Centrum(string klasa)
    {
        List<KeyValuePair<string, int>> l = new List<KeyValuePair<string, int>>();
        using (ManagementObjectSearcher q = new ManagementObjectSearcher(@"root\SecurityCenter2", "SELECT displayName, productState FROM " + klasa))
            foreach (ManagementObject o in q.Get()) l.Add(new KeyValuePair<string, int>(Convert.ToString(o["displayName"]), Convert.ToInt32(o["productState"])));
        return l;
    }

    static void Zapora(Punkt p)
    {
        foreach (KeyValuePair<string, int> a in Centrum("FirewallProduct")) if ((a.Value & 0x1000) != 0) { p.Ustal(Ocena.Dobrze, a.Key + ": włączona"); return; }
        dynamic f = Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FwPolicy2", true));
        int profile = (int)f.CurrentProfileTypes; bool ok = true;
        foreach (int x in new int[] { 1, 2, 4 }) if ((profile & x) != 0 && !(bool)f.FirewallEnabled[x]) ok = false;
        p.Ustal(ok ? Ocena.Dobrze : Ocena.Zle, ok ? "zapora Windows włączona" : "zapora Windows WYŁĄCZONA");
    }

    static string Ile(int n, string jeden, string kilka, string wiele)
    {
        int d = n % 10, s = n % 100; return n + " " + (n == 1 ? jeden : d >= 2 && d <= 4 && (s < 12 || s > 14) ? kilka : wiele);
    }

    static void Poprawki(Punkt p)
    {
        int n = 0; foreach (Aktualizacja a in Aktualizacje.Windows()) if (!a.Odradzana && a.Uwagi == "") n++;
        p.Ustal(n == 0 ? Ocena.Dobrze : Ocena.Uwaga, n == 0 ? "wszystko aktualne" : Ile(n, "aktualizacja czeka", "aktualizacje czekają", "aktualizacji czeka"));
    }

    static void NoweProgramy(Punkt p)
    {
        int n = Aktualizacje.Programy().Count;
        p.Ustal(n == 0 ? Ocena.Dobrze : Ocena.Uwaga, n == 0 ? "wszystkie aktualne" : Ile(n, "program ma nowszą wersję", "programy mają nowszą wersję", "programów ma nowszą wersję"));
    }

    static void Autostart(Punkt p)
    {
        int n = 0; foreach (WpisStartu w in Start.Lista()) if (w.Wlaczony && !w.Zostaw && w.Klucz != "WidgetStanu") n++;
        p.Ustal(n <= 6 ? Ocena.Dobrze : Ocena.Uwaga, n == 0 ? "nic zbędnego się nie uruchamia" : Ile(n, "program, który można wyłączyć", "programy, które można wyłączyć", "programów, które można wyłączyć"));
    }

    public static void OcenBaterie(Punkt p, long fabryczna, long teraz, long cykle)
    {
        if (fabryczna <= 0 || teraz <= 0) { p.Ustal(Ocena.Nieznane, "bateria nie podaje swojego stanu"); return; }
        int proc = (int)Math.Min(100, Math.Round(100.0 * teraz / fabryczna));
        p.Ustal(proc >= 75 ? Ocena.Dobrze : proc >= 50 ? Ocena.Uwaga : Ocena.Zle, "mieści " + proc + "% tego co nowa" + (cykle > 0 ? ", cykle ładowania: " + cykle : "") + (proc < 50 ? ", warto wymienić" : ""));
    }

    static void Bateria(Punkt p)
    {
        if ((SystemInformation.PowerStatus.BatteryChargeStatus & BatteryChargeStatus.NoSystemBattery) != 0) { p.Ukryj = true; p.Ustal(Ocena.Dobrze, ""); return; }
        string plik = Path.Combine(Path.GetTempPath(), "widget-bateria-" + Guid.NewGuid().ToString("N") + ".xml");
        try
        {
            ProcessStartInfo s = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "powercfg.exe"), "/batteryreport /xml /output \"" + plik + "\"");
            s.UseShellExecute = false; s.CreateNoWindow = true;
            using (Process x = Process.Start(s)) if (!x.WaitForExit(20000)) { x.Kill(); throw new TimeoutException(); }
            XmlDocument d = new XmlDocument(); d.Load(plik); long f = 0, t = 0, c = 0;
            foreach (XmlNode b in d.GetElementsByTagName("Battery"))
                foreach (XmlNode e in b.ChildNodes)
                {
                    long v; if (!long.TryParse(e.InnerText, out v)) continue;
                    if (e.LocalName == "DesignCapacity") f += v; else if (e.LocalName == "FullChargeCapacity") t += v; else if (e.LocalName == "CycleCount") c = Math.Max(c, v);
                }
            OcenBaterie(p, f, t, c);
        }
        finally { try { File.Delete(plik); } catch { } }
    }

    static void Restart(Punkt p)
    {
        bool czeka; using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired")) czeka = k != null;
        int dni = (int)(GetTickCount64() / 86400000);
        if (czeka) p.Ustal(Ocena.Uwaga, "Windows czeka na ponowne uruchomienie");
        else p.Ustal(dni < 14 ? Ocena.Dobrze : Ocena.Uwaga, dni == 0 ? "mniej niż dobę temu" : (dni == 1 ? "1 dzień" : dni + " dni") + " temu" + (dni >= 14 ? ", uruchom komputer ponownie" : ""));
    }

    static MethodInvoker Otworz(string s) { return delegate { try { Process.Start(s); } catch { } }; }
    static Punkt Nowy(string t, Action<Punkt> f, string g, MethodInvoker a) { Punkt p = new Punkt(); p.Tytul = t; p.Sprawdz = f; p.Guzik = g; p.Akcja = a; return p; }

    public static List<Punkt> Punkty(MethodInvoker porzadki, MethodInvoker miejsca, MethodInvoker autostart)
    {
        List<Punkt> l = new List<Punkt>();
        l.Add(Nowy("Wolne miejsce", WolneMiejsce, "Co zajmuje miejsce", miejsca));
        l.Add(Nowy("Zdrowie dysku", Dysk, null, null));
        l.Add(Nowy("Antywirus", delegate(Punkt p) { OcenAntywirus(p, Centrum("AntiVirusProduct")); }, "Zabezpieczenia", Otworz("windowsdefender:")));
        l.Add(Nowy("Zapora", Zapora, "Zabezpieczenia", Otworz("windowsdefender:")));
        l.Add(Nowy("Windows i sterowniki", Poprawki, "Porządki", porzadki));
        l.Add(Nowy("Aktualizacje programów", NoweProgramy, "Porządki", porzadki));
        l.Add(Nowy("Autostart", Autostart, "Autostart", autostart));
        l.Add(Nowy("Bateria", Bateria, null, null));
        l.Add(Nowy("Ostatnie uruchomienie", Restart, null, null));
        return l;
    }
}

class Kropka : Control
{
    Ocena o; public Ocena Ocena { get { return o; } set { o = value; Invalidate(); } }
    public Kropka() { SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint, true); }
    protected override void OnPaint(PaintEventArgs e)
    {
        Color c = o == Ocena.Dobrze ? Color.FromArgb(40, 180, 80) : o == Ocena.Uwaga ? Color.FromArgb(240, 180, 0) : o == Ocena.Zle ? Color.FromArgb(220, 50, 40) : Color.Silver;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias; using (SolidBrush b = new SolidBrush(c)) e.Graphics.FillEllipse(b, 1, 1, Width - 3, Height - 3);
    }
}

class OknoPrzeglad : Form
{
    readonly List<Punkt> punkty; readonly TableLayoutPanel t = new TableLayoutPanel(); readonly Label wynik = new Label(); readonly Button ponow = new Button();
    readonly List<Kropka> kropki = new List<Kropka>(); readonly List<Label> stany = new List<Label>(); readonly List<Button> guziki = new List<Button>(); readonly List<Label> tytuly = new List<Label>();
    int zostalo; public bool Gotowe { get { return zostalo == 0; } }

    public OknoPrzeglad(Icon ikona, List<Punkt> l)
    {
        punkty = l; Text = "Przegląd komputera"; Icon = ikona; Font = new Font("Segoe UI", 10); TopMost = true; MaximizeBox = false;
        FormBorderStyle = FormBorderStyle.FixedDialog; AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink; StartPosition = FormStartPosition.CenterScreen; Padding = new Padding(14);
        float sk; using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) sk = g.DpiX / 96f;
        FlowLayoutPanel p = new FlowLayoutPanel(); p.FlowDirection = FlowDirection.TopDown; p.WrapContents = false; p.AutoSize = true; p.AutoSizeMode = AutoSizeMode.GrowAndShrink; p.Location = new Point(14, 14);
        wynik.AutoSize = true; wynik.Font = new Font("Segoe UI", 12, FontStyle.Bold); wynik.Margin = new Padding(3, 3, 3, 10); p.Controls.Add(wynik);
        t.ColumnCount = 4; t.AutoSize = true; t.AutoSizeMode = AutoSizeMode.GrowAndShrink; t.Margin = new Padding(0, 0, 0, 8); p.Controls.Add(t);
        t.ColumnStyles.Add(new ColumnStyle()); t.ColumnStyles.Add(new ColumnStyle()); t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 340 * sk)); t.ColumnStyles.Add(new ColumnStyle());
        for (int i = 0; i < l.Count; i++)
        {
            Punkt x = l[i]; Kropka k = new Kropka(); k.Size = new Size((int)(16 * sk), (int)(16 * sk)); k.Anchor = AnchorStyles.None; kropki.Add(k);
            Label a = new Label(); a.Text = x.Tytul; a.AutoSize = true; a.Font = new Font(Font, FontStyle.Bold); a.Anchor = AnchorStyles.Left; a.Margin = new Padding(6, 9, 14, 9); tytuly.Add(a);
            Label b = new Label(); b.AutoSize = true; b.MaximumSize = new Size((int)(330 * sk), 0); b.Anchor = AnchorStyles.Left; b.UseMnemonic = false; stany.Add(b);
            Button g = new Button(); g.AutoSize = true; g.Padding = new Padding(6, 1, 6, 1); g.Anchor = AnchorStyles.Left | AnchorStyles.Right; g.Text = x.Guzik ?? ""; g.Visible = x.Guzik != null; guziki.Add(g);
            if (x.Akcja != null) g.Click += delegate { x.Akcja(); };
            t.Controls.Add(k, 0, i); t.Controls.Add(a, 1, i); t.Controls.Add(b, 2, i); t.Controls.Add(g, 3, i);
        }
        ponow.Text = "Sprawdź ponownie"; ponow.AutoSize = true; ponow.Padding = new Padding(8, 2, 8, 2); ponow.Click += delegate { Sprawdz(); }; p.Controls.Add(ponow);
        Controls.Add(p); Odswiez();
    }

    protected override void OnShown(EventArgs e) { base.OnShown(e); Activate(); TopMost = false; Sprawdz(); }

    // Każdy punkt sprawdza się osobno, więc szybkie wyniki widać od razu, a aktualizacje dochodzą na końcu.
    void Sprawdz()
    {
        if (zostalo > 0) return;
        zostalo = punkty.Count;
        foreach (Punkt p in punkty)
        {
            Punkt x = p; x.Ustal(Ocena.Trwa, "sprawdzam…");
            Thread w = new Thread((ThreadStart)delegate
            {
                Punkt n = new Punkt(); try { x.Sprawdz(n); } catch { n.Ustal(Ocena.Nieznane, "nie udało się sprawdzić"); }
                try { BeginInvoke((MethodInvoker)delegate { x.Ustal(n.Ocena, n.Stan); x.Ukryj = n.Ukryj; zostalo--; Odswiez(); }); } catch { }
            });
            w.IsBackground = true; w.SetApartmentState(ApartmentState.STA); w.Priority = ThreadPriority.BelowNormal; w.Start();
        }
        Odswiez();
    }

    public static string Werdykt(List<Punkt> l, int zostalo)
    {
        int zle = l.FindAll(delegate(Punkt p) { return p.Ocena == Ocena.Zle; }).Count, uwaga = l.FindAll(delegate(Punkt p) { return p.Ocena == Ocena.Uwaga; }).Count;
        int nieznane = l.FindAll(delegate(Punkt p) { return p.Ocena == Ocena.Nieznane; }).Count;
        if (zostalo > 0) return "Sprawdzam, to może potrwać minutę…";
        if (zle > 0) return "Wymaga naprawy: " + zle + (uwaga > 0 ? ", warto zajrzeć: " + uwaga : "");
        if (uwaga > 0) return "Nic pilnego, warto zajrzeć: " + uwaga;
        return nieznane > 0 ? "Bez problemów, ale nie wszystko dało się sprawdzić" : "Wszystko w porządku";
    }

    void Odswiez()
    {
        t.SuspendLayout();
        for (int i = 0; i < punkty.Count; i++)
        {
            Punkt p = punkty[i]; kropki[i].Ocena = p.Ocena; stany[i].Text = p.Stan;
            kropki[i].Visible = tytuly[i].Visible = stany[i].Visible = !p.Ukryj; guziki[i].Visible = !p.Ukryj && p.Guzik != null;
        }
        t.ResumeLayout(true); wynik.Text = Werdykt(punkty, zostalo); ponow.Enabled = zostalo == 0;
    }
}
