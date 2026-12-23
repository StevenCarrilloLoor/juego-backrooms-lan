using System.Diagnostics;
using System.IO.Compression;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace EtbLan;

static class Program
{
    public const string Version = "0.3.1"; // la misma que VERSION en ETBLAN\Scripts\main.lua: lo comprueba --self-test
    // Builds del juego en las que se probó el mod (SHA-256 de Backrooms-Win64-Shipping.exe). En otra build se avisa y decide
    // la persona; desactivar y desinstalar funcionan siempre, porque es justo lo que hace falta cuando el juego se actualiza.
    // WithMod: la versión del mod con la que se probó, si no fue la de ahora.
    public sealed record Build(string Version, string Detail, string? WithMod = null);
    public static readonly Dictionary<string, Build> TestedBuilds = new(StringComparer.OrdinalIgnoreCase)
    {
        ["6637BE8BE5A6C71C2CDEB60D5733DF2230E7C46F768D93229BBAD385158EBA5B"] = new("1.6.0", "5424, build de Steam 27108562"),
        ["85D1479079A7556189B660066E25A85478BE44D9753D5B63F7D0C8667DCFB17B"] = new("1.4.0", "4051, build de Steam 24997718", "0.3.0"),
    };
    public const string RelativeBin = @"EscapeTheBackrooms\Binaries\Win64";
    public const string ModList = @"ue4ss\Mods\mods.txt";
    public const string ModFolder = @"ue4ss\Mods\ETBLAN\";
    // Lo que puso este instalador fuera de la carpeta del mod. Sin esta lista no se sabría si el cargador ya era de la persona.
    public const string Record = @"ue4ss\ETBLAN-instalado.txt";
    const string Proxy = "dwmapi.dll", Core = @"ue4ss\UE4SS.dll", Settings = @"ue4ss\UE4SS-settings.ini";
    [STAThread]
    static int Main(string[] args)
    {
        try
        {
            if (args.Length > 0)
            {
                if (args[0] == "--self-test") { SelfTest(args.Length == 2 ? args[1] : null); return 0; }
                if (args[0] == "--captura" && args.Length is 2 or 3) { ApplicationConfiguration.Initialize(); Ventana.Capturar(args[1], args.Length == 3 ? args[2] : "100"); return 0; }
                if (args[0] == "--estado" && args.Length == 3) { File.WriteAllText(args[2], Describe(Inspect(args[1]))); return 0; }
                // Abre la ventana con otra carpeta, sin buscar el juego: es como se prueba sin tocar el de verdad.
                if (args[0] == "--carpeta" && args.Length == 2) { ApplicationConfiguration.Initialize(); Application.Run(new Ventana(args[1])); return 0; }
                if (args[0] == "--install" && args.Length == 2) { Install(args[1]); return 0; }
                if (args[0] == "--install" && args.Length == 3 && args[2] == "--aunque-no-probada") { Install(args[1], true); return 0; }
                if (args[0] == "--disable" && args.Length == 2) { Disable(args[1]); return 0; }
                if (args[0] == "--uninstall" && args.Length == 2) { Uninstall(args[1]); return 0; }
                if (args[0] == "--uninstall" && args.Length == 3 && args[2] == "--con-cargador") { Uninstall(args[1], true); return 0; }
                throw new Exception("Argumentos no reconocidos.");
            }
            ApplicationConfiguration.Initialize(); Application.Run(new Ventana()); return 0;
        }
        catch (Exception ex)
        {
            if (args.Length == 0) MessageBox.Show(ex.Message, "Escape LAN", MessageBoxButtons.OK, MessageBoxIcon.Error);
            else Console.Error.WriteLine(ex.ToString());
            return 1;
        }
    }
    public static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
    public static bool GameOpen() { var all = Process.GetProcessesByName("Backrooms-Win64-Shipping"); foreach (var p in all) p.Dispose(); return all.Length != 0; }
    public static void Closed()
    {
        if (GameOpen()) throw new Refusal(Why.GameOpen, "Cierra Escape the Backrooms y vuelve a pulsar el botón. No se ha cambiado nada.");
    }
    // La ruta tal como la pega la gente: con comillas («Copiar como ruta de acceso»), espacios o una barra al final. También vale una
    // carpeta de dentro del juego (hay dos EscapeTheBackrooms, una en otra) o la que lo contiene: se corrige sola.
    public static string Root(string typed)
    {
        typed = typed.Trim().Trim('"').Trim();
        try
        {
            if (typed != "")
            {
                var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(typed)); var game = Path.Combine(RelativeBin, "Backrooms-Win64-Shipping.exe");
                for (var up = full; up != null; up = Path.GetDirectoryName(up)) if (File.Exists(Path.Combine(up, game))) return Path.TrimEndingDirectorySeparator(up);
                return File.Exists(Path.Combine(full, "EscapeTheBackrooms", game)) ? Path.Combine(full, "EscapeTheBackrooms") : full;
            }
        }
        catch (Exception) { }
        throw new Refusal(Why.Folder, typed == "" ? "Elige primero la carpeta del juego. No se ha cambiado nada." : WrongFolder);
    }
    const string WrongFolder = "Esa no es la carpeta del juego. Debe ser la que contiene Backrooms.exe, normalmente\r\n...\\steamapps\\common\\EscapeTheBackrooms\r\n\r\nPara encontrarla: en Steam, clic derecho en Escape the Backrooms > Administrar > Explorar archivos locales (o Ver archivos locales). No se ha cambiado nada.";
    // Solo comprueba que la carpeta sea la del juego; de la build se encarga TestedBuild.
    public static string Bin(string root)
    {
        if (!File.Exists(Path.Combine(root, RelativeBin, "Backrooms-Win64-Shipping.exe"))) throw new Refusal(Why.Folder, WrongFolder);
        return Path.Combine(root, RelativeBin);
    }
    // La huella se recuerda mientras el archivo no cambie: la ventana la pide a menudo y son 90 MB.
    static (string Key, string Hash) lastBuild;
    public static Build? TestedBuild(string bin)
    {
        var exe = new FileInfo(Path.Larga(Path.Combine(bin, "Backrooms-Win64-Shipping.exe"))); var key = exe.FullName + "|" + exe.Length + "|" + exe.LastWriteTimeUtc.Ticks;
        var last = lastBuild; if (last.Key != key) { using var s = exe.OpenRead(); lastBuild = last = (key, Convert.ToHexString(SHA256.HashData(s))); }
        return TestedBuilds.GetValueOrDefault(last.Hash);
    }
    static readonly Lazy<Dictionary<string, byte[]>> package = new(ReadPayload);
    public static Dictionary<string, byte[]> Payload() => new(package.Value, StringComparer.OrdinalIgnoreCase); // copia: quien la pide quita y pone
    static Dictionary<string, byte[]> ReadPayload()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("ETBLAN.Payload.zip")!;
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
        var files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        foreach (var e in zip.Entries)
        {
            var name = e.FullName.Replace('/', '\\');
            if (name.EndsWith('\\')) continue; // carpetas: Compress-Archive las escribe con / o con \\ según la versión de PowerShell
            if (Path.IsPathRooted(name) || name.Split('\\').Any(x => x == ".." || x == ".") || name.Contains(':'))
                throw new Exception("El paquete contiene una ruta no válida.");
            using var input = e.Open(); using var output = new MemoryStream(); input.CopyTo(output);
            files.Add(name, output.ToArray());
        }
        return files;
    }
    // mods.txt se edita sin tocar nada más: Latin1 devuelve cada byte tal cual, así que un archivo ANSI o UTF-8 conserva sus tildes.
    static (Encoding Encoding, int Bom, string Text) Decode(byte[] raw)
    {
        var (enc, bom) = raw switch
        {
            [0xFF, 0xFE, ..] => (Encoding.Unicode, 2), [0xFE, 0xFF, ..] => (Encoding.BigEndianUnicode, 2),
            [0xEF, 0xBB, 0xBF, ..] => (Compat.Latin1, 3), _ => (Compat.Latin1, 0),
        };
        return (enc, bom, enc.GetString(raw, bom, raw.Length - bom));
    }
    static readonly Regex Entry = new(@"^[ \t]*ETBLAN[ \t]*:[^\r\n]*(\r?\n)?", RegexOptions.IgnoreCase | RegexOptions.Multiline);
    // true / false = línea «ETBLAN : 1 / 0»; null = quitarla. Quitarla después de añadirla devuelve los mismos bytes del principio.
    public static byte[] SetEnabled(byte[]? old, bool? enabled)
    {
        old ??= []; var (enc, bom, text) = Decode(old);
        if (!enc.GetBytes(text).SequenceEqual(old.Skip(bom)) || bom != 2 && text.Contains('\0'))
            return enabled == null ? old : throw new Refusal(Why.List, "Tu lista de mods (" + ModList + ") no es un archivo de texto normal. Ábrela con el Bloc de notas, guárdala con la codificación UTF-8 y vuelve a pulsar el botón. No se ha cambiado nada.");
        var eol = text.Contains('\n') && !text.Contains("\r\n") ? "\n" : "\r\n";
        if (enabled is bool on)
        {
            var line = "ETBLAN : " + (on ? "1" : "0"); var first = true;
            if (Entry.IsMatch(text)) text = Entry.Replace(text, m => { var keep = first; first = false; return keep ? line + m.Groups[1].Value : ""; });
            else text += text == "" || text.EndsWith('\n') ? line + eol : eol + line;
        }
        else
            for (var m = Entry.Match(text); m.Success; m = Entry.Match(text))
            {
                var start = m.Index;
                if (!m.Groups[1].Success && start > 0) start -= start > 1 && text[start - 2] == '\r' ? 2 : 1; // era la última, sin salto al final
                text = text.Remove(start, m.Index + m.Length - start);
            }
        return [.. old.Take(bom), .. enc.GetBytes(text)];
    }
    // Todo archivo del juego se lee por aquí: si otro programa lo tiene cerrado incluso para leer, se dice cuál es en vez del mensaje de Windows.
    static byte[] Bytes(string file)
    {
        try { using var s = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); var b = new byte[s.Length]; s.ReadExactly(b); return b; }
        catch (Exception e) when (e is IOException and not (FileNotFoundException or DirectoryNotFoundException) or UnauthorizedAccessException) { throw Locked(file, e); }
    }
    static Refusal Locked(string file, Exception? e = null) => new(Why.Locked, "No se puede usar este archivo:\r\n" + file + "\r\n\r\nEstá abierto en otro programa o marcado como «Solo lectura» (clic derecho > Propiedades). Ciérralo o quítale «Solo lectura» y vuelve a intentarlo. No se ha cambiado nada.", file, null, e);
    static bool Same(string file, byte[] content) => File.Exists(file) && Hash(Bytes(file)) == Hash(content);
    static bool IsLink(string dir) => Directory.Exists(dir) && File.GetAttributes(dir).HasFlag(FileAttributes.ReparsePoint);
    static bool Installed(string bin) => Directory.Exists(Path.Combine(bin, ModFolder))
        || File.Exists(Path.Combine(bin, ModList)) && Entry.IsMatch(Decode(Bytes(Path.Combine(bin, ModList))).Text);
    // Valor de una opción de UE4SS-settings.ini que manda los mods a otro sitio; null si no se usa.
    static string? Setting(string bin, string pattern)
    {
        var ini = Path.Combine(bin, Settings); if (!File.Exists(ini)) return null;
        var m = Regex.Match(Decode(Bytes(ini)).Text, @"^[ \t]*" + pattern + @"[ \t]*=[ \t]*([^\s;][^\r\n]*)", RegexOptions.IgnoreCase | RegexOptions.Multiline);
        return m.Success ? m.Groups[1].Value.Trim() : null;
    }
    // La carpeta o la lista de mods que UE4SS usa en lugar de ue4ss\Mods, si es otra; con ella, este mod no se cargaría.
    static string? Elsewhere(string bin)
    {
        var folder = Setting(bin, "ModsFolderPath"); var usual = Path.GetFullPath(Path.Combine(bin, @"ue4ss\Mods"));
        if (folder != null) try { if (new[] { bin, Path.Combine(bin, "ue4ss") }.Any(b => Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.Combine(b, folder))).Equals(usual, StringComparison.OrdinalIgnoreCase))) folder = null; } catch (ArgumentException) { }
        return folder ?? Setting(bin, "ControllingModsTxt");
    }
    // Un UE4SS colocado de otra manera: junto al ejecutable, o en la carpeta que diga override.txt.
    static string? ForeignLayout(string bin) => new[] { "UE4SS.dll", "override.txt" }.FirstOrDefault(n => File.Exists(Path.Combine(bin, n)));
    // Archivos que puso el instalador: los de su lista y, si la instalación es de la 0.3.0 (que no la hacía), lo que cuentan sus respaldos.
    static HashSet<string> Created(string root, string bin)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase); var record = Path.Combine(bin, Record);
        if (File.Exists(record)) { set.UnionWith(Decode(Bytes(record)).Text.Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l != "" && l[0] != ';')); return set; }
        var backups = Path.Combine(root, "Respaldos-ETBLAN"); if (!Directory.Exists(backups)) return set;
        foreach (var dir in Directory.EnumerateDirectories(backups).Order(StringComparer.Ordinal))
        {
            var log = Path.Combine(dir, "OPERACION.txt"); if (!File.Exists(log)) continue;
            var lines = File.ReadAllLines(log);
            // Desde la 0.3.1 solo vale la lista: si ya no está, alguien quitó el mod a mano y lo que haya ahora lo puso otro.
            if (lines.Any(l => l.StartsWith(Record + " ", StringComparison.OrdinalIgnoreCase))) return [];
            foreach (var line in lines)
                try
                {
                    if (line.LastIndexOf(" SHA256=") is var i and > 0 && !File.Exists(Path.Combine(dir, line[..i]))
                        && File.GetCreationTimeUtc(Path.Combine(bin, line[..i])) <= File.GetLastWriteTimeUtc(log).AddMinutes(1)) set.Add(line[..i]);
                }
                catch (Exception e) when (e is IOException or ArgumentException or UnauthorizedAccessException or NotSupportedException) { } // una línea dañada no dice nada, y no debe impedir desinstalar
        }
        return set;
    }
    // Lo que tiene que haber en la carpeta para que el mod funcione, o por qué no se puede poner (Refusal). No escribe nada: la ventana lo
    // usa para avisar antes de que se pulse un botón, con las mismas reglas que usa Install.
    // kept: archivos comunes de UE4SS (ue4ss\Mods\shared, su licencia) que otro mod cambió. Se respetan: el nuestro solo usa
    // cuatro funciones básicas de UEHelpers. SUPUESTO, sin probar: que la versión que ponga el otro mod también las traiga.
    static Dictionary<string, byte[]> Plan(string bin, List<string>? kept = null)
    {
        var files = Payload(); var keepMod = IsNewer(InstalledVersion(bin)); // un mod más nuevo que este instalador no se baja de versión
        const string advice = "\r\n\r\nNo se ha cambiado nada, para no estropear tus otros mods. Si no usas otros mods, saca de la carpeta Binaries\\Win64 el archivo dwmapi.dll y la carpeta ue4ss, guárdalos en otro sitio y vuelve a instalar. Si los usas, mira «Si algo falla» en LEEME.txt.";
        // Un mod más nuevo puede traer su propio cargador: si está entero, no se toca.
        var complete = keepMod && LoaderComplete(bin); if (complete) { files.Remove(Proxy); files.Remove(Core); }
        if (!complete && ForeignLayout(bin) is string other) throw new Refusal(Why.OtherLoader, "Ya tienes otro cargador de mods: " + other + advice, other);
        if (Elsewhere(bin) is string elsewhere)
            throw new Refusal(Why.OtherFolder, "Tu cargador de mods usa otra carpeta o lista de mods (" + elsewhere + "), según ue4ss\\UE4SS-settings.ini, y este mod no se cargaría. No se ha cambiado nada.", elsewhere);
        if (IsLink(Path.Combine(bin, ModFolder))) throw new Refusal(Why.Link, "La carpeta ue4ss\\Mods\\ETBLAN es un enlace a otra carpeta. Quita el enlace y vuelve a instalar. No se ha cambiado nada.");
        foreach (var kv in files.ToArray())
        {
            var dest = Path.Combine(bin, kv.Key); var inMod = kv.Key.StartsWith(ModFolder, StringComparison.OrdinalIgnoreCase);
            if (keepMod && inMod) { files.Remove(kv.Key); continue; }
            if (!File.Exists(dest)) continue;
            if (kv.Key.Equals(Settings, StringComparison.OrdinalIgnoreCase) || kv.Key.Equals(ModFolder + "config.txt", StringComparison.OrdinalIgnoreCase))
            { files.Remove(kv.Key); continue; } // se respetan las opciones de quien ya lo tenía
            if (inMod || Same(dest, kv.Value)) continue;
            if (kv.Key is not (Proxy or Core)) { files.Remove(kv.Key); kept?.Add(kv.Key); continue; }
            throw new Refusal(Why.OtherLoader, "Ya tienes otro cargador de mods, o una versión distinta del mismo: " + kv.Key + advice, kv.Key);
        }
        var list = Path.Combine(bin, ModList);
        files[ModList] = SetEnabled(File.Exists(list) ? Bytes(list) : null, true);
        return files;
    }
    // step(1): ya se revisó todo y empieza a escribir.
    public static string? Install(string typed, bool untestedAccepted = false, Action<int>? step = null)
    {
        Closed(); var root = Root(typed); var bin = Bin(root);
        if (!untestedAccepted && TestedBuild(bin) == null) throw new UntestedBuildException();
        var files = Plan(bin); step?.Invoke(1);
        var created = Created(root, bin); created.UnionWith(files.Keys.Where(k => !File.Exists(Path.Combine(bin, k))));
        files[Record] = Encoding.UTF8.GetBytes("; Archivos que puso el instalador de Escape LAN. Los usa «Desinstalar» para no quitar nada que ya estuviera.\r\n"
            + string.Concat(created.Where(k => !k.StartsWith(ModFolder, StringComparison.OrdinalIgnoreCase) && !k.Equals(Record, StringComparison.OrdinalIgnoreCase)).Order(StringComparer.OrdinalIgnoreCase).Select(k => k + "\r\n")));
        return Transaction(root, bin, files.ToDictionary(kv => kv.Key, kv => (byte[]?)kv.Value));
    }
    // Missing: no está. Ready: instalado, completo y activado. Old: versión anterior. Off: desactivado. Broken: le faltan archivos (o cambiaron).
    public enum Mod { Missing, Ready, Old, Off, Broken }
    // Game: la versión del juego, o null si no está entre las probadas. Installed: la del mod puesto. Dead: falta UE4SS.dll y así el juego no
    // abre. Newer: el mod puesto es más nuevo que este instalador. Obstacle: por qué no se puede instalar aquí, si no se puede.
    public sealed record Situation(string Root, Mod Mod, Build? Game, string? Installed, Loader Loader, string[] Wrong, bool Dead, bool Newer, bool Removable, Refusal? Obstacle, string[] Kept);
    static string? InstalledVersion(string bin) => Path.Combine(bin, ModFolder, @"Scripts\main.lua") is var lua && File.Exists(lua) && Regex.Match(Decode(Bytes(lua)).Text, @"local VERSION = '(\d+(?:\.\d+)+)'") is { Success: true } m ? m.Groups[1].Value : null;
    static bool LoaderComplete(string bin) => File.Exists(Path.Combine(bin, Proxy)) && (File.Exists(Path.Combine(bin, Core)) || ForeignLayout(bin) == "UE4SS.dll");
    static bool IsNewer(string? version) => version != null && System.Version.Parse(version) > System.Version.Parse(Version);
    // Sin estos el mod funciona igual, así que no cuentan como avería (Install los pone de todos modos).
    static bool Needed(string file) => !file.EndsWith("LICENSE", StringComparison.OrdinalIgnoreCase) && !file.Equals(ModFolder + "config.txt", StringComparison.OrdinalIgnoreCase);
    static bool? Enabled(string bin)
    {
        var list = Path.Combine(bin, ModList); if (!File.Exists(list)) return null;
        var m = Entry.Match(Decode(Bytes(list)).Text); return m.Success ? Regex.IsMatch(m.Value, @":[ \t]*1\b") : null;
    }
    // En qué estado está el mod en esa carpeta. Solo lee. skipGame: sin mirar qué versión del juego es, para desinstalar aunque no se deje leer.
    public static Situation Inspect(string typed, bool skipGame = false)
    {
        var root = Root(typed); var bin = Bin(root); var game = skipGame ? null : TestedBuild(bin); var loader = LoaderState(root);
        var lua = Path.Combine(bin, ModFolder, @"Scripts\main.lua"); var folder = Path.Combine(bin, ModFolder);
        var dead = ForeignLayout(bin) == null && !File.Exists(Path.Combine(bin, Core)) && Same(Path.Combine(bin, Proxy), Payload()[Proxy]);
        var present = File.Exists(lua) || Directory.Exists(folder) && Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Any();
        var version = InstalledVersion(bin); var newer = IsNewer(version); var kept = new List<string>();
        var removable = Installed(bin) || loader == Loader.Ours || dead;
        Refusal? obstacle = null; var wrong = Array.Empty<string>();
        try { wrong = [.. Plan(bin, kept).Where(kv => Needed(kv.Key) && !kv.Key.Equals(ModList, StringComparison.OrdinalIgnoreCase) && !Same(Path.Combine(bin, kv.Key), kv.Value)).Select(kv => kv.Key)]; }
        catch (Refusal e) when (skipGame || e.Reason != Why.Locked) { obstacle = e; } // un archivo que no se deja leer no dice nada de cómo está instalado
        Mod state;
        if (dead) { state = Mod.Broken; wrong = [Core]; }
        else if (!present) state = Mod.Missing;
        else if (Enabled(bin) == false) state = Mod.Off;
        else if (version != Version && version != null && !newer) state = Mod.Old;
        else if (Enabled(bin) == true && wrong.Length == 0 && obstacle == null) state = Mod.Ready;
        else { state = Mod.Broken; if (Enabled(bin) == null) wrong = [.. wrong, ModList]; }
        return new(root, state, game, version, loader, wrong, dead, newer, removable, obstacle, [.. kept]);
    }
    public static string Describe(Situation s) => $"mod={s.Mod} juego={s.Game?.Version ?? "sin-probar"} instalada={s.Installed ?? "-"} cargador={s.Loader} mal=[{string.Join(",", s.Wrong)}] muerto={s.Dead} masnueva={s.Newer} quitable={s.Removable} impide={s.Obstacle?.Reason.ToString() ?? "-"} ajenos=[{string.Join(",", s.Kept)}]";
    const string NotInstalled = "El mod no está instalado en esa carpeta. No se ha cambiado nada.";
    public static string? Disable(string typed)
    {
        Closed(); var root = Root(typed); var bin = Bin(root); var list = Path.Combine(bin, ModList);
        if (!Installed(bin)) throw new Refusal(Why.NotInstalled, NotInstalled);
        return Transaction(root, bin, new() { [ModList] = SetEnabled(File.Exists(list) ? Bytes(list) : null, false) });
    }
    // De quién es el cargador (dwmapi.dll y ue4ss). Ours: lo puso este instalador y nadie más lo usa. Unknown: es idéntico y nadie más lo
    // usa, pero no consta que lo pusiéramos; decide la persona. Others: hay otros mods. Foreign: es otra versión u otra colocación. None: no hay.
    public enum Loader { None, Ours, Unknown, Others, Foreign }
    public static Loader LoaderState(string typed)
    {
        var root = Root(typed); var bin = Bin(root); var payload = Payload();
        if (ForeignLayout(bin) != null || new[] { Proxy, Core }.Any(k => File.Exists(Path.Combine(bin, k)) && !Same(Path.Combine(bin, k), payload[k]))) return Loader.Foreign;
        var mods = Path.Combine(bin, @"ue4ss\Mods"); var list = Path.Combine(bin, ModList);
        if (Directory.Exists(mods) && Directory.EnumerateDirectories(mods).Select(d => Path.GetFileName(d)!).Any(n => !n.Equals("ETBLAN", StringComparison.OrdinalIgnoreCase) && !n.Equals("shared", StringComparison.OrdinalIgnoreCase))
            || File.Exists(list) && Entry.Replace(Decode(Bytes(list)).Text, "").Split('\n').Select(l => l.Trim()).Any(l => l != "" && l[0] != ';')
            || (Elsewhere(bin) ?? Setting(bin, @"\+ModsFolderPaths")) != null) return Loader.Others;
        var created = Created(root, bin); if (created.Contains(Proxy) && created.Contains(Core)) return Loader.Ours;
        return File.Exists(Path.Combine(bin, Proxy)) || File.Exists(Path.Combine(bin, Core)) ? Loader.Unknown : Loader.None;
    }
    // Quita el mod, y el cargador si es nuestro (o si es Unknown y la persona dijo que sí). Lo quitado queda copiado en el respaldo.
    public static (string? Backup, bool Loader, bool Dead) Uninstall(string typed, bool alsoUnknown = false)
    {
        Closed(); var root = Root(typed); var bin = Bin(root); var payload = Payload(); var state = LoaderState(root);
        var mine = Path.Combine(bin, ModFolder); var list = Path.Combine(bin, ModList); var link = IsLink(mine);
        var loader = state == Loader.Ours || state == Loader.Unknown && alsoUnknown;
        // Sin UE4SS.dll (lo quita algún antivirus), dwmapi.dll no deja abrir el juego y no le sirve a ningún otro mod: se quita siempre.
        var dead = ForeignLayout(bin) == null && !File.Exists(Path.Combine(bin, Core)) && Same(Path.Combine(bin, Proxy), payload[Proxy]);
        if (!Installed(bin) && !loader && !dead) throw new Refusal(Why.NotInstalled, NotInstalled);
        var inside = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint };
        var changes = new Dictionary<string, byte[]?>(StringComparer.OrdinalIgnoreCase); var created = Created(root, bin);
        var before = !(created.Contains(Proxy) && created.Contains(Core)); // el cargador ya estaba antes de este mod
        void Remove(string rel) { if (File.Exists(Path.Combine(bin, rel))) changes[rel] = null; }
        if (Directory.Exists(mine) && !link) foreach (var f in Directory.EnumerateFiles(mine, "*", inside)) Remove(Path.GetRelativePath(bin, f));
        if (File.Exists(list))
        {
            var rest = SetEnabled(Bytes(list), null);
            changes[ModList] = loader || rest.Length == 0 && created.Contains(ModList) && before ? null : rest;
        }
        if (loader)
        {
            foreach (var rel in payload.Keys.Where(k => !k.StartsWith(ModFolder, StringComparison.OrdinalIgnoreCase)))
                if ((created.Contains(rel) || state == Loader.Unknown) && (rel.Equals(Settings, StringComparison.OrdinalIgnoreCase) || Same(Path.Combine(bin, rel), payload[rel]))) Remove(rel);
            // Lo que escribe el propio cargador al funcionar.
            Remove(@"ue4ss\UE4SS.log"); Remove(@"ue4ss\imgui.ini"); Remove(Record);
            if (Directory.Exists(Path.Combine(bin, "ue4ss"))) foreach (var f in Directory.EnumerateFiles(Path.Combine(bin, "ue4ss"), "crash_*.dmp")) Remove(Path.GetRelativePath(bin, f));
        }
        else if (before) // solo se va lo que se le añadió; Mods\shared se queda si hay otros mods, que pueden estar usándolo
        {
            foreach (var rel in payload.Keys.Where(k => created.Contains(k) && k != Proxy && k != Core && k != Settings && (state is Loader.Unknown or Loader.None || !k.StartsWith(@"ue4ss\Mods\shared", StringComparison.OrdinalIgnoreCase)) && Same(Path.Combine(bin, k), payload[k]))) Remove(rel);
            Remove(Record);
        }
        if (dead) Remove(Proxy);
        var backup = Transaction(root, bin, changes);
        // Solo carpetas vacías, de dentro afuera. Si Windows no deja quitar una, no es un fallo: ya no tiene nada dentro.
        void Clean(string dir) { try { if (!Directory.EnumerateFileSystemEntries(dir).Any()) { File.SetAttributes(dir, FileAttributes.Normal); Directory.Delete(dir); } } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }
        if (link) try { Directory.Delete(mine); } catch (IOException) { } // quita el enlace, no lo que hay en la otra carpeta
        var tops = new List<string> { mine }; // de las demás, solo las que quedan sin nuestros archivos: una carpeta vacía ajena se queda
        if (created.Any(k => k.StartsWith(@"ue4ss\Mods\shared\", StringComparison.OrdinalIgnoreCase))) tops.Add(Path.Combine(bin, @"ue4ss\Mods\shared"));
        if (loader) tops.Add(Path.Combine(bin, "ue4ss"));
        foreach (var top in tops.Where(d => Directory.Exists(d) && !IsLink(d)))
            foreach (var d in Directory.EnumerateDirectories(top, "*", inside).OrderByDescending(d => d.Length).Append(top).ToArray()) Clean(d);
        return (backup, loader, dead);
    }
    static void Put(string file, byte[] content)
    {
        using var s = new FileStream(file, File.Exists(file) ? FileMode.Open : FileMode.CreateNew, FileAccess.Write, FileShare.None); // Open: un archivo oculto sigue oculto
        s.SetLength(0); s.Write(content);
    }
    // Aplica los cambios o ninguno. Un valor null quita el archivo. Devuelve la carpeta con la copia de lo anterior, o null si no había nada que cambiar.
    static string? Transaction(string root, string bin, Dictionary<string, byte[]?> wanted, Action<int>? probe = null)
    {
        var changes = new List<(string Rel, string Dest, byte[]? Old, byte[]? New)>();
        foreach (var (rel, content) in wanted)
        {
            var dest = Path.GetFullPath(Path.Combine(bin, rel));
            if (!dest.StartsWith(Path.GetFullPath(bin) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) throw new Exception("Ruta fuera de la instalación.");
            byte[]? old = null;
            if (File.Exists(dest))
                try { using var s = new FileStream(dest, FileMode.Open, FileAccess.ReadWrite, FileShare.None); old = new byte[s.Length]; s.ReadExactly(old); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                { throw Locked(dest); }
            if (old == null ? content != null : content == null || !old.SequenceEqual(content)) changes.Add((rel, dest, old, content));
        }
        if (changes.Count == 0) return null;
        var backup = Path.Combine(root, "Respaldos-ETBLAN", DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N")[..6]);
        var done = new List<(string Rel, string Dest, byte[]? Old, byte[]? New)>(); var folders = new List<string>();
        try
        {
            Directory.CreateDirectory(backup);
            foreach (var c in changes.Where(c => c.Old != null)) { var copy = Path.Combine(backup, c.Rel); Directory.CreateDirectory(Path.GetDirectoryName(copy)!); File.WriteAllBytes(copy, c.Old!); }
            foreach (var c in changes)
            {
                for (var d = Path.GetDirectoryName(c.Dest)!; !Directory.Exists(d); d = Path.GetDirectoryName(d)!) folders.Add(d);
                Directory.CreateDirectory(Path.GetDirectoryName(c.Dest)!); done.Add(c);
                if (c.New == null) File.Delete(c.Dest);
                else { Put(c.Dest, c.New); if (!Same(c.Dest, c.New)) throw new IOException("lo escrito no coincide: " + c.Rel); }
                probe?.Invoke(done.Count);
            }
            File.WriteAllLines(Path.Combine(backup, "OPERACION.txt"), changes.Select(c => c.Rel + (c.New is byte[] b ? " SHA256=" + Hash(b) : " QUITADO")));
            return backup;
        }
        catch (Exception cause)
        {
            var stuck = new List<string>(); // uno que no se pueda devolver no impide devolver los demás
            foreach (var c in done.AsEnumerable().Reverse())
                try { if (c.Old != null) { if (!Same(c.Dest, c.Old)) Put(c.Dest, c.Old); } else File.Delete(c.Dest); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or Refusal) { stuck.Add(c.Rel); }
            foreach (var d in folders.OrderByDescending(d => d.Length)) try { Directory.Delete(d); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            throw new Refusal(stuck.Count == 0 ? Why.Undone : Why.Stuck, stuck.Count == 0 ? "Windows no dejó cambiar un archivo, así que se ha dejado todo como estaba. Detalle: " + cause.Message
                : "Windows no dejó cambiar un archivo y estos no se pudieron devolver a su estado anterior:\r\n· " + string.Join("\r\n· ", stuck) + "\r\n\r\nHay una copia de los que ya existían en:\r\n" + backup + "\r\n\r\nReinicia el PC y vuelve a pulsar el botón. Detalle: " + cause.Message, stuck.Count == 0 ? cause.Message : backup, [.. stuck], cause);
        }
    }
    public static IEnumerable<string> Locate()
    {
        var bases = new List<string> { @"C:\Program Files (x86)\Steam" };
        var steam = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam")?.GetValue("SteamPath") as string;
        if (!string.IsNullOrWhiteSpace(steam)) bases.Add(steam!);
        foreach (var b in bases.ToArray())
        {
            var file = Path.Combine(b, @"steamapps\libraryfolders.vdf");
            if (!File.Exists(file)) continue;
            foreach (Match m in Regex.Matches(File.ReadAllText(file), "\"path\"\\s+\"([^\"]+)\""))
                bases.Add(m.Groups[1].Value.Replace(@"\\", @"\"));
        }
        return bases.Distinct(StringComparer.OrdinalIgnoreCase).Select(b => Path.Combine(b, @"steamapps\common\EscapeTheBackrooms"))
            .Where(p => File.Exists(Path.Combine(p, RelativeBin, "Backrooms-Win64-Shipping.exe")));
    }
    // El puerto que usará el mod: el de su config.txt, o 7777 si no está instalado o no vale. Igual que leerConfig() en main.lua.
    static int Port(string typed)
    {
        try
        {
            var m = Regex.Matches(File.ReadAllText(Path.Combine(Root(typed), RelativeBin, ModFolder, "config.txt")), @"^\s*puerto\s*=\s*(\d{4,5})\s*$", RegexOptions.Multiline).LastOrDefault();
            return m != null && int.Parse(m.Groups[1].Value) is var p and >= 1024 and <= 65535 ? p : 7777;
        }
        catch (Exception) { return 7777; }
    }
    // Las direcciones que acepta el mod: la misma regla que main.lua, sin 127.x, que en otro PC no sirve.
    public static bool Accepted(byte[] ip) => ip[0] is 10 or 26 || ip[0] == 192 && ip[1] == 168 || ip[0] == 172 && ip[1] is >= 16 and <= 31 || ip[0] == 100 && ip[1] is >= 64 and <= 127;
    // A quién le sirve esa red, por el nombre del adaptador y si tiene salida a un router. null: no le sirve a nadie de fuera (máquinas virtuales).
    public static (int Order, string Title, string Note)? Classify(string name, string description, bool wireless, bool router, byte[] ip)
    {
        var all = name + " " + description; bool Is(string text) => all.Contains(text, StringComparison.OrdinalIgnoreCase);
        if (ip[0] == 127 || ip[0] == 169 && ip[1] == 254 || Is("vEthernet") || Is("Hyper-V") || Is("VMware") || Is("VirtualBox") || Is("WSL") || Is("Docker") || Is("Loopback")) return null;
        if (Is("ZeroTier")) return (1, "Tu red de ZeroTier", "Si los dos están en la misma red de ZeroTier");
        if (Is("Tailscale")) return (2, "Tu red de Tailscale", "Si los dos están en la misma red de Tailscale");
        if (Is("Radmin")) return (3, "Tu red de Radmin VPN", "Si los dos están en la misma red de Radmin VPN");
        if (Is("Hamachi")) return (4, "Tu red de Hamachi", "Si los dos están en la misma red de Hamachi");
        return router ? (0, "Tu misma casa", "Conectado al mismo router. Este PC, por " + (wireless ? "wifi" : "cable")) : (5, "Otra red", "Si los dos están en la red «" + name + "»");
    }
    public sealed record Net(int Order, string Title, string Note, string Address, bool Usable);
    public static List<Net> Networks(string typed)
    {
        var port = Port(typed); var nets = new List<Net>();
        foreach (var n in NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up))
            try
            {
                var ip = n.GetIPProperties(); var router = ip.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(System.Net.IPAddress.Any));
                foreach (var a in ip.UnicastAddresses.Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork))
                    if (Classify(n.Name, n.Description, n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211, router, a.Address.GetAddressBytes()) is var (order, title, note))
                        nets.Add(new(order, title, note, a.Address + ":" + port, Accepted(a.Address.GetAddressBytes())));
            }
            catch (NetworkInformationException) { } // un adaptador que se desconecta mientras se mira
        return [.. nets.OrderBy(n => n.Order)];
    }
    public static string PortState(string typed)
    {
        var port = Port(typed); bool open;
        try { open = IPGlobalProperties.GetIPGlobalProperties().GetActiveUdpListeners().Any(e => e.Port == port); }
        catch (NetworkInformationException) { return "UDP " + port + ", no pudimos comprobar si está libre"; }
        return "UDP " + port + (open ? ", en uso: puede ser tu sala abierta u otro programa" : ", libre");
    }
    public static string Resource(string name) { using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name)!; using var r = new StreamReader(s, Encoding.UTF8); return r.ReadToEnd(); }
    static void SelfTest(string? report)
    {
        var step = "";
        void Assert(bool b) { if (!b) throw new Exception("Prueba fallida: " + step); }
        byte[] Utf(string t) => Encoding.UTF8.GetBytes(t);
        step = "paquete"; var data = Payload(); Assert(data.ContainsKey("dwmapi.dll")); Assert(data.ContainsKey(ModFolder + @"Scripts\main.lua"));
        Assert(!data.Keys.Any(x => x.Contains("Probe") || x.EndsWith(".exe") || x.EndsWith(".sav")));
        step = "versión del mod = versión del instalador"; Assert(Encoding.UTF8.GetString(data[ModFolder + @"Scripts\main.lua"]).Contains("local VERSION = '" + Version + "'"));
        step = "config sin acciones automáticas"; Assert(!Encoding.UTF8.GetString(data[ModFolder + "config.txt"]).Contains("auto="));
        step = "lista de mods"; var list = Utf("OtroMod : 1\r\nETBLAN : 0\r\n");
        var enabled = SetEnabled(list, true); Assert(enabled.SequenceEqual(Utf("OtroMod : 1\r\nETBLAN : 1\r\n")));
        Assert(SetEnabled(enabled, true).SequenceEqual(enabled)); Assert(SetEnabled(list, null).SequenceEqual(Utf("OtroMod : 1\r\n")));
        Assert(SetEnabled(Utf("ETBLAN : 1\nOtro : 1\nETBLAN : 1"), false).SequenceEqual(Utf("ETBLAN : 0\nOtro : 1\n")));
        foreach (var original in new byte[][] { [], Utf("Otro : 1"), Utf("; nota\nOtro : 1\n\n\n"), [0xEF, 0xBB, 0xBF, .. Utf("Vuelo Rápido : 1\r\n")],
            Compat.Latin1.GetBytes("Vuelo Rápido : 1\r\n"), [0xFF, 0xFE, .. Encoding.Unicode.GetBytes("Vuelo Rápido : 1\r\n")] })
        { step = "lista de mods: ida y vuelta " + Convert.ToHexString(original); var on = SetEnabled(original, true); Assert(on.Length > original.Length && Entry.IsMatch(Decode(on).Text)); Assert(SetEnabled(on, null).SequenceEqual(original)); }
        var dir = Path.Combine(Path.GetTempPath(), "ETBLAN-test-" + Guid.NewGuid().ToString("N")); var bin = Path.Combine(dir, "bin"); Directory.CreateDirectory(bin);
        try
        {
            step = "fallo a medias se deshace"; string At(string n) => Path.Combine(bin, n); File.WriteAllText(At("existing.txt"), "original"); File.WriteAllText(At("gone.txt"), "quitar");
            Dictionary<string, byte[]?> Three() => new() { ["existing.txt"] = [1, 2], ["gone.txt"] = null, [@"sub\new.txt"] = [3, 4] };
            string Fails(Action a) { try { a(); } catch (Exception e) when (e is not UntestedBuildException) { return e.Message; } throw new ApplicationException("Prueba fallida, no se quejó: " + step); }
            var said = Fails(() => Transaction(dir, bin, Three(), n => { if (n == 3) throw new IOException("prueba"); })); Assert(said.Contains("todo como estaba"));
            Assert(File.ReadAllText(At("existing.txt")) == "original" && File.ReadAllText(At("gone.txt")) == "quitar" && Directory.EnumerateFileSystemEntries(bin).Count() == 2);
            step = "uno que no se puede devolver no impide devolver los demás"; FileStream? held = null;
            said = Fails(() => Transaction(dir, bin, Three(), n => { if (n == 3) { held = new FileStream(At(@"sub\new.txt"), FileMode.Open, FileAccess.Read, FileShare.Read); throw new IOException("prueba"); } })); held!.Dispose();
            Assert(said.Contains("new.txt") && said.Contains("Respaldos-ETBLAN")); Assert(File.ReadAllText(At("existing.txt")) == "original" && File.ReadAllText(At("gone.txt")) == "quitar");
            File.Delete(At(@"sub\new.txt")); step = "uno que ya existía y no se deja ni leer: se dice cuál y se devuelven los demás";
            said = Fails(() => Transaction(dir, bin, Three(), n => { if (n == 3) { held = new FileStream(At("existing.txt"), FileMode.Open, FileAccess.Read, FileShare.None); throw new IOException("prueba"); } })); held!.Dispose();
            Assert(said.Contains("· existing.txt") && said.Contains("Respaldos-ETBLAN") && File.ReadAllText(At("gone.txt")) == "quitar" && !File.Exists(At(@"sub\new.txt"))); File.WriteAllText(At("existing.txt"), "original");

            // Un juego de mentira con un exe que no es ninguna build probada.
            string Game(string name) { var r = Path.Combine(dir, name); Directory.CreateDirectory(Path.Combine(r, RelativeBin)); File.WriteAllText(Path.Combine(r, RelativeBin, "Backrooms-Win64-Shipping.exe"), "falso"); return r; }
            string In(string r, string rel) => Path.Combine(r, RelativeBin, rel);
            void Is(string r, string expected) { var said = Describe(Inspect(r)); if (!said.Contains(expected)) throw new Exception("Prueba fallida: " + step + ": esperaba «" + expected + "» y dice «" + said + "»"); }
            string Tree(string r) => string.Join("|", Directory.EnumerateFiles(Path.Combine(r, RelativeBin), "*", SearchOption.AllDirectories).Order().Select(f => Path.GetRelativePath(r, f) + Hash(File.ReadAllBytes(f))));

            step = "build no probada: no instala sin permiso"; var g = Game("solo"); var clean = Tree(g);
            try { Install(g); throw new Exception("Instaló"); } catch (UntestedBuildException) { }
            Assert(Tree(g) == clean);
            step = "build no probada con permiso: instala"; Install(g, true); foreach (var kv in data) Assert(Hash(File.ReadAllBytes(In(g, kv.Key))) == Hash(kv.Value));
            Assert(File.ReadAllText(In(g, ModList)) == "ETBLAN : 1\r\n"); Assert(LoaderState(g) == Loader.Ours);
            step = "instalar dos veces no cambia nada"; var full = Tree(g); Assert(Install(g, true) == null && Tree(g) == full);
            step = "actualizar conserva config.txt"; File.WriteAllText(In(g, ModFolder + "config.txt"), "puerto=7000\r\n"); File.WriteAllText(In(g, ModFolder + @"Scripts\main.lua"), "vieja");
            Install(" \"" + g + "\\\" ", true); Assert(File.ReadAllText(In(g, ModFolder + "config.txt")) == "puerto=7000\r\n"); Assert(Hash(File.ReadAllBytes(In(g, ModFolder + @"Scripts\main.lua"))) == Hash(data[ModFolder + @"Scripts\main.lua"]));
            step = "puerto del config.txt"; Assert(Port(g) == 7000 && Port(dir) == 7777);
            step = "desactivar en build no probada"; Disable(g); Assert(File.ReadAllText(In(g, ModList)) == "ETBLAN : 0\r\n");
            step = "archivo abierto por otro programa: avisa y no cambia nada"; Put(In(g, @"ue4ss\UE4SS.log"), Utf("registro")); full = Tree(g);
            using (new FileStream(In(g, @"ue4ss\UE4SS.log"), FileMode.Open, FileAccess.Read, FileShare.Read)) { said = Fails(() => Uninstall(g)); Assert(said.Contains("UE4SS.log") && said.Contains("No se ha cambiado nada")); } Assert(Tree(g) == full);
            step = "desinstalar sin otros mods deja el juego como estaba"; Put(In(g, @"ue4ss\imgui.ini"), [1]); Put(In(g, @"ue4ss\crash_2026.dmp"), [1]); File.SetAttributes(In(g, ModFolder), FileAttributes.ReadOnly);
            var u = Uninstall(g); Assert(u.Loader); Assert(Tree(g) == clean); Assert(!Directory.Exists(In(g, "ue4ss")));
            Assert(File.Exists(Path.Combine(u.Backup!, "dwmapi.dll")) && File.ReadAllText(Path.Combine(u.Backup!, ModFolder, "config.txt")) == "puerto=7000\r\n");
            step = "desinstalar o desactivar sin tenerlo avisa"; Fails(() => Uninstall(g)); Fails(() => Disable(g)); Assert(Tree(g) == clean);

            step = "historial de respaldos dañado"; g = Game("dañado"); clean = Tree(g); var bad = Path.Combine(g, "Respaldos-ETBLAN", "20260101-000000-abcdef"); Directory.CreateDirectory(bad);
            File.WriteAllText(Path.Combine(bad, "OPERACION.txt"), "<>|? SHA256=00\r\n SHA256=\r\n\0\r\nC:\\Windows\\win.ini SHA256=00\r\n..\\..\\x SHA256=00"); Install(g, true); Assert(Uninstall(g).Loader && Tree(g) == clean);
            step = "falta UE4SS.dll: se quita dwmapi.dll, que no deja abrir el juego"; g = Game("antivirus"); clean = Tree(g); Install(g, true); File.Delete(In(g, Core)); u = Uninstall(g); Assert(u.Loader && u.Dead); Assert(Tree(g) == clean);
            step = "falta UE4SS.dll con otro mod: se quita solo dwmapi.dll"; Install(g, true); File.Delete(In(g, Core)); var ajeno = In(g, @"ue4ss\Mods\Otro\enabled.txt"); Directory.CreateDirectory(Path.GetDirectoryName(ajeno)!); File.WriteAllText(ajeno, "");
            u = Uninstall(g); Assert(!u.Loader && u.Dead && !File.Exists(In(g, Proxy)) && File.Exists(ajeno));
            step = "y también si el mod ya no estaba"; File.WriteAllBytes(In(g, Proxy), data[Proxy]); Assert(Uninstall(g).Dead && !File.Exists(In(g, Proxy))); Directory.Delete(In(g, "ue4ss"), true); Assert(Tree(g) == clean);
            step = "falta dwmapi.dll"; Install(g, true); File.Delete(In(g, Proxy)); Assert(Uninstall(g).Loader); Assert(Tree(g) == clean);

            step = "desinstalar con otro mod conserva el cargador"; var h = Game("con-otro"); Install(h, true); var otro = In(h, @"ue4ss\Mods\Otro\Scripts\main.lua");
            Directory.CreateDirectory(Path.GetDirectoryName(otro)!); File.WriteAllText(otro, "otro"); File.WriteAllText(In(h, ModList), "Otro : 1\r\nETBLAN : 1\r\n");
            step = "lista de solo lectura: avisa y no cambia nada"; File.SetAttributes(In(h, ModList), FileAttributes.ReadOnly); full = Tree(h); said = Fails(() => Uninstall(h)); Assert(said.Contains("mods.txt") && said.Contains("No se ha cambiado nada")); Assert(Tree(h) == full); File.SetAttributes(In(h, ModList), FileAttributes.Hidden);
            step = "desinstalar con otro mod conserva el cargador"; u = Uninstall(h); Assert(!u.Loader); Assert(File.Exists(In(h, Proxy)) && File.Exists(In(h, Core)) && File.Exists(otro));
            Assert(!Directory.Exists(In(h, ModFolder))); Assert(File.ReadAllText(In(h, ModList)) == "Otro : 1\r\n");
            step = "desactivar sin el mod no toca la lista ajena"; full = Tree(h); Fails(() => Disable(h)); Assert(Tree(h) == full);
            step = "quitado el otro mod, el botón termina de quitar el cargador"; File.Delete(otro); Directory.Delete(In(h, @"ue4ss\Mods\Otro"), true); File.SetAttributes(In(h, ModList), FileAttributes.Normal); File.WriteAllText(In(h, ModList), ""); Assert(Uninstall(h).Loader && Tree(h) == clean);

            step = "un cargador igual que ya estaba se queda"; var k = Game("cargador-previo"); Directory.CreateDirectory(In(k, @"ue4ss\Mods"));
            foreach (var rel in new[] { Proxy, Core, Settings }) File.WriteAllBytes(In(k, rel), data[rel]); File.WriteAllText(In(k, ModList), "; mis mods\n"); full = Tree(k);
            Install(k, true); Assert(LoaderState(k) == Loader.Unknown); Assert(!Uninstall(k).Loader); Assert(Tree(k) == full);
            step = "y se va si la persona lo pide, aunque antes dijera que no"; Fails(() => Uninstall(k)); Assert(Uninstall(k, true).Loader && Tree(k) == clean); Fails(() => Uninstall(k, true)); Assert(LoaderState(k) == Loader.None);
            step = "restos sin cargador: se conserva su ini"; Directory.CreateDirectory(In(k, @"ue4ss\Mods\vacia")); File.WriteAllText(In(k, Settings), "suyo"); full = Tree(k); Directory.Delete(In(k, @"ue4ss\Mods\vacia")); Install(k, true); Assert(Uninstall(k).Loader && Tree(k) == full); File.Delete(In(k, Settings));
            step = "carpetas vacías ajenas"; Install(k, true); Directory.CreateDirectory(In(k, @"ue4ss\Mods\Otro")); Directory.Delete(In(k, ModFolder), true); Directory.Delete(In(k, @"ue4ss\Mods\shared"), true); Uninstall(k); Assert(Directory.Exists(In(k, @"ue4ss\Mods\Otro"))); Directory.Delete(In(k, "ue4ss"), true); File.Delete(In(k, Proxy));
            step = "quitado a mano y puesto otro igual por la persona: ya no es nuestro"; Install(k, true); Directory.Delete(In(k, "ue4ss"), true); Directory.CreateDirectory(In(k, "ue4ss")); foreach (var rel in new[] { Core, Settings }) File.WriteAllBytes(In(k, rel), data[rel]);
            Install(k, true); Assert(LoaderState(k) == Loader.Unknown);
            step = "mods en otra carpeta"; Install(k, true); File.AppendAllText(In(k, Settings), "\r\n+ModsFolderPaths = ../MisMods\r\n"); Assert(LoaderState(k) == Loader.Others && !Uninstall(k).Loader && File.Exists(In(k, Core)));
            step = "mods en otra carpeta, con un cargador que ya estaba"; k = Game("aparte"); Directory.CreateDirectory(In(k, @"ue4ss\Mods")); foreach (var rel in data.Keys.Where(x => x == Proxy || x == Core || x.Contains(@"\shared\"))) { Directory.CreateDirectory(Path.GetDirectoryName(In(k, rel))!); File.WriteAllBytes(In(k, rel), data[rel]); }
            File.WriteAllText(In(k, Settings), "[Overrides]\r\n+ModsFolderPaths = ../MisMods\r\n"); full = Tree(k); Install(k, true); Assert(!Uninstall(k).Loader && Tree(k) == full);
            File.AppendAllText(In(k, Settings), "\r\nControllingModsTxt = ../MisMods/mods.txt\r\n"); full = Tree(k); Fails(() => Install(k, true)); Assert(Tree(k) == full);
            step = "la carpeta de mods de siempre, escrita a mano"; k = Game("escrita"); clean = Tree(k); Install(k, true); File.WriteAllText(In(k, Settings), "ModsFolderPath = " + In(k, "ue4ss/Mods/").Replace('\\', '/') + "\r\n"); Assert(LoaderState(k) == Loader.Ours);
            File.WriteAllText(In(k, Settings), "ModsFolderPath = ../Otra\r\n"); Assert(LoaderState(k) == Loader.Others); File.WriteAllText(In(k, Settings), ""); Uninstall(k); Assert(Tree(k) == clean);
            step = "instalación de la 0.3.0, sin lista: se sabe por su respaldo"; g = Game("de-la-030"); clean = Tree(g); var op = Path.Combine(Install(g, true)!, "OPERACION.txt"); File.Delete(In(g, Record)); Assert(LoaderState(g) == Loader.Unknown);
            File.WriteAllLines(op, File.ReadAllLines(op).Where(l => !l.StartsWith(Record))); Assert(LoaderState(g) == Loader.Ours); File.SetCreationTime(In(g, Proxy), DateTime.Now.AddHours(1)); Assert(LoaderState(g) == Loader.Unknown);
            File.SetCreationTime(In(g, Proxy), DateTime.Now.AddHours(-1)); Install(g, true); var ours = File.ReadAllBytes(In(g, Record)); File.Delete(In(g, Record)); Assert(LoaderState(g) == Loader.Unknown);
            File.WriteAllBytes(In(g, Record), ours); Assert(Uninstall(g).Loader && Tree(g) == clean);

            step = "estado: sin instalar"; g = Game("estado"); clean = Tree(g); Is(g, "mod=Missing juego=sin-probar instalada=- cargador=None mal=["); Is(g, "muerto=False masnueva=False quitable=False impide=-");
            step = "estado: listo"; Install(g, true); full = Tree(g); Is(g, "mod=Ready juego=sin-probar instalada=" + Version + " cargador=Ours mal=[] muerto=False masnueva=False quitable=True impide=-");
            step = "estado: conserva listo con su configuración"; File.WriteAllText(In(g, ModFolder + "config.txt"), "puerto=7000"); Is(g, "mod=Ready"); File.WriteAllBytes(In(g, ModFolder + "config.txt"), data[ModFolder + "config.txt"]);
            step = "estado: desactivado"; Disable(g); Is(g, "mod=Off"); step = "estado: activado otra vez"; Install(g, true); Is(g, "mod=Ready"); Assert(Tree(g) == full);
            var main = In(g, ModFolder + @"Scripts\main.lua"); void Lua(string v) => File.WriteAllText(main, Encoding.UTF8.GetString(data[ModFolder + @"Scripts\main.lua"]).Replace("local VERSION = '" + Version + "'", "local VERSION = '" + v + "'"));
            step = "estado: versión anterior"; Lua("0.3.0"); Is(g, "mod=Old"); Is(g, "instalada=0.3.0"); step = "estado: anterior y desactivada"; Disable(g); Is(g, "mod=Off"); Install(g, true); Is(g, "mod=Ready");
            step = "estado: más nueva que el instalador"; Lua("0.10.0"); Is(g, "mod=Ready"); Is(g, "masnueva=True"); var nueva = Tree(g);
            step = "activar o reparar uno más nuevo no lo baja de versión"; Disable(g); Is(g, "mod=Off"); Install(g, true); Assert(Tree(g) == nueva); File.Delete(In(g, Core)); Is(g, "mod=Broken"); Install(g, true); Assert(Tree(g) == nueva);
            step = "más nuevo con su propio cargador: activarlo solo cambia la lista"; File.WriteAllText(In(g, Core), "UE4SS de otra versión"); Is(g, "mod=Ready"); var suyo = Tree(g); Disable(g); Is(g, "mod=Off"); Install(g, true); Assert(Tree(g) == suyo);
            step = "más nuevo con su propio cargador, pero le falta un archivo compartido: se repone"; var falta = data.Keys.First(x => x.EndsWith("UEHelpers.lua")); File.Delete(In(g, falta)); Is(g, "mod=Broken"); Is(g, "mal=[" + falta + "]"); Install(g, true); Is(g, "mod=Ready"); Assert(Tree(g) == suyo);
            step = "más nuevo, con un cargador incompleto: no está listo"; File.Delete(In(g, Proxy)); Is(g, "mod=Broken"); File.WriteAllText(In(g, Proxy), "ajeno"); File.Delete(In(g, Core)); Is(g, "mod=Broken"); File.WriteAllBytes(In(g, Proxy), data[Proxy]); File.WriteAllBytes(In(g, Core), data[Core]); Assert(Tree(g) == nueva);
            step = "más nuevo, pero sin su línea en la lista: no está listo"; File.WriteAllText(In(g, ModList), ""); Is(g, "mod=Broken"); Is(g, "mal=[" + ModList + "]"); Install(g, true); Assert(Tree(g) == nueva); Uninstall(g); Install(g, true); Assert(Tree(g) == full);
            step = "otro mod cambió un archivo compartido: el nuestro sigue listo y el suyo se respeta"; var comun = data.Keys.First(x => x.Contains(@"\shared\")); File.WriteAllText(In(g, comun), "de otro mod"); Is(g, "mod=Ready"); Is(g, "impide=-"); Is(g, "ajenos=[" + comun + "]");
            Disable(g); Is(g, "mod=Off"); Install(g, true); Is(g, "mod=Ready"); Assert(File.ReadAllText(In(g, comun)) == "de otro mod"); File.WriteAllBytes(In(g, comun), data[comun]); Assert(Tree(g) == full);
            step = "sin config.txt ni licencia funciona igual"; foreach (var x in data.Keys.Where(x => x.EndsWith("config.txt") || x.Contains("LICENSE", StringComparison.OrdinalIgnoreCase)).ToArray()) { File.Delete(In(g, x)); Is(g, "mod=Ready"); } Install(g, true); Assert(Tree(g) == full);
            step = "estado: archivo del mod cambiado"; File.AppendAllText(main, "x"); Is(g, "mod=Broken"); Is(g, "main.lua]"); step = "estado: falta main.lua"; File.Delete(main); Is(g, "mod=Broken"); Install(g, true);
            step = "estado: falta la línea de la lista"; File.WriteAllText(In(g, ModList), ""); Is(g, "mod=Broken"); Is(g, "mal=[" + ModList + "]"); Install(g, true); Is(g, "mod=Ready");
            step = "estado: falta UE4SS.dll"; File.Delete(In(g, Core)); Is(g, "mod=Broken"); Is(g, "mal=[" + Core + "] muerto=True"); Install(g, true);
            step = "estado: solo queda nuestro dwmapi.dll, que no deja abrir el juego: se puede quitar"; k = Game("solo-proxy"); var solo = Tree(k); File.WriteAllBytes(In(k, Proxy), data[Proxy]); Is(k, "muerto=True"); Is(k, "quitable=True"); Uninstall(k); Assert(Tree(k) == solo);
            step = "estado: falta dwmapi.dll"; File.Delete(In(g, Proxy)); Is(g, "mod=Broken"); Is(g, "mal=[" + Proxy + "] muerto=False"); Install(g, true);
            step = "estado: con otros mods"; Directory.CreateDirectory(In(g, @"ue4ss\Mods\Otro")); Is(g, "mod=Ready"); Is(g, "cargador=Others"); Directory.Delete(In(g, @"ue4ss\Mods\Otro"));
            step = "estado: mods en otra carpeta"; File.WriteAllText(In(g, Settings), "ModsFolderPath = ../Otra\r\n"); Is(g, "impide=OtherFolder"); File.WriteAllBytes(In(g, Settings), data[Settings]); Assert(Tree(g) == full);
            step = "la carpeta de dentro, la de fuera y una de más abajo se corrigen"; foreach (var other in new[] { Path.Combine(g, "EscapeTheBackrooms"), In(g, ModFolder), Path.Combine(g, "EscapeTheBackrooms") + "\\" }) Assert(Root(other) == g);
            var outer = Path.Combine(dir, "comun"); Directory.CreateDirectory(outer); Directory.Move(g, Path.Combine(outer, "EscapeTheBackrooms")); Assert(Root(outer) == Path.Combine(outer, "EscapeTheBackrooms")); Assert(Root(dir) == dir);
            step = "motivos"; Why Reason(Action a) { try { a(); } catch (Refusal e) { return e.Reason; } throw new ApplicationException("Prueba fallida, no se quejó: " + step); }
            Assert(Reason(() => Inspect("")) == Why.Folder && Reason(() => Inspect(dir)) == Why.Folder && Reason(() => Transaction(dir, bin, Three(), n => throw new IOException("prueba"))) == Why.Undone);
            g = Path.Combine(outer, "EscapeTheBackrooms"); using (new FileStream(In(g, ModList), FileMode.Open, FileAccess.Read, FileShare.Read)) Assert(Reason(() => Uninstall(g)) == Why.Locked);
            step = "archivo cerrado incluso para leerlo"; void Cerrado(string x, params Action[] que) { using var f = new FileStream(In(g, x), FileMode.Open, FileAccess.Read, FileShare.None); foreach (var a in que) try { a(); Assert(false); } catch (Refusal e) { Assert(e.Reason == Why.Locked && e.About == In(g, x)); } }
            Cerrado(ModList, () => Inspect(g), () => Disable(g), () => Install(g, true), () => Uninstall(g)); Cerrado(@"ue4ss\UE4SS.dll", () => Inspect(g), () => Install(g, true), () => Uninstall(g)); Cerrado(comun, () => Inspect(g), () => Install(g, true)); Cerrado(Record, () => Install(g, true), () => Uninstall(g));
            step = "desinstalar tras los bloqueos"; Assert(Uninstall(g).Loader && Tree(g) == clean);
            step = "redes"; (int, string, string)? Net(string n, bool router, params byte[] ip) => Classify(n, "", true, router, ip);
            Assert(Net("Wi-Fi", true, 192, 168, 1, 20)?.Item1 == 0 && Net("ZeroTier One [abc]", false, 10, 147, 20, 5)?.Item1 == 1 && Net("Tailscale", false, 100, 101, 102, 103)?.Item1 == 2 && Net("Radmin VPN", false, 26, 1, 2, 3)?.Item1 == 3);
            Assert(Net("vEthernet (WSL)", false, 172, 20, 0, 1) == null && Net("Loopback Pseudo-Interface 1", false, 127, 0, 0, 1) == null && Net("Ethernet", false, 169, 254, 1, 1) == null && Net("Ethernet 2", false, 10, 0, 0, 1)?.Item1 == 5);
            foreach (var d in new[] { "VMware Virtual Ethernet Adapter for VMnet8", "VirtualBox Host-Only Ethernet Adapter", "Hyper-V Virtual Ethernet Adapter" }) Assert(Classify("Ethernet 3", d, false, false, [192, 168, 56, 1]) == null);
            Assert(Accepted([10, 1, 1, 1]) && Accepted([172, 16, 0, 1]) && Accepted([172, 31, 0, 1]) && Accepted([192, 168, 0, 1]) && Accepted([100, 64, 0, 1]) && Accepted([100, 127, 0, 1]) && Accepted([26, 0, 0, 1]));
            Assert(!Accepted([25, 1, 1, 1]) && !Accepted([172, 15, 0, 1]) && !Accepted([172, 32, 0, 1]) && !Accepted([192, 169, 0, 1]) && !Accepted([100, 128, 0, 1]) && !Accepted([100, 63, 0, 1]) && !Accepted([190, 190, 1, 1]) && !Accepted([127, 0, 0, 1]));
            foreach (var name in new[] { Proxy, "UE4SS.dll", "override.txt" })
            { step = "otro cargador no se toca: " + name; k = Game("otro-" + name); File.WriteAllText(In(k, name), "ajeno"); full = Tree(k); var pasos = 0; Fails(() => Install(k, true, _ => pasos++)); Assert(pasos == 0); Is(k, "impide=OtherLoader"); Is(k, "mod=Missing"); Assert(Tree(k) == full); }
            step = "guía incluida"; Assert(Resource("ETBLAN.LEEME.txt").Contains(Version)); step = "carpeta equivocada"; Fails(() => Install(dir, true)); Fails(() => Install("", true)); Fails(() => Install("C:\\a|b\0c", true));
        }
        finally { foreach (var f in new DirectoryInfo(dir).EnumerateFileSystemInfos("*", SearchOption.AllDirectories)) f.Attributes = FileAttributes.Normal; Directory.Delete(dir, true); }
        if (report != null) File.WriteAllText(report, "Autopruebas del instalador " + Version + ": OK. " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\r\n");
    }
}

// Por qué no se pudo hacer algo. La ventana elige su pantalla con esto; el mensaje es para la línea de órdenes y para «Ver detalles».
enum Why { GameOpen, Folder, OtherLoader, OtherFolder, Link, List, Locked, Undone, Stuck, NotInstalled }
// About: el archivo, la carpeta o el detalle del que habla. Files: los que no se pudieron devolver a su estado (Stuck).
sealed class Refusal(Why reason, string message, string? about = null, string[]? files = null, Exception? inner = null) : Exception(message, inner)
{
    public Why Reason => reason; public string? About => about; public string[] Files => files ?? [];
}
sealed class UntestedBuildException() : Exception("Esta versión del juego no está probada con el mod. No se ha cambiado nada.");
