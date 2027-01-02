// Widget stanu komputera: procesor, pamięć, dysk, grafika, ping, internet.
// Budowanie: zbuduj.cmd (kompilator jest wbudowany w Windows).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

// Czas odpowiedzi serwera w ms albo -1. Nie każda sieć przepuszcza ping, więc gdy milczy, mierzę zwykłe połączenie z tym samym adresem.
class Odpowiedz : IDisposable
{
    readonly Ping ping = new Ping(); readonly string[] cele; int bezPingu; // ile razy jeszcze pominąć ping, który ostatnio milczał
    bool dziala; int cisza; // gdy ping w tej sieci działa, pojedynczy brak odpowiedzi to zgubiony pakiet i nie wolno go ukryć
    public Odpowiedz(params string[] c) { cele = c; }
    public void Dispose() { ping.Dispose(); }

    public long Zmierz()
    {
        if (bezPingu > 0) { bezPingu--; long t = Polaczenie(); if (t >= 0) return t; bezPingu = 0; }
        foreach (string c in cele)
            try { PingReply r = ping.Send(c, 1000); if (r.Status == IPStatus.Success) { dziala = true; cisza = 0; return r.RoundtripTime; } } catch { }
        if (dziala && ++cisza < 3) return -1;
        long ms = Polaczenie(); if (ms >= 0) { bezPingu = 20; dziala = false; }
        return ms;
    }

    long Polaczenie()
    {
        foreach (string c in cele)
            try
            {
                using (System.Net.Sockets.TcpClient k = new System.Net.Sockets.TcpClient())
                {
                    System.Diagnostics.Stopwatch z = System.Diagnostics.Stopwatch.StartNew(); IAsyncResult a = k.BeginConnect(c, 443, null, null);
                    if (!a.AsyncWaitHandle.WaitOne(1000)) continue;
                    k.EndConnect(a); return Math.Max(1, z.ElapsedMilliseconds);
                }
            }
            catch { }
        return -1;
    }
}

static class Progi
{
    // Od tych wartości napis robi się czerwony. Po zmianie uruchom zbuduj.cmd.
    public static double Procesor = 90;      // % (przez co najmniej 3 odczyty z rzędu)
    public const double TempProcesora = 95; // °C
    public static double Pamiec = 90;        // %
    public const double Dysk = 95;          // % (przez co najmniej 5 odczytów z rzędu)
    public const double WolneNaC = 10;      // GB, czerwone poniżej
    public const double TempGrafiki = 87;   // °C
    public const long Ping = 100;           // ms
    // Od tych wartości napis robi się żółty (ostrzeżenie).
    public const double ProcesorZolty = 75, TempProcesoraZolta = 90, PamiecZolta = 80, DyskZolty = 80, WolneNaCZolte = 15, TempGrafikiZolta = 82;
    public const long PingZolty = 60;
    public const int CoIleMs = 2000;        // odświeżanie
}

// Kolejność od najlepszej do najgorszej; Nieznane na końcu.
enum Ocena { Trwa, Dobrze, Uwaga, Zle, Nieznane }

static class OcenaMiejsca
{
    // Na małych dyskach innych niż systemowy próg jest niższy, żeby nie świeciły się stale na czerwono.
    public static Ocena Dla(string litera, double wolne, double rozmiar)
    {
        double gb = litera == Sprzet.Systemowy ? 1e9 : rozmiar;
        return wolne < Math.Min(Progi.WolneNaC, gb * 0.05) ? Ocena.Zle : wolne < Math.Min(Progi.WolneNaCZolte, gb * 0.08) ? Ocena.Uwaga : Ocena.Dobrze;
    }
}

// Style cyferek. Każdy to tylko kolory, czcionka i ewentualnie paski, a odczyty i odświeżanie są zawsze takie same.
class StylZegarow
{
    public string Nazwa, Kroj = "Consolas"; public double Rozmiar = 14; public int Linia = 19; public bool Paski, Jasny;
    public Color Tlo, Liczby, Opisy, Zolty = Color.FromArgb(255, 210, 50), Czerwony = Color.FromArgb(255, 70, 60), Obwodka = Color.FromArgb(200, 0, 0, 0);
    StylZegarow(string n, Color tlo, Color liczby, Color opisy) { Nazwa = n; Tlo = tlo; Liczby = liczby; Opisy = opisy; }

    public static readonly StylZegarow[] Lista = Zrob();
    static StylZegarow[] Zrob()
    {
        StylZegarow k = new StylZegarow("Klasyczny, zielony", Color.FromArgb(12, 16, 13), Color.FromArgb(60, 255, 110), Color.FromArgb(125, 170, 135));
        StylZegarow n = new StylZegarow("Nowoczesny", Color.FromArgb(30, 35, 41), Color.White, Color.FromArgb(172, 181, 192)); n.Kroj = "Bahnschrift";
        StylZegarow p = new StylZegarow("Nowoczesny z paskami", n.Tlo, n.Liczby, n.Opisy); p.Kroj = n.Kroj; p.Paski = true; p.Linia = 24;
        StylZegarow b = new StylZegarow("Niebieski", Color.FromArgb(10, 16, 32), Color.FromArgb(95, 215, 255), Color.FromArgb(150, 165, 215));
        StylZegarow j = new StylZegarow("Jasny", Color.FromArgb(247, 248, 250), Color.FromArgb(25, 30, 36), Color.FromArgb(80, 88, 99)); j.Kroj = n.Kroj; j.Jasny = true; j.Zolty = Color.FromArgb(165, 95, 0); j.Czerwony = Color.FromArgb(200, 30, 30); j.Obwodka = Color.FromArgb(215, 255, 255, 255);
        return new StylZegarow[] { k, n, p, b, j };
    }
}

// Ustawienia zapisywane w pliku ustawienia.ini obok programu.
class Ustawienia
{
    // Wiersze mają stałe identyfikatory, np. "cpu", "dysk:C", "gpu:10de", więc ustawienia pasują też po zmianie sprzętu.
    readonly Dictionary<string, bool> widoczne = new Dictionary<string, bool>();
    readonly Dictionary<string, string> nazwy = new Dictionary<string, string>(); // własne nazwy wierszy
    static readonly string[] Stare = { "cpu", "ram", "dysk:C", "gpu:10de", "gpu:8086", "ping", "net", "dysk:D" }; // kolejność z dawnego formatu pliku
    public bool Widac(Wiersz w) { bool b; return widoczne.TryGetValue(w.Id, out b) ? b : w.Domyslnie; }
    public void Pokazuj(Wiersz w, bool tak) { widoczne[w.Id] = tak; }
    public string Nazwa(Wiersz w) { string s; return nazwy.TryGetValue(w.Id, out s) && s != "" ? s : w.Nazwa; }
    public void Nazwij(Wiersz w, string s) { if (s == "" || s == w.Nazwa) nazwy.Remove(w.Id); else nazwy[w.Id] = s; }
    public bool WGrach, WlasnaPozycja, Prawy, Dolny, Podsumowanie = true;
    public int Przezroczystosc = 65, Dx, Dy;
    public int Miejsce = 7; // numer z listy Miejsca, używany, gdy widget nie był przeciągnięty myszą
    public static readonly string[] Miejsca = { "Lewy górny róg", "Góra, środek", "Prawy górny róg", "Lewa krawędź, środek", "Prawa krawędź, środek", "Lewy dolny róg", "Dół, środek", "Prawy dolny róg" };
    public static readonly int[] MiejsceX = { 0, 1, 2, 0, 2, 0, 1, 2 }, MiejsceY = { 0, 0, 0, 1, 1, 2, 2, 2 }; // 0 = początek, 1 = środek, 2 = koniec
    public int Uklad; // 0 szeroki, 1 wąski, 2 poziomy, 3 poziomy z samym zużyciem
    public static readonly string[] Uklady = { "Szeroki", "Wąski, samo zużycie", "Poziomy", "Poziomy, samo zużycie" };
    public int Styl; public bool Nowe; // Nowe: pierwsze uruchomienie, nie ma jeszcze pliku
    public Keys Skrot = Keys.Control | Keys.Shift | Keys.F10; // Keys.None = wyłączony
    public string Ekran = "";
    static string Plik { get { return Path.Combine(Application.StartupPath, "ustawienia.ini"); } }

    public static Ustawienia Wczytaj()
    {
        Ustawienia u = new Ustawienia();
        try
        {
            if (!File.Exists(Plik)) { u.Nowe = true; return u; }
            foreach (string l in File.ReadAllLines(Plik))
            {
                int p = l.IndexOf((char)61); if (p < 0) continue;
                string k = l.Substring(0, p), v = l.Substring(p + 1); int n; int.TryParse(v, out n);
                if (k == "Pokazuj" && v.Length >= 7 && v.Length <= Stare.Length)
                { for (int i = 0; i < v.Length; i++) u.widoczne[Stare[i]] = v[i] == (char)49; }
                else if (k.StartsWith("Wiersz:")) u.widoczne[k.Substring(7)] = n == 1;
                else if (k.StartsWith("Nazwa:")) u.nazwy[k.Substring(6)] = v;
                else if (k == "WGrach") u.WGrach = n == 1;
                else if (k == "Przezroczystosc") u.Przezroczystosc = Math.Max(0, Math.Min(95, n));
                else if (k == "WlasnaPozycja") u.WlasnaPozycja = n == 1;
                else if (k == "Prawy") u.Prawy = n == 1;
                else if (k == "Dolny") u.Dolny = n == 1;
                else if (k == "Uklad") u.Uklad = Math.Max(0, Math.Min(Uklady.Length - 1, n));
                else if (k == "Styl") u.Styl = Math.Max(0, Math.Min(StylZegarow.Lista.Length - 1, n));
                else if (k == "Miejsce") u.Miejsce = Math.Max(0, Math.Min(Miejsca.Length - 1, n));
                else if (k == "Dx") u.Dx = n;
                else if (k == "Dy") u.Dy = n;
                else if (k.Length == 6 && k.StartsWith("Nazwa") && k[5] >= 48 && k[5] < 48 + Stare.Length) { if (v != "") u.nazwy[Stare[k[5] - 48]] = v; }
                else if (k == "Podsumowanie") u.Podsumowanie = n == 1;
                else if (k == "Skrot") u.Skrot = (Keys)n;
                else if (k == "Ekran") u.Ekran = v;
            }
        }
        catch { }
        return u;
    }

    public void Zapisz()
    {
        try
        {
            List<string> l = new List<string>(new string[] {
                "WGrach=" + (WGrach ? 1 : 0), "Uklad=" + Uklad, "Styl=" + Styl, "Miejsce=" + Miejsce, "Przezroczystosc=" + Przezroczystosc,
                "WlasnaPozycja=" + (WlasnaPozycja ? 1 : 0), "Ekran=" + Ekran,
                "Prawy=" + (Prawy ? 1 : 0), "Dolny=" + (Dolny ? 1 : 0), "Dx=" + Dx, "Dy=" + Dy, "Skrot=" + (int)Skrot, "Podsumowanie=" + (Podsumowanie ? 1 : 0) });
            foreach (KeyValuePair<string, bool> e in widoczne) l.Add("Wiersz:" + e.Key + "=" + (e.Value ? 1 : 0));
            foreach (KeyValuePair<string, string> e in nazwy) l.Add("Nazwa:" + e.Key + "=" + e.Value);
            File.WriteAllLines(Plik, l.ToArray());
        }
        catch (Exception e) { MessageBox.Show("Nie udało się zapisać ustawień: " + e.Message, "Widget stanu"); }
    }
}

