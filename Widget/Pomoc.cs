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
        { "Rozpocznij przegląd", "Sprawdza stan komputera. Niczego nie zmienia. W tym czasie możesz przejść na inną stronę." },
        { "Sprawdź ponownie", "Sprawdza wszystko jeszcze raz. Niczego nie zmienia." },
        { "Co zajmuje miejsce", "Otwiera zakładkę, w której zobaczysz największe foldery i pliki." },
        { "Zabezpieczenia", "Otwiera Zabezpieczenia Windows, czyli antywirusa i zaporę." },
        { "Ustaw", "Otwiera okno Windows. Wybierz tam dysk C:, kliknij „Konfiguruj” i „Włącz ochronę systemu”." },
        { "Pokaż w Eksploratorze", "Otwiera folder, w którym to leży. Niczego nie usuwa." },
        { "Pokaż w folderze", "Otwiera folder, w którym leży ten plik. Niczego nie usuwa." },
        { "Pokaż w sklepie", "Otwiera stronę zaznaczonej aplikacji w Microsoft Store. Możesz tam sprawdzić, co to jest." },
        { "Zainstaluj ze sklepu", "Otwiera stronę aplikacji w Microsoft Store. Instalujesz ją tam sam przyciskiem „Pobierz”." },
        { "Pokaż też ryzykowne i pominięte", "Pokazuje też aktualizacje, które mogą popsuć inny program, oraz te, których nie chcesz dostawać." },
        { "Pokaż też ryzykowne", "Pokazuje też rzeczy, których usunięcie lub wyłączenie może coś zepsuć. Powód jest w kolumnie „Uwagi”. Jeśli nie masz pewności, zostaw je w spokoju." },
        { "Pokaż też odradzane", "Pokazuje też stare albo niebezpieczne sterowniki i BIOS. Lepiej ich nie instalować." },
        { "Pokaż podsumowanie po wyjściu", "Po zamknięciu gry pokaże najwyższe temperatury i zajętą pamięć." },
        { "Pokaż", "Pokazuje listę znalezionych ustawień i pozwala je poprawić. Nic nie zmieni się bez pytania." },
        // Czyszczenie
        { "Pliki tymczasowe", "Robocze pliki, które programy zostawiły po sobie. Nowszych niż 7 dni nie ruszam, bo mogą być jeszcze potrzebne." },
        { "Pliki instalacyjne po aktualizacjach NVIDIA", "Pobrane instalatory sterowników karty graficznej. Po instalacji są zbędne. Samego sterownika nie usuwam." },
        { "Stare raporty o błędach", "Zapiski Windows o programach, które się zawiesiły. Przydają się tylko przy szukaniu przyczyny awarii." },
        { "Pamięć podręczna grafiki", "Pliki, dzięki którym gry ładują się szybciej. Usuń je, gdy gra źle wyświetla obraz. Potem przez chwilę może przycinać." },
        { "Kosz", "Opróżnia Kosz na zawsze. Zajrzyj do niego najpierw, bo tych plików nie da się łatwo odzyskać." },
        { "Usuń zaznaczone", "Usuwa tylko to, co ma ptaszek. Najpierw zapyta." },
        { "Szukaj", "Szuka zdjęć, filmów, muzyki i dokumentów, które się nie otwierają. Samo szukanie niczego nie usuwa." },
        { "Otwórz", "Otwiera zaznaczony plik. Sprawdź tak, czy naprawdę jest zepsuty." },
        { "Jest dobry, nie pokazuj", "Zapamiętuje, że ten plik jest w porządku. Następnym razem nie będzie go na liście." },
        { "Zaznacz puste", "Zaznacza pliki, w których nic już nie ma, więc nie da się ich uratować." },
        { "Przenieś zaznaczone do Kosza", "Przenosi zaznaczone do Kosza. Dopóki go nie opróżnisz, możesz je przywrócić." },
        // Aktualizacje
        { "Sprawdź aktualizacje", "Szuka nowych wersji Windows, sterowników i programów. Niczego nie instaluje." },
        { "Aktualizuj wybrane", "Aktualizuje zaznaczoną pozycję. Przy programach najpierw zapyta, a przy Windows i sterownikach otworzy ustawienia Windows." },
        { "Nie proponuj tego", "Ukrywa aktualizacje tego programu. Przydaje się, gdy wszystko działa i nie chcesz ryzykować." },
        { "Windows Update", "Otwiera aktualizacje w ustawieniach Windows." },
        { "NVIDIA App", "Otwiera program NVIDIA albo stronę ze sterownikami do karty graficznej." },
        { "Grafika Intel", "Otwiera stronę Intela ze sterownikami do grafiki wbudowanej w procesor." },
        { "Grafika AMD", "Otwiera stronę AMD ze sterownikami do karty graficznej." },
        { "BIOS", "BIOS to program, który uruchamia komputer przed Windows. Otwieram tylko stronę producenta. Nie aktualizuj go bez potrzeby, a w trakcie nie odłączaj prądu." },
        // Co zajmuje miejsce
        { "Policz", "Liczy, ile zajmują foldery na wybranym dysku. Niczego nie usuwa." },
        { "W górę", "Wraca do folderu wyżej." },
        // Programy
        { "Odinstaluj zaznaczone", "Usuwa aplikacje, przy których jest ptaszek. Najpierw zapyta i powie, co stracisz." },
        { "Odinstaluj", "Usuwa zaznaczony program. Najpierw zapyta, potem otworzy się okno odinstalowania tego programu." },
        { "Odśwież", "Wczytuje listę jeszcze raz." },
        { "Aplikacje ze sklepu", "Otwiera listę aplikacji w ustawieniach Windows." },
        { "Zostaw", "Zamyka tę listę. Foldery zostaną na dysku." },
        // Dodatki Windows
        { "Pasek z pogodą", "Pogoda i wiadomości na pasku zadań. Ptaszek = pasek jest widoczny. Szary napis oznacza, że na tym komputerze go nie ma." },
        { "Samodzielne dogrywanie", "Windows potrafi sam doinstalować polecane aplikacje i gry, o które nikt nie prosił. Ptaszek = pozwalasz mu na to. Lepiej zostawić bez ptaszka." },
        { "Propozycje aplikacji", "Polecane aplikacje, czyli głównie reklamy w menu Start. Ptaszek = będą się pokazywać. Twoje programy zostają na miejscu." },
        { "Szukanie w internecie", "Gdy wpisujesz coś w wyszukiwarkę Windows, pokazuje ona też wyniki z internetu. Bez ptaszka szuka tylko na tym komputerze. Przeglądarka działa jak zwykle." },
        // Autostart
        { "Wyłącz z autostartu i zamknij", "Program zamknie się teraz i nie włączy się sam po uruchomieniu komputera. Nadal możesz go włączyć ręcznie." },
        { "Zamknij teraz", "Zamyka program tylko teraz. Przy następnym uruchomieniu komputera może włączyć się znowu." },
        // Ustawienia
        { "Pokazuj zegary też na pełnym ekranie", "Bez ptaszka zegary chowają się, gdy grasz albo oglądasz film na pełnym ekranie." },
        { "Aktualizuj widget", "Sprawdza na GitHubie, czy jest nowsza wersja widgetu. Gdy jest, zapyta, czy ją zainstalować." },
        { "Aktualizuj teraz", "Pobiera nową wersję widgetu z GitHuba i włącza ją. Twoje ustawienia zostają." },
        { "Dodaj skrót na pulpit", "Kładzie na pulpicie ikonę, którą uruchomisz widget albo otworzysz jego ustawienia." },
        { "Uruchamiaj razem z Windows", "Widget włączy się sam po uruchomieniu komputera." } };

    // tytuły w Przeglądzie
    static readonly string[,] Tytuly = {
        { "Wolne miejsce", "Gdy na dysku C: jest ciasno, Windows i programy zwalniają." },
        { "Zdrowie dysku", "Stan, który podaje sam dysk. Gdy zgłasza problem, od razu skopiuj ważne pliki gdzie indziej." },
        { "Antywirus", "Program, który chroni przed wirusami. Powinien być włączony i aktualny." },
        { "Zapora", "Pilnuje, żeby obce komputery nie łączyły się z Twoim." },
        { "Ustawienia bezpieczeństwa", "Na przykład czy Windows pyta o zgodę przed instalacją i czy pobiera poprawki." },
        { "Windows i sterowniki", "Czekające poprawki Windows. Sterownik to program, dzięki któremu działa sprzęt, np. dźwięk." },
        { "Aktualizacje programów", "Programy, które mają nowszą wersję." },
        { "Autostart", "Programy, które włączają się razem z komputerem. Im ich mniej, tym szybciej startuje." },
        { "Punkty przywracania", "Zapisane ustawienia Windows, do których można wrócić, gdy coś się zepsuje. Nie są kopią zdjęć ani dokumentów." },
        { "Bateria", "Każda bateria z czasem się zużywa. Poniżej 50% warto pomyśleć o wymianie." },
        { "Ostatnie uruchomienie", "Ponowne uruchomienie co jakiś czas pomaga, gdy komputer działa wolno." } };

    // początek identyfikatora aplikacji ze sklepu, do czego służy
    static readonly string[,] Aplikacje = {
        { "Microsoft.XboxGamingOverlay", "Okno otwierane klawiszami Win+G. Nagrywa gry i robi zrzuty ekranu." }, { "Microsoft.XboxSpeechToTextOverlay", "Zamienia rozmowy graczy na napisy w grach Xbox." },
        { "Microsoft.XboxIdentityProvider", "Loguje do konta Xbox. Potrzebuje go na przykład Minecraft, Forza i Game Pass. Gry ze Steama zwykle go nie używają." }, { "Microsoft.Xbox.TCUI", "Okna znajomych i zaproszeń w grach Xbox." },
        { "Microsoft.GamingApp", "Sklep z grami Microsoftu i Game Pass." }, { "MicrosoftWindows.CrossDevice", "Łączy komputer z telefonem. Używa go też „Łącze z telefonem”." }, { "Microsoft.YourPhone", "Pokazuje na komputerze powiadomienia, SMS-y i zdjęcia z telefonu." },
        { "MicrosoftCorporationII.QuickAssist", "Pozwala innej osobie zobaczyć Twój ekran i pomóc z daleka. Nie wpuszczaj tak nikogo, kto sam do Ciebie dzwoni." }, { "A-Volute.", "Dodatkowe ustawienia dźwięku w słuchawkach. Sam dźwięk działa bez niego." },
        { "AD2F1837.OMENLightStudio", "Zmienia kolory podświetlenia w sprzęcie OMEN." }, { "Microsoft.WindowsTerminal", "Okno do wpisywania poleceń. Większość osób go nie potrzebuje." }, { "Microsoft.ScreenSketch", "Robi zrzuty ekranu, otwiera się klawiszami Win+Shift+S." },
        { "Microsoft.MicrosoftOfficeHub", "Strona startowa usług Microsoft 365. Usunięcie jej nie usuwa Worda ani Excela." }, { "Microsoft.OutlookForWindows", "Program do poczty. To nie jest Outlook z pakietu Office." }, { "Microsoft.ZuneMusic", "Odtwarza muzykę i filmy zapisane na komputerze." },
        { "Microsoft.WindowsAlarms", "Budzik, minutnik i stoper." }, { "Microsoft.BearLandscapes", "Zestaw tapet na pulpit." }, { "Microsoft.Copilot", "Asystent AI Microsoftu." }, { "Clipchamp.", "Prosty program do montażu filmów." }, { "Microsoft.WindowsFeedbackHub", "Wysyła opinie o Windows do Microsoftu." },
        { "DuckDuckGo.", "Przeglądarka internetowa. Przed usunięciem sprawdź, czy nie masz w niej zakładek i haseł." }, { "Microsoft.Windows.Photos", "Otwiera i pozwala lekko poprawić zdjęcia." }, { "Microsoft.WindowsNotepad", "Otwiera proste pliki tekstowe." } };

    public static readonly string[] Zakladki = { "Stan komputera w jednym miejscu", "Usuwanie zbędnych i uszkodzonych plików", "Nowe wersje Windows, sterowników i programów", "Największe foldery i pliki", "Odinstalowywanie programów",
        "Aplikacje dodane przez Windows i ze sklepu", "Co włącza się razem z komputerem", "Krótka instrukcja" };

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
    // Wiersze zaczynające się od # to nagłówki.
    public const string Tresc = @"#Od czego zacząć
