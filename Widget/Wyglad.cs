// Wspólny wygląd wszystkich okien: kolory, tytuły, przyciski, listy, zakładki, znak pracy i menu pod ikoną.
// Wszystko jest rysowane tylko wtedy, gdy coś się zmienia. Nie ma obrazków, animacji ani zegarów, więc otwarte okno nie obciąża komputera.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

static class Wyglad
{
    // Na górze jest zawsze okno otwarte jako ostatnie. Żadne nie zostaje nad wszystkim na stałe, oprócz zegarów i podsumowania gry (bez ramki).
    public static void NaWierzch(Form f)
    {
        foreach (Form x in new System.Collections.ArrayList(Application.OpenForms)) if (x != f && x.TopMost && x.FormBorderStyle != FormBorderStyle.None) x.TopMost = false;
        if (f.WindowState == FormWindowState.Minimized) f.WindowState = FormWindowState.Normal;
        f.TopMost = true; f.Activate(); f.TopMost = false;
    }

    public static readonly Color Tlo = Color.FromArgb(247, 248, 250), Menu = Color.FromArgb(30, 35, 41), Linia = Color.FromArgb(226, 229, 234), Szary = Color.FromArgb(95, 102, 112), Akcent = Color.FromArgb(28, 128, 72), Czerwony = Color.FromArgb(190, 40, 40);
    public static bool Prosty { get { return SystemInformation.HighContrast; } } // przy dużym kontraście zostają kolory Windows