// Pole, które zapamiętuje wciśniętą kombinację klawiszy.
class PoleSkrotu : TextBox
{
    public Keys Skrot; public Func<Keys, string> Zmien; public Label Info;

    public PoleSkrotu() { ReadOnly = true; BackColor = SystemColors.Window; ShortcutsEnabled = false; }
    public void Pokaz() { Text = Nazwa(Skrot); }

    static bool Litera(Keys k) { return k >= Keys.A && k <= Keys.Z; }
    static bool Funkcyjny(Keys k) { return k >= Keys.F1 && k <= Keys.F24; }
    static bool Dozwolony(Keys k)
    {
        return Litera(k) || Funkcyjny(k) || (k >= Keys.D0 && k <= Keys.D9) || (k >= Keys.NumPad0 && k <= Keys.NumPad9) ||
            k == Keys.Insert || k == Keys.Home || k == Keys.End || k == Keys.PageUp || k == Keys.PageDown || k == Keys.Pause;
    }

    public static string Nazwa(Keys s)
    {
        if (s == Keys.None) return "(wyłączony)";
        Keys k = s & Keys.KeyCode; string n = k.ToString();
        if (k >= Keys.D0 && k <= Keys.D9) n = n.Substring(1);
        if (k >= Keys.NumPad0 && k <= Keys.NumPad9) n = "Num " + n.Substring(6);
        if (k == Keys.PageDown) n = "PageDown";
        return ((s & Keys.Control) != 0 ? "Ctrl + " : "") + ((s & Keys.Alt) != 0 ? "Alt + " : "") + ((s & Keys.Shift) != 0 ? "Shift + " : "") + n;
    }

    protected override bool ProcessCmdKey(ref Message m, Keys s)
    {
        Keys k = s & Keys.KeyCode;
        if (k == Keys.Tab || k == Keys.Escape || k == Keys.Enter) return base.ProcessCmdKey(ref m, s);
        if (k == Keys.ControlKey || k == Keys.ShiftKey || k == Keys.Menu) return true;
        if (k == Keys.Back || k == Keys.Delete) { Ustal(Keys.None); return true; }
        bool c = (s & Keys.Control) != 0, a = (s & Keys.Alt) != 0, sh = (s & Keys.Shift) != 0;
        int ile = (c ? 1 : 0) + (a ? 1 : 0) + (sh ? 1 : 0);
        if (!Dozwolony(k)) Info.Text = "Tego klawisza nie da się użyć.";
        else if (k == Keys.F4 && a) Info.Text = "Alt + F4 zamyka programy, wybierz inny skrót.";
        else if (ile == 0 || (ile == 1 && !Funkcyjny(k))) Info.Text = "Użyj np. Ctrl + Shift + litera albo Ctrl + F10.";
        else if (c && a && Litera(k)) Info.Text = "Ctrl + Alt + litera psuje polskie znaki, wybierz inny.";
        else Ustal(s);
        return true;
    }

    void Ustal(Keys s)
    {
        string blad = Zmien(s);
        if (blad == null) { Skrot = s; Pokaz(); Info.Text = "Zapisane."; } else Info.Text = blad;
    }
}

// Zmiany działają od razu. Dopóki to okno jest otwarte, widget można przesuwać myszą.
class OknoUstawien : Form
{
    readonly ComboBox miejsce = new ComboBox(); bool wpisuje; readonly Ustawienia ust;

    // Po przeciągnięciu widgetu myszą lista przeskakuje na „Własne miejsce”.
    public void PokazMiejsce() { wpisuje = true; miejsce.SelectedIndex = ust.WlasnaPozycja ? Ustawienia.Miejsca.Length : ust.Miejsce; wpisuje = false; }

    public MethodInvoker Pomoc;
#if !PRACA
    public MethodInvoker Aktualizuj;
#endif
    public OknoUstawien(Ustawienia u, Wiersz[] w, MethodInvoker zmiana, Action<int> ustawMiejsce, Func<Keys, string> zmienSkrot, Icon ikona)
    {
        ust = u; Text = "Ustawienia zegarów"; Icon = ikona;
        Font = new Font("Segoe UI", 10); AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen; Padding = new Padding(14);
        AutoScroll = true; MaximumSize = Screen.PrimaryScreen.WorkingArea.Size; // przy wielu dyskach i kartach okno się przewija
        FlowLayoutPanel p = new FlowLayoutPanel();
        p.FlowDirection = FlowDirection.TopDown; p.WrapContents = false; p.AutoSize = true; p.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        p.Location = new Point(14, 14);
        Wyglad.Tytul(p, "Ustawienia zegarów", "Zmiany widać od razu i zapisują się same.");
        TableLayoutPanel kolumny = new TableLayoutPanel(); kolumny.ColumnCount = 2; kolumny.AutoSize = true; kolumny.AutoSizeMode = AutoSizeMode.GrowAndShrink; kolumny.Margin = new Padding(0); p.Controls.Add(kolumny);
        FlowLayoutPanel lewa = Kolumna(0), prawa = Kolumna(36); kolumny.Controls.Add(lewa, 0, 0); kolumny.Controls.Add(prawa, 1, 0);

        TableLayoutPanel tab = new TableLayoutPanel(); tab.ColumnCount = 2; tab.AutoSize = true; tab.AutoSizeMode = AutoSizeMode.GrowAndShrink; tab.Margin = new Padding(0);
        tab.Controls.Add(Naglowek("Co pokazywać na zegarach"), 0, 0); tab.Controls.Add(Naglowek("Nazwa na zegarach"), 1, 0);
        CheckBox[] pola = new CheckBox[w.Length];
        for (int i = 0; i < w.Length; i++)
        {
            Wiersz x = w[i]; CheckBox c = pola[i] = Pole(x.Opis, u.Widac(x)); c.UseMnemonic = false;
            c.CheckedChanged += delegate
            {
                if (!Array.Exists(pola, delegate(CheckBox y) { return y.Checked; })) { c.Checked = true; return; } // coś musi zostać
                u.Pokazuj(x, c.Checked); zmiana();
            };
            c.Anchor = AnchorStyles.Left; tab.Controls.Add(c, 0, i + 1);
            TextBox n = new TextBox(); n.MaxLength = 20; n.Width = 190; n.Margin = new Padding(3, 2, 3, 2); n.Text = u.Nazwa(x);
            n.TextChanged += delegate { u.Nazwij(x, n.Text.Trim()); zmiana(); };
            n.Leave += delegate { if (n.Text.Trim() == "") n.Text = x.Nazwa; }; // puste pole = nazwa domyślna
            tab.Controls.Add(n, 1, i + 1);
        }
        lewa.Controls.Add(tab);

        prawa.Controls.Add(Naglowek("Układ zegarów"));
        ComboBox uk = new ComboBox(); uk.DropDownStyle = ComboBoxStyle.DropDownList; uk.Width = 230; uk.Items.AddRange(Ustawienia.Uklady); uk.SelectedIndex = u.Uklad;
        uk.SelectedIndexChanged += delegate { u.Uklad = uk.SelectedIndex; zmiana(); }; prawa.Controls.Add(uk);

        prawa.Controls.Add(Naglowek("Położenie zegarów"));
        Label opis = new Label(); opis.AutoSize = true; opis.Margin = new Padding(3, 2, 3, 6);
        opis.Text = "Przy otwartym oknie możesz też przeciągnąć zegary myszą.";
        miejsce.DropDownStyle = ComboBoxStyle.DropDownList; miejsce.Width = 230; miejsce.MaxDropDownItems = 9; miejsce.Items.AddRange(Ustawienia.Miejsca); miejsce.Items.Add("Własne miejsce"); PokazMiejsce();
        miejsce.SelectedIndexChanged += delegate { if (!wpisuje) ustawMiejsce(miejsce.SelectedIndex); };
        prawa.Controls.Add(miejsce); prawa.Controls.Add(opis);

        prawa.Controls.Add(Naglowek("Styl zegarów"));
        ComboBox st = new ComboBox(); st.DropDownStyle = ComboBoxStyle.DropDownList; st.Width = 230; foreach (StylZegarow y in StylZegarow.Lista) st.Items.Add(y.Nazwa); st.SelectedIndex = u.Styl;
        st.SelectedIndexChanged += delegate { u.Styl = st.SelectedIndex; zmiana(); }; prawa.Controls.Add(st);
        Label l = new Label(); l.AutoSize = true; l.Margin = new Padding(3, 10, 3, 0); l.Text = "Przezroczystość tła: " + u.Przezroczystosc + "%";
        TrackBar t = new TrackBar(); t.Minimum = 0; t.Maximum = 95; t.TickFrequency = 10; t.SmallChange = 5; t.LargeChange = 10;
        t.Value = u.Przezroczystosc; t.Width = opis.PreferredWidth;
        t.ValueChanged += delegate { u.Przezroczystosc = t.Value; l.Text = "Przezroczystość tła: " + t.Value + "%"; zmiana(); };
        prawa.Controls.Add(l); prawa.Controls.Add(t);

        prawa.Controls.Add(Naglowek("Skrót: pokaż / schowaj zegary"));
        PoleSkrotu sk = new PoleSkrotu(); sk.Width = opis.PreferredWidth; sk.Skrot = u.Skrot; sk.Zmien = zmienSkrot; sk.Pokaz();
        Label info = new Label(); info.AutoSize = true; info.Margin = new Padding(3, 2, 3, 8);
        info.Text = "Kliknij pole i wciśnij klawisze. Backspace wyłącza skrót."; sk.Info = info;
        prawa.Controls.Add(sk); prawa.Controls.Add(info);
        lewa.Controls.Add(Naglowek("Działanie"));

        CheckBox gry = Pole("Pokazuj zegary też na pełnym ekranie (gry, filmy)", u.WGrach);
        gry.CheckedChanged += delegate { u.WGrach = gry.Checked; zmiana(); };
        lewa.Controls.Add(gry);
#if !PRACA
        CheckBox pods = Pole("Pokaż podsumowanie po wyjściu z gry", u.Podsumowanie);
        pods.CheckedChanged += delegate { u.Podsumowanie = pods.Checked; zmiana(); };
        lewa.Controls.Add(pods);

        CheckBox start = Pole("Uruchamiaj razem z Windows", StartZWindows.Wlaczony);
        start.CheckedChanged += delegate { StartZWindows.Ustaw(start.Checked); };
        lewa.Controls.Add(start); Podpowiedzi.Dodaj(p);

#endif
        Button ok = Przycisk("Gotowe", delegate { Close(); }); ok.Margin = new Padding(3, 12, 3, 3);
        Button pomoc = Przycisk("Pomoc", delegate { Close(); if (Pomoc != null) Pomoc(); }); pomoc.Margin = ok.Margin;
        FlowLayoutPanel dol = new FlowLayoutPanel(); dol.AutoSize = true; dol.AutoSizeMode = AutoSizeMode.GrowAndShrink; dol.WrapContents = false; dol.Margin = new Padding(0); dol.Controls.Add(ok); dol.Controls.Add(pomoc); p.Controls.Add(dol);
#if !PRACA
        Button pulpit = null; pulpit = Przycisk("Dodaj skrót na pulpit", delegate { bool byl; string blad = Skrot.Dodaj(out byl); pulpit.Text = blad != null ? "Nie udało się dodać skrótu" : byl ? "Skrót już jest na pulpicie" : "Skrót dodany"; pulpit.Enabled = false; }); pulpit.Margin = ok.Margin; dol.Controls.Add(pulpit);
        Button akt = Przycisk("Aktualizuj widget", delegate { if (Aktualizuj != null) Aktualizuj(); }); akt.Margin = ok.Margin; dol.Controls.Add(akt); Podpowiedzi.Dodaj(dol);
#endif
        AcceptButton = ok; CancelButton = ok;
        Controls.Add(p); Wyglad.Okno(this);
        Load += delegate
        {
            if (p.Height + 28 <= ClientSize.Height) return; // mieści się w całości
            Size z = new Size(p.Width + 28 + SystemInformation.VerticalScrollBarWidth, ClientSize.Height); AutoSize = false; ClientSize = z;
        };
    }

