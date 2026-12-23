using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Reflection;
using System.Runtime.InteropServices;

namespace EtbLan;

// Colores del diseño aprobado («La luz», 22-dic-2026). Con el alto contraste de Windows mandan los del sistema y no se dibuja el pasillo.
static class Paleta
{
    public static readonly bool Sistema = SystemInformation.HighContrast;
    static Color C(int rgb, Color sistema) => Sistema ? sistema : Color.FromArgb(255, Color.FromArgb(rgb));
    public static readonly Color Tinta = C(0x211B08, SystemColors.WindowText), Papel = C(0xF6E6A0, SystemColors.Window), PapelClaro = C(0xFBF1C6, SystemColors.Window),
        Mostaza = C(0xE2C566, SystemColors.Window), Suave = C(0x5A4A14, SystemColors.WindowText), Claro = C(0xFBEDB4, SystemColors.WindowText), Borde = C(0x7A6420, SystemColors.WindowText),
        Raya = C(0xB79A3E, SystemColors.WindowText), Rojo = C(0x9C1F12, SystemColors.WindowText), Naranja = C(0x9A3B00, SystemColors.WindowText), Verde = C(0x23591E, SystemColors.WindowText),
        Azul = C(0x1F4E79, SystemColors.WindowText), Ocre = C(0x7D5E0C, SystemColors.WindowText), Blanco = C(0xFFFDF2, SystemColors.Window),
        BotonFondo = C(0x211B08, SystemColors.Highlight), BotonTexto = C(0xFBEDB4, SystemColors.HighlightText), BotonEncima = C(0x40361A, SystemColors.Highlight),
        MalFondo = C(0x9C1F12, SystemColors.Highlight), MalTexto = C(0xFFF6E6, SystemColors.HighlightText), MalEncima = C(0xB5301F, SystemColors.Highlight),
        OcupadoFondo = C(0x8C7A3C, SystemColors.Window), OcupadoTexto = C(0xFFF9DC, SystemColors.GrayText), PieEncima = C(0xD3B24B, SystemColors.Window);
    public static Color Mezcla(int a, int b, float t)
    {
        int M(int d) { var x = a >> d & 255; var y = b >> d & 255; return (int)Math.Round(x + (y - x) * Compat.Clamp(t, 0, 1)); }
        return Color.FromArgb(M(16), M(8), M(0));
    }
}

// La escala de Windows y las letras. Todo lo que se mide pasa por E(): los números del código son los del diseño, a escala 100 %.
static class Medida
{
    public static float S { get; private set; } = 1;
    static readonly Dictionary<(bool, float, bool), Font> letras = [];
    static readonly PrivateFontCollection propias = new();
    static readonly IntPtr memoria; // GDI+ sigue leyendo la letra de aquí mientras dure el programa
    [DllImport("gdi32.dll")] static extern IntPtr AddFontMemResourceEx(IntPtr font, int size, IntPtr reserved, out int count);
    static Medida()
    {
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("ETBLAN.Barlow.ttf")!; var b = new byte[s.Length]; s.ReadExactly(b);
        memoria = Marshal.AllocCoTaskMem(b.Length); Marshal.Copy(b, 0, memoria, b.Length);
        propias.AddMemoryFont(memoria, b.Length); AddFontMemResourceEx(memoria, b.Length, IntPtr.Zero, out _); // la segunda es para GDI, que es quien escribe
    }
    public static void Escala(float s) { if (s == S) return; S = s; letras.Clear(); } // no se liberan: un control que aún se dibuja puede estar usándolas
    public static int E(double v) => (int)Math.Round(v * S);
    static Font Letra(bool titulo, float px, bool negrita)
    {
        if (letras.TryGetValue((titulo, px, negrita), out var f)) return f;
        f = titulo ? new Font(propias.Families[0], px * S, FontStyle.Regular, GraphicsUnit.Pixel) : new Font(negrita ? "Segoe UI Semibold" : "Segoe UI", px * S, FontStyle.Regular, GraphicsUnit.Pixel);
        return letras[(titulo, px, negrita)] = f;
    }
    public static Font Titulo(float px) => Letra(true, px, false);
    public static Font Texto(float px, bool negrita = false) => Letra(false, px, negrita);
    const TextFormatFlags Base = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
    public static int Ancho(string t, Font f) => t == "" ? 0 : TextRenderer.MeasureText(t, f, new Size(int.MaxValue, int.MaxValue), Base).Width;
    // La letra puede ser más alta que la línea: el recuadro crece hacia los dos lados para no cortar la «g» ni las tildes.
    public static void Escribir(Graphics g, string t, Font f, Color c, int x, int y, int alto)
    {
        var h = Math.Max(alto, f.Height + E(2)); TextRenderer.DrawText(g, t, f, new Rectangle(x, y - (h - alto) / 2, Ancho(t, f) + E(8), h), c, Base | TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoClipping);
    }
}

