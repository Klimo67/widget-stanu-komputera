// Co może się zepsuć po odinstalowaniu albo aktualizacji programu.
// Część rzeczy widget wykrywa sam na danym komputerze (gry z programu, domyślne programy, antywirus, sterowniki), a resztę podpowiadają znane wzory nazw.
using System;
using System.Collections.Generic;
using System.IO;
using System.Management;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

static class Powiazania
{
    static bool Ma(string s, string wzor) { return Regex.IsMatch(s ?? "", wzor, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant); }

    // Wzór nazwy, ostrzeżenie, "1" = groźne (ukryte na liście), "0" = tylko dopisek w pytaniu.
    static readonly string[,] Rodzaje = {
        { @"Epic Games Launcher|GOG GALAXY|EA app|Ubisoft Connect|Battle\.net|Rockstar Games Launcher|^Steam$|Xbox", "Gry, które go używają, mogą się bez niego nie uruchomić albo znikną razem z nim.", "1" },
        { @"\b(avast|avg|eset|bitdefender|kaspersky|avira|mcafee|norton|malwarebytes|f-secure|g data|sophos|trend micro|antivirus|antywirus)\b", "To ochrona przed wirusami. Po usunięciu sprawdź w „Przeglądzie”, czy inny antywirus działa.", "1" },
        { @"Google Chrome|Firefox|\bOpera\b|\bBrave\b|Vivaldi", "To przeglądarka. Zapisane hasła i zakładki mogą przepaść, jeśli nie masz włączonej synchronizacji.", "1" },
        { @"KeePass|Bitwarden|1Password|LastPass|Dashlane|Authy|Authenticator", "To program do haseł lub kodów logowania. Najpierw upewnij się, że masz do nich inny dostęp.", "1" },
        { @"Ledger Live|Electrum|^Exodus\b|Bitcoin Core|Trezor", "To portfel kryptowalut. Bez zapisanej frazy odzyskiwania możesz stracić dostęp do pieniędzy.", "1" },
        { @"Microsoft (Office|365)|LibreOffice|OpenOffice", "Nie otworzysz bez niego dokumentów. Do ponownej instalacji płatnego pakietu potrzebna jest licencja.", "1" },
        { @"e-?pity|e-?deklaracje|\bPIT\b|Płatnik|program do pit", "To program do rozliczeń. Zapisane w nim deklaracje mogą przepaść, więc najpierw zrób ich kopię.", "1" },
        { @"Subiekt|Rachmistrz|Rewizor|\bInsERT\b|Comarch|\bOptima\b|Symfonia|WAPRO|\benova|Raks\b|\bfaktur|księgow", "To program firmowy lub księgowy. Najpierw zrób kopię jego danych.", "1" },
        { @"Szafir|proCertum|SimplySign|Certum|Sigillum|e-?dow[oó]d|CryptoCard|podpis elektroniczny", "Służy do podpisu elektronicznego albo e-dowodu. Bez niego nie podpiszesz dokumentów.", "1" },
        { @"SQL Server|PostgreSQL|MySQL|MariaDB|Firebird|InterBase|Oracle Database", "To baza danych. Inne programy mogą trzymać w niej swoje dane.", "1" },
        { @"\bJava\b|\bJRE\b|\bJDK\b|OpenJDK|Temurin|^Python\b|^Node\.js|Crystal Reports|Access.*(Runtime|Engine)|Adobe AIR|Silverlight", "Inne programy mogą go potrzebować, żeby się uruchomić.", "1" },
        { @"\bVPN\b|WireGuard|Hamachi|ZeroTier|Tailscale|AnyConnect|FortiClient|GlobalProtect", "Odpowiada za połączenie z siecią, np. z pracą. Bez niego możesz stracić do niej dostęp.", "1" },
        { @"VeraCrypt|TrueCrypt|Acronis|Veeam|Macrium|Todo Backup|AOMEI Backup|Cobian", "Odpowiada za kopie zapasowe albo zaszyfrowane pliki. Bez niego możesz ich nie otworzyć.", "1" },
        { @"VirtualBox|VMware|Docker|BlueStacks|NoxPlayer|LDPlayer|\bMEmu\b", "Mogą zniknąć zainstalowane w nim systemy, gry i aplikacje.", "1" },
        { @"Thunderbird|eM Client|The Bat!", "To program pocztowy. Część listów może być zapisana tylko w nim.", "1" },
        { @"OneDrive|Dropbox|Google Drive|iCloud|pCloud|\bMEGA(sync)?\b", "Pliki, które są tylko w chmurze, przestaną być widoczne na komputerze.", "1" },
        { @"printer|drukark|scanner|skaner|\b(Canon|Epson|Brother|Lexmark|Kyocera|Xerox)\b", "Drukarka albo skaner mogą przestać działać.", "1" },
        { @"touchpad|trackpad|wi-?fi|wireless lan|ethernet|hotkey|\bOMEN|audio (driver|control|console)|Dolby|Nahimic|firmware|thunderbolt|\bdrivers?\b|sterownik|chipset|bluetooth", "Może po nim przestać działać dźwięk, touchpad, klawisze funkcyjne, obraz albo internet.", "1" },
        { @"Logitech|G HUB|Razer|SteelSeries|Corsair|iCUE|HyperX|Endorfy", "Mogą zniknąć ustawienia klawiatury, myszki lub podświetlenia.", "0" },
        { @"Vortex|Mod Organizer", "Mody w grach mogą przestać działać.", "0" } };

