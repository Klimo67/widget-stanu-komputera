// Zakładka „Uszkodzone pliki”: szuka zdjęć, muzyki, filmów i dokumentów, którym brakuje zawartości, i pozwala je obejrzeć.
// Sama niczego nie usuwa. Zaznaczone pliki trafiają do Kosza dopiero po potwierdzeniu.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

class Uszkodzony { public string Sciezka, Opis, Kopia; public long Bajty; public DateTime Zmiana; public bool Pewny;
    public bool Stracony { get { return Bajty == 0 || Opis.StartsWith("w środku są same zera"); } } // nie ma w nim już nic do uratowania
}

static class Badanie
{
    const int Klaster = 4096; const long Limit = 64L << 20; // większe pliki sprawdzam tylko w wybranych miejscach
    public static readonly HashSet<string> Zdjecia = Zbior("jpg jpeg jpe png gif bmp tif tiff webp heic heif cr2 nef arw dng");
    static readonly HashSet<string> Inne = Zbior("mp3 m4a flac ogg wma wav mp4 mov m4v 3gp mkv avi wmv pdf docx xlsx pptx docm xlsm odt ods odp doc xls ppt epub zip rar 7z");
    static HashSet<string> Zbior(string s) { return new HashSet<string>(s.Split(' ')); }
    public static string Koncowka(string p) { return Path.GetExtension(p).TrimStart('.').ToLowerInvariant(); }
    public static bool Znam(string k) { return Zdjecia.Contains(k) || Inne.Contains(k); }

    static bool Ma(byte[] b, int n, int p, string s) { if (p < 0 || p + s.Length > n) return false; for (int i = 0; i < s.Length; i++) if (b[p + i] != (byte)s[i]) return false; return true; }
    static int Ostatni(byte[] b, int n, string s, int najdalej) { for (int i = n - s.Length; i >= Math.Max(0, najdalej); i--) if (Ma(b, n, i, s)) return i; return -1; }
    static bool Zera(byte[] b, int od, int ile) { for (int i = od; i < od + ile; i++) if (b[i] != 0) return false; return true; }
    static long Duza(byte[] b, int p) { return ((long)b[p] << 24) | ((long)b[p + 1] << 16) | ((long)b[p + 2] << 8) | b[p + 3]; }

    // Rodzaj pliku po jego początku, bo końcówka nazwy bywa inna niż zawartość (np. zdjęcie WebP zapisane jako .jpg).
    static string Rodzaj(byte[] b, int n)
    {
        if (Ma(b, n, 0, "\u00FF\u00D8\u00FF")) return "jpg"; if (Ma(b, n, 0, "\u0089PNG")) return "png"; if (Ma(b, n, 0, "GIF8")) return "gif"; if (Ma(b, n, 0, "BM")) return "bmp";
        if (Ma(b, n, 0, "RIFF")) return Ma(b, n, 8, "WEBP") ? "webp" : "riff"; if (Ma(b, n, 0, "II") || Ma(b, n, 0, "MM")) return "tif";
        if (Ma(b, n, 0, "PK")) return "zip"; if (Ma(b, n, 0, "\u00D0\u00CF\u0011\u00E0")) return "ole"; if (Ma(b, n, 0, "ID3")) return "mp3";
        if (Ma(b, n, 0, "\u001A\u0045\u00DF\u00A3")) return "mkv"; if (Ma(b, n, 0, "fLaC")) return "flac"; if (Ma(b, n, 0, "OggS")) return "ogg";
        if (Ma(b, n, 0, "\u0030\u0026\u00B2\u0075")) return "asf"; if (Ma(b, n, 0, "Rar!")) return "rar"; if (Ma(b, n, 0, "7z")) return "7z"; if (Ma(b, n, 0, "8BPS")) return "psd";
        foreach (string a in new string[] { "ftyp", "moov", "mdat", "free", "skip", "wide", "pnot" }) if (Ma(b, n, 4, a)) return "mp4";
        for (int i = 0; i < Math.Min(n - 4, 1024); i++) if (Ma(b, n, i, "%PDF")) return "pdf";
        if (n > 1 && b[0] == 0xFF && (b[1] & 0xE0) == 0xE0) return "mp3"; return "";
    }