    static FlowLayoutPanel Kolumna(int odstep) { FlowLayoutPanel k = new FlowLayoutPanel(); k.FlowDirection = FlowDirection.TopDown; k.WrapContents = false; k.AutoSize = true; k.AutoSizeMode = AutoSizeMode.GrowAndShrink; k.Margin = new Padding(odstep, 0, 0, 0); return k; }
    Label Naglowek(string s)
    {
        Label l = new Label(); l.Text = s; l.AutoSize = true; l.Font = new Font(Font, FontStyle.Bold); l.Margin = new Padding(3, 10, 3, 4); return l;
    }
    static CheckBox Pole(string s, bool z) { CheckBox c = new CheckBox(); c.Text = s; c.AutoSize = true; c.Checked = z; return c; }
    static Button Przycisk(string s, EventHandler e)
    {
        Button b = new Button(); b.Text = s; b.AutoSize = true; b.Padding = new Padding(8, 2, 8, 2); b.Click += e; return b;
    }
}

class Wiersz
{
    public string Nazwa, Wartosc, Dodatek = "";
    public bool ZlaWartosc, ZlyDodatek, ZoltaWartosc, ZoltyDodatek;
    public string Winny = ""; // program, który najbardziej obciąża komputer
    public string Id = "", Opis = ""; public bool Domyslnie = true;
    public Wiersz(string n, string w) { Nazwa = n; Wartosc = w; }
    public Wiersz(string id, string n, string opis) { Id = id; Nazwa = n; Opis = opis; Wartosc = "…"; }
}

static class Win
{
    [StructLayout(LayoutKind.Sequential)]
    public class MEMORYSTATUSEX
    {
        public uint dwLength = 64, dwMemoryLoad;
        public ulong a, b, c, d, e, f, g;
    }
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)]
    public struct DEVPROPKEY { public Guid fmtid; public uint pid; }

    [DllImport("kernel32.dll")] public static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    [DllImport("kernel32.dll")] public static extern bool GlobalMemoryStatusEx([In, Out] MEMORYSTATUSEX m);
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint f);

    [StructLayout(LayoutKind.Sequential)] public struct PUNKT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct BLEND { public byte Op, Flags, Alpha, Format; }
    [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr o);
    [DllImport("user32.dll")]
    public static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dst, IntPtr pos, ref PUNKT size, IntPtr src, ref PUNKT from, int key, ref BLEND b, int flags);

#if !PRACA
    [DllImport("ntdll.dll")] public static extern int NtQuerySystemInformation(int klasa, IntPtr buf, int size, out int need);
#endif
#if !PRACA
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
#endif
#if !PRACA
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
#endif
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] public static extern IntPtr SetWindowLongPtr(IntPtr h, int i, IntPtr v);

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    public static extern int CM_Locate_DevNodeW(out uint inst, string id, uint flags);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    public static extern int CM_Get_DevNode_PropertyW(uint inst, ref DEVPROPKEY key, out uint type, byte[] buf, ref uint size, uint flags);

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] public static extern uint PdhOpenQueryW(string src, IntPtr user, out IntPtr q);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] public static extern uint PdhAddEnglishCounterW(IntPtr q, string path, IntPtr user, out IntPtr c);
    [DllImport("pdh.dll")] public static extern uint PdhCollectQueryData(IntPtr q);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    public static extern uint PdhGetFormattedCounterArrayW(IntPtr c, uint fmt, ref uint size, out uint count, IntPtr buf);
}

#if !PRACA
// Szuka programu, który zużywa najwięcej. Uruchamiane tylko wtedy, gdy coś jest na czerwono.
class Procesy
{
    Dictionary<long, long> czasy = new Dictionary<long, long>(); DateTime kiedy;

    public void Zapomnij() { czasy.Clear(); }

    public void Sprawdz(out string cpu, out string ram)
    {
        cpu = ram = "";
        int size = 1 << 20, need; IntPtr buf = Marshal.AllocHGlobal(size);
        try
        {
            while (Win.NtQuerySystemInformation(5, buf, size, out need) != 0)
            {
                if (size > 1 << 25) return;
                Marshal.FreeHGlobal(buf); buf = IntPtr.Zero; size *= 2; buf = Marshal.AllocHGlobal(size);
            }
            Dictionary<string, double> c = new Dictionary<string, double>(), r = new Dictionary<string, double>();
            Dictionary<long, long> nowe = new Dictionary<long, long>();
            DateTime teraz = DateTime.UtcNow; double okno = (teraz - kiedy).Ticks * (double)Environment.ProcessorCount;
            for (long p = buf.ToInt64(); ; )
            {
                IntPtr e = new IntPtr(p); long pid = Marshal.ReadInt64(e, 80); int len = Marshal.ReadInt16(e, 56) / 2;
                if (pid != 0 && len > 0)
                {
                    string n = Marshal.PtrToStringUni(Marshal.ReadIntPtr(e, 64), len);
                    if (n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) n = n.Substring(0, n.Length - 4);
                    long czas = Marshal.ReadInt64(e, 40) + Marshal.ReadInt64(e, 48), stary; nowe[pid] = czas;
                    double x;
                    if (czasy.TryGetValue(pid, out stary) && czas >= stary) { c.TryGetValue(n, out x); c[n] = x + czas - stary; }
                    r.TryGetValue(n, out x); r[n] = x + Marshal.ReadInt64(e, 8);
                }
                int dalej = Marshal.ReadInt32(e); if (dalej == 0) break; p += dalej;
            }
            string kto; double ile;
            if (czasy.Count > 0 && Najwiekszy(c, out kto, out ile)) cpu = Skroc(kto) + " " + Math.Round(100 * ile / okno) + "%";
            if (Najwiekszy(r, out kto, out ile)) ram = Skroc(kto) + " " + (ile / 1073741824).ToString("0.0") + " GB";
            czasy = nowe; kiedy = teraz;
        }
        finally { if (buf != IntPtr.Zero) Marshal.FreeHGlobal(buf); }
    }

    static bool Najwiekszy(Dictionary<string, double> d, out string kto, out double ile)
    {
        kto = null; ile = 0; foreach (KeyValuePair<string, double> e in d) if (e.Value > ile) { kto = e.Key; ile = e.Value; }
        return kto != null;
    }
    static string Skroc(string s) { return s.Length > 20 ? s.Substring(0, 19) + "…" : s; }
}

#endif
class Czujniki
{
    public double TempCpu, TempGpu, UzycieGpu, Ram; // ostatnie odczyty dla podsumowania gry
#if !PRACA
    readonly Procesy procesy = new Procesy();
#endif
    int cpuSrednio;
    readonly int[] dyskSrednio = new int[Sprzet.Dyski.Count], dyskWysoko = new int[Sprzet.Dyski.Count];

    IntPtr q, cTemp, cGpu; readonly IntPtr[] cDysk = new IntPtr[Sprzet.Dyski.Count];
    long pIdle, pKernel, pUser;
    int cpuWysoko, coIle;

    public Czujniki()
    {
        Win.PdhOpenQueryW(null, IntPtr.Zero, out q);
        for (int d = 0; d < cDysk.Length; d++) Win.PdhAddEnglishCounterW(q, @"\LogicalDisk(" + Sprzet.Dyski[d] + @":)\% Idle Time", IntPtr.Zero, out cDysk[d]);
        Win.PdhAddEnglishCounterW(q, @"\Thermal Zone Information(*)\High Precision Temperature", IntPtr.Zero, out cTemp);
        Win.PdhAddEnglishCounterW(q, @"\GPU Engine(*)\Utilization Percentage", IntPtr.Zero, out cGpu);
        Win.PdhCollectQueryData(q);
        Win.GetSystemTimes(out pIdle, out pKernel, out pUser);
    }

    static Dictionary<string, double> Tablica(IntPtr c)
    {
        Dictionary<string, double> w = new Dictionary<string, double>();
        uint size = 0, n;
        Win.PdhGetFormattedCounterArrayW(c, 0x200, ref size, out n, IntPtr.Zero);
        if (size == 0) return w;
        size += 4096;
        IntPtr buf = Marshal.AllocHGlobal((int)size);
        try
        {
            if (Win.PdhGetFormattedCounterArrayW(c, 0x200, ref size, out n, buf) == 0)
                for (int i = 0; i < n; i++)
                {
                    IntPtr p = new IntPtr(buf.ToInt64() + i * 24L);
                    if ((uint)Marshal.ReadInt32(p, 8) > 1) continue;
                    string s = Marshal.PtrToStringUni(Marshal.ReadIntPtr(p)).ToLowerInvariant();
                    w[s] = BitConverter.Int64BitsToDouble(Marshal.ReadInt64(p, 16));
                }
        }
        finally { Marshal.FreeHGlobal(buf); }
        return w;
    }

    public void Odczytaj(Wiersz cpu, Wiersz ram, Wiersz[] dyski, Wiersz[] karty)
    {
        Win.PdhCollectQueryData(q);

        long i, k, u;
        Win.GetSystemTimes(out i, out k, out u);
        double razem = (k - pKernel) + (u - pUser);
        double zaj = razem > 0 ? 100.0 * (razem - (i - pIdle)) / razem : 0;
        pIdle = i; pKernel = k; pUser = u;
        cpuWysoko = zaj >= Progi.Procesor ? cpuWysoko + 1 : 0;
        cpu.Wartosc = Procent(zaj); cpu.ZlaWartosc = cpuWysoko >= 3;
        cpuSrednio = zaj >= Progi.ProcesorZolty ? cpuSrednio + 1 : 0; cpu.ZoltaWartosc = cpuSrednio >= 3;
        double t = 0;
        foreach (double v in Tablica(cTemp).Values) t = Math.Max(t, v / 10 - 273.15);
        cpu.Dodatek = t > 5 ? Math.Round(t) + "°C" : ""; cpu.ZlyDodatek = t >= Progi.TempProcesora;
        cpu.ZoltyDodatek = t >= Progi.TempProcesoraZolta; TempCpu = t;

        Win.MEMORYSTATUSEX m = new Win.MEMORYSTATUSEX();
        Win.GlobalMemoryStatusEx(m);
        ram.Wartosc = m.dwMemoryLoad + "%"; ram.ZlaWartosc = m.dwMemoryLoad >= Progi.Pamiec;
        ram.ZoltaWartosc = m.dwMemoryLoad >= Progi.PamiecZolta; Ram = m.dwMemoryLoad;
        ram.Dodatek = ((m.a - m.b) / 1073741824.0).ToString("0.0") + " GB";

#if !PRACA
        if (cpuWysoko > 0 || ram.ZlaWartosc)
        {
            string kc, kr; procesy.Sprawdz(out kc, out kr);
            if (cpu.ZlaWartosc) cpu.Winny = kc;
            if (ram.ZlaWartosc) ram.Winny = kr;
        }
        else procesy.Zapomnij();

#endif
        for (int d = 0; d < dyski.Length; d++) OdczytajDysk(d, Sprzet.Dyski[d], dyski[d]);
        OdczytajKarty(karty);
    }

