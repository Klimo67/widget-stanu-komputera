// Pytania przed ryzykownymi zmianami i punkt przywracania Windows.
// Zwykłe pytanie jest przy rzeczach, które łatwo cofnąć. Czerwone trzeba przeczytać: przycisk działa dopiero po zaznaczeniu zgody i po 3 sekundach.
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Management;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

class Pytanie : Form
{
    readonly CheckBox zgoda = new CheckBox(), punkt = new CheckBox(); readonly Button tak = new Button(), nie = new Button(); readonly Timer zegar = new Timer(); readonly string napis; int czekaj;

    Pytanie(string tytul, string naglowek, string tresc, string przycisk, string potwierdzenie, bool zPunktem)
    {
        float sk; using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) sk = g.DpiX / 96f;
        napis = przycisk; bool grozne = potwierdzenie != null; czekaj = grozne ? 3 : 0;
        Text = tytul; Font = new Font("Segoe UI", 10); ShowInTaskbar = false; MaximizeBox = MinimizeBox = false; FormBorderStyle = FormBorderStyle.FixedDialog; StartPosition = FormStartPosition.CenterParent;
        AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink; Padding = new Padding(16);
        FlowLayoutPanel p = new FlowLayoutPanel(); p.FlowDirection = FlowDirection.TopDown; p.WrapContents = false; p.AutoSize = true; p.AutoSizeMode = AutoSizeMode.GrowAndShrink; p.Location = new Point(16, 16);
        int szer = (int)(520 * sk);
        Label a = new Label(); a.AutoSize = true; a.MaximumSize = new Size(szer, 0); a.UseMnemonic = false; a.Font = new Font("Segoe UI", 14, FontStyle.Bold); a.Text = naglowek; a.Margin = new Padding(3, 3, 3, 8); if (grozne) a.ForeColor = Color.Firebrick; p.Controls.Add(a);
        Label b = new Label(); b.AutoSize = true; b.MaximumSize = new Size(szer, 0); b.UseMnemonic = false; b.Text = tresc; b.Margin = new Padding(3, 0, 3, 10); p.Controls.Add(b);
        if (zPunktem)
        {
            if (PunktPrzywracania.Swiezy) Napis(p, "Punkt przywracania zrobiony przed chwilą już jest, więc nie tworzę drugiego.", szer, false);
            else if (PunktPrzywracania.Wlaczony != false) { punkt.AutoSize = true; punkt.Checked = true; punkt.Text = "Najpierw utwórz punkt przywracania Windows (zalecane, Windows zapyta o zgodę)"; p.Controls.Add(punkt); }
            else Napis(p, "Punkty przywracania są wyłączone, więc w razie kłopotów nie cofniesz Windows. Włączysz je na stronie „Przegląd”.", szer, true);
        }
        if (grozne) { zgoda.AutoSize = true; zgoda.MaximumSize = new Size(szer, 0); zgoda.UseMnemonic = false; zgoda.Text = potwierdzenie; zgoda.Font = new Font(Font, FontStyle.Bold); zgoda.CheckedChanged += delegate { Odswiez(); }; p.Controls.Add(zgoda); }
        FlowLayoutPanel g2 = new FlowLayoutPanel(); g2.AutoSize = true; g2.AutoSizeMode = AutoSizeMode.GrowAndShrink; g2.WrapContents = false; g2.Margin = new Padding(0, 10, 0, 0);
        nie.Text = "Nie, wróć"; tak.DialogResult = DialogResult.Yes; nie.DialogResult = DialogResult.No;
        if (przycisk == null) nie.Text = "OK";
        foreach (Button x in przycisk == null ? new Button[] { nie } : new Button[] { nie, tak }) { x.AutoSize = true; x.Padding = new Padding(8, 2, 8, 2); g2.Controls.Add(x); }
        p.Controls.Add(g2); Controls.Add(p);
        AcceptButton = CancelButton = nie; // Enter i Esc zawsze znaczą „nie”
        Wyglad.Okno(this); zegar.Interval = 1000; zegar.Tick += delegate { czekaj--; if (czekaj <= 0) zegar.Stop(); Odswiez(); }; Odswiez();
    }

    static void Napis(FlowLayoutPanel p, string s, int szer, bool czerwony) { Label l = new Label(); l.AutoSize = true; l.MaximumSize = new Size(szer, 0); l.Text = s; l.Margin = new Padding(3, 0, 3, 8); if (czerwony) l.ForeColor = Color.Firebrick; p.Controls.Add(l); }
    void Odswiez() { bool grozne = zgoda.Text != ""; tak.Text = czekaj > 0 ? napis + " (" + czekaj + ")" : napis; tak.Enabled = czekaj <= 0 && (!grozne || zgoda.Checked); }
    protected override void OnShown(EventArgs e) { base.OnShown(e); nie.Focus(); if (czekaj > 0) zegar.Start(); }
    protected override void Dispose(bool d) { if (d) zegar.Dispose(); base.Dispose(d); }

    // Sama wiadomość z przyciskiem „OK”.
    public static void Powiedz(Control okno, string tytul, string naglowek, string tresc) { using (Pytanie p = new Pytanie(tytul, naglowek, tresc, null, null, false)) p.ShowDialog(okno.TopLevelControl); }

    // potwierdzenie = null: zwykłe pytanie. W przeciwnym razie czerwone ostrzeżenie z tym zdaniem do zaznaczenia.
    public static bool Zadaj(Control okno, string tytul, string naglowek, string tresc, string przycisk, string potwierdzenie)
    { using (Pytanie p = new Pytanie(tytul, naglowek, tresc, przycisk, potwierdzenie, false)) return p.ShowDialog(okno.TopLevelControl) == DialogResult.Yes; }

    public static bool Zadaj(Control okno, string tytul, string naglowek, string tresc, string przycisk, string potwierdzenie, out bool punkt)
    { using (Pytanie p = new Pytanie(tytul, naglowek, tresc, przycisk, potwierdzenie, true)) { bool t = p.ShowDialog(okno.TopLevelControl) == DialogResult.Yes; punkt = t && p.punkt.Checked; return t; } }
}

