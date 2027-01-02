// Pierwsze uruchomienie: pytanie o skrót na pulpicie i o start razem z Windows.
using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;

static class Skrot
{
    public static string Folder = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory); // test podmienia ten folder
    static string Program { get { return Application.ExecutablePath; } }

    // Program uruchomiony prosto z ZIP-a leży w folderze tymczasowym, który Windows potem czyści.
    public static bool Tymczasowy { get { return Program.StartsWith(Path.GetTempPath(), StringComparison.OrdinalIgnoreCase); } }

    static bool Nasz(dynamic powloka, string plik) { return string.Equals((string)powloka.CreateShortcut(plik).TargetPath, Program, StringComparison.OrdinalIgnoreCase); }

    // Zwraca null, gdy się udało. Cudzego skrótu o tej samej nazwie nie nadpisuje.
    public static string Dodaj(out bool juzByl)
    {
        juzByl = false;
        try
        {
            dynamic powloka = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
            foreach (string s in Directory.GetFiles(Folder, "*.lnk")) { bool nasz = false; try { nasz = Nasz(powloka, s); } catch { } if (nasz) { juzByl = true; return null; } }
            string plik = Path.Combine(Folder, "Widget stanu.lnk"); for (int i = 2; File.Exists(plik); i++) plik = Path.Combine(Folder, "Widget stanu (" + i + ").lnk");
            dynamic l = powloka.CreateShortcut(plik); l.TargetPath = Program; l.WorkingDirectory = Application.StartupPath; l.IconLocation = Program + ",0"; l.Description = "Widget stanu komputera"; l.Save(); return null;
        }
        catch (Exception e) { return e.Message; }
    }
}

static class StartZWindows
{
    const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run", Klucz = "WidgetStanu";
    public static bool Wlaczony { get { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Run)) return k != null && k.GetValue(Klucz) != null; } }
    public static void Ustaw(bool tak) { using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Run)) if (tak) k.SetValue(Klucz, "\"" + Application.ExecutablePath + "\" --autostart"); else k.DeleteValue(Klucz, false); }
}

class OknoPowitalne : Form
{
    public OknoPowitalne(Icon ikona)
    {
        float sk; using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) sk = g.DpiX / 96f;
        Text = "Widget stanu komputera"; Icon = ikona; Font = new Font("Segoe UI", 10); TopMost = true; MaximizeBox = MinimizeBox = false; FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterScreen; AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink; Padding = new Padding(16);
        FlowLayoutPanel p = new FlowLayoutPanel(); p.FlowDirection = FlowDirection.TopDown; p.WrapContents = false; p.AutoSize = true; p.AutoSizeMode = AutoSizeMode.GrowAndShrink; p.Location = new Point(16, 16);
        Wyglad.Tytul(p, "Widget już działa", "Zegary są na pulpicie. Wybierz, co jeszcze włączyć.");
        CheckBox skrot = Pole("Dodaj skrót na pulpit", true), start = Pole("Uruchamiaj razem z Windows", false); Label stan = new Label();
        stan.AutoSize = true; stan.MaximumSize = new Size((int)(430 * sk), 0); stan.Margin = new Padding(3, 8, 3, 3); stan.Text = "Ustawienia zegarów i Pomoc znajdziesz pod ikoną widgetu obok zegara. Kliknij ją prawym przyciskiem myszy.";
        if (Skrot.Tymczasowy) { skrot.Checked = false; skrot.Enabled = start.Enabled = false; stan.ForeColor = Color.Firebrick; stan.Text = "Program działa z folderu tymczasowego, pewnie prosto z pliku ZIP. Zamknij go, wypakuj cały ZIP do zwykłego folderu i uruchom stamtąd. Wtedy dodasz skrót."; }
        Button ok = new Button(); ok.Text = "Gotowe"; ok.AutoSize = true; ok.Padding = new Padding(8, 2, 8, 2); ok.Margin = new Padding(3, 14, 3, 3);
        ok.Click += delegate
        {
            bool byl; string blad = skrot.Checked ? Skrot.Dodaj(out byl) : null;
            try { if (start.Checked) StartZWindows.Ustaw(true); } catch (Exception e) { blad = e.Message; }
            if (blad == null) { Close(); return; }
            skrot.Checked = start.Checked = false; stan.ForeColor = Color.Firebrick; stan.Text = "Nie udało się: " + blad + " Kliknij „Gotowe”, żeby zamknąć to okno.";
        };
        p.Controls.Add(skrot); p.Controls.Add(start); p.Controls.Add(stan); p.Controls.Add(ok); Controls.Add(p); AcceptButton = ok; Wyglad.Okno(this); Podpowiedzi.Dodaj(p);
    }
    protected override void OnShown(EventArgs e) { base.OnShown(e); Wyglad.NaWierzch(this); }
    static CheckBox Pole(string s, bool z) { CheckBox c = new CheckBox(); c.Text = s; c.AutoSize = true; c.Checked = z; return c; }
}
