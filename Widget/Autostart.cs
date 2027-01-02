// Zakładka „Autostart”: co uruchamia się razem z Windows, wyłączanie tego i zamykanie od razu.
// Wpisy nie są kasowane, tylko oznaczane jako wyłączone, tak jak robi to Menedżer zadań.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

class WpisStartu
{
    public string Rodzaj, Klucz;            // skąd pochodzi i jak się tam nazywa
    public string Nazwa, Plik = "", Folder = "", Uwagi = "";
    public bool Wlaczony, Zostaw;
    public List<int> Pidy = new List<int>(); public long Pamiec;
}

static class Start
{
    const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run", Run32 = @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run";
    const string Zgody = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";
    const string Sklep = @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\";

    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint a, bool b, int pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageNameW(IntPtr h, uint f, StringBuilder s, ref int n);
    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)] static extern int SHLoadIndirectString(string s, StringBuilder o, int n, IntPtr r);

    // Rodzaj -> (gałąź, klucz z wpisami, klucz ze zgodami). Tylko te miejsca wolno zmieniać.
    static bool Miejsce(string rodzaj, out RegistryKey galaz, out string run, out string zgody)
    {
        galaz = rodzaj.StartsWith("HKLM") ? Registry.LocalMachine : Registry.CurrentUser; run = null; zgody = null;
        if (rodzaj == "HKCU" || rodzaj == "HKLM") { run = Run; zgody = Zgody + "Run"; }
        else if (rodzaj == "HKLM32") { run = Run32; zgody = Zgody + "Run32"; }
        else if (rodzaj == "HKCU-folder" || rodzaj == "HKLM-folder") zgody = Zgody + "StartupFolder";
        return zgody != null;
    }

    static string FolderStartu(string rodzaj)
    {
        return Environment.GetFolderPath(rodzaj == "HKLM-folder" ? Environment.SpecialFolder.CommonStartup : Environment.SpecialFolder.Startup);
    }

    static bool Wlaczony(RegistryKey galaz, string zgody, string nazwa)
    {
        using (RegistryKey k = galaz.OpenSubKey(zgody))
        {
            byte[] b = k == null ? null : k.GetValue(nazwa) as byte[];
            return b == null || b.Length == 0 || (b[0] & 1) == 0;
        }
    }

    public static string PlikZPolecenia(string p)
    {
        p = Environment.ExpandEnvironmentVariables(p ?? "").Trim();
        if (p.StartsWith("\"")) { int k = p.IndexOf('"', 1); return k > 0 ? p.Substring(1, k - 1) : ""; }
        int e = p.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        return e > 0 ? p.Substring(0, e + 4) : p.Split(' ')[0];
    }

    static WpisStartu Nowy(string rodzaj, string klucz, string plik, bool wl)
    {
        WpisStartu w = new WpisStartu(); w.Rodzaj = rodzaj; w.Klucz = klucz; w.Plik = plik; w.Wlaczony = wl; w.Nazwa = klucz;
        try
        {
            if (File.Exists(plik))
            {
                string o = FileVersionInfo.GetVersionInfo(plik).FileDescription; if (!string.IsNullOrWhiteSpace(o)) w.Nazwa = o.Trim();
                w.Folder = Path.GetDirectoryName(plik);
            }
            else if (Path.IsPathRooted(plik)) w.Uwagi = "Martwy wpis, programu już nie ma";
        }
        catch { }
        return w;
    }

    public static List<WpisStartu> Lista()
    {
        List<WpisStartu> l = new List<WpisStartu>();
        foreach (string r in new string[] { "HKCU", "HKLM", "HKLM32" })
        {
            RegistryKey g; string run, zg; Miejsce(r, out g, out run, out zg);
            using (RegistryKey k = g.OpenSubKey(run))
                if (k != null) foreach (string n in k.GetValueNames())
                    if (n != "") l.Add(Nowy(r, n, PlikZPolecenia(k.GetValue(n) as string), Wlaczony(g, zg, n)));
        }
        foreach (string r in new string[] { "HKCU-folder", "HKLM-folder" })
        {
            RegistryKey g; string run, zg; Miejsce(r, out g, out run, out zg); string f = FolderStartu(r);
            if (!Directory.Exists(f)) continue;
            foreach (string p in Directory.GetFiles(f))
            {
                string n = Path.GetFileName(p), cel = p; if (n.ToLowerInvariant() == "desktop.ini") continue;
                if (n.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
                    try { dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); cel = sh.CreateShortcut(p).TargetPath; } catch { }
                l.Add(Nowy(r, n, cel, Wlaczony(g, zg, n)));
            }
        }
        try { ZeSklepu(l); } catch { }
        try { dynamic s = Harmonogram(); Zadania(s.GetFolder("\\"), l); } catch { }
        foreach (WpisStartu w in l) Doradz(w);
        foreach (string av in Powiazania.Antywirusy()) // także te, których nazwy nie znam
        {
            string f; try { f = Path.GetDirectoryName(av); } catch { continue; } if (f.Split((char)92).Length < 3) continue;
            foreach (WpisStartu w in l) if (w.Plik != "" && WFolderze(w.Plik, f)) { w.Zostaw = true; w.Uwagi = "Zostaw: antywirus"; }
        }
        Uruchomione(l);
        foreach (WpisStartu w in l) if (w.Zostaw && !w.Wlaczony && w.Pidy.Count == 0) { w.Zostaw = false; w.Uwagi = ""; }
        l.Sort(delegate(WpisStartu a, WpisStartu b)
        {
            if (a.Wlaczony != b.Wlaczony) return a.Wlaczony ? -1 : 1;
            return a.Pamiec != b.Pamiec ? b.Pamiec.CompareTo(a.Pamiec) : string.Compare(a.Nazwa, b.Nazwa, StringComparison.CurrentCultureIgnoreCase);
        });
        return l;
    }

    // Aplikacje ze sklepu: stan 2 = włączone, 0 i 1 = wyłączone; pozostałymi rządzi administrator.
    static void ZeSklepu(List<WpisStartu> l)
    {
        Dictionary<string, string[]> pakiety = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        using (RegistryKey r = Registry.CurrentUser.OpenSubKey(Sklep + @"Repository\Packages"))
            if (r != null) foreach (string n in r.GetSubKeyNames())
                using (RegistryKey k = r.OpenSubKey(n))
                {
                    string[] c = n.Split('_'); string root = k.GetValue("PackageRootFolder") as string;
                    if (c.Length < 5 || root == null || c[3] != "") continue;
                    pakiety[c[0] + "_" + c[4]] = new string[] { root, k.GetValue("DisplayName") as string, n };
                }
        using (RegistryKey s = Registry.CurrentUser.OpenSubKey(Sklep + "SystemAppData"))
            if (s != null) foreach (string p in s.GetSubKeyNames())
            {
                string[] info; if (!pakiety.TryGetValue(p, out info)) continue;
                using (RegistryKey k = s.OpenSubKey(p))
                    foreach (string z in k.GetSubKeyNames())
                        using (RegistryKey t = k.OpenSubKey(z))
                        {
                            object st = t.GetValue("State"); if (!(st is int) || t.GetValue("UserEnabledStartupOnce") == null && t.GetValue("LastDisabledTime") == null) continue;
                            if ((int)st > 2) continue;
                            WpisStartu w = new WpisStartu(); w.Rodzaj = "SKLEP"; w.Klucz = p + @"\" + z; w.Folder = info[0]; w.Wlaczony = (int)st == 2;
                            w.Nazwa = Tekst(info[1], info[2]) ?? p.Split('_')[0]; l.Add(w);
                        }
            }
    }

    public static bool JestPakiet(string nazwa)
    {
        using (RegistryKey r = Registry.CurrentUser.OpenSubKey(Sklep + @"Repository\Packages"))
            return r == null || Array.Exists(r.GetSubKeyNames(), delegate(string n) { return n.StartsWith(nazwa + "_", StringComparison.OrdinalIgnoreCase); });
    }

    public static string NazwaPakietu(string pelna)
    {
        try { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Sklep + @"Repository\Packages\" + pelna)) return k == null ? null : Tekst(k.GetValue("DisplayName") as string, pelna); } catch { return null; }
    }

    // Nazwa aplikacji ze sklepu bywa odnośnikiem do tekstu w jej plikach.
    static string Tekst(string s, string pakiet)
    {
        if (string.IsNullOrEmpty(s)) return null;
        if (!s.StartsWith("@") && !s.StartsWith("ms-resource:")) return s;
        List<string> proby = new List<string>();
        if (s.StartsWith("@")) proby.Add(s);
        else if (s.StartsWith("ms-resource://")) proby.Add("@{" + pakiet + "?" + s + "}");
        else
        {
            string r = s.Substring(12).TrimStart((char)47), n = pakiet.Split((char)95)[0];
            proby.Add("@{" + pakiet + "?ms-resource://" + n + "/Resources/" + r + "}"); proby.Add("@{" + pakiet + "?ms-resource://" + n + "/" + r + "}");
        }
        StringBuilder b = new StringBuilder(256);
        foreach (string x in proby) if (SHLoadIndirectString(x, b, 256, IntPtr.Zero) == 0 && b.Length > 0 && !b.ToString().StartsWith("ms-resource")) return b.ToString();
        return null;
    }

    static dynamic Harmonogram() { dynamic s = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service")); s.Connect(); return s; }

    // Zadania uruchamiane przy logowaniu, bez zadań samego Windows.
    static void Zadania(dynamic folder, List<WpisStartu> l)
    {
        foreach (dynamic t in folder.GetTasks(1))
            try
            {
                bool logowanie = false; foreach (dynamic tr in t.Definition.Triggers) if ((int)tr.Type == 9 && (bool)tr.Enabled) logowanie = true;
                if (!logowanie) continue;
                foreach (dynamic a in t.Definition.Actions)
                    if ((int)a.Type == 0)
                    {
                        WpisStartu w = Nowy("ZADANIE", (string)t.Path, PlikZPolecenia((string)a.Path), (bool)t.Enabled);
                        if (w.Nazwa == w.Klucz) w.Nazwa = (string)t.Name; l.Add(w); break;
                    }
            }
            catch { }
        foreach (dynamic f in folder.GetFolders(0)) if ((string)f.Path != @"\Microsoft") Zadania(f, l);
    }

    static void Doradz(WpisStartu w)
    {
        string s = (w.Nazwa + " " + w.Klucz + " " + w.Plik).ToLowerInvariant();
        string[,] rady = {
            // Antywirusy po folderze programu, bo same nazwy (np. "eset") trafiają się też w innych słowach.
            { @"\avast software\avast\", "Zostaw: antywirus" }, { @"\avg\antivirus\", "Zostaw: antywirus" }, { @"\eset\", "Zostaw: antywirus" }, { @"\bitdefender\", "Zostaw: antywirus" },
            { @"\kaspersky lab\", "Zostaw: antywirus" }, { @"\avira\", "Zostaw: antywirus" }, { @"\mcafee\", "Zostaw: antywirus" }, { @"\norton", "Zostaw: antywirus" }, { @"\malwarebytes\", "Zostaw: antywirus" },
            { "securityhealth", "Zostaw: zabezpieczenia Windows" }, { "rtkaud", "Zostaw: dźwięk" }, { "realtek", "Zostaw: dźwięk" },
            { "lightstudio", "Światełka, można wyłączyć" }, { "omenoverlay", "Nakładka w grach, niepotrzebna" }, { "claudestartup", "Zamknięcie przerwie pracę Claude" },
            { "omen", "Zostaw: sterowanie laptopem" }, { "widgetstanu", "To ten widget" }, { "synaptics", "Zostaw: touchpad" }, { "elantech", "Zostaw: touchpad" }, { "etdctrl", "Zostaw: touchpad" }, { "dolby", "Zostaw: dźwięk" },
            { @"\acronis\", "Zostaw: kopie zapasowe" }, { @"\veeam\", "Zostaw: kopie zapasowe" }, { @"\macrium\", "Zostaw: kopie zapasowe" }, { "veracrypt", "Zostaw: zaszyfrowane pliki" }, { "procertum", "Zostaw: podpis elektroniczny" }, { "szafir", "Zostaw: podpis elektroniczny" }, { "simplysign", "Zostaw: podpis elektroniczny" },
            { "forticlient", "Zostaw: połączenie z siecią firmy" }, { "anyconnect", "Zostaw: połączenie z siecią firmy" }, { @"\lenovo\", "Zostaw: sterowanie laptopem" }, { @"\dell\", "Zostaw: sterowanie laptopem" }, { @"\asus\", "Zostaw: sterowanie laptopem" }, { @"\acer\", "Zostaw: sterowanie laptopem" }, { @"\msi\", "Zostaw: sterowanie laptopem" }, { @"\hp\", "Zostaw: sterowanie laptopem" },
            { "endorfy", "Podświetlenie i makra klawiatury" }, { "keepass", "Można wyłączyć, tylko przyspiesza start KeePass" },
            { "powertoys", "Wyłącz, jeśli nie używasz jego skrótów" }, { "commandpalette", "Wyłącz, jeśli nie używasz" },
            { "onedrive", "Wyłącz, jeśli nie używasz chmury" }, { "steam", "Można wyłączyć" }, { "epic", "Można wyłączyć" }, { "gog", "Można wyłączyć" },
            { "ea app", "Można wyłączyć" }, { "eadm", "Można wyłączyć" }, { "overwolf", "Można wyłączyć" }, { "discord", "Można wyłączyć" },
            { "teams", "Można wyłączyć" }, { "adobe", "Można wyłączyć" }, { "msedge", "Można wyłączyć" }, { "spotify", "Można wyłączyć" }, { "telegram", "Można wyłączyć" } };
        for (int i = 0; i < rady.GetLength(0); i++)
            if (s.Contains(rady[i, 0])) { if (w.Uwagi == "") w.Uwagi = rady[i, 1]; w.Zostaw = rady[i, 1].StartsWith("Zostaw"); return; }
    }

    static string Sciezka(int pid)
    {
        IntPtr h = OpenProcess(0x1000, false, pid); if (h == IntPtr.Zero) return "";
        try { StringBuilder b = new StringBuilder(1024); int n = 1024; return QueryFullProcessImageNameW(h, 0, b, ref n) ? b.ToString() : ""; }
        finally { CloseHandle(h); }
    }

    static bool WFolderze(string plik, string folder) { return plik.StartsWith(folder.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase); }

    // Czy proces należy do wpisu: ten sam plik albo pomocnik z folderu programu (nie z folderów wspólnych i nie gra ze Steama).
    public static bool Nalezy(WpisStartu w, string p)
    {
        string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        if (p == "" || WFolderze(p, windows)) return false;
        if (w.Plik != "" && string.Equals(p, w.Plik, StringComparison.OrdinalIgnoreCase)) return true;
        if (w.Folder == "" || w.Folder.Split('\\').Length < 3 || !WFolderze(p, w.Folder)) return false;
        return p.IndexOf(@"\steamapps\", StringComparison.OrdinalIgnoreCase) < 0;
    }

    static void Uruchomione(List<WpisStartu> l)
    {
        int ja = Process.GetCurrentProcess().Id;
        foreach (Process p in Process.GetProcesses())
            using (p)
            {
                if (p.Id < 8 || p.Id == ja) continue;
                string s = Sciezka(p.Id); if (s == "") continue;
                foreach (WpisStartu w in l) if (Nalezy(w, s)) { w.Pidy.Add(p.Id); try { w.Pamiec += p.PrivateMemorySize64; } catch { } }
            }
    }

    // Zwraca false, gdy potrzebne są uprawnienia administratora.
    public static bool Ustaw(string rodzaj, string klucz, bool wl)
    {
        try
        {
            if (rodzaj == "ZADANIE") { Harmonogram().GetFolder("\\").GetTask(klucz).Enabled = wl; return true; }
            if (rodzaj == "SKLEP")
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Sklep + @"SystemAppData\" + klucz, true))
                {
                    if (k == null || !(k.GetValue("State") is int)) throw new InvalidOperationException("Nie ma takiego wpisu.");
                    k.SetValue("State", wl ? 2 : 1, RegistryValueKind.DWord); if (wl) k.SetValue("UserEnabledStartupOnce", 1, RegistryValueKind.DWord);
                }
                return true;
            }
            RegistryKey g; string run, zg; if (!Miejsce(rodzaj, out g, out run, out zg)) throw new InvalidOperationException("Nieznany rodzaj wpisu.");
            bool jest; // zmieniam tylko wpisy, które naprawdę istnieją
            if (run != null) using (RegistryKey k = g.OpenSubKey(run)) jest = k != null && k.GetValue(klucz) != null;
            else jest = klucz == Path.GetFileName(klucz) && File.Exists(Path.Combine(FolderStartu(rodzaj), klucz));
            if (!jest) throw new InvalidOperationException("Nie ma takiego wpisu.");
            byte[] b = new byte[12]; b[0] = (byte)(wl ? 2 : 3); if (!wl) BitConverter.GetBytes(DateTime.UtcNow.ToFileTimeUtc()).CopyTo(b, 4);
            using (RegistryKey k = g.CreateSubKey(zg)) k.SetValue(klucz, b, RegistryValueKind.Binary);
            return true;
        }
        catch (UnauthorizedAccessException) { return false; }
        catch (System.Security.SecurityException) { return false; }
    }

    public static void UstawZeZgoda(WpisStartu w, bool wl)
    {
        if (Ustaw(w.Rodzaj, w.Klucz, wl)) return;
        string a = Convert.ToBase64String(Encoding.UTF8.GetBytes(w.Rodzaj + "|" + (wl ? "1" : "0") + "|" + w.Klucz));
        ProcessStartInfo s = new ProcessStartInfo(Application.ExecutablePath, "--zmien-start " + a); s.Verb = "runas"; s.UseShellExecute = true;
        using (Process p = Process.Start(s)) { p.WaitForExit(); if (p.ExitCode != 0) throw new InvalidOperationException("Windows nie pozwolił na zmianę."); }
    }

    public static int ZmienJakoAdministrator(string a)
    {
        try { string[] c = Encoding.UTF8.GetString(Convert.FromBase64String(a)).Split(new char[] { '|' }, 3); return Ustaw(c[0], c[2], c[1] == "1") ? 0 : 5; }
        catch { return 1; }
    }

    // Najpierw grzeczna prośba o zamknięcie. Siłą kończone są tylko procesy bez okna,
    // żeby nie przepadła niezapisana praca, gdy program o coś pyta.
    public static string Zamknij(WpisStartu w)
    {
        List<Process> l = new List<Process>(); int okna = 0, odmowa = 0, ile = 0;
        foreach (int pid in w.Pidy)
            try { if (!Nalezy(w, Sciezka(pid))) continue; l.Add(Process.GetProcessById(pid)); } catch { }
        foreach (Process p in l) try { if (p.MainWindowHandle != IntPtr.Zero) p.CloseMainWindow(); } catch { }
        DateTime do_ = DateTime.Now.AddSeconds(5);
        while (DateTime.Now < do_ && l.Exists(delegate(Process p) { try { return !p.HasExited && p.MainWindowHandle != IntPtr.Zero; } catch { return false; } }))
        { Thread.Sleep(250); foreach (Process p in l) p.Refresh(); }
        bool pyta = l.Exists(delegate(Process p) { try { p.Refresh(); return !p.HasExited && p.MainWindowHandle != IntPtr.Zero; } catch { return false; } });
        foreach (Process p in l)
            using (p)
                try
                {
                    if (p.HasExited) { ile++; continue; }
                    if (pyta) { okna++; continue; }
                    p.Kill(); p.WaitForExit(3000); ile++;
                }
                catch { try { if (p.HasExited) ile++; else odmowa++; } catch { odmowa++; } }
        if (okna > 0) return w.Nazwa + ": ma otwarte okno i nie chce się zamknąć. Zamknij go ręcznie.";
        if (odmowa > 0) return w.Nazwa + ": Windows nie pozwolił zamknąć wszystkiego. Pomoże ponowne uruchomienie komputera.";
        return w.Nazwa + (ile > 0 ? ": zamknięty." : ": już nie działał.");
    }
}

class PanelAutostart : Zakladka
{
    readonly ListView lista = new ListView(); readonly Label stan = new Label(), opis = new Label();
    readonly Button zamknij, oba; bool laduje, zajete; readonly CheckBox ryzykowne = new CheckBox(); List<WpisStartu> wpisy = new List<WpisStartu>();

    public PanelAutostart()
    {
        FlowLayoutPanel p = new FlowLayoutPanel(); p.FlowDirection = FlowDirection.TopDown; p.WrapContents = false;
        p.AutoSize = true; p.AutoSizeMode = AutoSizeMode.GrowAndShrink; p.Location = new Point(14, 14);
        
        opis.AutoSize = true; opis.Margin = new Padding(3, 0, 3, 6);
        opis.Text = "Ptaszek = włącza się przy starcie. Odznacz, żeby wyłączyć. Niczego nie kasuję, więc zawsze można włączyć z powrotem."; p.Controls.Add(opis);
        lista.View = View.Details; lista.CheckBoxes = true; lista.FullRowSelect = true; lista.HideSelection = false; lista.MultiSelect = false; lista.ShowItemToolTips = true;
        lista.HeaderStyle = ColumnHeaderStyle.Nonclickable; lista.Size = new Size((int)(780 * sk), (int)(380 * sk));
        string[] kol = { "Program", "Działa teraz", "Uwagi" }; int[] sz = { 330, 130, 295 };
        for (int i = 0; i < 3; i++) lista.Columns.Add(kol[i], (int)(sz[i] * sk));
        lista.ItemCheck += Ptaszek; lista.SelectedIndexChanged += delegate { Przyciski(); }; p.Controls.Add(lista);
        FlowLayoutPanel g2 = new FlowLayoutPanel(); g2.AutoSize = true; g2.AutoSizeMode = AutoSizeMode.GrowAndShrink; g2.WrapContents = false; g2.Margin = new Padding(0, 4, 0, 0);
        zamknij = Guzik("Zamknij teraz"); zamknij.Click += delegate { Zrob(false); };
        oba = Guzik("Wyłącz z autostartu i zamknij"); oba.Click += delegate { Zrob(true); };
        Button od = Guzik("Odśwież"); od.Click += delegate { Wczytaj(null); };
        g2.Controls.Add(oba); g2.Controls.Add(zamknij); g2.Controls.Add(od); ryzykowne.AutoSize = true; ryzykowne.Anchor = AnchorStyles.Left; ryzykowne.Margin = new Padding(14, 3, 3, 3); ryzykowne.Text = "Pokaż też ryzykowne"; ryzykowne.CheckedChanged += delegate { Wypelnij(); }; g2.Controls.Add(ryzykowne); p.Controls.Add(g2);
        stan.AutoSize = true; stan.MaximumSize = new Size((int)(780 * sk), 0); stan.Margin = new Padding(3, 4, 3, 3); stan.Text = "Wczytuję…"; p.Controls.Add(stan);
        Controls.Add(p); Przyciski();
    }

    static Button Guzik(string s) { Button b = new Button(); b.Text = s; b.AutoSize = true; b.Padding = new Padding(8, 2, 8, 2); return b; }
    public override void Otwarto() { Wczytaj(null); }
    void Ui(MethodInvoker f) { try { if (!IsDisposed) BeginInvoke(f); } catch { } }
    void Watek(ThreadStart f) { Thread t = new Thread(f); t.IsBackground = true; t.SetApartmentState(ApartmentState.STA); t.Start(); }
    static bool WSystemie(string p) { return p.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows) + "\\", StringComparison.OrdinalIgnoreCase); }
    WpisStartu Wybrany { get { return lista.SelectedItems.Count == 0 ? null : (WpisStartu)lista.SelectedItems[0].Tag; } }

    void Przyciski()
    {
        WpisStartu w = Wybrany; bool d = w != null && w.Pidy.Count > 0 && !zajete;
        zamknij.Enabled = d; oba.Enabled = w != null && !zajete && w.Wlaczony;
        lista.Enabled = !zajete;
    }

    void Wczytaj(string komunikat)
    {
        zajete = true; Przyciski(); if (komunikat == null) stan.Text = "Wczytuję…"; Zglos(Praca.Trwa, "Wczytuję listę…");
        Watek(delegate
        {
            List<WpisStartu> l = null; string blad = null; try { l = Start.Lista(); } catch (Exception e) { blad = e.Message; }
            Ui(delegate
            {
                if (l != null) wpisy = l; zajete = false; Wypelnij(); int wl = wpisy.FindAll(delegate(WpisStartu w) { return w.Wlaczony; }).Count;
                stan.Text = blad != null ? "Nie udało się wczytać listy: " + blad : (komunikat != null ? komunikat + "\n" : "") + "Włączone przy starcie: " + wl + " z " + wpisy.Count + "."; Zglos(blad != null ? Praca.Blad : Praca.Gotowe, blad != null ? "Nie udało się, powód jest na dole" : "Gotowe");
            });
        });
    }

    static bool Systemowy(WpisStartu w) { return w.Klucz != "WidgetStanu" && WSystemie(w.Plik) && File.Exists(w.Plik); }
    // Groźne jest wyłączenie, więc wyłączone wpisy widać zawsze, żeby dało się je włączyć z powrotem.
    static bool Ryzykowny(WpisStartu w) { return w.Wlaczony && (w.Zostaw || Systemowy(w)); }

    void Wypelnij()
    {
        laduje = true; lista.BeginUpdate(); lista.Items.Clear(); int ukryte = 0;
        foreach (WpisStartu w in wpisy)
        {
            bool r = Ryzykowny(w); if (r) { ukryte++; if (!ryzykowne.Checked) continue; }
            ListViewItem i = new ListViewItem(new string[] { w.Nazwa, w.Klucz == "WidgetStanu" ? "tak" : WSystemie(w.Plik) ? "część Windows" : w.Pidy.Count == 0 ? "nie" : "tak, " + w.Pamiec / 1048576 + " MB", r ? "Ryzykowne: " + (w.Uwagi.StartsWith("Zostaw: ") ? w.Uwagi.Substring(8) : "część Windows") : w.Uwagi });
            i.Checked = w.Wlaczony; i.Tag = w; i.ToolTipText = w.Nazwa + "\n" + w.Klucz + (w.Plik != "" ? "\n" + w.Plik : ""); if (r) i.ForeColor = Color.Firebrick; lista.Items.Add(i);
        }
        lista.EndUpdate(); laduje = false; ryzykowne.Text = "Pokaż też ryzykowne (" + ukryte + ")"; Przyciski();
    }

    bool Pewny(WpisStartu w)
    {
        if (!w.Zostaw && !Systemowy(w)) return true;
        string co = w.Uwagi.Contains("antywirus") ? "To antywirus. Bez niego komputer może zostać bez ochrony." : w.Uwagi.Contains("zabezpieczenia") ? "Pokazuje ostrzeżenia o wirusach i stanie ochrony. Po wyłączeniu możesz ich nie zobaczyć." : w.Uwagi.StartsWith("Zostaw: ") ? "Odpowiada za: " + w.Uwagi.Substring(8) + ". Po wyłączeniu może to przestać działać." : "To część Windows. Po wyłączeniu coś może przestać działać.";
        return Pytanie.Zadaj(this, "Autostart", "Uwaga, lepiej tego nie ruszać: " + w.Nazwa, co + "\n\nGdyby coś przestało działać, zaznacz ten wpis z powrotem i uruchom komputer ponownie.", "Wyłącz mimo to", "Rozumiem, że coś może przestać działać");
    }

    void Ptaszek(object s, ItemCheckEventArgs e)
    {
        if (laduje) return;
        WpisStartu w = (WpisStartu)lista.Items[e.Index].Tag; bool wl = e.NewValue == CheckState.Checked;
        e.NewValue = e.CurrentValue; // ptaszek zmieni się dopiero po odświeżeniu, gdy zmiana naprawdę się uda
        if (zajete || wl == w.Wlaczony) return;
        BeginInvoke((MethodInvoker)delegate { if (wl || Pewny(w)) Wykonaj(w, true, wl, false); });
    }

    void Zrob(bool wylacz)
    {
        WpisStartu w = Wybrany; if (w == null || !Pewny(w)) return;
        if (w.Pidy.Count > 0 && !Pytanie.Zadaj(this, "Autostart", "Zamknąć teraz: " + w.Nazwa + "?", "Zapisz najpierw to, co masz w nim otwarte. Niezapisane rzeczy mogą przepaść.", "Zamknij program", null)) return;
        Wykonaj(w, wylacz, false, true);
    }

    void Wykonaj(WpisStartu w, bool zmien, bool wl, bool zamykaj)
    {
        zajete = true; Przyciski(); stan.Text = "Chwila…"; Zglos(Praca.Trwa, "Zmieniam, chwila…");
        Watek(delegate
        {
            string k = "";
            try
            {
                if (zmien) { Start.UstawZeZgoda(w, wl); k = w.Nazwa + (wl ? ": włączony w autostarcie. " : ": wyłączony z autostartu. "); }
                if (zamykaj && w.Pidy.Count > 0) k += Start.Zamknij(w);
            }
            catch (Exception e) { k = w.Nazwa + ": nie udało się. " + e.Message; }
            Ui(delegate { Wczytaj(k); });
        });
    }
}
