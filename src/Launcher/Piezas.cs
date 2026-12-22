using System.Drawing.Drawing2D;
using static EtbLan.Medida;

namespace EtbLan;

// Texto que se parte en líneas y admite marcas: **negrita**, [[tecla]] y `archivo`. Lit() mete un texto ajeno (rutas, nombres de red) tal cual.
sealed class Texto : Control
{
    enum Modo { Normal, Fuerte, Tecla, Codigo }
    readonly record struct Pieza(string T, Modo M, bool Pegada, int Ancho); // Pegada: sin espacio delante
    readonly List<(string T, Modo M)> trozos = []; readonly float px, linea; readonly bool titulo, caja; readonly Color color; readonly string llano;
    List<Pieza>? piezas; float escala;
    public static string Lit(string s) => "\u0001" + s + "\u0001";
    public Texto(string marcado, float px = 15, float linea = 21, Color? color = null, bool titulo = false, bool caja = false)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); SetStyle(ControlStyles.Selectable, false); TabStop = false;
        (this.px, this.linea, this.titulo, this.caja) = (px, linea, titulo, caja); this.color = color ?? Paleta.Tinta;
        for (var i = 0; i < marcado.Length;)
        {
            (string Abre, string Cierra, Modo M) marca = marcado[i] == '\u0001' ? ("\u0001", "\u0001", Modo.Normal) : marcado[i] == '`' ? ("`", "`", Modo.Codigo) : string.CompareOrdinal(marcado, i, "**", 0, 2) == 0 ? ("**", "**", Modo.Fuerte) : string.CompareOrdinal(marcado, i, "[[", 0, 2) == 0 ? ("[[", "]]", Modo.Tecla) : ("", "", Modo.Normal);
            if (marca.Abre != "") { var fin = marcado.IndexOf(marca.Cierra, i + marca.Abre.Length, StringComparison.Ordinal); trozos.Add((marcado[(i + marca.Abre.Length)..fin], marca.M)); i = fin + marca.Cierra.Length; }
            else { var j = i; while (j < marcado.Length && marcado[j] is not ('\u0001' or '`') && string.CompareOrdinal(marcado, j, "**", 0, 2) != 0 && string.CompareOrdinal(marcado, j, "[[", 0, 2) != 0) j++; trozos.Add((marcado[i..j], Modo.Normal)); i = j; }
        }
        llano = string.Concat(trozos.Select(t => t.T)); AccessibleRole = AccessibleRole.StaticText; AccessibleName = llano; Text = llano; BackColor = caja ? Paleta.PapelClaro : Paleta.Papel;
    }
    Font Fuente(Modo m) => titulo ? Titulo(px) : Medida.Texto(m == Modo.Codigo ? px - 1 : m == Modo.Tecla ? px - 2 : px, m != Modo.Normal);
    List<Pieza> Piezas()
    {
        if (piezas != null && escala == S) return piezas; escala = S; piezas = []; var espacio = true;
        foreach (var (t, m) in trozos)
        {
            if (m is Modo.Tecla or Modo.Codigo) { piezas.Add(new(t, m, !espacio, Ancho(t, Fuente(m)) + E(14))); espacio = false; continue; }
            var ini = 0;
            for (var i = 0; i <= t.Length; i++) // se puede partir en los espacios y detrás de cada barra de una ruta
            {
                var corte = i == t.Length || t[i] == ' '; var barra = !corte && t[i] == '\\'; if (!corte && !barra) continue;
                var p = t[ini..(barra ? i + 1 : i)]; if (p != "") { piezas.Add(new(p, m, !espacio, Ancho(p, Fuente(m)))); espacio = false; } if (corte && i < t.Length) espacio = true; ini = i + 1;
            }
        }
        return piezas;
    }
    int Hueco(Modo m) => Ancho("a a", Fuente(m)) - Ancho("aa", Fuente(m));
    // Reparte las piezas en líneas; con g, además las dibuja. Devuelve el alto.
    int Repartir(int ancho, Graphics? g)
    {
        int m = caja ? E(12) : 0, y = caja ? E(10) : 0, alto = E(linea), util = ancho - 2 * m, x = 0; var esp = Hueco(Modo.Normal); var lista = Piezas(); var dibujo = new List<(Pieza P, int X)>();
        void Soltar()
        {
            if (g == null) { dibujo.Clear(); return; }
            for (var i = 0; i < dibujo.Count;)
            {
                var (p, px0) = dibujo[i]; var f = Fuente(p.M);
                if (p.M is Modo.Tecla or Modo.Codigo)
                {
                    var r = new Rectangle(m + px0, y + (alto - E(21)) / 2, p.Ancho, E(21)); g.SmoothingMode = SmoothingMode.AntiAlias; var tecla = p.M == Modo.Tecla;
                    using (var camino = Pasillo.Redondo(new(r.X + .75f, r.Y + .75f, r.Width - 1.5f, r.Height - 1.5f), E(3))) { using var b = new SolidBrush(Paleta.PapelClaro); using var l = new Pen(tecla ? Paleta.Tinta : Paleta.Raya, tecla ? 1.4f * S : S); g.FillPath(b, camino); g.DrawPath(l, camino); }
                    if (tecla) using (var b = new SolidBrush(Paleta.Tinta)) g.FillRectangle(b, r.X + E(1), r.Bottom - E(3), r.Width - E(2), E(2));
                    Escribir(g, p.T, f, Paleta.Tinta, r.X + E(7), r.Y - (tecla ? E(1) : 0), r.Height); i++; continue;
                }
                var t = p.T; var j = i + 1; while (j < dibujo.Count && dibujo[j].P.M == p.M) { t += (dibujo[j].P.Pegada ? "" : " ") + dibujo[j].P.T; j++; } // un mismo estilo se escribe de una vez, con el espaciado propio de la letra
                Escribir(g, t, f, color, m + px0, y, alto); i = j;
            }
            dibujo.Clear();
        }
        for (var i = 0; i < lista.Count; i++)
        {
            var p = lista[i]; var esp1 = p.Pegada || dibujo.Count == 0 ? 0 : esp; var junto = p.Ancho; // un signo pegado a la palabra no se queda solo en la línea siguiente
            for (var j = i + 1; j < lista.Count && lista[j].Pegada && !lista[j - 1].T.EndsWith('\\'); j++) junto += lista[j].Ancho;
            if (dibujo.Count > 0 && x + esp1 + junto > util && !(p.Pegada && !lista[i - 1].T.EndsWith('\\'))) { Soltar(); y += alto; x = 0; esp1 = 0; }
            dibujo.Add((p, x + esp1)); x += esp1 + p.Ancho;
        }
        if (dibujo.Count > 0) { Soltar(); y += alto; }
        return y + (caja ? E(10) : 0);
    }
    public int Alto(int ancho) => Math.Max(Repartir(ancho, null), caja ? E(44) : 0);
    public int AnchoNatural() { var esp = Hueco(Modo.Normal); return Piezas().Select((p, i) => p.Ancho + (p.Pegada || i == 0 ? 0 : esp)).Sum() + (caja ? E(24) : 0) + E(2); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(BackColor);
        if (caja) { g.SmoothingMode = SmoothingMode.AntiAlias; using var c = Pasillo.Redondo(new(.75f, .75f, Width - 1.5f, Height - 1.5f), E(3)); using var f = new SolidBrush(Parent?.BackColor ?? Paleta.Papel); g.FillRectangle(f, ClientRectangle); using var b = new SolidBrush(Paleta.PapelClaro); g.FillPath(b, c); using var l = new Pen(Paleta.Borde, 1.5f * S); g.DrawPath(l, c); }
        Repartir(Width, g);
    }
}

