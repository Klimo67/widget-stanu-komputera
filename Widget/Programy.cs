// Zakładka „Programy”: uruchamia własny deinstalator programu, a potem pokazuje, jakie foldery po nim zostały.
// Resztki nigdy nie są zaznaczone z góry i trafiają do Kosza dopiero po potwierdzeniu.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

class ProgramWpis
{
    public string Nazwa, Wydawca = "", Polecenie = "", Folder = "", Data = "", Klucz, Ryzyko, Dopisek; public bool Maszyna, Potrzebny; public long Bajty;
}

class Resztka { public string Sciezka; public long Bajty; public DateTime Zmiana; }

static class Programy
{
    public static string Galaz = @"Software\Microsoft\Windows\CurrentVersion\Uninstall"; // w testach podmieniana
    public static bool TylkoTest = false;

    static string S(RegistryKey k, string n) { return (Convert.ToString(k.GetValue(n)) ?? "").Trim(); }

    public static List<ProgramWpis> Lista()
    {
        List<ProgramWpis> l = new List<ProgramWpis>();
        Czytaj(l, Registry.CurrentUser, Galaz, false);
        if (!TylkoTest) { Czytaj(l, Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", true); Czytaj(l, Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall", true); }
        l.Sort(delegate(ProgramWpis a, ProgramWpis b) { return string.Compare(a.Nazwa, b.Nazwa, StringComparison.CurrentCultureIgnoreCase); });
        return l;
    }

    static void Czytaj(List<ProgramWpis> l, RegistryKey g, string sciezka, bool maszyna)
    {
        using (RegistryKey r = g.OpenSubKey(sciezka))
            if (r != null) foreach (string n in r.GetSubKeyNames())
                try
                {
                    using (RegistryKey k = r.OpenSubKey(n))
                    {
                        if (S(k, "DisplayName") == "" || S(k, "SystemComponent") == "1" || S(k, "ParentKeyName") != "") continue;
                        ProgramWpis p = new ProgramWpis(); p.Nazwa = S(k, "DisplayName"); p.Wydawca = S(k, "Publisher"); p.Polecenie = S(k, "UninstallString");
                        p.Folder = S(k, "InstallLocation").Trim('"'); p.Maszyna = maszyna; p.Klucz = sciezka + "\\" + n;
                        long kb; if (long.TryParse(S(k, "EstimatedSize"), out kb)) p.Bajty = kb * 1024;
                        string d = S(k, "InstallDate"); if (Regex.IsMatch(d, @"^20\d{6}$")) p.Data = d.Substring(0, 4) + "-" + d.Substring(4, 2) + "-" + d.Substring(6);
                        p.Potrzebny = CzyPotrzebny(p); l.Add(p);
                    }
                }
                catch { }
    }

    // Rzeczy, bez których gry, programy albo sprzęt przestają działać.
    public static bool CzyPotrzebny(ProgramWpis p)
    {
        string n = p.Nazwa, w = p.Wydawca;
        if (w.StartsWith("Microsoft") && Regex.IsMatch(n, @"Visual C\+\+|\.NET|Desktop Runtime|WebView2|^Microsoft Edge|Update Health|^Update for|Windows App", RegexOptions.IgnoreCase)) return true;
        if (Regex.IsMatch(n, @"Compatibility Fix Database|PhysX|Chipset|Bluetooth|WebView2", RegexOptions.IgnoreCase)) return true;
        return Regex.IsMatch(n, @"\bdrivers?\b|sterownik", RegexOptions.IgnoreCase) && Regex.IsMatch(w, "NVIDIA|Intel|AMD|Advanced Micro|Realtek|Synaptics|Qualcomm|MediaTek", RegexOptions.IgnoreCase);
    }

    public static bool Jest(ProgramWpis p) { using (RegistryKey k = (p.Maszyna ? Registry.LocalMachine : Registry.CurrentUser).OpenSubKey(p.Klucz)) return k != null; }

