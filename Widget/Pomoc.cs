// Wyjaśnienia dla kogoś, kto widzi ten program pierwszy raz: dymki po najechaniu myszą i zakładka „Pomoc”.
// Wszystkie teksty są w tym pliku, a dymek trafia do opcji na podstawie początku jej napisu.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

static class Podpowiedzi
{
    // początek napisu na przycisku lub przy ptaszku, wyjaśnienie
    static readonly string[,] Opcje = {
        // Przegląd
        { "Ustaw", "Otwiera okno Windows. Wybierz tam dysk C:, kliknij „Konfiguruj” i „Włącz ochronę systemu”." },
        { "Pokaż też ryzykowne i pominięte", "Pokazuje też aktualizacje, które mogą popsuć inny program, oraz te, których nie chcesz dostawać." },
        { "Pokaż też ryzykowne", "Pokazuje też rzeczy, których usunięcie lub wyłączenie może coś zepsuć. Powód jest w kolumnie „Uwagi”." },
        { "Pokaż też odradzane", "Pokazuje też starsze albo niepewne sterowniki i BIOS." },
        { "Pokaż podsumowanie po wyjściu", "Po zamknięciu gry pokaże najwyższe temperatury i zajętą pamięć." },
        // Czyszczenie
        { "Pliki tymczasowe", "Robocze pliki, które programy zostawiły po sobie. Nowszych niż 7 dni nie ruszam, bo mogą być jeszcze potrzebne." },
        { "Pliki instalacyjne po aktualizacjach NVIDIA", "Pobrane instalatory sterowników karty graficznej. Po instalacji są zbędne. Samego sterownika nie usuwam." },
        { "Stare raporty o błędach", "Zapiski Windows o programach, które się zawiesiły." },
        { "Pamięć podręczna grafiki", "Pliki, dzięki którym gry ładują się szybciej. Usuń je, gdy gra źle wyświetla obraz. Potem przez chwilę może przycinać." },
        { "Jest dobry, nie pokazuj", "Zapamiętuje, że ten plik jest w porządku. Następnym razem nie będzie go na liście." },
        { "Zaznacz puste", "Zaznacza pliki, w których nic już nie ma, więc nie da się ich uratować." },
        { "Napraw dokładniej", "Windows pobiera z internetu zdrowe kopie swoich plików, a potem sprawdza wszystko jeszcze raz." },
        // Aktualizacje
        { "Aktualizuj wybrane", "Aktualizuje zaznaczoną pozycję. Przy programach najpierw zapyta, a przy Windows i sterownikach otworzy ustawienia Windows." },
        { "Nie proponuj tego", "Ukrywa aktualizacje tego programu. Przydaje się, gdy wszystko działa i nie chcesz ryzykować." },
        { "BIOS", "Otwiera stronę producenta. W trakcie aktualizacji BIOS-u nie odłączaj prądu." },
        // Dodatki Windows
        { "Pasek z pogodą", "Pogoda i wiadomości na pasku zadań. Szary napis oznacza, że na tym komputerze go nie ma." },
        { "Samodzielne dogrywanie", "Windows potrafi sam doinstalować polecane aplikacje i gry." },
        { "Propozycje aplikacji", "Polecane aplikacje, czyli głównie reklamy w menu Start." },
        { "Szukanie w internecie", "Gdy wpisujesz coś w wyszukiwarkę Windows, pokazuje ona też wyniki z internetu. Bez ptaszka szuka tylko na tym komputerze." },
        { "Ekran „Dokończ", "Co jakiś czas po włączeniu komputera namawia na konto Microsoft, OneDrive i Microsoft 365." },
        { "Porady i sugestie", "Powiadomienia z podpowiedziami i polecanymi usługami Microsoftu." },
        { "Ciekawostki", "Teksty i odnośniki widoczne przed zalogowaniem." },
        { "Reklamy OneDrive", "Paski z propozycjami u góry okna z plikami. Ukrywa też powiadomienia OneDrive w tym miejscu." },
        { "Propozycje w Ustawieniach", "Polecane usługi i funkcje w oknie Ustawienia." },
        { "Okienko po pięciu", "Wyskakuje na przykład w grach. Klawisze trwałe nadal włączysz w ustawieniach ułatwień dostępu." },
        { "Końcówki nazw", "Widać wtedy, czy plik to zdjęcie, czy program udający zdjęcie, na przykład „foto.jpg.exe”." },
        { "„Zakończ zadanie”", "Zamyka zawieszony program bez Menedżera zadań. Niezapisana praca w nim przepada." },
        // Autostart
        { "Wyłącz z autostartu i zamknij", "Program zamknie się teraz i nie włączy się sam po uruchomieniu komputera." },
        { "Zamknij teraz", "Zamyka program tylko teraz. Przy następnym uruchomieniu komputera może włączyć się znowu." },
        // Ustawienia
        { "Pokazuj zegary też na pełnym ekranie", "Bez ptaszka zegary chowają się, gdy grasz albo oglądasz film na pełnym ekranie." },
        { "Aktualizuj widget", "Sprawdza na GitHubie, czy jest nowsza wersja widgetu. Gdy jest, zapyta, czy ją zainstalować." } };

