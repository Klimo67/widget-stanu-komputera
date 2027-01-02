// „Dodatki Windows”, zakładka „Uciążliwe ustawienia”: przełączniki, które w Windows są porozrzucane po różnych oknach.
// Każdy pokazuje stan odczytany z Windows i działa w obie strony.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

class Przelacznik
{
    public string Nazwa, Uwaga = ""; // uwaga pokazuje się po zmianie
    public Func<bool> Jest; public Action<bool> Ustaw;
}

static class Uciazliwe
{
    const string Biezaca = @"Software\Microsoft\Windows\CurrentVersion\", Tresci = Biezaca + "ContentDeliveryManager", Eksplorator = Biezaca + @"Explorer\Advanced";

    static int Liczba(string klucz, string nazwa, int brak) { using (RegistryKey r = Registry.CurrentUser.OpenSubKey(klucz)) { object o = r == null ? null : r.GetValue(nazwa); return o is int ? (int)o : brak; } }

    // Ustawienie użytkownika: 1 włączone, 0 wyłączone. Gdy Windows używa kilku wartości, zmieniam wszystkie.
    static Przelacznik Zwykly(string nazwa, string klucz, int brak, params string[] wartosci)
    {
        Przelacznik p = new Przelacznik(); p.Nazwa = nazwa;
        p.Jest = delegate { foreach (string w in wartosci) if (Liczba(klucz, w, brak) != 0) return true; return false; };
        p.Ustaw = delegate(bool wl) { using (RegistryKey r = Registry.CurrentUser.CreateSubKey(klucz)) foreach (string w in wartosci) r.SetValue(w, wl ? 1 : 0, RegistryValueKind.DWord); };
        return p;
    }

    public static List<Przelacznik> Reklamy()
    {
        List<Przelacznik> l = new List<Przelacznik>();
        l.Add(Zwykly("Ekran „Dokończ konfigurowanie urządzenia”", Biezaca + "UserProfileEngagement", 1, "ScoobeSystemSettingEnabled"));
        l.Add(Zwykly("Porady i sugestie w powiadomieniach", Tresci, 1, "SubscribedContent-338389Enabled"));
        Przelacznik e = Zwykly("Ciekawostki i porady na ekranie blokady", Tresci, 1, "RotatingLockScreenOverlayEnabled", "SubscribedContent-338387Enabled");
        if (Liczba(Tresci, "RotatingLockScreenEnabled", 0) != 0) e.Uwaga = "Jeśli nadal się pokazują, zmień tło w Ustawieniach: Personalizacja, Ekran blokady, „Obraz”.";
        l.Add(e);
        l.Add(Zwykly("Reklamy OneDrive i Microsoft 365 w Eksploratorze plików", Eksplorator, 1, "ShowSyncProviderNotifications"));
        l.Add(Zwykly("Propozycje w Ustawieniach Windows", Tresci, 1, "SubscribedContent-338393Enabled", "SubscribedContent-353694Enabled", "SubscribedContent-353696Enabled"));
        return l;
    }

    public static List<Przelacznik> Przydatne()
    {
        List<Przelacznik> l = new List<Przelacznik>(); Przelacznik k = new Przelacznik(); k.Nazwa = "Końcówki nazw plików (.jpg, .exe)"; k.Jest = delegate { return Liczba(Eksplorator, "HideFileExt", 1) == 0; }; k.Ustaw = Koncowki; l.Add(k);
        if (Dodatki.Budowa >= 22631) l.Add(Zwykly("„Zakończ zadanie” pod prawym przyciskiem na pasku zadań", Eksplorator + @"\TaskbarDeveloperSettings", 0, "TaskbarEndTask"));
        return l;
    }

    public static Przelacznik KlaweszeTrwale()
    {
        Przelacznik p = new Przelacznik(); p.Nazwa = "Okienko po pięciu wciśnięciach Shift (klawisze trwałe)";
        p.Jest = delegate { return (Trwale().Flagi & SkrotShift) != 0; };
        p.Ustaw = delegate(bool wl) { STICKYKEYS s = Trwale(); s.Flagi = wl ? s.Flagi | SkrotShift : s.Flagi & ~SkrotShift; if (!SystemParametersInfo(0x3B, s.Rozmiar, ref s, 3)) throw new System.ComponentModel.Win32Exception(); }; // SPI_SETSTICKYKEYS, zapis na stałe i powiadomienie
        return p;
    }

    const int SkrotShift = 4; // SKF_HOTKEYACTIVE
    [StructLayout(LayoutKind.Sequential)] struct STICKYKEYS { public int Rozmiar, Flagi; }
    [DllImport("user32.dll", SetLastError = true)] static extern bool SystemParametersInfo(int co, int n, ref STICKYKEYS s, int jak);
    static STICKYKEYS Trwale() { STICKYKEYS s = new STICKYKEYS(); s.Rozmiar = 8; if (!SystemParametersInfo(0x3A, 8, ref s, 0)) throw new System.ComponentModel.Win32Exception(); return s; }