    // Ten program | od niego może zależeć | co się może stać. Ostrzegam tylko wtedy, gdy oba są zainstalowane.
    static readonly string[,] Pary = {
        { @"Adobe (Acrobat|Reader|AIR)", @"e-?pity|e-?deklaracje|\bPIT\b|Płatnik", "może używać Adobe do formularzy i wydruków" },
        { @"\bJava\b|\bJRE\b|\bJDK\b|OpenJDK|Temurin", @"Szafir|proCertum|e-?mikrofirma|e-?pity|e-?deklaracje|Płatnik|LibreOffice|OpenOffice|Minecraft|JDownloader|Eclipse", "może potrzebować Javy" },
        { @"SQL Server|PostgreSQL|MySQL|MariaDB|Firebird", @"Subiekt|Rachmistrz|Rewizor|\bInsERT\b|Comarch|\bOptima\b|Symfonia|WAPRO|\benova|Raks\b|Płatnik", "może trzymać dane w tej bazie" },
        { @"Microsoft (Office|365)|Access.*(Runtime|Engine)|Crystal Reports", @"Subiekt|Rachmistrz|Rewizor|\bInsERT\b|Comarch|\bOptima\b|Symfonia|WAPRO|\benova|Płatnik", "może go używać do zestawień i wydruków" },
        { @"Bonjour|Apple (Application|Mobile Device) Support", @"iTunes|iCloud", "może bez niego nie działać" },
        { @"VirtualBox", @"Nox|BlueStacks|Genymotion|Vagrant|\bMEmu\b", "może z niego korzystać" },
        { @"TAP-Windows|Wintun|WinPcap|Npcap", @"VPN|Wireshark|Nmap", "może go potrzebować do połączenia" } };

    static bool W(string plik, string folder) { return plik != "" && folder != "" && (plik.TrimEnd('\\') + "\\").StartsWith(folder + "\\", StringComparison.OrdinalIgnoreCase); }
    static string Sf(Environment.SpecialFolder f) { return Environment.GetFolderPath(f); }