    // tytuły w Przeglądzie
    static readonly string[,] Tytuly = {
        { "Zdrowie dysku", "Stan, który podaje sam dysk. Gdy zgłasza problem, od razu skopiuj ważne pliki gdzie indziej." },
        { "Zapora", "Pilnuje, żeby obce komputery nie łączyły się z Twoim." },
        { "Ustawienia bezpieczeństwa", "Na przykład czy Windows pyta o zgodę przed instalacją i czy pobiera poprawki." },
        { "Windows i sterowniki", "Czekające poprawki Windows." },
        { "Punkty przywracania", "Zapisane ustawienia Windows, do których można wrócić, gdy coś się zepsuje. Nie są kopią zdjęć ani dokumentów." },
        { "Bateria", "Poniżej 50% warto pomyśleć o wymianie." } };

    // początek identyfikatora aplikacji ze sklepu, do czego służy
    static readonly string[,] Aplikacje = {
        { "Microsoft.XboxGamingOverlay", "Okno otwierane klawiszami Win+G. Nagrywa gry i robi zrzuty ekranu." }, { "Microsoft.XboxSpeechToTextOverlay", "Zamienia rozmowy graczy na napisy w grach Xbox." },
        { "Microsoft.XboxIdentityProvider", "Loguje do konta Xbox. Potrzebuje go na przykład Minecraft, Forza i Game Pass. Gry ze Steama zwykle go nie używają." }, { "Microsoft.Xbox.TCUI", "Okna znajomych i zaproszeń w grach Xbox." },
        { "Microsoft.GamingApp", "Sklep z grami Microsoftu i Game Pass." }, { "MicrosoftWindows.CrossDevice", "Łączy komputer z telefonem. Używa go też „Łącze z telefonem”." }, { "Microsoft.YourPhone", "Pokazuje na komputerze powiadomienia, SMS-y i zdjęcia z telefonu." },
        { "MicrosoftCorporationII.QuickAssist", "Pozwala innej osobie zobaczyć Twój ekran i pomóc z daleka." }, { "A-Volute.", "Dodatkowe ustawienia dźwięku w słuchawkach. Sam dźwięk działa bez niego." },
        { "AD2F1837.OMENLightStudio", "Zmienia kolory podświetlenia w sprzęcie OMEN." }, { "Microsoft.WindowsTerminal", "Okno do wpisywania poleceń. Większość osób go nie potrzebuje." }, { "Microsoft.ScreenSketch", "Robi zrzuty ekranu, otwiera się klawiszami Win+Shift+S." },
        { "Microsoft.MicrosoftOfficeHub", "Strona startowa usług Microsoft 365. Usunięcie jej nie usuwa Worda ani Excela." }, { "Microsoft.OutlookForWindows", "Program do poczty. To nie jest Outlook z pakietu Office." }, { "Microsoft.ZuneMusic", "Odtwarza muzykę i filmy zapisane na komputerze." },
        { "Microsoft.WindowsAlarms", "Budzik, minutnik i stoper." }, { "Microsoft.BearLandscapes", "Zestaw tapet na pulpit." }, { "Microsoft.Copilot", "Asystent AI Microsoftu." }, { "Clipchamp.", "Prosty program do montażu filmów." }, { "Microsoft.WindowsFeedbackHub", "Wysyła opinie o Windows do Microsoftu." },
        { "DuckDuckGo.", "Przeglądarka internetowa. Przed usunięciem sprawdź, czy nie masz w niej zakładek i haseł." }, { "Microsoft.Windows.Photos", "Otwiera i pozwala lekko poprawić zdjęcia." }, { "Microsoft.WindowsNotepad", "Otwiera proste pliki tekstowe." } };

