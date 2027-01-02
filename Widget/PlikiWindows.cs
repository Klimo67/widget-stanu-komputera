// Zakładka „Pliki Windows”: uruchamia narzędzia wbudowane w Windows (sfc i DISM) i pokazuje wynik prostymi słowami.
// Praca idzie w osobnym procesie ze zgodą administratora i nie kończy się po zamknięciu okna „Porządki”.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

static class NaprawaWindows
{
    public enum Wynik { Brak, Dobrze, Naprawione, Czesc, Opis, Restart, Zajete, Blad, BrakZgody, Przerwane, Pobieranie, Uszkodzone }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr LoadLibraryEx(string f, IntPtr h, uint flagi);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int FormatMessage(uint f, IntPtr h, uint id, uint jezyk, StringBuilder b, int n, IntPtr a);
    [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint f);

    public static string Sfc = Path.Combine(Environment.SystemDirectory, "sfc.exe"), Dism = Path.Combine(Environment.SystemDirectory, "dism.exe"),
        Log = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), @"Logs\CBS\CBS.log"); // test podmienia
    public static Func<string, ProcessStartInfo> Pomocnik = delegate(string opcje) { ProcessStartInfo s = new ProcessStartInfo(Application.ExecutablePath, opcje); s.Verb = "runas"; s.UseShellExecute = true; return s; };

    // ---------- stan, który przeżywa zamknięcie okna ----------
    public static volatile bool Trwa; public static string Tryb = "", Byl = ""; public static List<string> Pliki = new List<string>(); // Tryb: sprawdz, napraw albo dokladnie
    public static bool Dokladnie { get { return Tryb == "dokladnie"; } } static bool BylaDokladna { get { return Byl == "dokladnie"; } }
    public static int Etap, Procent; public static Wynik Ostatni; public static string Kod = "";
    public static event MethodInvoker Zmiana, Koniec; // wywoływane z wątku w tle

    public static void Zacznij(string tryb)
    {
        if (Trwa) return; Wynik stary = Ostatni; string staryKod = Kod; List<string> nowe = new List<string>(); Trwa = true; Tryb = tryb; Etap = Dokladnie ? 1 : 2; Procent = 0; Ostatni = Wynik.Brak; Kod = ""; Powiadom(Zmiana);
        Thread t = new Thread((ThreadStart)delegate
        {
            Wynik w; try { w = Czekaj(tryb, nowe); } catch (Exception e) { System.ComponentModel.Win32Exception x = e as System.ComponentModel.Win32Exception; if (x != null && x.NativeErrorCode == 1223) w = Wynik.BrakZgody; else { Kod = e.Message; w = Wynik.Blad; } } // 1223: w oknie zgody kliknięto „Nie”
            bool odmowa = w == Wynik.BrakZgody; if (!odmowa) { Byl = tryb; Pliki = nowe; } else if (stary != Wynik.Brak) { w = stary; Kod = staryKod; } // bez zgody zostaje poprzedni wynik
            Ostatni = w; Trwa = false; Powiadom(Zmiana); if (!odmowa) Powiadom(Koniec);
        });
        t.IsBackground = true; t.Start();
    }

    static void Powiadom(MethodInvoker m) { if (m != null) try { m(); } catch { } }

    static Wynik Czekaj(string tryb, List<string> pliki)
    {
        string nazwa = "WidgetStanu-" + Guid.NewGuid().ToString("N");
        using (NamedPipeServerStream r = new NamedPipeServerStream(nazwa, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous))
        {
            IAsyncResult a = r.BeginWaitForConnection(null, null);
            using (Process p = Process.Start(Pomocnik("--pliki-windows " + tryb + " " + nazwa)))
            {
                while (!a.AsyncWaitHandle.WaitOne(300)) if (p.HasExited && !a.AsyncWaitHandle.WaitOne(500)) return Wynik.Przerwane;
                r.EndWaitForConnection(a); Wynik w = Wynik.Przerwane;
                using (StreamReader s = new StreamReader(r, Encoding.UTF8))
                {
                    string l; while ((l = s.ReadLine()) != null)
                    {
                        string[] c = l.Split('|'); int n, m;
                        if (c[0] == "P" && c.Length == 3 && int.TryParse(c[1], out n) && int.TryParse(c[2], out m)) { Etap = n; Procent = Math.Max(0, Math.Min(100, m)); Powiadom(Zmiana); }
                        else if (c[0] == "F" && c.Length == 2) pliki.Add(c[1]);
                        else if (c[0] == "W" && c.Length == 3 && int.TryParse(c[1], out n) && Enum.IsDefined(typeof(Wynik), n)) { w = (Wynik)n; Kod = c[2]; }
                    }
                }
                return w;
            }
        }
    }

    // ---------- część ze zgodą administratora ----------
    public static int JakoAdministrator(string tryb, string nazwa)
    {
        if (tryb != "sprawdz" && tryb != "napraw" && tryb != "dokladnie" || !Regex.IsMatch(nazwa, "^WidgetStanu-[0-9a-f]{32}$")) return 1;
        try
        {
            SetThreadExecutionState(0x80000001); // laptop nie uśnie w trakcie
            using (NamedPipeClientStream r = new NamedPipeClientStream(".", nazwa, PipeDirection.Out))
            {
                r.Connect(10000); StreamWriter s = new StreamWriter(r, new UTF8Encoding(false)); bool jest = true;
                Action<string> pisz = delegate(string l) { if (!jest) return; try { s.WriteLine(l); s.Flush(); } catch { jest = false; } }; // gdy widget zamknięto, naprawa i tak się kończy
                string kod = ""; Wynik w = Wynik.Brak;
                if (tryb == "dokladnie") w = ZDism(delegate(int n) { pisz("P|1|" + n); }, out kod);
                if (w == Wynik.Brak) { List<string> f = new List<string>(); w = ZSfc(tryb == "sprawdz", delegate(int n) { pisz("P|2|" + n); }, f); foreach (string x in f) pisz("F|" + x); }
                pisz("W|" + (int)w + "|" + kod); return 0;
            }
        }
        catch { return 5; }
    }

    // Czyta wszystko, co narzędzie wypisze, i po drodze wyłapuje procenty.
    static byte[] Uruchom(string exe, string opcje, Action<int> postep, out int kod)
    {
        ProcessStartInfo i = new ProcessStartInfo(exe, opcje); i.UseShellExecute = false; i.CreateNoWindow = true; i.RedirectStandardOutput = true; i.WorkingDirectory = Environment.SystemDirectory;
        using (Process p = Process.Start(i))
        {
            Stream s = p.StandardOutput.BaseStream; MemoryStream m = new MemoryStream(); byte[] b = new byte[4096]; int n, ostatni = -1; string ogon = "";
            while ((n = s.Read(b, 0, b.Length)) > 0)
            {
                m.Write(b, 0, n); StringBuilder t = new StringBuilder(ogon); for (int j = 0; j < n; j++) if (b[j] != 0) t.Append((char)b[j]); ogon = t.ToString(); // sfc pisze dwoma bajtami na literę
                MatchCollection k = Regex.Matches(ogon, @"(\d{1,3})(?:[.,]\d+)?\s?%"); if (k.Count > 0) { int x = int.Parse(k[k.Count - 1].Groups[1].Value); if (x != ostatni && x <= 100) postep(ostatni = x); }
                if (ogon.Length > 40) ogon = ogon.Substring(ogon.Length - 40);
            }
            p.WaitForExit(); kod = p.ExitCode; return m.ToArray();
        }
    }

    static Wynik ZDism(Action<int> postep, out string opis)
    {
        int k; postep(0); Uruchom(Dism, "/English /Online /Cleanup-Image /RestoreHealth", postep, out k); opis = "";
        if (k == 0 || k == 3010) return Wynik.Brak; // udało się, teraz jeszcze sfc
        opis = "0x" + k.ToString("X8"); uint u = (uint)k;
        if (u == 0x800F081F || u == 0x800F0906 || u == 0x800F0907 || u == 0x800F0950 || u == 0x800F0954 || (u >> 16) == 0x8024 || u >= 0x80072EE0 && u <= 0x80072F9F) return Wynik.Pobieranie; // 0x80072E…: brak połączenia, 0x8024…: Windows Update
        return u == 0x800F082F ? Wynik.Restart : Wynik.Blad;
    }

    static Wynik ZSfc(bool tylko, Action<int> postep, List<string> pliki)
    {
        string log = Log; long od = 0; try { od = new FileInfo(log).Length; } catch { }
        int k; postep(0); byte[] b = Uruchom(Sfc, tylko ? "/verifyonly" : "/scannow", postep, out k); Wynik w = Ocen(Tekst(b)); pliki.AddRange(ZDziennika(log, od));
        if (w == Wynik.Dobrze && pliki.Count > 0) w = Wynik.Czesc; if (tylko && w == Wynik.Czesc) w = Wynik.Uszkodzone; // na wypadek, gdyby napis mówił co innego niż dziennik
        return w;
    }

    static string Tekst(byte[] b) { int zer = 0, n = Math.Min(b.Length, 400); for (int i = 1; i < n; i += 2) if (b[i] == 0) zer++; return zer > n / 4 ? Encoding.Unicode.GetString(b) : Console.OutputEncoding.GetString(b); }
    static string Scisnij(string s) { return Regex.Replace(s, @"[\s%]+", ""); } // sfc wypisuje „windir” bez znaków %, które są w jego zasobach

    // Komunikaty sfc mają stałe numery, więc porównuję z tekstem, który ten Windows ma pod danym numerem. Działa w każdym języku.
    static readonly uint[] Numery = { 0x1009, 0x100B, 0x1015, 0x1008, 0x100D, 0x1003, 0x1004, 0x1013, 0x100A, 0x100E, 0x1007 };
    static readonly Wynik[] Znaczy = { Wynik.Czesc, Wynik.Uszkodzone, Wynik.Opis, Wynik.Naprawione, Wynik.Restart, Wynik.Restart, Wynik.Restart, Wynik.Zajete, Wynik.Dobrze, Wynik.Blad, Wynik.Blad };
    public static Wynik Ocen(string t)
    {
        t = Scisnij(t); IntPtr h = LoadLibraryEx(Path.Combine(Environment.SystemDirectory, "sfc.exe"), IntPtr.Zero, 0x22);
        for (int i = 0; i < Numery.Length; i++)
            foreach (uint jezyk in new uint[] { 0, 0x415, 0x409 })
            { StringBuilder b = new StringBuilder(4000); if (FormatMessage(0xA00, h, 0x40000000 | Numery[i], jezyk, b, b.Capacity, IntPtr.Zero) > 0) { string w = Scisnij(b.ToString()); if (w.Length > 10 && t.IndexOf(w, StringComparison.Ordinal) >= 0) return Znaczy[i]; } }
        return Wynik.Blad;
    }

    // Nazwy plików, których Windows nie uznał za zdrowe (albo nie umiał naprawić), z tej części dziennika, która doszła od początku sprawdzania.
    public static List<string> ZDziennika(string log, long od)
    {
        List<string> l = new List<string>(); HashSet<string> byly = new HashSet<string>();
        try
        {
            using (FileStream f = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                if (f.Length >= od) f.Position = od;
                using (StreamReader s = new StreamReader(f))
                {
                    string w; while ((w = s.ReadLine()) != null)
                    {
                        if (w.IndexOf("[SR] Cannot repair member file", StringComparison.Ordinal) < 0) continue;
                        Match m = Regex.Match(w, @"member file \[l:[^\]]*\]['""]([^'""]+)['""]"); string n = m.Success ? m.Groups[1].Value.Replace('|', ' ') : "(plik bez nazwy w dzienniku)";
                        if (byly.Add(n)) l.Add(n);
                    }
                }
            }
        }
        catch { }
        return l;
    }

    // ---------- opisy dla człowieka ----------
    public static bool Udane { get { return Ostatni == Wynik.Dobrze || Ostatni == Wynik.Naprawione; } }
    public static bool MoznaNaprawic { get { return Ostatni == Wynik.Uszkodzone; } }
    public static bool MoznaDokladniej { get { return Ostatni == Wynik.Czesc || Ostatni == Wynik.Opis || Ostatni == Wynik.Pobieranie; } }
    public static string Krotko
    {
        get
        {
            switch (Ostatni)
            {
                case Wynik.Dobrze: return "Pliki Windows są w porządku"; case Wynik.Naprawione: return "Naprawione, uruchom ponownie"; case Wynik.Uszkodzone: return Pliki.Count > 0 ? "Zmienione lub uszkodzone pliki: " + Pliki.Count : "Są zmienione lub uszkodzone pliki"; case Wynik.Czesc: return "Nie wszystko naprawione"; case Wynik.Opis: return Byl == "sprawdz" ? "Nie da się sprawdzić wszystkiego" : "Nie wszystko naprawione";
                case Wynik.Restart: return "Najpierw uruchom ponownie"; case Wynik.Zajete: return "Windows jest teraz zajęty"; case Wynik.BrakZgody: return "Nie było zgody"; case Wynik.Pobieranie: return "Nie udało się pobrać plików"; default: return "Nie udało się sprawdzić";
            }
        }
    }
    public static string Dlugo
    {
        get
        {
            switch (Ostatni)
            {
                case Wynik.Dobrze: return BylaDokladna ? "Zapasowe kopie są uzupełnione, a wszystkie pliki zgadzają się z oryginałami." : "Wszystkie zgadzają się z oryginałami Microsoftu.";
                case Wynik.Uszkodzone: return "Te pliki różnią się od oryginałów Microsoftu. Mogły się uszkodzić albo ktoś je celowo podmienił. „Napraw” przywróci oryginały, więc cofnie też celowe zmiany.";
                case Wynik.Naprawione: return "Pliki mają znowu oryginalną zawartość. Uruchom komputer ponownie, żeby naprawa zadziałała do końca.";
                case Wynik.Czesc: return BylaDokladna ? "Części plików nadal nie udało się naprawić. Uruchom komputer ponownie i sprawdź jeszcze raz. Jeśli to nie pomoże, zostaje ponowna instalacja Windows z zachowaniem plików. Najpierw zrób kopię ważnych rzeczy."
                    : "Windows znalazł uszkodzone pliki, ale części nie umiał naprawić, bo jego zapasowe kopie też są zepsute. „Napraw dokładniej” pobierze zdrowe z internetu.";
                case Wynik.Opis: return BylaDokladna ? "Windows nadal nie ma pewności, czy jego pliki są zdrowe. Uruchom komputer ponownie i sprawdź jeszcze raz." : "Uszkodzony jest spis, z którym Windows porównuje swoje pliki. „Napraw dokładniej” go odbuduje, a potem przywróci oryginały zmienionych plików, także celowo podmienionych.";
                case Wynik.Restart: return "Windows czeka na dokończenie wcześniejszej naprawy albo aktualizacji. Uruchom komputer ponownie i sprawdź jeszcze raz.";
                case Wynik.Zajete: return "Windows właśnie coś instaluje albo naprawia. Poczekaj kilkanaście minut i spróbuj jeszcze raz.";
                case Wynik.BrakZgody: return "Bez zgody administratora Windows nie pozwala sprawdzić swoich plików. Nic się nie zmieniło.";
                case Wynik.Pobieranie: return "Windows nie mógł pobrać zdrowych plików (" + Kod + "). Sprawdź internet i Windows Update, a potem spróbuj jeszcze raz.";
                case Wynik.Przerwane: return "Praca została przerwana, zanim Windows podał wynik. Spróbuj jeszcze raz.";
                default: return "Narzędzie Windows nie podało wyniku" + (Kod == "" ? "" : " (" + Kod + ")") + ". Uruchom komputer ponownie i spróbuj jeszcze raz.";
            }
        }
    }
}

