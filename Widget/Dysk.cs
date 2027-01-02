// Zakładka „Co zajmuje miejsce” i ostrzeganie o zdrowiu dysku.
// Ten plik tylko odczytuje: niczego nie usuwa ani nie zmienia na dysku (poza własnym plikiem stan-dysku.txt).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32.SafeHandles;

class Miejsce
{
    public string Nazwa; public long Bajty; public bool Folder; public Miejsce Rodzic;
    public List<Miejsce> Dzieci = new List<Miejsce>();
    public string Sciezka { get { return Rodzic == null ? Nazwa : Path.Combine(Rodzic.Sciezka, Nazwa); } }
}

// Liczy rozmiary folderów. Pamięta tylko rzeczy od 20 MB, żeby widget nie zajmował dużo RAM-u.
class Skaner
{
    public const long Prog = 20L << 20;
    public volatile bool Stop;
    public int Niedostepne; public long Razem;
    public readonly List<Miejsce> Pliki = new List<Miejsce>();

    // Pola czasu są w systemie parami liczb 32-bitowych, stąd wyrównanie do 4 bajtów.
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Pack = 4)]
    struct DANE
    {
        public uint Atrybuty; public long Utw, Odcz, Zap; public uint RozmiarH, RozmiarL, R0, R1;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Nazwa;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 14)] public string Krotka;
    }
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindFirstFileExW(string n, int poziom, out DANE d, int s, IntPtr f, int flagi);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool FindNextFileW(IntPtr h, out DANE d);
    [DllImport("kernel32.dll")] static extern bool FindClose(IntPtr h);

    public Miejsce Policz(string korzen)
    {
        Miejsce m = new Miejsce(); m.Nazwa = korzen; m.Folder = true;
        Licz(korzen.TrimEnd('\\') + "\\", m, 0);
        Pliki.Sort(delegate(Miejsce a, Miejsce b) { return b.Bajty.CompareTo(a.Bajty); });
        return m;
    }

    void Licz(string sciezka, Miejsce m, int glebokosc)
    {
        if (Stop) return;
        DANE d; IntPtr h = FindFirstFileExW(@"\\?\" + sciezka + "*", 1, out d, 0, IntPtr.Zero, 2);
        if (h == new IntPtr(-1)) { Interlocked.Increment(ref Niedostepne); return; }
        List<Miejsce> foldery = new List<Miejsce>(); long suma = 0;
        try
        {
            do
            {
                if (d.Nazwa == "." || d.Nazwa == "..") continue;
                bool folder = (d.Atrybuty & 0x10) != 0;
                if (folder && (d.Atrybuty & 0x400) != 0) continue; // dowiązanie do innego folderu: nie licz dwa razy
                Miejsce x = new Miejsce(); x.Nazwa = d.Nazwa; x.Folder = folder; x.Rodzic = m;
                if (folder) { foldery.Add(x); continue; }
                if ((d.Atrybuty & 0x401000) != 0) continue;        // plik tylko w chmurze nie zajmuje dysku
                x.Bajty = ((long)d.RozmiarH << 32) | d.RozmiarL; suma += x.Bajty;
                if (x.Bajty >= Prog) { m.Dzieci.Add(x); lock (Pliki) Pliki.Add(x); }
            }
            while (!Stop && FindNextFileW(h, out d));
        }
        finally { FindClose(h); }
        Interlocked.Add(ref Razem, suma);

        if (glebokosc < 2)
        {
            ParallelOptions o = new ParallelOptions(); o.MaxDegreeOfParallelism = 3;
            Parallel.ForEach(foldery, o, delegate(Miejsce f) { Licz(sciezka + f.Nazwa + "\\", f, glebokosc + 1); });
        }
        else foreach (Miejsce f in foldery) Licz(sciezka + f.Nazwa + "\\", f, glebokosc + 1);

        foreach (Miejsce f in foldery) { suma += f.Bajty; if (f.Bajty >= Prog) m.Dzieci.Add(f); }
        m.Bajty = suma;
        m.Dzieci.Sort(delegate(Miejsce a, Miejsce b) { return b.Bajty.CompareTo(a.Bajty); });
    }

    // Krótka podpowiedź, czego nie ruszać ręcznie.
    public static string Opis(string sciezka)
    {
        string s = sciezka.TrimEnd('\\').ToLowerInvariant() + "\\";
        if (s.Length < 4) return "";
        string b = s.Substring(3);
        if (b.StartsWith("pagefile.sys") || b.StartsWith("swapfile.sys") || b.StartsWith("hiberfil.sys") || b.StartsWith("dumpstack.log")) return "Plik Windows, nie ruszaj";
        if (b.StartsWith("windows\\") || b.StartsWith("system volume information\\") || b.StartsWith("recovery\\")) return "Windows, nie ruszaj";
        if (b.StartsWith("$recycle.bin\\")) return "Kosz";
        if (s.EndsWith(".ost\\") || s.EndsWith(".pst\\")) return "Poczta Outlook, nie ruszaj";
        if (s.Contains("\\steamapps\\")) return "Gry, usuwaj przez Steam";
        if (b.StartsWith("program files")) return "Programy, usuwaj w Ustawieniach";
        if (b.StartsWith("programdata\\") || s.Contains("\\appdata\\")) return "Dane programów, ostrożnie";
        return "";
    }
}