    // Główna czynność na stronie jest zielona, a usuwanie czerwone.
    static readonly string[] Glowne = { "Rozpocznij", "Gotowe", "OK", "Rozumiem", "Otwórz zabezpieczenia", "Otwórz Porządki", "Sprawdź jeszcze raz", "Sprawdź ponownie", "Sprawdź aktualizacje", "Szukaj", "Policz", "Popraw", "Aktualizuj", "Wyłącz z autostartu i zamknij" };
    static readonly string[] Grozne = { "Usuń", "Odinstaluj", "Przenieś", "Wyłącz mimo to" };
    static bool Zaczyna(string s, string[] l) { foreach (string x in l) if (s.StartsWith(x, StringComparison.Ordinal)) return true; return false; }

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr h, string a, string b);
    static readonly PropertyInfo Bufor = typeof(Control).GetProperty("DoubleBuffered", BindingFlags.NonPublic | BindingFlags.Instance);

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int n);
    static void Pasek(Form f, Color tlo, Color tekst) { try { int a = ColorTranslator.ToWin32(tlo), b = ColorTranslator.ToWin32(tekst); DwmSetWindowAttribute(f.Handle, 35, ref a, 4); DwmSetWindowAttribute(f.Handle, 36, ref b, 4); } catch { } } // starszy Windows tego nie zna
    public static void Zaokraglij(Form f) { f.HandleCreated += delegate { try { int v = 2; DwmSetWindowAttribute(f.Handle, 33, ref v, 4); } catch { } }; }

    // Tło okna i pasek tytułu w tym samym kolorze.
    public static void TloOkna(Form f) { if (Prosty) return; f.BackColor = Tlo; f.HandleCreated += delegate { Pasek(f, Tlo, Color.FromArgb(32, 36, 42)); }; if (f.IsHandleCreated) Pasek(f, Tlo, Color.FromArgb(32, 36, 42)); }
    public static void Okno(Form f) { TloOkna(f); foreach (Control c in f.Controls) Ubierz(c); }

    // Duży tytuł i szary opis na górze okna, tak samo jak na stronach „Porządków”.
    public static void Tytul(Control p, string tytul, string opis)
    {
        Label a = new Label(), b = new Label(); a.AutoSize = b.AutoSize = true; a.UseMnemonic = b.UseMnemonic = false; a.Text = tytul; b.Text = opis; a.Font = new Font("Segoe UI", 16, FontStyle.Bold); a.Margin = new Padding(0, 0, 3, 0); b.Margin = new Padding(3, 0, 3, 12); if (!Prosty) b.ForeColor = Szary;
        p.Controls.Add(a); p.Controls.Add(b);
    }

    public static void UbierzMenu(ContextMenuStrip m) { if (Prosty) return; m.Renderer = new RysownikMenu(); m.BackColor = Menu; m.ForeColor = Color.FromArgb(232, 235, 240); m.Font = new Font("Segoe UI", 10); foreach (ToolStripItem i in m.Items) i.Padding = new Padding(0, 3, 0, 3); }

    public static void Ubierz(Control c)
    {
        if (Prosty) return;
        Button b = c as Button; ListView l = c as ListView; TabPage z = c as TabPage; RichTextBox r = c as RichTextBox;
        if (b != null) { Przycisk(b); return; }
        if (c is TrackBar) { c.BackColor = Tlo; return; }
        if (l != null) { l.BorderStyle = BorderStyle.FixedSingle; Bufor.SetValue(l, true, null); if (l.IsHandleCreated) SetWindowTheme(l.Handle, "Explorer", null); l.HandleCreated += delegate { SetWindowTheme(l.Handle, "Explorer", null); }; return; }
        if (z != null) { z.UseVisualStyleBackColor = false; z.BackColor = Tlo; }
        if (r != null) { r.BackColor = Tlo; return; }
        foreach (Control x in c.Controls) Ubierz(x);
    }

    public static GraphicsPath Zaokraglony(Rectangle r, int p)
    {
        GraphicsPath s = new GraphicsPath(); int d = p * 2; s.AddArc(r.X, r.Y, d, d, 180, 90); s.AddArc(r.Right - d, r.Y, d, d, 270, 90); s.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); s.AddArc(r.X, r.Bottom - d, d, d, 90, 90); s.CloseFigure(); return s;
    }

    static Color Zmieszaj(Color a, Color b, double ile) { return Color.FromArgb((int)(a.R + (b.R - a.R) * ile), (int)(a.G + (b.G - a.G) * ile), (int)(a.B + (b.B - a.B) * ile)); }

    static void Przycisk(Button b)
    {
        bool nad = false, wcisniety = false;
        b.MouseEnter += delegate { nad = true; b.Invalidate(); }; b.MouseLeave += delegate { nad = false; b.Invalidate(); };
        b.MouseDown += delegate { wcisniety = true; b.Invalidate(); }; b.MouseUp += delegate { wcisniety = false; b.Invalidate(); };
        b.Paint += delegate(object o, PaintEventArgs e)
        {
            Graphics g = e.Graphics; bool gl = Zaczyna(b.Text, Glowne), gr = Zaczyna(b.Text, Grozne); g.Clear(b.Parent == null ? Tlo : b.Parent.BackColor); g.SmoothingMode = SmoothingMode.AntiAlias;
            Color tlo = Color.White, ramka = Color.FromArgb(200, 205, 212), tekst = Color.FromArgb(32, 36, 42);
            if (gl) { tlo = ramka = Akcent; tekst = Color.White; } else if (gr) { tekst = Czerwony; ramka = Color.FromArgb(222, 170, 170); }
            if (!b.Enabled) { tlo = Color.FromArgb(240, 242, 245); ramka = Linia; tekst = Color.FromArgb(150, 156, 165); }
            else if (wcisniety) tlo = Zmieszaj(tlo, Color.Black, 0.14); else if (nad) tlo = Zmieszaj(tlo, Color.Black, gl ? 0.10 : 0.05);
            Rectangle r = new Rectangle(1, 1, b.Width - 3, b.Height - 3);
            using (GraphicsPath s = Zaokraglony(r, Math.Min(6, r.Height / 4))) using (SolidBrush p = new SolidBrush(tlo)) using (Pen k = new Pen(b.Focused && b.Enabled ? (gl ? Color.Black : Akcent) : ramka, b.Focused && b.Enabled ? 2 : 1)) { g.FillPath(p, s); g.DrawPath(k, s); }
            TextRenderer.DrawText(g, b.Text, b.Font, new Rectangle(0, 0, b.Width, b.Height), tekst, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        };
        b.GotFocus += delegate { b.Invalidate(); }; b.LostFocus += delegate { b.Invalidate(); };
    }

    // Cienkie linie między wierszami tabeli.
    public static void Linie(TableLayoutPanel t) { if (!Prosty) t.CellPaint += delegate(object o, TableLayoutCellPaintEventArgs e) { if (e.CellBounds.Height > 1) using (Pen p = new Pen(Linia)) e.Graphics.DrawLine(p, e.CellBounds.Left, e.CellBounds.Bottom - 1, e.CellBounds.Right, e.CellBounds.Bottom - 1); }; }

    // Kolor podsumowania w Przeglądzie: tło i tekst.
    public static void Podsumowanie(Label l, Ocena o)
    {
        if (Prosty) return;
        l.BackColor = o == Ocena.Dobrze ? Color.FromArgb(223, 243, 230) : o == Ocena.Uwaga ? Color.FromArgb(255, 243, 208) : o == Ocena.Zle ? Color.FromArgb(252, 226, 224) : Color.FromArgb(232, 235, 240);
        l.ForeColor = o == Ocena.Dobrze ? Color.FromArgb(20, 92, 50) : o == Ocena.Uwaga ? Color.FromArgb(110, 76, 0) : o == Ocena.Zle ? Color.FromArgb(150, 28, 28) : Color.FromArgb(60, 66, 76);
    }
}

