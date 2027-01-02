// Niebezpieczne ustawienia Windows: wykrywanie i poprawa.
// Poprawa przywraca tylko domyślne wartości Windows, zawsze po pytaniu i po zgodzie administratora. Na komputerze firmowym niczego nie zmieniam.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Management;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

class Ustawienie
{
    public string Id, Nazwa, Opis, Zmiana, Strona; public Ocena Ocena; public bool Restart; // Zmiana = co zrobi poprawa, null = tylko otwieram Strona
}

static class Bezpieczenstwo
{
    public static RegistryKey Glowny = Registry.LocalMachine; // w testach podmieniany
    public static bool Testy { get { return Glowny != Registry.LocalMachine; } }
    const string Uac = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System", Zasady = @"SOFTWARE\Policies\Microsoft\Windows\System", Explorer = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer",
        Zapora = @"SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy\", Uslugi = @"SYSTEM\CurrentControlSet\Services\", AktZasady = @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU",
        AktUstawienia = @"SOFTWARE\Microsoft\WindowsUpdate\UX\Settings", Pulpit = @"SYSTEM\CurrentControlSet\Control\Terminal Server", Logowanie = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon", Defender = @"SOFTWARE\Microsoft\Windows Defender\Features";

    static object Wartosc(string k, string n) { using (RegistryKey r = Glowny.OpenSubKey(k)) return r == null ? null : r.GetValue(n); }
    static int Liczba(string k, string n, int brak) { object o = Wartosc(k, n); return o is int ? (int)o : brak; }
    static void Zapisz(string k, string n, int v) { using (RegistryKey r = Glowny.CreateSubKey(k)) r.SetValue(n, v, RegistryValueKind.DWord); }
    static void Skasuj(string k, string n) { using (RegistryKey r = Glowny.OpenSubKey(k, true)) if (r != null) r.DeleteValue(n, false); }

    static Ustawienie Nowe(string id, Ocena o, string nazwa, string opis, string zmiana, string strona) { Ustawienie u = new Ustawienie(); u.Id = id; u.Ocena = o; u.Nazwa = nazwa; u.Opis = opis; u.Zmiana = zmiana; u.Strona = strona; return u; }

    static bool Wlaczony(List<KeyValuePair<string, int>> l) { return l.Exists(delegate(KeyValuePair<string, int> a) { return (a.Value & 0x1000) != 0; }); }

