using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using IO = System.IO;
using WF = System.Windows.Forms;

// El instalador se escribió para .NET 9 y se compila para .NET Framework 4.8, que ya viene con Windows 10 y 11: así es un solo .exe de 8 MB.
// Aquí está lo que a 4.8 le falta o hace de otra manera. Estas clases se llaman igual que las de .NET y, por estar en EtbLan, son las que
// usa el resto del programa: el código de los demás archivos no se entera. Si al añadir algo el compilador dice que «File» o «Path» no
// tiene un método, se añade aquí, y no se llama a System.IO desde fuera: se perderían las rutas largas y las rutas mal escritas.
namespace EtbLan;

// Las rutas de .NET Framework lanzan ArgumentException con caracteres como " < > |. Lo que se pega en la casilla puede traerlos, y
// tienen que acabar en «Esa no es la carpeta», no en un cuadro de error. Estas se portan como las de .NET 9: solo juntan texto.
static class Path
{
    public const char DirectorySeparatorChar = '\\';
    static bool Barra(char c) => c is '\\' or '/';
    public static bool IsPathRooted(string p) => p.Length > 0 && Barra(p[0]) || p.Length > 1 && p[1] == ':' && (p[0] | 32) is >= 'a' and <= 'z';
    public static string Combine(params string[] partes)
    {
        var r = "";
        foreach (var p in partes) r = p == "" ? r : r == "" || IsPathRooted(p) ? p : Barra(r[r.Length - 1]) || Barra(p[0]) ? r + p : r + '\\' + p;
        return r;
    }
    public static string GetFullPath(string p)
    {
        try { return IO.Path.GetFullPath(p); }
        catch (Exception e) when (p.Trim() != "" && !p.Contains("\0") && e is ArgumentException or NotSupportedException or PathTooLongException) // esta última: un tramo de más de 255 letras
        {
            var b = new StringBuilder(32768); var n = GetFullPathName(p, b.Capacity, b, IntPtr.Zero); if (n == 0 || n >= b.Capacity) throw; return b.ToString();
        }
    }
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetFullPathNameW")] static extern int GetFullPathName(string p, int sitio, StringBuilder r, IntPtr nada);
    // Cuántas letras ocupa la raíz: C:\ o \\equipo\carpeta, con \\?\ delante o sin él.
    static int Raiz(string p)
    {
        int i = 0; var largo = p.Length > 3 && Barra(p[0]) && Barra(p[1]) && p[2] is '?' or '.' && Barra(p[3]); if (largo) i = 4;
        var unc = largo ? string.Compare(p, 4, "UNC\\", 0, 4, StringComparison.OrdinalIgnoreCase) == 0 : p.Length > 1 && Barra(p[0]) && Barra(p[1]);
        if (unc) { i = largo ? 8 : 2; for (var n = 2; i < p.Length && (!Barra(p[i]) || --n > 0); i++) ; return i; }
        if (p.Length > i + 1 && p[i + 1] == ':') return p.Length > i + 2 && Barra(p[i + 2]) ? i + 3 : i + 2;
        return i == 0 && p.Length > 0 && Barra(p[0]) ? 1 : i;
    }
    public static string? GetDirectoryName(string p)
    {
        int r = Raiz(p), i = p.Length; if (i <= r) return null;
        while (i > r && !Barra(p[--i])) ; while (i > r && Barra(p[i - 1])) i--;
        return p.Substring(0, i).Replace('/', '\\');
    }
    public static string GetFileName(string p) => p.Substring(Math.Max(Raiz(p), p.LastIndexOfAny(['\\', '/']) + 1));
    public static string GetTempPath() => IO.Path.GetTempPath();
    public static string TrimEndingDirectorySeparator(string p) => p.Length > 1 && Barra(p[p.Length - 1]) && Raiz(p) < p.Length ? p.Substring(0, p.Length - 1) : p;
    // Solo para lo que está dentro de la carpeta, que es para lo único que se usa.
    public static string GetRelativePath(string carpeta, string p)
    {
        var c = TrimEndingDirectorySeparator(GetFullPath(carpeta)) + '\\'; var f = GetFullPath(p);
        return f.StartsWith(c, StringComparison.OrdinalIgnoreCase) ? f.Substring(c.Length) : throw new ArgumentException("No está dentro de " + carpeta + ": " + p);
    }
    // .NET Framework solo pasa de 260 letras si el PC lo tiene activado, y casi ninguno lo tiene. .NET 9 pone delante \\?\ cuando hace falta;
    // esto también. (Las carpetas fallan ya con 248.) Las rutas cortas quedan como están.
    public static string Larga(string p)
    {
        if (p.Length < 240 || p.StartsWith(@"\\?\", StringComparison.Ordinal) || p.StartsWith(@"\\.\", StringComparison.Ordinal)) return p;
        var f = GetFullPath(p); return f.StartsWith(@"\\", StringComparison.Ordinal) ? @"\\?\UNC\" + f.Substring(2) : @"\\?\" + f;
    }
}

static class File
{
    static string L(string p) => Path.Larga(p);
    public static bool Exists(string p) => IO.File.Exists(L(p));
    public static void Delete(string p) => IO.File.Delete(L(p));
    public static string ReadAllText(string p) => IO.File.ReadAllText(L(p));
    public static string[] ReadAllLines(string p) => IO.File.ReadAllLines(L(p));
    public static byte[] ReadAllBytes(string p) => IO.File.ReadAllBytes(L(p));
    public static void WriteAllText(string p, string t) => IO.File.WriteAllText(L(p), t);
    public static void WriteAllText(string p, string t, Encoding e) => IO.File.WriteAllText(L(p), t, e);
    public static void WriteAllLines(string p, IEnumerable<string> t) => IO.File.WriteAllLines(L(p), t);
    public static void WriteAllBytes(string p, byte[] b) => IO.File.WriteAllBytes(L(p), b);
    public static void AppendAllText(string p, string t) => IO.File.AppendAllText(L(p), t);
    public static FileAttributes GetAttributes(string p) => IO.File.GetAttributes(L(p));
    public static void SetAttributes(string p, FileAttributes a) => IO.File.SetAttributes(L(p), a);
    public static void SetCreationTime(string p, DateTime t) => IO.File.SetCreationTime(L(p), t);
    public static DateTime GetLastWriteTimeUtc(string p) => IO.File.GetLastWriteTimeUtc(L(p));
    // Con un nombre imposible 4.8 lanza otra excepción (o contesta por el primer archivo de la carpeta, si es «*»). Como .NET 9: 1601 si no existe, IOException si no vale.
    public static DateTime GetCreationTimeUtc(string p) => p.Contains("\0") ? throw new ArgumentException("Un nombre no puede llevar un carácter nulo.") : GetFileAttributesEx(L(p), 0, out var d) ? DateTime.FromFileTimeUtc(d.Creado) : Marshal.GetLastWin32Error() is 2 or 3 or 21 ? DateTime.FromFileTimeUtc(0) : throw new IOException("Windows no puede mirar " + p);
    [StructLayout(LayoutKind.Sequential, Pack = 4)] struct Datos { public int Atributos; public long Creado, Leido, Escrito; public int TamañoAlto, TamañoBajo; }
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "GetFileAttributesExW")] static extern bool GetFileAttributesEx(string p, int que, out Datos d);
}