class StanDysku
{
    public string Litery = ""; public int Nr; public bool TylkoOcena, ZlaOcena; public int Krytyczne, Zapas, ProgZapasu, Zuzycie, Temp; public ulong Bledy;

    // Zwraca opis problemu albo null, gdy wszystko jest w porządku.
    public static string Ocen(StanDysku s, ulong znaneBledy)
    {
        if (s.TylkoOcena) return s.ZlaOcena ? "• Windows ocenia, że dysk nie jest w pełni sprawny." : null;
        string p = "";
        if ((s.Krytyczne & 8) != 0) p += "• Dysk przeszedł w tryb tylko do odczytu.\n";
        if ((s.Krytyczne & 4) != 0) p += "• Dysk zgłasza, że przestaje być niezawodny.\n";
        if ((s.Krytyczne & 1) != 0 || s.Zapas < s.ProgZapasu) p += "• Kończy się zapasowe miejsce na zepsute komórki (" + s.Zapas + "%).\n";
        if ((s.Krytyczne & ~15) != 0) p += "• Dysk zgłasza inną usterkę.\n";
        if (s.Zuzycie >= 90) p += "• Dysk jest zużyty w " + s.Zuzycie + "%.\n";
        if (s.Bledy > znaneBledy) p += "• Przybyło błędów odczytu lub zapisu (razem " + s.Bledy + ").\n";
        if ((s.Krytyczne & 2) != 0) p += "• Dysk zgłasza niewłaściwą temperaturę (" + s.Temp + "°C).\n";
        return p == "" ? null : p.TrimEnd('\n');
    }
}

static class Zdrowie
{
    public static bool Test; // --test-dysk: udawana usterka

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern SafeFileHandle CreateFileW(string n, uint dostep, uint wsp, IntPtr p, uint tryb, uint flagi, IntPtr t);
    [DllImport("kernel32.dll")]
    static extern bool DeviceIoControl(SafeFileHandle h, uint kod, byte[] we, int ile, byte[] wy, int ileWy, out int zwrocone, IntPtr o);

    static SafeFileHandle Otworz(string n) { return CreateFileW(n, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero); } // bez prawa odczytu i zapisu danych