    // antywirusy i zapory: lista z Centrum zabezpieczeń, null = nie udało się odczytać
    public static List<Ustawienie> Znajdz(List<KeyValuePair<string, int>> antywirusy, List<KeyValuePair<string, int>> zapory)
    {
        List<Ustawienie> l = new List<Ustawienie>();
        bool bez = Liczba(Uac, "EnableLUA", 1) == 0;
        if (bez || Liczba(Uac, "ConsentPromptBehaviorAdmin", 5) == 0)
        {
            Ustawienie u = Nowe("uac", Ocena.Zle, "Pytanie o zgodę przy instalacji jest wyłączone", "Każdy program, także wirus, może zmienić cały komputer bez pytania.",
                "Windows znowu będzie pytać, zanim program zmieni coś w systemie. To zwykłe, domyślne ustawienie. Cofniesz je w Windows pod nazwą „Zmień ustawienia funkcji Kontrola konta użytkownika”.", null);
            u.Restart = bez; l.Add(u);
        }
        if (antywirusy != null && antywirusy.Count > 0 && !Wlaczony(antywirusy)) l.Add(Nowe("antywirus", Ocena.Zle, "Antywirus jest wyłączony", "Komputer nie jest chroniony przed wirusami. Włącz „Ochronę w czasie rzeczywistym”.", null, "windowsdefender://threatsettings"));
        if (zapory == null || !Wlaczony(zapory))
        {
            List<string> wyl = new List<string>(); string[,] p = { { "PublicProfile", "publicznej" }, { "StandardProfile", "prywatnej" }, { "DomainProfile", "firmowej" } };
            for (int i = 0; i < 3; i++) if (Liczba(Zapora + p[i, 0], "EnableFirewall", 1) == 0) wyl.Add(p[i, 1]);
            if (wyl.Count > 0) l.Add(Nowe("zapora", Ocena.Zle, "Zapora Windows jest wyłączona", "Nie chroni w sieci: " + string.Join(", ", wyl.ToArray()) + ". Inne komputery mogą próbować łączyć się z Twoim.", "Włączę zaporę Windows we wszystkich sieciach. Program albo gra może potem raz zapytać o zgodę na połączenie.", null));
        }
        if (string.Equals(Wartosc(Explorer, "SmartScreenEnabled") as string, "Off", StringComparison.OrdinalIgnoreCase) || Liczba(Zasady, "EnableSmartScreen", 1) == 0)
            l.Add(Nowe("smartscreen", Ocena.Zle, "Ostrzeżenia przed groźnymi plikami są wyłączone", "Windows nie ostrzega, gdy uruchamiasz nieznany program z internetu (SmartScreen).", "Windows znowu ostrzeże przed nieznanym programem. Zaufany program nadal uruchomisz.", null));
        if (antywirusy != null && antywirusy.Count == 1 && Wlaczony(antywirusy) && antywirusy[0].Key.IndexOf("Defender", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            int t = Liczba(Defender, "TamperProtection", 1);
            if (t == 0 || t == 4) l.Add(Nowe("manipulacja", Ocena.Uwaga, "Wirus może wyłączyć antywirusa", "Włącz „Ochronę przed naruszeniami”. Windows pozwala to zrobić tylko ręcznie.", null, "windowsdefender://threatsettings"));
        }
        if (Liczba(Uslugi + "wuauserv", "Start", 3) == 4 || Liczba(Uslugi + "UsoSvc", "Start", 2) == 4 || Liczba(AktZasady, "NoAutoUpdate", 0) == 1)
            l.Add(Nowe("aktualizacje", Ocena.Zle, "Aktualizacje Windows są wyłączone", "Windows nie dostaje poprawek bezpieczeństwa.", "Windows znowu będzie pobierać poprawki. Po włączeniu może ich być dużo naraz. Jeśli ktoś wyłączył je celowo, najpierw zapytaj dlaczego.", null));
        else
        {
            DateTime d; string s = Wartosc(AktUstawienia, "PauseUpdatesExpiryTime") as string;
            if (s != null && DateTime.TryParse(s, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out d) && d > DateTime.UtcNow)
                l.Add(Nowe("wstrzymane", Ocena.Uwaga, "Aktualizacje Windows są wstrzymane", "Do " + d.ToLocalTime().ToString("yyyy-MM-dd") + " Windows nie pobierze poprawek. Możesz je wznowić.", null, "ms-settings:windowsupdate"));
        }
        if (Liczba(Pulpit, "fDenyTSConnections", 1) == 0) l.Add(Nowe("pulpit", Ocena.Uwaga, "Można łączyć się z tym komputerem z daleka", "Pulpit zdalny jest włączony. Jeśli go nie używasz, lepiej go wyłączyć.", "Wyłączę Pulpit zdalny. Jeśli ktoś łączy się tak z tym komputerem, na przykład do pracy, kliknij „Nie, wróć”. Cofniesz to w Ustawieniach, w części System.", null));
        if (Convert.ToString(Wartosc(Logowanie, "AutoAdminLogon")) == "1") l.Add(Nowe("logowanie", Ocena.Uwaga, "Windows loguje się sam, bez hasła", "Każdy, kto włączy komputer, zobaczy Twoje pliki. Zaznacz „Użytkownik musi wprowadzić nazwę i hasło”, jeśli to widzisz.", null, "netplwiz"));
        List<Ustawienie> w = l.FindAll(delegate(Ustawienie u) { return u.Ocena == Ocena.Zle; }); w.AddRange(l.FindAll(delegate(Ustawienie u) { return u.Ocena != Ocena.Zle; })); return w; // najpierw groźne, poza tym kolejność bez zmian
    }

    public static List<Ustawienie> Znajdz()
    {
        List<KeyValuePair<string, int>> a = null, z = null; try { a = Przeglad.Centrum("AntiVirusProduct"); } catch { } try { z = Przeglad.Centrum("FirewallProduct"); } catch { }
        return Znajdz(a, z);
    }

    // Antywirus i zapora mają w „Przeglądzie” własne wiersze, więc tu ich nie liczę drugi raz.
    public static void Ocen(Punkt p, List<Ustawienie> l)
    {
        l = l.FindAll(delegate(Ustawienie u) { return u.Id != "antywirus" && u.Id != "zapora"; });
        if (l.Count == 0) { p.Ustal(Ocena.Dobrze, "nic niebezpiecznego"); return; }
        p.Ustal(l[0].Ocena, l[0].Nazwa + (l.Count > 1 ? " i jeszcze " + (l.Count - 1) : ""));
    }

    public static bool Firmowy
    {
        get { try { using (ManagementObjectSearcher q = new ManagementObjectSearcher("SELECT PartOfDomain FROM Win32_ComputerSystem")) foreach (ManagementObject o in q.Get()) return Convert.ToBoolean(o["PartOfDomain"]); } catch { } return false; }
    }

    // Zwraca null, gdy poprawa naprawdę się przyjęła.
    public static string Popraw(string id)
    {
        try
        {
            ProcessStartInfo s = new ProcessStartInfo(Application.ExecutablePath, "--popraw-ustawienie " + id); s.Verb = "runas"; s.UseShellExecute = true;
            using (Process p = Process.Start(s)) { p.WaitForExit(); return p.ExitCode == 0 ? null : "Windows nie przyjął zmiany. Mógł ją zablokować administrator albo inny program."; }
        }
        catch (System.ComponentModel.Win32Exception) { return "Nie było zgody, więc niczego nie zmieniłem."; }
        catch (Exception e) { return "Nie udało się: " + e.Message; }
    }

    static void Polecenie(string plik, string opcje)
    {
        ProcessStartInfo s = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, plik), opcje); s.UseShellExecute = false; s.CreateNoWindow = true;
        using (Process p = Process.Start(s)) if (!p.WaitForExit(20000)) p.Kill();
    }

    public static int JakoAdministrator(string id)
    {
        try
        {
            if (!Testy && Firmowy) return 5;
            if (id == "uac") { Zapisz(Uac, "ConsentPromptBehaviorAdmin", 5); Zapisz(Uac, "PromptOnSecureDesktop", 1); Zapisz(Uac, "EnableLUA", 1); }
            else if (id == "smartscreen") { if (Liczba(Zasady, "EnableSmartScreen", 1) == 0) Skasuj(Zasady, "EnableSmartScreen"); using (RegistryKey r = Glowny.CreateSubKey(Explorer)) r.SetValue("SmartScreenEnabled", "Warn"); }
            else if (id == "pulpit") Zapisz(Pulpit, "fDenyTSConnections", 1);
            else if (id == "zapora") { if (!Testy) Polecenie("netsh.exe", "advfirewall set allprofiles state on"); }
            else if (id == "aktualizacje")
            {
                if (Liczba(AktZasady, "NoAutoUpdate", 0) == 1) Skasuj(AktZasady, "NoAutoUpdate");
                if (Liczba(Uslugi + "wuauserv", "Start", 3) == 4) { if (Testy) Zapisz(Uslugi + "wuauserv", "Start", 3); else Polecenie("sc.exe", "config wuauserv start= demand"); }
                if (Liczba(Uslugi + "UsoSvc", "Start", 2) == 4) { if (Testy) Zapisz(Uslugi + "UsoSvc", "Start", 2); else Polecenie("sc.exe", "config UsoSvc start= delayed-auto"); }
            }
            else return 1;
            return Znajdz(null, null).Exists(delegate(Ustawienie u) { return u.Id == id; }) ? 5 : 0;
        }
        catch { return 5; }
    }
}