    // Gdzie kończy się obraz; -1, gdy brakuje końca, -2, gdy nie da się go prześledzić.
    static int KoniecJpg(byte[] b, int n)
    {
        int i = 2;
        while (i + 4 <= n)
        {
            if (b[i] != 0xFF) return -2; byte m = b[i + 1]; if (m == 0xFF) { i++; continue; }
            if (m == 0x01 || m >= 0xD0 && m <= 0xD7) { i += 2; continue; }
            int dl = b[i + 2] << 8 | b[i + 3]; i += 2 + dl;
            if (m == 0xDA) { for (; i + 1 < n; i++) if (b[i] == 0xFF && b[i + 1] == 0xD9) return i + 2; return -1; }
        }
        return -1;
    }

    // Niektóre aparaty nie zapisują znacznika końca (np. panoramy Samsunga), więc rozstrzyga sam obraz:
    // brakującą część Windows wypełnia jednolitą szarością, zaczynając od prawego dolnego rogu.
    static string BrakDolu(byte[] b, int n, out bool pewny)
    {
        pewny = true; const string Opis = "ucięty, brakuje dolnej części zdjęcia";
        try
        {
            using (MemoryStream s = new MemoryStream(b, 0, n)) using (Bitmap m = new Bitmap(s))
            {
                for (int y = Math.Max(0, m.Height - 6); y < m.Height; y++) for (int x = Math.Max(0, m.Width - 6); x < m.Width; x++)
                    { Color c = m.GetPixel(x, y); if (Math.Abs(c.R - 128) > 2 || Math.Abs(c.G - 128) > 2 || Math.Abs(c.B - 128) > 2) return null; }
                return Opis;
            }
        }
        catch { pewny = false; return "nie da się wyświetlić zdjęcia"; }
    }

    static int KoniecPng(byte[] b, int n)
    {
        long i = 8; while (i + 12 <= n) { bool k = Ma(b, n, (int)i + 4, "IEND"); if (Duza(b, (int)i + 4) == 0) return -2; i += 12 + Duza(b, (int)i); if (k) return (int)Math.Min(i, n); } return -1;
    }

    // Film składa się z bloków z podanym rozmiarem. Bez bloku „moov” żaden program go nie otworzy.
    static string Film(FileStream f, long dl, byte[] g, out bool pewny)
    {
        pewny = true; bool spis = false; long i = 0; byte[] x = new byte[16];
        for (int k = 0; k < 100000 && i + 8 <= dl; k++)
        {
            f.Position = i; if (Czytaj(f, x, 16) < 8) break; long r = Duza(x, 0); string t = Encoding.ASCII.GetString(x, 4, 4);
            if (r == 1) r = Duza(x, 8) << 32 | Duza(x, 12); else if (r == 0) r = dl - i;
            if (t == "moov" || t == "meta") spis = true;
            if (r < 8) { if (spis) return null; pewny = false; return "zepsuta budowa pliku, może się nie otworzyć"; }
            if (i + r > dl && (t == "mdat" || t == "moov")) return "ucięty, brakuje końca";
            i += r;
        }
        return spis ? null : "brakuje spisu treści filmu, raczej się nie otworzy";
    }

    static int Czytaj(Stream f, byte[] b, int ile) { int n = 0, r; while (n < ile && (r = f.Read(b, n, ile - n)) > 0) n += r; return n; }

    // Suma wymazanych kawałków w [od, koniec). Dysk gubi dane całymi kawałkami po 4 KB, więc liczę tylko zera,
    // które zaczynają się i kończą na takiej granicy. Zwykłe zera w zdrowych plikach wypadają gdzie indziej.
    static long Dziury(byte[] b, int n, int od, int koniec)
    {
        long suma = 0; int i = 0;
        while (i + Klaster <= n)
        {
            if (!Zera(b, i, Klaster)) { i += Klaster; continue; }
            int s = i; while (i + Klaster <= n && Zera(b, i, Klaster)) i += Klaster;
            int e = i; if (n - i < Klaster && Zera(b, i, n - i)) e = n;
            int przed = 0, po = 0; while (s - przed > 0 && przed <= 16 && b[s - przed - 1] == 0) przed++; while (e + po < n && po <= 16 && b[e + po] == 0) po++;
            if (przed <= 16 && po <= 16 && s >= od && s < koniec) suma += e - s;
        }
        return suma;
    }

    // Ile bajtów na samym końcu pliku to zera. Liczę każdy bajt, bo dziura nie musi zaczynać się na granicy 4 KB.
    static int PustyKoniec(byte[] b, int n) { int i = n; while (i > 0 && b[i - 1] == 0) i--; return n - i; }