    static int NumerDysku(string litera)
    {
        using (SafeFileHandle h = Otworz(@"\\.\" + litera + ":"))
        {
            byte[] b = new byte[12]; int r;
            return !h.IsInvalid && DeviceIoControl(h, 0x2D1080, null, 0, b, 12, out r, IntPtr.Zero) ? BitConverter.ToInt32(b, 4) : -1;
        }
    }

    // Raport zdrowia dysku NVMe; null, gdy dysk go nie podaje.
    static StanDysku Czytaj(int nr)
    {
        using (SafeFileHandle h = Otworz(@"\\.\PhysicalDrive" + nr))
        {
            if (h.IsInvalid) return null;
            byte[] b = new byte[560]; int[] pola = { 0, 50, 8, 3, 12, 2, 16, 2, 24, 40, 28, 512 }; int r;
            for (int i = 0; i < pola.Length; i += 2) BitConverter.GetBytes(pola[i + 1]).CopyTo(b, pola[i]);
            if (!DeviceIoControl(h, 0x2D1400, b, b.Length, b, b.Length, out r, IntPtr.Zero) || r < 560) return null;
            const int o = 48; int temp = BitConverter.ToUInt16(b, o + 1); if (temp == 0) return null; // pusty raport
            StanDysku s = new StanDysku(); s.Krytyczne = b[o]; s.Temp = temp - 273; s.Zapas = b[o + 3]; s.ProgZapasu = b[o + 4];
            s.Zuzycie = b[o + 5]; s.Bledy = BitConverter.ToUInt64(b, o + 160);
            return s;
        }
    }

    // Dyski, które nie są NVMe, dostają tylko ogólną ocenę z Windows: 0 = dobry, 1 lub 2 = problem.
    public static Dictionary<int, int> OcenyWindows()
    {
        Dictionary<int, int> l = new Dictionary<int, int>();
        try
        {
            using (ManagementObjectSearcher q = new ManagementObjectSearcher(@"root\Microsoft\Windows\Storage", "SELECT DeviceId, HealthStatus FROM MSFT_PhysicalDisk"))
                foreach (ManagementObject o in q.Get())
                { int nr; if (int.TryParse(o["DeviceId"] as string, out nr) && o["HealthStatus"] != null) l[nr] = Convert.ToInt32(o["HealthStatus"]); }
        }
        catch { }
        return l;
    }

    // Jeden wpis na każdy fizyczny dysk; dyski bez żadnych danych są pomijane.
    public static List<StanDysku> Odczytaj()
    {
        List<StanDysku> l = new List<StanDysku>();
        if (Test) { StanDysku t = new StanDysku(); t.Litery = "C: i D:"; t.Krytyczne = 4; t.Zapas = 100; t.ProgZapasu = 5; t.Zuzycie = 96; t.Temp = 45; l.Add(t); return l; }
        SortedDictionary<int, List<string>> fizyczne = new SortedDictionary<int, List<string>>();
        foreach (string d in Sprzet.Dyski)
        {
            int nr = NumerDysku(d); if (nr < 0) continue;
            if (!fizyczne.ContainsKey(nr)) fizyczne[nr] = new List<string>(); fizyczne[nr].Add(d + ":");
        }
        Dictionary<int, int> oceny = null;
        foreach (KeyValuePair<int, List<string>> f in fizyczne)
        {
            StanDysku s = Czytaj(f.Key);
            if (s == null)
            {
                if (oceny == null) oceny = OcenyWindows();
                int o; if (!oceny.TryGetValue(f.Key, out o) || o > 2) continue; // stan nieznany
                s = new StanDysku(); s.TylkoOcena = true; s.ZlaOcena = o > 0;
            }
            s.Nr = f.Key; s.Litery = Polacz(f.Value); l.Add(s);
        }
        return l;
    }

    public static string Polacz(List<string> l)
    {
        return l.Count == 1 ? l[0] : string.Join(", ", l.GetRange(0, l.Count - 1).ToArray()) + " i " + l[l.Count - 1];
    }

    public static string Problem(StanDysku s) { return StanDysku.Ocen(s, ZnaneBledy(s)); }

    public static string Podsumowanie(List<StanDysku> l)
    {
        if (l.Count == 0) return "Zdrowie dysku: ten komputer nie podaje takich danych.";
        List<string> w = new List<string>();
        foreach (StanDysku s in l)
            w.Add("Zdrowie dysku " + s.Litery + " " + (Problem(s) == null ? "dobre" : "WYMAGA UWAGI") +
                (s.TylkoOcena ? " · tylko ogólna ocena Windows" : " · zużycie " + s.Zuzycie + "% · " + s.Temp + "°C · błędy: " + s.Bledy));
        return string.Join("\n", w.ToArray());
    }

    // Pamięć między uruchomieniami: dzień ostatniego ostrzeżenia i liczba błędów, o których użytkownik już wie.
    // Nazwa komputera w kluczu sprawia, że po skopiowaniu folderu na inny komputer liczy się od nowa.
    static string Plik { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "stan-dysku.txt"); } }
    static string Klucz(string co) { return Environment.MachineName + "/" + co + "="; }
    static string Pobierz(string co)
    {
        try { foreach (string x in File.ReadAllLines(Plik)) if (x.StartsWith(Klucz(co))) return x.Substring(Klucz(co).Length); } catch { }
        return "";
    }
    static void Wpisz(string co, string v)
    {
        if (Test) return;
        try
        {
            List<string> l = new List<string>(); if (File.Exists(Plik)) l.AddRange(File.ReadAllLines(Plik));
            l.RemoveAll(delegate(string x) { return x.StartsWith(Klucz(co)); }); l.Add(Klucz(co) + v); File.WriteAllLines(Plik, l.ToArray());
        }
        catch { }
    }
    public static ulong ZnaneBledy(StanDysku s) { ulong b; return ulong.TryParse(Pobierz("bledy" + s.Nr), out b) ? b : 0; }
    public static bool DzisOstrzezono { get { return !Test && Pobierz("dzien") == DateTime.Now.ToString("yyyy-MM-dd"); } }
    public static void ZapiszDzien() { Wpisz("dzien", DateTime.Now.ToString("yyyy-MM-dd")); }
    public static bool DzisAntywirus { get { return Pobierz("antywirus") == DateTime.Now.ToString("yyyy-MM-dd"); } }
    public static void ZapiszAntywirus() { Wpisz("antywirus", DateTime.Now.ToString("yyyy-MM-dd")); }
    public static void ZapiszBledy(StanDysku s) { Wpisz("bledy" + s.Nr, s.Bledy.ToString()); }
}