    // Zużycie grafiki: najbardziej zajęta część karty, tak jak w Menedżerze zadań.
    void OdczytajKarty(Wiersz[] w)
    {
        List<Karta> l = Sprzet.Karty; bool szukaj = false;
        foreach (Karta k in l)
        {
            k.Spi = Sprzet.Uspiona(k); k.Uzycie = 0;
            if (k.Spi) k.LuidTekst = null; else if (k.LuidTekst == null) szukaj = true;
        }
        if (szukaj && coIle++ % 5 == 0) Sprzet.OdswiezNumery();
        if (!szukaj) coIle = 0;

        Dictionary<string, double> suma = new Dictionary<string, double>();
        foreach (KeyValuePair<string, double> e in Tablica(cGpu))
        {
            int p = e.Key.IndexOf("luid_"); if (p < 0) continue;
            string s = e.Key.Substring(p); double x;
            suma.TryGetValue(s, out x); suma[s] = x + e.Value;
        }
        double inne = 0; HashSet<Karta> widziane = new HashSet<Karta>();
        foreach (KeyValuePair<string, double> e in suma)
        {
            Karta k = l.Find(delegate(Karta y) { return y.LuidTekst != null && e.Key.StartsWith(y.LuidTekst); });
            if (k == null) inne = Math.Max(inne, e.Value); else { k.Uzycie = Math.Max(k.Uzycie, e.Value); widziane.Add(k); }
        }
        // Jeśli numeru nie zna tylko jedna działająca karta, reszta ruchu należy do niej.
        List<Karta> bez = l.FindAll(delegate(Karta y) { return !y.Spi && y.LuidTekst == null; });
        if (bez.Count == 1) bez[0].Uzycie = inne;

        for (int i = 0; i < l.Count; i++)
        {
            Karta k = l[i];
            // Karta długo nieobecna w licznikach dostała pewnie nowy numer (np. po aktualizacji sterownika).
            k.BezLicznika = k.LuidTekst != null && !widziane.Contains(k) ? k.BezLicznika + 1 : 0;
            if (k.BezLicznika >= 30) { k.LuidTekst = null; k.BezLicznika = 0; }
            // Temperatura jest czytana tylko wtedy, gdy karta naprawdę pracuje, żeby po chwili bezczynności mogła zasnąć.
            k.Bezczynna = k.Uzycie >= 2 ? 0 : k.Bezczynna + 1;
            k.Temp = k.Spi || k.LuidTekst == null || k.Bezczynna > 3 ? -1 : Sprzet.Temperatura(k);
            w[i].Wartosc = Procent(Math.Min(100, k.Uzycie));
            w[i].Dodatek = k.Temp > 0 ? Math.Round(k.Temp) + "°C" : k.Spi ? "śpi" : "";
            w[i].ZlyDodatek = k.Temp >= Progi.TempGrafiki; w[i].ZoltyDodatek = k.Temp >= Progi.TempGrafikiZolta;
        }
        TempGpu = l.Count > 0 ? l[0].Temp : -1; UzycieGpu = l.Count > 0 ? l[0].Uzycie : 0; // pierwsza na liście jest karta do gier
    }

    void OdczytajDysk(int nr, string litera, Wiersz w)
    {
        try
        {
            DriveInfo i = new DriveInfo(litera); if (!i.IsReady) { w.Wartosc = "brak"; return; }
            double d = 0, wolne = i.AvailableFreeSpace / 1073741824.0;
            foreach (double v in Tablica(cDysk[nr]).Values) d = Math.Max(0, Math.Min(100, 100 - v));
            dyskWysoko[nr] = d >= Progi.Dysk ? dyskWysoko[nr] + 1 : 0; dyskSrednio[nr] = d >= Progi.DyskZolty ? dyskSrednio[nr] + 1 : 0;
            w.Wartosc = Procent(d); w.ZlaWartosc = dyskWysoko[nr] >= 5; w.ZoltaWartosc = dyskSrednio[nr] >= 5;
            w.Dodatek = "wolne " + Math.Floor(wolne) + " GB"; 
            Ocena o = OcenaMiejsca.Dla(litera, wolne, i.TotalSize / 1073741824.0); w.ZlyDodatek = o == Ocena.Zle; w.ZoltyDodatek = o != Ocena.Dobrze;
        }
        catch { w.Wartosc = "brak"; w.Dodatek = ""; }
    }

    static string Procent(double x) { return Math.Round(x) + "%"; }
}

// Bieżący ruch w sieci (ile danych właśnie płynie), a nie maksimum łącza.
class Ruch
{
    NetworkInterface karta; long pIn, pOut; DateTime kiedy; int licznik;

    static NetworkInterface Znajdz()
    {
        foreach (NetworkInterface n in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (n.OperationalStatus != OperationalStatus.Up) continue;
            if (n.NetworkInterfaceType != NetworkInterfaceType.Wireless80211 && n.NetworkInterfaceType != NetworkInterfaceType.Ethernet) continue;
            foreach (GatewayIPAddressInformation g in n.GetIPProperties().GatewayAddresses)
                if (g.Address.ToString() != "0.0.0.0") return n;
        }
        return null;
    }

    public static string Opis()
    {
        try
        {
            NetworkInterface n = Znajdz(); if (n == null) return "brak";
            return (n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? "Wi-Fi" : "kabel") + (n.Speed > 0 ? ", do " + Math.Round(n.Speed / 1e6) + " Mb/s" : "");
        }
        catch { return "nieznane"; }
    }

    public string Odczytaj()
    {
        try
        {
            if (karta == null || ++licznik % 15 == 0)
            {
                NetworkInterface n = Znajdz();
                if (n == null) { karta = null; return "…"; }
                if (karta == null || karta.Id != n.Id) kiedy = DateTime.MinValue;
                karta = n;
            }
            IPInterfaceStatistics s = karta.GetIPStatistics();
            DateTime teraz = DateTime.UtcNow; double sek = (teraz - kiedy).TotalSeconds;
            double dol = (s.BytesReceived - pIn) * 8 / 1e6 / sek, gora = (s.BytesSent - pOut) * 8 / 1e6 / sek;
            bool pierwszy = kiedy == DateTime.MinValue;
            pIn = s.BytesReceived; pOut = s.BytesSent; kiedy = teraz;
            return pierwszy ? "…" : "↓" + Ile(dol) + " ↑" + Ile(gora) + " Mb/s";
        }
        catch { karta = null; return "…"; }
    }

    static string Ile(double x) { x = Math.Max(0, x); return x.ToString(x < 10 ? "0.0" : "0"); }
}

#if !PRACA
// Zbiera najgorsze odczyty od startu gry do jej zamknięcia.
class Gra
{
    public string Nazwa; public int Pid; public DateTime Start = DateTime.Now, Koniec;
    public double TempCpu, TempGpu, Ram;
    public long PingMax, PingSuma; public int PingIle, PingBrak;
}

class OknoPodsumowania : Form
{
    public OknoPodsumowania(Gra g, float skala, Color tlo, Color ok, Color zolty, Color zly, Color szary)
    {
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual;
        BackColor = tlo; Text = "Podsumowanie gry"; AutoScaleMode = AutoScaleMode.None;
        AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink; Padding = new Padding((int)(12 * skala));
        Font f = new Font("Segoe UI", 14 * skala, FontStyle.Bold, GraphicsUnit.Pixel); Wyglad.Zaokraglij(this);
        TableLayoutPanel t = new TableLayoutPanel(); t.AutoSize = true; t.AutoSizeMode = AutoSizeMode.GrowAndShrink; t.ColumnCount = 2;
        t.Location = new Point(Padding.Left, Padding.Top);
        int min = (int)Math.Round((g.Koniec - g.Start).TotalMinutes);
        Dodaj(t, f, g.Nazwa + ", " + (min >= 60 ? min / 60 + " h " : "") + min % 60 + " min", null, ok, ok);
        if (g.TempCpu > 5) Dodaj(t, f, "Procesor, najwięcej", Math.Round(g.TempCpu) + "°C", szary, Barwa(g.TempCpu, Progi.TempProcesoraZolta, Progi.TempProcesora, ok, zolty, zly));
        if (g.TempGpu > 0) Dodaj(t, f, Sprzet.Karty[0].Nazwa + ", najwięcej", Math.Round(g.TempGpu) + "°C", szary, Barwa(g.TempGpu, Progi.TempGrafikiZolta, Progi.TempGrafiki, ok, zolty, zly));
        Dodaj(t, f, "RAM, najwięcej", g.Ram + "%", szary, Barwa(g.Ram, Progi.PamiecZolta, Progi.Pamiec, ok, zolty, zly));
        if (g.PingIle > 0)
        {
            Dodaj(t, f, "Najgorszy ping", g.PingMax + " ms", szary, Barwa(g.PingMax, Progi.PingZolty, Progi.Ping, ok, zolty, zly));
            Dodaj(t, f, "Średni ping", g.PingSuma / g.PingIle + " ms", szary, ok);
        }
        if (g.PingBrak > 0) Dodaj(t, f, "Pingi bez odpowiedzi", g.PingBrak.ToString(), szary, zolty);
        Dodaj(t, f, "(kliknij, żeby zamknąć)", null, szary, szary);
        Controls.Add(t);
        Klik(this);
        System.Windows.Forms.Timer z = new System.Windows.Forms.Timer(); z.Interval = 60000; z.Tick += delegate { Close(); }; z.Start();
        FormClosed += delegate { z.Dispose(); f.Dispose(); };
    }
    static Color Barwa(double x, double z, double c, Color ok, Color zolty, Color zly) { return x >= c ? zly : x >= z ? zolty : ok; }
    void Klik(Control c) { c.Click += delegate { Close(); }; foreach (Control d in c.Controls) Klik(d); }
    static void Dodaj(TableLayoutPanel t, Font f, string a, string b, Color ca, Color cb)
    {
        Label l = new Label(); l.Text = a; l.AutoSize = true; l.Font = f; l.ForeColor = ca; l.Margin = new Padding(0, 2, 12, 2); l.UseMnemonic = false;
        t.Controls.Add(l, 0, t.RowCount);
        if (b == null) t.SetColumnSpan(l, 2);
        else { Label r = new Label(); r.Text = b; r.AutoSize = true; r.Font = f; r.ForeColor = cb; r.Margin = new Padding(0, 2, 0, 2); r.Anchor = AnchorStyles.Right; t.Controls.Add(r, 1, t.RowCount); }
        t.RowCount++;
    }
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams { get { CreateParams c = base.CreateParams; c.ExStyle |= 0x80 | 0x08000000; return c; } }
}

#endif
class Okno : Form
{
    readonly Wiersz[] w = Wiersze();
    static readonly int Dyskow = Sprzet.Dyski.Count, Kart = Sprzet.Karty.Count; // kolejność: procesor, RAM, dyski, karty, ping, internet
    static readonly int NrPing = 2 + Dyskow + Kart, NrNet = NrPing + 1;