    // Rozkłada zapisane polecenie na program i jego opcje. Zwraca opis błędu albo null.
    public static string Rozloz(string u, out string exe, out string opcje)
    {
        exe = opcje = ""; u = Environment.ExpandEnvironmentVariables(u ?? "").Trim(); string sys = Environment.SystemDirectory;
        if (u == "") return "Ten program nie podał, jak go odinstalować.";
        Match m = Regex.Match(u, @"^""?([^""]*\\)?msiexec(\.exe)?""?\s.*(\{[0-9A-Fa-f\-]{36}\})", RegexOptions.IgnoreCase);
        if (m.Success) { exe = Path.Combine(sys, "msiexec.exe"); opcje = "/X" + m.Groups[3].Value; return null; } // /I tylko naprawia, /X usuwa
        if (Regex.IsMatch(u, @"^winget\s+uninstall\s+[\w\s.\-{}+]+$", RegexOptions.IgnoreCase)) { exe = Path.Combine(sys, "cmd.exe"); opcje = "/c " + u + " & echo. & pause"; return null; }
        if (u[0] == '"') { int k = u.IndexOf('"', 1); if (k < 0) return "Zapisane polecenie jest uszkodzone."; exe = u.Substring(1, k - 1); opcje = u.Substring(k + 1).Trim(); }
        else
        {
            // Ścieżka bez cudzysłowu może mieć spacje: biorę pierwszy fragment, który naprawdę jest plikiem.
            foreach (Match e in Regex.Matches(u, @"\.exe(?=\s|$)", RegexOptions.IgnoreCase))
            { string s = u.Substring(0, e.Index + 4); if (exe == "") { exe = s; opcje = u.Substring(s.Length).Trim(); } if (File.Exists(s)) { exe = s; opcje = u.Substring(s.Length).Trim(); break; } }
            if (exe == "") return "Nie rozumiem zapisanego polecenia. Odinstaluj ten program w Ustawieniach Windows.";
        }
        if (!Path.IsPathRooted(exe)) exe = Path.Combine(sys, exe);
        return File.Exists(exe) ? null : "Brakuje pliku, który odinstalowuje ten program:\n" + exe + "\n\nZwykle pomaga zainstalowanie programu od nowa i dopiero potem odinstalowanie.";
    }

    // ---------- resztki ----------
    static string Norm(string s) { return Regex.Replace(s.ToLowerInvariant(), @"[^\p{L}\p{Nd}]", ""); }

    static string BezWersji(string n)
    {
        n = Regex.Replace(n, @"\([^)]*\)", " "); n = Regex.Replace(n, @"\bversion\b|\bwersja\b", " ", RegexOptions.IgnoreCase);
        return Regex.Replace(n, @"\bv?\d+(\.\d+)+\b|\b(x64|x86|64-bit|32-bit)\b", " ", RegexOptions.IgnoreCase).Trim();
    }

    static readonly HashSet<string> Ogolne = new HashSet<string>(new string[] { "app", "bin", "application", "client", "launcher", "desktop", "program", "programs", "game", "games", "tools", "update",
        "microsoft", "windows", "nvidia", "nvidiacorporation", "intel", "amd", "commonfiles", "packages", "temp", "claude", "claudedata", "packagecache", "common", "data", "cache", "setup", "installer", "install", "x64", "win64" });

    static HashSet<string> NazwyFolderow(ProgramWpis p, out string firma)
    {
        HashSet<string> l = new HashSet<string>(); string n = Norm(BezWersji(p.Nazwa));
        firma = Norm(Regex.Replace(p.Wydawca, @"\b(inc|llc|ltd|gmbh|corporation|corp|co|team|sp|z o\.?o|s\.a|fz-llc|limited|software)\b\.?", " ", RegexOptions.IgnoreCase));
        string krotka = Regex.Replace(n, "(client|launcher|desktop|app)$", ""); l.Add(n);
        if (krotka != firma) l.Add(krotka); // sam folder firmy może należeć też do innych jej programów
        if (p.Folder != "") l.Add(Norm(Path.GetFileName(p.Folder.TrimEnd('\\'))));
        l.RemoveWhere(delegate(string x) { return x.Length < 4 || Ogolne.Contains(x); });
        return l;
    }

    static string Pelna(string s) { try { return Path.GetFullPath(s).TrimEnd('\\'); } catch { return ""; } }
    static bool W(string a, string b) { return a.Length > 0 && b.Length > 0 && (a + "\\").StartsWith(b + "\\", StringComparison.OrdinalIgnoreCase); } // a leży w b albo jest tym samym

