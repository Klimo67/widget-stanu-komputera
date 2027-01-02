// Okno „Test internetu”: ping, pobieranie i wysyłanie. Rusza tylko po kliknięciu, bo zużywa dużo danych.
// Mierzy połączenie z serwerami Cloudflare; wysyłane są same zera, żadnych danych z komputera.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Threading;
using System.Windows.Forms;

class WynikPingu
{
    public int Ile, Brak; public double Suma, Skoki; double ostatni = -1;
    public void Dodaj(double ms) { Ile++; if (ms < 0) { Brak++; return; } Suma += ms; if (ostatni >= 0) Skoki += Math.Abs(ms - ostatni); ostatni = ms; }
    public bool Jest { get { return Ile > Brak; } }
    public double Srednia { get { return Suma / Math.Max(1, Ile - Brak); } }
    public double Wahania { get { return Skoki / Math.Max(1, Ile - Brak - 1); } }
}

class TestLacza
{
    const string Adres = "https://speed.cloudflare.com/"; const int Polaczen = 6, Rozruch = 1500, Pomiar = 6000;
    public volatile bool Stop; public string Blad; public WynikPingu Spokojny = new WynikPingu(), Obciazony = new WynikPingu();
    public double Pobieranie, Wysylanie; public long Dane; // Mb/s i wszystkie przesłane bajty
    readonly List<HttpWebRequest> otwarte = new List<HttpWebRequest>(); long licznik;

    public void Przerwij() { Stop = true; Zamknij(); }
    void Zamknij() { HttpWebRequest[] l; lock (otwarte) l = otwarte.ToArray(); foreach (HttpWebRequest r in l) try { r.Abort(); } catch { } }

    static void Pinguj(WynikPingu w, int ile, int odstep, Func<bool> koniec)
    {
        using (Odpowiedz o = new Odpowiedz("1.1.1.1"))
            for (int i = 0; i < ile && !koniec(); i++)
            {
                double ms = o.Zmierz();
                w.Dodaj(ms); Thread.Sleep(odstep);
            }
    }

    // etap: 0 ping, 1 pobieranie, 2 wysyłanie; wartość to bieżący wynik
    public void Uruchom(Action<int, double> postep)
    {
        ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; // TLS 1.2
        postep(0, 0); Pinguj(Spokojny, 12, 120, delegate { return Stop; });
        if (Stop) return;
        Pobieranie = Mierz(false, postep); if (Stop || Pobieranie < 0) return;
        Wysylanie = Mierz(true, postep);
    }

    double Mierz(bool wysylanie, Action<int, double> postep)
    {
        bool[] dosc = new bool[1]; licznik = 0; string blad = null; int dzialaja = Polaczen; double wynik = 0;
        for (int i = 0; i < Polaczen; i++)
        {
            Thread t = new Thread((ThreadStart)delegate
            {
                try { while (!Stop && !Volatile.Read(ref dosc[0])) if (wysylanie) Wyslij(dosc); else Pobierz(dosc); }
                catch (WebException e) { HttpWebResponse o = e.Response as HttpWebResponse; if (!Volatile.Read(ref dosc[0])) blad = o != null && (int)o.StatusCode == 429 ? "Serwer testowy prosi o przerwę. Spróbuj ponownie za kilka minut." : "Nie ma połączenia z serwerem testowym."; }
                catch { if (!Volatile.Read(ref dosc[0])) blad = "Połączenie zostało przerwane."; }
                Interlocked.Decrement(ref dzialaja);
            });
            t.IsBackground = true; t.Start();
        }
        Thread p = new Thread((ThreadStart)delegate { Thread.Sleep(Rozruch); Pinguj(Obciazony, 100, 200, delegate { return Stop || Volatile.Read(ref dosc[0]); }); }); p.IsBackground = true; p.Start();

        // Liczę dopiero po rozpędzeniu się łącza, bo początek zawsze jest wolniejszy.
        Stopwatch z = Stopwatch.StartNew(); while (!Stop && Interlocked.Read(ref licznik) == 0 && z.ElapsedMilliseconds < 10000 && Volatile.Read(ref dzialaja) > 0) Thread.Sleep(20);
        z.Restart(); long start = 0; double od = 0;
        while (!Stop && Volatile.Read(ref dzialaja) > 0)
        {
            Thread.Sleep(200); double ms = z.Elapsed.TotalMilliseconds; long b = Interlocked.Read(ref licznik);
            if (od == 0) { postep(wysylanie ? 2 : 1, b * 8 / 1000.0 / ms); if (ms >= Rozruch) { od = ms; start = b; } continue; }
            wynik = (b - start) * 8 / 1000.0 / (ms - od); postep(wysylanie ? 2 : 1, wynik);
            if (ms - od >= Pomiar) break;
        }
        bool pelny = od > 0 && z.Elapsed.TotalMilliseconds - od >= Pomiar; Volatile.Write(ref dosc[0], true); Zamknij(); p.Join(1500);
        Dane += Interlocked.Read(ref licznik);
        if (!pelny && !Stop) { Blad = blad ?? "Nie udało się dokończyć pomiaru."; return -1; }
        return wynik;
    }