// Pri: lo que toca hacer, uno por pantalla. Mal: quitar algo. Sec: la otra opción. Enlace: lo que no pesa.
enum Clase { Pri, Mal, Sec, Enlace }
sealed class Boton : Button
{
    public const int Aire = 6; // sitio para el marco del teclado, que va por fuera de los botones con fondo
    readonly Clase clase; readonly string? icono; readonly int alto; bool encima, abajo; bool ocupado; float giro; System.Windows.Forms.Timer? reloj;
    public Boton(string texto, Clase clase, string? icono, Action accion, int alto = 44)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        (this.clase, this.icono, this.alto) = (clase, icono, clase is Clase.Pri or Clase.Mal ? 56 : alto); Text = textoPropio = texto; AccessibleName = texto; UseMnemonic = false; Cursor = Cursors.Hand; BackColor = Paleta.Papel; Click += (_, _) => { if (!ocupado) accion(); };
    }
    bool hecho; [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)] public bool Hecho { get => hecho; set { hecho = value; Text = value ? "Copiado" : textoPropio; Invalidate(); if (value) AccessibilityObject.RaiseAutomationNotification(System.Windows.Forms.Automation.AutomationNotificationKind.ActionCompleted, System.Windows.Forms.Automation.AutomationNotificationProcessing.MostRecent, "Copiado"); } }
    readonly string textoPropio;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)] public bool Ocupado { get => ocupado; set { ocupado = value; Enabled = !value; Cursor = value ? Cursors.Default : Cursors.Hand; if (value && Ventana.Animar) { reloj = new() { Interval = 30 }; reloj.Tick += (_, _) => { giro = (giro + 11) % 360; Invalidate(); }; reloj.Start(); } } }
    protected override void Dispose(bool disposing) { if (disposing) reloj?.Dispose(); base.Dispose(disposing); }
    bool Grande => clase is Clase.Pri or Clase.Mal; Font Fuente => Grande ? Titulo(25) : Medida.Texto(15, clase == Clase.Sec);
    int Ico => Grande ? 24 : 18; int Hueco => Grande ? 12 : 9;
    int Aire2 => clase == Clase.Enlace ? 0 : E(Aire);
    // Tamaño visible; el control mide además el aire del marco.
    public Size Medir() => new(Ancho(Text, Fuente) + (icono != null ? E(Ico + Hueco) : 0) + E(Grande ? 52 : clase == Clase.Sec ? 36 : 20), E(alto));
    public void Poner(int x, int y, int ancho, int alto) => Bounds = new(x - Aire2, y - Aire2, ancho + 2 * Aire2, alto + 2 * Aire2);
    protected override void OnMouseEnter(EventArgs e) { encima = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { encima = abajo = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { abajo = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { abajo = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; var padre = Parent?.BackColor ?? Paleta.Papel; g.Clear(padre); g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        var r = Rectangle.Inflate(ClientRectangle, -Aire2, -Aire2); var foco = Focused && (Ventana.Teclado || ShowFocusCues); if (abajo) r.Offset(0, E(1));
        var (fondo, letra) = hecho ? (Paleta.Verde, Paleta.Blanco) : ocupado ? (Paleta.OcupadoFondo, Paleta.OcupadoTexto) : clase switch { Clase.Pri => (encima ? Paleta.BotonEncima : Paleta.BotonFondo, Paleta.BotonTexto), Clase.Mal => (encima ? Paleta.MalEncima : Paleta.MalFondo, Paleta.MalTexto), Clase.Sec => (encima ? Paleta.PapelClaro : padre, Paleta.Tinta), _ => (encima ? Paleta.PieEncima : padre, Paleta.Tinta) };
        using (var c = Pasillo.Redondo(clase == Clase.Sec ? new RectangleF(r.X + S, r.Y + S, r.Width - 2 * S, r.Height - 2 * S) : r, E(3))) { using var b = new SolidBrush(fondo); g.FillPath(b, c); if (clase == Clase.Sec || Paleta.Sistema) { using var p = new Pen(Paleta.Tinta, 2 * S); if (!hecho) g.DrawPath(p, c); } }
        if (foco) { var f = clase == Clase.Enlace ? Rectangle.Inflate(r, -E(2), -E(4)) : Rectangle.Inflate(r, E(4), E(4)); using var c = Pasillo.Redondo(new(f.X, f.Y, f.Width, f.Height), E(clase == Clase.Enlace ? 3 : 6)); using var p = new Pen(Paleta.Tinta, 2.5f * S); g.DrawPath(p, c); }
        var fuente = Fuente; int an = Ancho(Text, fuente), ic = icono != null ? E(Ico) : 0, total = an + (ic > 0 ? ic + E(Hueco) : 0), x = r.X + (r.Width - total) / 2;
        if (icono != null) Icono.Pintar(g, ocupado ? "giro" : hecho ? "ok" : icono, new(x, r.Y + (r.Height - ic) / 2f, ic, ic), letra, Grande ? 2.4f : 2, giro);
        var tx = x + (ic > 0 ? ic + E(Hueco) : 0); Escribir(g, Text, fuente, letra, tx, r.Y, r.Height);
        if (clase == Clase.Enlace) { g.SmoothingMode = SmoothingMode.None; using var p = new SolidBrush(letra); g.FillRectangle(p, tx, r.Y + r.Height / 2 + E(11), an, Math.Max(1, E(1))); }
    }
}

// La carpeta del juego: se escribe, se pega o se elige. Es el mismo control en todas las pantallas para no perder lo que se está escribiendo.
sealed class CampoCarpeta : Panel
{
    public readonly TextBox Caja = new() { BorderStyle = BorderStyle.None, BackColor = Paleta.PapelClaro, ForeColor = Paleta.Tinta, AccessibleName = "Carpeta del juego" };
    // Se está escribiendo en ella, aunque ahora la persona esté mirando otra ventana (entonces Windows le quita el foco, pero al volver sigue ahí).
    public bool EnUso => Caja.Focused || FindForm()?.ActiveControl == Caja;
    bool mal; [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)] public bool Mal { get => mal; set { mal = value; Invalidate(); } }
    public CampoCarpeta()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); BackColor = Paleta.Papel; Controls.Add(Caja); Cursor = Cursors.IBeam;
        Click += (_, _) => Caja.Focus(); Caja.GotFocus += (_, _) => Invalidate(); Caja.LostFocus += (_, _) => Invalidate();
    }
    protected override void OnLayout(LayoutEventArgs e) { base.OnLayout(e); Caja.Font = Medida.Texto(15); Caja.SetBounds(E(12), (Height - Caja.PreferredHeight) / 2, Math.Max(10, Width - E(24)), Caja.PreferredHeight); if (!EnUso) { Caja.Select(0, 0); Caja.ScrollToCaret(); } } // sin escribir en ella, enseña el principio de la ruta
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(Parent?.BackColor ?? Paleta.Papel); g.SmoothingMode = SmoothingMode.AntiAlias; var grueso = mal || Caja.Focused ? 2.5f * S : 1.5f * S;
        using var c = Pasillo.Redondo(new(grueso / 2, grueso / 2, Width - grueso, Height - grueso), E(3)); using var b = new SolidBrush(Paleta.PapelClaro); g.FillPath(b, c); using var p = new Pen(mal ? Paleta.Rojo : Caja.Focused ? Paleta.Tinta : Paleta.Borde, grueso); g.DrawPath(p, c);
    }
}
sealed class Dibujado : Control // icono suelto, círculo de una fase o raya de una tabla
{
    readonly Action<Graphics, Rectangle, float> pinta; float giro; readonly System.Windows.Forms.Timer? reloj;
    public Dibujado(Action<Graphics, Rectangle, float> pinta, bool gira = false)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true); SetStyle(ControlStyles.Selectable, false); TabStop = false; this.pinta = pinta; BackColor = Paleta.Papel; AccessibleRole = AccessibleRole.Graphic;
        if (gira && Ventana.Animar) { reloj = new() { Interval = 30 }; reloj.Tick += (_, _) => { giro = (giro + 11) % 360; Invalidate(); }; reloj.Start(); }
    }
    protected override void Dispose(bool disposing) { if (disposing) reloj?.Dispose(); base.Dispose(disposing); }
    protected override void OnPaint(PaintEventArgs e) { e.Graphics.Clear(BackColor); e.Graphics.SmoothingMode = SmoothingMode.AntiAlias; e.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality; pinta(e.Graphics, ClientRectangle, giro); }
}