    static List<string> Korzenie()
    {
        string lok = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData); List<string> k = new List<string>();
        k.Add(lok); k.Add(Path.Combine(lok, "Programs")); k.Add(Path.Combine(Path.GetDirectoryName(lok), "LocalLow")); k.Add(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData));
        k.Add(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData)); k.Add(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)); k.Add(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86));
        return k;
    }

    // Czy folder wolno w ogóle zaproponować: nie ważny folder Windows, nie folder innego programu, nie ten widget.
    public static bool Bezpieczny(string s, List<ProgramWpis> inne)
    {
        s = Pelna(s); if (s.Split('\\').Length < 3 || !Directory.Exists(s)) return false;
        try { if ((new DirectoryInfo(s).Attributes & FileAttributes.ReparsePoint) != 0) return false; } catch { return false; }
        if (W(s, Pelna(Environment.GetFolderPath(Environment.SpecialFolder.Windows)))) return false;
        List<string> wazne = Korzenie(); wazne.Add(Application.StartupPath);
        foreach (Environment.SpecialFolder f in new Environment.SpecialFolder[] { Environment.SpecialFolder.UserProfile, Environment.SpecialFolder.MyDocuments, Environment.SpecialFolder.DesktopDirectory,
            Environment.SpecialFolder.MyPictures, Environment.SpecialFolder.MyVideos, Environment.SpecialFolder.MyMusic, Environment.SpecialFolder.CommonProgramFiles, Environment.SpecialFolder.CommonProgramFilesX86 })
            wazne.Add(Environment.GetFolderPath(f));
        foreach (string w in wazne) if (W(Pelna(w), s)) return false; // zawierałby ważny folder
        foreach (ProgramWpis p in inne)
        {
            string exe, o; Rozloz(p.Polecenie, out exe, out o); string x = p.Folder == "" ? "" : Pelna(p.Folder);
            if (x != "" && (W(x, s) || W(s, x))) return false;
            // Gry odinstalowuje Steam, więc folder deinstalatora sprawdzam tylko w jedną stronę.
            if (exe != "" && W(Pelna(exe), s)) return false;
        }
        return true;
    }

    public static List<Resztka> Resztki(ProgramWpis p, List<ProgramWpis> inne)
    {
        string firma; HashSet<string> nazwy = NazwyFolderow(p, out firma); List<string> l = new List<string>();
        // Nazwa wspólna z programem, który zostaje (np. inna wersja), nie może wskazywać resztek.
        foreach (ProgramWpis i in inne) { string f; foreach (string n in NazwyFolderow(i, out f)) nazwy.Remove(n); }
        if (p.Folder != "" && !p.Folder.EndsWith(":\\")) l.Add(Pelna(p.Folder));
        foreach (string k in Korzenie())
        {
            string[] dzieci; try { dzieci = Directory.GetDirectories(k); } catch { continue; }
            foreach (string d in dzieci)
            {
                string n = Norm(Path.GetFileName(d));
                if (nazwy.Contains(n)) { l.Add(d); continue; }
                if (firma.Length < 3 || n != firma) continue;
                string[] pod; try { pod = Directory.GetDirectories(d); } catch { continue; }
                foreach (string x in pod)
                {
                    string m = Norm(Path.GetFileName(x)); if (m.Length < 4) continue;
                    bool pasuje = nazwy.Contains(m); foreach (string z in nazwy) if (z == firma + m) pasuje = true; // np. Google\Chrome
                    if (pasuje) l.Add(x);
                }
            }
        }
        List<Resztka> w = new List<Resztka>(); HashSet<string> juz = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string s in l)
        {
            if (!juz.Add(s) || !Bezpieczny(s, inne)) continue;
            if (l.Exists(delegate(string x) { return !string.Equals(x, s, StringComparison.OrdinalIgnoreCase) && W(s, x) && Bezpieczny(x, inne); })) continue; // jest już cały folder nadrzędny
            Resztka r = new Resztka(); r.Sciezka = s; try { r.Bajty = new Skaner().Policz(s).Bajty; r.Zmiana = Directory.GetLastWriteTime(s); } catch { } w.Add(r);
        }
        w.Sort(delegate(Resztka a, Resztka b) { return b.Bajty.CompareTo(a.Bajty); });
        return w;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct SHFILEOPSTRUCT { public IntPtr hwnd; public uint wFunc; public string pFrom, pTo; public ushort fFlags; public bool przerwane; public IntPtr h; public string tytul; }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHFileOperationW(ref SHFILEOPSTRUCT o);

    // Do Kosza. Gdy coś się w Koszu nie mieści, Windows pyta, zamiast usuwać na stałe po cichu.
    public static bool DoKosza(IntPtr okno, string s)
    {
        SHFILEOPSTRUCT o = new SHFILEOPSTRUCT(); o.hwnd = okno; o.wFunc = 3; o.pFrom = s + "\0\0"; o.fFlags = 0x40 | 0x10 | 0x4000;
        return SHFileOperationW(ref o) == 0 && !o.przerwane && !Directory.Exists(s) && !File.Exists(s);
    }
}