    // Własny folder programu. Pusty, gdy nie da się go pewnie ustalić.
    public static string Katalog(ProgramWpis p)
    {
        string s = p.Folder;
        if (s == "")
        {
            string exe, o; Programy.Rozloz(p.Polecenie, out exe, out o); if (exe == "") return "";
            try { s = Path.GetDirectoryName(exe); if (Ma(Path.GetFileName(s), @"^(uninstall(er)?|uninst|bin|setup|installer|_?unins.*)$")) s = Path.GetDirectoryName(s); } catch { return ""; }
        }
        try { s = Path.GetFullPath(Environment.ExpandEnvironmentVariables(s)).TrimEnd('\\'); } catch { return ""; }
        if (s.Split('\\').Length < 3 && !Directory.Exists(s) || s.Length < 4 || W(s, Sf(Environment.SpecialFolder.Windows)) || Ma(s, @"\\(Package Cache|InstallShield Installation Information|Common Files)(\\|$)")) return "";
        foreach (Environment.SpecialFolder f in new Environment.SpecialFolder[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.CommonApplicationData, Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolder.ApplicationData, Environment.SpecialFolder.UserProfile })
            if (W(Sf(f), s)) return ""; // folder wspólny dla wielu programów
        return s;
    }

    static string PlikZPolecenia(string s)
    {
        s = Environment.ExpandEnvironmentVariables(s ?? "").Trim(); if (s == "") return "";
        if (s[0] == '"') { int k = s.IndexOf('"', 1); return k > 0 ? s.Substring(1, k - 1) : ""; }
        Match m = Regex.Match(s, @"^.*?\.exe", RegexOptions.IgnoreCase); return m.Success ? m.Value : "";
    }

    static string Otwiera(string wybor, string zwykly)
    {
        string id = null; using (RegistryKey k = Registry.CurrentUser.OpenSubKey(wybor)) if (k != null) id = k.GetValue("ProgId") as string;
        if (id == null && zwykly != null) using (RegistryKey k = Registry.ClassesRoot.OpenSubKey(zwykly)) if (k != null) id = k.GetValue(null) as string;
        if (string.IsNullOrEmpty(id)) return "";
        using (RegistryKey k = Registry.ClassesRoot.OpenSubKey(id + @"\shell\open\command")) return k == null ? "" : PlikZPolecenia(k.GetValue(null) as string);
    }

