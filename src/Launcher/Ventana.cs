using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms.Automation;
using static EtbLan.Medida;

namespace EtbLan;

// Lo que enseña la ventana en un estado. Luz: las tres lámparas, de la más cercana a la del fondo.
sealed class Vista
{
    public required string Titulo, Frase, Icono; public required Color Fondo; public required float[] Luz; public int Gente = 1; public bool Alarma;
    public Nodo[] Cuerpo = []; public bool Carpeta, CarpetaMal; public bool SinCambiar; public Boton[] Izquierda = [], Derecha = []; public string? NotaPie;
    public Control? Foco; public Action? Atras; public string Nombre = "";
}

sealed class Ventana : Form, IMessageFilter
{
    readonly Pasillo pasillo = new(); readonly Panel cuerpo = new() { AutoScroll = true, BackColor = Paleta.Papel }, pie = new() { BackColor = Paleta.Mostaza };
    readonly CampoCarpeta campo = new(); readonly Texto rotuloCampo = new("**Carpeta del juego**"); readonly Boton cambiar;
    readonly System.Windows.Forms.Timer vigila = new() { Interval = 1500 }, escribe = new() { Interval = 600 };
    Vista vista = null!; Program.Situation? sit; bool ocupado, abierto, callado, demo; int vez; DateTime abriendo; Action? pendiente;
    string mostrada = ""; // la carpeta de la que habla la pantalla; si la casilla dice otra, aún no se ha revisado
    bool vieja;           // sit es de antes del último cambio: no sirve para pintar
    bool jugamos;         // el juego lo abrió esta ventana
    bool esperaJuego;     // ocupado solo porque el juego está terminando de cerrarse: no se está escribiendo nada
    Task? trabajo; string? ultimoError;
    public static bool Teclado { get; private set; } // lo último que se usó fue el teclado: el marco del foco se ve también al cambiar de pantalla
    public bool PreFilterMessage(ref Message m) { if (m.Msg == 0x100) Teclado = true; else if (m.Msg is 0x201 or 0x204) Teclado = false; return false; }
    List<Program.Net>? redesDemo; string? puertoDemo;