class PanelProgramy : Zakladka
{
    readonly ListView lista = new ListView(), resztki = new ListView(); readonly Label stan = new Label(), opisR = new Label();
    readonly CheckBox potrzebne = new CheckBox(); readonly TextBox szukaj = new TextBox(); readonly Button usun, kosz, pokaz, odswiez;
    readonly FlowLayoutPanel panelR = new FlowLayoutPanel(); readonly System.Windows.Forms.Timer zegar = new System.Windows.Forms.Timer();
    List<ProgramWpis> programy = new List<ProgramWpis>(); readonly List<ProgramWpis> czekam = new List<ProgramWpis>(); List<ProgramWpis> inne;
    volatile bool koniec; bool tworze; int wczytania; int wgRozmiaru;

    public PanelProgramy()
    {
        FlowLayoutPanel p = new FlowLayoutPanel(); p.FlowDirection = FlowDirection.TopDown; p.WrapContents = false; p.AutoSize = true; p.AutoSizeMode = AutoSizeMode.GrowAndShrink; p.Location = new Point(14, 14);

        FlowLayoutPanel g1 = Rzad(); Label s = new Label(); s.Text = "Szukaj:"; s.AutoSize = true; s.Anchor = AnchorStyles.Left; szukaj.Width = (int)(200 * sk); szukaj.Anchor = AnchorStyles.Left;
        szukaj.TextChanged += delegate { Wypelnij(); }; potrzebne.AutoSize = true; potrzebne.Anchor = AnchorStyles.Left; potrzebne.Margin = new Padding(16, 3, 3, 3); potrzebne.CheckedChanged += delegate { Wypelnij(); };
        g1.Controls.Add(s); g1.Controls.Add(szukaj); g1.Controls.Add(potrzebne); p.Controls.Add(g1);

        Kolumny(lista, new string[] { "Program", "Rozmiar", "Zainstalowany", "Uwagi" }, new int[] { 380, 90, 105, 180 }, 330); lista.HeaderStyle = ColumnHeaderStyle.Clickable;
        lista.ColumnClick += delegate(object o, ColumnClickEventArgs e) { if (e.Column < 2) { wgRozmiaru = e.Column; Wypelnij(); } };
        lista.SelectedIndexChanged += delegate { Przyciski(); }; p.Controls.Add(lista);

        FlowLayoutPanel g2 = Rzad(); usun = Guzik("Odinstaluj"); usun.Click += delegate { Odinstaluj(); }; odswiez = Guzik("Odśwież"); odswiez.Click += delegate { SprzatnijListe(); Wczytaj("Lista odświeżona."); };
        Button sklep = Guzik("Aplikacje ze sklepu (Ustawienia)"); sklep.Click += delegate { try { Process.Start("ms-settings:appsfeatures"); } catch { } };
        g2.Controls.Add(usun); g2.Controls.Add(odswiez); g2.Controls.Add(sklep); p.Controls.Add(g2);
        stan.AutoSize = true; stan.MaximumSize = new Size((int)(775 * sk), 0); stan.Margin = new Padding(3, 4, 3, 3); stan.Text = "Wczytuję…"; stan.UseMnemonic = false; p.Controls.Add(stan);

        panelR.FlowDirection = FlowDirection.TopDown; panelR.WrapContents = false; panelR.AutoSize = true; panelR.AutoSizeMode = AutoSizeMode.GrowAndShrink; panelR.Margin = new Padding(0, 6, 0, 0); panelR.Visible = false;
        opisR.AutoSize = true; opisR.MaximumSize = new Size((int)(775 * sk), 0); opisR.UseMnemonic = false; panelR.Controls.Add(opisR);
        Kolumny(resztki, new string[] { "Folder", "Rozmiar", "Zmieniony" }, new int[] { 560, 90, 105 }, 120); resztki.CheckBoxes = true; resztki.HeaderStyle = ColumnHeaderStyle.Nonclickable;
        resztki.ItemChecked += delegate { Przyciski(); }; resztki.SelectedIndexChanged += delegate { Przyciski(); }; panelR.Controls.Add(resztki);
        FlowLayoutPanel g3 = Rzad(); kosz = Guzik("Przenieś zaznaczone do Kosza"); kosz.Click += delegate { Wyrzuc(); };
        pokaz = Guzik("Pokaż w Eksploratorze"); pokaz.Click += delegate { if (resztki.SelectedItems.Count > 0) try { Process.Start("explorer.exe", "/select,\"" + ((Resztka)resztki.SelectedItems[0].Tag).Sciezka + "\""); } catch { } };
        Button zostaw = Guzik("Zostaw"); zostaw.Click += delegate { PokazPanelR(false); };
        g3.Controls.Add(kosz); g3.Controls.Add(pokaz); g3.Controls.Add(zostaw); panelR.Controls.Add(g3); p.Controls.Add(panelR);
        Controls.Add(p); Przyciski();
        zegar.Interval = 1500; zegar.Tick += delegate { Pilnuj(); };
    }

