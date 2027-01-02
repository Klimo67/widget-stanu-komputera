// Zakładka „Dodatki Windows”: aplikacje ze sklepu i dorzucane przez Windows (gry, Xbox, Cortana) oraz przełączniki paska wiadomości, propozycji i szukania w internecie.
// Nic nie jest zaznaczone z góry, a rzeczy potrzebnych systemowi na liście nie ma.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

class Dodatek
{
    public string Id, Pelna = "", Rodzina = "", Nazwa, Uwagi = ""; public bool Ryzykowny; public int Grupa; // 0 można usunąć, 1 do decyzji, 2 nieznane, 3 usunięte wcześniej, 4 część Windows, sterowników albo innego programu (nie pokazuję), 5 przydatne, których brakuje
}

static class Dodatki
{
    const string Tresci = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager";
    static string PlikUsunietych { get { return Path.Combine(Application.StartupPath, "usuniete-dodatki.txt"); } }

    // początek identyfikatora, nazwa, uwaga, grupa
    static readonly string[,] Znane = {
        { "king.com.", null, "Gra, można usunąć", "0" }, { "Microsoft.MicrosoftSolitaireCollection", "Solitaire (pasjans)", "Gra, można usunąć", "0" },
        { "Microsoft.XboxGamingOverlay", "Xbox Game Bar", "Nagrywanie ekranu (Win+G), usuń, jeśli nie używasz", "0" }, { "Microsoft.XboxGameOverlay", "Xbox: dodatek do gier", "Usuń, jeśli nie grasz", "0" },
        { "Microsoft.XboxSpeechToTextOverlay", "Xbox: mowa na tekst", "Usuń, jeśli nie grasz", "0" }, { "Microsoft.XboxIdentityProvider", "Xbox: logowanie", "Usuń, jeśli nie grasz w gry Microsoftu", "1" },
        { "Microsoft.Xbox.TCUI", "Xbox: okna gier", "Usuń, jeśli nie grasz w gry Microsoftu", "1" }, { "Microsoft.XboxApp", "Xbox (stara aplikacja)", "Można usunąć", "0" }, { "Microsoft.GamingApp", "Xbox", "Usuń, jeśli nie grasz w gry Microsoftu", "1" },
        { "Microsoft.MixedReality.Portal", "Portal rzeczywistości mieszanej", "Tylko do gogli VR, można usunąć", "0" }, { "Microsoft.Microsoft3DViewer", "Przeglądarka 3D", "Można usunąć", "0" }, { "Microsoft.Print3D", "Print 3D", "Można usunąć", "0" },
        { "Microsoft.549981C3F5F10", "Cortana", "Już nie działa, można usunąć", "0" }, { "Microsoft.WindowsFeedbackHub", "Centrum opinii", "Można usunąć", "0" }, { "Microsoft.Getstarted", "Porady", "Można usunąć", "0" },
        { "Microsoft.GetHelp", "Uzyskaj pomoc", "Można usunąć", "0" }, { "Microsoft.Windows.DevHome", "Dev Home", "Dla programistów, można usunąć", "0" }, { "Microsoft.Wallet", "Portfel", "Można usunąć", "0" },
        { "Microsoft.Messaging", "Wiadomości (stare)", "Można usunąć", "0" }, { "Microsoft.OneConnect", "Plany komórkowe", "Można usunąć", "0" }, { "Microsoft.BingNews", "Wiadomości MSN", "Można usunąć", "0" },
        { "Microsoft.BingWeather", "Pogoda", "Usuń, jeśli nie używasz", "1" }, { "Microsoft.BingSearch", "Wyszukiwanie Bing", "Usuń, jeśli nie używasz", "1" }, { "Microsoft.WindowsMaps", "Mapy", "Usuń, jeśli nie używasz", "1" },
        { "Microsoft.MicrosoftOfficeHub", "Microsoft 365 (reklama Office)", "To nie jest sam Office, usuń, jeśli nie używasz", "1" }, { "Microsoft.Office.OneNote", "OneNote", "Usuń, jeśli nie masz tam notatek", "1" },
        { "Microsoft.MicrosoftStickyNotes", "Karteczki", "Usunięcie może skasować zapisane notatki", "1" }, { "Microsoft.SkypeApp", "Skype", "Usuń, jeśli nie używasz", "1" }, { "Microsoft.YourPhone", "Łącze z telefonem", "Usuń, jeśli nie używasz", "1" },
        { "Microsoft.People", "Kontakty", "Używa ich aplikacja Poczta", "1" }, { "microsoft.windowscommunicationsapps", "Poczta i Kalendarz", "Usuń, jeśli nie czytasz tu poczty", "1" }, { "Microsoft.OutlookForWindows", "Nowy Outlook", "Usuń, jeśli nie czytasz tu poczty", "1" },
        { "Microsoft.ZuneMusic", "Odtwarzacz multimedialny", "Usuń, jeśli nie słuchasz w nim muzyki", "1" }, { "Microsoft.ZuneVideo", "Filmy i TV", "Usuń, jeśli nie używasz", "1" }, { "Microsoft.WindowsSoundRecorder", "Rejestrator dźwięku", "Usuń, jeśli nie masz tam nagrań", "1" },
        { "Microsoft.WindowsAlarms", "Zegar", "Usuń, jeśli nie używasz", "1" }, { "Microsoft.Copilot", "Copilot", "Asystent AI, usuń, jeśli nie używasz", "1" }, { "MSTeams", "Microsoft Teams", "Usuń, jeśli nie używasz do pracy", "1" },
        { "Microsoft.Todos", "Microsoft To Do", "Usuń, jeśli nie masz tam list", "1" }, { "Clipchamp.", "Clipchamp", "Montaż filmów, usuń, jeśli nie używasz", "1" }, { "SpotifyAB.", "Spotify", "Usuń, jeśli nie używasz", "1" }, { "AdobeAcrobatReaderCoreApp", "Dodatek Adobe Acrobat", "Część programu Acrobat, zostaw", "4" },
        { "Microsoft.WindowsStore", "Microsoft Store", "Zostaw: sklep", "4" }, { "Microsoft.StorePurchaseApp", "Zakupy w sklepie", "Zostaw: sklep", "4" }, { "Microsoft.DesktopAppInstaller", "Instalator aplikacji", "Zostaw: aktualizacje programów", "4" },
        { "Microsoft.Winget.", "Źródło aktualizacji winget", "Zostaw: aktualizacje programów", "4" }, { "Microsoft.Windows.Photos", "Zdjęcia", "Otwiera zdjęcia, usuń, jeśli masz inny program", "1" }, { "Microsoft.WindowsCalculator", "Kalkulator", "Usuń, jeśli nie używasz", "1" },
        { "Microsoft.MSPaint", "Paint 3D", "Usuń, jeśli nie używasz", "1" }, { "Microsoft.Paint", "Paint", "Proste rysowanie, usuń, jeśli nie używasz", "1" }, { "Microsoft.WindowsNotepad", "Notatnik", "Otwiera pliki tekstowe, usuń, jeśli masz inny program", "1" }, { "Microsoft.WindowsCamera", "Aparat", "Obraz z kamery, usuń, jeśli nie używasz", "1" },
        { "Microsoft.ScreenSketch", "Narzędzie Wycinanie", "Robi zrzuty ekranu, usuń, jeśli masz inny program", "1" }, { "Microsoft.MicrosoftEdge", "Microsoft Edge", "Zostaw: część Windows", "4" }, { "Microsoft.LanguageExperiencePack", "Język Windows", "Zostaw: język Windows", "4" },
        { "Microsoft.WindowsTerminal", "Terminal", "Okno poleceń, usuń, jeśli nie używasz", "1" }, { "Microsoft.SecHealthUI", "Zabezpieczenia Windows", "Zostaw: zabezpieczenia", "4" }, { "AppUp.IntelGraphics", "Karta graficzna Intel", "Zostaw: ustawienia obrazu", "4" }, { "AppUp.IntelOptane", "Intel Optane (dysk)", "Zostaw: sterowanie dyskiem", "4" }, { "AppUp.", null, "Zostaw: część sterowników Intel", "4" },
        { "AD2F1837.OMENLightStudio", "OMEN Light Studio", "Podświetlenie, usuń, jeśli nie używasz", "1" }, { "AD2F1837.", null, "Zostaw: sterowanie laptopem HP", "4" }, { "A-Volute.", null, "Ustawienia dźwięku, usuń, jeśli nie używasz", "1" },
        { "aimgr", null, "Część Office, zostaw", "4" }, { "Microsoft.Office.ActionsServer", null, "Część Office, zostaw", "4" }, { "Microsoft.OfficePushNotificationUtility", null, "Część Office, zostaw", "4" },
        { "Microsoft.PowerToys.", null, "Część programu PowerToys, zostaw", "4" }, { "Microsoft.CommandPalette", "Paleta poleceń (PowerToys)", "Część programu PowerToys, zostaw", "4" }, { "NotepadPlusPlus", "Notepad++ (menu)", "Część programu Notepad++, zostaw", "4" }, { "WinRAR.ShellExtension", "WinRAR (menu)", "Część programu WinRAR, zostaw", "4" },
        { "Microsoft.ApplicationCompatibilityEnhancements", null, "Zostaw: pomaga starszym programom", "4" }, { "MicrosoftWindows.CrossDevice", "Urządzenia przenośne", "Łączenie z telefonem, usuń, jeśli nie używasz", "1" }, { "MicrosoftCorporationII.QuickAssist", "Szybka pomoc", "Pomoc zdalna, usuń, jeśli nie używasz", "1" },
        { "Microsoft.BearLandscapes", "Tapety z niedźwiedziami", "Usuń, jeśli nie używasz takich tapet", "1" }, { "DuckDuckGo.", "DuckDuckGo", "Przeglądarka, usuń, jeśli nie używasz", "1" },
        { "NVIDIACorp.", "Panel NVIDIA", "Zostaw: ustawienia obrazu", "4" }, { "AdvancedMicroDevices", "Oprogramowanie AMD", "Zostaw: ustawienia obrazu", "4" }, { "Realtek", "Panel dźwięku Realtek", "Zostaw: dźwięk", "4" }, { "Claude", "Claude", "Zostaw: zamknięcie przerwie pracę Claude", "4" } };