// Duży znak u góry okna: czy strona jeszcze pracuje, czy można już działać. Kropki ruszają się tylko w czasie pracy.
enum Praca { Brak, Trwa, Gotowe, Blad }

class ZnakPracy : Control
{
    Praca stan; int krok; readonly float sk; readonly Timer zegar = new Timer();
    public ZnakPracy(float skala)
    {
        sk = skala; Font = new Font("Segoe UI", 11, FontStyle.Bold); Visible = false; TabStop = false; AccessibleRole = AccessibleRole.StatusBar;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true); SetStyle(ControlStyles.Selectable, false);
        zegar.Interval = 350; zegar.Tick += delegate { krok = (krok + 1) % 3; Invalidate(); };
    }
    public Praca Stan { get { return stan; } }
    public void Ustaw(Praca p, string s) { stan = p; Text = AccessibleName = s; Visible = p != Praca.Brak; if (p == Praca.Trwa) zegar.Start(); else zegar.Stop(); Invalidate(); }
    protected override void Dispose(bool d) { if (d) { zegar.Dispose(); Font.Dispose(); } base.Dispose(d); }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics; g.Clear(Parent == null ? Wyglad.Tlo : Parent.BackColor); g.SmoothingMode = SmoothingMode.AntiAlias; bool pr = Wyglad.Prosty;
        Color tlo = pr ? SystemColors.Window : stan == Praca.Trwa ? Color.FromArgb(28, 98, 185) : stan == Praca.Gotowe ? Wyglad.Akcent : Wyglad.Czerwony, tekst = pr ? SystemColors.WindowText : Color.White;
        using (GraphicsPath s = Wyglad.Zaokraglony(new Rectangle(0, 0, Width - 1, Height - 1), (int)(7 * sk))) using (SolidBrush b = new SolidBrush(tlo)) { g.FillPath(b, s); if (pr) g.DrawPath(SystemPens.WindowText, s); }
        float x = 16 * sk, y = Height / 2f;
        if (stan == Praca.Trwa) for (int i = 0; i < 3; i++) { float r = (i == krok ? 4 : 2.2f) * sk; using (SolidBrush b = new SolidBrush(tekst)) g.FillEllipse(b, x + i * 11 * sk - r, y - r, 2 * r, 2 * r); }
        else using (Pen p = new Pen(tekst, 2.6f * sk))
        {
            p.StartCap = p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round;
            if (stan == Praca.Gotowe) g.DrawLines(p, new PointF[] { new PointF(x, y), new PointF(x + 6 * sk, y + 6 * sk), new PointF(x + 18 * sk, y - 6 * sk) });
            else { g.DrawLine(p, x + 9 * sk, y - 8 * sk, x + 9 * sk, y + 2 * sk); g.DrawLine(p, x + 9 * sk, y + 7.5f * sk, x + 9 * sk, y + 7.6f * sk); }
        }
        int l = (int)(48 * sk); TextRenderer.DrawText(g, Text, Font, new Rectangle(l, 0, Width - l - (int)(8 * sk), Height), tekst, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }
}

// Zakładki bez rzędu nagłówków. Stronę wybiera menu z boku.
class ZakladkiBezNaglowkow : TabControl
{
    public ZakladkiBezNaglowkow() { TabStop = false; }
    protected override void WndProc(ref Message m) { if (m.Msg == 0x1328) { m.Result = new IntPtr(1); return; } base.WndProc(ref m); } // TCM_ADJUSTRECT
}