    static Button Guzik(string s) { Button b = new Button(); b.Text = s; b.AutoSize = true; b.Padding = new Padding(8, 2, 8, 2); return b; }
    static FlowLayoutPanel Rzad() { FlowLayoutPanel g = new FlowLayoutPanel(); g.AutoSize = true; g.AutoSizeMode = AutoSizeMode.GrowAndShrink; g.WrapContents = false; g.Margin = new Padding(0, 3, 0, 0); return g; }
    void Kolumny(ListView l, string[] n, int[] sz, int wys)
    {
        l.View = View.Details; l.FullRowSelect = true; l.HideSelection = false; l.MultiSelect = false; l.ShowItemToolTips = true; l.Size = new Size((int)(780 * sk), (int)(wys * sk));
        for (int i = 0; i < n.Length; i++) l.Columns.Add(n[i], (int)(sz[i] * sk), n[i] == "Rozmiar" ? HorizontalAlignment.Right : HorizontalAlignment.Left);
    }

    public override void Otwarto() { Wczytaj(null); }
    public override void Powrot() { SprzatnijListe(); } // folder mógł zniknąć, gdy okno było w tle
    protected override void Dispose(bool d) { if (d) { koniec = true; zegar.Dispose(); } base.Dispose(d); }
    void PokazPanelR(bool tak) { panelR.Visible = tak; lista.Height = (int)((tak ? 170 : 330) * sk); } // lista ustępuje miejsca resztkom
    void Ui(MethodInvoker f) { try { if (!koniec) BeginInvoke(f); } catch { } }
    static void Watek(ThreadStart f) { Thread t = new Thread(f); t.IsBackground = true; t.Priority = ThreadPriority.BelowNormal; t.Start(); }

    void Wczytaj(string komunikat)
    {
        int nr = ++wczytania; Zglos(Praca.Trwa, "Wczytuję listę programów…");
        Watek(delegate
        {
            List<ProgramWpis> l = Programy.Lista(); try { Powiazania.Ocen(l); } catch { }
            Ui(delegate { if (nr != wczytania) return; programy = l; Wypelnij(); stan.Text = komunikat ?? "Wybierz program i kliknij „Odinstaluj”. Klikając nagłówek „Rozmiar”, ustawisz największe na górze."; Zglos(Praca.Trwa, "Lista gotowa, liczę wielkość gier…"); });
            // Gry ze Steama nie podają rozmiaru, więc liczę ich folder.
            foreach (ProgramWpis p in l)
            {
                if (koniec || nr != wczytania) return;
                if (p.Bajty > 0 || p.Potrzebny || p.Folder.Split('\\').Length < 3 || !Directory.Exists(p.Folder)) continue;
                try { p.Bajty = new Skaner().Policz(p.Folder).Bajty; } catch { continue; }
                ProgramWpis x = p; Ui(delegate { foreach (ListViewItem w in lista.Items) if (w.Tag == x) w.SubItems[1].Text = Rozmiar(x.Bajty); });
            }
            Ui(delegate { if (nr != wczytania) return; if (wgRozmiaru == 1) Wypelnij(); if (!tworze) Zglos(Praca.Gotowe, "Gotowe"); });
        });
    }

    static string Rozmiar(long b) { return b > 0 ? Smieci.Rozmiar(b) : ""; }