// Colocación: cada nodo sabe su alto para un ancho y se pone donde le digan. Las medidas son las del diseño (px a 100 %).
abstract class Nodo
{
    public abstract int Alto(int ancho); public abstract void Poner(int x, int y, int ancho, int alto); public abstract IEnumerable<Control> Controles();
    public static implicit operator Nodo(Texto t) => new Hoja(t); public static implicit operator Nodo(Boton b) => new Hoja(b);
}
sealed class Hoja(Control c, Func<int, int>? alto = null) : Nodo
{
    public Control Control => c;
    public override int Alto(int ancho) => alto != null ? alto(ancho) : c is Texto t ? t.Alto(ancho) : c is Boton b ? b.Medir().Height : c.Height;
    public override void Poner(int x, int y, int ancho, int alto) { if (c is Boton b) b.Poner(x, y, ancho, alto); else c.SetBounds(x, y, ancho, alto); }
    public override IEnumerable<Control> Controles() => [c];
}
sealed class Pila(double hueco, params Nodo[] n) : Nodo
{
    public override int Alto(int ancho) => n.Sum(x => x.Alto(ancho)) + E(hueco) * Math.Max(0, n.Length - 1);
    public override void Poner(int x, int y, int ancho, int alto) { foreach (var q in n) { var h = q.Alto(ancho); q.Poner(x, y, ancho, h); y += h + E(hueco); } }
    public override IEnumerable<Control> Controles() => n.SelectMany(q => q.Controles());
}
// Columnas iguales; cada fila mide lo que su celda más alta.
sealed class Rejilla(int columnas, double entre, double filas, params Nodo[] n) : Nodo
{
    int Ancho(int a) => (a - E(entre) * (columnas - 1)) / columnas;
    public override int Alto(int ancho) => n.Chunk(columnas).Sum(f => f.Max(q => q.Alto(Ancho(ancho)))) + E(filas) * ((n.Length - 1) / columnas);
    public override void Poner(int x, int y, int ancho, int alto) { var w = Ancho(ancho); foreach (var f in n.Chunk(columnas)) { var h = f.Max(q => q.Alto(w)); for (var i = 0; i < f.Length; i++) f[i].Poner(x + i * (w + E(entre)), y, w, f[i].Alto(w)); y += h + E(filas); } }
    public override IEnumerable<Control> Controles() => n.SelectMany(q => q.Controles());
}
// En línea y centrados. Ancho 0: lo que mida el botón. Negativo: lo que sobre, en proporción.
sealed class Fila(double hueco, bool arriba, params (Nodo N, double A)[] n) : Nodo
{
    int[] Anchos(int total)
    {
        var a = n.Select(q => q.A > 0 ? E(q.A) : q.A == 0 ? (q.N is Hoja { Control: Boton b } ? b.Medir().Width : q.N is Hoja { Control: Texto t } ? t.AnchoNatural() : 0) : 0).ToArray(); var libre = total - a.Sum() - E(hueco) * (n.Length - 1); var partes = n.Where(q => q.A < 0).Sum(q => -q.A);
        for (var i = 0; i < n.Length; i++) if (n[i].A < 0) a[i] = Math.Max(E(40), (int)(libre * -n[i].A / partes)); return a;
    }
    public override int Alto(int ancho) { var a = Anchos(ancho); return n.Select((q, i) => q.N.Alto(a[i])).Max(); }
    public override void Poner(int x, int y, int ancho, int alto) { var a = Anchos(ancho); var h = Alto(ancho); for (var i = 0; i < n.Length; i++) { var q = n[i].N.Alto(a[i]); n[i].N.Poner(x, arriba ? y : y + (h - q) / 2, a[i], q); x += a[i] + E(hueco); } }
    public override IEnumerable<Control> Controles() => n.SelectMany(q => q.N.Controles());
}