    HttpWebRequest Nowe(string sciezka)
    {
        HttpWebRequest r = (HttpWebRequest)WebRequest.Create(Adres + sciezka); r.Proxy = null; r.Timeout = 10000; r.ReadWriteTimeout = 10000; r.UserAgent = "Mozilla/5.0"; r.KeepAlive = true;
        r.ServicePoint.ConnectionLimit = Polaczen * 2; r.ServicePoint.Expect100Continue = false; lock (otwarte) otwarte.Add(r); return r;
    }
    void Koniec(HttpWebRequest r) { lock (otwarte) otwarte.Remove(r); }

    void Pobierz(bool[] dosc)
    {
        HttpWebRequest r = Nowe("__down?bytes=50000000"); byte[] b = new byte[65536];
        try { using (WebResponse o = r.GetResponse()) using (Stream s = o.GetResponseStream()) { int n; while (!Stop && !Volatile.Read(ref dosc[0]) && (n = s.Read(b, 0, b.Length)) > 0) Interlocked.Add(ref licznik, n); if (Stop || Volatile.Read(ref dosc[0])) r.Abort(); } }
        finally { Koniec(r); }
    }

    void Wyslij(bool[] dosc)
    {
        const int Razem = 25000000; HttpWebRequest r = Nowe("__up"); byte[] b = new byte[32768];
        r.Method = "POST"; r.ContentType = "application/octet-stream"; r.ContentLength = Razem; r.AllowWriteStreamBuffering = false;
        try
        {
            Stream s = r.GetRequestStream();
            for (int i = 0; i < Razem; ) { if (Stop || Volatile.Read(ref dosc[0])) { r.Abort(); return; } int n = Math.Min(b.Length, Razem - i); s.Write(b, 0, n); i += n; Interlocked.Add(ref licznik, n); }
            s.Close(); using (r.GetResponse()) { }
        }
        finally { Koniec(r); }
    }

    public static string Szybkosc(double x) { return x.ToString(x < 10 ? "0.0" : "0") + " Mb/s"; }

    public string Ocena()
    {
        if (!Spokojny.Jest) return "Ping nie odpowiada, więc nie ocenię łącza do gier.";
        double strata = 100.0 * Spokojny.Brak / Spokojny.Ile;
        if (strata >= 5) return "Część pakietów ginie, w grach może szarpać. Jeśli to Wi-Fi, spróbuj kabla.";
        if (Spokojny.Srednia >= Progi.Ping || Spokojny.Wahania >= 30) return "Ping jest wysoki albo skacze, w grach będzie to czuć. Jeśli to Wi-Fi, spróbuj kabla.";
        if (Obciazony.Jest && Obciazony.Srednia - Spokojny.Srednia >= 50) return "Ping jest dobry, ale mocno rośnie, gdy coś się pobiera. Nie pobieraj nic podczas gry.";
        if (Pobieranie < 10) return "Ping jest dobry do gier, ale pobieranie jest wolne.";
        return "Łącze jest w porządku, także do gier online.";
    }
}

class OknoLacza : Form
{
    static readonly string[] Nazwy = { "Ping", "Pobieranie", "Wysyłanie", "Ping przy zajętym łączu", "Połączenie" };
    readonly Label[] pola = new Label[Nazwy.Length]; readonly Label stan = new Label(); readonly Button start = new Button(); readonly ZnakPracy znak;
    public TestLacza Test; public bool Trwa;