    void Wypelnij()
    {
        List<ProgramWpis> l = new List<ProgramWpis>(programy); string f = szukaj.Text.Trim(); int ukryte = 0, trafione = 0; object wybrany = lista.SelectedItems.Count > 0 ? lista.SelectedItems[0].Tag : null;
        if (wgRozmiaru == 1) l.Sort(delegate(ProgramWpis a, ProgramWpis b) { return b.Bajty != a.Bajty ? b.Bajty.CompareTo(a.Bajty) : string.Compare(a.Nazwa, b.Nazwa, StringComparison.CurrentCultureIgnoreCase); });
        lista.BeginUpdate(); lista.Items.Clear();
        foreach (ProgramWpis p in l)
        {
            bool pasuje = f == "" || (p.Nazwa + " " + p.Wydawca).IndexOf(f, StringComparison.CurrentCultureIgnoreCase) >= 0, r = p.Potrzebny || p.Ryzyko != null;
            if (r) { ukryte++; if (!potrzebne.Checked) { if (pasuje) trafione++; continue; } }
            if (!pasuje) continue;
            ListViewItem w = new ListViewItem(new string[] { p.Nazwa, Rozmiar(p.Bajty), p.Data, p.Potrzebny ? "Zablokowane: potrzebne" : czekam.Contains(p) ? "Trwa odinstalowywanie" : r ? "Ryzykowne: " + p.Ryzyko.Replace("\n", " ") : p.Wydawca });
            w.Tag = p; w.ToolTipText = p.Nazwa + "\n" + p.Wydawca + (p.Ryzyko != null ? "\n\n" + p.Ryzyko : ""); if (p.Potrzebny) w.ForeColor = Color.Gray; else if (r) w.ForeColor = Color.Firebrick; lista.Items.Add(w); if (p == wybrany) w.Selected = true;
        }
        lista.EndUpdate(); potrzebne.Text = "Pokaż też ryzykowne (" + ukryte + ")"; Przyciski();
        const string schowane = "To, czego szukasz, jest wśród ryzykownych. Zaznacz „Pokaż też ryzykowne”.";
        if (f != "" && lista.Items.Count == 0 && trafione > 0) stan.Text = schowane; else if (stan.Text == schowane) stan.Text = "Wybierz program i kliknij „Odinstaluj”.";
    }

    ProgramWpis Wybrany() { return lista.SelectedItems.Count == 0 ? null : (ProgramWpis)lista.SelectedItems[0].Tag; }
    void Przyciski() { ProgramWpis p = Wybrany(); usun.Enabled = p != null && !p.Potrzebny && !tworze; kosz.Enabled = resztki.CheckedItems.Count > 0; pokaz.Enabled = resztki.SelectedItems.Count > 0; }

    void Odinstaluj()
    {
        ProgramWpis p = Wybrany(); if (p == null || p.Potrzebny) return;
        string exe, opcje, blad = Programy.Rozloz(p.Polecenie, out exe, out opcje);
        if (blad != null) { Pytanie.Powiedz(this, "Odinstaluj programy", p.Nazwa, blad); return; }
        string ryzyko = p.Ryzyko; bool punkt;
        if (!Pytanie.Zadaj(this, "Odinstaluj programy", (ryzyko == null ? "Odinstalować: " : "Uwaga, odinstalowujesz: ") + p.Nazwa + "?", (ryzyko == null ? "" : ryzyko + "\n\n") + (p.Dopisek == null ? "" : p.Dopisek + "\n\n") + "Najpierw zamknij ten program. Otworzy się jego własne okno odinstalowania, a Windows może zapytać o zgodę.",
            "Odinstaluj", ryzyko == null ? null : "Rozumiem i mimo to chcę go usunąć", out punkt)) return;
        if (!punkt) { Uruchom(p, exe, opcje); return; }
        stan.Text = "Tworzę punkt przywracania, to może potrwać minutę…"; tworze = true; Przyciski(); Zglos(Praca.Trwa, "Tworzę punkt przywracania…");
        Watek(delegate { string b = PunktPrzywracania.Utworz(); Ui(delegate { tworze = false; Przyciski(); Zglos(b == null ? Praca.Brak : Praca.Blad, "Nie udało się, powód jest na dole"); if (b == null) Uruchom(p, exe, opcje); else stan.Text = b + " Dlatego niczego nie odinstalowałem. Spróbuj ponownie albo odznacz punkt przywracania."; }); });
    }