    public static readonly string[] Zakladki = { "Stan komputera w jednym miejscu", "Zbędne pliki, uszkodzone pliki i naprawa Windows", "Nowe wersje Windows, sterowników i programów", "Największe foldery i pliki", "Odinstalowywanie programów",
        "Aplikacje ze sklepu i uciążliwe ustawienia", "Co włącza się razem z komputerem", "Opis funkcji i historia zmian" };

    public static string Aplikacja(string id) { for (int i = 0; i < Aplikacje.GetLength(0); i++) if (id.StartsWith(Aplikacje[i, 0], StringComparison.OrdinalIgnoreCase)) return Aplikacje[i, 1]; return null; }

    public static string Dla(Control c)
    {
        if (c is ButtonBase) { for (int i = 0; i < Opcje.GetLength(0); i++) if (c.Text.StartsWith(Opcje[i, 0], StringComparison.Ordinal)) return Opcje[i, 1]; }
        else if (c is Label) for (int i = 0; i < Tytuly.GetLength(0); i++) if (c.Text == Tytuly[i, 0]) return Tytuly[i, 1];
        return null;
    }

    public static string Zlam(string s)
    {
        StringBuilder b = new StringBuilder(); int n = 0;
        foreach (string x in s.Split(' ')) { if (n > 0 && n + x.Length > 62) { b.Append('\n'); n = 0; } else if (n > 0) { b.Append(' '); n++; } b.Append(x); n += x.Length; }
        return b.ToString();
    }

    // Dodaje dymki do wszystkich znanych opcji wewnątrz okna lub zakładki.
    public static void Dodaj(Control gora)
    {
        ToolTip t = new ToolTip(); t.AutoPopDelay = 30000; t.InitialDelay = 400; t.ReshowDelay = 150; t.ShowAlways = true; t.UseAnimation = false;
        gora.Disposed += delegate { t.Dispose(); }; Przejdz(gora, t);
    }

    static void Przejdz(Control c, ToolTip t)
    {
        bool sa = false;
        foreach (Control x in c.Controls)
        {
            Control y = x; string s = Dla(x); if (s == null) { Przejdz(x, t); continue; }
            t.SetToolTip(x, Zlam(s)); sa = true; x.TextChanged += delegate { string n = Dla(y); if (n != null) t.SetToolTip(y, Zlam(n)); }; // np. „Pokaż w sklepie” zmienia się w „Zainstaluj ze sklepu”
        }
        if (!sa) return;
        // Nieaktywna opcja nie dostaje ruchów myszy, więc dymek pokazuje za nią to, na czym leży.
        Control nad = null;
        c.MouseMove += delegate(object o, MouseEventArgs e)
        {
            Control x = c.GetChildAtPoint(e.Location, GetChildAtPointSkip.Invisible); string s = x == null || x.Enabled ? null : Dla(x); if (s == null) x = null;
            if (x == nad) return; nad = x; if (x == null) t.Hide(c); else t.Show(Zlam(s), c, x.Left, x.Bottom + 4, 30000);
        };
        c.MouseLeave += delegate { if (nad != null) { nad = null; t.Hide(c); } };
    }
}