    // Znacznik końca PDF bywa też na początku pliku (PDF do szybkiego podglądu w internecie), z zerem zamiast miejsca spisu treści.
    // Jeśli za nim są już tylko zera, prawdziwy koniec dokumentu przepadł.
    static bool FalszywyKoniecPdf(byte[] b, int kon)
    {
        int i = Ostatni(b, kon, "startxref", Math.Max(0, kon - 200)); if (i < 0) return true;
        for (i += 9; i < kon; i++) if (b[i] > 32) return b[i] == (byte)'0'; return true;
    }

    static string Procent(long ile, long z) { double p = 100.0 * ile / z; return p < 1 ? "wymazany mały kawałek (" + Math.Max(1, ile / 1024) + " KB)" : "wymazane " + Math.Round(p) + "% zawartości"; }

    // Zwraca opis uszkodzenia albo null, gdy plik wygląda dobrze. Pewny = false oznacza, że plik może się mimo to otwierać.
    public static string Zbadaj(string p, long dl, ref byte[] b, out bool pewny)
    {
        pewny = true; if (dl == 0) return "pusty plik, ma 0 bajtów";
        string k = Koncowka(p);
        using (FileStream f = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 4096, FileOptions.SequentialScan))
        {
            bool caly = dl <= Limit; int n = caly ? (int)dl : 65536; if (b.Length < n) b = new byte[Math.Max(n, 1 << 20)];
            n = Czytaj(f, b, n); if (n == 0) return null;
            string r = Rodzaj(b, n);
            if (!caly)
            {
                int puste = 0; byte[] x = new byte[65536]; const int Prob = 32;
                for (int i = 0; i < Prob; i++) { f.Position = (dl - x.Length) / (Prob - 1) * i / Klaster * Klaster; int m = Czytaj(f, x, x.Length); if (m > 0 && Zera(x, 0, m)) puste++; }
                if (puste == Prob) return "w środku są same zera, treści już nie ma";
                if (r == "" && Zera(b, 0, 16)) return "wymazany początek pliku";
                string fi = r == "mp4" ? Film(f, dl, b, out pewny) : null; if (fi != null) return fi;
                if (puste > 0 && r != "riff" && r != "tif" && r != "ole" && r != "bmp" && r != "psd") { pewny = false; return "ma w środku puste miejsca"; }
                return null;
            }
            if (Zera(b, 0, n)) return "w środku są same zera, treści już nie ma";
            if (r == "")
            {
                if (n >= 16 && Zera(b, 0, 16) && k != "mp3") return "wymazany początek pliku";
                if (k == "mp3") { long d = Dziury(b, n, 0, n); if (d > 0) return Procent(d, n); return null; }
                if (k == "doc" || k == "xls" || k == "ppt") return null; // bywają zwykłym tekstem
                pewny = false; return "zawartość nie pasuje do rodzaju pliku";
            }
            int od = 0, kon = n; string brak = null;
            if (r == "jpg") { kon = KoniecJpg(b, n); if (kon == -1) brak = BrakDolu(b, n, out pewny); else if (kon == -2) { brak = "zepsuta budowa zdjęcia"; pewny = false; } }
            else if (r == "png") { kon = KoniecPng(b, n); if (kon < 0) brak = "ucięty, brakuje części obrazu"; }
            else if (r == "webp") { long w = b[4] | (long)b[5] << 8 | (long)b[6] << 16 | (long)b[7] << 24; if (w + 8 > n + 1) brak = "ucięty, brakuje części obrazu"; }
            else if (r == "pdf") { kon = Ostatni(b, n, "%%EOF", 0); if (kon < 0) { brak = "brakuje końca dokumentu"; pewny = false; } }
            else if (r == "zip") { if (Ostatni(b, n, "PK\u0005\u0006", n - 66000) < 0) brak = "ucięty albo zepsuty, brakuje spisu zawartości"; }
            else if (r == "mp3" && Ma(b, n, 0, "ID3") && n > 10) od = 10 + ((b[6] & 127) << 21 | (b[7] & 127) << 14 | (b[8] & 127) << 7 | b[9] & 127); // opis utworu może mieć zapas z zer
            else if (r == "mp4") brak = Film(f, dl, b, out pewny);
            int pusty = PustyKoniec(b, n); bool duzo = pusty >= Klaster && pusty >= n / 10;
            if (r == "pdf" && kon >= 0 && pusty >= Klaster)
            {
                if (FalszywyKoniecPdf(b, kon)) { pewny = true; return Procent(pusty, n); }
                if (pusty >= 65536 && pusty >= n / 4) { pewny = false; return "końcówka pliku jest pusta (" + Math.Round(100.0 * pusty / n) + "%)"; }
            }
            if (duzo && (kon < 0 && r != "png" || r == "mp3")) { pewny = true; return Procent(pusty, n); } // brak znacznika końca i dużo zer
            if (kon < 0) kon = n;
            if (r != "riff" && r != "tif" && r != "ole" && r != "bmp" && r != "psd") { long d = Dziury(b, n, od, kon); if (d > 0) { pewny = true; return Procent(d, n); } }
            return brak;
        }
    }
}