sealed class FileStream(string p, FileMode modo, FileAccess acceso, FileShare otros) : IO.FileStream(Path.Larga(p), modo, acceso, otros);

sealed class EnumerationOptions { public bool RecurseSubdirectories; public FileAttributes AttributesToSkip = FileAttributes.Hidden | FileAttributes.System; }

static class Directory
{
    static string L(string p) => Path.Larga(p);
    public static bool Exists(string p) => IO.Directory.Exists(L(p));
    public static void CreateDirectory(string p) => IO.Directory.CreateDirectory(L(p));
    public static void Delete(string p, bool todo = false) => IO.Directory.Delete(L(p), todo);
    public static void Move(string a, string b) => IO.Directory.Move(L(a), L(b));
    public static IEnumerable<string> EnumerateFiles(string p, string patron) => Recorrer(p, patron, false, false, 0, true, false);
    public static IEnumerable<string> EnumerateFiles(string p, string patron, SearchOption o) => Recorrer(p, patron, o == SearchOption.AllDirectories, false, 0, true, false);
    public static IEnumerable<string> EnumerateFiles(string p, string patron, EnumerationOptions o) => Recorrer(p, patron, o.RecurseSubdirectories, true, o.AttributesToSkip, true, false);
    public static IEnumerable<string> EnumerateDirectories(string p) => Recorrer(p, "*", false, false, 0, false, true);
    public static IEnumerable<string> EnumerateDirectories(string p, string patron, EnumerationOptions o) => Recorrer(p, patron, o.RecurseSubdirectories, true, o.AttributesToSkip, false, true);
    public static IEnumerable<string> EnumerateFileSystemEntries(string p) => Recorrer(p, "*", false, false, 0, true, true);
    // En el orden de .NET 9 (cada carpeta entera antes de bajar a las suyas): así el historial de los respaldos sale igual. El patrón lo compara esto
    // y no Windows, para el que «crash_*.dmp» también es «crash_1.dmp.viejo». callar: con EnumerationOptions, la carpeta que no se deja abrir se salta.
    static IEnumerable<string> Recorrer(string raiz, string patron, bool dentro, bool callar, FileAttributes salta, bool archivos, bool carpetas)
    {
        var es = new Regex("^" + Regex.Escape(patron).Replace(@"\*", ".*").Replace(@"\?", ".") + "$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline);
        var faltan = new Queue<string>(); faltan.Enqueue(raiz);
        while (faltan.Count > 0)
        {
            var c = faltan.Dequeue(); FileSystemInfo[] hay;
            try { hay = new DirectoryInfo(L(c)).GetFileSystemInfos(); } catch (UnauthorizedAccessException) when (callar) { continue; }
            foreach (var x in hay)
            {
                if ((x.Attributes & salta) != 0) continue; var p = Path.Combine(c, x.Name); var carpeta = x is DirectoryInfo;
                if (carpeta && dentro) faltan.Enqueue(p); if ((carpeta ? carpetas : archivos) && es.IsMatch(x.Name)) yield return p;
            }
        }
    }
}

static class Environment
{
    public static OperatingSystem OSVersion => System.Environment.OSVersion; // dice la versión de verdad porque app.manifest declara Windows 10
    [DllImport("kernel32.dll")] static extern ulong GetTickCount64();
    public static long TickCount64 => (long)GetTickCount64();
}
static class Convert { public static string ToHexString(byte[] b) => BitConverter.ToString(b).Replace("-", ""); }
static class SHA256 // la de Windows (CNG), como en .NET 9: SHA256.Create() de 4.8 es varias veces más lenta con los 90 MB del juego
{
    public static byte[] HashData(byte[] b) { using var h = new SHA256Cng(); return h.ComputeHash(b); }
    public static byte[] HashData(Stream s) { using var h = new SHA256Cng(); return h.ComputeHash(s); }
}

static class Compat
{
    // Encoding.Latin1 y Math.Clamp no se pueden añadir a su clase: es lo único que en los demás archivos se llama de otra manera.
    public static readonly Encoding Latin1 = Encoding.GetEncoding(28591, new EncoderReplacementFallback("?"), new DecoderReplacementFallback("?"));
    public static int Clamp(int v, int min, int max) => Math.Max(min, Math.Min(max, v));
    public static float Clamp(float v, float min, float max) => Math.Max(min, Math.Min(max, v));
    public static double Clamp(double v, double min, double max) => Math.Max(min, Math.Min(max, v));