class PanelPomoc : Zakladka
{
    public const string Tresc = @"#Od czego zacząć
Zacznij od „Przeglądu”. Przy punktach wymagających uwagi jest przycisk, który prowadzi we właściwe miejsce.
Część opcji ma wyjaśnienie po zatrzymaniu na nich myszy.

" + OpisZegarow.Pomoc + @"
#Pozostałe funkcje w menu pod ikoną
• Test internetu: szybkość pobierania i wysyłania oraz ping, także przy zajętym łączu, z oceną, czy łącze nadaje się do gier.
• Informacje o systemie: podzespoły i wersja Windows do skopiowania. Bez numerów seryjnych i nazwy użytkownika.
• Aktualizuj widget: sprawdza, czy na GitHubie jest nowsza wersja, i pyta, czy ją zainstalować. Widget sam tego nie sprawdza.

#Co pokazuje się samo
• Podsumowanie po wyjściu z gry: najwyższe temperatury i zajęta pamięć. Wyłączysz je w „Ustawieniach zegarów”.
• Ostrzeżenie, gdy dysk zgłasza problem, antywirus nie działa albo na dysku z Windows kończy się miejsce. W trakcie gry się nie pokazuje.

#Porządki
• Przegląd: stan komputera. Tylko sprawdza.
• Czyszczenie: zbędne pliki, zdjęcia i dokumenty, które się nie otwierają, oraz sprawdzanie i naprawa plików Windows.
• Aktualizacje: nowe wersje Windows, sterowników i programów. Nic nie instaluje się samo.
• Co zajmuje miejsce: największe foldery i pliki. Kliknij folder dwa razy, żeby wejść do środka.
• Programy: odinstalowywanie. Potem widget pokaże foldery, które zostały po programie.
• Dodatki Windows: aplikacje dodane przez Windows oraz zakładka „Uciążliwe ustawienia”: reklamy, podpowiedzi, okienko klawiszy trwałych, końcówki plików. Zmiany cofniesz tym samym ptaszkiem.
• Autostart: co włącza się razem z komputerem. Wyłączenie niczego nie kasuje.

#Bezpieczeństwo zmian
• Rzeczy ryzykowne są ukryte. Po zaznaczeniu „Pokaż też ryzykowne” widać je na czerwono razem z powodem. Widget może czegoś nie wykryć.
• Punkty przywracania pozwalają cofnąć zmiany w Windows. Włączysz je w „Przeglądzie” przyciskiem „Ustaw”. Nie są kopią zdjęć ani dokumentów.

#Gdy coś przestało działać
• Program nie włącza się sam: wejdź w „Autostart” i zaznacz go z powrotem.
• Zniknął potrzebny plik: poszukaj go w Koszu.
• Brakuje usuniętej aplikacji: znajdziesz ją na szaro w „Dodatkach Windows”, z przyciskiem „Zainstaluj ze sklepu”.
• Windows się zawiesza albo pokazuje dziwne błędy: wejdź w „Czyszczenie”, zakładka „Pliki Windows”.
• Windows działa źle po zmianach: wpisz w menu Start „Odzyskiwanie” i wybierz przywracanie systemu. Potrzebny jest wcześniej zrobiony punkt przywracania.

#Historia zmian
Masz wersję {wersja}.
Wersja 1.0.3
• Sprawdzanie i naprawa plików Windows: „Czyszczenie”, zakładka „Pliki Windows”.
• Więcej przełączników: „Dodatki Windows”, zakładka „Uciążliwe ustawienia”.
• Krótsze opisy w całym programie.
• Pomoc opisuje wszystkie funkcje i ma historię zmian.
Wersja 1.0.2
• Na górze jest zawsze okno otwarte jako ostatnie.
Wersja 1.0.1
• Jeden wygląd wszystkich okien.
• Szukanie uszkodzonych zdjęć, filmów, muzyki i dokumentów.
• Dodatki i uciążliwe ustawienia Windows w jednym miejscu.
• Ostrzeżenie, gdy dysk ma problem albo antywirus nie działa.
• Rzeczy ryzykowne są domyślnie ukryte.
• Pomoc, skrót na pulpicie i przycisk „Aktualizuj widget”.
Wersja 0.9
• Pierwsza wersja.

" + OpisZegarow.Historia;

    public PanelPomoc()
    {
        Padding = new Padding((int)(14 * sk), (int)(10 * sk), (int)(6 * sk), (int)(8 * sk)); Controls.Add(new PoleTekstu(Tresc, sk));
    }
}