// Iconos de línea sobre una cuadrícula de 24.
static class Icono
{
    public static void Pintar(Graphics g, string cual, RectangleF r, Color color, float grosor, float giro = 0)
    {
        var antes = g.Save(); g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TranslateTransform(r.X, r.Y); g.ScaleTransform(r.Width / 24, r.Height / 24);
        using var p = new Pen(color, grosor) { StartCap = LineCap.Square, EndCap = LineCap.Square, LineJoin = LineJoin.Miter }; using var b = new SolidBrush(color);
        void L(params float[] v) => g.DrawLines(p, Puntos(v)); void O(float x, float y, float radio) => g.DrawEllipse(p, x - radio, y - radio, radio * 2, radio * 2);
        void A(float x, float y, float radio, float desde, float cuanto) => g.DrawArc(p, x - radio, y - radio, radio * 2, radio * 2, desde, cuanto);
        switch (cual)
        {
            case "ok": L(5, 12.5f, 9.5f, 17, 19, 7.5f); break;
            case "bajar": L(12, 4, 12, 15); L(7, 11, 12, 16, 17, 11); L(5, 20, 19, 20); break;
            case "jugar": g.FillPolygon(b, Puntos([8, 5, 19, 12, 8, 19])); break;
            case "carpeta": g.DrawPolygon(p, Puntos([3, 6.5f, 9, 6.5f, 11, 9, 21, 9, 21, 19, 3, 19])); break;
            case "buscar": O(10.5f, 10.5f, 6); L(15, 15, 20.5f, 20.5f); break;
            case "repetir": A(12, 12, 7.5f, 0, 315); L(19.8f, 3.5f, 19.8f, 7.7f, 15.6f, 7.7f); break;
            case "copiar": g.DrawRectangle(p, 8, 8, 11, 12); L(16, 8, 16, 4, 5, 4, 5, 16, 8, 16); break;
            case "encender": L(12, 3.5f, 12, 11.5f); A(12, 12.09f, 7.5f, -131.8f, -276.4f); break;
            case "aviso": L(12, 4.5f, 12, 13.5f); L(12, 18.6f, 12, 19); break;
            case "cerrar": L(6.5f, 6.5f, 17.5f, 17.5f); L(17.5f, 6.5f, 6.5f, 17.5f); break;
            case "quitar": L(5, 7, 19, 7); L(9.5f, 7, 9.5f, 4.5f, 14.5f, 4.5f, 14.5f, 7); L(7, 7, 8, 20, 16, 20, 17, 7); break;
            case "atras": L(19, 12, 5.5f, 12); L(11, 6, 5, 12, 11, 18); break;
            case "pausa": L(9, 6, 9, 18); L(15, 6, 15, 18); break;
            case "pregunta": A(12, 9.2f, 3.2f, 180, 244); g.DrawBezier(p, 13.4f, 12.1f, 12.4f, 12.6f, 12, 13.1f, 12, 14.1f); L(12, 17.2f, 12, 17.5f); break;
            case "enlace": O(6, 12, 2.6f); O(18, 12, 2.6f); L(8.6f, 12, 15.4f, 12); break;
            case "punto": g.FillRectangle(b, 9.5f, 9.5f, 5, 5); break;
            case "giro": using (var q = new Pen(Color.FromArgb(90, color), 3)) g.DrawEllipse(q, 3.5f, 3.5f, 17, 17); using (var q = new Pen(color, 3)) g.DrawArc(q, 3.5f, 3.5f, 17, 17, -90 + giro, 90); break;
            default: throw new ArgumentException(cual);
        }
        g.Restore(antes);
    }
    static PointF[] Puntos(float[] v) => [.. Enumerable.Range(0, v.Length / 2).Select(i => new PointF(v[2 * i], v[2 * i + 1]))];
}