// Menu pod ikoną w kolorach menu z „Porządków”.
class RysownikMenu : ToolStripProfessionalRenderer
{
    class Kolory : ProfessionalColorTable
    {
        static readonly Color Nad = Color.FromArgb(52, 60, 69), Kreska = Color.FromArgb(62, 70, 80);
        public override Color ToolStripDropDownBackground { get { return Wyglad.Menu; } } public override Color MenuBorder { get { return Kreska; } } public override Color MenuItemBorder { get { return Nad; } } public override Color MenuItemSelected { get { return Nad; } }
        public override Color ImageMarginGradientBegin { get { return Wyglad.Menu; } } public override Color ImageMarginGradientMiddle { get { return Wyglad.Menu; } } public override Color ImageMarginGradientEnd { get { return Wyglad.Menu; } }
        public override Color SeparatorDark { get { return Kreska; } } public override Color SeparatorLight { get { return Wyglad.Menu; } }
    }
    public RysownikMenu() : base(new Kolory()) { RoundedEdges = false; }
    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
    {
        Rectangle r = e.ImageRectangle; e.Graphics.SmoothingMode = SmoothingMode.AntiAlias; float x = r.X + r.Width * 0.2f, y = r.Y + r.Height * 0.52f, d = r.Width * 0.22f;
        using (Pen p = new Pen(Color.FromArgb(70, 210, 120), Math.Max(2, r.Width / 8f))) e.Graphics.DrawLines(p, new PointF[] { new PointF(x, y), new PointF(x + d, y + d), new PointF(x + 2.9f * d, y - d) });
    }
}

// Nagłówki zakładek wewnątrz strony, z zieloną kreską pod wybraną.
class PasekZakladek : Control
{
    readonly TabControl t; readonly float sk; readonly Font gruba; int nad = -1;
    public PasekZakladek(TabControl zakladki, float skala, Font f)
    {
        t = zakladki; sk = skala; Font = f; gruba = new Font(f, FontStyle.Bold); Height = (int)(34 * sk); TabStop = true; AccessibleRole = AccessibleRole.PageTabList; AccessibleName = "Zakładki";
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable | ControlStyles.ResizeRedraw, true);
        t.SelectedIndexChanged += delegate { Invalidate(); }; foreach (TabPage z in t.TabPages) z.TextChanged += delegate { Invalidate(); };
    }
    Rectangle Pole(int i) { int x = 0; for (int j = 0; ; j++) { int s = TextRenderer.MeasureText(t.TabPages[j].Text, gruba).Width + (int)(22 * sk); if (j == i) return new Rectangle(x, 0, s, Height); x += s; } }
    int Ktory(Point p) { for (int i = 0; i < t.TabCount; i++) if (Pole(i).Contains(p)) return i; return -1; }
    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); int i = Ktory(e.Location); if (i != nad) { nad = i; Cursor = i >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); } }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); if (nad >= 0) { nad = -1; Invalidate(); } }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Focus(); int i = Ktory(e.Location); if (i >= 0 && e.Button == MouseButtons.Left) t.SelectedIndex = i; }
    protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || base.IsInputKey(k); }
    protected override void OnKeyDown(KeyEventArgs e) { base.OnKeyDown(e); int i = t.SelectedIndex + (e.KeyCode == Keys.Right ? 1 : e.KeyCode == Keys.Left ? -1 : 0); if (i >= 0 && i < t.TabCount) t.SelectedIndex = i; }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void Dispose(bool d) { if (d) gruba.Dispose(); base.Dispose(d); }
    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics; bool pr = Wyglad.Prosty; g.Clear(pr ? SystemColors.Control : Wyglad.Tlo); using (Pen p = new Pen(pr ? SystemColors.ControlText : Wyglad.Linia)) g.DrawLine(p, 0, Height - 1, Width, Height - 1);
        for (int i = 0; i < t.TabCount; i++)
        {
            Rectangle r = Pole(i); bool w = i == t.SelectedIndex; Color c = pr ? SystemColors.ControlText : w ? Color.FromArgb(32, 36, 42) : i == nad ? Wyglad.Akcent : Wyglad.Szary;
            TextRenderer.DrawText(g, t.TabPages[i].Text, w ? gruba : Font, r, c, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            if (w) using (SolidBrush b = new SolidBrush(pr ? SystemColors.Highlight : Wyglad.Akcent)) g.FillRectangle(b, r.X, Height - (int)(3 * sk), r.Width, (int)(3 * sk));
            if (w && Focused) ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(r, -3, -5));
        }
    }
}