// Pliki, które użytkownik uznał za dobre. Ścieżka i rozmiar, więc zmieniony plik znów będzie sprawdzany.
static class DobrePliki
{
    static string Plik { get { return Path.Combine(Application.StartupPath, "dobre-pliki.txt"); } }
    static string Wpis(string p, long b) { return b + "|" + p; }
    public static HashSet<string> Wczytaj() { try { if (File.Exists(Plik)) return new HashSet<string>(File.ReadAllLines(Plik, Encoding.UTF8), StringComparer.OrdinalIgnoreCase); } catch { } return new HashSet<string>(); }
    public static bool Ma(HashSet<string> h, string p, long b) { return h.Contains(Wpis(p, b)); }
    public static void Dopisz(Uszkodzony u) { File.AppendAllText(Plik, Wpis(u.Sciezka, u.Bajty) + "\r\n", Encoding.UTF8); }
}

class SzukanieUszkodzonych
{
    readonly HashSet<string> dobre = DobrePliki.Wczytaj(); public int Ukryte;
    public volatile bool Stop; public int Plikow, Pominiete; public long Bajty; public Action<Uszkodzony> Znalazl;
    readonly Dictionary<string, string> zdrowe = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    // Foldery Windows, programów i gier: tam są pliki nietypowe i nie są to pliki użytkownika.
    static readonly HashSet<string> Omijaj = new HashSet<string>(new string[] { "Windows", "Program Files", "Program Files (x86)", "ProgramData", "AppData", "$Recycle.Bin", "System Volume Information", "Recovery",
        "steamapps", "SteamLibrary", "Epic Games", "GOG Games", "XboxGames", "Riot Games", "WindowsApps", "node_modules", ".git" }, StringComparer.OrdinalIgnoreCase);
    static string Klucz(string p, long b) { return Path.GetFileName(p) + "|" + b; }

    public void Szukaj(List<string> foldery)
    {
        byte[] b = new byte[1 << 20]; HashSet<string> byly = new HashSet<string>(StringComparer.OrdinalIgnoreCase); Stack<string> s = new Stack<string>();
        for (int i = foldery.Count - 1; i >= 0; i--) s.Push(foldery[i]);
        while (s.Count > 0 && !Stop)
        {
            string d = s.Pop(); if (!byly.Add(d.TrimEnd('\\'))) continue; FileSystemInfo[] l;
            try { l = new DirectoryInfo(d).GetFileSystemInfos(); } catch { continue; }
            foreach (FileSystemInfo x in l)
            {
                if (Stop) return;
                DirectoryInfo pod = x as DirectoryInfo;
                if (pod != null) { if ((x.Attributes & (FileAttributes.ReparsePoint | FileAttributes.System | FileAttributes.Hidden)) == 0 && !Omijaj.Contains(x.Name) && !x.Name.StartsWith(".")) s.Push(x.FullName); continue; }
                if (x.Name.StartsWith("~$") || x.Name.StartsWith("._") || !Badanie.Znam(Badanie.Koncowka(x.Name))) continue;
                if (((int)x.Attributes & (0x400000 | 0x1000)) != 0) { Pominiete++; continue; } // plik tylko w chmurze, czytanie by go pobrało
                Jeden((FileInfo)x, ref b);
            }
        }
    }