    public static bool EndsWith(this string s, char c) => s.Length > 0 && s[s.Length - 1] == c;
    public static bool Contains(this string s, string t, StringComparison como) => s.IndexOf(t, como) >= 0;
    public static string[] Split(this string s, char c, StringSplitOptions o) => s.Split([c], o);
    public static IEnumerable<string> Order(this IEnumerable<string> s, IComparer<string>? como = null) => s.OrderBy(x => x, como);
    public static IEnumerable<T[]> Chunk<T>(this IReadOnlyList<T> l, int de) => Enumerable.Range(0, (l.Count + de - 1) / de).Select(i => l.Skip(i * de).Take(de).ToArray());
    public static Match? LastOrDefault(this MatchCollection m) => m.Count > 0 ? m[m.Count - 1] : null;
    public static V? GetValueOrDefault<K, V>(this Dictionary<K, V> d, K k) => d.TryGetValue(k, out var v) ? v : default;
    public static void Deconstruct<K, V>(this KeyValuePair<K, V> p, out K k, out V v) { k = p.Key; v = p.Value; }
    public static void Write(this Stream s, byte[] b) => s.Write(b, 0, b.Length);
    public static void ReadExactly(this Stream s, byte[] b) { for (int i = 0, n; i < b.Length; i += n) if ((n = s.Read(b, i, b.Length - i)) == 0) throw new EndOfStreamException(); }
}

// --- la ventana

static class ApplicationConfiguration // la escala por monitor va en app.manifest
{
    public static void Initialize() { Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false); }
}
// Medir sin decir dónde se va a dibujar pasa por alto NoPadding en 4.8: cada palabra mide de más y todo se descoloca. Con un Graphics, no.
static class TextRenderer
{
    static readonly Graphics pantalla = Graphics.FromHwnd(IntPtr.Zero);
    public static Size MeasureText(string t, Font f, Size cabe, TextFormatFlags como) => WF.TextRenderer.MeasureText(pantalla, t, f, cabe, como);
    public static void DrawText(Graphics g, string t, Font f, Rectangle r, Color c, TextFormatFlags como) => WF.TextRenderer.DrawText(g, t, f, r, c, como);
}
static class SystemInformation
{
    public static bool HighContrast => WF.SystemInformation.HighContrast;
    // La de 4.8 contesta sin mirar la escala que se le pide, salvo que haya un .exe.config al lado.
    public static int GetVerticalScrollBarWidthForDpi(int escala) => GetSystemMetricsForDpi(2, escala);
    [DllImport("user32.dll")] static extern int GetSystemMetricsForDpi(int cual, int escala);
}

