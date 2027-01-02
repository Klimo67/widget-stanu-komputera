// Aktualizacja samego widgetu z wydań na GitHubie. Nic nie dzieje się samo: sprawdza po kliknięciu i pobiera dopiero po drugim kliknięciu.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

static class NowaWersja
{
    const string Adres = "https://api.github.com/repos/Klimo67/widget-stanu-komputera/releases/latest"; // pomija szkice i wydania próbne
    const string Pliki = "https://github.com/Klimo67/widget-stanu-komputera/releases/download/";
    const string Paczka = @"^Widget-pelny-[\w.\-]+\.zip$", WPaczce = "Widget.exe", Produkt = "Widget stanu komputera";
    const int NajwiecejBajtow = 20000000;

    public class Wydanie { public Version Wersja; public string Url, Skrot; }

    static string Program_ { get { return Application.ExecutablePath; } }
    static string Stary { get { return Path.ChangeExtension(Program_, ".stary.exe"); } }
    static string Nowy { get { return Path.ChangeExtension(Program_, ".nowy.exe"); } }

    public static Version Moja { get { return Pelna(Assembly.GetExecutingAssembly().GetName().Version); } }
    public static string Napis(Version v) { return v.Revision > 0 ? v.ToString(4) : v.Build > 0 ? v.ToString(3) : v.ToString(2); }
    static Version Pelna(Version v) { return new Version(v.Major, v.Minor, Math.Max(0, v.Build), Math.Max(0, v.Revision)); } // 1.0 i 1.0.0.0 to ta sama wersja

    static byte[] Pobierz(string url, int najwiecej)
    {
        ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; // TLS 1.2
        HttpWebRequest r = (HttpWebRequest)WebRequest.Create(url); r.UserAgent = "WidgetStanu"; r.Timeout = r.ReadWriteTimeout = 15000;
        using (WebResponse o = r.GetResponse()) using (Stream s = o.GetResponseStream()) return Wczytaj(s, najwiecej);
    }

    static byte[] Wczytaj(Stream s, int najwiecej)
    {
        using (MemoryStream m = new MemoryStream())
        {
            byte[] b = new byte[65536]; int n;
            while ((n = s.Read(b, 0, b.Length)) > 0) { if (m.Length + n > najwiecej) throw new InvalidDataException("Plik jest za duży."); m.Write(b, 0, n); }
            return m.ToArray();
        }
    }

