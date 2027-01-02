// Okno „Porządki” z zakładkami oraz czyszczenie dysku i sprawdzanie aktualizacji.
// Nic nie dzieje się samo: usuwanie wymaga kliknięcia i potwierdzenia, a aktualizacja rusza dopiero po wybraniu jej z listy.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

class WynikCzyszczenia { public long Bajty; public int Pliki, Pominiete; }

class DuzyElement { public string Sciezka, Nazwa; public long Bajty; public DateTime Zmiana; }

static class Smieci
{
    public const long ProgDuzego = 100L << 20; // takie foldery i pliki tymczasowe zostają, chyba że użytkownik zaznaczy je z nazwy
    public static string Temp = Lok("Temp");

    // Liczy albo usuwa pliki starsze niż podana data. Nie wchodzi w dowiązania do innych folderów,
    // a pliki używane przez programy pomija.
    public static void Przejrzyj(string folder, DateTime starszeNiz, bool usun, string[] pomin, WynikCzyszczenia w)
    {
        DirectoryInfo d = new DirectoryInfo(folder);
        if (!d.Exists || (d.Attributes & FileAttributes.ReparsePoint) != 0) return;
        FileSystemInfo[] lista;
        try { lista = d.GetFileSystemInfos(); } catch { return; }
        foreach (FileSystemInfo e in lista)
        {
            try
            {
                if (Array.Exists(pomin, delegate(string p) { return string.Equals(p, e.Name, StringComparison.OrdinalIgnoreCase); })) continue;
                if ((e.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                bool stary = e.CreationTime < starszeNiz && e.LastWriteTime < starszeNiz;
                FileInfo f = e as FileInfo;
                if (f == null)
                {
                    Przejrzyj(e.FullName, starszeNiz, usun, new string[0], w);
                    if (usun && stary) try { Directory.Delete(e.FullName, false); } catch { } // tylko pusty
                    continue;
                }
                if (!stary) continue;
                long ile = f.Length;
                if (usun)
                {
                    try
                    {
                        if (f.IsReadOnly) f.IsReadOnly = false;
                        f.Delete();
                    }
                    catch { w.Pominiete++; continue; }
                }
                w.Bajty += ile; w.Pliki++;
            }
            catch { w.Pominiete++; }
        }
    }

    // Czy w folderze jest cokolwiek świeżego? Jeśli czegoś nie da się odczytać, też zostaje.
    static bool Swiezy(DirectoryInfo d, DateTime granica)
    {
        if (d.CreationTime >= granica || d.LastWriteTime >= granica) return true;
        try
        {
            foreach (FileSystemInfo e in d.EnumerateFileSystemInfos())
            {
                if (e.CreationTime >= granica || e.LastWriteTime >= granica) return true;
                if ((e.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                DirectoryInfo p = e as DirectoryInfo; if (p != null && Swiezy(p, granica)) return true;
            }
        }
        catch { return true; }
        return false;
    }

    // Pliki tymczasowe: folder z czymkolwiek świeżym zostaje w całości, bo program może go jeszcze używać.
    public static void Tymczasowe(string temp, DateTime granica, bool usun, WynikCzyszczenia w)
    {
        List<string> pomin = new List<string>(); pomin.Add("claude"); // pliki sesji Claude zostają
        DirectoryInfo t = new DirectoryInfo(temp); if (!t.Exists) return;
        foreach (DirectoryInfo d in t.GetDirectories())
            if ((d.Attributes & FileAttributes.ReparsePoint) == 0 && Swiezy(d, granica)) pomin.Add(d.Name);
        foreach (DuzyElement e in Duze(temp, granica)) pomin.Add(e.Nazwa);
        Przejrzyj(temp, granica, usun, pomin.ToArray(), w);
    }

    // Stare, ale duże rzeczy leżące bezpośrednio w folderze plików tymczasowych.
    public static List<DuzyElement> Duze(string temp, DateTime granica)
    {
        List<DuzyElement> l = new List<DuzyElement>(); DirectoryInfo t = new DirectoryInfo(temp); if (!t.Exists) return l;
        foreach (FileSystemInfo e in t.GetFileSystemInfos())
        {
            if ((e.Attributes & FileAttributes.ReparsePoint) != 0 || string.Equals(e.Name, "claude", StringComparison.OrdinalIgnoreCase)) continue;
            DirectoryInfo d = e as DirectoryInfo; WynikCzyszczenia w = new WynikCzyszczenia();
            if (d != null) { if (Swiezy(d, granica)) continue; Przejrzyj(d.FullName, DateTime.MaxValue, false, new string[0], w); }
            else { if (e.CreationTime >= granica || e.LastWriteTime >= granica) continue; w.Bajty = ((FileInfo)e).Length; }
            if (w.Bajty < ProgDuzego) continue;
            DuzyElement x = new DuzyElement(); x.Sciezka = e.FullName; x.Nazwa = e.Name; x.Bajty = w.Bajty; x.Zmiana = e.LastWriteTime; l.Add(x);
        }
        l.Sort(delegate(DuzyElement a, DuzyElement b) { return b.Bajty.CompareTo(a.Bajty); });
        return l;
    }

    // Usuwa tylko wskazany element i tylko wtedy, gdy nic się w nim od tamtej pory nie zmieniło.
    public static WynikCzyszczenia UsunDuzy(DuzyElement e, DateTime granica)
    {
        WynikCzyszczenia w = new WynikCzyszczenia(); DirectoryInfo d = new DirectoryInfo(e.Sciezka);
        try
        {
            if (!d.Exists)
            {
                FileInfo f = new FileInfo(e.Sciezka); if (!f.Exists) return w;
                if (f.LastWriteTime >= granica) { w.Pominiete++; return w; }
                f.Delete(); w.Bajty = e.Bajty; w.Pliki = 1; return w;
            }
            if (Swiezy(d, granica)) { w.Pominiete++; return w; }
            Przejrzyj(e.Sciezka, granica, true, new string[0], w);
            Directory.Delete(e.Sciezka, false);
        }
        catch { if (w.Pominiete == 0) w.Pominiete++; }
        return w;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct SHQUERYRBINFO { public int cbSize; public long i64Size, i64NumItems; }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHQueryRecycleBinW(string dysk, ref SHQUERYRBINFO i);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHEmptyRecycleBinW(IntPtr h, string dysk, uint flagi);

    public static void Kosz(bool usun, WynikCzyszczenia w)
    {
        SHQUERYRBINFO i = new SHQUERYRBINFO(); i.cbSize = Marshal.SizeOf(i);
        if (SHQueryRecycleBinW(null, ref i) != 0 || i.i64NumItems == 0) return;
        if (usun && SHEmptyRecycleBinW(IntPtr.Zero, null, 7) != 0) { w.Pominiete += (int)i.i64NumItems; return; }
        w.Bajty += i.i64Size; w.Pliki += (int)i.i64NumItems;
    }

    // Tylko foldery pobranych pakietów (nazwa z 32 znaków), starsze niż doba, żeby nie przerwać trwającej aktualizacji.
    public static void Nvidia(string ota, bool usun, WynikCzyszczenia w)
    {
        foreach (string rodzaj in new string[] { "grd", "crd", "nvapp" })
            foreach (string pod in new string[] { rodzaj, rodzaj + @"\post-processing" })
            {
                DirectoryInfo d = new DirectoryInfo(Path.Combine(ota, pod));
                if (!d.Exists) continue;
                foreach (DirectoryInfo p in d.GetDirectories())
                {
                    if (!Regex.IsMatch(p.Name, "^[0-9a-f]{32}$") || (p.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                    if (p.CreationTime > DateTime.Now.AddDays(-1) || p.LastWriteTime > DateTime.Now.AddDays(-1)) continue;
                    Przejrzyj(p.FullName, DateTime.MaxValue, usun, new string[0], w);
                    if (usun) try { Directory.Delete(p.FullName, false); } catch { }
                }
            }
    }

    static string Lok(string s) { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), s); }
    static string Wsp(string s) { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), s); }

    public static WynikCzyszczenia Wykonaj(int nr, bool usun)
    {
        WynikCzyszczenia w = new WynikCzyszczenia(); string[] nic = new string[0];
        DateTime tydzien = DateTime.Now.AddDays(-7);
        try
        {
            if (nr == 0) Tymczasowe(Temp, tydzien, usun, w);
            else if (nr == 1) Nvidia(Wsp(@"NVIDIA Corporation\NVIDIA app\UpdateFramework\ota-artifacts"), usun, w);
            else if (nr == 2)
                foreach (string s in new string[] { "CrashDumps", @"Microsoft\Windows\WER\ReportArchive", @"Microsoft\Windows\WER\ReportQueue" })
                { Przejrzyj(Lok(s), tydzien, usun, nic, w); if (s != "CrashDumps") Przejrzyj(Wsp(s), tydzien, usun, nic, w); }
            else if (nr == 3)
                foreach (string s in new string[] { @"NVIDIA\DXCache", @"NVIDIA\GLCache", "D3DSCache" }) Przejrzyj(Lok(s), DateTime.MaxValue, usun, nic, w);
            else Kosz(usun, w);
        }
        catch { w.Pominiete++; }
        return w;
    }

    public static string Rozmiar(long b)
    {
        return b >= 1L << 30 ? (b / 1073741824.0).ToString("0.0") + " GB" : b >= 1 << 20 ? (b / 1048576) + " MB" : b > 0 ? "poniżej 1 MB" : "nic do usunięcia";
    }
}

class Aktualizacja { public string Skad, Nazwa, Masz = "", Nowa = "", Uwagi = "", Id = ""; public bool Odradzana, Pomijana, Duza; public string Ryzyko; }

static class Aktualizacje
{
    static DateTime DataBiosu(out string wersja)
    {
        wersja = ""; DateTime d = DateTime.MinValue;
        using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\BIOS"))
            if (k != null)
            {
                wersja = k.GetValue("BIOSVersion") as string ?? "";
                DateTime.TryParseExact(k.GetValue("BIOSReleaseDate") as string ?? "", "MM/dd/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out d);
            }
        return d;
    }

    static bool Zawiera(RegistryKey k, string pole, string id)
    {
        string[] l = k.GetValue(pole) as string[];
        return l != null && Array.Exists(l, delegate(string x) { return string.Equals(x, id, StringComparison.OrdinalIgnoreCase); });
    }

    // Jakiego sterownika używa teraz urządzenie o danym identyfikatorze (także odłączone).
    static bool Zainstalowany(string id, out string wersja, out string dostawca, out bool podlaczone)
    {
        wersja = dostawca = ""; podlaczone = false; bool jest = false;
        using (RegistryKey en = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum"))
        {
            string szyna = id.Split((char)92)[0];
            using (RegistryKey b = en.OpenSubKey(szyna))
            {
                if (b == null) return false;
                foreach (string dev in b.GetSubKeyNames())
                    using (RegistryKey d = b.OpenSubKey(dev))
                        foreach (string inst in d.GetSubKeyNames())
                            using (RegistryKey i = d.OpenSubKey(inst))
                            {
                                if (!Zawiera(i, "HardwareID", id) && !Zawiera(i, "CompatibleIDs", id)) continue;
                                uint wezel; bool on = Win.CM_Locate_DevNodeW(out wezel, szyna + @"\" + dev + @"\" + inst, 0) == 0;
                                if (jest && !on) continue;
                                jest = true; podlaczone |= on;
                                string drv = i.GetValue("Driver") as string; if (drv == null) continue;
                                using (RegistryKey c = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\" + drv))
                                    if (c != null) { wersja = c.GetValue("DriverVersion") as string ?? ""; dostawca = c.GetValue("ProviderName") as string ?? ""; }
                            }
            }
        }
        return jest;
    }

    // Baza wirusów wychodzi kilka razy dziennie, a Windows instaluje ją sam. Czy nie jest za stara, pilnuje wiersz „Antywirus” w Przeglądzie.
    public static bool BazaWirusow(dynamic u)
    {
        try
        {
            foreach (dynamic k in u.Categories) if (string.Equals((string)k.CategoryID, "e0789628-ce08-4437-be74-2495b842f43b", StringComparison.OrdinalIgnoreCase)) return true;
            foreach (dynamic b in u.KBArticleIDs) if (Convert.ToString(b) == "2267602") return true;
        }
        catch { }
        return false;
    }

    public static List<Aktualizacja> Windows()
    {
        List<Aktualizacja> l = new List<Aktualizacja>();
        dynamic sesja = Activator.CreateInstance(Type.GetTypeFromProgID("Microsoft.Update.Session", true));
        dynamic wynik = sesja.CreateUpdateSearcher().Search("IsInstalled=0 and IsHidden=0");
        for (int i = 0; i < (int)wynik.Updates.Count; i++)
        {
            dynamic u = wynik.Updates.Item(i); if (BazaWirusow(u)) continue;
            Aktualizacja a = new Aktualizacja(); a.Nazwa = u.Title; a.Skad = "Windows";
            if ((int)u.Type == 2)
            {
                a.Skad = "Sterownik";
                DateTime data = u.DriverVerDate; string klasa = (u.DriverClass as string ?? "") + " " + a.Nazwa, wersja;
                Match nr = Regex.Match(a.Nazwa, @"\d+(\.\d+){2,3}");
                a.Nowa = nr.Success ? nr.Value : "z " + data.ToString("yyyy-MM-dd");
                string masz = "", kto = ""; bool podl = true, jest = false;
                try { jest = Zainstalowany(u.DriverHardwareID as string ?? "", out masz, out kto, out podl); } catch { }
                if (jest) a.Masz = kto == "Microsoft" ? "ogólny z Windows" : masz;
                if (klasa.IndexOf("firmware", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    DateTime bios = DataBiosu(out wersja); a.Masz = "BIOS " + wersja;
                    a.Nowa = "z " + data.ToString("yyyy-MM-dd"); a.Odradzana = true;
                    a.Uwagi = data <= bios ? "NIE INSTALUJ: starszy niż Twój BIOS" : "BIOS: ostrożnie, najpierw sprawdź u producenta";
                    if (data > bios) a.Odradzana = false;
                }
                else if (data < DateTime.Now.AddYears(-5)) { a.Uwagi = "Stary wpis, można pominąć"; a.Odradzana = true; }
                else if (jest && !podl) a.Uwagi = "Niepodłączone, nieobowiązkowe";
            }
            l.Add(a);
        }
        return l;
    }

    public static List<Aktualizacja> Programy()
    {
        ProcessStartInfo s = new ProcessStartInfo("winget", "upgrade --source winget --disable-interactivity");
        s.UseShellExecute = false; s.CreateNoWindow = true; s.RedirectStandardOutput = true; s.StandardOutputEncoding = Encoding.UTF8;
        using (Process p = Process.Start(s))
        {
            Process proces = p;
            using (System.Threading.Timer limit = new System.Threading.Timer(delegate { try { proces.Kill(); } catch { } }, null, 90000, Timeout.Infinite))
            {
                string t = p.StandardOutput.ReadToEnd(); p.WaitForExit();
                List<Aktualizacja> l = Tabela(t); try { Powiazania.OcenAktualizacje(l, global::Programy.Lista()); } catch { } return l;
            }
        }
    }

    // winget wypisuje tabelę wyrównaną spacjami; początki kolumn wyznacza wiersz nagłówka.
    public static List<Aktualizacja> Tabela(string t)
    {
        List<Aktualizacja> l = new List<Aktualizacja>();
        string[] w = t.Replace("\r\n", "\n").Split('\n');
        for (int i = 1; i < w.Length; i++)
        {
            if (!Regex.IsMatch(w[i].Trim(), "^-{20,}$")) continue;
            string nag = w[i - 1]; nag = nag.Substring(nag.LastIndexOf('\r') + 1);
            MatchCollection k = Regex.Matches(nag, @"\S+");
            if (k.Count < 4) break;
            int id = k[1].Index, wer = k[2].Index, dost = k[3].Index, kon = k.Count > 4 ? k[4].Index : int.MaxValue;
            for (int j = i + 1; j < w.Length && w[j].Length > dost; j++)
            {
                if (w[j][dost - 1] != ' ' || w[j][wer - 1] != ' ') break;
                Aktualizacja a = new Aktualizacja(); a.Skad = "Program";
                a.Nazwa = w[j].Substring(0, id).Trim(); a.Masz = w[j].Substring(wer, dost - wer).Trim(); a.Id = w[j].Substring(id, wer - id).Trim();
                a.Nowa = w[j].Substring(dost, Math.Min(kon, w[j].Length) - dost).Trim();
                l.Add(a);
            }
            break;
        }
        return l;
    }
}

// Wspólna podstawa zakładek okna „Porządki”.
class Zakladka : Panel
{
    protected readonly float sk;
    public Zakladka()
    {
        using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) sk = g.DpiX / 96f;
        Font = new Font("Segoe UI", 10); Dock = DockStyle.Fill; AutoScroll = true;
    }
    public Action<Praca, string> Postep; protected void Zglos(Praca p, string s) { if (Postep != null) Postep(p, s); } // znak u góry okna
    public virtual bool Pracuje { get { return false; } } // trwa usuwanie, którego nie wolno przerwać
    public virtual void Otwarto() { } // pierwsze wejście na zakładkę
    public virtual void Powrot() { }  // każde następne i powrót do okna
}

// Jedno okno na wszystkie porządki. Zakładki powstają dopiero przy pierwszym wejściu, więc okno otwiera się szybko.
class OknoPorzadki : Form
{
    public const int Przegl = 0, Czyszczenie = 1, Aktual = 2, Zajete = 3, Progr = 4, Dodat = 5, Autost = 6, Pomoc = 7;
    static readonly string[] Zakladki = { "Przegląd", "Czyszczenie", "Aktualizacje", "Co zajmuje miejsce", "Programy", "Dodatki Windows", "Autostart", "Pomoc" };
    readonly Zakladka[] panele = new Zakladka[8]; bool policzone, usuwam; const int Uszkodz = 8, PlikiWin = 9; // pozostałe części strony „Czyszczenie” mają własne znaki
    readonly Praca[] prace = new Praca[10]; readonly string[] opisy = new string[10]; readonly PanelPlikiWindows pliki = new PanelPlikiWindows(); readonly ZnakPracy znak; readonly TabControl dwa = new ZakladkiBezNaglowkow();
    static readonly string[] Nazwy = {
        "Pliki tymczasowe starsze niż 7 dni",
        "Pliki instalacyjne po aktualizacjach NVIDIA",
        "Stare raporty o błędach programów",
        "Pamięć podręczna grafiki (gry odbudują ją same)",
        "Kosz" };
    readonly CheckBox[] pola = new CheckBox[5]; readonly Label[] rozmiary = new Label[5];
    readonly long[] bajty = new long[5];
    readonly FlowLayoutPanel duze = new FlowLayoutPanel(); // duże foldery tymczasowe do osobnego zaznaczenia
    readonly Label wolne = new Label(), stanCz = new Label(), stanAkt = new Label();
    readonly Button usun, sprawdz, aktualizuj; 
    readonly ListView sterowniki, programy; readonly TabControl zakladki = new ZakladkiBezNaglowkow();
    ListView Lista { get { return zakladki.SelectedIndex == 0 ? sterowniki : programy; } }
    readonly TabControl glowne = new ZakladkiBezNaglowkow(); readonly MenuBoczne menu; readonly Label tytul = new Label(), podtytul = new Label(); readonly PanelMiejsca miejsca;
    readonly float sk;
    bool zajete = true;
    readonly CheckBox odradzane = new CheckBox(); List<Aktualizacja> zWindows = new List<Aktualizacja>(), zProgramow = new List<Aktualizacja>(); readonly Button pomin;

    public OknoPorzadki(Icon ikona)
    {
        Text = "Porządki"; Icon = ikona; Font = new Font("Segoe UI", 10); TopMost = true;
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; StartPosition = FormStartPosition.CenterScreen;
        using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) sk = g.DpiX / 96f;
        FlowLayoutPanel p = Kolumna();

        p.Controls.Add(Naglowek("Czyszczenie dysku " + Sprzet.Systemowy + ":"));
        wolne.AutoSize = true; wolne.Margin = new Padding(3, 0, 3, 6); p.Controls.Add(wolne);
        TableLayoutPanel t = new TableLayoutPanel(); t.ColumnCount = 2; t.AutoSize = true; t.AutoSizeMode = AutoSizeMode.GrowAndShrink; t.Margin = new Padding(0);
        for (int i = 0; i < 5; i++)
        {
            CheckBox c = pola[i] = new CheckBox(); c.Text = Nazwy[i]; c.AutoSize = true; c.Checked = i < 3 && (i != 1 || Sprzet.Ma(0x10DE)); c.CheckedChanged += delegate { Przycisk(); };
            Label r = rozmiary[i] = new Label(); r.AutoSize = true; r.Text = "liczę…"; r.Anchor = AnchorStyles.Right; r.Margin = new Padding(16, 3, 3, 3);
            if (i == 1 && !Sprzet.Ma(0x10DE)) c.Visible = r.Visible = false; // brak karty NVIDIA
            t.Controls.Add(c, 0, i); t.Controls.Add(r, 1, i);
        }
        p.Controls.Add(t);
        duze.FlowDirection = FlowDirection.TopDown; duze.WrapContents = false; duze.AutoScroll = true; duze.Visible = false; duze.Margin = new Padding(3, 6, 3, 3); p.Controls.Add(duze);
        usun = Guzik("Usuń zaznaczone"); usun.Enabled = false; usun.Click += delegate { Usun(); }; p.Controls.Add(usun);
        stanCz.AutoSize = true; stanCz.Margin = new Padding(3, 4, 3, 6); p.Controls.Add(stanCz);

        FlowLayoutPanel cz = p; p = Kolumna();
        FlowLayoutPanel g2 = new FlowLayoutPanel(); g2.AutoSize = true; g2.AutoSizeMode = AutoSizeMode.GrowAndShrink; g2.WrapContents = false; g2.Margin = new Padding(0);
        sprawdz = Guzik("Sprawdź aktualizacje"); sprawdz.Click += delegate { Sprawdz(); };
        aktualizuj = Guzik("Aktualizuj wybrane"); aktualizuj.Enabled = false; aktualizuj.Click += delegate { Aktualizuj(); };
        Button wu = Guzik("Windows Update"); wu.Click += delegate { Otworz("ms-settings:windowsupdate"); };
        Button nv = Guzik("NVIDIA App"); nv.Click += delegate
        {
            string app = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"NVIDIA Corporation\NVIDIA app\CEF\NVIDIA app.exe");
            Otworz(File.Exists(app) ? app : "https://www.nvidia.com/Download/index.aspx");
        };
        Button it = Guzik("Grafika Intel"); it.Click += delegate { Otworz(Sprzet.Karty.Exists(delegate(Karta k) { return k.Producent == 0x8086 && k.Urzadzenie == 0x9BC4; })
            ? "https://www.intel.com/content/www/us/en/download/776137/intel-7th-10th-gen-processor-graphics-windows.html" : "https://www.intel.com/content/www/us/en/support/detect.html"); };
        Button amd = Guzik("Grafika AMD"); amd.Click += delegate { Otworz("https://www.amd.com/en/support/download/drivers.html"); };
        string firma, strona = Sprzet.StronaProducenta(Sprzet.Producent, Sprzet.Model, out firma);
        Button bios = Guzik("BIOS (strona " + firma + ")"); bios.Click += delegate { Otworz(strona); };
        g2.Controls.Add(sprawdz); g2.Controls.Add(aktualizuj); p.Controls.Add(g2);
        pomin = Guzik("Nie proponuj tego"); pomin.Visible = false; pomin.Click += delegate { Pomin(); }; g2.Controls.Add(pomin);
        odradzane.AutoSize = true; odradzane.Anchor = AnchorStyles.Left; odradzane.Margin = new Padding(12, 3, 3, 3); odradzane.Visible = false;
        odradzane.CheckedChanged += delegate { PokazAktualizacje(); }; g2.Controls.Add(odradzane);
        sterowniki = NowaLista(new string[] { "Skąd", "Nazwa", "Masz", "Nowa", "Uwagi" }, new int[] { 72, 245, 118, 90, 215 });
        programy = NowaLista(new string[] { "Nazwa", "Masz", "Nowa", "Uwagi" }, new int[] { 255, 115, 115, 255 });
        TabPage z1 = new TabPage("Sterowniki i Windows"), z2 = new TabPage("Programy");
        z1.Controls.Add(sterowniki); z2.Controls.Add(programy);
        zakladki.Size = new Size((int)(772 * sk), (int)(342 * sk)); zakladki.TabPages.Add(z1); zakladki.TabPages.Add(z2);
        zakladki.SelectedIndexChanged += delegate { aktualizuj.Enabled = Lista.SelectedItems.Count > 0; }; programy.SelectedIndexChanged += delegate { PrzyciskPomin(); };
        PasekZakladek pz = new PasekZakladek(zakladki, sk, Font); pz.Width = zakladki.Width; pz.Margin = new Padding(3, 6, 3, 0); p.Controls.Add(pz); zakladki.Margin = new Padding(3, 0, 3, 3); p.Controls.Add(zakladki);
        stanAkt.AutoSize = true; stanAkt.Margin = new Padding(3, 4, 3, 3);
        stanAkt.Text = "Wybierz pozycję z listy i kliknij „Aktualizuj wybrane”."; p.Controls.Add(stanAkt);
        FlowLayoutPanel g3 = new FlowLayoutPanel(); g3.AutoSize = true; g3.AutoSizeMode = AutoSizeMode.GrowAndShrink; g3.WrapContents = false; g3.Margin = new Padding(0);
        Label gdzie = new Label(); gdzie.AutoSize = true; gdzie.Text = "Sterowniki sprawdzisz też tu:"; gdzie.Anchor = AnchorStyles.Left;
        g3.Controls.Add(gdzie); g3.Controls.Add(wu);
        if (Sprzet.Ma(0x10DE)) g3.Controls.Add(nv); if (Sprzet.Ma(0x1002)) g3.Controls.Add(amd); if (Sprzet.Ma(0x8086)) g3.Controls.Add(it);
        if (strona != null) g3.Controls.Add(bios); p.Controls.Add(g3);
        zakladki.SelectedIndexChanged += delegate { foreach (Control c in g3.Controls) c.Visible = zakladki.SelectedIndex == 0; PokazAktualizacje(); };
        g3.MinimumSize = new Size(0, wu.PreferredSize.Height + 6);
        foreach (string n in Zakladki) { TabPage z = new TabPage(n); z.UseVisualStyleBackColor = true; glowne.TabPages.Add(z); }
        Zakladka a = new Zakladka(), b = new Zakladka(); b.Controls.Add(p);
        dwa.Dock = DockStyle.Fill; a.Padding = new Padding((int)(8 * sk)); a.Controls.Add(dwa); cz.Location = new Point((int)(8 * sk), (int)(6 * sk));
        foreach (string n in new string[] { "Zbędne pliki", "Uszkodzone pliki", "Pliki Windows" }) { TabPage z = new TabPage(n); z.UseVisualStyleBackColor = true; z.AutoScroll = true; dwa.TabPages.Add(z); }
        PasekZakladek pd = new PasekZakladek(dwa, sk, Font); pd.Dock = DockStyle.Top; a.Controls.Add(pd); dwa.TabPages[0].Controls.Add(cz); PanelUszkodzone uszk = new PanelUszkodzone(); uszk.Postep = delegate(Praca x, string y) { Zglos(Uszkodz, x, y); }; dwa.TabPages[1].Controls.Add(uszk); pliki.Postep = delegate(Praca x, string y) { Zglos(PlikiWin, x, y); }; dwa.TabPages[2].Controls.Add(pliki); dwa.SelectedIndexChanged += delegate { Znak(); };
        glowne.TabPages[Czyszczenie].Controls.Add(a); glowne.TabPages[Aktual].Controls.Add(b);
        glowne.TabPages[Zajete].Controls.Add(miejsca = new PanelMiejsca(sk, Font)); miejsca.Postep = delegate(Praca x, string y) { Zglos(Zajete, x, y); };
        // Stały rozmiar, żeby okno nie skakało przy zmianie zakładki. Na małym ekranie zakładki się przewijają.
        Rectangle e = Screen.FromPoint(Cursor.Position).WorkingArea; int bok = (int)(206 * sk), gora = (int)(66 * sk);
        ClientSize = new Size(Math.Min((int)(1034 * sk), e.Width - 20), Math.Min((int)(684 * sk), e.Height - SystemInformation.CaptionHeight - 20));
        Wyglad.TloOkna(this);
        menu = new MenuBoczne(Zakladki, sk, Font); menu.Bounds = new Rectangle(0, 0, bok, ClientSize.Height); menu.TabIndex = 0; menu.Wybor += Pokaz; Controls.Add(menu);
        tytul.AutoSize = podtytul.AutoSize = true; tytul.Font = new Font("Segoe UI", 16, FontStyle.Bold); tytul.Location = new Point(bok + (int)(12 * sk), (int)(9 * sk)); podtytul.Location = new Point(bok + (int)(14 * sk), (int)(41 * sk)); if (!Wyglad.Prosty) podtytul.ForeColor = Wyglad.Szary;
        int zs = Math.Min((int)(410 * sk), ClientSize.Width - bok - (int)(346 * sk)); znak = new ZnakPracy(sk); znak.Bounds = new Rectangle(ClientSize.Width - zs - (int)(14 * sk), (int)(13 * sk), zs, (int)(40 * sk));
        Controls.Add(znak); Controls.Add(tytul); Controls.Add(podtytul);
        glowne.Location = new Point(bok, gora); glowne.Size = new Size(ClientSize.Width - bok, ClientSize.Height - gora); Tytul(0);
        glowne.SelectedIndexChanged += delegate { if (glowne.SelectedIndex >= 0) Tytul(glowne.SelectedIndex); if (IsHandleCreated) Wejdz(); };
        Controls.Add(glowne); Wyglad.Ubierz(this); Podpowiedzi.Dodaj(this); // pozostałe zakładki dostają dymki, gdy powstają
    }

    static FlowLayoutPanel Kolumna()
    {
        FlowLayoutPanel p = new FlowLayoutPanel(); p.FlowDirection = FlowDirection.TopDown; p.WrapContents = false;
        p.AutoSize = true; p.AutoSizeMode = AutoSizeMode.GrowAndShrink; p.Location = new Point(14, 14); return p;
    }

    public bool Pracuje { get { return usuwam || Array.Exists(panele, delegate(Zakladka z) { return z != null && z.Pracuje; }); } }
    public void Poczekaj() { Pytanie.Powiedz(this, "Porządki", "Trwa usuwanie", "Poczekaj, aż się skończy, i wtedy zamknij okno."); }
    protected override void OnFormClosing(FormClosingEventArgs e) { if (e.CloseReason == CloseReason.UserClosing && Pracuje) { e.Cancel = true; Poczekaj(); } base.OnFormClosing(e); }

    public void Pokaz(int nr) { glowne.SelectedIndex = nr; Tytul(nr); } // przed pokazaniem okna zakładki nie zgłaszają zmiany
    void Tytul(int nr) { menu.Wybrany = nr; tytul.Text = Zakladki[nr]; podtytul.Text = Podpowiedzi.Zakladki[nr]; Znak(); }

    // Strona zgłasza, że pracuje albo skończyła. Może to zrobić także wtedy, gdy widać inną.
    void Zglos(int nr, Praca p, string s) { prace[nr] = p; opisy[nr] = s; int m = Strona(nr); if (p == Praca.Brak || Widoczna != nr) menu.Oznacz(m, p); Znak(); }
    static int Strona(int nr) { return nr == Uszkodz || nr == PlikiWin ? Czyszczenie : nr; }
    int Widoczna { get { return menu.Wybrany != Czyszczenie ? menu.Wybrany : dwa.SelectedIndex == 1 ? Uszkodz : dwa.SelectedIndex == 2 ? PlikiWin : Czyszczenie; } }
    public bool WidacPlikiWindows { get { return Widoczna == PlikiWin && WindowState != FormWindowState.Minimized; } }
    public void PokazPlikiWindows() { Pokaz(Czyszczenie); dwa.SelectedIndex = 2; }
    void Znak()
    {
        int nr = Widoczna; znak.Ustaw(prace[nr], opisy[nr]); int m = menu.Wybrany; bool trwa = false; for (int i = 0; i < prace.Length; i++) trwa |= Strona(i) == m && prace[i] == Praca.Trwa;
        menu.Oznacz(m, trwa ? Praca.Trwa : Praca.Brak); // wynik tej strony widać u góry
    }

    Zakladka Nowa(int nr)
    {
        if (nr == Przegl) return new PanelPrzeglad(Przeglad.Punkty(delegate { Pokaz(Aktual); }, delegate { Pokaz(Zajete); }, delegate { Pokaz(Autost); }));
        if (nr == Progr) return new PanelProgramy();
        if (nr == Dodat) return new PanelDodatki();
        if (nr == Pomoc) return new PanelPomoc();
        return new PanelAutostart();
    }

    void Wejdz()
    {
        int nr = glowne.SelectedIndex; if (nr < 0) return; // zakładki jeszcze się tworzą
        if (nr == Czyszczenie) { if (!policzone) { policzone = true; Policz(null); } return; }
        if (nr == Aktual) return;
        if (nr == Zajete) { miejsca.Otwarto(); return; }
        if (panele[nr] != null) { panele[nr].Powrot(); return; }
        Zakladka z = panele[nr] = Nowa(nr); z.Postep = delegate(Praca x, string y) { Zglos(nr, x, y); }; Wyglad.Ubierz(z); Podpowiedzi.Dodaj(z); glowne.TabPages[nr].Controls.Add(z); z.CreateControl(); z.Otwarto();
    }

    protected override void OnActivated(EventArgs e) { base.OnActivated(e); int nr = glowne.SelectedIndex; if (nr >= 0 && panele[nr] != null) panele[nr].Powrot(); }
    protected override void OnShown(EventArgs e) { base.OnShown(e); Wyglad.NaWierzch(this); Wejdz(); IntPtr h = pliki.Handle; pliki.Pokaz(); } // uchwyt od razu, żeby postęp naprawy było widać także z innych stron

    Label Naglowek(string s) { Label l = new Label(); l.Text = s; l.AutoSize = true; l.Font = new Font(Font, FontStyle.Bold); l.Margin = new Padding(3, 8, 3, 4); return l; }
    ListView NowaLista(string[] kol, int[] sz)
    {
        ListView l = new ListView(); l.Dock = DockStyle.Fill; l.View = View.Details; l.FullRowSelect = true; l.ShowItemToolTips = true;
        l.HeaderStyle = ColumnHeaderStyle.Nonclickable; l.MultiSelect = false; l.HideSelection = false; l.BorderStyle = BorderStyle.None;
        for (int i = 0; i < kol.Length; i++) l.Columns.Add(kol[i], (int)(sz[i] * sk));
        l.SelectedIndexChanged += delegate { aktualizuj.Enabled = Lista.SelectedItems.Count > 0; };
        l.DoubleClick += delegate { Aktualizuj(); };
        return l;
    }
    static Button Guzik(string s) { Button b = new Button(); b.Text = s; b.AutoSize = true; b.Padding = new Padding(8, 2, 8, 2); return b; }
    static void Otworz(string s) { try { Process.Start(s); } catch { } }

    void Watek(ThreadStart f) { Thread t = new Thread(f); t.IsBackground = true; t.SetApartmentState(ApartmentState.STA); t.Start(); }
    void Ui(MethodInvoker f) { try { if (!IsDisposed) BeginInvoke(f); } catch { } }

    List<DuzyElement> ZaznaczoneDuze()
    {
        List<DuzyElement> l = new List<DuzyElement>();
        foreach (Control c in duze.Controls) { CheckBox b = c as CheckBox; if (b != null && b.Checked) l.Add((DuzyElement)b.Tag); }
        return l;
    }

    void PokazDuze(List<DuzyElement> l)
    {
        while (duze.Controls.Count > 0) duze.Controls[0].Dispose();
        int h = 0;
        if (l.Count > 0)
        {
            Label o = new Label(); o.AutoSize = true; o.Margin = new Padding(0, 0, 0, 2);
            o.Text = "Duże i stare pliki tymczasowe. Zostaną, chyba że je zaznaczysz:"; o.ForeColor = Color.Firebrick; duze.Controls.Add(o);
            foreach (DuzyElement e in l)
            {
                CheckBox c = new CheckBox(); c.AutoSize = true; c.UseMnemonic = false; c.Tag = e; c.Margin = new Padding(0, 2, 0, 2);
                c.Text = (e.Nazwa.Length > 50 ? e.Nazwa.Substring(0, 49) + "…" : e.Nazwa) + "  ·  " + Smieci.Rozmiar(e.Bajty) + "  ·  ostatnia zmiana " + e.Zmiana.ToString("yyyy-MM-dd");
                c.CheckedChanged += delegate { Przycisk(); }; duze.Controls.Add(c);
            }
            foreach (Control c in duze.Controls) h += c.PreferredSize.Height + c.Margin.Vertical;
            h = Math.Min(h + 4, (int)(230 * sk));
        }
        duze.Size = new Size((int)(760 * sk), h); duze.Visible = h > 0;
    }

    void Przycisk()
    {
        long s = 0; for (int i = 0; i < 5; i++) if (pola[i].Checked) s += bajty[i];
        foreach (DuzyElement e in ZaznaczoneDuze()) s += e.Bajty;
        usun.Enabled = !zajete && s > 0; usun.Text = s > 0 && !zajete ? "Usuń zaznaczone (do " + Smieci.Rozmiar(s) + ")" : "Usuń zaznaczone";
    }

    void Policz(string komunikat)
    {
        zajete = true; Przycisk(); Zglos(Czyszczenie, Praca.Trwa, "Liczę, ile można usunąć…");
        try { wolne.Text = "Wolne miejsce: " + (new DriveInfo(Sprzet.Systemowy).AvailableFreeSpace / 1073741824.0).ToString("0.0") + " GB"; } catch { }
        if (komunikat != null) stanCz.Text = komunikat;
        Watek(delegate
        {
            for (int i = 0; i < 5; i++)
            {
                int nr = i; WynikCzyszczenia w = Smieci.Wykonaj(nr, false);
                Ui(delegate { bajty[nr] = w.Bajty; rozmiary[nr].Text = Smieci.Rozmiar(w.Bajty); });
            }
            List<DuzyElement> l = new List<DuzyElement>(); try { l = Smieci.Duze(Smieci.Temp, DateTime.Now.AddDays(-7)); } catch { }
            Ui(delegate { PokazDuze(l); zajete = false; Przycisk(); Zglos(Czyszczenie, Praca.Gotowe, "Gotowe"); });
        });
    }

    void Usun()
    {
        List<int> co = new List<int>(); string opis = "";
        for (int i = 0; i < 5; i++) if (pola[i].Checked && bajty[i] > 0) { co.Add(i); opis += "\n• " + Nazwy[i] + ": " + Smieci.Rozmiar(bajty[i]); }
        List<DuzyElement> wielkie = ZaznaczoneDuze();
        foreach (DuzyElement e in wielkie) opis += "\n• " + e.Sciezka + ": " + Smieci.Rozmiar(e.Bajty);
        if (co.Count == 0 && wielkie.Count == 0) return;
        bool kosz = co.Contains(4), grozne = kosz || wielkie.Count > 0;
        if (!Pytanie.Zadaj(this, "Porządki", grozne ? "Uwaga, tych plików nie odzyskasz" : "Usunąć zbędne pliki?", (grozne ? "Zostaną usunięte na zawsze:" : "Programy odtworzą je same, gdy będą potrzebne:") + opis + (kosz ? "\n\nZnikną też zdjęcia i dokumenty, które leżą w Koszu." : ""),
            "Usuń", grozne ? "Sprawdziłem, nic z tego nie jest mi potrzebne" : null)) return;
        usuwam = zajete = true; Przycisk(); foreach (CheckBox c in pola) c.Enabled = false; duze.Enabled = false; stanCz.Text = "Usuwam…"; Zglos(Czyszczenie, Praca.Trwa, "Usuwam, nie zamykaj okna…");
        Watek(delegate
        {
            long b = 0; int pom = 0;
            foreach (int i in co) { WynikCzyszczenia w = Smieci.Wykonaj(i, true); b += w.Bajty; pom += w.Pominiete; }
            foreach (DuzyElement e in wielkie) { WynikCzyszczenia w = Smieci.UsunDuzy(e, DateTime.Now.AddDays(-7)); b += w.Bajty; pom += w.Pominiete; }
            Ui(delegate
            {
                usuwam = false; foreach (CheckBox c in pola) c.Enabled = true; duze.Enabled = true;
                Policz("Usunięte: " + (b > 0 ? Smieci.Rozmiar(b) : "nic") + "." + (pom > 0 ? " Pominięte pliki (używane lub chronione): " + pom + "." : ""));
            });
        });
    }

    void Aktualizuj()
    {
        if (Lista.SelectedItems.Count == 0) return;
        Aktualizacja a = (Aktualizacja)Lista.SelectedItems[0].Tag;
        if (a.Skad != "Program" && (a.Odradzana || a.Uwagi.StartsWith("BIOS")))
        {
            Pytanie.Powiedz(this, "Porządki", a.Nazwa, a.Uwagi + ".");
            return;
        }
        if (a.Skad != "Program")
        {
            // Sterowniki i poprawki instaluje sam Windows; sterowniki są w aktualizacjach opcjonalnych.
            Otworz(a.Skad == "Sterownik" ? "ms-settings:windowsupdate-optionalupdates" : "ms-settings:windowsupdate");
            return;
        }
        if (!Regex.IsMatch(a.Id, @"^[A-Za-z0-9][A-Za-z0-9.+_\-]*$"))
        {
            Pytanie.Powiedz(this, "Porządki", a.Nazwa, "Tego programu nie da się zaktualizować stąd. Zrób to w nim samym."); return;
        }
        string tresc = (a.Ryzyko == null ? "" : a.Ryzyko + "\n\nJeśli tamten program działa dobrze, bezpieczniej nie aktualizować.\n\n") + a.Masz + " → " + a.Nowa + (a.Duza ? "\nTo duża zmiana wersji. Program może działać inaczej, a płatny może wymagać nowej licencji." : "") +
            "\n\nNajpierw go zamknij. Otworzy się czarne okno z postępem, a Windows może zapytać o zgodę.";
        if (a.Ryzyko == null) { if (Pytanie.Zadaj(this, "Porządki", "Zaktualizować: " + a.Nazwa + "?", tresc, "Aktualizuj", null)) UruchomAktualizacje(a); return; }
        bool punkt; if (!Pytanie.Zadaj(this, "Porządki", "Uwaga, aktualizujesz: " + a.Nazwa, tresc, "Aktualizuj", "Rozumiem i mimo to chcę zaktualizować", out punkt)) return;
        if (!punkt) { UruchomAktualizacje(a); return; }
        stanAkt.Text = "Tworzę punkt przywracania, to może potrwać minutę…"; Zglos(Aktual, Praca.Trwa, "Tworzę punkt przywracania…"); aktualizuj.Enabled = false;
        Watek(delegate { string b = PunktPrzywracania.Utworz(); Ui(delegate { aktualizuj.Enabled = Lista.SelectedItems.Count > 0; Zglos(Aktual, b == null ? Praca.Brak : Praca.Blad, "Nie udało się, powód jest na dole"); if (b == null) UruchomAktualizacje(a); else stanAkt.Text = b + " Dlatego niczego nie aktualizuję. Spróbuj ponownie albo odznacz punkt przywracania."; }); });
    }

    void UruchomAktualizacje(Aktualizacja a)
    {
        try
        {
            Process.Start(new ProcessStartInfo("cmd.exe", "/c winget upgrade --id " + a.Id + " --exact --source winget & echo. & pause"));
            stanAkt.Text = "Gdy czarne okno skończy, kliknij „Sprawdź aktualizacje”, żeby odświeżyć listę.";
        }
        catch (Exception e) { stanAkt.Text = "Nie udało się uruchomić aktualizacji: " + e.Message; }
    }

    // Odradzane pozycje są domyślnie schowane, żeby nikt ich nie zainstalował przez pomyłkę.
    void PokazAktualizacje() { PokazSterowniki(); PokazProgramy(); }

    void PokazProgramy()
    {
        int ukryte = 0; programy.SelectedItems.Clear(); programy.Items.Clear();
        foreach (Aktualizacja a in zProgramow)
        {
            if (a.Odradzana) { ukryte++; if (!odradzane.Checked) continue; }
            ListViewItem w = new ListViewItem(new string[] { a.Nazwa, a.Masz, a.Nowa, a.Uwagi }); w.Tag = a; w.ToolTipText = a.Nazwa + "\n" + (a.Ryzyko ?? a.Uwagi);
            if (a.Ryzyko != null) w.ForeColor = Color.Firebrick; else if (a.Pomijana) w.ForeColor = Color.Gray; programy.Items.Add(w);
        }
        if (zProgramow.Count > 0) zakladki.TabPages[1].Text = "Programy (" + (zProgramow.Count - ukryte) + ")";
        if (zakladki.SelectedIndex == 1) { odradzane.Text = "Pokaż też ryzykowne i pominięte (" + ukryte + ")"; odradzane.Visible = ukryte > 0; }
        aktualizuj.Enabled = Lista.SelectedItems.Count > 0; PrzyciskPomin();
    }

    void PrzyciskPomin()
    {
        Aktualizacja a = programy.SelectedItems.Count > 0 ? (Aktualizacja)programy.SelectedItems[0].Tag : null;
        pomin.Visible = zakladki.SelectedIndex == 1; pomin.Enabled = a != null && a.Id != ""; pomin.Text = a != null && a.Pomijana ? "Proponuj znowu" : "Nie proponuj tego";
    }

    void Pomin()
    {
        if (programy.SelectedItems.Count == 0) return; Aktualizacja a = (Aktualizacja)programy.SelectedItems[0].Tag; bool tak = !a.Pomijana;
        try { Powiazania.Pomijaj(a.Id, tak); Powiazania.OcenAktualizacje(zProgramow, global::Programy.Lista()); } catch (Exception e) { stanAkt.Text = "Nie udało się zapisać: " + e.Message; return; }
        PokazAktualizacje(); stanAkt.Text = a.Nazwa + (tak ? ": nie będę już proponować tej aktualizacji." : ": znowu będę proponować aktualizacje.");
    }

    void PokazSterowniki()
    {
        int ukryte = 0, dobre = 0; aktualizuj.Enabled = false; sterowniki.SelectedItems.Clear(); sterowniki.Items.Clear();
        foreach (Aktualizacja a in zWindows)
        {
            if (a.Odradzana) ukryte++; else dobre++;
            if (a.Odradzana && !odradzane.Checked) continue;
            ListViewItem w = new ListViewItem(new string[] { a.Skad, a.Nazwa, a.Masz, a.Nowa, a.Uwagi }); w.Tag = a;
            w.ToolTipText = a.Nazwa + (a.Uwagi != "" ? "\n" + a.Uwagi : "");
            if (a.Uwagi.StartsWith("NIE ")) w.ForeColor = Color.Firebrick; else if (a.Odradzana) w.ForeColor = Color.Gray;
            sterowniki.Items.Add(w);
        }
        odradzane.Text = "Pokaż też odradzane (" + ukryte + ")"; odradzane.Visible = ukryte > 0 && zakladki.SelectedIndex == 0;
        if (zWindows.Count > 0) zakladki.TabPages[0].Text = "Sterowniki i Windows (" + dobre + ")";
        aktualizuj.Enabled = Lista.SelectedItems.Count > 0;
    }

    void Sprawdz()
    {
        sprawdz.Enabled = false; zWindows = new List<Aktualizacja>(); zProgramow = new List<Aktualizacja>(); PokazAktualizacje();
        zakladki.TabPages[0].Text = "Sterowniki i Windows"; zakladki.TabPages[1].Text = "Programy"; aktualizuj.Enabled = false; stanAkt.Text = "Sprawdzam, to może potrwać minutę lub dwie…"; Zglos(Aktual, Praca.Trwa, "Szukam aktualizacji, do 2 minut…");
        int zostalo = 2, ile = 0, schowane = 0; string bledy = "";
        Action<Func<List<Aktualizacja>>, string> zrob = delegate(Func<List<Aktualizacja>> f, string nazwa)
        {
            Watek(delegate
            {
                List<Aktualizacja> l = null; string blad = null;
                try { l = f(); } catch (Exception e) { blad = nazwa + ": nie udało się sprawdzić (" + e.Message.Trim() + "). "; }
                Ui(delegate
                {
                    bledy += blad;
                    if (l != null && nazwa == "Programy")
                    {
                        zProgramow = l; PokazAktualizacje(); foreach (Aktualizacja a in l) if (!a.Odradzana) ile++; else schowane++;
                        if (l.Count == 0) zakladki.TabPages[1].Text = "Programy (0)";
                    }
                    else if (l != null)
                    {
                        zWindows = l; PokazAktualizacje(); foreach (Aktualizacja a in l) if (!a.Odradzana) ile++;
                        if (l.Count == 0) zakladki.TabPages[0].Text = "Sterowniki i Windows (0)";
                    }
                    if (--zostalo > 0) return;
                    sprawdz.Enabled = true; Zglos(Aktual, bledy != "" ? Praca.Blad : Praca.Gotowe, bledy != "" ? "Nie wszystko udało się sprawdzić" : ile > 0 ? "Gotowe, znalezione: " + ile : "Gotowe");
                    stanAkt.Text = bledy + (ile > 0 ? "Znalezione: " + ile + ". Wybierz pozycję i kliknij „Aktualizuj wybrane”."
                        : bledy == "" && schowane == 0 ? "Wszystko aktualne." : "") + (schowane > 0 ? " Ryzykowne i pominięte programy, których nie proponuję: " + schowane + "." : "");
                });
            });
        };
        zrob(Aktualizacje.Windows, "Windows Update"); zrob(Aktualizacje.Programy, "Programy");
    }
}