// Własne okienko ostrzeżenia: powiadomienia Windows bywają wyciszone. Nie przejmuje klawiatury.
class OknoInfo : Form
{
    public OknoInfo(string tytul, string tekst, string guzik, MethodInvoker akcja, Icon ikona, bool dobre = false)
    {
        Text = tytul; Icon = ikona; Font = new Font("Segoe UI", 10); TopMost = true; MaximizeBox = MinimizeBox = false;
        FormBorderStyle = FormBorderStyle.FixedDialog; AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;
        StartPosition = FormStartPosition.CenterScreen; Padding = new Padding(14);
        FlowLayoutPanel p = new FlowLayoutPanel(); p.FlowDirection = FlowDirection.TopDown; p.WrapContents = false; p.AutoSize = true; p.Location = new Point(14, 14);
        Label a = new Label(); a.Text = tytul; a.AutoSize = true; a.Font = new Font("Segoe UI", 14, FontStyle.Bold); a.ForeColor = dobre ? Wyglad.Akcent : Color.Firebrick; a.Margin = new Padding(3, 3, 3, 8);
        Label b = new Label(); b.Text = tekst; b.AutoSize = true; b.Margin = new Padding(3, 3, 3, 12);
        Button g = new Button(); g.Text = guzik; g.AutoSize = true; g.Padding = new Padding(8, 2, 8, 2);
        g.Click += delegate { Close(); akcja(); };
        p.Controls.Add(a); p.Controls.Add(b); p.Controls.Add(g); Controls.Add(p); Wyglad.Okno(this);
    }
    protected override bool ShowWithoutActivation { get { return true; } }
}

class PanelMiejsca : Panel
{
    readonly ComboBox dysk = new ComboBox(), widok = new ComboBox();
    readonly Button policz = new Button(), wGore = new Button(), pokaz = new Button();
    readonly Label gdzie = new Label(), stan = new Label(), zdrowie = new Label();
    readonly ListView lista = new ListView();
    readonly System.Windows.Forms.Timer zegar = new System.Windows.Forms.Timer();
    Skaner skaner; Miejsce korzen, tu; bool liczy, gotowe; public Action<Praca, string> Postep; void Zglos(Praca p, string s) { if (Postep != null) Postep(p, s); }

    public PanelMiejsca(float sk, Font f)
    {
        Dock = DockStyle.Fill; Padding = new Padding((int)(10 * sk));
        TableLayoutPanel t = new TableLayoutPanel(); t.Dock = DockStyle.Fill; t.ColumnCount = 1; t.RowCount = 5;
        for (int i = 0; i < 5; i++) t.RowStyles.Add(i == 3 ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.AutoSize));
        zdrowie.AutoSize = true; zdrowie.Margin = new Padding(3, 3, 3, 8); t.Controls.Add(zdrowie, 0, 0);