    void Jeden(FileInfo x, ref byte[] b)
    {
        string opis; bool pewny = true;
        try { opis = Badanie.Zbadaj(x.FullName, x.Length, ref b, out pewny); }
        catch (IOException e)
        {
            int nr = e.HResult & 0xFFFF; if (nr != 23 && nr != 1117 && nr != 1392) { Pominiete++; return; } // zwykle otwarty w innym programie
            opis = "dysk nie potrafi go odczytać";
        }
        catch { Pominiete++; return; }
        Plikow++; Interlocked.Add(ref Bajty, x.Length);
        if (opis == null) { zdrowe[Klucz(x.FullName, x.Length)] = x.FullName; return; }
        if (DobrePliki.Ma(dobre, x.FullName, x.Length)) { Ukryte++; return; }
        Uszkodzony u = new Uszkodzony(); u.Sciezka = x.FullName; u.Bajty = x.Length; u.Zmiana = x.LastWriteTime; u.Opis = opis; u.Pewny = pewny; Znalazl(u);
    }

    // Ten sam plik w innym folderze: taka sama nazwa i rozmiar, a zawartość wygląda dobrze.
    public string Kopia(Uszkodzony u) { string s; return u.Bajty > 0 && zdrowe.TryGetValue(Klucz(u.Sciezka, u.Bajty), out s) ? s : null; }
}

class PanelUszkodzone : Zakladka
{
    readonly ComboBox gdzie = new ComboBox(); readonly ListView lista = new ListView(); readonly PictureBox obraz = new PictureBox(); readonly Label opis = new Label(), stan = new Label();
    readonly Button szukaj, otworz, pokaz, dobry, stracone, kosz; readonly System.Windows.Forms.Timer zegar = new System.Windows.Forms.Timer();
    SzukanieUszkodzonych praca; string wlasny; int nrPodgladu, poprzedni; bool zbiorczo;

    public PanelUszkodzone()
    {
        FlowLayoutPanel p = new FlowLayoutPanel(); p.FlowDirection = FlowDirection.TopDown; p.WrapContents = false; p.AutoSize = true; p.AutoSizeMode = AutoSizeMode.GrowAndShrink; p.Location = new Point((int)(8 * sk), (int)(6 * sk));
        Label n = new Label(); n.AutoSize = true; n.MaximumSize = new Size((int)(780 * sk), 0); n.Margin = new Padding(3, 3, 3, 6);
        n.Text = "Szuka zdjęć, muzyki, filmów i dokumentów, w których brakuje zawartości. Najpierw obejrzyj, potem zdecyduj."; p.Controls.Add(n);
        FlowLayoutPanel g1 = Rzad(); Label a = new Label(); a.Text = "Gdzie:"; a.AutoSize = true; a.Anchor = AnchorStyles.Left;
        gdzie.DropDownStyle = ComboBoxStyle.DropDownList; gdzie.Width = (int)(330 * sk); gdzie.Anchor = AnchorStyles.Left; gdzie.Items.Add("Pulpit, Dokumenty, Obrazy, Muzyka, Wideo, Pobrane");
        foreach (string d in Sprzet.Dyski) gdzie.Items.Add("Cały dysk " + d + ":"); gdzie.Items.Add("Wybierz folder…"); gdzie.SelectedIndex = 0; gdzie.SelectedIndexChanged += delegate { Wybor(); };
        szukaj = Guzik("Szukaj"); szukaj.Click += delegate { if (praca != null) praca.Stop = true; else Szukaj(); };
        g1.Controls.Add(a); g1.Controls.Add(gdzie); g1.Controls.Add(szukaj); p.Controls.Add(g1);

        FlowLayoutPanel g2 = Rzad(); lista.View = View.Details; lista.CheckBoxes = true; lista.FullRowSelect = true; lista.HideSelection = false; lista.MultiSelect = false; lista.ShowItemToolTips = true;
        lista.HeaderStyle = ColumnHeaderStyle.Nonclickable; lista.Size = new Size((int)(525 * sk), (int)(385 * sk));
        lista.Columns.Add("Plik", (int)(190 * sk)); lista.Columns.Add("Co jest nie tak", (int)(238 * sk)); lista.Columns.Add("Rozmiar", (int)(72 * sk), HorizontalAlignment.Right);
        lista.SelectedIndexChanged += delegate { Podglad(); Przyciski(); }; lista.ItemChecked += delegate { if (!zbiorczo) Przyciski(); }; lista.DoubleClick += delegate { Otworz(); }; g2.Controls.Add(lista);
        FlowLayoutPanel bok = Rzad(); bok.FlowDirection = FlowDirection.TopDown; bok.Margin = new Padding(6, 0, 0, 0);
        obraz.Size = new Size((int)(245 * sk), (int)(200 * sk)); obraz.SizeMode = PictureBoxSizeMode.CenterImage; obraz.BorderStyle = BorderStyle.FixedSingle; bok.Controls.Add(obraz);
        opis.Size = new Size((int)(245 * sk), (int)(177 * sk)); opis.UseMnemonic = false; opis.AutoEllipsis = true; bok.Controls.Add(opis); g2.Controls.Add(bok); p.Controls.Add(g2);

        FlowLayoutPanel g3 = Rzad(); otworz = Guzik("Otwórz"); otworz.Click += delegate { Otworz(); }; pokaz = Guzik("Pokaż w folderze"); pokaz.Click += delegate { Uszkodzony u = Wybrany(); if (u != null) Uruchom("explorer.exe", "/select,\"" + u.Sciezka + "\""); };
        dobry = Guzik("Jest dobry, nie pokazuj"); dobry.Click += delegate { Uszkodzony u = Wybrany(); if (u == null) return; try { DobrePliki.Dopisz(u); lista.Items.Remove(lista.SelectedItems[0]); stan.Text = Path.GetFileName(u.Sciezka) + ": więcej go nie pokażę."; } catch (Exception e) { stan.Text = "Nie udało się zapamiętać: " + e.Message; } Podglad(); Przyciski(); };
        stracone = Guzik("Zaznacz puste"); stracone.Click += delegate { zbiorczo = true; foreach (ListViewItem w in lista.Items) if (((Uszkodzony)w.Tag).Stracony) w.Checked = true; zbiorczo = false; Przyciski(); };
        kosz = Guzik("Przenieś zaznaczone do Kosza"); kosz.Click += delegate { Wyrzuc(); };
        g3.Controls.Add(otworz); g3.Controls.Add(pokaz); g3.Controls.Add(dobry); g3.Controls.Add(stracone); g3.Controls.Add(kosz); p.Controls.Add(g3);
        stan.AutoSize = true; stan.MaximumSize = new Size((int)(780 * sk), 0); stan.Margin = new Padding(3, 4, 3, 3); stan.UseMnemonic = false; stan.Text = "Kliknij „Szukaj”. Samo szukanie niczego nie zmienia."; p.Controls.Add(stan);
        Controls.Add(p); Podglad(); Przyciski();
        zegar.Interval = 400; zegar.Tick += delegate { if (praca != null) stan.Text = "Szukam… sprawdzone pliki: " + praca.Plikow + " (" + Smieci.Rozmiar(Interlocked.Read(ref praca.Bajty)) + "), znalezione: " + lista.Items.Count; };
    }