    void Uruchom(ProgramWpis p, string exe, string opcje)
    {
        try
        {
            ProcessStartInfo s = new ProcessStartInfo(exe, opcje); s.UseShellExecute = true; try { s.WorkingDirectory = Path.GetDirectoryName(exe); } catch { }
            using (Process x = Process.Start(s)) { }
            if (!czekam.Contains(p)) czekam.Add(p); PokazPanelR(false); zegar.Start(); Wypelnij();
            stan.Text = "Dokończ w oknie programu „" + p.Nazwa + "”. Gdy zniknie z listy, sprawdzę, co po nim zostało.";
        }
        catch (Exception e) { stan.Text = "Nie udało się uruchomić odinstalowania: " + e.Message; }
    }

    // Deinstalatory często uruchamiają swoją kopię i kończą się od razu, dlatego pilnuję wpisu, a nie procesu.
    void Pilnuj()
    {
        ProgramWpis p = czekam.Find(delegate(ProgramWpis x) { return !Programy.Jest(x); });
        if (p == null) { if (czekam.Count == 0) zegar.Stop(); return; }
        czekam.Remove(p); stan.Text = "Odinstalowano: " + p.Nazwa + ". Szukam resztek…"; Zglos(Praca.Trwa, "Szukam resztek po programie…");
        Watek(delegate
        {
            Thread.Sleep(4000); // deinstalator może jeszcze kasować pliki
            List<ProgramWpis> l = Programy.Lista(); List<Resztka> r = new List<Resztka>(); try { r = Programy.Resztki(p, l); } catch { }
            Ui(delegate { inne = l; PokazResztki(p, r); });
        });
    }

    void PokazResztki(ProgramWpis p, List<Resztka> r)
    {
        Wczytaj("Odinstalowano: " + p.Nazwa + (r.Count == 0 ? ". Nie znalazłem po nim żadnych folderów." : ". Zostały po nim foldery, lista jest niżej."));
        resztki.Items.Clear(); PokazPanelR(r.Count > 0); if (r.Count == 0) return;
        opisR.Text = "Po programie „" + p.Nazwa + "” zostały te foldery. Mogą w nich być zapisy gier, ustawienia albo Twoje pliki, więc najpierw do nich zajrzyj.";
        foreach (Resztka x in r) { ListViewItem w = new ListViewItem(new string[] { x.Sciezka, x.Bajty > 0 ? Smieci.Rozmiar(x.Bajty) : "pusty", x.Zmiana.ToString("yyyy-MM-dd") }); w.Tag = x; w.ToolTipText = x.Sciezka; resztki.Items.Add(w); }
        Przyciski();
    }

    // Zdejmuje z listy resztek foldery, których już nie ma (np. deinstalator skończył je kasować później).
    void SprzatnijListe()
    {
        for (int i = resztki.Items.Count - 1; i >= 0; i--) if (!Directory.Exists(((Resztka)resztki.Items[i].Tag).Sciezka)) resztki.Items.RemoveAt(i);
        if (resztki.Items.Count == 0) PokazPanelR(false); Przyciski();
    }

    void Wyrzuc()
    {
        SprzatnijListe();
        List<ListViewItem> l = new List<ListViewItem>(); string s = ""; foreach (ListViewItem w in resztki.CheckedItems) { l.Add(w); s += "\n• " + ((Resztka)w.Tag).Sciezka; }
        if (l.Count == 0 || !Pytanie.Zadaj(this, "Odinstaluj programy", "Przenieść te foldery do Kosza?", s.Trim() + "\n\nMogą w nich być zapisy gier i ustawienia. Dopóki nie opróżnisz Kosza, możesz je przywrócić.", "Przenieś do Kosza", null)) return;
        int ok = 0, zle = 0;
        foreach (ListViewItem w in l)
        {
            string f = ((Resztka)w.Tag).Sciezka;
            if (!Directory.Exists(f)) { resztki.Items.Remove(w); continue; }
            if (Programy.Bezpieczny(f, inne) && Programy.DoKosza(TopLevelControl.Handle, f)) { ok++; resztki.Items.Remove(w); } else zle++;
        }
        stan.Text = "Przeniesione do Kosza: " + ok + "." + (zle > 0 ? " Nie udało się: " + zle + " (używane albo chronione)." : "");
        if (resztki.Items.Count == 0) PokazPanelR(false); Przyciski();
    }
}