W menu po lewej kliknij „Przegląd”, potem „Rozpocznij przegląd” i popatrz na kropki. Zielona znaczy, że jest dobrze, żółta, że warto zajrzeć, a czerwona, że trzeba coś naprawić. Przycisk obok prowadzi we właściwe miejsce.
Znak u góry okna mówi, co się dzieje. Niebieski: jeszcze pracuję. Zielony: gotowe, możesz działać. Czerwony: coś się nie udało. Gdy przejdziesz na inną stronę, kropka w menu pokaże, czy tamta już skończyła.
Gdy nie wiesz, do czego coś służy, zatrzymaj na tym mysz. Po chwili pojawi się wyjaśnienie.

#Jak nie popsuć komputera
• Usuwaj tylko to, co rozpoznajesz. Jeśli nie masz pewności, zostaw.
• Rzeczy ryzykowne są ukryte. Po zaznaczeniu „Pokaż też ryzykowne” widać je na czerwono razem z powodem. Brak czerwonego koloru znaczy, że widget niczego nie wykrył, a nie że na pewno jest bezpiecznie.
• Włącz punkty przywracania: „Przegląd”, przycisk „Ustaw”. Dzięki nim można cofnąć Windows, gdy coś pójdzie źle.
• Punkt przywracania nie ratuje zdjęć ani dokumentów. Trzymaj ich kopię na innym dysku albo w chmurze.