    public OknoLacza(Icon ikona)
    {
        Text = "Test internetu"; Icon = ikona; Font = new Font("Segoe UI", 10); TopMost = true; MaximizeBox = false; FormBorderStyle = FormBorderStyle.FixedDialog;
        AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink; StartPosition = FormStartPosition.CenterScreen; Padding = new Padding(14);
        float sk; using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) sk = g.DpiX / 96f;
        FlowLayoutPanel p = new FlowLayoutPanel(); p.FlowDirection = FlowDirection.TopDown; p.WrapContents = false; p.AutoSize = true; p.AutoSizeMode = AutoSizeMode.GrowAndShrink; p.Location = new Point(14, 14);
        Wyglad.Tytul(p, "Test internetu", "Szybkość i opóźnienie Twojego łącza"); znak = new ZnakPracy(sk); znak.Size = new Size((int)(430 * sk), (int)(40 * sk)); znak.Margin = new Padding(3, 0, 3, 10); p.Controls.Add(znak);
        TableLayoutPanel t = new TableLayoutPanel(); Wyglad.Linie(t); t.ColumnCount = 2; t.AutoSize = true; t.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        t.ColumnStyles.Add(new ColumnStyle()); t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 230 * sk));
        for (int i = 0; i < Nazwy.Length; i++)
        {
            Label a = new Label(); a.Text = Nazwy[i]; a.AutoSize = true; a.Anchor = AnchorStyles.Left; a.Margin = new Padding(3, 5, 20, 5);
            Label b = pola[i] = new Label(); b.Text = "–"; b.AutoSize = true; b.Anchor = AnchorStyles.Left; b.Margin = new Padding(3, 5, 3, 5); b.Font = new Font("Segoe UI", i < 3 ? 13 : 10, FontStyle.Bold);
            t.Controls.Add(a, 0, i); t.Controls.Add(b, 1, i);
        }
        p.Controls.Add(t); pola[4].Text = Ruch.Opis();
        stan.AutoSize = true; stan.MaximumSize = new Size((int)(430 * sk), 0); stan.MinimumSize = new Size(0, (int)(62 * sk)); stan.Margin = new Padding(3, 8, 3, 8);
        stan.Text = "Test trwa około 20 sekund. Na szybkim łączu może zużyć kilkaset MB, więc uważaj przy internecie z telefonu. Na czas testu przerwij pobieranie i gry."; p.Controls.Add(stan);
        start.Text = "Rozpocznij test"; start.AutoSize = true; start.Padding = new Padding(8, 2, 8, 2); start.Click += delegate { if (Trwa) Test.Przerwij(); else Zacznij(); }; p.Controls.Add(start);
        Controls.Add(p); Wyglad.Okno(this);
    }

    protected override void OnShown(EventArgs e) { base.OnShown(e); Activate(); TopMost = false; }
    protected override void OnFormClosed(FormClosedEventArgs e) { if (Test != null) Test.Przerwij(); base.OnFormClosed(e); }
    void Ui(MethodInvoker f) { try { if (!IsDisposed) BeginInvoke(f); } catch { } }
    static string Opis(WynikPingu w) { return !w.Jest ? "brak odpowiedzi" : Math.Round(w.Srednia) + " ms" + (w.Brak > 0 ? ", bez odpowiedzi: " + w.Brak + " z " + w.Ile : ""); }

    public void Zacznij()
    {
        TestLacza t = Test = new TestLacza(); Trwa = true; start.Text = "Przerwij"; stan.Text = "Potrwa to około 20 sekund. Nie zamykaj okna."; znak.Ustaw(Praca.Trwa, "Sprawdzam…"); for (int i = 0; i < 4; i++) pola[i].Text = "–"; pola[4].Text = Ruch.Opis();
        Thread w = new Thread((ThreadStart)delegate
        {
            try
            {
                t.Uruchom(delegate(int etap, double x)
                {
                    Ui(delegate
                    {
                        if (!Trwa || t.Stop) return; if (etap > 0) { pola[0].Text = Opis(t.Spokojny); pola[etap].Text = TestLacza.Szybkosc(x); }
                        znak.Ustaw(Praca.Trwa, etap == 0 ? "Sprawdzam ping…" : etap == 1 ? "Sprawdzam pobieranie…" : "Sprawdzam wysyłanie…");
                    });
                });
            }
            catch (Exception e) { t.Blad = "Test się nie udał: " + e.Message; }
            Ui(delegate { Koniec(t); });
        });
        w.IsBackground = true; w.Start();
    }

    void Koniec(TestLacza t)
    {
        Trwa = false; start.Text = "Sprawdź jeszcze raz"; znak.Ustaw(t.Stop ? Praca.Brak : t.Blad != null ? Praca.Blad : Praca.Gotowe, t.Blad != null ? "Nie udało się" : "Gotowe");
        if (t.Stop) { stan.Text = "Test przerwany."; return; }
        if (t.Blad != null) { stan.Text = t.Blad; return; }
        pola[1].Text = TestLacza.Szybkosc(t.Pobieranie); pola[2].Text = TestLacza.Szybkosc(t.Wysylanie); pola[3].Text = Opis(t.Obciazony);
        stan.Text = t.Ocena() + "\nZużyte dane: " + Math.Round(t.Dane / 1e6) + " MB.";
    }
}