    // Przydatne części Windows, które można pobrać ze sklepu za darmo: identyfikator, nazwa, do czego służy, 11 = tylko w Windows 11.
    static readonly string[,] Przydatne = {
        { "Microsoft.WindowsStore", "Microsoft Store", "sklep z aplikacjami", "" }, { "Microsoft.DesktopAppInstaller", "Instalator aplikacji", "aktualizacje programów w tym widgecie", "" },
        { "Microsoft.Windows.Photos", "Zdjęcia", "przeglądarka zdjęć, zbędna, jeśli masz inną", "" }, { "Microsoft.ScreenSketch", "Narzędzie Wycinanie", "zrzuty ekranu", "" },
        { "Microsoft.WindowsCalculator", "Kalkulator", "kalkulator", "" }, { "Microsoft.WindowsCamera", "Aparat", "obraz z kamery", "" },
        { "Microsoft.WindowsNotepad", "Notatnik", "pliki tekstowe", "11" }, { "Microsoft.Paint", "Paint", "proste rysowanie", "11" },
        { "Microsoft.HEIFImageExtension", "Rozszerzenie obrazów HEIF", "zdjęcia HEIC, np. z telefonu iPhone", "" }, { "Microsoft.WebpImageExtension", "Rozszerzenie obrazu WebP", "obrazy WebP z internetu", "" },
        { "Microsoft.RawImageExtension", "Rozszerzenie obrazów RAW", "zdjęcia RAW z aparatu", "" }, { "Microsoft.VP9VideoExtensions", "Rozszerzenia wideo VP9", "część filmów z internetu", "" } };