    [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint action, uint param, ref int value, uint ini);
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int m, nint w, nint l);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int size);
    static bool capturando;
    // La opción «Efectos de animación» de Windows. Sin ella, las luces cambian de golpe y nada gira.
    public static bool Animar { get { var v = 1; SystemParametersInfo(0x1042, 0, ref v, 0); return v != 0 && !capturando; } }

    public Ventana() : this(null) { }
    public Ventana(string? carpeta, bool demo = false)
    {
        this.demo = demo; AutoScaleMode = AutoScaleMode.None; Text = "Escape LAN " + Program.Version; BackColor = Paleta.Papel; StartPosition = FormStartPosition.Manual; KeyPreview = true;
        using (var s = typeof(Ventana).Assembly.GetManifestResourceStream("ETBLAN.logo.ico")!) Icon = new Icon(s);
        cambiar = new("Cambiar…", Clase.Sec, null, Elegir); cambiar.AccessibleName = "Cambiar la carpeta del juego";
        Controls.Add(pasillo); Controls.Add(cuerpo); Controls.Add(pie); // el orden del tabulador y de lectura: título, contenido y franja de abajo
        campo.Caja.PlaceholderText = "Pega aquí la ruta de la carpeta"; campo.Caja.TextChanged += (_, _) => { if (!callado) { ++vez; escribe.Stop(); escribe.Start(); } }; // ++vez: lo que se estuviera revisando ya no vale
        campo.Caja.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; escribe.Stop(); Revisar(); } };
        escribe.Tick += (_, _) => { escribe.Stop(); if (!ocupado) Revisar(); }; vigila.Tick += (_, _) => Vigilar();
        Application.AddMessageFilter(this);
        Poner(carpeta ?? (demo ? "" : Program.Locate().FirstOrDefault() ?? ""));
        Mostrar(new Vista { Nombre = "revisando", Titulo = "Revisando tu juego", Frase = "Un momento.", Icono = "buscar", Fondo = Paleta.Ocre, Luz = [0, 0, 0], Gente = 0 });
    }
    protected override void Dispose(bool disposing) { if (disposing) { Application.RemoveMessageFilter(this); vigila.Dispose(); escribe.Dispose(); } base.Dispose(disposing); }

    // --- tamaño, escala y color de la barra de título
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (Paleta.Sistema || Environment.OSVersion.Version.Build < 22000) return; // en Windows 10 se queda la barra normal
        int fondo = ColorTranslator.ToWin32(Paleta.Tinta), letra = ColorTranslator.ToWin32(Paleta.Claro), oscuro = 1;
        DwmSetWindowAttribute(Handle, 20, ref oscuro, 4); DwmSetWindowAttribute(Handle, 35, ref fondo, 4); DwmSetWindowAttribute(Handle, 36, ref letra, 4); DwmSetWindowAttribute(Handle, 34, ref fondo, 4);
    }
    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e); if (demo) return;
        Escala(DeviceDpi / 96f); Encajar(Screen.FromPoint(Cursor.Position).WorkingArea, 864, 661, true); vigila.Start(); Revisar();
    }
    // El tamaño del diseño, o lo que quepa: en un portátil de 1366x768 con la escala al 125 % no cabe ni el mínimo, y entonces hay que bajar.
    void Encajar(Rectangle zona, int ancho, int alto, bool centrar)
    {
        var quiero = SizeFromClientSize(new Size(E(ancho), E(alto))); var minimo = SizeFromClientSize(new Size(E(744), E(601)));
        MinimumSize = new Size(Math.Min(minimo.Width, zona.Width), Math.Min(minimo.Height, zona.Height)); Size = new Size(Math.Min(quiero.Width, zona.Width), Math.Min(quiero.Height, zona.Height));
        if (centrar) Location = new Point(zona.X + (zona.Width - Width) / 2, zona.Y + (zona.Height - Height) / 2);
    }
    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e); Escala(e.DeviceDpiNew / 96f); var zona = Screen.FromControl(this).WorkingArea; var minimo = SizeFromClientSize(new Size(E(744), E(601)));
        MinimumSize = new Size(Math.Min(minimo.Width, zona.Width), Math.Min(minimo.Height, zona.Height)); Colocar();
    }
    protected override void OnResize(EventArgs e) { base.OnResize(e); if (vista != null && WindowState != FormWindowState.Minimized) Colocar(); }

    void Colocar()
    {
        int w = ClientSize.Width, h = ClientSize.Height, hp = vista.Izquierda.Length + vista.Derecha.Length > 0 || vista.NotaPie != null ? E(60) : 0; if (w < 50 || h < 50) return;
        cuerpo.SuspendLayout(); var barra = SystemInformation.GetVerticalScrollBarWidthForDpi((int)(96 * S));
        int Necesita(int ancho) => E(22) + contenido!.Alto(ancho - E(64)) + (vista.Carpeta ? E(24) + E(44) : 0) + E(20);
        // Si el contenido no cabe, primero encoge el pasillo; si aun así no cabe, se puede bajar.
        var falta = Necesita(w); var hv = Compat.Clamp(h - hp - falta, E(156), E(216)); var baja = falta > h - hp - hv; if (baja) falta = Necesita(w - barra);
        pasillo.SetBounds(0, 0, w, hv); cuerpo.SetBounds(0, hv, w, h - hv - hp); pie.SetBounds(0, h - hp, w, hp); pie.Visible = hp > 0;
        cuerpo.AutoScrollMinSize = baja ? new Size(0, falta) : Size.Empty; var util = (baja ? w - barra : w) - E(64); var y0 = cuerpo.AutoScrollPosition.Y;
        contenido!.Poner(E(32), y0 + E(22), util, contenido.Alto(util));
        if (vista.Carpeta) filaCarpeta!.Poner(E(32), y0 + (baja ? falta : cuerpo.Height) - E(20) - E(44), util, E(44));
        int x = E(22); foreach (var b in vista.Izquierda) { var m = b.Medir(); b.Poner(x, (hp - m.Height) / 2, m.Width, m.Height); x += m.Width + E(6); }
        x = w - E(22); foreach (var b in vista.Derecha.Reverse()) { var m = b.Medir(); x -= m.Width; b.Poner(x, (hp - m.Height) / 2, m.Width, m.Height); x -= E(6); }
        if (notaPie != null) { var a = notaPie.AnchoNatural(); notaPie.SetBounds(w - E(32) - a, (hp - E(21)) / 2, a, E(21)); }
        cuerpo.ResumeLayout();
    }
    Nodo? contenido, filaCarpeta; Texto? notaPie;

    void Mostrar(Vista v)
    {
        var antes = vista; var enCampo = campo.EnUso; int desde = campo.Caja.SelectionStart, largo = campo.Caja.SelectionLength; vista = v; var pinta = IsHandleCreated && Visible; if (pinta) SendMessage(Handle, 0x0B, 0, 0);
        try
        {
            foreach (var p in new[] { cuerpo, pie }) foreach (var c in p.Controls.Cast<Control>().ToArray()) { p.Controls.Remove(c); if (c != campo && c != rotuloCampo && c != cambiar) c.Dispose(); }
            contenido = new Pila(24, v.Cuerpo); var n = 0;
            void Meter(Panel p, IEnumerable<Control> cs) { foreach (var c in cs) { c.TabIndex = n++; if (p == pie) c.BackColor = Paleta.Mostaza; p.Controls.Add(c); } }
            Meter(cuerpo, contenido.Controles());
            if (v.Carpeta) { campo.Mal = v.CarpetaMal; filaCarpeta = new Fila(12, false, (rotuloCampo, 0), (new Hoja(campo, _ => E(44)), -1), (cambiar, 0)); if (v.SinCambiar) filaCarpeta = new Fila(12, false, (rotuloCampo, 0), (new Hoja(campo, _ => E(44)), -1)); Meter(cuerpo, filaCarpeta.Controles()); }
            notaPie = v.NotaPie == null ? null : new Texto(v.NotaPie); Meter(pie, v.Izquierda); Meter(pie, v.Derecha); if (notaPie != null) Meter(pie, [notaPie]);
            pasillo.Mostrar(v.Titulo, v.Frase, v.Icono, v.Fondo, v.Luz, v.Gente, v.Alarma, Animar && antes != null && pinta); cuerpo.AutoScrollPosition = Point.Empty; Colocar();
        }
        finally { if (pinta) { SendMessage(Handle, 0x0B, 1, 0); Refresh(); } }
        if (enCampo && v.Carpeta) { ActiveControl = campo.Caja; campo.Caja.Select(desde, largo); } else if (v.Foco is { Enabled: true } f) f.Select(); else ActiveControl = null; cuerpo.AutoScrollPosition = Point.Empty; // se abre siempre por arriba, aunque el botón con el foco esté al final
        if (pinta && (antes?.Titulo != v.Titulo || antes.Frase != v.Frase)) pasillo.AccessibilityObject.RaiseAutomationNotification(AutomationNotificationKind.ActionCompleted, AutomationNotificationProcessing.MostRecent, v.Titulo + ". " + v.Frase);
    }
    protected override bool ProcessCmdKey(ref Message m, Keys k) { if (k == Keys.Escape && vista.Atras is { } a && !ocupado) { a(); return true; } return base.ProcessCmdKey(ref m, k); }
    // No se corta una instalación a medias: son segundos. Si es Windows quien se apaga, se espera a que termine de escribir.
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (ocupado && !esperaJuego) { if (e.CloseReason == CloseReason.UserClosing) e.Cancel = true; else try { trabajo?.Wait(4000); } catch (AggregateException) { } }
        base.OnFormClosing(e);
    }

    // --- saber en qué estado está
    string Carpeta => campo.Caja.Text;
    void Poner(string t) { callado = true; campo.Caja.Text = t; if (campo.EnUso) campo.Caja.Select(t.Length, 0); callado = false; }
    void Elegir()
    {
        if (ocupado) return;
        using var d = new FolderBrowserDialog { Description = "Elige la carpeta EscapeTheBackrooms, la que tiene dentro Backrooms.exe", UseDescriptionForTitle = true };
        if (sit != null) d.InitialDirectory = sit.Root; if (d.ShowDialog(this) == DialogResult.OK) { Poner(d.SelectedPath); Revisar(); }
    }
    void Revisar() => Revisar("");
    // hecho: lo que se acaba de hacer, por si luego no se puede comprobar. siSigue: qué decir si la pantalla va a ser la misma, para que se note que se miró.
    async void Revisar(string hecho, string? siSigue = null)
    {
        if (ocupado || demo) return; var turno = ++vez; var t = Carpeta; pendiente = null; escribe.Stop();
        try
        {
            if (t.Trim() == "") { sit = null; mostrada = ""; Mostrar(NoEncontrado(false)); return; }
            var s = await Task.Run(() => Program.Inspect(t)); if (turno != vez || ocupado || IsDisposed) return;
            var v = Segun(s); if (siSigue != null && v.Titulo == vista.Titulo) v.Frase = SigueIgual(siSigue); Mostrar(v);
        }
        catch (Exception e) when (e is not Refusal { Reason: Why.Folder }) { if (turno == vez && !ocupado && !IsDisposed) { if (sit?.Root != t.Trim()) sit = null; var v = SinComprobar(e, hecho); if (siSigue != null && v.Titulo == vista.Titulo) v.Frase = SigueIgual(siSigue); Mostrar(v); } }
        catch (Refusal e) { if (turno == vez && !ocupado && !IsDisposed) Falla(e, "", Revisar); }
    }
    Vista Segun(Program.Situation s)
    {
        sit = s; vieja = false; if (!demo) { if (Carpeta.Trim() != s.Root) Poner(s.Root); mostrada = s.Root; abierto = Program.GameOpen() || DateTime.Now < abriendo; if (!abierto) jugamos = false; }
        if (jugamos && s.Mod != Program.Mod.Ready) return EnMarcha();
        if (s.Mod == Program.Mod.Broken && s.Dead) return abierto ? JuegoAbierto("") : FaltaArchivo();
        if (s.Obstacle is { } r && (s.Mod is Program.Mod.Missing or Program.Mod.Old or Program.Mod.Broken || r.Reason == Why.OtherFolder)) return Impide(r);
        if (abierto && s.Mod != Program.Mod.Ready) return JuegoAbierto("");
        return s.Mod switch { Program.Mod.Ready => Listo(), Program.Mod.Old => Actualizar(), Program.Mod.Off => Desactivado(), Program.Mod.Broken => FaltaArchivo(), _ => SinInstalar() };
    }
    // Cada segundo y medio mira si el juego se abrió o se cerró, para que la ventana no diga algo que ya no es verdad.
    async void Vigilar()
    {
        if (ocupado || demo || sit == null || WindowState == FormWindowState.Minimized) return; var ahora = Program.GameOpen(); var llego = ahora && abriendo != default; if (ahora) abriendo = default; else if (DateTime.Now < abriendo) return;
        if (vista.Nombre == "juego-abierto" && !ahora)
        {
            var p = pendiente; pendiente = null; if (p == null) { Revisar(); return; }
            var v = vista; ocupado = esperaJuego = true; await Task.Delay(1500); ocupado = esperaJuego = false; if (!IsDisposed && vista == v) p(); // el juego tarda un momento en soltar sus archivos
        }
        else if (llego && vista.Nombre is "listo" or "juego-abierto") Revisar(); // «se está abriendo» pasa a «está abierto»
        else if (ahora != abierto && vista.Nombre is "listo" or "sin-instalar" or "actualizar" or "desactivado" or "falta-archivo") Revisar();
    }

    // --- acciones
    // Si se acaba de escribir otra carpeta y aún no se ha revisado, el botón pulsado era para la anterior: se revisa y no se toca nada.
    bool PorRevisar() { if (demo || Carpeta.Trim() == mostrada) { escribe.Stop(); return false; } Revisar(); return true; }
    // Abrir otra pantalla. ++vez: si había una revisión en marcha, al terminar taparía la que se acaba de abrir.
    void Ir(Func<Vista> pantalla)
    {
        if (ocupado || PorRevisar()) return; ++vez;
        try { Mostrar(pantalla()); } catch (System.Net.NetworkInformation.NetworkInformationException e) { ultimoError = e.Message; Mostrar(NoTermino(e.Message, "Windows no nos dejó leer las redes de este PC.", () => Ir(pantalla))); }
    }
    static string SigueIgual(string que) => "Sigue igual a las " + DateTime.Now.ToString("HH:mm:ss") + ": " + que;
    async void Instalar(bool aunque = false)
    {
        if (ocupado || PorRevisar()) return; if (demo) { Mostrar(Instalando(1)); return; }
        ocupado = true; ++vez; pendiente = null; ultimoError = null; var root = Carpeta; Mostrar(Instalando(0)); var pausa = Animar ? 450 : 0; // lo justo para que se lea cada paso
        void Paso(int n) { if (!IsDisposed && ocupado) Mostrar(Instalando(n)); }
        try
        {
            await Task.Delay(pausa); await (trabajo = Task.Run(() => Program.Install(root, aunque, _ => BeginInvoke(() => Paso(1))))); vieja = true; await Task.Delay(pausa); if (IsDisposed) return; Paso(2);
            // Ya está instalado: si ahora no se puede leer (el antivirus revisa los archivos nuevos), se dice eso, y no que no se cambió nada.
            for (var intento = 1; ; intento++)
                try { var s = await Task.Run(() => Program.Inspect(root)); await Task.Delay(pausa); ocupado = false; if (!IsDisposed) Mostrar(Segun(s)); return; }
                catch (Exception e) when (e is not Refusal { Reason: Why.Folder }) { if (intento < 3) { await Task.Delay(600); continue; } ocupado = false; if (!IsDisposed) Mostrar(SinComprobar(e, "El mod se instaló")); return; }
        }
        catch (Exception e) { ocupado = false; if (!IsDisposed) Falla(e, "instalación", () => Instalar(aunque)); }
    }
    async void Hacer(string que, Action trabajo, Action despues, Action otraVez)
    {
        if (ocupado || demo || PorRevisar()) return; ocupado = true; ++vez; pendiente = null; ultimoError = null; UseWaitCursor = true;
        try { await (this.trabajo = Task.Run(trabajo)); vieja = true; ocupado = false; if (!IsDisposed) despues(); } catch (Exception e) { ocupado = false; if (!IsDisposed) Falla(e, que, otraVez); } finally { ocupado = false; if (!IsDisposed) UseWaitCursor = false; }
    }
    void Desactivar() { var root = Carpeta; Hacer("desactivación", () => Program.Disable(root), () => Revisar("El mod quedó desactivado"), Desactivar); }
    void Quitar(bool tambien)
    {
        var root = Carpeta; var antes = sit!.Loader; (string? Backup, bool Loader, bool Dead) r = default;
        Hacer("desinstalación", () => { antes = Program.LoaderState(root); r = Program.Uninstall(root, tambien); }, () => { ++vez; var resto = Path.Combine(Program.Root(root), Program.RelativeBin, "ue4ss"); Mostrar(Desinstalado(r.Backup, r.Loader, r.Dead, antes, Directory.Exists(resto) && Directory.EnumerateFiles(resto, "*", SearchOption.AllDirectories).Any())); }, () => Quitar(tambien));
    }
    async void Jugar()
    {
        if (ocupado || demo || sit == null || DateTime.Now < abriendo || PorRevisar()) return; if (Program.GameOpen()) { Revisar(); return; } // abriendo: el segundo clic de un doble clic lo abría dos veces
        // Se mira otra vez antes de abrirlo: si mientras tanto el antivirus quitó UE4SS.dll, el juego no abriría y nadie sabría por qué.
        var turno = ++vez; var root = sit.Root;
        try { var s = await Task.Run(() => Program.Inspect(root)); if (turno != vez || ocupado || IsDisposed) return; if (s.Dead) { Mostrar(Segun(s)); return; } }
        catch (Exception e) { if (turno != vez || ocupado || IsDisposed) return; if (e is Refusal { Reason: Why.Folder }) { Falla(e, "", Jugar); return; } } // si solo no se pudo leer, se abre igual
        try { Process.Start(new ProcessStartInfo(Path.Combine(sit.Root, "Backrooms.exe")) { UseShellExecute = true, WorkingDirectory = sit.Root })?.Dispose(); abriendo = DateTime.Now.AddSeconds(40); jugamos = true; Revisar(); }
        catch (Exception e) { Falla(e, "", Jugar); }
    }
    static void Abrir(string programa, string? argumentos = null) { try { Process.Start(new ProcessStartInfo(programa) { UseShellExecute = true, Arguments = argumentos ?? "" })?.Dispose(); } catch (Exception e) { MessageBox.Show("Windows no pudo abrirlo:\r\n" + programa + "\r\n\r\n" + e.Message, "Escape LAN"); } }
    static void AbrirCarpeta(string carpeta) => Abrir(carpeta);
    static void Señalar(string archivo) => Abrir("explorer.exe", "/select,\"" + archivo + "\"");
    static void Guia()
    {
        try { var f = Path.Combine(Path.GetTempPath(), "Escape LAN - LEEME.txt"); File.WriteAllText(f, Program.Resource("ETBLAN.LEEME.txt"), System.Text.Encoding.UTF8); Abrir(f); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { MessageBox.Show("No se pudo abrir la guía. La misma ayuda está en github.com/StevenCarrilloLoor/juego-backrooms-lan\r\n\r\n" + e.Message, "Escape LAN"); }
    }
    static void Copiar(string t, Boton b, IEnumerable<Boton> otros) { try { Clipboard.SetText(t); foreach (var o in otros) o.Hecho = o == b; } catch (ExternalException) { MessageBox.Show("Otro programa está usando el portapapeles. Vuelve a pulsar «Copiar».", "Escape LAN"); } }

    // Un fallo siempre acaba en una pantalla que dice qué pasó y cuál es el siguiente paso.
    void Falla(Exception e, string que, Action otraVez)
    {
        mostrada = Carpeta.Trim(); if (e is Refusal { Reason: Why.Stuck }) vieja = true; if (e is not (UntestedBuildException or Refusal { Reason: Why.Folder or Why.GameOpen or Why.NotInstalled })) ultimoError = e.Message.Replace("\r\n", " ");
        if (e is UntestedBuildException) { Mostrar(SinProbar()); return; }
        if (e is Refusal { Reason: Why.Folder }) { sit = null; Mostrar(NoEncontrado(Carpeta.Trim() != "")); return; }
        if (e is Refusal { Reason: Why.GameOpen }) { abierto = true; var v = JuegoAbierto(que); pendiente = otraVez; Mostrar(v); return; }
        if (e is Refusal { Reason: Why.NotInstalled }) { Revisar(); return; }
        Mostrar(e is Refusal r ? r.Reason switch { Why.Locked => Bloqueado(r, otraVez), Why.Stuck => AMedias(r, otraVez), Why.OtherLoader or Why.OtherFolder or Why.Link or Why.List => Impide(r), _ => NoTermino(r.About ?? r.Message, r.InnerException is UnauthorizedAccessException ? null : "Windows no nos dejó cambiar un archivo. El juego quedó como estaba.", otraVez) } : NoTermino(e.Message, "Windows no nos dejó usar un archivo.", otraVez));
    }

    // --- piezas que se repiten
    static Texto P(string t, Color? c = null) => new(t, color: c); static Texto H(string t) => new(t, 23, 26, titulo: true); static Texto Ruta(string t) => new(Texto.Lit(t), caja: true);
    static Nodo Renglon(string icono, string t) => new Fila(11, true, (new Hoja(new Dibujado((g, r, _) => Icono.Pintar(g, icono, r, Paleta.Tinta, 2.2f)), _ => E(20)), 20), (P(t), -1));
    static Nodo Pasos(params string[] t) => new Rejilla(2, 36, 14, [.. t.Select((x, i) => (Nodo)new Fila(12, true, (new Texto((i + 1).ToString(), 27, 24, titulo: true), 20), (P(x), -1)))]);
    static Nodo Columnas(Nodo a, Nodo b) => new Rejilla(2, 36, 0, a, b);
    static Nodo Lista(params string[] t) => new Pila(10, [.. t.Select(x => { var i = x.IndexOf('|'); return Renglon(x[..i], x[(i + 1)..]); })]);
    static Nodo Accion(Boton principal, Boton? otro, string texto) => otro == null ? new Fila(20, false, (principal, 0), (P(texto), -1)) : new Fila(20, false, (principal, 0), (otro, 0), (P(texto), -1));
    Boton Direccion() => new("Mi dirección", Clase.Enlace, "enlace", () => Ir(() => MiDireccion())); Boton Detalle() => new("Ver detalles", Clase.Enlace, null, () => Ir(Detalles)); Boton Otra() => new("Elegir otra carpeta", Clase.Enlace, null, Elegir);
    Boton BDesactivar() => new("Desactivar el mod", Clase.Enlace, null, Desactivar); Boton BQuitar() => new("Desinstalar", Clase.Enlace, null, () => Ir(Confirmar));
    Boton Volver() => new("Volver", Clase.Enlace, "atras", Atras); void Atras() { if (demo) return; if (sit != null && !vieja) Mostrar(Segun(sit)); Revisar(); } // tras un cambio se revisa antes de pintar: lo de antes ya no es verdad
    Boton[] Quitable() => sit?.Removable == true ? [BQuitar()] : [];
    string Win64 => Path.Combine(sit?.Root ?? Carpeta, Program.RelativeBin);
    string Juego => sit?.Game is { } b ? "la versión " + b.Version : "una versión que todavía no probamos";
    const string Permiso = "Si Windows pregunta si permites el juego en la red, marca las redes privadas y las públicas y acepta. Sin ese permiso, tus amigos no pueden entrar.";
    static readonly string[] Jugada =
    [
        "Conéctense todos a la misma red: la de casa o una VPN como ZeroTier, Tailscale o Radmin VPN.",
        "Quien crea la sala abre el juego, pulsa **CREAR SALA LAN** [[F7]] y pasa su dirección a los demás.",
        "Los demás la escriben en su juego y pulsan **UNIRSE POR IP** [[F8]]",
        "Quien entra pulsa **Ready up** (o **Preparado**). Quien creó la sala elige su partida, o una nueva, y pulsa **Start game** (o **Empezar partida**).",
    ];
    static Nodo ParaJugar(string nota) => new Pila(12, H("Para jugar juntos"), Pasos(Jugada), P(nota, Paleta.Suave));
    const string Limite = "Hasta 4 jugadores. Todos necesitan este mod y la misma versión del juego.";

    // --- los estados
    Vista SinInstalar()
    {
        var b = new Boton("Instalar el mod", Clase.Pri, "bajar", () => Instalar());
        return new() { Nombre = "sin-instalar", Titulo = "Falta instalar el mod", Frase = sit!.Game is { } g ? "Encontramos tu juego: versión " + g.Version + ", probada con " + (g.WithMod == null ? "este mod." : "el mod " + g.WithMod + ".") : "Encontramos tu juego, pero es una versión que todavía no probamos.",
            Icono = "bajar", Fondo = Paleta.Ocre, Luz = [0, 0, 0], Foco = b, Carpeta = true, Izquierda = [Direccion(), Detalle()], Derecha = Quitable(),
            Cuerpo = [Accion(b, null, "**Solo añade archivos:** no reemplaza ninguno del juego ni toca tus partidas."), ParaJugar(Limite)] };
    }
    Vista NoEncontrado(bool mala)
    {
        var b = new Boton("Elegir la carpeta…", Clase.Pri, "carpeta", Elegir);
        return new() { Nombre = "no-encontrado", Titulo = mala ? "Esa no es la carpeta" : "¿Dónde está el juego?", Frase = mala ? "La carpeta del juego tiene dentro un archivo llamado Backrooms.exe, y ahí no está." : "No aparece en tus bibliotecas de Steam. Dinos en qué carpeta está.",
            Icono = mala ? "aviso" : "buscar", Fondo = mala ? Paleta.Naranja : Paleta.Ocre, Luz = [0, 0, 0], Gente = 0, Foco = b, Carpeta = true, CarpetaMal = mala, SinCambiar = true, Izquierda = [Direccion(), Detalle()],
            Cuerpo = [Accion(b, null, "Se llama **EscapeTheBackrooms** y suele estar en `steamapps\\common`"),
                new Pila(12, H("Cómo encontrarla desde Steam"), Pasos("En tu biblioteca, haz clic derecho en **Escape the Backrooms**.", "Elige **Administrar** y luego **Explorar archivos locales** (o **Ver archivos locales**).",
                    "Se abre la carpeta. Haz clic en un espacio vacío de la barra de arriba y pulsa [[Ctrl]] [[C]]", "Vuelve aquí, haz clic en la casilla **Carpeta del juego**, al final, y pulsa [[Ctrl]] [[V]]")), P("La revisamos en cuanto la pegues. También puedes buscarla con el botón de arriba.", Paleta.Suave)] };
    }
    Vista Instalando(int n)
    {
        string[] que = ["Revisar el juego y su versión", "Añadir el mod, con copia de lo que cambie", "Comprobar que todo quedó en su sitio"]; var b = new Boton("Instalando…", Clase.Pri, "bajar", () => { }) { Ocupado = true };
        Nodo Fase(string t, int i)
        {
            var hecho = i < n; var ahora = i == n;
            var c = new Dibujado((g, r, giro) =>
            {
                var q = RectangleF.Inflate(r, -1, -1);
                if (hecho) { using var f = new SolidBrush(Paleta.Verde); g.FillEllipse(f, q); Icono.Pintar(g, "ok", RectangleF.Inflate(q, -E(4), -E(4)), Paleta.Blanco, 3); }
                else if (ahora) Icono.Pintar(g, "giro", RectangleF.Inflate(q, -E(1), -E(1)), Paleta.Tinta, 3, giro);
                else { using var p = new Pen(Paleta.Borde, 2 * S) { DashStyle = DashStyle.Dash }; g.DrawEllipse(p, RectangleF.Inflate(q, -S, -S)); }
            }, ahora);
            return new Fila(14, false, (new Hoja(c, _ => E(28)), 28), (new Texto(ahora ? "**" + t + "**" : t, 17, 24, hecho || ahora ? Paleta.Tinta : Paleta.Suave), -1), (P(hecho ? "Hecho" : ahora ? "En curso" : "Pendiente", Paleta.Suave), 90));
        }
        return new() { Nombre = "instalando", Titulo = "Instalando el mod", Frase = "Tarda unos segundos. No abras el juego todavía.", Icono = "bajar", Fondo = Paleta.Ocre, Luz = [n > 0 ? 1 : 0, n > 1 ? 1 : 0, 0], NotaPie = "Las demás opciones vuelven al terminar.",
            Cuerpo = [Accion(b, null, "Si algo falla, intentamos dejar el juego como estaba y te decimos qué pasó."), new Pila(16, H("Qué está pasando"), new Pila(14, [.. que.Select(Fase)]))] };
    }
    Vista Listo()
    {
        var s = sit!; var probada = s.Game != null; Boton jugar = new("Iniciar el juego", Clase.Pri, "jugar", Jugar), dir = new("Ver mi dirección", abierto ? Clase.Pri : Clase.Sec, "enlace", () => Ir(() => MiDireccion()), 56); var esperando = DateTime.Now < abriendo;
        Boton[] der = abierto ? [] : [BDesactivar(), .. Quitable()];
        if (abierto) return new() { Nombre = "listo", Titulo = esperando ? "El juego se está abriendo" : "El juego está abierto", Frase = "El mod está instalado. Busca el panel «JUGAR POR LAN / VPN» a la derecha del menú principal.", Icono = "ok", Fondo = Paleta.Verde, Luz = [1, 1, 1], Gente = 2, Foco = dir, Izquierda = [Detalle()],
            Cuerpo = [Accion(dir, null, "Si vas a crear la sala, dásela a tus amigos."), new Pila(14, H("Si no ves el panel"), Lista("punto|Si el juego muestra un aviso o su contrato de licencia, ciérralo o respóndelo: tapa el panel.", "punto|Si ya estabas en una partida, vuelve al menú principal.")), new Pila(12, H("Al crear la sala"), P(Permiso))],
            NotaPie = "Para cambiar algo del mod, cierra antes el juego." };
        if (!probada) return new() { Nombre = "listo", Titulo = "El mod está instalado", Frase = "Pero esta versión del juego todavía no la probamos. Pasa cuando Steam lo actualiza.", Icono = "pregunta", Fondo = Paleta.Naranja, Luz = [1, 0, 1], Gente = 2, Foco = jugar, Carpeta = true, Izquierda = [Detalle()], Derecha = der,
            Cuerpo = [Accion(jugar, dir, "Puede que funcione igual. Pruébalo."), Columnas(new Pila(12, H("Si el juego no abre"), P("Pulsa **Desinstalar**, aquí abajo, y vuelve a abrirlo. Tus partidas no se tocan.")), new Pila(12, H("Si abre, pero no sale el panel"), P("Hace falta una versión nueva de Escape LAN. Pídesela a quien te pasó esta.")))] };
        return new() { Nombre = "listo", Titulo = "Listo para jugar", Frase = s.Newer ? "Tienes el mod " + s.Installed + ", más nuevo que este instalador. No hace falta hacer nada." : s.Game!.WithMod == null ? "El mod está instalado y tu juego es una versión probada." : "El mod está instalado. Tu juego es la versión " + s.Game.Version + ", probada con el mod " + s.Game.WithMod + ".",
            Icono = "ok", Fondo = Paleta.Verde, Luz = [1, 1, 1], Gente = 2, Foco = jugar, Carpeta = true, Izquierda = [Detalle()], Derecha = der, Cuerpo = [Accion(jugar, dir, "Dásela a tus amigos si vas a crear la sala."), ParaJugar(Permiso)] };
    }
    Vista Actualizar()
    {
        var b = new Boton("Actualizar a la " + Program.Version, Clase.Pri, "repetir", () => Instalar());
        return new() { Nombre = "actualizar", Titulo = "Hay una versión nueva del mod", Frase = "Tienes la " + sit!.Installed + " y aquí viene la " + Program.Version + ".", Icono = "repetir", Fondo = Paleta.Azul, Luz = [1, 1, 0], Gente = 2, Foco = b, Carpeta = true, Izquierda = [Direccion(), Detalle()], Derecha = [BDesactivar(), .. Quitable()],
            Cuerpo = [Accion(b, new("Jugar sin actualizar", Clase.Sec, "jugar", Jugar, 56), "Se conserva tu configuración."), new Pila(14, H("Qué mejora"), Lista("ok|Se instala en la versión 1.6.0 del juego.", "ok|Si no logras entrar a una sala, el panel te dice qué revisar y el aviso ya no desaparece.", "ok|Se puede desinstalar desde esta ventana."), P("**Avisa a tus amigos:** conviene que todos tengan la misma versión del mod."))] };
    }
    Vista Desactivado()
    {
        var b = new Boton("Activar el mod", Clase.Pri, "encender", () => Instalar());
        return new() { Nombre = "desactivado", Titulo = "El mod está desactivado", Frase = "Sigue instalado, pero el juego abre sin él.", Icono = "encender", Fondo = Paleta.Ocre, Luz = [0, 0, 1], Foco = b, Carpeta = true, Izquierda = [Direccion(), Detalle()], Derecha = Quitable(),
            Cuerpo = [Accion(b, new("Jugar sin el mod", Clase.Sec, "jugar", Jugar, 56), sit!.Obstacle != null ? "Puede que no se pueda: alguien cambió tu cargador de mods." : sit.Installed != null && sit.Installed != Program.Version && !sit.Newer ? "Al activarlo pasa de la " + sit.Installed + " a la " + Program.Version + "." : "Puedes activarlo y desactivarlo cuando quieras."),
                new Pila(14, H("Mientras esté desactivado"), Lista(["cerrar|No aparece el panel para crear una sala o unirse por IP.", "ok|Tus partidas y tu configuración siguen igual.", .. (sit.Loader == Program.Loader.Others ? new[] { "ok|Tus otros mods siguen funcionando." } : [])]))] };
    }
    Vista JuegoAbierto(string que)
    {
        var b = new Boton("Comprobar de nuevo", Clase.Pri, "repetir", () => { if (Program.GameOpen()) { var v = JuegoAbierto(que); v.Frase = SigueIgual("el juego está abierto. A veces tarda un poco en cerrarse del todo."); Mostrar(v); return; } if (pendiente is { } p) { pendiente = null; p(); } else Revisar(); });
        var estado = sit?.Mod switch { null => "", Program.Mod.Missing => "El mod no está instalado. ", Program.Mod.Old => "Tienes el mod " + sit.Installed + ", que se puede actualizar. ", Program.Mod.Off => "El mod está desactivado. ", Program.Mod.Broken => "Al mod le falta un archivo. ", _ => "El mod está instalado. " };
        return new() { Nombre = "juego-abierto", Titulo = "Cierra el juego primero", Frase = estado + "Con el juego abierto no se puede cambiar nada.", Icono = "pausa", Fondo = Paleta.Naranja, Luz = [0, 1, 1], Gente = 2, Foco = b, Izquierda = [Direccion(), Detalle()],
            Cuerpo = [Accion(b, null, que == "" ? "En cuanto se cierre, esta ventana lo nota sola." : "Cuando se cierre, seguimos solos con la " + que + "."),
                new Pila(14, H("Cómo cerrarlo"), Columnas(P("**Si lo ves:** sal desde su menú, con **Exit** (o **Salida**). El juego guarda solo al llegar a cada nivel."), P("**Si no lo ves:** pulsa [[Ctrl]] [[Mayús]] [[Esc]], busca **Backrooms** y elige **Finalizar tarea**."))), .. (que == "" ? Array.Empty<Nodo>() : [P("No hemos tocado ningún archivo.", Paleta.Suave)])] };
    }
    // El juego lo abrió la persona desde aquí, sin el mod o con uno anterior: no hizo nada mal y no tiene que cerrar nada.
    Vista EnMarcha()
    {
        var m = sit!.Mod; var sirve = m == Program.Mod.Old && sit.Obstacle == null; var dir = new Boton("Ver mi dirección", Clase.Pri, "enlace", () => Ir(() => MiDireccion()));
        return new() { Nombre = "juego-abierto", Titulo = DateTime.Now < abriendo ? "El juego se está abriendo" : "El juego está abierto", Icono = "jugar", Fondo = Paleta.Azul, Luz = sirve ? [1, 1, 1] : [0, 0, 1], Gente = sirve ? 2 : 1, Foco = sirve ? dir : null, Izquierda = sirve ? [Detalle()] : [Direccion(), Detalle()],
            Frase = m switch { _ when sit.Obstacle != null => "Juegas con tus mods, sin el panel de Escape LAN.", Program.Mod.Old => "Tienes el mod " + sit.Installed + ". Para actualizarlo, cierra antes el juego.", Program.Mod.Off => "El mod está desactivado. Si quieres activarlo, cierra antes el juego.", Program.Mod.Broken => "Al mod le falta algo. Para repararlo, cierra antes el juego.", _ => "El mod no está instalado. Si quieres instalarlo, cierra antes el juego." },
            Cuerpo = [.. (sirve ? new Nodo[] { Accion(dir, null, "Si vas a crear la sala, dásela a tus amigos.") } : []), Columnas(new Pila(12, H("Si no se abre"), P("Ábrelo desde tu biblioteca de Steam. Para jugar no hace falta esta ventana: puedes cerrarla.")), new Pila(12, H("Cuando quieras cambiar algo"), P("Cierra el juego. Esta ventana lo nota sola y vuelve a enseñarte las opciones.")))] };
    }
    Vista SinProbar()
    {
        var b = new Boton("Instalar de todas formas", Clase.Pri, "bajar", () => Instalar(true));
        return new() { Nombre = "sin-probar", Titulo = "Versión del juego sin probar", Frase = "Puede que el mod funcione igual, pero todavía no lo comprobamos con la tuya.", Icono = "pregunta", Fondo = Paleta.Naranja, Luz = [1, 0, 1], Foco = b, Izquierda = [Volver(), Detalle()], Atras = Atras,
            Cuerpo = [Accion(b, new("Ahora no", Clase.Sec, null, Atras, 56), "Si algo va mal, «Desinstalar» deja el juego como estaba."),
                Columnas(new Pila(12, H("Versiones que sí probamos"), Lista([.. Program.TestedBuilds.Values.Select(v => "ok|**" + v.Version + "**" + (v.WithMod == null ? "" : ", con el mod " + v.WithMod))])),
                    new Pila(12, H("Antes de instalar"), Lista("punto|Pregunta a quien te pasó Escape LAN si ya hay una versión más nueva.", "punto|Comprueba que Steam terminó de actualizar el juego.")))] };
    }
    Vista Impide(Refusal r)
    {
        var otraVez = new Boton("Comprobar de nuevo", Clase.Sec, "repetir", () => Revisar("", r.Reason == Why.OtherLoader ? "el otro cargador todavía está en la carpeta." : r.Reason == Why.OtherFolder ? "tu cargador todavía los lee de otra carpeta." : "todavía no se puede instalar."), 56); var abre = new Boton("Abrir la carpeta", Clase.Pri, "carpeta", () => AbrirCarpeta(Win64)); var jugar = new Boton("Jugar con mis mods", Clase.Sec, "jugar", Jugar);
        var v = new Vista { Nombre = "impide", Titulo = "Ya usas otro cargador de mods", Frase = "Es distinto del que trae Escape LAN. No cambiamos nada, para no estropearlo.", Icono = "aviso", Fondo = Paleta.Rojo, Luz = [0, 0, 0], Alarma = true, Foco = abre, Izquierda = [Direccion(), Detalle(), Otra()], Derecha = Quitable() };
        if (r.Reason == Why.OtherLoader) v.Cuerpo = [Accion(abre, otraVez, "Un cargador es el programa que hace funcionar los mods. El juego solo admite uno."),
            Columnas(new Pila(12, H("Si no usas otros mods"), P("Encontramos `" + Path.GetFileName(r.About!) + "` de otro cargador. Saca de esa carpeta lo que esté de esta lista y guárdalo en otro sitio: `dwmapi.dll` `UE4SS.dll` `override.txt` y la carpeta `ue4ss`"), P("Luego pulsa «Comprobar de nuevo».")),
                new Pila(12, H("Si usas otros mods"), P("Escape LAN no se puede instalar junto a ese cargador. Tus mods siguen como estaban."), new Fila(0, false, (jugar, 0)))), new Pila(8, P("**Carpeta donde está el cargador**"), Ruta(Win64))];
        else if (r.Reason == Why.OtherFolder)
        {
            v.Titulo = "Tus mods están en otra carpeta"; v.Frase = "Tu cargador los lee de otro sitio, y ahí Escape LAN no se cargaría. No cambiamos nada."; var ini = Path.Combine(Win64, @"ue4ss\UE4SS-settings.ini");
            abre = new("Abrir la carpeta", Clase.Pri, "carpeta", () => Señalar(ini)); v.Foco = abre;
            v.Cuerpo = [Accion(abre, otraVez, "Escape LAN solo funciona con la carpeta de mods normal."), new Pila(8, P("**De dónde los lee**"), Ruta(r.About!)),
                Columnas(new Pila(12, H("Si no usas otros mods"), P("Borra ese valor en `UE4SS-settings.ini`, guarda el archivo y pulsa «Comprobar de nuevo».")), new Pila(12, H("Si usas otros mods"), P("Déjalo como está. Tus mods siguen funcionando."), new Fila(0, false, (jugar, 0))))];
        }
        else { v.Titulo = r.Reason == Why.List ? "No entendemos tu lista de mods" : "La carpeta del mod es un enlace"; v.Frase = "No cambiamos nada, para no estropearla."; v.Cuerpo = [Accion(abre, otraVez, "Arréglalo y vuelve a comprobar."), P(Texto.Lit(r.Message))]; }
        return v;
    }
    Vista Bloqueado(Refusal r, Action otraVez)
    {
        var b = new Boton("Intentar de nuevo", Clase.Pri, "repetir", otraVez); var f = r.About!;
        return new() { Nombre = "bloqueado", Titulo = "Hay un archivo bloqueado", Frase = "Windows no deja cambiarlo. No hemos cambiado nada: el juego está como estaba.", Icono = "aviso", Fondo = Paleta.Rojo, Luz = [0, 0, 0], Alarma = true, Foco = b, Izquierda = [Volver(), Detalle(), Otra()], Atras = Atras,
            Cuerpo = [Accion(b, new("Abrir su carpeta", Clase.Sec, "carpeta", () => Señalar(f), 56), "Ciérralo o quítale «Solo lectura», y vuelve a intentarlo."),
                new Pila(8, H("Este es el archivo"), new Texto("**" + Path.GetFileName(f) + "**", 17, 24), Ruta(Path.GetDirectoryName(f)!)),
                Columnas(P("**Si está abierto en otro programa,** como el Bloc de notas, ciérralo."), P("**Si es de solo lectura,** haz clic derecho en él, entra en **Propiedades** y quita la marca **Solo lectura**."))] };
    }
    Vista AMedias(Refusal r, Action otraVez)
    {
        var b = new Boton("Intentar de nuevo", Clase.Pri, "repetir", otraVez);
        return new() { Nombre = "a-medias", Titulo = "Quedó a medias", Frase = "Windows no dejó terminar, y algunos archivos no volvieron a su sitio.", Icono = "aviso", Fondo = Paleta.Rojo, Luz = [0, 0, 0], Alarma = true, Foco = b, Izquierda = [Detalle()],
            Cuerpo = [Accion(b, new("Abrir la copia", Clase.Sec, "carpeta", () => AbrirCarpeta(r.About!), 56), "Reinicia el PC, abre este instalador y vuelve a intentarlo."),
                new Pila(10, H("No pudimos dejar como estaban"), Lista([.. r.Files.Select(x => "cerrar|" + Texto.Lit(x))])), new Pila(8, P("**La copia de los que ya existían está en**"), Ruta(r.About!))] };
    }
    // El trabajo se hizo (o no había ninguno) y lo que falla es mirar cómo quedó: no se puede decir que no se cambió nada, ni que todo está bien.
    Vista SinComprobar(Exception e, string hecho)
    {
        mostrada = Carpeta.Trim(); vieja = true; ultimoError = e.Message.Replace("\r\n", " "); var f = (e as Refusal)?.About; var b = new Boton("Comprobar de nuevo", Clase.Pri, "repetir", () => Revisar(hecho, "ese archivo todavía no se deja leer."));
        // Desinstalar no depende de que se deje leer el juego.
        var quitar = new Boton("Desinstalar", Clase.Enlace, null, () => { try { sit = Program.Inspect(Carpeta, true); vieja = true; } catch (Exception x) when (x is Refusal or IOException or UnauthorizedAccessException) { var v = SinComprobar(x, hecho); v.Frase = "Para desinstalarlo hay que esperar a que se suelte ese archivo."; Mostrar(v); return; } Ir(Confirmar); });
        bool Puesto() { try { return Directory.Exists(Path.Combine(Program.Bin(Program.Root(Carpeta)), Program.ModFolder)); } catch (Refusal) { return false; } }
        return new() { Nombre = "sin-comprobar", Titulo = hecho == "" ? "No pudimos revisar el juego" : "Falta comprobarlo", Frase = (hecho == "" ? "Windows" : hecho + ", pero Windows") + " no nos deja leer un archivo.", Icono = "pregunta", Fondo = Paleta.Naranja, Luz = [1, 0, 0], Foco = b, Izquierda = [Detalle(), Otra()], Derecha = demo || Puesto() ? [quitar] : [],
            Cuerpo = [Accion(b, f == null ? null : new("Abrir su carpeta", Clase.Sec, "carpeta", () => Señalar(f), 56), "Espera unos segundos: tu antivirus puede estar revisándolo."),
                f == null ? new Pila(8, H("Lo que dijo Windows"), Ruta(e.Message)) : new Pila(8, H("Este es el archivo"), new Texto("**" + Path.GetFileName(f) + "**", 17, 24), Ruta(Path.GetDirectoryName(f)!)), P("Si lo tienes abierto en otro programa, ciérralo. Si sigue igual, reinicia el PC y vuelve a abrir Escape LAN.")] };
    }
    // frase null: no hay permiso para escribir en la carpeta del juego.
    Vista NoTermino(string detalle, string? frase, Action otraVez)
    {
        var b = new Boton("Intentar de nuevo", Clase.Pri, "repetir", otraVez); var permiso = frase == null;
        return new() { Nombre = "no-termino", Titulo = "No se pudo terminar", Frase = frase ?? "Windows no nos deja escribir en la carpeta del juego. No hemos cambiado nada.", Icono = "aviso", Fondo = Paleta.Rojo, Luz = [0, 0, 0], Alarma = true, Foco = b, Izquierda = [Volver(), Detalle()], Atras = Atras,
            Cuerpo = [Accion(b, new("Abrir la guía", Clase.Sec, null, Guia, 56), permiso ? "Antes, haz lo que dice aquí abajo." : "Cierra Steam y otros programas que usen el juego, y vuelve a intentarlo."),
                .. (permiso ? new Nodo[] { new Pila(12, H("Qué hacer"), Pasos("Puede ser tu antivirus. Permite **Escape LAN** en él y pulsa **Intentar de nuevo**.", "Si sigue igual, pulsa **Ver detalles**, aquí abajo, cópialos y envíaselos a quien te pasó el mod.")) } : []), new Pila(8, H("Lo que dijo Windows"), Ruta(detalle))] };
    }
    Vista FaltaArchivo() => FaltaArchivo([.. sit!.Wrong.Where(w => !File.Exists(Path.Combine(Win64, w)))]);
    Vista FaltaArchivo(string[] faltan)
    {
        var s = sit!; var b = new Boton("Reparar", Clase.Pri, "repetir", () => Instalar(true)); // ya estaba instalado: reparar no vuelve a preguntar por la versión
         var otros = s.Loader == Program.Loader.Others; var nombre = Path.GetFileName(faltan.Concat(s.Wrong).FirstOrDefault() ?? "UE4SS.dll");
        if (faltan.Length == 0) return new() { Nombre = "falta-archivo", Titulo = "El mod necesita una reparación", Frase = "El juego abre, pero puede que no salga el panel. Pulsa «Reparar».", Icono = "aviso", Fondo = Paleta.Naranja, Luz = [1, 0, 1], Foco = b, Izquierda = [Direccion(), Detalle(), Otra()], Derecha = Quitable(),
            Cuerpo = [Accion(b, null, "Vuelve a dejarlo como recién instalado y conserva tu configuración."), new Pila(12, H("Qué pasó"), P("Alguien cambió `" + nombre + "`" + (s.Wrong.Length > 1 ? " y otros archivos del mod." : ". Puede haber sido otro mod.")), P("Si lo cambiaste tú a propósito, no lo pierdes: antes de reparar guardamos una copia."))] };
        return new() { Nombre = "falta-archivo", Titulo = faltan.Length > 1 ? "Al mod le faltan archivos" : "Falta un archivo del mod", Frase = s.Dead ? "Así el juego no abre. Puede que lo haya quitado tu antivirus." : "El juego abre, pero puede que no salga el panel. Quizá lo quitó tu antivirus.", Icono = "aviso", Fondo = Paleta.Rojo, Luz = [0, 0, 0], Alarma = true, Foco = b, Izquierda = [Direccion(), Detalle(), Otra()],
            Cuerpo = [Accion(b, new("Desinstalar", Clase.Sec, "quitar", () => Ir(Confirmar), 56), s.Dead ? "Con cualquiera de los dos el juego vuelve a abrir. «Reparar» conserva el mod." + (otros ? " Si desinstalas, tus otros mods no funcionarán hasta que reinstales su cargador." : "") : "«Reparar» vuelve a poner lo que falta y conserva tu configuración."),
                new Pila(14, H("Si vuelve a desaparecer, recupéralo en Windows"), Pasos("Abre **Seguridad de Windows** y entra en **Protección contra virus y amenazas**.", "Entra en **Historial de protección** y busca `" + nombre + "`", "Elige **Acciones** y luego **Restaurar**. Si usas otro antivirus, búscalo en su cuarentena.", "Vuelve aquí y pulsa **Reparar**."), P("**Hazlo solo si Escape LAN te lo pasó alguien de confianza.**"))] };
    }
    Vista Confirmar()
    {
        var s = sit!; var duda = s.Loader == Program.Loader.Unknown; Casilla? casilla = duda ? new("Quitar también el cargador de mods") : null; var nuestro = s.Loader is Program.Loader.Ours or Program.Loader.None;
        Boton si = new("Desinstalar", Clase.Mal, "quitar", () => { if (!demo) Quitar(casilla?.Checked == true); }), no = new("Cancelar", Clase.Sec, null, Atras, 56);
        var quita = new List<string> { "cerrar|El mod, su panel y su configuración" }; var queda = new List<string> { "ok|Tus partidas guardadas" };
        if (s.Loader == Program.Loader.Ours) quita.Add("cerrar|El cargador de mods, porque lo pusimos nosotros y nadie más lo usa");
        if (s.Dead && s.Loader != Program.Loader.Ours) quita.Add("cerrar|El archivo dwmapi.dll: sin UE4SS.dll no deja abrir el juego");
        if (s.Loader == Program.Loader.Others) { if (!s.Dead) queda.Add("ok|El cargador de mods y tus otros mods, que siguen funcionando"); }
        if (s.Loader == Program.Loader.Foreign) queda.Add("ok|El cargador de mods, porque no es el nuestro"); queda.Add("ok|Una copia de todo lo que se quite");
        var partes = new List<Nodo> { Columnas(new Pila(12, H("Se quita"), Lista([.. quita])), new Pila(12, H("Se queda"), Lista([.. queda]))) };
        if (casilla != null) partes.Add(new Pila(8, H("¿Quitamos también el cargador de mods?"), P("Hay uno igual al nuestro, pero no sabemos si lo pusimos nosotros. **Sí,** si nunca pusiste otros mods o si el juego no abre. **No,** si ya lo tenías antes."), new Hoja(casilla, _ => E(44))));
        if (nuestro) partes.Add(P("Para volver a tenerlo, abre este instalador y pulsa «Instalar el mod».")); partes.Add(new Fila(14, false, (si, 0), (no, 0)));
        return new() { Nombre = "confirmar", Titulo = "¿Desinstalar el mod?", Frase = "Dejarás de ver el panel para jugar por LAN.", Icono = "pregunta", Fondo = Paleta.Tinta, Luz = [0, 1, 0], Gente = 2, Foco = no, Atras = Atras, Cuerpo = [.. partes] };
    }
    Vista Desinstalado(string? copia, bool cargador, bool muerto, Program.Loader antes, bool resto = false)
    {
        resto &= cargador || antes == Program.Loader.None; // en los demás casos ya se explica por qué se queda el cargador
        Boton jugar = new("Iniciar el juego", Clase.Pri, "jugar", Jugar), otra = new("Volver a instalar", Clase.Sec, "bajar", () => Instalar(), 56); var quito = new List<string> { "cerrar|El mod, su panel y su configuración" }; var quedo = new List<string> { "ok|Tus partidas guardadas" };
        if (cargador) quito.Add("cerrar|El cargador de mods"); else if (muerto) quito.Add("cerrar|El archivo dwmapi.dll, para que el juego vuelva a abrir");
        else if (antes != Program.Loader.None) quedo.Add("ok|El cargador de mods: " + (antes == Program.Loader.Others ? "lo usan tus otros mods" : antes == Program.Loader.Foreign ? "no es el nuestro" : "elegiste conservarlo")); if (resto) quedo.Add("ok|La carpeta `ue4ss`, con archivos que no pusimos nosotros"); quedo.Add("ok|Los archivos del juego, sin cambios");
        var partes = new List<Nodo> { Accion(jugar, otra, muerto && antes == Program.Loader.Others ? "Tus otros mods no funcionarán hasta que reinstales su cargador." : ""), Columnas(new Pila(12, H("Se quitó"), Lista([.. quito])), new Pila(12, H("Se quedó"), Lista([.. quedo]))) };
        if (copia != null) partes.Add(new Pila(8, H("Copia de lo que se quitó"), new Fila(12, false, (Ruta(copia), -1), (new Boton("Abrir", Clase.Sec, "carpeta", () => AbrirCarpeta(copia)), 0))));
        partes.Add(P(cargador || muerto || antes == Program.Loader.None ? "Si el juego no abre: en Steam, haz clic derecho en él y entra en **Propiedades**, **Archivos instalados**, **Verificar integridad**." : "Si el juego no abre, saca `dwmapi.dll` de su carpeta `Binaries\\Win64` y guárdalo en otro sitio: así abre sin ningún mod.", Paleta.Suave));
        return new() { Nombre = "desinstalado", Titulo = "Mod desinstalado", Frase = resto ? "Quedan archivos que no pusimos nosotros." : cargador || antes == Program.Loader.None ? "El juego quedó como antes de instalarlo." : muerto ? "Y quitamos lo que no dejaba abrir el juego." : "El cargador de mods sigue en el juego.", Icono = "ok", Fondo = Paleta.Verde, Luz = [0, 0, 0], Foco = jugar, Izquierda = [Volver()], Atras = Atras, Cuerpo = [.. partes] };
    }
    Vista MiDireccion(bool otra = false)
    {
        var todas = redesDemo ?? Program.Networks(Carpeta); var sirven = todas.Where(n => n.Usable).ToArray(); var copiar = new List<Boton>(); var filas = new List<Nodo>();
        Nodo Linea(int alto, Color c) => new Hoja(new Dibujado((g, r, _) => { using var b = new SolidBrush(c); g.FillRectangle(b, r); }), _ => Math.Max(1, E(alto)));
        filas.Add(new Fila(16, false, (P("**Si tu amigo está en…**"), -42), (P("**Dale esta dirección**"), -40), (P(""), 130))); filas.Add(Linea(2, Paleta.Tinta));
        foreach (var n in sirven)
        {
            Boton b = null!; b = new("Copiar", Clase.Sec, "copiar", () => Copiar(n.Address, b, copiar)) { AccessibleName = "Copiar la dirección de " + n.Title.ToLowerInvariant() + ", " + n.Address }; copiar.Add(b);
            if (copiar.Count > 1) filas.Add(Linea(1, Paleta.Raya));
            filas.Add(new Fila(16, false, (new Pila(0, new Texto("**" + n.Title + "**", 17, 24), P(Texto.Lit(n.Note), Paleta.Suave)), -42), (new Texto(n.Address, 27, 30, titulo: true), -40), (b, 130)));
        }
        var malas = string.Join(" y ", todas.Where(n => !n.Usable).Select(n => n.Title == "Tu misma casa" ? "la de tu casa" : char.ToLowerInvariant(n.Title[0]) + n.Title[1..]).Distinct());
        var otraVez = new Boton("Comprobar de nuevo", sirven.Length == 0 ? Clase.Pri : Clase.Sec, "repetir", () => Ir(() => MiDireccion(true))); var ayuda = new Boton("Mi amigo no puede entrar", Clase.Enlace, null, () => Ir(NoEntra));
        if (sirven.Length == 0) return new() { Nombre = "sin-red", Titulo = "No hay ninguna red que sirva", Frase = otra ? SigueIgual("no hay ninguna que sirva.") : malas == "" ? "Este PC no está conectado a ninguna red." : "Este PC está conectado, pero su dirección no funciona con el mod.", Icono = "aviso", Fondo = Paleta.Naranja, Luz = [0, 0, 1], Foco = otraVez, Izquierda = [Volver()], Derecha = [ayuda], Atras = Atras,
            Cuerpo = [Accion(otraVez, null, "Conéctate y vuelve a comprobar."), Columnas(new Pila(12, H("Si juegan en la misma casa"), P("Conecten los dos PC al mismo router, por wifi o por cable.")), new Pila(12, H("Si juegan a distancia"), P("Instalen los dos la misma VPN, por ejemplo **ZeroTier**, **Tailscale** o **Radmin VPN**, y entren en la misma red. Hamachi no funciona con este mod.")))] };
        var pila = new List<Nodo> { new Pila(12, [.. filas]) , P("Tu amigo la escribe en su juego y pulsa **UNIRSE POR IP** [[F8]]. En el panel verás escrito **127.0.0.1**: esa no se la des a nadie, solo sirve en este PC.") }; if (malas != "") pila.Add(P("Falta " + malas + ": su dirección no funciona con el mod.", Paleta.Suave));
        return new() { Nombre = "mi-direccion", Titulo = "Mi dirección", Frase = "Dásela a tus amigos para que entren a la sala que tú creas.", Icono = "enlace", Fondo = Paleta.Azul, Luz = [1, 1, 1], Gente = 2, Foco = copiar[0], Izquierda = [Volver()], Derecha = [ayuda], Atras = Atras, Cuerpo = [.. pila] };
    }
    Vista NoEntra()
    {
        var volver = new Boton("Volver a mi dirección", Clase.Enlace, "atras", () => Ir(() => MiDireccion())); var abre = new Boton("Abrir el permiso de Windows", Clase.Pri, "carpeta", () => Abrir("control.exe", "/name Microsoft.WindowsFirewall /page pageConfigureApps"));
        return new() { Nombre = "no-entra", Titulo = "Si tu amigo no puede entrar", Frase = "Casi siempre es la dirección, la VPN o el permiso de Windows.", Icono = "pregunta", Fondo = Paleta.Azul, Luz = [1, 1, 0], Gente = 2, Foco = abre, Izquierda = [volver], Derecha = [new("Abrir la guía completa", Clase.Enlace, null, Guia)], Atras = () => Ir(() => MiDireccion()),
            Cuerpo = [new Pila(14, H("Primero, revisen esto"), Lista("punto|Crea la sala **antes** de que tu amigo intente entrar.", "punto|Los dos en la misma red o en la misma VPN, y con la misma versión del juego.", "punto|La dirección es la de quien crea la sala, y se escribe entera, igual que sale en «Mi dirección».")),
                new Pila(19, H("Después, el permiso en el PC de quien crea la sala"), Accion(abre, null, "No hace falta apagar el cortafuegos ni tocar el router."), Pasos("En la ventana que se abre, pulsa **Cambiar la configuración**.", "Busca el juego en la lista y marca sus casillas **Privada** y **Pública**.", "Si no está, pulsa **Permitir otra aplicación…** y luego **Examinar…**", "Elige `Backrooms-Win64-Shipping.exe` en la carpeta `Binaries\\Win64` del juego."))] };
    }
    Vista Detalles()
    {
        var s = vieja ? null : sit; string De(Program.Loader l) => l switch { Program.Loader.Ours => "UE4SS para Escape the Backrooms, puesto por este instalador", Program.Loader.Unknown => "UE4SS igual al nuestro; no consta quién lo puso", Program.Loader.Others => "UE4SS, compartido con otros mods", Program.Loader.Foreign => "Otro cargador, distinto del nuestro", _ => "No hay" };
        string Mod() => s!.Mod switch { Program.Mod.Missing => "Sin instalar", Program.Mod.Ready => s.Installed + ", instalado y completo", Program.Mod.Old => s.Installed + ", instalado (aquí viene la " + Program.Version + ")", Program.Mod.Off => (s.Installed ?? "?") + ", desactivado", _ => (s.Installed ?? "?") + ", falta o cambió: " + string.Join(", ", s.Wrong) };
        var copias = Path.Combine(s?.Root ?? Carpeta, "Respaldos-ETBLAN"); var datos = new List<(string, string)> { ("Instalador", "Escape LAN " + Program.Version) };
        if (s != null) datos.AddRange([("Mod", Mod()), ("Juego", s.Game is { } g ? g.Version + " (" + g.Detail + "), versión probada" + (g.WithMod == null ? "" : " con el mod " + g.WithMod) : "Versión sin probar"), ("Cargador de mods", De(s.Loader)), ("Puerto de la sala", puertoDemo ?? Program.PortState(Carpeta)), ("Copias", copias), ("Registro", Path.Combine(Win64, @"ue4ss\UE4SS.log"))]);
        else datos.Add(("Carpeta", Carpeta.Trim() == "" ? "Sin elegir" : Carpeta)); if (s?.Obstacle is { } r) datos.Add(("Aviso", r.Message.Replace("\r\n", " "))); if (s?.Kept.Length > 0) datos.Add(("Cambió otro mod", string.Join(", ", s.Kept))); if (ultimoError != null) datos.Add(("Último error", ultimoError));
        var filas = new List<Nodo>(); foreach (var (k, v) in datos) { if (filas.Count > 0) filas.Add(new Hoja(new Dibujado((g, q, _) => { using var b = new SolidBrush(Paleta.Raya); g.FillRectangle(b, q); }), _ => Math.Max(1, E(1)))); filas.Add(new Fila(16, true, (P("**" + k + "**"), -25), (P(Texto.Lit(v)), -75))); }
        Boton c = null!; c = new("Copiar los detalles", Clase.Sec, "copiar", () => Copiar(string.Join("\r\n", datos.Select(d => d.Item1 + ": " + d.Item2)), c, [c])); var botones = new List<(Nodo, double)> { (c, 0) }; if (demo || Directory.Exists(copias)) botones.Add((new Boton("Abrir la carpeta de copias", Clase.Sec, "carpeta", () => AbrirCarpeta(copias)), 0));
        return new() { Nombre = "detalles", Titulo = "Detalles", Frase = "Para pedir ayuda: cópialos y envíaselos a quien te pasó el mod.", Icono = "buscar", Fondo = Paleta.Azul, Luz = [1, 1, 1], Gente = 2, Foco = c, Izquierda = [Volver()], Derecha = [new("Abrir la guía completa", Clase.Enlace, null, Guia)], Atras = Atras, Cuerpo = [new Fila(14, false, [.. botones]), new Pila(9, [.. filas])] };
    }

    // --- capturas: dibuja todos los estados con datos de ejemplo, sin mirar ni tocar ningún juego. «--captura <carpeta> [escala: 100, 125…; 100m = tamaño mínimo; 125p = portátil de 1366x768]»
    public static void Capturar(string carpeta, string escala)
    {
        capturando = true; Directory.CreateDirectory(carpeta); var minimo = escala.EndsWith('m'); var portatil = escala.EndsWith('p'); Escala(int.Parse(escala.TrimEnd('m', 'p')) / 100f);
        const string root = @"D:\SteamLibrary\steamapps\common\EscapeTheBackrooms"; var probada = Program.TestedBuilds.Values.First(); var bin = Path.Combine(root, Program.RelativeBin);
        Program.Situation De(Program.Mod m, Program.Build? g, Program.Loader l, bool muerto = false, string? v = null, Refusal? r = null, params string[] mal) => new(root, m, g, m == Program.Mod.Missing ? null : v ?? Program.Version, l, mal, muerto, false, m != Program.Mod.Missing, r, []);
        using var f = new Ventana(root, true) { ShowInTaskbar = false }; f.Location = new Point(-20000, -20000); f.Encajar(portatil ? new Rectangle(0, 0, 1366, 768 - E(48)) : new Rectangle(0, 0, 20000, 20000), minimo ? 744 : 864, minimo ? 601 : 661, false); f.Show();
        f.puertoDemo = "UDP 7777, libre"; var ours = Program.Loader.Ours; var otro = new Refusal(Why.OtherLoader, "Ya tienes otro cargador de mods: dwmapi.dll", "dwmapi.dll");
        void Foto(string nombre, Program.Situation? s, Func<Vista> v, bool abierto = false)
        {
            f.sit = s; f.abierto = abierto; f.Mostrar(v()); Application.DoEvents(); using var i = new Bitmap(f.ClientSize.Width, f.ClientSize.Height); using (var g = Graphics.FromImage(i)) g.Clear(Color.Magenta);
            using var todo = new Bitmap(f.Width, f.Height); f.DrawToBitmap(todo, new Rectangle(Point.Empty, f.Size)); var o = f.PointToScreen(Point.Empty); using (var g = Graphics.FromImage(i)) g.DrawImage(todo, new Rectangle(Point.Empty, i.Size), new Rectangle(o.X - f.Left, o.Y - f.Top, i.Width, i.Height), GraphicsUnit.Pixel);
            i.Save(Path.Combine(carpeta, nombre + ".png")); File.AppendAllText(Path.Combine(carpeta, "medidas.txt"), $"{nombre}: pasillo={f.pasillo.Height / S:0} baja={(f.cuerpo.AutoScrollMinSize.Height > 0 ? "si" : "no")}\r\n");
        }
        File.Delete(Path.Combine(carpeta, "medidas.txt")); var listo = De(Program.Mod.Ready, probada, ours); Program.Situation Nada(Program.Build? g) => De(Program.Mod.Missing, g, Program.Loader.None);
        Foto("01-sin-instalar", Nada(probada), f.SinInstalar); Foto("01b-sin-instalar-sin-probar", Nada(null), f.SinInstalar); f.Poner(""); Foto("02-juego-no-encontrado", null, () => f.NoEncontrado(false)); f.Poner(@"C:\Users\Ana\Descargas"); Foto("02b-carpeta-equivocada", null, () => f.NoEncontrado(true)); f.Poner(root);
        Foto("03-instalando", Nada(probada), () => f.Instalando(1)); Foto("04-listo", listo, f.Listo); Foto("04b-listo-sin-probar", De(Program.Mod.Ready, null, ours), f.Listo); Foto("04c-listo-jugando", listo, f.Listo, true);
        Foto("05-actualizar", De(Program.Mod.Old, probada, ours, v: "0.3.0"), f.Actualizar); Foto("06-desactivado", De(Program.Mod.Off, probada, Program.Loader.Others), f.Desactivado); Foto("07-juego-abierto", Nada(probada), () => f.JuegoAbierto("instalación"), true); f.sit = De(Program.Mod.Old, probada, ours, v: "0.3.0"); Foto("07b-jugando-sin-actualizar", f.sit, f.EnMarcha, true); f.sit = De(Program.Mod.Off, probada, ours); Foto("07c-jugando-sin-el-mod", f.sit, f.EnMarcha, true);
        Foto("08-sin-probar", Nada(null), f.SinProbar);
        Foto("09-otro-cargador", De(Program.Mod.Missing, probada, Program.Loader.Foreign, r: otro), () => f.Impide(otro)); var fuera = new Refusal(Why.OtherFolder, "", @"..\..\MisMods"); Foto("09b-otra-carpeta", De(Program.Mod.Missing, probada, Program.Loader.Others, r: fuera), () => f.Impide(fuera));
        Foto("10-bloqueado", listo, () => f.Bloqueado(new(Why.Locked, "", Path.Combine(bin, Program.ModList)), () => { })); Foto("10b-a-medias", listo, () => f.AMedias(new(Why.Stuck, "", root + @"\Respaldos-ETBLAN\20261222-155730-a41c09", [@"ue4ss\UE4SS.dll", Program.ModList]), () => { }));
        Foto("10c-no-termino", listo, () => f.NoTermino("Access to the path '" + bin + @"\dwmapi.dll' is denied.", "Windows no nos dejó cambiar un archivo. El juego quedó como estaba.", () => { })); Foto("10d-sin-permiso", listo, () => f.NoTermino("Access to the path '" + root + @"\Respaldos-ETBLAN' is denied.", null, () => { }));
        Foto("10e-sin-comprobar", listo, () => f.SinComprobar(new Refusal(Why.Locked, "", Path.Combine(bin, @"ue4ss\UE4SS.dll")), "El mod se instaló")); f.vieja = false; f.ultimoError = null; Foto("11c-reparar", De(Program.Mod.Broken, probada, ours, false, null, null, Program.ModList), () => f.FaltaArchivo([]));
        Foto("11-falta-archivo", De(Program.Mod.Broken, probada, ours, true, null, null, @"ue4ss\UE4SS.dll"), () => f.FaltaArchivo([@"ue4ss\UE4SS.dll"])); Foto("11b-falta-con-otros", De(Program.Mod.Broken, probada, Program.Loader.Others, true, null, null, @"ue4ss\UE4SS.dll"), () => f.FaltaArchivo([@"ue4ss\UE4SS.dll"]));
        Foto("12a-desinstalar", listo, f.Confirmar); Foto("12a2-desinstalar-otros-mods", De(Program.Mod.Ready, probada, Program.Loader.Others), f.Confirmar); Foto("12a3-desinstalar-con-duda", De(Program.Mod.Ready, probada, Program.Loader.Unknown), f.Confirmar);
        var copia = root + @"\Respaldos-ETBLAN\20261222-155730-a41c09"; Foto("12b-desinstalado", Nada(probada), () => f.Desinstalado(copia, true, false, ours)); Foto("12b2-desinstalado-otros-mods", Nada(probada), () => f.Desinstalado(copia, false, false, Program.Loader.Others));
        f.redesDemo = [new(0, "Tu misma casa", "Conectado al mismo router. Este PC, por cable", "192.168.1.20:7777", true), new(1, "Tu red de ZeroTier", "Si los dos están en la misma red de ZeroTier", "10.147.20.5:7777", true), new(2, "Tu red de Tailscale", "Si los dos están en la misma red de Tailscale", "100.101.102.103:7777", true)];
        Foto("13-mi-direccion", listo, () => f.MiDireccion()); f.redesDemo = []; Foto("13b-sin-red", listo, () => f.MiDireccion()); Foto("13c-no-entra", listo, f.NoEntra); Foto("14-detalles", listo, f.Detalles);
    }
}

