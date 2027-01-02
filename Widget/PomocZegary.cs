// Pomoc i historia zmian zegarów, wspólne dla pełnej wersji i wersji z samymi zegarami.
using System;
using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;

static class OpisZegarow
{
    // Wiersze zaczynające się od # to nagłówki, a {wersja} zamienia się w numer programu.
    public const string Pomoc = @"#Zegary na pulpicie
• Zielone liczby są w normie, żółte są podwyższone, a czerwone oznaczają problem. W stylach innych niż klasyczny zwykłe liczby mają kolor stylu. Przy czerwonym procesorze lub pamięci zobaczysz strzałkę i nazwę programu, który najbardziej je obciąża.
• Menu otwiera prawy przycisk myszy na ikonie widgetu obok zegara. Jeśli jej nie widać, jest pod strzałką w górę.
• W „Ustawieniach zegarów” wybierzesz, co pokazują i jak się nazywają, a także układ, położenie, styl i przezroczystość. Przy otwartym oknie możesz przeciągnąć zegary myszą.
• Zegary schowasz skrótem klawiszowym z ustawień albo odznaczając w menu „Pokazuj zegary”.
• Na pełnym ekranie, czyli w grach i filmach, chowają się same. Zmienisz to w ustawieniach.
";

    // Dopisuj tylko zmiany widoczne w zegarach. Gdy tu nic nie przybywa, wersja z samymi zegarami zachowuje stary numer i plik.
    public const string Historia = @"#Historia zmian: zegary
Wersja 1.0.3
• Pomoc i historia zmian także w wersji z samymi zegarami.
Wersja 1.0.2
• „Ustawienia zegarów” nie zasłaniają już innych okien.
Wersja 1.0.1
• Pięć stylów do wyboru.
• Nowy wygląd okna ustawień i menu.
Wersja 0.9
• Pierwsza wersja.";
}

// Tekst pomocy: nagłówki, numery wersji i punkty. Tylko do czytania.
class PoleTekstu : RichTextBox
{
    readonly Font zwykla = new Font("Segoe UI", 10), gruba = new Font("Segoe UI", 12, FontStyle.Bold), wersja = new Font("Segoe UI", 10, FontStyle.Bold);

    public PoleTekstu(string tresc, float sk)
    {
        Font = zwykla; Dock = DockStyle.Fill; ReadOnly = true; BorderStyle = BorderStyle.None; BackColor = SystemColors.Window; TabStop = false; Cursor = Cursors.Default; DetectUrls = false; // własny Font: zmiana odziedziczonego kasuje pogrubienia
        foreach (string w in tresc.Replace("{wersja}", Assembly.GetExecutingAssembly().GetName().Version.ToString(3)).Replace("\r", "").Split('\n'))
        {
            bool n = w.StartsWith("#"), punkt = w.StartsWith("• "); SelectionFont = n ? gruba : w.StartsWith("Wersja ") ? wersja : zwykla;
            SelectionIndent = (int)((punkt ? 6 : 0) * sk); SelectionHangingIndent = (int)((punkt ? 12 : 0) * sk); AppendText((n ? w.Substring(1) : w) + "\n");
        }
        Select(0, 0);
    }

    protected override void Dispose(bool d) { base.Dispose(d); if (d) { zwykla.Dispose(); gruba.Dispose(); wersja.Dispose(); } }
}
#if PRACA

class OknoPomocy : Form
{
    const string Wydania = "https://github.com/Klimo67/widget-stanu-komputera/releases";
    const string Tresc = OpisZegarow.Pomoc + "\n#Nowe wersje\n" + @"• Masz wersję {wersja}. Ten program sam niczego nie sprawdza ani nie pobiera.
• Numer zmienia się tylko wtedy, gdy zmieni się coś w zegarach. Jeśli na stronie z wydaniami przy pliku Widget-same-cyferki jest ten sam numer, nie ma czego aktualizować.

" + OpisZegarow.Historia;

    public OknoPomocy(Icon ikona)
    {
        float sk; using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) sk = g.DpiX / 96f;
        Text = "Pomoc"; Icon = ikona; Font = new Font("Segoe UI", 10); StartPosition = FormStartPosition.CenterScreen; MaximizeBox = MinimizeBox = false;
        Rectangle e = Screen.PrimaryScreen.WorkingArea; ClientSize = new Size(Math.Min((int)(700 * sk), e.Width - 40), Math.Min((int)(560 * sk), e.Height - 80)); MinimumSize = new Size((int)(420 * sk), (int)(300 * sk));
        Panel tekst = new Panel(); tekst.Dock = DockStyle.Fill; tekst.Padding = new Padding((int)(14 * sk), (int)(10 * sk), (int)(6 * sk), (int)(8 * sk)); tekst.Controls.Add(new PoleTekstu(Tresc, sk));
        FlowLayoutPanel dol = new FlowLayoutPanel(); dol.Dock = DockStyle.Bottom; dol.AutoSize = true; dol.Padding = new Padding((int)(10 * sk), (int)(6 * sk), (int)(10 * sk), (int)(8 * sk));
        Button zamknij = Przycisk("Zamknij", delegate { Close(); }), wydania = Przycisk("Strona z wydaniami", delegate
        {
            try { using (Process.Start(Wydania)) { } } catch (Exception x) { MessageBox.Show(this, "Nie udało się otworzyć strony: " + x.Message, "Pomoc"); }
        });
        dol.Controls.Add(zamknij); dol.Controls.Add(wydania); Controls.Add(tekst); Controls.Add(dol); CancelButton = zamknij; Wyglad.Okno(this);
    }

    static Button Przycisk(string s, EventHandler e) { Button b = new Button(); b.Text = s; b.AutoSize = true; b.Padding = new Padding(8, 2, 8, 2); b.Click += e; return b; }
    protected override void OnShown(EventArgs e) { base.OnShown(e); Wyglad.NaWierzch(this); }
}
#endif
