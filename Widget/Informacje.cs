// Okno „Informacje o systemie”: podstawowe dane o komputerze w jednym miejscu.
// Nie pokazuje numerów seryjnych ani nazwy użytkownika, więc tekst można bezpiecznie komuś wysłać.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

static class Informacje
{
    const string Bios = @"HARDWARE\DESCRIPTION\System\BIOS", Wersja = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion";

    static string Rejestr(string klucz, string pole)
    {
        try { using (RegistryKey k = Registry.LocalMachine.OpenSubKey(klucz)) return k == null ? "" : Convert.ToString(k.GetValue(pole)).Trim(); } catch { return ""; }
    }

    static List<ManagementObject> Pytaj(string przestrzen, string pytanie)
    {
        List<ManagementObject> l = new List<ManagementObject>();
        try { using (ManagementObjectSearcher q = new ManagementObjectSearcher(przestrzen, pytanie)) foreach (ManagementObject o in q.Get()) l.Add(o); } catch { }
        return l;
    }
    static long Liczba(ManagementObject o, string pole) { try { return Convert.ToInt64(o[pole] ?? 0L); } catch { return 0; } }
    static string Tekst(ManagementObject o, string pole) { try { return Convert.ToString(o[pole]).Trim(); } catch { return ""; } }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DEVMODE
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Nazwa;
        public short a, b, Rozmiar, c; public int d, e, f, g, h; public short i, j, k, l, m;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Forma;
        public short n; public int Bity, Szer, Wys, Flagi, Hz, o, p, q, r, s, t, u, v;
    }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettingsW(string ekran, int nr, ref DEVMODE m);

    static string GB(long b) { return Math.Round(b / 1073741824.0) + " GB"; }

    // Producenci zapisują NVIDIĘ jako 32.0.16.2147, a wszyscy znają ją jako 621.47.
    public static string Sterownik(long producent, string w)
    {
        string c = w.Replace(".", "");
        return producent == 0x10DE && Regex.IsMatch(w, @"^\d+\.\d+\.\d+\.\d{4}$") ? c.Substring(c.Length - 5, 3) + "." + c.Substring(c.Length - 2) : w;
    }

    public static List<string[]> Zbierz()
    {
        List<string[]> l = new List<string[]>();
        Action<string, string> dodaj = delegate(string a, string b) { if (b != null && b.Trim() != "") l.Add(new string[] { a, b.Trim() }); };

        string prod = Rejestr(Bios, "SystemManufacturer"), model = Rejestr(Bios, "SystemProductName");
        string plyta = (Rejestr(Bios, "BaseBoardManufacturer") + " " + Rejestr(Bios, "BaseBoardProduct")).Trim();
        // W składanych komputerach producent wpisuje często sam wzór, a nie nazwę.
        bool skladany = model == "" || model.IndexOf("System Product Name", StringComparison.OrdinalIgnoreCase) >= 0 || model.IndexOf("O.E.M", StringComparison.OrdinalIgnoreCase) >= 0;
        dodaj("Komputer", skladany ? "składany" : model.StartsWith(prod, StringComparison.OrdinalIgnoreCase) ? model : prod + " " + model);

        long rdzenie = 0, watki = 0; string cpu = "";
        foreach (ManagementObject o in Pytaj(@"root\cimv2", "SELECT Name, NumberOfCores, NumberOfLogicalProcessors FROM Win32_Processor"))
        { cpu = Tekst(o, "Name"); rdzenie += Liczba(o, "NumberOfCores"); watki += Liczba(o, "NumberOfLogicalProcessors"); }
        if (cpu == "") cpu = Rejestr(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString");
        dodaj("Procesor", Regex.Replace(cpu, @"\s+", " ") + (rdzenie > 0 ? "\nrdzenie: " + rdzenie + ", wątki: " + watki : ""));

        foreach (Karta k in Sprzet.Karty)
            dodaj("Karta graficzna", k.Model + (k.Pamiec >= 1L << 30 ? ", " + GB(k.Pamiec) : "") + (k.Sterownik != "" ? "\nsterownik " + Sterownik(k.Producent, k.Sterownik) : ""));

        List<ManagementObject> kosci = Pytaj(@"root\cimv2", "SELECT Capacity, ConfiguredClockSpeed FROM Win32_PhysicalMemory");
        long ram = 0, mhz = 0, gniazda = 0; List<string> rozm = new List<string>();
        foreach (ManagementObject o in kosci) { ram += Liczba(o, "Capacity"); mhz = Math.Max(mhz, Liczba(o, "ConfiguredClockSpeed")); rozm.Add(GB(Liczba(o, "Capacity"))); }
        foreach (ManagementObject o in Pytaj(@"root\cimv2", "SELECT MemoryDevices FROM Win32_PhysicalMemoryArray WHERE Use = 3")) gniazda += Liczba(o, "MemoryDevices");
        if (ram == 0) { Win.MEMORYSTATUSEX m = new Win.MEMORYSTATUSEX(); Win.GlobalMemoryStatusEx(m); dodaj("Pamięć RAM", GB((long)m.a)); }
        else dodaj("Pamięć RAM", GB(ram) + (mhz > 0 ? ", " + mhz + " MHz" : "") + "\nkości: " + string.Join(" + ", rozm.ToArray()) +
            (gniazda >= kosci.Count ? " (zajęte gniazda: " + kosci.Count + " z " + gniazda + ")" : ""));

        foreach (ManagementObject o in Pytaj(@"root\Microsoft\Windows\Storage", "SELECT FriendlyName, Size, MediaType, BusType FROM MSFT_PhysicalDisk"))
        {
            long typ = Liczba(o, "MediaType"), szyna = Liczba(o, "BusType");
            dodaj("Dysk", Tekst(o, "FriendlyName") + ", " + Math.Round(Liczba(o, "Size") / 1e9) + " GB" + (szyna == 17 ? ", SSD NVMe" : typ == 4 ? ", SSD" : typ == 3 ? ", talerzowy (HDD)" : "") + (szyna == 7 ? ", USB" : ""));
        }
        List<string> czesci = new List<string>();
        foreach (string d in Sprzet.Dyski)
            try { DriveInfo i = new DriveInfo(d); czesci.Add(d + ": wolne " + GB(i.AvailableFreeSpace) + " z " + GB(i.TotalSize)); } catch { }
        dodaj("Wolne miejsce", string.Join("\n", czesci.ToArray()));

        foreach (Screen s in Screen.AllScreens)
        {
            DEVMODE m = new DEVMODE(); m.Rozmiar = (short)Marshal.SizeOf(m);
            if (EnumDisplaySettingsW(s.DeviceName, -1, ref m)) dodaj("Ekran", m.Szer + " × " + m.Wys + (m.Hz > 1 ? ", " + m.Hz + " Hz" : ""));
        }

        string win = ""; foreach (ManagementObject o in Pytaj(@"root\cimv2", "SELECT Caption FROM Win32_OperatingSystem")) win = Tekst(o, "Caption").Replace("Microsoft ", "");
        if (win == "") win = Rejestr(Wersja, "ProductName");
        dodaj("System", win + ", " + (Environment.Is64BitOperatingSystem ? "64-bitowy" : "32-bitowy") + "\nwersja " + Rejestr(Wersja, "DisplayVersion") + ", kompilacja " + Rejestr(Wersja, "CurrentBuildNumber") + "." + Rejestr(Wersja, "UBR"));

        dodaj("Płyta główna", plyta);
        DateTime data; string kiedy = Rejestr(Bios, "BIOSReleaseDate");
        if (DateTime.TryParseExact(kiedy, "MM/dd/yyyy", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out data)) kiedy = data.ToString("yyyy-MM-dd");
        dodaj("BIOS", Rejestr(Bios, "BIOSVersion") + (kiedy != "" ? " z " + kiedy : ""));
        return l;
    }

    public static string JakoTekst(List<string[]> l)
    {
        StringBuilder s = new StringBuilder();
        foreach (string[] w in l) s.AppendLine(w[0] + ": " + w[1].Replace("\n", ", "));
        return s.ToString();
    }
}