class PanelPlikiWindows : Zakladka
{
    readonly Button sprawdz = new Button(), napraw = new Button(), dokladniej = new Button(); readonly TextBox lista = new TextBox(); Control[] kolejnosc; readonly ProgressBar pasek = new ProgressBar(); readonly Label etap = new Label(), wynik = new Label(), opis = new Label();

    public PanelPlikiWindows()
    {
        FlowLayoutPanel p = new FlowLayoutPanel(); p.FlowDirection = FlowDirection.TopDown; p.WrapContents = false; p.AutoSize = true; p.AutoSizeMode = AutoSizeMode.GrowAndShrink; p.Location = new Point((int)(8 * sk), (int)(6 * sk)); int szer = (int)(770 * sk);
        Napis(p, "Porównuje pliki Windows z oryginałami Microsoftu. Samo sprawdzenie niczego nie zmienia, a o naprawie decydujesz po zobaczeniu wyniku.", szer);
        Napis(p, "Trwa od kilku do kilkudziesięciu minut. To okno możesz w tym czasie zamknąć, wynik sam się pokaże.", szer);
        FlowLayoutPanel g = new FlowLayoutPanel(); g.AutoSize = true; g.AutoSizeMode = AutoSizeMode.GrowAndShrink; g.WrapContents = false; g.Margin = new Padding(0, 6, 0, 6);
        sprawdz.Text = "Sprawdź"; sprawdz.Click += delegate { Start("sprawdz"); }; napraw.Text = "Napraw"; napraw.Click += delegate { Start("napraw"); }; dokladniej.Text = "Napraw dokładniej"; dokladniej.Click += delegate { Start("dokladnie"); };
        foreach (Button b in new Button[] { sprawdz, napraw, dokladniej }) { b.AutoSize = true; b.Padding = new Padding(8, 2, 8, 2); g.Controls.Add(b); } p.Controls.Add(g);
        etap.AutoSize = true; etap.Margin = new Padding(3, 6, 3, 3); p.Controls.Add(etap); pasek.Size = new Size((int)(500 * sk), (int)(16 * sk)); p.Controls.Add(pasek);
        wynik.AutoSize = true; wynik.Font = new Font("Segoe UI", 12, FontStyle.Bold); wynik.Margin = new Padding(3, 8, 3, 4); p.Controls.Add(wynik); opis.AutoSize = true; opis.MaximumSize = new Size(szer, 0); p.Controls.Add(opis);
        lista.Multiline = lista.ReadOnly = true; lista.ScrollBars = ScrollBars.Vertical; lista.BackColor = SystemColors.Window; lista.Size = new Size((int)(500 * sk), (int)(200 * sk)); lista.Margin = new Padding(3, 8, 3, 3); p.Controls.Add(lista);
        Controls.Add(p); kolejnosc = new Control[p.Controls.Count]; p.Controls.CopyTo(kolejnosc, 0); NaprawaWindows.Zmiana += Zmieniono; Pokaz();
    }