    static Wiersz[] Wiersze()
    {
        List<Wiersz> l = new List<Wiersz>();
        l.Add(new Wiersz("cpu", "PROCESOR", "Procesor (zużycie i temperatura)")); l.Add(new Wiersz("ram", "PAMIĘĆ RAM", "Pamięć RAM"));
        foreach (string d in Sprzet.Dyski)
        {
            Wiersz x = new Wiersz("dysk:" + d, "DYSK " + d, "Dysk " + d + ": (obciążenie i wolne miejsce)");
            x.Domyslnie = l.Count < 6; l.Add(x); // przy wielu dyskach domyślnie widać cztery
        }
        foreach (Karta k in Sprzet.Karty) l.Add(new Wiersz(k.Id, k.Nazwa, "Karta graficzna: " + (k.Model.Length > 34 ? k.Model.Substring(0, 33) + "…" : k.Model)));
        l.Add(new Wiersz("ping", "PING", "Ping"));
#if PRACA
        l[l.Count - 1].Domyslnie = false; // bez włączenia pingu program niczego nie wysyła do sieci
#endif
        l.Add(new Wiersz("net", "INTERNET", "Internet (pobieranie i wysyłanie)"));
        return l.ToArray();
    }
    static readonly Color Zielony = Color.FromArgb(60, 255, 110), Czerwony = Color.FromArgb(255, 70, 60), Zolty = Color.FromArgb(255, 210, 50),
                          Przygaszony = Color.FromArgb(125, 170, 135), Tlo = Color.FromArgb(12, 16, 13);
    readonly float skala;
    StylZegarow styl; Font font; readonly List<Pasek> paski = new List<Pasek>(); // paski pod odczytami w procentach
    readonly NotifyIcon tray = new NotifyIcon();
    readonly Icon ikonaOk, ikonaZle, ikonaOkien; // kropki są obok zegara, a okna mają ikonę programu
    readonly bool alarm; readonly string zrzut;
    volatile bool koniec, ukryty, brakSieci;
    readonly Ustawienia ust = Ustawienia.Wczytaj();
    OknoUstawien oknoUst; bool edycja, mimoPelnego, przeciagany;
#if !PRACA
    volatile Gra gra; Gra ostatnia; OknoPodsumowania oknoPods;
#endif
#if !PRACA
    OknoPorzadki oknoPorz; OknoInformacje oknoInf; OknoLacza oknoLacza; bool byloMalo;
#endif
#if !PRACA
    StanDysku chory; OknoInfo oknoDysk; // chory: dysk z problemem albo null
#endif
    public Okno(bool alarm, string zrzut)
    {
        this.alarm = alarm; this.zrzut = zrzut;
        if (!Array.Exists(w, ust.Widac)) ust.Pokazuj(w[0], true); // np. ustawienia przyniesione z innego komputera
        using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) skala = g.DpiX / 96f;
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; MaximizeBox = false;
        StartPosition = FormStartPosition.Manual; BackColor = Tlo;
        Text = "Widget stanu";
        Ustaw();
        ikonaOk = Kropka(Zielony); ikonaZle = Kropka(Czerwony); ikonaOkien = ikonaOk;
#if !PRACA
        try { ikonaOkien = Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? ikonaOk; } catch { }
#endif
        if (zrzut == null) Menu_();
        SystemEvents.DisplaySettingsChanged += delegate { try { BeginInvoke((MethodInvoker)Ustaw); } catch { } };
    }

    int S(double x) { return (int)Math.Round(x * skala); }

    // Rozmiar i miejsce: zapamiętane względem najbliższych krawędzi ekranu,
    // więc po ukryciu wierszy widget zostaje przy swoim rogu.
    void Ustaw()
    {
        WezStyl(); Size z; Uloz(out z);
        Rectangle a = (ZapisanyEkran() ?? Screen.PrimaryScreen).WorkingArea; a.Inflate(-S(10), -S(10));
        Point p = new Point(a.Left + (a.Width - z.Width) * Ustawienia.MiejsceX[ust.Miejsce] / 2, a.Top + (a.Height - z.Height) * Ustawienia.MiejsceY[ust.Miejsce] / 2);
        if (ust.WlasnaPozycja)
        {
            Rectangle e = Screen.PrimaryScreen.Bounds;
            if (ZapisanyEkran() != null) e = ZapisanyEkran().Bounds;
            int x = ust.Prawy ? e.Right - ust.Dx - z.Width : e.Left + ust.Dx, y = ust.Dolny ? e.Bottom - ust.Dy - z.Height : e.Top + ust.Dy;
            p = new Point(Math.Max(e.Left, Math.Min(x, e.Right - z.Width)), Math.Max(e.Top, Math.Min(y, e.Bottom - z.Height)));
        }
        Bounds = new Rectangle(p, z);
        Rysuj();
    }

    void WezStyl()
    {
        StylZegarow s = StylZegarow.Lista[ust.Styl]; if (s == styl) return; styl = s; Wys = s.Linia; if (font != null) font.Dispose();
        font = new Font(s.Kroj, (float)(s.Rozmiar * skala), FontStyle.Bold, GraphicsUnit.Pixel); // gdy nie ma tej czcionki, Windows da zwykłą
    }
    // Układ liczy na stałych barwach, a styl podmienia je dopiero przy rysowaniu.
    Color Kolor(Color c) { return c == Zielony ? styl.Liczby : c == Przygaszony ? styl.Opisy : c == Zolty ? styl.Zolty : c == Czerwony ? styl.Czerwony : c; }

    class Pasek { public double X, Y, Szer; public int Ile; public Color C; }
    void DodajPasek(Wiersz x, double lewa, double prawa, int linia)
    {
        int n; if (!styl.Paski || !x.Wartosc.EndsWith("%") || !int.TryParse(x.Wartosc.TrimEnd((char)37, (char)32), out n)) return;
        Pasek p = new Pasek(); p.X = lewa; p.Szer = prawa - lewa; p.Y = 6 + linia * Wys + 19; p.Ile = Math.Max(0, Math.Min(100, n)); p.C = Barwa(x.ZlaWartosc, x.ZoltaWartosc, Color.FromArgb(70, 210, 120)); paski.Add(p);
    }

    string NazwaWiersza(int i) { return ust.Nazwa(w[i]); }

    Screen ZapisanyEkran() { return Array.Find(Screen.AllScreens, delegate(Screen s) { return s.DeviceName == ust.Ekran; }); }

    class Tekst { public string S; public Color C; public double X, Y; public bool DoPrawej; }
    const double Zn = 7.8, Mar = 8; static int Wys = 19; // szerokość znaku, margines i wysokość linii przed skalowaniem

    static void Dodaj(List<Tekst> l, string s, Color c, double x, int linia, bool doPrawej)
    {
        Tekst t = new Tekst(); t.S = s; t.C = c; t.X = x; t.Y = 6 + linia * Wys; t.DoPrawej = doPrawej; l.Add(t);
    }

    static Color Barwa(bool zle, bool zolte, Color zwykla) { return zle ? Czerwony : zolte ? Zolty : zwykla; }

    // Skraca nazwę programu, ale zostawia jego zużycie, np. "bardzodługa… 45%".
    static string SkrocWinnego(string s, int max)
    {
        if (s.Length <= max) return s;
        int p = s.Length - 1; while (p > 0 && !(s[p] == (char)32 && char.IsDigit(s[p + 1]))) p--;
        string ile = p > 0 ? s.Substring(p) : ""; return s.Substring(0, Math.Max(1, max - 1 - ile.Length)) + "…" + ile;
    }

    // Rozstawia napisy w wybranym układzie i podaje potrzebny rozmiar okna.
    List<Tekst> Uloz(out Size z)
    {
        List<Tekst> l = new List<Tekst>(); double szer; int linie = 0; paski.Clear();
        if (ust.Uklad >= 2) szer = UlozPoziomo(l, ust.Uklad == 3, ref linie);
        else if (ust.Uklad == 1) szer = UlozWasko(l, ref linie);
        else szer = UlozSzeroko(l, ref linie);
        z = new Size(S(szer), S(12 + linie * Wys)); return l;
    }

    double UlozSzeroko(List<Tekst> l, ref int nr)
    {
        int znaki = 12; for (int i = 0; i < w.Length; i++) if (ust.Widac(w[i])) znaki = Math.Max(znaki, NazwaWiersza(i).Length);
        double dod = (znaki - 12) * Zn, prawa = 254 + dod; // długa nazwa nie może nachodzić na cyferki
        for (int i = 0; i < w.Length; i++)
        {
            Wiersz x = w[i]; if (!ust.Widac(x)) continue;
            Dodaj(l, NazwaWiersza(i), Barwa(x.ZlaWartosc || x.ZlyDodatek, x.ZoltaWartosc || x.ZoltyDodatek, Przygaszony), Mar, nr, false);
            if (i == NrNet) Dodaj(l, x.Wartosc, Barwa(x.ZlaWartosc, x.ZoltaWartosc, Zielony), 108 + dod, nr, false);
            else Dodaj(l, x.Wartosc, Barwa(x.ZlaWartosc, x.ZoltaWartosc, Zielony), i == NrPing ? prawa : 142 + dod, nr, true);
            if (x.Dodatek != "") Dodaj(l, x.Dodatek, Barwa(x.ZlyDodatek, x.ZoltyDodatek, Zielony), prawa, nr, true);
            DodajPasek(x, Mar, prawa, nr);
            nr++; if (x.Winny != "") Dodaj(l, "→ " + x.Winny, Czerwony, prawa, nr++, true);
        }
        return prawa + Mar;
    }

    // Samo zużycie i temperatura procesora. Reszta dopisków pojawia się tylko jako ostrzeżenie.
    static bool PokazDodatek(Wiersz x, int i) { return x.Dodatek != "" && (i == 0 || x.ZlyDodatek || x.ZoltyDodatek); }
    static bool SamRuch(Wiersz x, int i) { return i == NrNet && x.Wartosc.StartsWith("↓"); } // strzałki mówią same za siebie

    double UlozWasko(List<Tekst> l, ref int nr)
    {
        int znaki = 15; for (int i = 0; i < w.Length; i++) if (ust.Widac(w[i])) znaki = Math.Max(znaki, NazwaWiersza(i).Length + (i == NrPing ? 8 : 6));
        double prawa = Mar + znaki * Zn;
        for (int i = 0; i < w.Length; i++)
        {
            Wiersz x = w[i]; if (!ust.Widac(x)) continue; Color c = Barwa(x.ZlaWartosc, x.ZoltaWartosc, Zielony);
            if (SamRuch(x, i)) { Dodaj(l, x.Wartosc, c, Mar, nr++, false); continue; }
            Dodaj(l, NazwaWiersza(i), Barwa(x.ZlaWartosc || x.ZlyDodatek, x.ZoltaWartosc || x.ZoltyDodatek, Przygaszony), Mar, nr, false);
            DodajPasek(x, Mar, prawa, nr); Dodaj(l, x.Wartosc, c, prawa, nr++, true);
            if (PokazDodatek(x, i))
            {
                if (x.Dodatek.EndsWith("°C")) Dodaj(l, "TEMP.", Barwa(x.ZlyDodatek, x.ZoltyDodatek, Przygaszony), Mar, nr, false);
                Dodaj(l, x.Dodatek, Barwa(x.ZlyDodatek, x.ZoltyDodatek, Zielony), prawa, nr++, true);
            }
            if (x.Winny != "") Dodaj(l, "→ " + SkrocWinnego(x.Winny, znaki - 3), Czerwony, prawa, nr++, true);
        }
        return prawa + Mar;
    }

    // Miejsca na liczby mają stałą szerokość, żeby pasek nie skakał przy każdym odczycie. Za długi pasek łamie się na kolejne linie.
    double UlozPoziomo(List<Tekst> l, bool samo, ref int nr)
    {
        double max = (ZapisanyEkran() ?? Screen.PrimaryScreen).WorkingArea.Width / skala - 20, x0 = Mar, szer = 0;
        for (int i = 0; i < w.Length; i++)
        {
            Wiersz x = w[i]; if (!ust.Widac(x)) continue;
            string n = samo && SamRuch(x, i) ? "" : NazwaWiersza(i); bool karta = i >= 2 + Dyskow && i < NrPing;
            double zn = n == "" ? 0 : n.Length + 1.6; int zw = Math.Max(x.Wartosc.Length, i == NrNet ? 14 : i == NrPing ? 6 : 4);
            bool dodatek = samo ? PokazDodatek(x, i) : x.Dodatek != "" || karta;
            int zd = dodatek ? 1 + Math.Max(x.Dodatek.Length, i == 1 ? 7 : 4) : 0; string kto = x.Winny == "" ? "" : "→ " + x.Winny;
            double dl = (zn + zw + zd + (kto == "" ? 0 : 1 + kto.Length)) * Zn;
            if (x0 > Mar && x0 + dl + Mar + 4 > max) { nr++; x0 = Mar; }
            Dodaj(l, n, Barwa(x.ZlaWartosc || x.ZlyDodatek, x.ZoltaWartosc || x.ZoltyDodatek, Przygaszony), x0, nr, false);
            Color c = Barwa(x.ZlaWartosc, x.ZoltaWartosc, Zielony); double kw = x0 + (zn + zw) * Zn; DodajPasek(x, x0, kw + zd * Zn, nr);
            if (i == NrNet) Dodaj(l, x.Wartosc, c, x0 + zn * Zn, nr, false); else Dodaj(l, x.Wartosc, c, kw, nr, true);
            if (dodatek) Dodaj(l, x.Dodatek, Barwa(x.ZlyDodatek, x.ZoltyDodatek, Zielony), kw + zd * Zn, nr, true);
            if (kto != "") Dodaj(l, kto, Czerwony, kw + (zd + 1) * Zn, nr, false);
            szer = Math.Max(szer, x0 + dl); x0 += dl + 2 * Zn;
        }
        nr++; return szer + Mar + 4;
    }