class OknoInformacje : Form
{
    readonly TableLayoutPanel t = new TableLayoutPanel(); readonly Label stan = new Label(); readonly Button kopiuj = new Button(); ZnakPracy znak;
    public bool Gotowe;

    public OknoInformacje(Icon ikona)
    {
        Text = "Informacje o systemie"; Icon = ikona; Font = new Font("Segoe UI", 10); TopMost = true; MaximizeBox = false;
        FormBorderStyle = FormBorderStyle.FixedDialog; AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink; StartPosition = FormStartPosition.CenterScreen;
        Padding = new Padding(14);
        FlowLayoutPanel p = new FlowLayoutPanel(); p.FlowDirection = FlowDirection.TopDown; p.WrapContents = false; p.AutoSize = true; p.AutoSizeMode = AutoSizeMode.GrowAndShrink; p.Location = new Point(14, 14);
        float sk; using (Graphics r = Graphics.FromHwnd(IntPtr.Zero)) sk = r.DpiX / 96f;
        Wyglad.Tytul(p, "Informacje o systemie", "Bez numerów seryjnych i nazwy użytkownika, więc możesz to komuś wysłać");
        znak = new ZnakPracy(sk); znak.Size = new Size((int)(430 * sk), (int)(40 * sk)); znak.Margin = new Padding(3, 0, 3, 10); znak.Ustaw(Praca.Trwa, "Sprawdzam…"); p.Controls.Add(znak); Wyglad.Linie(t);
        t.ColumnCount = 2; t.AutoSize = true; t.AutoSizeMode = AutoSizeMode.GrowAndShrink; t.Margin = new Padding(0, 0, 0, 8); t.MinimumSize = new Size(420, 0); p.Controls.Add(t);
        FlowLayoutPanel g = new FlowLayoutPanel(); g.AutoSize = true; g.WrapContents = false; g.Margin = new Padding(0);
        kopiuj.Text = "Kopiuj"; kopiuj.AutoSize = true; kopiuj.Padding = new Padding(8, 2, 8, 2); kopiuj.Enabled = false; g.Controls.Add(kopiuj);
        Button z = new Button(); z.Text = "Zamknij"; z.AutoSize = true; z.Padding = new Padding(8, 2, 8, 2); z.Click += delegate { Close(); }; g.Controls.Add(z); CancelButton = z;
        stan.AutoSize = true; stan.Anchor = AnchorStyles.Left; g.Controls.Add(stan);
        p.Controls.Add(g); Controls.Add(p); Wyglad.Okno(this);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e); Activate(); TopMost = false;
        Thread w = new Thread((ThreadStart)delegate
        {
            List<string[]> l = Informacje.Zbierz();
            try { BeginInvoke((MethodInvoker)delegate { Pokaz(l); }); } catch { }
        });
        w.IsBackground = true; w.Start();
    }

    void Pokaz(List<string[]> l)
    {
        t.SuspendLayout(); int n = 0; string poprzedni = "";
        foreach (string[] w in l)
        {
            Label a = new Label(); a.Text = w[0] == poprzedni ? "" : w[0]; a.AutoSize = true; a.Font = new Font(Font, FontStyle.Bold); a.Margin = new Padding(3, 5, 18, 5);
            Label b = new Label(); b.Text = w[1]; b.AutoSize = true; b.Margin = new Padding(3, 5, 3, 5); b.UseMnemonic = false;
            t.Controls.Add(a, 0, n); t.Controls.Add(b, 1, n++); poprzedni = w[0];
        }
        t.ResumeLayout(true); znak.Ustaw(Praca.Gotowe, "Gotowe"); kopiuj.Enabled = true;
        kopiuj.Click += delegate { try { Clipboard.SetText(Informacje.JakoTekst(l)); stan.Text = "Skopiowane, możesz wkleić."; } catch { stan.Text = "Nie udało się skopiować."; } };
        Rectangle e = Screen.FromControl(this).WorkingArea; Location = new Point(e.Left + (e.Width - Width) / 2, Math.Max(e.Top, e.Top + (e.Height - Height) / 2));
        Gotowe = true;
    }
}