    static Label Napis(FlowLayoutPanel p, string s, int szer) { Label l = new Label(); l.AutoSize = true; l.MaximumSize = new Size(szer, 0); l.Text = s; l.Margin = new Padding(3, 3, 3, 6); p.Controls.Add(l); return l; }
    protected override void Dispose(bool d) { if (d) NaprawaWindows.Zmiana -= Zmieniono; base.Dispose(d); }
    void Zmieniono() { try { if (IsHandleCreated && !IsDisposed) BeginInvoke((MethodInvoker)Pokaz); } catch { } }
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Pokaz(); }

    void Start(string tryb)
    {
        bool chory = false; try { chory = Zdrowie.Odczytaj().Exists(delegate(StanDysku s) { return Zdrowie.Problem(s) != null; }); } catch { }
        if (chory && !Pytanie.Zadaj(this, "Porządki", "Dysk zgłasza problem", "Uszkodzone pliki mogą wynikać z psującego się dysku, a długie sprawdzanie go obciąża. Najpierw skopiuj ważne zdjęcia i dokumenty na inny dysk.", "Sprawdź mimo to", "Mam już kopię ważnych plików")) return;
        NaprawaWindows.Zacznij(tryb);
    }

    public void Pokaz()
    {
        bool t = NaprawaWindows.Trwa; NaprawaWindows.Wynik w = NaprawaWindows.Ostatni; bool jest = !t && w != NaprawaWindows.Wynik.Brak;
        sprawdz.Enabled = !t; napraw.Visible = !t && NaprawaWindows.MoznaNaprawic; dokladniej.Visible = !t && NaprawaWindows.MoznaDokladniej;
        lista.Visible = jest && NaprawaWindows.Pliki.Count > 0 && (w == NaprawaWindows.Wynik.Uszkodzone || w == NaprawaWindows.Wynik.Czesc); if (lista.Visible) lista.Text = string.Join("\r\n", NaprawaWindows.Pliki.ToArray());
        etap.Visible = pasek.Visible = t; wynik.Visible = opis.Visible = jest;
        if (t)
        {
            int n = NaprawaWindows.Procent; string co = NaprawaWindows.Etap == 1 ? "pobieranie i odbudowa zdrowych kopii" : NaprawaWindows.Tryb == "sprawdz" ? "sprawdzanie" : "sprawdzanie i naprawa";
            etap.Text = (NaprawaWindows.Dokladnie ? "Krok " + NaprawaWindows.Etap + " z 2: " : "Teraz: ") + co + ", " + n + "%"; pasek.Value = n; Zglos(Praca.Trwa, (NaprawaWindows.Etap == 1 ? "Naprawiam dokładniej… " : NaprawaWindows.Tryb == "sprawdz" ? "Sprawdzam pliki Windows… " : "Naprawiam pliki Windows… ") + n + "%");
        }
        else if (jest)
        {
            wynik.Text = NaprawaWindows.Krotko; opis.Text = NaprawaWindows.Dlugo; if (!Wyglad.Prosty) wynik.ForeColor = NaprawaWindows.Udane ? Wyglad.Akcent : Wyglad.Czerwony;
            Zglos(NaprawaWindows.Udane ? Praca.Gotowe : Praca.Blad, NaprawaWindows.Krotko);
        }
        Control.ControlCollection k = kolejnosc[0].Parent.Controls; for (int i = 0; i < kolejnosc.Length; i++) if (k.GetChildIndex(kolejnosc[i]) != i) k.SetChildIndex(kolejnosc[i], i); // Windows Forms przestawia elementy pokazane po raz pierwszy
    }
}