sealed class DpiChangedEventArgs(int nueva, Rectangle sugerido) : EventArgs { public int DeviceDpiNew => nueva; public Rectangle SuggestedRectangle => sugerido; }
// Sin un .exe.config al lado, las ventanas de 4.8 no atienden al cambio de escala (al pasar a otra pantalla) y dan la escala y los bordes de la
// pantalla principal. Esto hace lo que hace Form en .NET 9.
class Form : WF.Form
{
    [StructLayout(LayoutKind.Sequential)] struct Marco { public int Izquierda, Arriba, Derecha, Abajo; }
    [DllImport("user32.dll")] static extern int GetDpiForWindow(IntPtr h);
    [DllImport("user32.dll")] static extern int GetDpiForSystem();
    [DllImport("user32.dll")] static extern bool AdjustWindowRectExForDpi(ref Marco r, int estilo, bool menu, int extra, int escala);
    public new int DeviceDpi => IsHandleCreated ? GetDpiForWindow(Handle) : GetDpiForSystem();
    protected new Size SizeFromClientSize(Size dentro)
    {
        var r = new Marco { Derecha = dentro.Width, Abajo = dentro.Height }; var c = CreateParams;
        AdjustWindowRectExForDpi(ref r, c.Style, false, c.ExStyle, DeviceDpi); return new(r.Derecha - r.Izquierda, r.Abajo - r.Arriba);
    }
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr tras, int x, int y, int ancho, int alto, uint como);
    // El mínimo es el de la escala anterior y no dejaría encoger la ventana: quien hereda pone el suyo después. 0x14: ni la activa ni la sube.
    protected virtual void OnDpiChanged(DpiChangedEventArgs e) { MinimumSize = Size.Empty; var r = e.SuggestedRectangle; SetWindowPos(Handle, IntPtr.Zero, r.X, r.Y, r.Width, r.Height, 0x14); }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg != 0x02E0) { base.WndProc(ref m); return; }
        DefWndProc(ref m); var r = Marshal.PtrToStructure<Marco>(m.LParam); OnDpiChanged(new((int)((long)m.WParam & 0xFFFF), Rectangle.FromLTRB(r.Izquierda, r.Arriba, r.Derecha, r.Abajo))); m.Result = IntPtr.Zero;
    }
}