    static Button Guzik(string s) { Button b = new Button(); b.Text = s; b.AutoSize = true; b.Padding = new Padding(8, 2, 8, 2); return b; }
    static FlowLayoutPanel Rzad() { FlowLayoutPanel g = new FlowLayoutPanel(); g.AutoSize = true; g.AutoSizeMode = AutoSizeMode.GrowAndShrink; g.WrapContents = false; g.Margin = new Padding(0, 3, 0, 0); return g; }
    void Uruchom(string s, string o) { try { Process.Start(s, o); } catch (Exception e) { stan.Text = "Nie udało się otworzyć: " + e.Message; } }
    Uszkodzony Wybrany() { return lista.SelectedItems.Count == 0 ? null : (Uszkodzony)lista.SelectedItems[0].Tag; }
    void Otworz() { Uszkodzony u = Wybrany(); if (u != null) Uruchom(u.Sciezka, ""); }
    void Ui(MethodInvoker f) { try { if (!IsDisposed) BeginInvoke(f); } catch { } }
    protected override void Dispose(bool d) { if (d) { if (praca != null) praca.Stop = true; zegar.Dispose(); if (obraz.Image != null) obraz.Image.Dispose(); } base.Dispose(d); }

    void Przyciski()
    {
        bool trwa = praca != null; szukaj.Text = trwa ? "Zatrzymaj" : "Szukaj"; gdzie.Enabled = !trwa; otworz.Enabled = pokaz.Enabled = Wybrany() != null; dobry.Enabled = !trwa && Wybrany() != null;
        int n = lista.CheckedItems.Count; bool sa = false; foreach (ListViewItem w in lista.Items) if (((Uszkodzony)w.Tag).Stracony) { sa = true; break; } stracone.Enabled = !trwa && sa; kosz.Enabled = !trwa && n > 0;
    }