    // Przez funkcję Windows, bo sam wpis w rejestrze Eksplorator zauważa dopiero po ponownym uruchomieniu.
    [DllImport("shell32.dll")] static extern void SHGetSetSettings(byte[] stan, int maska, bool ustaw);
    [DllImport("shell32.dll")] static extern void SHChangeNotify(int co, int jak, IntPtr a, IntPtr b);
    static void Koncowki(bool pokaz)
    {
        byte[] stan = new byte[256]; if (pokaz) stan[0] = 2; // SHELLSTATE.fShowExtensions
        SHGetSetSettings(stan, 2, true); SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero); // SSF_SHOWEXTENSIONS, SHCNE_ASSOCCHANGED
    }
}

class PanelUciazliwe : Zakladka
{
    readonly List<KeyValuePair<CheckBox, Func<bool>>> opcje = new List<KeyValuePair<CheckBox, Func<bool>>>(); readonly Label stan = new Label(); readonly CheckBox pasek; bool laduje;

    public PanelUciazliwe()
    {
        FlowLayoutPanel p = new FlowLayoutPanel(); p.FlowDirection = FlowDirection.TopDown; p.WrapContents = false; p.AutoSize = true; p.AutoSizeMode = AutoSizeMode.GrowAndShrink; p.Location = new Point((int)(8 * sk), (int)(6 * sk));
        Label l = new Label(); l.AutoSize = true; l.Text = "Ptaszek oznacza, że w Windows jest to włączone."; l.Margin = new Padding(3, 3, 3, 4); p.Controls.Add(l);

        Naglowek(p, "Reklamy i propozycje");
        foreach (Przelacznik x in Uciazliwe.Reklamy()) Dodaj(p, x);
        Dodaj(p, "Propozycje aplikacji w menu Start", delegate { return Dodatki.Propozycje; }, delegate(bool wl) { Dodatki.Propozycje = wl; }, "");
        Dodaj(p, "Samodzielne dogrywanie aplikacji i gier", delegate { return Dodatki.Dogrywanie; }, delegate(bool wl) { Dodatki.Dogrywanie = wl; }, "");

        Naglowek(p, "Co jeszcze przeszkadza");
        pasek = Dodaj(p, NazwaPaska, delegate { return Dodatki.PasekJest && Dodatki.Pasek && !Dodatki.PasekUkrytyRecznie; }, UstawPasek, "Zmiana będzie widoczna po ponownym uruchomieniu komputera.");
        Dodaj(p, "Szukanie w internecie w wyszukiwarce Windows", delegate { return Dodatki.Szukanie; }, Dodatki.UstawSzukanie, "Zmiana zadziała po ponownym uruchomieniu komputera.");
        Dodaj(p, Uciazliwe.KlaweszeTrwale());

        Naglowek(p, "Może się przydać");
        foreach (Przelacznik x in Uciazliwe.Przydatne()) Dodaj(p, x);

        stan.AutoSize = true; stan.MaximumSize = new Size((int)(775 * sk), 0); stan.Margin = new Padding(3, 10, 3, 3); stan.UseMnemonic = false; p.Controls.Add(stan); Controls.Add(p); Odswiez();
    }

    void Naglowek(FlowLayoutPanel p, string s) { Label l = new Label(); l.AutoSize = true; l.Text = s; l.Font = new Font(Font, FontStyle.Bold); l.Margin = new Padding(3, 10, 3, 4); p.Controls.Add(l); }
    void Dodaj(FlowLayoutPanel p, Przelacznik x) { Dodaj(p, x.Nazwa, x.Jest, x.Ustaw, x.Uwaga); }
    CheckBox Dodaj(FlowLayoutPanel p, string nazwa, Func<bool> jest, Action<bool> ustaw, string uwaga)
    {
        CheckBox c = new CheckBox(); c.Text = nazwa; c.AutoSize = true; c.UseMnemonic = false; p.Controls.Add(c); opcje.Add(new KeyValuePair<CheckBox, Func<bool>>(c, jest));
        c.CheckedChanged += delegate
        {
            if (laduje) return; bool wl = c.Checked;
            try { ustaw(wl); if (jest() != wl) throw new InvalidOperationException("Windows nie przyjął zmiany."); stan.Text = nazwa + ": " + (wl ? "włączone. " : "wyłączone. ") + uwaga; }
            catch (PasekUkryty e) { stan.Text = e.Message; }
            catch (Exception e) { stan.Text = "Nie udało się: " + e.Message; }
            Odswiez();
        };
        return c;
    }

    // Po powrocie do okna też, bo ktoś mógł zmienić to samo w Ustawieniach Windows.
    public void Odswiez()
    {
        laduje = true; bool jest = Dodatki.PasekJest; pasek.Enabled = jest; pasek.Text = NazwaPaska + (jest ? "" : " (nie ma go na tym komputerze)");
        foreach (KeyValuePair<CheckBox, Func<bool>> o in opcje) try { o.Key.Checked = o.Value(); } catch (Exception e) { o.Key.Enabled = false; stan.Text = "Nie udało się odczytać „" + o.Key.Text + "”: " + e.Message; }
        laduje = false;
    }

    const string NazwaPaska = "Pasek z pogodą i wiadomościami";
    class PasekUkryty : Exception { public PasekUkryty() : base("Pasek jest ukryty w ustawieniach Windows. " + Dodatki.GdzieWlaczycPasek) { } }
    static void UstawPasek(bool wl) { if (wl && Dodatki.Pasek) throw new PasekUkryty(); Dodatki.UstawPasek(wl); if (wl && Dodatki.PasekUkrytyRecznie) throw new PasekUkryty(); }
}