sealed class TextBox : WF.TextBox
{
    // La pista gris de una casilla vacía. Se le da a Windows, que así la lee en voz alta, y se pinta encima como .NET 9: la de Windows sale más oscura y movida.
    public string PlaceholderText = "";
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, string l);
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); SendMessage(Handle, 0x1501, IntPtr.Zero, PlaceholderText); }
    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m); if (m.Msg != 0x000F || Focused || TextLength > 0) return; // 0x000F: WM_PAINT
        using var g = Graphics.FromHwnd(Handle); g.Clear(BackColor); var r = ClientRectangle; r.Offset(1, 1);
        TextRenderer.DrawText(g, PlaceholderText, Font, r, SystemColors.GrayText, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
    }
}

// El selector de carpetas de Windows. El que trae 4.8 es el árbol pequeño de Windows XP.
sealed class FolderBrowserDialog : CommonDialog
{
    public string Description = "", InitialDirectory = "", SelectedPath = ""; public bool UseDescriptionForTitle;
    public override void Reset() => Description = InitialDirectory = SelectedPath = "";
    protected override bool RunDialog(IntPtr ventana)
    {
        var d = (IFileOpenDialog)new Dialogo();
        try
        {
            if (UseDescriptionForTitle) d.SetTitle(Description); d.SetOptions(0x20 | 0x40 | 0x1000); // PICKFOLDERS, FORCEFILESYSTEM, FILEMUSTEXIST
            var tipo = typeof(IShellItem).GUID; if (InitialDirectory != "" && SHCreateItemFromParsingName(InitialDirectory, IntPtr.Zero, ref tipo, out var desde) == 0 && desde != null) { d.SetDefaultFolder(desde); d.SetFolder(desde); }
            var r = d.Show(ventana); if (r == unchecked((int)0x800704C7)) return false; Marshal.ThrowExceptionForHR(r); // 0x800704C7: se canceló
            d.GetResult(out var elegida); elegida.GetDisplayName(0x80058000, out var ruta); SelectedPath = ruta; return true;
        }
        finally { Marshal.FinalReleaseComObject(d); }
    }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHCreateItemFromParsingName(string ruta, IntPtr nada, ref Guid tipo, out IShellItem? sitio);
    [ComImport, Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7")] class Dialogo { }
    [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItem { void BindToHandler(); void GetParent(); void GetDisplayName(uint forma, [MarshalAs(UnmanagedType.LPWStr)] out string nombre); }
    // El orden es el de Windows. Los métodos que no se usan solo guardan el sitio y no se pueden llamar: no llevan sus parámetros.
    [ComImport, Guid("D57C7288-D4AD-4768-BE02-9D969532D960"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IFileOpenDialog
    {
        [PreserveSig] int Show(IntPtr ventana);
        void SetFileTypes(); void SetFileTypeIndex(); void GetFileTypeIndex(); void Advise(); void Unadvise(); void SetOptions(uint opciones); void GetOptions();
        void SetDefaultFolder(IShellItem sitio); void SetFolder(IShellItem sitio); void GetFolder(); void GetCurrentSelection(); void SetFileName(); void GetFileName();
        void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string titulo); void SetOkButtonLabel(); void SetFileNameLabel(); void GetResult(out IShellItem elegida);
    }
}