#Strony w menu
• Przegląd: stan komputera. Tylko sprawdza.
• Czyszczenie: zbędne pliki oraz zdjęcia, filmy i dokumenty, które się nie otwierają.
• Aktualizacje: nowe wersje Windows, sterowników i programów. Nic nie instaluje się samo.
• Co zajmuje miejsce: największe foldery i pliki. Kliknij folder dwa razy, żeby wejść do środka.
• Programy: odinstalowywanie. Potem widget pokaże foldery, które zostały po programie.
• Dodatki Windows: aplikacje dodane przez Windows oraz uciążliwe ustawienia, na przykład reklamy w menu Start.
• Autostart: co włącza się razem z komputerem. Wyłączenie niczego nie kasuje.

#Zegary na pulpicie
• Zielone liczby są w normie, żółte są podwyższone, a czerwone oznaczają problem. Przy czerwonym procesorze lub pamięci zobaczysz strzałkę i nazwę programu, który najbardziej je obciąża.
• Kliknij prawym przyciskiem ikonę widgetu obok zegara, żeby otworzyć menu. Jeśli jej nie widać, kliknij tam strzałkę w górę.
• W „Ustawieniach zegarów” wybierzesz, co pokazują, jaki mają styl i gdzie stoją. Gdy to okno jest otwarte, możesz przeciągnąć zegary myszą. Schowasz je, odznaczając „Pokazuj zegary”.

