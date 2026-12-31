// Rozpoznaje, co jest w tym komputerze: karty graficzne, dyski, producent.
// Dzięki temu ten sam Widget.exe działa na różnych komputerach.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

class Karta
{
    public string Id, Nazwa, Model = "", Sterownik = "";  // Id trafia do ustawień, Nazwa na widget, Model do okna ustawień
    public long Producent, Urzadzenie, Pamiec;
    public uint Wezel; public bool Udawana;
    public string LuidTekst; public long Luid; // numer karty nadawany przez Windows przy każdym starcie
    public int Bezczynna, BezLicznika;
    public double Uzycie, Temp = -1; public bool Spi;
}

static class Sprzet
{
    public static List<Karta> Karty = new List<Karta>();
    public static List<string> Dyski = new List<string>(); // same litery
    public static string Systemowy = "C", Producent = "", Model = "";
    const string KlasaGrafiki = "{4d36e968-e325-11ce-bfc1-08002be10318}";

    // test: np. "1002,1002,8086|C,E" udaje komputer z dwiema kartami AMD, Intelem i dyskami C: oraz E:.
    public static void Wykryj(string test)
    {
        try { Systemowy = Environment.SystemDirectory.Substring(0, 1).ToUpperInvariant(); } catch { }
        try
        {
            using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\BIOS"))
                if (k != null)
                {
                    Producent = (k.GetValue("SystemManufacturer") as string ?? "") + " " + (k.GetValue("BaseBoardManufacturer") as string ?? "");
                    Model = k.GetValue("SystemProductName") as string ?? "";
                }
        }
        catch { }
        if (test != null)
        {
            string[] c = test.Split('|');
            foreach (string s in c[0].Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            { Karta k = new Karta(); k.Producent = Convert.ToInt64(s, 16); k.Udawana = true; k.Model = "karta testowa"; Karty.Add(k); }
            foreach (string s in c[1].Split(',')) Dyski.Add(s);
        }
        else
        {
            try { ZnajdzKarty(); } catch { }
            foreach (DriveInfo d in DriveInfo.GetDrives())
                try { if (d.DriveType == DriveType.Fixed && d.IsReady) Dyski.Add(d.Name.Substring(0, 1).ToUpperInvariant()); } catch { }
        }
        Nazwij();
    }

    static void ZnajdzKarty()
    {
        List<Wpis> dx = Wpisy();
        using (RegistryKey pci = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\PCI"))
            foreach (string dev in pci.GetSubKeyNames())
                using (RegistryKey k = pci.OpenSubKey(dev))
                    foreach (string inst in k.GetSubKeyNames())
                        using (RegistryKey i = k.OpenSubKey(inst))
                        {
                            string cls = i.GetValue("ClassGUID") as string; uint wezel;
                            if (cls == null || cls.ToLowerInvariant() != KlasaGrafiki || dev.Length < 21) continue;
                            if (Win.CM_Locate_DevNodeW(out wezel, @"PCI\" + dev + @"\" + inst, 0) != 0) continue; // odłączona
                            Karta n = new Karta(); n.Wezel = wezel;
                            n.Producent = Convert.ToInt64(dev.Substring(4, 4), 16); n.Urzadzenie = Convert.ToInt64(dev.Substring(13, 4), 16);
                            string opis = i.GetValue("DeviceDesc") as string ?? ""; n.Model = opis.Substring(opis.LastIndexOf(';') + 1);
                            foreach (Wpis w in dx) if (w.Producent == n.Producent && w.Urzadzenie == n.Urzadzenie) { n.Pamiec = w.Pamiec; break; }
                            string drv = i.GetValue("Driver") as string;
                            if (drv != null) using (RegistryKey c = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\" + drv)) if (c != null) n.Sterownik = c.GetValue("DriverVersion") as string ?? "";
                            Karty.Add(n);
                        }
        // Najpierw karta z największą własną pamięcią: to ona zwykle obsługuje gry.
        Karty.Sort(delegate(Karta a, Karta b)
        {
            int r = b.Pamiec.CompareTo(a.Pamiec); if (r != 0) return r;
            r = a.Urzadzenie.CompareTo(b.Urzadzenie); return r != 0 ? r : a.Wezel.CompareTo(b.Wezel);
        });
    }

    static void Nazwij()
    {
        Dictionary<long, int> ile = new Dictionary<long, int>();
        foreach (Karta k in Karty)
        {
            int n; ile.TryGetValue(k.Producent, out n); ile[k.Producent] = ++n;
            string marka = k.Producent == 0x10DE ? "NVIDIA" : k.Producent == 0x8086 ? "INTEL" : k.Producent == 0x1002 ? "AMD" : "";
            k.Id = "gpu:" + k.Producent.ToString("x4") + (n > 1 ? "#" + n : "");
            k.Nazwa = ("GPU " + marka).Trim() + (n > 1 ? " " + n : "");
        }
    }

    public static bool Ma(long producent) { return Karty.Exists(delegate(Karta k) { return k.Producent == producent; }); }

    class Wpis { public long Producent, Urzadzenie, Luid, Widziana, Pamiec; }

    // Lista kart zapisana przez Windows; jej odczyt nie budzi uśpionej karty.
    static List<Wpis> Wpisy()
    {
        List<Wpis> l = new List<Wpis>();
        try
        {
            using (RegistryKey dx = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\DirectX"))
                if (dx != null)
                    foreach (string n in dx.GetSubKeyNames())
                        using (RegistryKey k = dx.OpenSubKey(n))
                        {
                            object v = k.GetValue("VendorId"), d = k.GetValue("DeviceId"), a = k.GetValue("AdapterLuid"); if (v == null || d == null || a == null) continue;
                            Wpis w = new Wpis(); w.Producent = Convert.ToInt64(v); w.Urzadzenie = Convert.ToInt64(d); w.Luid = Convert.ToInt64(a);
                            w.Widziana = Convert.ToInt64(k.GetValue("LastSeen") ?? 0L); w.Pamiec = Convert.ToInt64(k.GetValue("DedicatedVideoMemory") ?? 0L);
                            l.Add(w);
                        }
        }
        catch { }
        l.Sort(delegate(Wpis a, Wpis b) { return b.Widziana.CompareTo(a.Widziana); });
        return l;
    }

    // Numer karty zmienia się po restarcie lub aktualizacji sterownika. Dwie takie same karty dostają różne numery.
    public static void OdswiezNumery()
    {
        List<long> zajete = new List<long>();
        foreach (Karta k in Karty) if (k.LuidTekst != null) zajete.Add(k.Luid);
        List<Wpis> dx = Wpisy();
        foreach (Karta k in Karty)
        {
            if (k.LuidTekst != null || k.Spi || k.Udawana) continue;
            foreach (Wpis w in dx)
                if (w.Producent == k.Producent && w.Urzadzenie == k.Urzadzenie && !zajete.Contains(w.Luid))
                {
                    k.Luid = w.Luid; zajete.Add(w.Luid);
                    k.LuidTekst = string.Format("luid_0x{0:X8}_0x{1:X8}", (uint)(w.Luid >> 32), (uint)w.Luid).ToLowerInvariant();
                    break;
                }
        }
    }

    // Sprawdza stan zasilania karty bez budzenia jej. Gdy stanu nie da się odczytać, zwraca false.
    public static bool Uspiona(Karta k)
    {
        if (k.Udawana) return false;
        Win.DEVPROPKEY key = new Win.DEVPROPKEY();
        key.fmtid = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"); key.pid = 32;
        byte[] b = new byte[256]; uint size = 256, type;
        if (Win.CM_Get_DevNode_PropertyW(k.Wezel, ref key, out type, b, ref size, 0) != 0) return false;
        return BitConverter.ToInt32(b, 4) > 1; // 1 = D0, pełna praca
    }

    [StructLayout(LayoutKind.Sequential)] struct OTWORZ { public uint L; public int H; public uint Karta; }
    [StructLayout(LayoutKind.Sequential)] struct PYTANIE { public uint Karta; public int Rodzaj; public IntPtr Dane; public int Rozmiar; }
    [StructLayout(LayoutKind.Sequential)] struct ZAMKNIJ { public uint Karta; }
    [DllImport("gdi32.dll")] static extern int D3DKMTOpenAdapterFromLuid(ref OTWORZ o);
    [DllImport("gdi32.dll")] static extern int D3DKMTQueryAdapterInfo(ref PYTANIE p);
    [DllImport("gdi32.dll")] static extern int D3DKMTCloseAdapter(ref ZAMKNIJ z);

    // Temperatura z Windows (to samo źródło co Menedżer zadań), dla każdej marki; -1, gdy karta jej nie podaje.
    public static double Temperatura(Karta k)
    {
        OTWORZ o = new OTWORZ(); o.L = (uint)k.Luid; o.H = (int)(k.Luid >> 32);
        IntPtr p = IntPtr.Zero;
        try
        {
            if (D3DKMTOpenAdapterFromLuid(ref o) != 0) return -1;
            try
            {
                p = Marshal.AllocHGlobal(64); for (int i = 0; i < 64; i += 4) Marshal.WriteInt32(p, i, 0);
                PYTANIE q = new PYTANIE(); q.Karta = o.Karta; q.Rodzaj = 62; q.Dane = p; q.Rozmiar = 64;
                if (D3DKMTQueryAdapterInfo(ref q) != 0) return -1;
                double t = Marshal.ReadInt32(p, 56) / 10.0; return t > 0 && t < 150 ? t : -1;
            }
            finally { ZAMKNIJ z = new ZAMKNIJ(); z.Karta = o.Karta; D3DKMTCloseAdapter(ref z); }
        }
        catch { return -1; }
        finally { if (p != IntPtr.Zero) Marshal.FreeHGlobal(p); }
    }

#if !PRACA
    // Strona ze sterownikami i BIOS-em producenta komputera; null, gdy producent jest nieznany.
    public static string StronaProducenta(string producent, string model, out string nazwa)
    {
        string p = " " + producent.ToLowerInvariant() + " ";
        string[,] l = {
            { "hp", " hp ", "https://support.hp.com/drivers" }, { "HP", "hewlett", "https://support.hp.com/drivers" }, { "Dell", "dell", "https://www.dell.com/support/home" },
            { "Lenovo", "lenovo", "https://pcsupport.lenovo.com" }, { "ASUS", "asus", "https://www.asus.com/support/" }, { "Acer", "acer", "https://www.acer.com/support" },
            { "MSI", "micro-star", "https://www.msi.com/support" }, { "Gigabyte", "gigabyte", "https://www.gigabyte.com/Support" }, { "ASRock", "asrock", "https://www.asrock.com/support/index.asp" } };
        for (int i = 0; i < l.GetLength(0); i++)
            if (p.Contains(l[i, 1]))
            {
                nazwa = l[i, 0] == "hp" ? "HP" : l[i, 0];
                return nazwa == "HP" && model.Contains("OMEN") && model.Contains("15-ek0") ? "https://support.hp.com/us-en/drivers/omen-15-ek0000-laptop-pc-series/32827267" : l[i, 2];
            }
        nazwa = ""; return null;
    }
#endif
}