class OknoUstawienia : Form
{
    readonly TableLayoutPanel t = new TableLayoutPanel(); readonly Label stan = new Label(), naglowek = new Label(); readonly Func<List<Ustawienie>> znajdz; readonly bool firmowy; readonly float sk; bool pracuje;

    public OknoUstawienia() : this(Bezpieczenstwo.Znajdz, Bezpieczenstwo.Firmowy) { }
    public OknoUstawienia(Func<List<Ustawienie>> f, bool firma)
    {
        znajdz = f; firmowy = firma; using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) sk = g.DpiX / 96f;
        Text = "Ustawienia bezpieczeństwa"; Font = new Font("Segoe UI", 10); ShowInTaskbar = false; MaximizeBox = MinimizeBox = false; FormBorderStyle = FormBorderStyle.FixedDialog; StartPosition = FormStartPosition.CenterParent;
        AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink; Padding = new Padding(16);
        FlowLayoutPanel p = new FlowLayoutPanel(); p.FlowDirection = FlowDirection.TopDown; p.WrapContents = false; p.AutoSize = true; p.AutoSizeMode = AutoSizeMode.GrowAndShrink; p.Location = new Point(16, 16);
        naglowek.AutoSize = true; naglowek.Font = new Font("Segoe UI", 14, FontStyle.Bold); naglowek.Margin = new Padding(3, 3, 3, 8); p.Controls.Add(naglowek);
        t.ColumnCount = 3; t.AutoSize = true; t.AutoSizeMode = AutoSizeMode.GrowAndShrink; t.Margin = new Padding(0); p.Controls.Add(t);
        stan.AutoSize = true; stan.MaximumSize = new Size((int)(620 * sk), 0); stan.UseMnemonic = false; stan.Margin = new Padding(3, 8, 3, 8); p.Controls.Add(stan);
        Button z = Guzik("Zamknij"); z.DialogResult = DialogResult.Cancel; p.Controls.Add(z); Wyglad.Ubierz(z); Wyglad.Linie(t); Wyglad.TloOkna(this); AcceptButton = CancelButton = z; Controls.Add(p);
        stan.Text = firmowy ? "Tym komputerem zarządza firma, więc niczego tu nie zmieniam. Pokaż tę listę informatykowi." : "Nic nie zmienia się samo. Przed każdą poprawą zapytam, a Windows może poprosić o zgodę.";
        Wypelnij();
    }

    static Button Guzik(string s) { Button b = new Button(); b.Text = s; b.AutoSize = true; b.Padding = new Padding(8, 2, 8, 2); return b; }
    protected override void OnActivated(EventArgs e) { base.OnActivated(e); if (IsHandleCreated && Visible && !pracuje) Wypelnij(); } // po powrocie z ustawień Windows
    protected override void OnFormClosing(FormClosingEventArgs e) { if (pracuje && e.CloseReason == CloseReason.UserClosing) e.Cancel = true; base.OnFormClosing(e); }

    string bylo;
    void Wypelnij()
    {
        List<Ustawienie> l = znajdz(); string teraz = ""; foreach (Ustawienie u in l) teraz += u.Id + u.Opis + ";"; if (teraz == bylo) return; bylo = teraz;
        t.SuspendLayout(); while (t.Controls.Count > 0) t.Controls[0].Dispose(); t.RowCount = Math.Max(1, l.Count);
        naglowek.Text = l.Count == 0 ? "Nie znalazłem niebezpiecznych ustawień" : "Do poprawy: " + l.Count;
        for (int i = 0; i < l.Count; i++)
        {
            Ustawienie u = l[i]; Kropka k = new Kropka(); k.Size = new Size((int)(16 * sk), (int)(16 * sk)); k.Ocena = u.Ocena; k.Margin = new Padding(3, 10, 6, 3);
            FlowLayoutPanel o = new FlowLayoutPanel(); o.FlowDirection = FlowDirection.TopDown; o.WrapContents = false; o.AutoSize = true; o.AutoSizeMode = AutoSizeMode.GrowAndShrink; o.Margin = new Padding(3, 6, 12, 6);
            Label a = new Label(), b = new Label(); a.AutoSize = b.AutoSize = true; a.MaximumSize = b.MaximumSize = new Size((int)(460 * sk), 0); a.Font = new Font(Font, FontStyle.Bold); a.Text = u.Nazwa; b.Text = u.Opis; o.Controls.Add(a); o.Controls.Add(b);
            Button g = Guzik(u.Zmiana != null ? "Popraw…" : "Otwórz ustawienie"); g.Anchor = AnchorStyles.Left | AnchorStyles.Right; g.Enabled = !firmowy; g.Click += delegate { Popraw(u); };
            t.Controls.Add(k, 0, i); t.Controls.Add(o, 1, i); t.Controls.Add(g, 2, i);
        }
        Wyglad.Ubierz(t); t.ResumeLayout(true);
    }

    void Popraw(Ustawienie u)
    {
        if (u.Zmiana == null) { try { Process.Start(u.Strona); } catch (Exception e) { stan.Text = "Nie udało się otworzyć ustawień: " + e.Message; } return; }
        if (!Pytanie.Zadaj(this, "Ustawienia bezpieczeństwa", "Poprawić? " + u.Nazwa, u.Zmiana + (u.Restart ? "\n\nZadziała dopiero po ponownym uruchomieniu komputera." : ""), "Popraw", null)) return;
        pracuje = true; t.Enabled = false; stan.Text = "Zmieniam ustawienie…";
        Thread w = new Thread((ThreadStart)delegate
        {
            string b = Bezpieczenstwo.Popraw(u.Id);
            try { BeginInvoke((MethodInvoker)delegate { pracuje = false; t.Enabled = true; stan.Text = b ?? (u.Restart ? "Poprawione. Uruchom komputer ponownie, żeby zadziałało." : "Poprawione i sprawdzone."); Wypelnij(); }); } catch { }
        });
        w.IsBackground = true; w.SetApartmentState(ApartmentState.STA); w.Start();
    }
}