#Nowa wersja widgetu
• W menu pod ikoną obok zegara kliknij „Aktualizuj widget”. Gdy jest nowsza wersja, widget zapyta, czy ją zainstalować. Gdy jej nie ma, nic się nie zmieni. Sam niczego nie sprawdza ani nie pobiera.

#Gdy coś przestało działać
• Program nie włącza się sam: wejdź w „Autostart” i zaznacz go z powrotem.
• Zniknął potrzebny plik: poszukaj go w Koszu.
• Brakuje usuniętej aplikacji: znajdziesz ją na szaro w „Dodatkach Windows”, z przyciskiem „Zainstaluj ze sklepu”.
• Windows działa źle po zmianach: wpisz w menu Start „Odzyskiwanie” i wybierz przywracanie systemu. Potrzebny jest wcześniej zrobiony punkt przywracania.";

    readonly RichTextBox r = new RichTextBox();
    public PanelPomoc()
    {
        Padding = new Padding((int)(14 * sk), (int)(10 * sk), (int)(6 * sk), (int)(8 * sk));
        r.Dock = DockStyle.Fill; r.ReadOnly = true; r.BorderStyle = BorderStyle.None; r.BackColor = SystemColors.Window; r.TabStop = false; r.Cursor = Cursors.Default; r.DetectUrls = false; Controls.Add(r);
        Font zwykla = new Font("Segoe UI", 10), gruba = new Font("Segoe UI", 12, FontStyle.Bold);
        foreach (string w in Tresc.Replace("\r", "").Split('\n'))
        {
            bool n = w.StartsWith("#"); r.SelectionFont = n ? gruba : zwykla; bool punkt = w.StartsWith("• "); r.SelectionIndent = (int)((punkt ? 6 : 0) * sk); r.SelectionHangingIndent = (int)((punkt ? 12 : 0) * sk);
            r.AppendText((n ? w.Substring(1) : w) + "\n");
        }
        r.Select(0, 0);
    }
}