#if !PRACA
    void PokazLacze()
    {
        if (oknoLacza != null) { Wyglad.NaWierzch(oknoLacza); return; }
        oknoLacza = new OknoLacza(ikonaOkien);
        oknoLacza.FormClosed += delegate { oknoLacza = null; };
        oknoLacza.Show();
    }

    void PokazInformacje()
    {
        if (oknoInf != null) { Wyglad.NaWierzch(oknoInf); return; }
        oknoInf = new OknoInformacje(ikonaOkien);
        oknoInf.FormClosed += delegate { oknoInf = null; };
        oknoInf.Show();
    }

    // nr: zakładka do otwarcia, -1 zostawia tę, która jest.
    void PokazPorzadki(int nr)
    {
        if (oknoPorz != null) { if (nr >= 0) oknoPorz.Pokaz(nr); Wyglad.NaWierzch(oknoPorz); return; }
        oknoPorz = new OknoPorzadki(ikonaOkien); if (nr >= 0) oknoPorz.Pokaz(nr);
        oknoPorz.FormClosed += delegate { oknoPorz = null; };
        oknoPorz.Show();
    }

    void PokazPlikiWindows() { PokazPorzadki(OknoPorzadki.Czyszczenie); oknoPorz.PokazPlikiWindows(); }

    // Po naprawie plików Windows pokazuje wynik, jeśli nie widać go w „Porządkach”. W trakcie gry czeka.
    void KoniecNaprawy()
    {
        while (!koniec && PelnyEkran()) Thread.Sleep(5000);
        Pokaz(delegate
        {
            if (NaprawaWindows.Trwa || !tray.Visible || oknoPorz != null && oknoPorz.WidacPlikiWindows) return;
            bool ok = NaprawaWindows.Udane; new OknoInfo(NaprawaWindows.Krotko, Podpowiedzi.Zlam(NaprawaWindows.Dlugo), "Pokaż wynik", PokazPlikiWindows, ok ? ikonaOkien : ikonaZle, ok).Show();
        });
    }

    // Raz na uruchomienie widgetu podpowiada sprzątanie, gdy na dysku z Windows robi się ciasno.
    void PodpowiedzSprzatanie(bool malo)
    {
        if (!malo || byloMalo || !tray.Visible || PelnyEkran()) return;
        byloMalo = true;
        new OknoInfo("Mało miejsca na " + Sprzet.Systemowy + ":", "Zostało mniej niż " + Progi.WolneNaCZolte + " GB wolnego miejsca.", "Otwórz Porządki", delegate { PokazPorzadki(OknoPorzadki.Czyszczenie); }, ikonaZle).Show();
    }

    // Sprawdza dysk chwilę po starcie i potem co godzinę; powiadamia najwyżej raz dziennie i nie w trakcie gry.
    void PilnujDysku()
    {
        Thread.Sleep(Zdrowie.Test ? 2000 : 60000);
        while (!koniec)
        {
            StanDysku s = null; try { s = Zdrowie.Odczytaj().Find(delegate(StanDysku y) { return Zdrowie.Problem(y) != null; }); } catch { }
            bool zly = s != null;
            Pokaz(delegate
            {
                chory = zly ? s : null;
                if (!zly || Zdrowie.DzisOstrzezono || !tray.Visible || PelnyEkran()) return;
                Zdrowie.ZapiszDzien(); PokazProblemDysku();
            });
            Thread.Sleep(3600000);
        }
    }

    OknoInfo oknoAnty;

    // Antywirus sprawdza co pół godziny, a gdy coś jest nie tak, co 5 minut. Ostrzega najwyżej raz dziennie i nie w trakcie gry.
    void PilnujAntywirusa()
    {
        StrazAntywirusa straz = new StrazAntywirusa(); bool test = StrazAntywirusa.Test; Thread.Sleep(test ? 1000 : 120000);
        while (!koniec)
        {
            Punkt p = StrazAntywirusa.Stan(); bool teraz = straz.Potwierdzony(p.Ocena);
            Pokaz(delegate
            {
                if (p.Ocena == Ocena.Dobrze && oknoAnty != null) { oknoAnty.Close(); return; } // już naprawione
                if (!teraz || oknoAnty != null || !test && Zdrowie.DzisAntywirus || !tray.Visible || PelnyEkran()) return;
                if (!test) Zdrowie.ZapiszAntywirus();
                oknoAnty = StrazAntywirusa.Okno(p.Ocena == Ocena.Zle, ikonaZle); oknoAnty.FormClosed += delegate { oknoAnty = null; }; oknoAnty.Show();
            });
            Thread.Sleep(test ? 1000 : straz.Podejrzany ? 300000 : 1800000);
        }
    }

    void PokazProblemDysku()
    {
        StanDysku s = chory; if (s == null) return;
        if (oknoDysk != null) { Wyglad.NaWierzch(oknoDysk); return; }
        string opis = Zdrowie.Problem(s); if (opis == null) { chory = null; return; }
        oknoDysk = new OknoInfo("Dysk " + s.Litery + " zgłasza problem", opis + "\n\nSkopiuj ważne pliki na zewnętrzny dysk lub do chmury." +
            (s.Litery.Length > 2 ? "\nKopiowanie między " + s.Litery + " nie pomoże, bo to ten sam dysk." : ""), "Rozumiem", delegate
        {
            Zdrowie.ZapiszBledy(s); // o tych błędach już wiadomo; następne ostrzeżenie dopiero, gdy ich przybędzie
            if (Zdrowie.Problem(s) == null) chory = null;
        }, ikonaZle);
        oknoDysk.FormClosed += delegate { oknoDysk = null; };
        oknoDysk.Show();
    }

    static readonly string[] NieGry = { "chrome", "msedge", "firefox", "brave", "opera", "vlc", "explorer", "claude" };

    // Gra = program na pełnym ekranie, który mocno używa głównej karty graficznej.
    void SledzGre(Czujniki c)
    {
        if (gra == null)
        {
            uint pid = 0; string nazwa = "";
            if (Program.TestPid != 0) { pid = (uint)Program.TestPid; nazwa = "Gra testowa"; }
            else if (c.UzycieGpu >= 20 && PelnyEkran())
            {
                IntPtr h = Win.GetForegroundWindow(); Win.GetWindowThreadProcessId(h, out pid);
                StringBuilder s = new StringBuilder(64); Win.GetWindowText(h, s, 64); nazwa = s.ToString();
            }
            if (pid == 0) return;
            try
            {
                using (System.Diagnostics.Process p = System.Diagnostics.Process.GetProcessById((int)pid))
                {
                    if (Array.IndexOf(NieGry, p.ProcessName.ToLowerInvariant()) >= 0) return;
                    if (nazwa.Trim() == "") nazwa = p.ProcessName;
                }
            }
            catch { return; }
            Gra n = new Gra(); n.Pid = (int)pid; n.Nazwa = nazwa; gra = n;
        }
        Gra g = gra;
        bool dziala = true;
        try { System.Diagnostics.Process.GetProcessById(g.Pid).Dispose(); } catch { dziala = false; }
        if (dziala)
        {
            g.TempCpu = Math.Max(g.TempCpu, c.TempCpu); g.TempGpu = Math.Max(g.TempGpu, c.TempGpu); g.Ram = Math.Max(g.Ram, c.Ram);
            return;
        }
        gra = null; g.Koniec = DateTime.Now;
        if (Program.TestPid == 0 && (g.Koniec - g.Start).TotalMinutes < 3) return; // krótkie uruchomienia pomijam
        Program.TestPid = 0; ostatnia = g;
        if (ust.Podsumowanie) PokazPodsumowanie();
    }

    void PokazPodsumowanie()
    {
        if (ostatnia == null) return;
        if (oknoPods != null) oknoPods.Close();
        OknoPodsumowania o = oknoPods = new OknoPodsumowania(ostatnia, skala, Wyglad.Menu, Zielony, Zolty, Czerwony, Przygaszony);
        o.FormClosed += delegate { if (oknoPods == o) oknoPods = null; };
        Rectangle e = Screen.FromRectangle(Bounds).WorkingArea; Size z = o.PreferredSize;
        int y = Top - z.Height - S(8); if (y < e.Top) y = Bottom + S(8);
        o.Location = new Point(Math.Max(e.Left, Math.Min(Right - z.Width, e.Right - z.Width)), Math.Max(e.Top, Math.Min(y, e.Bottom - z.Height)));
        o.Show();
    }

#endif
    void ZapamietajMiejsce()
    {
        Screen s = Screen.FromRectangle(Bounds); Rectangle e = s.Bounds;
        ust.WlasnaPozycja = true; ust.Ekran = s.DeviceName;
        ust.Prawy = Left + Width / 2 > e.Left + e.Width / 2; ust.Dolny = Top + Height / 2 > e.Top + e.Height / 2;
        ust.Dx = Math.Max(0, ust.Prawy ? e.Right - Right : Left - e.Left);
        ust.Dy = Math.Max(0, ust.Dolny ? e.Bottom - Bottom : Top - e.Top);
        ust.Zapisz(); Ustaw(); if (oknoUst != null) oknoUst.PokazMiejsce();
    }

    // Numer z listy miejsc; ostatnia pozycja na liście oznacza „zostań tam, gdzie teraz”.
    void UstawMiejsce(int n)
    {
        if (n >= Ustawienia.Miejsca.Length) { ZapamietajMiejsce(); return; }
        ust.Ekran = Screen.FromRectangle(Bounds).DeviceName; ust.WlasnaPozycja = false; ust.Miejsce = n; ust.Zapisz(); Ustaw();
    }

    void PokazUstawienia()
    {
        if (oknoUst != null) { Wyglad.NaWierzch(oknoUst); return; }
        oknoUst = new OknoUstawien(ust, w, delegate { ust.Zapisz(); Ustaw(); Widocznosc(); },
            UstawMiejsce, ZmienSkrot, ikonaOkien);
#if !PRACA
        oknoUst.Pomoc = delegate { PokazPorzadki(OknoPorzadki.Pomoc); }; oknoUst.Aktualizuj = PokazAktualizacje;
#else
        oknoUst.Pomoc = PokazPomoc;
#endif
        oknoUst.FormClosed += delegate { oknoUst = null; Edycja(false); };
        ukryty = false; Edycja(true);
        oknoUst.Show(); Wyglad.NaWierzch(oknoUst);
    }