    void Wybor()
    {
        if (gdzie.SelectedIndex != gdzie.Items.Count - 1) { poprzedni = gdzie.SelectedIndex; return; }
        using (FolderBrowserDialog o = new FolderBrowserDialog())
        {
            o.Description = "Który folder sprawdzić?"; o.ShowNewFolderButton = false;
            if (o.ShowDialog(this) != DialogResult.OK) { gdzie.SelectedIndex = poprzedni; return; }
            if (wlasny != null) gdzie.Items.RemoveAt(gdzie.Items.Count - 2);
            wlasny = o.SelectedPath; gdzie.Items.Insert(gdzie.Items.Count - 1, wlasny); gdzie.SelectedIndex = gdzie.Items.Count - 2;
        }
    }

    List<string> Foldery()
    {
        List<string> l = new List<string>(); int i = gdzie.SelectedIndex;
        if (i > 0) { l.Add(i <= Sprzet.Dyski.Count ? Sprzet.Dyski[i - 1] + ":\\" : wlasny); return l; }
        foreach (Environment.SpecialFolder f in new Environment.SpecialFolder[] { Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.MyDocuments, Environment.SpecialFolder.MyPictures, Environment.SpecialFolder.MyMusic, Environment.SpecialFolder.MyVideos })
        { string s = Environment.GetFolderPath(f); if (s != "") l.Add(s); }
        l.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads")); return l;
    }

    void Szukaj()
    {
        List<string> f = Foldery(); SzukanieUszkodzonych s = praca = new SzukanieUszkodzonych(); lista.Items.Clear(); Podglad(); Przyciski(); stan.Text = "Szukam…"; Zglos(Praca.Trwa, "Szukam, to może długo potrwać…"); zegar.Start();
        s.Znalazl = delegate(Uszkodzony u) { Ui(delegate { if (praca == s) Dodaj(u); }); };
        Thread t = new Thread((ThreadStart)delegate { string blad = null; try { s.Szukaj(f); } catch (Exception e) { blad = e.Message; } Ui(delegate { Koniec(s, blad); }); });
        t.IsBackground = true; t.Priority = ThreadPriority.BelowNormal; t.Start();
    }

    void Dodaj(Uszkodzony u)
    {
        ListViewItem w = new ListViewItem(new string[] { Path.GetFileName(u.Sciezka), (u.Pewny ? "" : "do sprawdzenia: ") + u.Opis, u.Bajty < 1048576 ? (u.Bajty + 1023) / 1024 + " KB" : Smieci.Rozmiar(u.Bajty) });
        w.Tag = u; w.ToolTipText = u.Sciezka + "\n" + u.Opis; lista.Items.Add(w);
    }

    void Koniec(SzukanieUszkodzonych s, string blad)
    {
        if (praca != s) return; praca = null; zegar.Stop(); int kopie = 0;
        foreach (ListViewItem w in lista.Items) { Uszkodzony u = (Uszkodzony)w.Tag; u.Kopia = s.Kopia(u); if (u.Kopia != null) { kopie++; w.ToolTipText += "\nDobra kopia: " + u.Kopia; } }
        stan.Text = (blad != null ? "Przerwane: " + blad + " " : s.Stop ? "Zatrzymane. " : "") + "Sprawdzone pliki: " + s.Plikow + " (" + Smieci.Rozmiar(s.Bajty) + "), znalezione: " + lista.Items.Count + "." +
            (kopie > 0 ? " Mają dobrą kopię gdzie indziej: " + kopie + "." : "") + (s.Ukryte > 0 ? " Ukryte, bo uznałeś je za dobre: " + s.Ukryte + "." : "") + (s.Pominiete > 0 ? " Pominięte (zajęte albo tylko w chmurze): " + s.Pominiete + "." : "") + (lista.Items.Count > 0 ? " Kliknij plik, żeby go obejrzeć." : "");
        Podglad(); Przyciski(); Zglos(blad != null ? Praca.Blad : Praca.Gotowe, blad != null ? "Przerwane, powód jest na dole" : (s.Stop ? "Zatrzymane" : "Gotowe") + ", znalezione: " + lista.Items.Count);
    }