    // Zwraca null, gdy nie ma nowszej wersji.
    public static Wydanie Sprawdz()
    {
        string json;
        try { json = Encoding.UTF8.GetString(Pobierz(Adres, 2000000)); }
        catch (WebException e) { HttpWebResponse o = e.Response as HttpWebResponse; if (o != null && o.StatusCode == HttpStatusCode.NotFound) return null; throw; } // nie ma jeszcze żadnego zwykłego wydania
        Dictionary<string, object> d = (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(json); Version v;
        if (!Version.TryParse(Convert.ToString(d["tag_name"]).TrimStart('v', 'V'), out v)) return null;
        v = Pelna(v); if (v <= Moja) return null;
        foreach (object x in (object[])d["assets"])
        {
            Dictionary<string, object> p = (Dictionary<string, object>)x; object skrot; p.TryGetValue("digest", out skrot);
            if (!Regex.IsMatch(Convert.ToString(p["name"]), Paczka, RegexOptions.IgnoreCase)) continue;
            Wydanie w = new Wydanie(); w.Wersja = v; w.Url = Convert.ToString(p["browser_download_url"]); w.Skrot = Convert.ToString(skrot);
            if (!w.Url.StartsWith(Pliki, StringComparison.OrdinalIgnoreCase) || !w.Skrot.StartsWith("sha256:")) throw new InvalidDataException("Paczka na GitHubie wygląda inaczej niż zwykle.");
            return w;
        }
        return null; // jest numer, ale jeszcze bez pliku do pobrania
    }

    // Pobiera, sprawdza i podmienia program. Działający plik wolno przemianować, ale nie nadpisać.
    public static void Zainstaluj(Wydanie w)
    {
        byte[] zip = Pobierz(w.Url, NajwiecejBajtow), exe = null;
        using (SHA256 h = SHA256.Create()) if (!string.Equals("sha256:" + BitConverter.ToString(h.ComputeHash(zip)).Replace("-", ""), w.Skrot, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Pobrany plik jest uszkodzony.");
        using (ZipArchive z = new ZipArchive(new MemoryStream(zip)))
            foreach (ZipArchiveEntry e in z.Entries) if (string.Equals(e.FullName, WPaczce, StringComparison.OrdinalIgnoreCase)) using (Stream s = e.Open()) exe = Wczytaj(s, NajwiecejBajtow);
        if (exe == null) throw new InvalidDataException("W paczce nie ma programu.");
        try
        {
            File.WriteAllBytes(Nowy, exe); FileVersionInfo i = FileVersionInfo.GetVersionInfo(Nowy); Version v;
            if (i.ProductName != Produkt || !Version.TryParse(i.FileVersion, out v) || Pelna(v) != w.Wersja) throw new InvalidDataException("W paczce jest inna wersja, niż podaje GitHub.");
            File.Delete(Stary); File.Move(Program_, Stary);
            try { File.Move(Nowy, Program_); } catch { File.Move(Stary, Program_); throw; }
        }
        finally { try { File.Delete(Nowy); } catch { } }
    }

    public static void UruchomNowa()
    {
        ProcessStartInfo s = new ProcessStartInfo(Program_, "--po-aktualizacji " + Process.GetCurrentProcess().Id); s.UseShellExecute = false; s.WorkingDirectory = Application.StartupPath; Process.Start(s).Dispose();
    }

    // Nowa wersja czeka, aż stara się zamknie, i sprząta po niej.
    public static void Dokoncz(string id)
    {
        int n; if (int.TryParse(id, out n)) try { using (Process p = Process.GetProcessById(n)) p.WaitForExit(15000); } catch { }
        for (int i = 0; i < 10; i++) try { File.Delete(Stary); return; } catch { Thread.Sleep(200); }
    }

    public static string Opis(Exception e)
    {
        if (e is WebException) { HttpWebResponse o = ((WebException)e).Response as HttpWebResponse; return o != null && (int)o.StatusCode == 403 ? "GitHub prosi o przerwę. Spróbuj za godzinę." : "Nie mogę połączyć się z GitHubem. Sprawdź internet i spróbuj później."; }
        if (e is UnauthorizedAccessException) return "Windows nie pozwala zapisać plików w folderze widgetu. Przenieś go do zwykłego folderu, na przykład w Dokumentach.";
        return e is InvalidDataException ? e.Message : "Coś poszło nie tak: " + e.Message;
    }
}

class OknoAktualizacji : Form
{
    readonly ZnakPracy znak; readonly Label opis = new Label(); readonly Button tak = new Button(), zamknij = new Button(); readonly Func<bool> zajety; readonly MethodInvoker koniec; NowaWersja.Wydanie nowe; bool podmienia;

    // zajety: czy Porządki właśnie coś robią; koniec: zamyka widget, żeby mogła ruszyć nowa wersja
    public OknoAktualizacji(Icon ikona, Func<bool> zajety, MethodInvoker koniec)
    {
        this.zajety = zajety; this.koniec = koniec; float sk; using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) sk = g.DpiX / 96f;
        Text = "Aktualizacja widgetu"; Icon = ikona; Font = new Font("Segoe UI", 10); MaximizeBox = MinimizeBox = false; FormBorderStyle = FormBorderStyle.FixedDialog; StartPosition = FormStartPosition.CenterScreen;
        AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink; Padding = new Padding(16);
        FlowLayoutPanel p = new FlowLayoutPanel(); p.FlowDirection = FlowDirection.TopDown; p.WrapContents = false; p.AutoSize = true; p.AutoSizeMode = AutoSizeMode.GrowAndShrink; p.Location = new Point(16, 16);
        Wyglad.Tytul(p, "Aktualizacja widgetu", "Masz wersję " + NowaWersja.Napis(NowaWersja.Moja));
        znak = new ZnakPracy(sk); znak.Size = new Size((int)(430 * sk), (int)(40 * sk)); znak.Margin = new Padding(3, 8, 3, 8); p.Controls.Add(znak);
        opis.AutoSize = true; opis.MaximumSize = new Size((int)(430 * sk), 0); p.Controls.Add(opis);
        FlowLayoutPanel d = new FlowLayoutPanel(); d.AutoSize = true; d.AutoSizeMode = AutoSizeMode.GrowAndShrink; d.WrapContents = false; d.Margin = new Padding(0, 12, 0, 0);
        tak.Text = "Aktualizuj teraz"; tak.Visible = false; tak.Click += delegate { Podmien(); }; zamknij.Text = "Zamknij"; zamknij.Click += delegate { Close(); };
        foreach (Button b in new Button[] { tak, zamknij }) { b.AutoSize = true; b.Padding = new Padding(8, 2, 8, 2); d.Controls.Add(b); }
        p.Controls.Add(d); Controls.Add(p); CancelButton = zamknij; Wyglad.Okno(this); Podpowiedzi.Dodaj(p);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e); Wyglad.NaWierzch(this); znak.Ustaw(Praca.Trwa, "Sprawdzam…");
        WTle(delegate { nowe = NowaWersja.Sprawdz(); }, delegate
        {
            if (nowe == null) { znak.Ustaw(Praca.Gotowe, "Masz najnowszą wersję"); return; }
            znak.Ustaw(Praca.Gotowe, "Jest nowa wersja " + NowaWersja.Napis(nowe.Wersja)); opis.Text = "Widget pobierze ją z GitHuba, zamknie się i włączy od nowa. Twoje ustawienia zostaną."; tak.Visible = true; tak.Focus();
        });
    }

    void Podmien()
    {
        if (zajety()) { opis.Text = "Porządki jeszcze coś robią. Poczekaj, aż skończą, i kliknij jeszcze raz."; return; }
        podmienia = true; tak.Enabled = zamknij.Enabled = false; opis.Text = "Nie wyłączaj teraz komputera."; znak.Ustaw(Praca.Trwa, "Pobieram i podmieniam…");
        WTle(delegate { NowaWersja.Zainstaluj(nowe); }, delegate
        {
            podmienia = false; zamknij.Enabled = true;
            try { NowaWersja.UruchomNowa(); } catch { znak.Ustaw(Praca.Gotowe, "Nowa wersja jest gotowa"); opis.Text = "Zamknij widget i uruchom go jeszcze raz ze skrótu."; return; }
            koniec();
        });
    }

    void WTle(MethodInvoker praca, MethodInvoker potem)
    {
        Thread t = new Thread((ThreadStart)delegate
        {
            string blad = null; try { praca(); } catch (Exception e) { blad = NowaWersja.Opis(e); }
            try { BeginInvoke((MethodInvoker)delegate { if (blad == null) { potem(); return; } podmienia = false; zamknij.Enabled = true; tak.Visible = false; znak.Ustaw(Praca.Blad, "Nie udało się"); opis.Text = blad + " Masz nadal dotychczasową wersję."; }); } catch (InvalidOperationException) { }
        });
        t.IsBackground = true; t.Start();
    }

    protected override void OnFormClosing(FormClosingEventArgs e) { if (podmienia && e.CloseReason == CloseReason.UserClosing) e.Cancel = true; base.OnFormClosing(e); }
}