// El pasillo: tres lámparas que cuentan en qué estado está el mod, y el título encima. Es decoración con sentido: lo mismo lo dicen el
// icono y las palabras, que son lo que oye un lector de pantalla.
sealed class Pasillo : Control
{
    float[] luz = [0, 0, 0], desde = [0, 0, 0], hasta = [0, 0, 0]; readonly long[] empieza = new long[3];
    int gente; float acompañante; bool alarma; string titulo = "", frase = "", icono = "buscar"; Color fondoIcono = Paleta.Ocre;
    readonly System.Windows.Forms.Timer reloj = new() { Interval = 15 };
    const int Encender = 900, Apagar = 260;
    static readonly PointF[] rasgado = Rasgar();
    public Pasillo()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); SetStyle(ControlStyles.Selectable, false); TabStop = false;
        AccessibleRole = AccessibleRole.StaticText; reloj.Tick += (_, _) => Avanzar();
    }
    protected override void Dispose(bool disposing) { if (disposing) reloj.Dispose(); base.Dispose(disposing); }
    public string Titulo => titulo; public string Frase => frase;
    public void Mostrar(string titulo, string frase, string icono, Color fondo, float[] luces, int gente, bool alarma, bool animar)
    {
        (this.titulo, this.frase, this.icono, fondoIcono, this.gente, this.alarma) = (titulo, frase, icono, fondo, gente, alarma);
        AccessibleName = Text = titulo + ". " + frase; // en las dos: unos lectores de pantalla leen una y otros la otra
        Luces(luces, animar); Invalidate();
    }
    public void Luces(float[] luces, bool animar)
    {
        var ahora = Environment.TickCount64; var turno = 0;
        for (var i = 0; i < 3; i++)
        {
            if (hasta[i] == luces[i] && animar) continue;
            desde[i] = luz[i]; hasta[i] = luces[i]; empieza[i] = ahora + (luces[i] > luz[i] ? 180 * turno++ : 0); // al encender, una detrás de otra
            if (!animar) luz[i] = luces[i];
        }
        if (!animar) { acompañante = gente == 2 ? 1 : 0; reloj.Stop(); Invalidate(); } else reloj.Start();
    }
    void Avanzar()
    {
        var ahora = Environment.TickCount64; var quieto = true;
        for (var i = 0; i < 3; i++)
        {
            if (luz[i] == hasta[i]) continue; var sube = hasta[i] > desde[i]; var t = Compat.Clamp((ahora - empieza[i]) / (float)(sube ? Encender : Apagar), 0, 1);
            // Un solo titubeo al encender, como un fluorescente: menos de tres destellos por segundo.
            var k = !sube ? t : t < .3f ? t / .3f * .9f : t < .42f ? .9f - (t - .3f) / .12f * .65f : t < .6f ? .25f + (t - .42f) / .18f * .75f : 1;
            luz[i] = t >= 1 ? hasta[i] : desde[i] + (hasta[i] - desde[i]) * k; if (t < 1) quieto = false;
        }
        var meta = gente == 2 ? 1f : 0f; if (acompañante != meta) { acompañante = Math.Abs(meta - acompañante) < .05f ? meta : acompañante + Math.Sign(meta - acompañante) * .05f; quieto = false; }
        if (quieto) reloj.Stop(); Invalidate();
    }

    static readonly Dictionary<string, (int On, int Off, int Mal)> tono = new()
    {
        ["pared"] = (0xE8C75F, 0x3B3214, 0x3A2410), ["paredD"] = (0xD2B04A, 0x2E270F, 0x43230F), ["techo"] = (0xB99B45, 0x1C180B, 0x1D130A), ["suelo"] = (0xA58735, 0x191509, 0x22130A),
        ["fondo"] = (0xD9B954, 0x262010, 0x5A2A10), ["hueco"] = (0x6B5720, 0x0D0B05, 0x120A05), ["raya"] = (0xC9A640, 0x463C19, 0x472C14),
    };
    Color Tono(string k, float l) => Paleta.Mezcla(alarma ? tono[k].Mal : tono[k].Off, tono[k].On, l);
    static Color Alfa(Color c, double a) => Color.FromArgb((int)(Compat.Clamp(a, 0, 1) * 255), c);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; float W = Width, H = Height; g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        if (Paleta.Sistema) g.Clear(Paleta.Papel); else Escena(g, W, H);
        // Borde de papel roto, 9 px por encima del contenido.
        if (!Paleta.Sistema)
        {
            var y = H - Medida.E(9); var s = Medida.S; PointF[] Tira(float sube) => [.. rasgado.Where(p => p.X * s < W + 60 * s).Select(p => new PointF(p.X * s, y + (p.Y - sube) * s)), new(W + 60 * s, H + 2), new(-2, H + 2)];
            using var luzBorde = new SolidBrush(Color.FromArgb(0xFF, 0xF9, 0xDF)); using var papel = new SolidBrush(Paleta.Papel); g.FillPolygon(luzBorde, Tira(3.2f)); g.FillPolygon(papel, Tira(0));
        }
        Rotulo(g, W, H);
    }
    void Rotulo(Graphics g, float W, float H)
    {
        var oscuro = !Paleta.Sistema && (luz[0] + luz[1] * .15f) < .5f; var col = oscuro ? Paleta.Claro : Paleta.Tinta; int E(double v) => Medida.E(v);
        var alto = (int)H - E(8); var x = E(32); var d = E(48); var tx = x + d + E(18); var ancho = Math.Min(E(W > E(800) ? 358 : 296), (int)W - tx - E(16));
        // El título se achica lo justo si con las dos frases no cabe.
        Font f; List<string> t, p; int lt, lp = E(22), total; var px = H < E(190) || W < E(800) ? 40f : 46f; var cuerpo = Medida.Texto(16);
        while (true)
        {
            f = Medida.Titulo(px); lt = E(px * .98); t = Partir(titulo, f, ancho); p = Partir(frase, cuerpo, ancho); total = t.Count * lt + E(8) + p.Count * lp;
            if (total <= alto - E(12) || px <= 28) break; px -= 2;
        }
        var y = (alto - total) / 2; var cy = (alto - d) / 2;
        using (var b = new SolidBrush(Paleta.Sistema ? Paleta.Tinta : fondoIcono)) g.FillEllipse(b, x, cy, d, d);
        if (oscuro) using (var b = new Pen(Color.FromArgb(140, Paleta.Claro), E(2))) g.DrawEllipse(b, x - E(1), cy - E(1), d + E(2), d + E(2));
        Icono.Pintar(g, icono, new RectangleF(x + E(9), cy + E(9), E(30), E(30)), Paleta.Blanco, 2.8f);
        foreach (var l in t) { Medida.Escribir(g, l, f, col, tx, y, lt); y += lt; }
        y += E(8); foreach (var l in p) { Medida.Escribir(g, l, cuerpo, col, tx, y, lp); y += lp; }
    }
    // Líneas parejas: el ancho más estrecho que no añade ninguna línea, para no dejar una palabra sola abajo.
    static List<string> Partir(string t, Font f, int ancho)
    {
        var mejor = Cortar(t, f, ancho); if (mejor.Count < 2) return mejor;
        for (int a = ancho / 2, b = ancho; b - a > 4;) { var m = (a + b) / 2; var c = Cortar(t, f, m); if (c.Count == mejor.Count && c.All(l => Medida.Ancho(l, f) <= m)) { b = m; mejor = c; } else a = m; }
        return mejor;
    }
    static List<string> Cortar(string t, Font f, int ancho)
    {
        var r = new List<string>(); var l = "";
        foreach (var p in t.Split(' ', StringSplitOptions.RemoveEmptyEntries)) { var c = l == "" ? p : l + " " + p; if (l != "" && Medida.Ancho(c, f) > ancho) { r.Add(l); l = p; } else l = c; }
        if (l != "") r.Add(l); return r;
    }
    static PointF[] Rasgar()
    {
        var r = new Random(7); int[] pasos = [9, 13, 17, 22, 28]; var p = new List<PointF> { new(-2, 6) };
        for (var x = 0f; x < 5000; x += pasos[r.Next(5)]) p.Add(new(x, 3 + (float)r.NextDouble() * 7)); return [.. p];
    }

    // Pasillo en perspectiva: polígonos y degradados lineales. z va de la persona que mira (0) al fondo (1).
    void Escena(Graphics g, float W, float H)
    {
        float vx = W * .735f, vy = H * .56f, hw = W * .084f, hh = H * .16f; PointF P(double X, double Y, double z) => new(vx + (float)(X * hw / z), vy + (float)(Y * hh / z));
        float l1 = luz[0], l2 = luz[1], l3 = luz[2], media = (l1 + l2 + l3) / 3, z0 = .05f; float Med(float a, float b, float q) => a + (b - a) * q;
        void Llena(Color c, params PointF[] p) { using var b = new SolidBrush(c); g.FillPolygon(b, p); }
        void Raya(Color c, float grosor, PointF a, PointF b) { using var p = new Pen(c, grosor * Medida.S); g.DrawLine(p, a, b); }
        // Cada lámpara ilumina su tramo; el color cambia entre lámparas (z .40-.50 y .62-.72).
        void Tramo(string k, Func<double, float> pos, bool vertical, params PointF[] p)
        {
            var c = luz.Select(l => Tono(k, Med(l, media, .12f))).ToArray(); float a = pos(.40), b = pos(.50), d = pos(.62), f = pos(.72); var sube = f > a; var lejos = Math.Max(W, H) * 3;
            float ini = sube ? a - lejos : f - lejos, fin = sube ? f + lejos : a + lejos; float Q(float v) => (v - ini) / (fin - ini);
            using var br = new LinearGradientBrush(vertical ? new PointF(0, ini) : new PointF(ini, 0), vertical ? new PointF(0, fin) : new PointF(fin, 0), c[0], c[2]);
            br.InterpolationColors = sube ? new() { Colors = [c[0], c[0], c[1], c[1], c[2], c[2]], Positions = [0, Q(a), Q(b), Q(d), Q(f), 1] } : new() { Colors = [c[2], c[2], c[1], c[1], c[0], c[0]], Positions = [0, Q(f), Q(d), Q(b), Q(a), 1] };
            g.FillPolygon(br, p);
        }
        g.Clear(Tono("techo", l1));
        Tramo("pared", z => vx - (float)(hw / z), false, P(-1, -1, z0), P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, z0)); Tramo("paredD", z => vx + (float)(hw / z), false, P(1, -1, z0), P(1, -1, 1), P(1, 1, 1), P(1, 1, z0));
        Tramo("techo", z => vy - (float)(hh / z), true, P(-1, -1, z0), P(1, -1, z0), P(1, -1, 1), P(-1, -1, 1)); Tramo("suelo", z => vy + (float)(hh / z), true, P(-1, 1, z0), P(1, 1, z0), P(1, 1, 1), P(-1, 1, 1));
        Llena(Tono("fondo", Med(l3, l2, .2f)), P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1));
        for (var k = 1; k < 15; k++) // papel pintado
        {
            var z = 1 - k * .062; if (z < .1) break; var l = z < .42 ? l1 : z < .68 ? l2 : l3;
            foreach (var lado in new[] { -1, 1 }) { PointF a = P(lado, -1, z), b = P(lado, .84, z); if (a.X > -5 && a.X < W + 5) Raya(Alfa(Tono("raya", l), a.X < W * .52f ? .22 : .55), (float)Math.Min(3, .55 / z), a, b); }
        }
        foreach (var lado in new[] { -1, 1 }) Llena(Alfa(Tono("hueco", .35f * l1), .45), P(lado, .86, z0), P(lado, .86, 1), P(lado, 1, 1), P(lado, 1, z0)); // zócalo
        Llena(Alfa(Tono("hueco", .3f), .45), P(-1, .86, 1), P(1, .86, 1), P(1, 1, 1), P(-1, 1, 1));
        Llena(Tono("hueco", l2 * .9f), P(1, -.45, .40), P(1, -.45, .55), P(1, 1, .55), P(1, 1, .40)); Llena(Tono("hueco", l3 * .9f), P(-1, -.45, .70), P(-1, -.45, .86), P(-1, 1, .86), P(-1, 1, .70)); // otras salas
        var junta = Alfa(Tono("hueco", (l1 + l2) / 2), .5); foreach (var X in new[] { -.5, .5 }) Raya(junta, 1, P(X, -1, z0), P(X, -1, 1)); foreach (var z in new[] { .24, .41, .66 }) Raya(junta, 1, P(-1, -1, z), P(1, -1, z));
        var tramos = new[] { (.25, .37), (.44, .60), (.70, .92) };
        for (var i = 0; i < 3; i++)
        {
            var (a, b) = tramos[i]; var l = luz[i];
            if (l > 0)
            {
                Llena(Alfa(Color.FromArgb(0xFF, 0xF3, 0xB0), .35 * l), P(-.72, -1, a * .94), P(.72, -1, a * .94), P(.72, -1, Math.Min(1, b * 1.05)), P(-.72, -1, Math.Min(1, b * 1.05)));
                Llena(Alfa(Color.FromArgb(0xFF, 0xE9, 0x9A), .38 * l), P(-.62, 1, a), P(.62, 1, a), P(.62, 1, b), P(-.62, 1, b));
            }
            PointF[] tubo = [P(-.46, -1, a), P(.46, -1, a), P(.46, -1, b), P(-.46, -1, b)]; Llena(Paleta.Mezcla(0x4A4220, 0xFFFDF2, l), tubo);
            using (var p = new Pen(Paleta.Mezcla(0x0F0D06, 0x8E7630, l), 1.5f * Medida.S)) g.DrawPolygon(p, tubo);
            foreach (var X in new[] { -.16, .16 }) Raya(Paleta.Mezcla(0x2B2611, 0xE9D78C, l), (float)(.96 / b), P(X, -1, a), P(X, -1, b));
        }
        if (alarma)
        {
            var a = P(-.3, -.86, 1); var s = Medida.S; using var halo = new SolidBrush(Alfa(Color.FromArgb(0xFF, 0x7A, 0x2B), .28)); using var foco = new SolidBrush(Color.FromArgb(0xFF, 0x9A, 0x4D));
            using (var r = Redondo(new(a.X - 9 * s, a.Y - 7 * s, hw * .6f + 18 * s, 19 * s), 9 * s)) g.FillPath(halo, r); using (var r = Redondo(new(a.X, a.Y, hw * .6f, 5 * s), 2 * s)) g.FillPath(foco, r);
        }
        if (gente == 0) return;
        {
            var z = .60; var h = (float)(1.24 * hh / z); var pie = P(0, 1, z).Y; var col = alarma ? Color.FromArgb(0xC9, 0x8B, 0x4E) : Paleta.Mezcla(0xB49D52, 0x211B08, (l3 - .45f) * 10);
            float xa = P(-.27, 1, z).X, xb = P(.27, 1, z).X; var dos = gente == 2 || acompañante > 0; void Sombra(float x, float op) { using var b = new SolidBrush(Alfa(Color.FromArgb(0x0D, 0x0B, 0x05), .35 * op)); g.FillEllipse(b, x - h * .24f, pie - h * .045f, h * .48f, h * .09f); }
            Sombra(xa, 1); if (dos) { Sombra(xb, acompañante); var hasta = xa + (xb - xa) * acompañante; using (var p = new Pen(Alfa(col, acompañante), h * .085f)) g.DrawLine(p, xa, pie - h * .52f, hasta, pie - h * .52f); Persona(g, xb, pie, h, Alfa(col, acompañante)); }
            Persona(g, xa, pie, h, col);
        }
    }
    static void Persona(Graphics g, float x, float pie, float h, Color c)
    {
        float w = h * .36f, r = h * .125f; using var b = new SolidBrush(c); using var figura = new GraphicsPath(FillMode.Winding);
        figura.AddEllipse(x - r, pie - h, 2 * r, 2 * r); using (var t = Redondo(new(x - w / 2, pie - h * .71f, w, h * .42f), h * .12f)) figura.AddPath(t, false);
        foreach (var dx in new[] { -w * .38f, w * .04f }) using (var t = Redondo(new(x + dx, pie - h * .42f, w * .34f, h * .42f), h * .05f)) figura.AddPath(t, false);
        g.FillPath(b, figura);
    }
    public static GraphicsPath Redondo(RectangleF r, float radio)
    {
        var p = new GraphicsPath(); var d = Math.Min(radio * 2, Math.Min(r.Width, r.Height)); if (d < .5f) { p.AddRectangle(r); return p; }
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure(); return p;
    }
}