static class PunktPrzywracania
{
    static DateTime zrobiony; // ostatni punkt utworzony przez ten widget od jego uruchomienia
    public static bool Swiezy { get { return DateTime.Now - zrobiony < TimeSpan.FromHours(6); } }

    // Windows trzyma listę dysków z ochroną systemu w SPP\Clients, ale zwykły użytkownik często nie ma tam wglądu.
    // Wtedy zostaje ogólny znacznik: 1 = włączone, 0 = wyłączone. null = nie da się sprawdzić.
    public static bool? Wlaczony
    {
        get
        {
            try
            {
                using (RegistryKey r = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\SPP\Clients"))
                {
                    string[] l = r == null ? null : r.GetValue("{09F7EDC5-294E-4180-AF6A-FB0E6A0E9513}") as string[]; if (l == null) return Ogolnie();
                    foreach (string s in l) if (s.IndexOf("(" + Sprzet.Systemowy + "%3A)", StringComparison.OrdinalIgnoreCase) >= 0 || s.IndexOf("(" + Sprzet.Systemowy + ":)", StringComparison.OrdinalIgnoreCase) >= 0) return true;
                }
            }
            catch { return Ogolnie(); }
            return false;
        }
    }

    static bool? Ogolnie()
    {
        try { using (RegistryKey r = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\SystemRestore")) { object o = r == null ? null : r.GetValue("RPSessionInterval"); if (o is int) return (int)o != 0; } }
        catch { }
        return null;
    }

    // Zwraca null, gdy punkt jest, albo opis problemu.
    public static string Utworz()
    {
        try
        {
            ProcessStartInfo s = new ProcessStartInfo(Application.ExecutablePath, "--punkt-przywracania"); s.Verb = "runas"; s.UseShellExecute = true;
            using (Process p = Process.Start(s)) { p.WaitForExit(); if (p.ExitCode != 0) return "Windows nie utworzył punktu przywracania."; }
            zrobiony = DateTime.Now; return null;
        }
        catch (System.ComponentModel.Win32Exception) { return "Nie było zgody na punkt przywracania."; }
        catch (Exception e) { return "Punkt przywracania: " + e.Message; }
    }

    // Uruchamiane po zgodzie administratora. Windows zwykle pozwala na jeden punkt na dobę i nie zgłasza błędu, dlatego sprawdzam, czy świeży punkt naprawdę jest.
    public static int JakoAdministrator()
    {
        try
        {
            ManagementScope z = new ManagementScope(@"\\.\root\default");
            using (ManagementClass k = new ManagementClass(z, new ManagementPath("SystemRestore"), null))
            {
                ManagementBaseObject a = k.GetMethodParameters("CreateRestorePoint"); a["Description"] = "Przed zmianami w widgecie"; a["RestorePointType"] = 1; a["EventType"] = 100;
                ManagementBaseObject w = k.InvokeMethod("CreateRestorePoint", a, null); if (Convert.ToUInt32(w["ReturnValue"]) != 0) return 5;
                foreach (ManagementObject o in k.GetInstances()) if (DateTime.UtcNow - Data(Convert.ToString(o["CreationTime"])) < TimeSpan.FromHours(25)) return 0;
            }
            return 5;
        }
        catch { return 5; }
    }

    static DateTime Data(string s) { DateTime d; return DateTime.TryParseExact(s.Substring(0, Math.Min(14, s.Length)), "yyyyMMddHHmmss", null, System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal, out d) ? d : DateTime.MinValue; }
}

static class Ryzyko
{
    // Jakie pliki otwiera dziś aplikacja ze sklepu, np. "JPG, PNG".
    public static string Otwiera(string rodzina)
    {
        string s = "";
        foreach (string e in new string[] { "jpg", "png", "heic", "mp4", "mp3", "pdf", "txt" })
            try
            {
                string id; using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\." + e + @"\UserChoice")) id = k == null ? null : k.GetValue("ProgId") as string;
                if (id == null) continue;
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Classes\" + id + @"\Application")) { string a = k == null ? null : k.GetValue("AppUserModelID") as string; if (a != null && a.StartsWith(rodzina + "!", StringComparison.OrdinalIgnoreCase)) s += (s == "" ? "" : ", ") + e.ToUpper(); }
            }
            catch { }
        return s;
    }

    public static bool MaDane(string id) { return Regex.IsMatch(id, @"StickyNotes|OneNote|SoundRecorder|Todos|OutlookForWindows|windowscommunicationsapps|king\.com|Solitaire", RegexOptions.IgnoreCase); }
}