    // Domyślne programy: opis i plik, który to otwiera.
    static List<string[]> Domyslne()
    {
        List<string[]> l = new List<string[]>();
        foreach (string e in new string[] { "pdf", "docx", "xlsx", "jpg", "png", "heic", "mp4", "mp3", "zip", "rar", "txt" })
            try { l.Add(new string[] { "pliki " + e.ToUpper(), Otwiera(@"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\." + e + @"\UserChoice", "." + e), e == "zip" || e == "rar" || e == "txt" ? "0" : "1" }); } catch { }
        foreach (string[] u in new string[][] { new string[] { "https", "strony internetowe" }, new string[] { "mailto", "pocztę" } })
            try { l.Add(new string[] { u[1], Otwiera(@"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\" + u[0] + @"\UserChoice", null), "1" }); } catch { }
        return l;
    }

    // Pliki wszystkich antywirusów zgłoszonych w Windows, także tych, których nazwy nie znam.
    public static List<string> Antywirusy()
    {
        List<string> l = new List<string>();
        try
        {
            using (ManagementObjectSearcher q = new ManagementObjectSearcher(@"root\SecurityCenter2", "SELECT pathToSignedProductExe FROM AntiVirusProduct"))
                foreach (ManagementObject o in q.Get()) { string s = Environment.ExpandEnvironmentVariables(Convert.ToString(o["pathToSignedProductExe"])).Trim('"'); if (s.Contains(":\\")) l.Add(s); }
        }
        catch { }
        return l;
    }

    static List<string> Sterowniki()
    {
        List<string> l = new List<string>();
        try
        {
            using (RegistryKey r = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services"))
                foreach (string n in r.GetSubKeyNames())
                    try
                    {
                        using (RegistryKey k = r.OpenSubKey(n)) { object t = k.GetValue("Type"); string s = k.GetValue("ImagePath") as string; if (t is int && ((int)t == 1 || (int)t == 2) && s != null && s.Contains(":\\")) l.Add(s.Substring(s.IndexOf(":\\") - 1)); }
                    }
                    catch { }
        }
        catch { }
        return l;
    }

    static string Lacz(List<string> l, int ile)
    {
        StringBuilder b = new StringBuilder(); for (int i = 0; i < Math.Min(ile, l.Count); i++) b.Append(i == 0 ? "" : ", ").Append(l[i]);
        if (l.Count > ile) b.Append(" i jeszcze ").Append(l.Count - ile); return b.ToString();
    }

    // Gry ze Steama mają dowolne nazwy, więc nie porównuję ich ze wzorami.
    static bool GraSteam(ProgramWpis p) { return Ma(p.Polecenie, @"steam://uninstall"); }

    static List<string> ZPar(string nazwa, List<ProgramWpis> l)
    {
        List<string> w = new List<string>();
        for (int i = 0; i < Pary.GetLength(0); i++)
        {
            if (!Ma(nazwa, Pary[i, 0])) continue;
            foreach (ProgramWpis q in l) if (q.Nazwa != nazwa && !GraSteam(q) && Ma(q.Nazwa, Pary[i, 1]) && !Ma(q.Nazwa, Pary[i, 0])) w.Add("Masz też program " + q.Nazwa + ", który " + Pary[i, 2] + ".");
        }
        return w;
    }

    // Uzupełnia Ryzyko (groźne) i Dopisek (mniej ważne) przy każdym programie.
    public static void Ocen(List<ProgramWpis> l)
    {
        List<string[]> dom = Domyslne(); List<string> av = Antywirusy(), ster = Sterowniki(); string[] kat = new string[l.Count], exe = new string[l.Count];
        for (int i = 0; i < l.Count; i++) { string o; kat[i] = Katalog(l[i]); Programy.Rozloz(l[i].Polecenie, out exe[i], out o); }
        // Gra bez podanego folderu ma deinstalator w folderze sklepu z grami, więc ten folder nie jest jej własny.
        for (int i = 0; i < l.Count; i++) for (int j = 0; j < l.Count && l[i].Folder == "" && kat[i] != ""; j++)
            if (GraSteam(l[i]) || j != i && l[j].Folder != "" && kat[j] != "" && W(kat[i], kat[j])) kat[i] = "";
        for (int i = 0; i < l.Count; i++)
        {
            ProgramWpis p = l[i]; List<string> zle = new List<string>(), info = new List<string>(); string k = kat[i];
            if (p.Potrzebny) zle.Add("Bez tego gry, inne programy albo sprzęt mogą przestać działać.");
            List<string> zalezne = new List<string>();
            if (k != "") for (int j = 0; j < l.Count; j++)
                if (j != i && l[j].Nazwa != p.Nazwa && !string.Equals(kat[j], k, StringComparison.OrdinalIgnoreCase) && (W(kat[j], k) || W(exe[j], k))) zalezne.Add(l[j].Nazwa);
            if (zalezne.Count > 0) zle.Add("Znikną razem z nim albo przestaną działać: " + Lacz(zalezne, 6) + ".");
            bool gra = GraSteam(p); if (!gra) zle.AddRange(ZPar(p.Nazwa, l));
            List<string> otw = new List<string>(), otwInfo = new List<string>();
            if (k != "") foreach (string[] d in dom) if (W(d[1], k)) (d[2] == "1" ? otw : otwInfo).Add(d[0]);
            if (otw.Count > 0) zle.Add("Teraz otwiera: " + Lacz(otw, 9) + ". Po usunięciu trzeba wybrać do tego inny program."); if (otwInfo.Count > 0) info.Add("Teraz otwiera: " + Lacz(otwInfo, 9) + ".");
            bool znany = false;
            if (gra || Ma(p.Nazwa, @"NVIDIA App|FrameView|GeForce Experience")) znany = true; else // dodatki, nie sterownik
            {
                for (int r = zalezne.Count > 0 && Ma(p.Nazwa, Rodzaje[0, 0]) ? Rodzaje.GetLength(0) : 0; r < Rodzaje.GetLength(0) && !znany; r++) if (Ma(p.Nazwa, Rodzaje[r, 0])) { znany = true; if (!p.Potrzebny) (Rodzaje[r, 2] == "1" ? zle : info).Add(Rodzaje[r, 1]); }
                if (!znany && !p.Potrzebny && Ma(p.Wydawca, @"^(HP|Hewlett|Lenovo|Dell|ASUS|Acer|MSI|Micro-Star|Realtek|Synaptics|ELAN|Intel|NVIDIA|AMD|Advanced Micro|Qualcomm|MediaTek)\b")) { znany = true; zle.Add("To program producenta sprzętu. Może sterować dźwiękiem, touchpadem, klawiszami funkcyjnymi albo obrazem."); }
            }
            if (k != "" && av.Exists(delegate(string s) { return W(s, k); }) && !Ma(p.Nazwa + " " + string.Join(" ", zle.ToArray()), "ochrona przed wirusami")) zle.Add("Windows zgłasza go jako antywirus. Po usunięciu sprawdź w „Przeglądzie”, czy inny działa.");
            if (k != "" && !znany && ster.Exists(delegate(string s) { return W(s, k); })) zle.Add("Ma własny sterownik, więc może po nim przestać działać jakieś urządzenie.");
            p.Ryzyko = zle.Count == 0 ? null : string.Join("\n", zle.ToArray()); p.Dopisek = info.Count == 0 ? null : string.Join("\n", info.ToArray());
        }
    }

    static int Glowna(string w) { Match m = Regex.Match(w ?? "", @"^\D*(\d{1,4})"); return m.Success ? int.Parse(m.Groups[1].Value) : -1; }

    // Aktualizacje programów: powiązane i bazy danych są ukryte, duża zmiana wersji tylko opisana.
    public static void OcenAktualizacje(List<Aktualizacja> l, List<ProgramWpis> programy)
    {
        HashSet<string> pomijane = Pomijane();
        foreach (Aktualizacja a in l)
        {
            List<string> zle = ZPar(a.Nazwa, programy);
            if (Ma(a.Nazwa, @"SQL Server|PostgreSQL|MySQL|MariaDB|Firebird")) zle.Add("To baza danych. Przed aktualizacją zrób kopię programów, które z niej korzystają.");
            a.Pomijana = pomijane.Contains(a.Id); a.Ryzyko = zle.Count == 0 ? null : string.Join("\n", zle.ToArray()); a.Odradzana = a.Pomijana || zle.Count > 0;
            int m = Glowna(a.Masz), n = Glowna(a.Nowa); a.Duza = m >= 0 && m < 50 && n > m && n < 50; // przeglądarki zmieniają pierwszy numer co miesiąc
            a.Uwagi = a.Pomijana ? "Nie proponuj (Twój wybór)" : zle.Count > 0 ? "Ryzykowna: " + zle[0] : a.Duza ? "Duża zmiana wersji" : "";
        }
    }

    static string Plik { get { return Path.Combine(Application.StartupPath, "pomijane-aktualizacje.txt"); } }
    public static HashSet<string> Pomijane() { try { if (File.Exists(Plik)) return new HashSet<string>(File.ReadAllLines(Plik, Encoding.UTF8), StringComparer.OrdinalIgnoreCase); } catch { } return new HashSet<string>(StringComparer.OrdinalIgnoreCase); }
    public static void Pomijaj(string id, bool tak)
    {
        HashSet<string> h = Pomijane(); if (tak) h.Add(id); else h.Remove(id);
        string[] t = new string[h.Count]; h.CopyTo(t); File.WriteAllLines(Plik, t, Encoding.UTF8);
    }

    // Nieznana aplikacja ze sklepu, która wygląda na część Windows albo sprzętu.
    public static bool Sprzetowa(string id)
    {
        return Ma(id, @"^(Microsoft|MicrosoftWindows|MicrosoftCorporationII|Windows)\.|Realtek|Dolby|DTSInc|Synaptics|ELAN|Waves|Nahimic|A-Volute|Lenovo|E046963F|E0469640|Dell|ASUS|B9ECED6F|AcerInc|9426MICRO|MicroStar|SAMSUNGELECTRONICS|HPInc|AD2F1837|AppUp|Intel|NVIDIA|AdvancedMicro|Killer|Rivet|Audio|ControlCenter|ControlPanel|Driver|Touchpad|Hotkey");
    }
}