#if !PRACA
    OknoAktualizacji oknoAkt;
    void PokazAktualizacje()
    {
        if (oknoAkt != null) { Wyglad.NaWierzch(oknoAkt); return; }
        oknoAkt = new OknoAktualizacji(ikonaOkien, delegate { return NaprawaWindows.Trwa || oknoPorz != null && oknoPorz.Pracuje; }, Close); oknoAkt.FormClosed += delegate { oknoAkt = null; }; oknoAkt.Show();
    }
#else
    OknoPomocy oknoPom;
    void PokazPomoc()
    {
        if (oknoPom != null) { Wyglad.NaWierzch(oknoPom); return; }
        oknoPom = new OknoPomocy(ikonaOkien); oknoPom.FormClosed += delegate { oknoPom = null; }; oknoPom.Show();
    }
#endif
    bool WlaczSkrot(Keys s)
    {
        Win.UnregisterHotKey(Handle, 1);
        if (s == Keys.None) return true;
        uint mod = 0x4000; // bez powtarzania przy przytrzymaniu
        if ((s & Keys.Alt) != 0) mod |= 1; if ((s & Keys.Control) != 0) mod |= 2; if ((s & Keys.Shift) != 0) mod |= 4;
        return Win.RegisterHotKey(Handle, 1, mod, (uint)(s & Keys.KeyCode));
    }

    string ZmienSkrot(Keys s)
    {
        if (!WlaczSkrot(s)) { WlaczSkrot(ust.Skrot); return "Ten skrót zajął już inny program, wybierz inny."; }
        ust.Skrot = s; ust.Zapisz(); return null;
    }

    // Skrót chowa widoczny widget, a schowany pokazuje, także na pełnym ekranie.
    void Przelacz()
    {
        if (Visible) { ukryty = true; mimoPelnego = false; } else { ukryty = false; mimoPelnego = PelnyEkran(); }
        Widocznosc();
    }

    // W trybie edycji widget reaguje na mysz i ma ramkę; normalnie kliknięcia przez niego przechodzą.
    void Edycja(bool tak)
    {
        edycja = tak;
        Win.SetWindowLongPtr(Handle, -20, new IntPtr(CreateParams.ExStyle | 0x8));
        Rysuj(); Widocznosc();
    }

    protected override void WndProc(ref Message m)
    {
        if (edycja && m.Msg == 0x84) { m.Result = new IntPtr(2); return; } // cały widget działa jak pasek tytułu
        if (m.Msg == 0xA3) return;                                         // bez maksymalizacji dwuklikiem
        if (m.Msg == 0x312) { Przelacz(); return; }                        // skrót klawiszowy
        if (m.Msg == 0x231) przeciagany = true; else if (m.Msg == 0x232) przeciagany = false;
        base.WndProc(ref m);
        if (edycja && m.Msg == 0x232) ZapamietajMiejsce();                 // koniec przeciągania
    }
    static Icon Kropka(Color c)
    {
        using (Bitmap b = new Bitmap(32, 32))
        {
            using (Graphics g = Graphics.FromImage(b))
            using (SolidBrush s = new SolidBrush(c))
            { g.SmoothingMode = SmoothingMode.AntiAlias; g.FillEllipse(s, 4, 4, 24, 24); }
            return Icon.FromHandle(b.GetHicon());
        }
    }

    void Menu_()
    {
        ContextMenuStrip m = new ContextMenuStrip();
        ToolStripMenuItem pokaz = new ToolStripMenuItem("Pokazuj zegary"); pokaz.Checked = true;
        pokaz.Click += delegate { ukryty = !ukryty; Widocznosc(); };
#if !PRACA
        ToolStripMenuItem inf = new ToolStripMenuItem("Informacje o systemie…"); inf.Click += delegate { PokazInformacje(); };
        ToolStripMenuItem porz = new ToolStripMenuItem("Porządki…"); porz.Click += delegate { PokazPorzadki(-1); };
        ToolStripMenuItem dys = new ToolStripMenuItem("Problem z dyskiem…"); dys.ForeColor = Wyglad.Prosty ? Color.Firebrick : Color.FromArgb(255, 120, 110); dys.Click += delegate { PokazProblemDysku(); };
        ToolStripMenuItem lacze = new ToolStripMenuItem("Test internetu…"); lacze.Click += delegate { PokazLacze(); };
        ToolStripMenuItem pomoc = new ToolStripMenuItem("Pomoc…"); pomoc.Click += delegate { PokazPorzadki(OknoPorzadki.Pomoc); };
        ToolStripMenuItem akt = new ToolStripMenuItem("Aktualizuj widget…"); akt.Click += delegate { PokazAktualizacje(); };
        m.Opening += delegate { pokaz.Checked = !ukryty; dys.Visible = chory != null; };
#else
        ToolStripMenuItem pomoc = new ToolStripMenuItem("Pomoc…"); pomoc.Click += delegate { PokazPomoc(); };
        m.Opening += delegate { pokaz.Checked = !ukryty; };
#endif
        ToolStripMenuItem ustaw = new ToolStripMenuItem("Ustawienia zegarów…"); ustaw.Font = new Font(ustaw.Font, FontStyle.Bold);
        ustaw.Click += delegate { PokazUstawienia(); };
        ToolStripMenuItem zamknij = new ToolStripMenuItem("Zamknij widget");
#if !PRACA
        zamknij.Click += delegate { if (oknoPorz != null && oknoPorz.Pracuje) { PokazPorzadki(-1); oknoPorz.Poczekaj(); } else Close(); };
#else
        zamknij.Click += delegate { Close(); };
#endif
#if !PRACA
        m.Items.AddRange(new ToolStripItem[] { dys, porz, lacze, inf, new ToolStripSeparator(), ustaw, pokaz, pomoc, akt, new ToolStripSeparator(), zamknij });
#else
        m.Items.AddRange(new ToolStripItem[] { ustaw, pokaz, pomoc, new ToolStripSeparator(), zamknij });
#endif
        Wyglad.UbierzMenu(m); ustaw.Font = new Font(m.Font, FontStyle.Bold); tray.ContextMenuStrip = m; tray.Icon = ikonaOk; tray.Text = "Widget stanu komputera"; tray.Visible = true;
        tray.DoubleClick += delegate { PokazUstawienia(); };
    }
    // Przezroczysty dla myszy, bez paska zadań i bez zabierania aktywności innym oknom.
    protected override CreateParams CreateParams
    {
        get { CreateParams c = base.CreateParams; c.ExStyle |= 0x80 | 0x80000 | 0x08000000 | (edycja ? 0 : 0x20); if (edycja) c.ExStyle &= ~0x20; return c; }
    }
    protected override bool ShowWithoutActivation { get { return true; } }

    bool PelnyEkran()
    {
        IntPtr h = Win.GetForegroundWindow(); Win.RECT r;
        if (h == IntPtr.Zero || !Win.GetWindowRect(h, out r)) return false;
        StringBuilder s = new StringBuilder(64); Win.GetClassName(h, s, 64);
        string c = s.ToString();
        if (c == "Progman" || c == "WorkerW" || c == "XamlExplorerHostIslandWindow" || c == "Windows.UI.Core.CoreWindow") return false;
        Rectangle e = Screen.FromRectangle(Bounds).Bounds;
        return r.L <= e.Left && r.T <= e.Top && r.R >= e.Right && r.B >= e.Bottom;
    }

    void Widocznosc()
    {
        bool pelny = PelnyEkran(); if (!pelny) mimoPelnego = false;
        bool v = zrzut != null || (!ukryty && (edycja || ust.WGrach || mimoPelnego || !pelny));
        if (Visible != v) Visible = v;
        if (v) Win.SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x1 | 0x2 | 0x10);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e); Rysuj();
#if !PRACA
        Watek(Pomiary); Watek(Siec); if (zrzut == null) { Watek(PilnujDysku); Watek(PilnujAntywirusa); NaprawaWindows.Koniec += KoniecNaprawy; }
        if (Program.PoAktualizacji) tray.ShowBalloonTip(5000, "Widget zaktualizowany", "Masz teraz wersję " + NowaWersja.Napis(NowaWersja.Moja) + ".", ToolTipIcon.Info);
        if (zrzut == null && Program.Zwykly && ust.Nowe) { OknoPowitalne pow = new OknoPowitalne(ikonaOkien); pow.FormClosed += delegate { ust.Nowe = false; ust.Zapisz(); }; pow.Show(); }
#else
        Watek(Pomiary); Watek(Siec);
#endif
#if !PRACA
        if (zrzut == null && Program.TestPid == 0 && !WlaczSkrot(ust.Skrot))
#else
        if (zrzut == null && !WlaczSkrot(ust.Skrot))