// Casilla de la única pregunta que hace el instalador. Hereda de la de Windows para que el teclado y el lector de pantalla la entiendan.
sealed class Casilla : CheckBox
{
    public Casilla(string texto) { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); Text = texto; UseMnemonic = false; Cursor = Cursors.Hand; BackColor = Paleta.Papel; AutoSize = false; }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(BackColor); g.SmoothingMode = SmoothingMode.AntiAlias; int d = E(24), y = (Height - d) / 2, x = E(1); var f = Medida.Texto(16, true);
        using (var c = Pasillo.Redondo(new(x, y, d, d), E(3))) { using var b = new SolidBrush(Checked ? Paleta.BotonFondo : Paleta.PapelClaro); using var p = new Pen(Paleta.Tinta, 2 * S); g.FillPath(b, c); g.DrawPath(p, c); }
        if (Checked) Icono.Pintar(g, "ok", new(x + E(2), y + E(2), E(20), E(20)), Paleta.BotonTexto, 3);
        var tx = x + d + E(12); Escribir(g, Text, f, Paleta.Tinta, tx, 0, Height); if (Focused && (Ventana.Teclado || ShowFocusCues)) { using var p = new Pen(Paleta.Tinta, 2 * S); g.DrawRectangle(p, tx - E(5), E(6), Math.Min(Width - tx, Ancho(Text, f) + E(10)), Height - E(12)); }
    }
}