    public static void Opisz(Dodatek d)
    {
        // Kodeki i składniki, bez których nie otworzą się zdjęcia, filmy albo inne programy.
        if (Regex.IsMatch(d.Id, @"(Image|Video|Media)Extensions?$|^Microsoft\.(NET|VCLibs|UI\.Xaml|WindowsAppRuntime|Services)|WinAppRuntime", RegexOptions.IgnoreCase)) { d.Grupa = 4; d.Uwagi = "Zostaw: potrzebne innym programom"; return; }
        for (int i = 0; i < Znane.GetLength(0); i++)
            if (d.Id.StartsWith(Znane[i, 0], StringComparison.OrdinalIgnoreCase)) { d.Nazwa = Znane[i, 1] ?? d.Nazwa; d.Uwagi = Znane[i, 2]; d.Grupa = int.Parse(Znane[i, 3]); return; }
        d.Grupa = 2; d.Uwagi = "Nie znam, sprawdź";
    }

    // Polecenie idzie jawnym tekstem, żeby każdy (także antywirus) widział, co program robi. W skryptach nie ma cudzysłowów.
    static string PowerShell(string skrypt)
    {
        ProcessStartInfo s = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"),
            "-NoProfile -NonInteractive -Command \"$ProgressPreference='SilentlyContinue'; [Console]::OutputEncoding=[Text.Encoding]::UTF8; " + skrypt + "\"");
        s.UseShellExecute = false; s.CreateNoWindow = true; s.RedirectStandardOutput = true; s.StandardOutputEncoding = Encoding.UTF8;
        using (Process p = Process.Start(s)) { string o = p.StandardOutput.ReadToEnd(); p.WaitForExit(); return o; }
    }

    public static List<Dodatek> Lista()
    {
        string o = PowerShell("$p = Get-AppxPackage; $p | ForEach-Object { '*' + $_.Name }; $p | Where-Object { -not $_.IsFramework -and -not $_.IsResourcePackage -and -not $_.NonRemovable -and $_.SignatureKind -ne 'System' } | ForEach-Object { $_.Name + '|' + $_.PackageFullName + '|' + $_.PackageFamilyName }; 'KONIEC'");
        if (o.IndexOf("KONIEC") < 0) throw new InvalidOperationException("Windows nie podał listy aplikacji.");
        List<Dodatek> l = new List<Dodatek>(); HashSet<string> sa = new HashSet<string>(StringComparer.OrdinalIgnoreCase), jest = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string w in o.Split('\n'))
        {
            if (w.StartsWith("*")) { jest.Add(w.Trim().Substring(1)); continue; }
            string[] c = w.Trim().Split('|'); if (c.Length != 3 || !sa.Add(c[2])) continue;
            Dodatek d = new Dodatek(); d.Id = c[0]; d.Pelna = c[1]; d.Rodzina = c[2]; d.Nazwa = Start.NazwaPakietu(c[1]) ?? c[0]; Opisz(d); if (d.Grupa == 4) continue;
            if (d.Grupa == 2) { d.Ryzykowny = Powiazania.Sprzetowa(d.Id); d.Uwagi = d.Ryzykowny ? "Ryzykowne: może należeć do Windows albo sprzętu" : "Usuń, jeśli nie używasz"; }
            string otw = Ryzyko.Otwiera(d.Rodzina); if (otw != "") { d.Ryzykowny = true; d.Uwagi = "Ryzykowne: otwiera teraz pliki " + otw; } else if (d.Grupa != 0 && Ryzyko.MaDane(d.Id)) { d.Ryzykowny = true; d.Uwagi = "Ryzykowne: przepadną zapisane w niej rzeczy"; }
            l.Add(d);
        }
        try
        {
            if (File.Exists(PlikUsunietych)) foreach (string w in File.ReadAllLines(PlikUsunietych, Encoding.UTF8))
            {
                string[] c = w.Split('|'); if (c.Length != 2 || !sa.Add(c[1])) continue;
                Dodatek d = new Dodatek(); d.Id = c[1].Split('_')[0]; d.Rodzina = c[1]; d.Nazwa = c[0]; d.Grupa = 3; d.Uwagi = "Usunięte. Kliknij i wybierz „Zainstaluj ze sklepu”"; l.Add(d);
            }
        }
        catch { }
        bool nowy = Jedenastka;
        for (int i = 0; i < Przydatne.GetLength(0); i++)
        {
            string id = Przydatne[i, 0], rodzina = id + "_8wekyb3d8bbwe"; if (jest.Contains(id) || Przydatne[i, 3] != "" && !nowy || !sa.Add(rodzina)) continue;
            Dodatek d = new Dodatek(); d.Id = id; d.Rodzina = rodzina; d.Nazwa = Przydatne[i, 1]; d.Grupa = 5; d.Uwagi = "Brak (" + Przydatne[i, 2] + "). Możesz zainstalować"; l.Add(d);
        }
        l.Sort(delegate(Dodatek a, Dodatek b) { return a.Grupa != b.Grupa ? a.Grupa.CompareTo(b.Grupa) : string.Compare(a.Nazwa, b.Nazwa, StringComparison.CurrentCultureIgnoreCase); });
        return l;
    }

    // Usuwa tylko dla tego użytkownika. Zwraca te, których nie udało się usunąć.
    public static List<Dodatek> Usun(List<Dodatek> l)
    {
        StringBuilder b = new StringBuilder(); List<Dodatek> moje = new List<Dodatek>(), zle = new List<Dodatek>();
        foreach (Dodatek d in l)
            if (d.Grupa < 3 && d.Pelna != "" && Regex.IsMatch(d.Pelna, @"^[\w.\-~]+$")) { moje.Add(d); b.Append("try { Remove-AppxPackage -Package '" + d.Pelna + "' -ErrorAction Stop } catch { }; "); } else zle.Add(d);
        if (moje.Count == 0) return zle;
        PowerShell(b.ToString());
        HashSet<string> sa = new HashSet<string>(StringComparer.OrdinalIgnoreCase); foreach (Dodatek d in Lista()) if (d.Pelna != "") sa.Add(d.Rodzina);
        foreach (Dodatek d in moje)
            if (sa.Contains(d.Rodzina)) zle.Add(d); else try { File.AppendAllText(PlikUsunietych, d.Nazwa + "|" + d.Rodzina + "\r\n", Encoding.UTF8); } catch { }
        return zle;
    }

    // ---------- przełączniki ----------
    static int Liczba(RegistryKey g, string k, string n, int brak) { using (RegistryKey r = g.OpenSubKey(k)) { object o = r == null ? null : r.GetValue(n); return o is int ? (int)o : brak; } }
    static void Zapisz(string n, bool wl) { using (RegistryKey r = Registry.CurrentUser.CreateSubKey(Tresci)) r.SetValue(n, wl ? 1 : 0, RegistryValueKind.DWord); }

    public static bool Dogrywanie { get { return Liczba(Registry.CurrentUser, Tresci, "SilentInstalledAppsEnabled", 1) != 0; } set { Zapisz("SilentInstalledAppsEnabled", value); } }
    public static bool Propozycje
    {
        get { return Liczba(Registry.CurrentUser, Tresci, "SubscribedContent-338388Enabled", 1) != 0 || Liczba(Registry.CurrentUser, Tresci, "SystemPaneSuggestionsEnabled", 1) != 0 || Jedenastka && Liczba(Registry.CurrentUser, Zaawansowane, "Start_IrisRecommendations", 1) != 0; }
        set
        {
            Zapisz("SubscribedContent-338388Enabled", value); Zapisz("SystemPaneSuggestionsEnabled", value);
            if (Jedenastka) using (RegistryKey r = Registry.CurrentUser.CreateSubKey(Zaawansowane)) r.SetValue("Start_IrisRecommendations", value ? 1 : 0, RegistryValueKind.DWord); // w Windows 11 to ono rządzi menu Start
        }
    }

    // Pasek z pogodą: Windows nie pozwala programom zmieniać ustawienia użytkownika, więc używam oficjalnej zasady dla całego komputera.
    static bool Jedenastka { get { int b; using (RegistryKey r = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion")) return r != null && int.TryParse(Convert.ToString(r.GetValue("CurrentBuildNumber")), out b) && b >= 22000; } }
    static string KluczPaska { get { return Jedenastka ? @"SOFTWARE\Policies\Microsoft\Dsh" : @"SOFTWARE\Policies\Microsoft\Windows\Windows Feeds"; } }
    static string WartoscPaska { get { return Jedenastka ? "AllowNewsAndInterests" : "EnableFeeds"; } }
    const string Zaawansowane = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
    public static bool PasekUkrytyRecznie { get { return Jedenastka ? Liczba(Registry.CurrentUser, Zaawansowane, "TaskbarDa", 1) == 0 : Liczba(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Feeds", "ShellFeedsTaskbarViewMode", 0) == 2; } }
    public static string GdzieWlaczycPasek { get { return Jedenastka ? "Otwórz Ustawienia, potem Personalizacja, Pasek zadań i włącz „Widżety”." : "Kliknij pasek zadań prawym przyciskiem i wybierz „Wiadomości i zainteresowania”."; } }
    // W Windows 11 pogoda jest osobnym pakietem, który można odinstalować.
    public static bool PasekJest { get { return !Jedenastka || Start.JestPakiet("MicrosoftWindows.Client.WebExperience"); } }
    public static bool Pasek { get { return Liczba(Registry.LocalMachine, KluczPaska, WartoscPaska, 1) != 0; } }

    public static int PasekJakoAdministrator(string a)
    {
        try
        {
            if (a == "0") using (RegistryKey r = Registry.LocalMachine.CreateSubKey(KluczPaska)) r.SetValue(WartoscPaska, 0, RegistryValueKind.DWord);
            else if (a == "1") { using (RegistryKey r = Registry.LocalMachine.OpenSubKey(KluczPaska, true)) if (r != null) r.DeleteValue(WartoscPaska, false); }
            else return 1;
            return Pasek == (a == "1") ? 0 : 5;
        }
        catch { return 5; }
    }

    public static void UstawPasek(bool wl) { ZeZgoda("--pasek-wiadomosci " + (wl ? "1" : "0")); }

    // Wyniki z internetu w wyszukiwarce Windows. Zasada należy do użytkownika, ale zapisać ją może tylko administrator.
    // Podaję identyfikator użytkownika, bo zgodę może wpisać ktoś inny niż osoba przy komputerze.
    const string KluczSzukania = @"Software\Policies\Microsoft\Windows\Explorer", WartoscSzukania = "DisableSearchBoxSuggestions";
    public static bool Szukanie { get { return Liczba(Registry.CurrentUser, KluczSzukania, WartoscSzukania, 0) == 0; } }
    public static void UstawSzukanie(bool wl) { using (System.Security.Principal.WindowsIdentity u = System.Security.Principal.WindowsIdentity.GetCurrent()) ZeZgoda("--szukanie-w-internecie " + (wl ? "1" : "0") + " " + u.User.Value); }

    public static int SzukanieJakoAdministrator(string a, string sid)
    {
        try
        {
            if (a != "0" && a != "1" || !Regex.IsMatch(sid, @"^S-1-[\d\-]+$")) return 1;
            using (RegistryKey u = Registry.Users.OpenSubKey(sid, true))
            {
                if (u == null) return 1;
                if (a == "0") using (RegistryKey r = u.CreateSubKey(KluczSzukania)) r.SetValue(WartoscSzukania, 1, RegistryValueKind.DWord);
                else using (RegistryKey r = u.OpenSubKey(KluczSzukania, true)) if (r != null) r.DeleteValue(WartoscSzukania, false);
                return (Liczba(u, KluczSzukania, WartoscSzukania, 0) == 0) == (a == "1") ? 0 : 5;
            }
        }
        catch { return 5; }
    }

    static void ZeZgoda(string opcje)
    {
        ProcessStartInfo s = new ProcessStartInfo(Application.ExecutablePath, opcje); s.Verb = "runas"; s.UseShellExecute = true;
        using (Process p = Process.Start(s)) { p.WaitForExit(); if (p.ExitCode != 0) throw new InvalidOperationException("Windows nie pozwolił na zmianę."); }
    }
}

class PanelDodatki : Zakladka
{
    readonly ListView lista = new ListView(); readonly Label stan = new Label(); readonly CheckBox pasek = new CheckBox(), dogrywanie = new CheckBox(), propozycje = new CheckBox(), szukanie = new CheckBox(), ryzykowne = new CheckBox();
    readonly Button usun, sklep, odswiez; List<Dodatek> dodatki = new List<Dodatek>(); bool laduje, zajete, bylSklep, usuwam; public override bool Pracuje { get { return usuwam; } }

    public PanelDodatki()
    {
        FlowLayoutPanel p = new FlowLayoutPanel(); p.FlowDirection = FlowDirection.TopDown; p.WrapContents = false; p.AutoSize = true; p.AutoSizeMode = AutoSizeMode.GrowAndShrink; p.Location = new Point(14, 14);

        p.Controls.Add(Napis("Zaznacz to, czego nikt nie używa. Nie ma tu części Windows i sterowników, bo ich nie wolno usuwać.", false));
        lista.View = View.Details; lista.CheckBoxes = true; lista.FullRowSelect = true; lista.HideSelection = false; lista.MultiSelect = false; lista.ShowItemToolTips = true; lista.HeaderStyle = ColumnHeaderStyle.Nonclickable;
        lista.Size = new Size((int)(780 * sk), (int)(290 * sk)); lista.Columns.Add("Aplikacja", (int)(320 * sk)); lista.Columns.Add("Uwagi", (int)(435 * sk));
        lista.ItemCheck += delegate(object o, ItemCheckEventArgs e) { if (!laduje && ((Dodatek)lista.Items[e.Index].Tag).Grupa >= 3) e.NewValue = CheckState.Unchecked; };
        lista.ItemChecked += delegate { if (!laduje) Przyciski(); }; lista.SelectedIndexChanged += delegate { Przyciski(); }; p.Controls.Add(lista);
        FlowLayoutPanel g1 = new FlowLayoutPanel(); g1.AutoSize = true; g1.AutoSizeMode = AutoSizeMode.GrowAndShrink; g1.WrapContents = false; g1.Margin = new Padding(0, 4, 0, 0);
        usun = Guzik("Odinstaluj zaznaczone"); usun.Click += delegate { Odinstaluj(); }; sklep = Guzik("Pokaż w sklepie"); sklep.Click += delegate { Sklep(); };
        odswiez = Guzik("Odśwież"); odswiez.Click += delegate { Wczytaj(null); };
        g1.Controls.Add(usun); g1.Controls.Add(sklep); g1.Controls.Add(odswiez); ryzykowne.AutoSize = true; ryzykowne.Anchor = AnchorStyles.Left; ryzykowne.Margin = new Padding(14, 3, 3, 3); ryzykowne.Text = "Pokaż też ryzykowne"; ryzykowne.CheckedChanged += delegate { Wypelnij(); }; g1.Controls.Add(ryzykowne); p.Controls.Add(g1);
        Label n = Napis("Uciążliwe ustawienia Windows (bez ptaszka = wyłączone)", true); n.Margin = new Padding(3, 12, 3, 4); p.Controls.Add(n);
        Przelacznik(p, pasek, NazwaPaska, delegate { ZmienPasek(); });
        Przelacznik(p, dogrywanie, "Samodzielne dogrywanie aplikacji i gier", delegate { Dodatki.Dogrywanie = dogrywanie.Checked; });
        Przelacznik(p, propozycje, "Propozycje aplikacji w menu Start", delegate { Dodatki.Propozycje = propozycje.Checked; });
        Przelacznik(p, szukanie, "Szukanie w internecie w wyszukiwarce Windows", delegate { bool wl = szukanie.Checked; Dodatki.UstawSzukanie(wl); stan.Text = "Szukanie w internecie: " + (wl ? "włączone" : "wyłączone, wyszukiwarka szuka tylko na komputerze") + ". Zmiana zadziała po ponownym uruchomieniu komputera."; });
        stan.AutoSize = true; stan.MaximumSize = new Size((int)(775 * sk), 0); stan.Margin = new Padding(3, 8, 3, 3); stan.UseMnemonic = false; p.Controls.Add(stan);
        Controls.Add(p); Przelaczniki(); Przyciski();
    }

    Label Napis(string s, bool gruby) { Label l = new Label(); l.AutoSize = true; l.Text = s; l.Margin = new Padding(3, 3, 3, 4); if (gruby) l.Font = new Font(Font, FontStyle.Bold); return l; }
    static Button Guzik(string s) { Button b = new Button(); b.Text = s; b.AutoSize = true; b.Padding = new Padding(8, 2, 8, 2); return b; }
    void Przelacznik(FlowLayoutPanel p, CheckBox c, string s, MethodInvoker f)
    {
        c.Text = s; c.AutoSize = true; p.Controls.Add(c);
        c.CheckedChanged += delegate { if (laduje) return; try { f(); if (c != pasek && c != szukanie) stan.Text = s + ": " + (c.Checked ? "włączone." : "wyłączone."); } catch (Exception e) { stan.Text = "Nie udało się: " + e.Message; } Przelaczniki(); };
    }

    const string NazwaPaska = "Pasek z pogodą i wiadomościami";
    void Przelaczniki() { laduje = true; try { bool jest = Dodatki.PasekJest; pasek.Enabled = jest; pasek.Text = NazwaPaska + (jest ? "" : " (nie ma go na tym komputerze)"); pasek.Checked = jest && Dodatki.Pasek && !Dodatki.PasekUkrytyRecznie; dogrywanie.Checked = Dodatki.Dogrywanie; propozycje.Checked = Dodatki.Propozycje; szukanie.Checked = Dodatki.Szukanie; } catch { } laduje = false; }

    void ZmienPasek()
    {
        bool wl = pasek.Checked;
        if (wl && Dodatki.Pasek) { stan.Text = "Pasek jest ukryty w ustawieniach Windows. " + Dodatki.GdzieWlaczycPasek; return; }
        Dodatki.UstawPasek(wl); stan.Text = "Pasek z pogodą: " + (wl ? "włączony" : "wyłączony") + ". Zmiana będzie widoczna po ponownym uruchomieniu komputera.";
    }

    public override void Otwarto() { Wczytaj(null); }
    public override void Powrot() { if (bylSklep && !zajete) { bylSklep = false; Wczytaj(null); } } // po powrocie ze sklepu lista mogła się zmienić
    void Ui(MethodInvoker f) { try { if (!IsDisposed) BeginInvoke(f); } catch { } }
    static void Watek(ThreadStart f) { Thread t = new Thread(f); t.IsBackground = true; t.SetApartmentState(ApartmentState.STA); t.Start(); }

    void Wczytaj(string komunikat)
    {
        zajete = true; Przyciski(); if (komunikat == null) stan.Text = "Wczytuję…"; Zglos(Praca.Trwa, "Wczytuję listę…");
        Watek(delegate
        {
            List<Dodatek> l = null; string blad = null; try { l = Dodatki.Lista(); } catch (Exception e) { blad = e.Message; }
            Ui(delegate { if (l != null) dodatki = l; zajete = false; Wypelnij(); Przelaczniki(); stan.Text = blad != null ? "Nie udało się wczytać listy: " + blad : komunikat ?? "Zaznacz aplikacje i kliknij „Odinstaluj zaznaczone”."; Zglos(blad != null ? Praca.Blad : Praca.Gotowe, blad != null ? "Nie udało się, powód jest na dole" : "Gotowe"); });
        });
    }

    void Wypelnij()
    {
        HashSet<string> zazn = new HashSet<string>(); foreach (ListViewItem w in lista.CheckedItems) zazn.Add(((Dodatek)w.Tag).Rodzina); int ile = 0;
        laduje = true; lista.BeginUpdate(); lista.Items.Clear();
        foreach (Dodatek d in dodatki)
        {
            if (d.Ryzykowny) { ile++; if (!ryzykowne.Checked) continue; }
            ListViewItem w = new ListViewItem(new string[] { d.Nazwa, d.Uwagi }); w.Tag = d; string opis = Podpowiedzi.Aplikacja(d.Id); w.ToolTipText = d.Nazwa + (opis != null ? "\n" + Podpowiedzi.Zlam(opis) : "\n" + d.Id); if (d.Ryzykowny) w.ForeColor = Color.Firebrick; if (d.Grupa >= 3) w.ForeColor = Color.Gray; else w.Checked = zazn.Contains(d.Rodzina); lista.Items.Add(w);
        }
        ryzykowne.Text = "Pokaż też ryzykowne (" + ile + ")"; lista.EndUpdate(); laduje = false; Przyciski();
    }

    void Przyciski() { Dodatek x = lista.SelectedItems.Count > 0 ? (Dodatek)lista.SelectedItems[0].Tag : null; sklep.Text = x != null && x.Pelna == "" ? "Zainstaluj ze sklepu" : "Pokaż w sklepie"; usun.Enabled = !zajete && lista.CheckedItems.Count > 0; sklep.Enabled = lista.SelectedItems.Count > 0; odswiez.Enabled = lista.Enabled = !zajete; }

    void Sklep()
    {
        if (lista.SelectedItems.Count == 0) return; Dodatek d = (Dodatek)lista.SelectedItems[0].Tag;
        try
        {
            if (d.Pelna == "" && d.Id == "Microsoft.WindowsStore") { Process.Start("wsreset.exe", "-i"); stan.Text = "Windows pobiera sklep. To może potrwać kilka minut, potem kliknij „Odśwież”."; return; }
            Process.Start("ms-windows-store://pdp/?PFN=" + d.Rodzina); bylSklep = true;
            stan.Text = d.Pelna == "" ? "Otwieram sklep. Kliknij tam „Pobierz” albo „Zainstaluj”. Jeśli nic nie pokaże, tej aplikacji już w nim nie ma." : "Otwieram sklep.";
        }
        catch (Exception e) { stan.Text = "Nie udało się otworzyć sklepu: " + e.Message; }
    }

    void Odinstaluj()
    {
        List<Dodatek> l = new List<Dodatek>(); string s = ""; foreach (ListViewItem w in lista.CheckedItems) { Dodatek d = (Dodatek)w.Tag; l.Add(d); if (l.Count <= 15) s += "\n• " + d.Nazwa; }
        if (l.Count > 15) s += "\n• i jeszcze " + (l.Count - 15);
        if (l.Count == 0) return; string uwaga = "";
        foreach (Dodatek d in l)
        {
            string pliki = Ryzyko.Otwiera(d.Rodzina); if (pliki != "") uwaga += "\n\nAplikacja " + d.Nazwa + " otwiera teraz pliki " + pliki + ". Po usunięciu nie otworzysz ich, dopóki nie wybierzesz innego programu.";
            if (Ryzyko.MaDane(d.Id)) uwaga += "\n\n" + d.Nazwa + ": przepadnie też to, co masz w niej zapisane.";
            if (d.Grupa == 2 && d.Ryzykowny) uwaga += "\n\n" + d.Nazwa + ": może należeć do Windows albo sprzętu, na przykład do dźwięku lub touchpada.";
        }
        if (l.Count > 5) uwaga += "\n\nUsuwasz naraz dużo aplikacji: " + l.Count + ". Bezpieczniej robić to po kilka."; bool punkt;
        if (!Pytanie.Zadaj(this, "Dodatki Windows", uwaga == "" ? "Odinstalować?" : "Uwaga, przeczytaj, zanim usuniesz", s.Trim() + uwaga + "\n\nWiększość możesz potem zainstalować ze sklepu, ale bez zapisanych w nich danych.",
            "Odinstaluj", uwaga == "" ? null : "Rozumiem i mimo to chcę usunąć", out punkt)) return;
        usuwam = zajete = true; Przyciski(); Zglos(Praca.Trwa, "Usuwam, nie zamykaj okna…"); stan.Text = punkt ? "Tworzę punkt przywracania, potem usuwam. To może potrwać kilka minut…" : "Usuwam, to może potrwać minutę…";
        Watek(delegate
        {
            string blad = punkt ? PunktPrzywracania.Utworz() : null;
            if (blad != null) { Ui(delegate { usuwam = zajete = false; Przyciski(); Zglos(Praca.Blad, "Nic nie usunięto, powód jest na dole"); stan.Text = blad + " Dlatego niczego nie usunąłem. Spróbuj ponownie albo odznacz punkt przywracania."; }); return; }
            string k; try { List<Dodatek> zle = Dodatki.Usun(l); k = "Usunięte: " + (l.Count - zle.Count) + "."; if (zle.Count > 0) { k += " Nie udało się:"; foreach (Dodatek d in zle) k += " " + d.Nazwa + ";"; } } catch (Exception e) { k = "Nie udało się: " + e.Message; }
            Ui(delegate { usuwam = false; lista.Items.Clear(); Wczytaj(k); });
        });
    }
}