#endif
            tray.ShowBalloonTip(5000, "Widget stanu", "Skrót " + PoleSkrotu.Nazwa(ust.Skrot) + " zajął inny program. Zmień go w ustawieniach.", ToolTipIcon.Info);
        if (zrzut == null) Watek(delegate
        {
            // Ponowne uruchomienie programu (np. skrótem) otwiera ustawienia.
#if !PRACA
            WaitHandle[] s = { Program.Sygnal, Program.SygnalPorzadki, Program.SygnalAutostart };
#else
            while (true) { Program.Sygnal.WaitOne(); Pokaz(PokazUstawienia); }
#endif
#if !PRACA
            while (true) { int n = WaitHandle.WaitAny(s); if (n == 0) Pokaz(PokazUstawienia); else if (n == 1) Pokaz(delegate { PokazPorzadki(-1); }); else Pokaz(delegate { PokazPorzadki(OknoPorzadki.Autost); }); }
#endif
        });
    }

    static void Watek(ThreadStart f)
    {
        Thread t = new Thread(f); t.IsBackground = true; t.Priority = ThreadPriority.BelowNormal; t.Start();
    }

    void Pomiary()
    {
        Czujniki c = new Czujniki(); Ruch ruch = new Ruch(); int n = 0;
        while (!koniec)
        {
            Thread.Sleep(n == 0 ? 800 : Progi.CoIleMs);
            Wiersz[] x = new Wiersz[w.Length]; for (int i = 0; i < x.Length; i++) x[i] = new Wiersz("", "");
            Wiersz[] dyski = new Wiersz[Dyskow], karty = new Wiersz[Kart];
            Array.Copy(x, 2, dyski, 0, Dyskow); Array.Copy(x, 2 + Dyskow, karty, 0, Kart);
            try { c.Odczytaj(x[0], x[1], dyski, karty); } catch { continue; }
            Wiersz net = x[NrNet]; net.Wartosc = ruch.Odczytaj();
            if (brakSieci) { net.Wartosc = "BRAK"; net.ZlaWartosc = true; }
            n++; int nr = n;
            Pokaz(delegate
            {
                for (int i = 0; i < x.Length; i++) if (i != NrPing) Wpisz(w[i], x[i]); // ping mierzy osobny wątek
                Size rozmiar; Uloz(out rozmiar); if (!przeciagany && Size != rozmiar) Ustaw(); else Rysuj();
#if !PRACA
                Widocznosc(); SledzGre(c); int sys = Sprzet.Dyski.IndexOf(Sprzet.Systemowy); if (sys >= 0) PodpowiedzSprzatanie(dyski[sys].ZoltyDodatek);
#else
                Widocznosc();
#endif
                if (zrzut != null && nr == 6) Zapisz();
            });
        }
    }

    void Siec()
    {
        int bledy = 0;
        using (Odpowiedz o = new Odpowiedz("1.1.1.1", "8.8.8.8"))
            while (!koniec)
            {
#if !PRACA
                if (!ust.Widac(w[NrPing]) && !ust.Widac(w[NrNet]) && gra == null) { brakSieci = false; bledy = 0; Thread.Sleep(1000); continue; }
#else
                if (!ust.Widac(w[NrPing])) { brakSieci = false; bledy = 0; Thread.Sleep(1000); continue; }
#endif
                long ms = o.Zmierz();
                bledy = ms >= 0 ? 0 : bledy + 1;
                Wiersz a = new Wiersz("", ms >= 0 ? ms + " ms" : "brak");
                a.ZlaWartosc = ms < 0 || ms >= Progi.Ping; a.ZoltaWartosc = ms >= Progi.PingZolty;
#if !PRACA
                Gra gr = gra;
                if (gr != null)
                {
                    if (ms < 0) gr.PingBrak++;
                    else { gr.PingMax = Math.Max(gr.PingMax, ms); gr.PingSuma += ms; gr.PingIle++; }
                }
#endif
                brakSieci = bledy >= 2;
                Pokaz(delegate { Wpisz(w[NrPing], a); });
                Thread.Sleep(3000);
            }
    }

    void Pokaz(MethodInvoker f) { try { if (!koniec) BeginInvoke(f); } catch { } }

    void Wpisz(Wiersz cel, Wiersz z)
    {
        cel.Wartosc = z.Wartosc; cel.Dodatek = z.Dodatek;
        cel.ZoltaWartosc = z.ZoltaWartosc; cel.ZoltyDodatek = z.ZoltyDodatek; cel.Winny = z.Winny;
#if !PRACA
        if (Program.TestZolty) cel.ZoltyDodatek = true;
#endif
        cel.ZlaWartosc = z.ZlaWartosc || alarm; cel.ZlyDodatek = z.ZlyDodatek || alarm;
#if !PRACA
        bool zle = chory != null; for (int n = 0; n < w.Length; n++) zle |= ust.Widac(w[n]) && (w[n].ZlaWartosc || w[n].ZlyDodatek);
#else
        bool zle = false; for (int n = 0; n < w.Length; n++) zle |= ust.Widac(w[n]) && (w[n].ZlaWartosc || w[n].ZlyDodatek);
#endif
        Icon i = zle ? ikonaZle : ikonaOk; if (tray.Visible && tray.Icon != i) tray.Icon = i;
    }

    // Rysuje całe okno z półprzezroczystym tłem i w pełni widocznymi napisami.
    Bitmap Obraz()
    {
        Bitmap b = new Bitmap(Width, Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        using (Graphics g = Graphics.FromImage(b))
        using (GraphicsPath p = new GraphicsPath())
        using (SolidBrush tlo = new SolidBrush(Color.FromArgb(255 * (100 - ust.Przezroczystosc) / 100, styl.Tlo)))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAlias;
            int r = S(16), sz = Width - 1, wy = Height - 1;
            p.AddArc(0, 0, r, r, 180, 90); p.AddArc(sz - r, 0, r, r, 270, 90);
            p.AddArc(sz - r, wy - r, r, r, 0, 90); p.AddArc(0, wy - r, r, r, 90, 90);
            p.CloseFigure(); g.FillPath(tlo, p);
            if (edycja) using (Pen ramka = new Pen(Zielony, 2 * skala)) g.DrawPath(ramka, p);
            Size z; List<Tekst> napisy = Uloz(out z);
            foreach (Pasek q in paski)
                using (SolidBrush t1 = new SolidBrush(Color.FromArgb(styl.Jasny ? 60 : 70, styl.Opisy))) using (SolidBrush t2 = new SolidBrush(Kolor(q.C)))
                { float py = S(q.Y), ps = (float)(q.Szer * skala), pg = Math.Max(2, S(3)); g.FillRectangle(t1, S(q.X), py, ps, pg); g.FillRectangle(t2, S(q.X), py, ps * q.Ile / 100f, pg); }
            foreach (Tekst x in napisy) if (x.S != "") Napis(g, x.S, Kolor(x.C), S(x.X), S(x.Y), x.DoPrawej);
        }
        return b;
    }

    // Ciemna obwódka, żeby napis był czytelny także na jasnym tle.
    void Napis(Graphics g, string s, Color c, float x, float y, bool doPrawej)
    {
        using (GraphicsPath p = new GraphicsPath())
        using (StringFormat f = new StringFormat())
        using (Pen obwodka = new Pen(styl.Obwodka, 3 * skala))
        using (SolidBrush b = new SolidBrush(c))
        {
            if (doPrawej) f.Alignment = StringAlignment.Far;
            obwodka.LineJoin = LineJoin.Round;
            bool klasyczna = styl.Kroj == "Consolas"; if (!klasyczna) { p.FillMode = FillMode.Winding; y += 2 * skala; } // ta czcionka ma nachodzące na siebie kreski i leży wyżej
            p.AddString(s, font.FontFamily, (int)FontStyle.Bold, font.Size, new PointF(x, y), f);
            if (!klasyczna) // litery różnej szerokości: za długi napis zwężam do miejsca, które przewidział układ
            {
                float max = (float)(s.Length * Zn * skala), ma = p.GetBounds().Width;
                if (ma > max) using (Matrix m = new Matrix()) { m.Translate(x, 0); m.Scale(max / ma, 1); m.Translate(-x, 0); p.Transform(m); }
            }
            g.DrawPath(obwodka, p); g.FillPath(b, p);
        }
    }

    void Rysuj()
    {
        if (!IsHandleCreated) return;
        using (Bitmap b = Obraz())
        {
            IntPtr ekran = Win.GetDC(IntPtr.Zero), dc = Win.CreateCompatibleDC(ekran), h = b.GetHbitmap(Color.FromArgb(0));
            IntPtr stary = Win.SelectObject(dc, h);
            Win.PUNKT rozmiar = new Win.PUNKT(), zero = new Win.PUNKT(); rozmiar.X = b.Width; rozmiar.Y = b.Height;
            Win.BLEND bl = new Win.BLEND(); bl.Alpha = 255; bl.Format = 1;
            Win.UpdateLayeredWindow(Handle, ekran, IntPtr.Zero, ref rozmiar, dc, ref zero, 0, ref bl, 2);
            Win.SelectObject(dc, stary); Win.DeleteObject(h); Win.DeleteDC(dc); Win.ReleaseDC(IntPtr.Zero, ekran);
        }
    }

    void Zapisz()
    {
        using (Bitmap b = Obraz()) b.Save(zrzut);
        Close();
    }
    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        koniec = true; tray.Visible = false; tray.Dispose(); base.OnFormClosed(e);
    }
}

static class Program
{
#if !PRACA
    public static EventWaitHandle Sygnal, SygnalPorzadki, SygnalAutostart;
    public static int TestPid; public static bool PoAktualizacji; public static bool TestZolty, Zwykly; // Zwykly: uruchomił go człowiek, a nie Windows albo test

    [STAThread]
    static void Main(string[] a)
    {
        // Uruchamiane po zgodzie administratora: jedna zmiana w autostarcie i koniec.
        if (a.Length == 2 && a[0] == "--zmien-start") { Environment.Exit(Start.ZmienJakoAdministrator(a[1])); return; }
        if (a.Length == 2 && a[0] == "--popraw-ustawienie") { Environment.Exit(Bezpieczenstwo.JakoAdministrator(a[1])); return; }
        if (a.Length == 1 && a[0] == "--punkt-przywracania") { Environment.Exit(PunktPrzywracania.JakoAdministrator()); return; }
        if (a.Length == 2 && a[0] == "--pasek-wiadomosci") { Environment.Exit(Dodatki.PasekJakoAdministrator(a[1])); return; }
        if (a.Length == 3 && a[0] == "--szukanie-w-internecie") { Environment.Exit(Dodatki.SzukanieJakoAdministrator(a[1], a[2])); return; }
        if (a.Length == 3 && a[0] == "--pliki-windows") { Environment.Exit(NaprawaWindows.JakoAdministrator(a[1], a[2])); return; }
        bool poAkt = a.Length == 2 && a[0] == "--po-aktualizacji"; if (poAkt) NowaWersja.Dokoncz(a[1]);
        // Tryb testowy: --zrzut plik.png [--alarm]
        string zrzut = null; bool alarm = false, auto = poAkt || Array.IndexOf(a, "--autostart") >= 0;
        for (int i = 0; i < a.Length; i++)
        { if (a[i] == "--alarm") alarm = true; if (a[i] == "--test-dysk") Zdrowie.Test = true; if (a[i] == "--test-antywirus") StrazAntywirusa.Test = true;
          if (a[i] == "--test-pid" && i + 1 < a.Length) TestPid = int.Parse(a[i + 1]);
          if (a[i] == "--test-progi") { Progi.Procesor = 5; Progi.Pamiec = 5; TestZolty = true; } if (a[i] == "--zrzut" && i + 1 < a.Length) zrzut = a[++i]; }
        int sp = Array.IndexOf(a, "--test-sprzet"); Sprzet.Wykryj(sp >= 0 && sp + 1 < a.Length ? a[sp + 1] : null);
        bool pierwszy;
        using (Mutex m = new Mutex(true, zrzut == null && TestPid == 0 && !Zdrowie.Test && !StrazAntywirusa.Test && sp < 0 ? "WidgetStanuKomputera" : "WidgetStanuTest" + Guid.NewGuid(), out pierwszy))
        {
            Sygnal = new EventWaitHandle(false, EventResetMode.AutoReset, "WidgetStanuUstawienia");
            SygnalPorzadki = new EventWaitHandle(false, EventResetMode.AutoReset, "WidgetStanuPorzadki");
            SygnalAutostart = new EventWaitHandle(false, EventResetMode.AutoReset, "WidgetStanuAutostart");
            if (Array.IndexOf(a, "--okno-autostart") >= 0) { SygnalAutostart.Set(); auto = true; }
            if (Array.IndexOf(a, "--porzadki") >= 0) { SygnalPorzadki.Set(); auto = true; }
            if (!pierwszy) { if (!auto) Sygnal.Set(); return; }
            Win.SetProcessDPIAware();
            Application.EnableVisualStyles();
            Zwykly = !auto && !alarm && TestPid == 0 && sp < 0 && !Zdrowie.Test && !StrazAntywirusa.Test;
            PoAktualizacji = poAkt; Application.Run(new Okno(alarm, zrzut));
        }
    }
#else
    public static EventWaitHandle Sygnal;

    [STAThread]
    static void Main()
    {
        bool pierwszy;
        using (Mutex m = new Mutex(true, "WidgetDoPracy", out pierwszy))
        {
            Sygnal = new EventWaitHandle(false, EventResetMode.AutoReset, "WidgetDoPracyUstawienia");
            if (!pierwszy) { Sygnal.Set(); return; } // drugie uruchomienie tylko otwiera ustawienia
            Win.SetProcessDPIAware(); Sprzet.Wykryj(null);
            Application.EnableVisualStyles();
            Application.Run(new Okno(false, null));
        }
    }
#endif
}