        FlowLayoutPanel g = new FlowLayoutPanel(); g.AutoSize = true; g.WrapContents = false; g.Margin = new Padding(0);
        dysk.DropDownStyle = widok.DropDownStyle = ComboBoxStyle.DropDownList; dysk.Width = (int)(70 * sk); widok.Width = (int)(170 * sk);
        dysk.Anchor = widok.Anchor = AnchorStyles.Left;
        foreach (string d in Sprzet.Dyski) dysk.Items.Add(d + ":");
        if (dysk.Items.Count > 0) dysk.SelectedIndex = 0;
        widok.Items.Add("Foldery"); widok.Items.Add("Największe pliki"); widok.SelectedIndex = 0;
        Guzik(policz, "Policz"); Guzik(wGore, "W górę"); Guzik(pokaz, "Pokaż w Eksploratorze");
        g.Controls.Add(dysk); g.Controls.Add(policz); g.Controls.Add(widok); g.Controls.Add(wGore); g.Controls.Add(pokaz); t.Controls.Add(g, 0, 1);
        gdzie.AutoSize = true; gdzie.Font = new Font(f, FontStyle.Bold); gdzie.Margin = new Padding(3, 8, 3, 4); gdzie.UseMnemonic = false; t.Controls.Add(gdzie, 0, 2);

        lista.Dock = DockStyle.Fill; lista.View = View.Details; lista.FullRowSelect = true; lista.MultiSelect = false; lista.HideSelection = false;
        lista.HeaderStyle = ColumnHeaderStyle.Nonclickable; lista.ShowItemToolTips = true;
        lista.Columns.Add("Nazwa", (int)(410 * sk)); lista.Columns.Add("Rozmiar", (int)(90 * sk), HorizontalAlignment.Right); lista.Columns.Add("Uwagi", (int)(225 * sk));
        t.Controls.Add(lista, 0, 3);
        stan.AutoSize = true; stan.Margin = new Padding(3, 6, 3, 3); t.Controls.Add(stan, 0, 4);
        stan.Text = "Wybierz dysk i kliknij „Policz”.";
        Controls.Add(t);