    void Podglad()
    {
        int nr = ++nrPodgladu; Uszkodzony u = Wybrany(); Image stary = obraz.Image; obraz.Image = null; if (stary != null) stary.Dispose();
        if (u == null) { opis.Text = lista.Items.Count > 0 ? "Kliknij plik na liście, żeby zobaczyć podgląd." : ""; return; }
        string t = u.Opis.Substring(0, 1).ToUpper() + u.Opis.Substring(1) + "." + (u.Kopia != null ? "\nDobra kopia: " + Path.GetDirectoryName(u.Kopia) : "") + "\nZmieniony " + u.Zmiana.ToString("yyyy-MM-dd") + "\n" + Path.GetDirectoryName(u.Sciezka);
        if (!Badanie.Zdjecia.Contains(Badanie.Koncowka(u.Sciezka))) { opis.Text = t; return; }
        opis.Text = t; Size z = obraz.ClientSize;
        Thread w = new Thread((ThreadStart)delegate
        {
            Bitmap m = null; try { m = Miniatura(u.Sciezka, z); } catch { }
            Ui(delegate { if (nr != nrPodgladu) { if (m != null) m.Dispose(); return; } if (m != null) { obraz.Image = m; if (!u.Stracony && u.Kopia == null) opis.Text = "Częściowo widoczne, lepiej zostaw. " + t; } else opis.Text = "Obrazu nie da się pokazać. " + t; });
        });
        w.IsBackground = true; w.Start();
    }

    // Uszkodzone zdjęcie zwykle da się pokazać do miejsca, w którym brakuje danych.
    static Bitmap Miniatura(string p, Size z)
    {
        if (new FileInfo(p).Length > 100L << 20) return null;
        using (MemoryStream s = new MemoryStream(File.ReadAllBytes(p))) using (Image i = Image.FromStream(s, false, false))
        {
            double k = Math.Min(1, Math.Min((double)z.Width / i.Width, (double)z.Height / i.Height)); Bitmap b = new Bitmap(Math.Max(1, (int)(i.Width * k)), Math.Max(1, (int)(i.Height * k)));
            using (Graphics g = Graphics.FromImage(b)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; g.DrawImage(i, 0, 0, b.Width, b.Height); }
            return b;
        }
    }

    void Wyrzuc()
    {
        List<ListViewItem> l = new List<ListViewItem>(); string s = ""; int kopie = 0;
        foreach (ListViewItem w in lista.CheckedItems) { Uszkodzony u = (Uszkodzony)w.Tag; l.Add(w); if (u.Kopia != null) kopie++; if (l.Count <= 12) s += "\n• " + u.Sciezka; }
        if (l.Count > 12) s += "\n• i jeszcze " + (l.Count - 12);
        if (l.Count == 0) return; int zywe = 0; foreach (ListViewItem w in l) { Uszkodzony u = (Uszkodzony)w.Tag; if (!u.Stracony && u.Kopia == null) zywe++; }
        if (!Pytanie.Zadaj(this, "Uszkodzone pliki", zywe > 0 ? "Uwaga, w części plików coś jeszcze jest" : "Przenieść do Kosza? Pliki: " + l.Count, (zywe > 0 ? "Pliki, które mogą się częściowo otwierać i nie mają dobrej kopii: " + zywe + " z " + l.Count + ".\n\n" : "") + s.Trim() + "\n\n" +
            (kopie < l.Count ? "Bez dobrej kopii: " + (l.Count - kopie) + ". Może masz je jeszcze na telefonie, pendrivie albo w chmurze?" : "Wszystkie mają dobrą kopię gdzie indziej.") + " Dopóki nie opróżnisz Kosza, możesz je przywrócić.",
            "Przenieś do Kosza", zywe > 0 ? "Obejrzałem te pliki i nie są mi potrzebne" : null)) return;
        int ok = 0, zle = 0, inne = 0; Cursor = Cursors.WaitCursor;
        foreach (ListViewItem w in l)
        {
            Uszkodzony u = (Uszkodzony)w.Tag; FileInfo f = new FileInfo(u.Sciezka);
            if (!f.Exists) { lista.Items.Remove(w); continue; }
            if (f.Length != u.Bajty || f.LastWriteTime != u.Zmiana) { inne++; continue; } // ktoś go w międzyczasie zmienił albo naprawił
            if (Programy.DoKosza(TopLevelControl.Handle, u.Sciezka)) { ok++; lista.Items.Remove(w); } else zle++;
        }
        Cursor = Cursors.Default; Podglad(); Przyciski();
        stan.Text = "Przeniesione do Kosza: " + ok + "." + (zle > 0 ? " Nie udało się: " + zle + "." : "") + (inne > 0 ? " Zmienione od czasu szukania, więc zostały: " + inne + "." : "");
    }
}