class MenuBoczne : Control
{
    readonly string[] nazwy; static readonly string[] Znaki = { "\uE9D9", "\uE74D", "\uE895", "\uEDA2", "\uE71D", "\uECAA", "\uE7E8", "\uE897" };
    readonly float sk; readonly Font ikony, gruba; int nad = -1, wybrany; public event Action<int> Wybor;
    readonly Praca[] znaki = new Praca[8]; // kropka przy stronie: niebieska = pracuje, zielona = skończyła, gdy oglądałeś inną, czerwona = nie udało się
    public void Oznacz(int i, Praca p) { if (znaki[i] == p) return; znaki[i] = p; Invalidate(); }

    public MenuBoczne(string[] n, float skala, Font f)
    {
        nazwy = n; sk = skala; Font = f; gruba = new Font(f, FontStyle.Bold); BackColor = Wyglad.Prosty ? SystemColors.Control : Wyglad.Menu; TabStop = true; AccessibleRole = AccessibleRole.PageTabList; AccessibleName = "Strony";
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable | ControlStyles.ResizeRedraw, true);
        ikony = new Font("Segoe MDL2 Assets", 12); if (ikony.Name != "Segoe MDL2 Assets") { ikony.Dispose(); ikony = null; } // starszy Windows: bez ikon
    }

    public int Wybrany { get { return wybrany; } set { if (wybrany == value) return; wybrany = value; AccessibleDescription = value >= 0 ? nazwy[value] : ""; Invalidate(); } }
    Rectangle Pole(int i) { return new Rectangle((int)(8 * sk), (int)((12 + i * 42) * sk), Width - (int)(16 * sk), (int)(38 * sk)); }
    int Ktory(Point p) { for (int i = 0; i < nazwy.Length; i++) if (Pole(i).Contains(p)) return i; return -1; }
    void Wybierz(int i) { if (i >= 0 && i < nazwy.Length && i != wybrany && Wybor != null) Wybor(i); }

    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); int i = Ktory(e.Location); if (i != nad) { nad = i; Cursor = i >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); } }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); if (nad >= 0) { nad = -1; Invalidate(); } }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Focus(); if (e.Button == MouseButtons.Left) Wybierz(Ktory(e.Location)); }
    protected override bool IsInputKey(Keys k) { return k == Keys.Up || k == Keys.Down || base.IsInputKey(k); }
    protected override void OnKeyDown(KeyEventArgs e) { base.OnKeyDown(e); if (e.KeyCode == Keys.Down) Wybierz(wybrany + 1); else if (e.KeyCode == Keys.Up) Wybierz(wybrany - 1); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void Dispose(bool d) { if (d) { if (ikony != null) ikony.Dispose(); gruba.Dispose(); } base.Dispose(d); }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; bool pr = Wyglad.Prosty;
        for (int i = 0; i < nazwy.Length; i++)
        {
            Rectangle r = Pole(i); bool w = i == wybrany;
            if (w || i == nad) using (GraphicsPath s = Wyglad.Zaokraglony(r, (int)(6 * sk))) using (SolidBrush b = new SolidBrush(pr ? (w ? SystemColors.Highlight : SystemColors.Control) : w ? Color.FromArgb(52, 60, 69) : Color.FromArgb(41, 47, 55))) g.FillPath(b, s);
            if (w && !pr) using (SolidBrush b = new SolidBrush(Color.FromArgb(70, 210, 120))) g.FillRectangle(b, r.X, r.Y + (int)(10 * sk), (int)(3 * sk), r.Height - (int)(20 * sk));
            Color t = pr ? (w ? SystemColors.HighlightText : SystemColors.ControlText) : w ? Color.White : Color.FromArgb(200, 206, 214);
            int x = r.X + (int)(12 * sk); if (ikony != null) { TextRenderer.DrawText(g, Znaki[i], ikony, new Rectangle(x, r.Y, (int)(26 * sk), r.Height), t, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding); x += (int)(30 * sk); }
            TextRenderer.DrawText(g, nazwy[i], w ? gruba : Font, new Rectangle(x, r.Y, r.Right - x, r.Height), t, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
            if (znaki[i] != Praca.Brak) { int d = (int)(9 * sk); using (SolidBrush b = new SolidBrush(pr ? t : znaki[i] == Praca.Trwa ? Color.FromArgb(90, 165, 255) : znaki[i] == Praca.Gotowe ? Color.FromArgb(70, 210, 120) : Color.FromArgb(255, 110, 100))) g.FillEllipse(b, r.Right - d - (int)(7 * sk), r.Y + (r.Height - d) / 2, d, d); }
            if (w && Focused) ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(r, -3, -3));
        }
    }
}