        policz.Click += delegate { Start_(); };
        dysk.SelectedIndexChanged += delegate { Start_(); };
        widok.SelectedIndexChanged += delegate { Wypelnij(); };
        wGore.Click += delegate { if (tu != null && tu.Rodzic != null) { tu = tu.Rodzic; Wypelnij(); } };
        lista.DoubleClick += delegate
        {
            Miejsce m = Wybrane(); if (m == null) return;
            if (m.Folder) { tu = m; Wypelnij(); } else Eksplorator();
        };
        lista.SelectedIndexChanged += delegate { pokaz.Enabled = Wybrane() != null; };
        pokaz.Click += delegate { Eksplorator(); };
        zegar.Interval = 500; zegar.Tick += delegate { if (liczy && skaner != null) stan.Text = "Liczę… na razie " + Smieci.Rozmiar(Interlocked.Read(ref skaner.Razem)); };
        wGore.Enabled = pokaz.Enabled = false;
    }

    static void Guzik(Button b, string s) { b.Text = s; b.AutoSize = true; b.Padding = new Padding(8, 2, 8, 2); }
    Miejsce Wybrane() { return lista.SelectedItems.Count == 0 ? null : lista.SelectedItems[0].Tag as Miejsce; }

    // Wywoływane przy pierwszym wejściu na zakładkę.
    public void Otwarto()
    {
        List<StanDysku> s = Zdrowie.Odczytaj(); zdrowie.Text = Zdrowie.Podsumowanie(s);
        zdrowie.ForeColor = s.Exists(delegate(StanDysku y) { return Zdrowie.Problem(y) != null; }) ? Color.Firebrick : SystemColors.ControlText;
        if (!gotowe) { gotowe = true; Start_(); }
    }

    void Start_()
    {
        if (dysk.SelectedItem == null) return;
        if (skaner != null) skaner.Stop = true; // zmiana dysku w trakcie liczenia
        string d = dysk.SelectedItem + "\\"; Skaner s = skaner = new Skaner();
        gotowe = liczy = true; korzen = tu = null; policz.Enabled = false; Wypelnij(); stan.Text = "Liczę…"; Zglos(Praca.Trwa, "Liczę pliki na dysku " + dysk.SelectedItem + "…"); zegar.Start();
        Thread w = new Thread((ThreadStart)delegate
        {
            Miejsce m = null; string blad = "";
            try { m = s.Policz(d); } catch (Exception e) { blad = e.Message; }
            if (s.Stop) return;
            try { BeginInvoke((MethodInvoker)delegate { Koniec(s, m, d, blad); }); } catch { }
        });
        w.IsBackground = true; w.Priority = ThreadPriority.BelowNormal; w.Start();
    }

    void Koniec(Skaner s, Miejsce m, string d, string blad)
    {
        if (s != skaner) return;
        liczy = false; zegar.Stop(); policz.Enabled = true;
        if (m == null) { stan.Text = "Nie udało się policzyć: " + blad; Zglos(Praca.Blad, "Nie udało się, powód jest na dole"); return; }
        korzen = tu = m; Wypelnij(); Zglos(Praca.Gotowe, "Gotowe");
        string t = "Kliknij dwa razy folder, żeby wejść do środka.";
        try { DriveInfo i = new DriveInfo(d); t = "Zajęte " + Smieci.Rozmiar(i.TotalSize - i.TotalFreeSpace) + " z " + Smieci.Rozmiar(i.TotalSize) + ". " + t;
            if (m.Bajty > i.TotalSize - i.TotalFreeSpace) t += "\nFolder Windows zajmuje naprawdę mniej, bo część jego plików liczy się podwójnie."; } catch { }
        if (s.Niedostepne > 0) t += "\nBez wglądu: " + s.Niedostepne + " folderów systemowych.";
        stan.Text = t;
    }

    void Wypelnij()
    {
        bool pliki = widok.SelectedIndex == 1;
        lista.BeginUpdate(); lista.Items.Clear();
        if (tu != null)
        {
            string sc = tu.Sciezka; long reszta = tu.Bajty; int ile = 0;
            foreach (Miejsce m in pliki ? skaner.Pliki : tu.Dzieci)
            {
                if (pliki && ile++ >= 200) break;
                reszta -= m.Bajty; string pelna = m.Sciezka;
                ListViewItem w = new ListViewItem(new string[] { pliki ? m.Nazwa + "   (" + m.Rodzic.Sciezka + ")" : m.Folder ? "▸ " + m.Nazwa : m.Nazwa, Smieci.Rozmiar(m.Bajty), Skaner.Opis(pelna) });
                w.Tag = m; w.ToolTipText = pelna; if (w.SubItems[2].Text.EndsWith("nie ruszaj")) w.ForeColor = Color.Gray;
                lista.Items.Add(w);
            }
            if (!pliki && reszta > 0)
            {
                ListViewItem w = new ListViewItem(new string[] { "Pozostałe, każde poniżej 20 MB", Smieci.Rozmiar(reszta), "" }); w.ForeColor = Color.Gray; lista.Items.Add(w);
            }
            gdzie.Text = pliki ? "Największe pliki na " + korzen.Nazwa.TrimEnd('\\') : tu.Rodzic == null ? sc : sc + "  ·  " + Smieci.Rozmiar(tu.Bajty);
        }
        else gdzie.Text = "";
        lista.EndUpdate();
        wGore.Enabled = !pliki && tu != null && tu.Rodzic != null; pokaz.Enabled = false;
    }

    void Eksplorator()
    {
        Miejsce m = Wybrane(); if (m == null) return;
        string s = m.Sciezka;
        if (!File.Exists(s) && !Directory.Exists(s)) { stan.Text = "Tego już nie ma na dysku. Kliknij „Policz”, żeby odświeżyć."; return; }
        try { Process.Start("explorer.exe", "/select,\"" + s + "\""); } catch (Exception e) { stan.Text = "Nie udało się otworzyć: " + e.Message; }
    }

    protected override void Dispose(bool d)
    {
        if (d) { if (skaner != null) skaner.Stop = true; zegar.Dispose(); }
        base.Dispose(d);
    }
}
