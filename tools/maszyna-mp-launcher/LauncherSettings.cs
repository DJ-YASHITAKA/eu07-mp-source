using System.Globalization;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace MaszynaMpLauncher;

public sealed class LauncherSettings
{
    public string Host { get; set; } = "127.0.0.1";
    public int Port { get; set; } = 42400;
    public string Login { get; set; } = "";
    public string PasswordEnc { get; set; } = "";
    public bool RememberPassword { get; set; } = false;
    public string GameDir { get; set; } = "";
    public string Scenery { get; set; } = "";
    public string ServerDir { get; set; } = "";
    public string NodePath { get; set; } = "";
    public bool VerifyBeforeLaunch { get; set; } = true;
    public bool MinimizeAfterLaunch { get; set; } = true;
    public string Language { get; set; } = "en";
}

internal static class LauncherUtil
{
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static string QuoteArgument(string arg)
    {
        if (arg == null) arg = "";
        if (arg.Length > 0 && arg.IndexOfAny(new char[] { ' ', '\t', '\n', '\v', '"' }) < 0) return arg;
        var sb = new StringBuilder();
        sb.Append('"');
        int backslashes = 0;
        foreach (char c in arg)
        {
            if (c == '\\') backslashes++;
            else if (c == '"')
            {
                sb.Append('\\', backslashes * 2 + 1);
                sb.Append('"');
                backslashes = 0;
            }
            else
            {
                sb.Append('\\', backslashes);
                backslashes = 0;
                sb.Append(c);
            }
        }
        sb.Append('\\', backslashes * 2);
        sb.Append('"');
        return sb.ToString();
    }

    public static string BuildGameArguments(string host, int port, string login, string password, string scenery)
    {
        var sb = new StringBuilder();
        sb.Append("--host ").Append(QuoteArgument(host));
        sb.Append(" --port ").Append(port.ToString(CultureInfo.InvariantCulture));
        sb.Append(" --login ").Append(QuoteArgument(login));
        sb.Append(" --pass ").Append(QuoteArgument(password));
        if (!string.IsNullOrEmpty(scenery)) sb.Append(" -s ").Append(QuoteArgument(scenery));
        return sb.ToString();
    }

    public static string FindGameExe(string dir)
    {
        if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return null;
        FileInfo best = null;
        try
        {
            foreach (string f in Directory.EnumerateFiles(dir))
            {
                string n = Path.GetFileName(f).ToLowerInvariant();
                if (!n.StartsWith("eu07")) continue;
                if (n.Contains("starter") || n.Contains("bak") || n.Contains("wer") || n.Contains("launcher")) continue;
                string ext = Path.GetExtension(n);
                if (ext != ".exe" && ext != "") continue;
                var fi = new FileInfo(f);
                if (best == null || fi.LastWriteTime > best.LastWriteTime) best = fi;
            }
        }
        catch { }
        return best == null ? null : best.FullName;
    }

    public static string TryReadSceneryFromIni(string gameDir)
    {
        var candidates = new List<string>();
        string appdata = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        if (!string.IsNullOrEmpty(appdata)) candidates.Add(Path.Combine(Path.Combine(appdata, "MaSzyna"), "eu07.ini"));
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (!string.IsNullOrEmpty(home)) candidates.Add(Path.Combine(Path.Combine(Path.Combine(home, ".config"), "MaSzyna"), "eu07.ini"));
        if (!string.IsNullOrEmpty(gameDir)) candidates.Add(Path.Combine(gameDir, "eu07.ini"));

        foreach (string p in candidates)
        {
            try
            {
                if (!File.Exists(p)) continue;
                foreach (string raw in File.ReadAllLines(p))
                {
                    string line = raw.Trim();
                    if (line.Length < 12) continue;
                    if (!line.StartsWith("sceneryfile", StringComparison.OrdinalIgnoreCase)) continue;
                    string rest = line.Substring(11).Trim();
                    int c = rest.IndexOf("//", StringComparison.Ordinal);
                    if (c >= 0) rest = rest.Substring(0, c);
                    rest = rest.Trim().Trim('"');
                    if (rest.Length > 0) return rest;
                }
            }
            catch { }
        }
        return null;
    }

    public static string FindNodePath(string configured)
    {
        try
        {
            if (!string.IsNullOrEmpty(configured) && File.Exists(configured)) return configured;
            string path = Environment.GetEnvironmentVariable("PATH") ?? "";
            foreach (string d in path.Split(Path.PathSeparator))
            {
                if (d.Trim().Length == 0) continue;
                string p = Path.Combine(d.Trim(), RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "node.exe" : "node");
                if (File.Exists(p)) return p;
            }
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                foreach (string p in new[] { @"C:\Program Files\nodejs\node.exe", @"C:\Program Files (x86)\nodejs\node.exe" })
                    if (File.Exists(p)) return p;
            }
        }
        catch { }
        return null;
    }

    public static bool IsPortListening(string host, int port, int timeoutMs)
    {
        try
        {
            using var c = new TcpClient();
            IAsyncResult ar = c.BeginConnect(host, port, null, null);
            if (!ar.AsyncWaitHandle.WaitOne(timeoutMs)) return false;
            c.EndConnect(ar);
            return true;
        }
        catch { return false; }
    }

    public static string ProtectPassword(string plain)
    {
        if (string.IsNullOrEmpty(plain)) return "";
        byte[] data = Encoding.UTF8.GetBytes(plain);
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            try
            {
                byte[] enc = ProtectedData.Protect(data, null, DataProtectionScope.CurrentUser);
                return "dpapi:" + Convert.ToBase64String(enc);
            }
            catch { }
        }
        return Convert.ToBase64String(data);
    }

    public static string UnprotectPassword(string enc)
    {
        if (string.IsNullOrEmpty(enc)) return "";
        try
        {
            if (enc.StartsWith("dpapi:", StringComparison.Ordinal) && RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                byte[] data = Convert.FromBase64String(enc.Substring(6));
                byte[] plain = ProtectedData.Unprotect(data, null, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(plain);
            }
            if (enc.StartsWith("dpapi:", StringComparison.Ordinal)) return "";
            return Encoding.UTF8.GetString(Convert.FromBase64String(enc));
        }
        catch { return ""; }
    }

    public static LauncherSettings LoadSettings(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                var s = JsonSerializer.Deserialize<LauncherSettings>(File.ReadAllText(path, Encoding.UTF8));
                if (s != null)
                {
                    if (string.IsNullOrEmpty(s.Host)) s.Host = "127.0.0.1";
                    if (s.Port < 1 || s.Port > 65535) s.Port = 42400;
                    if (s.Language != "zh" && s.Language != "pl") s.Language = "en";
                    if (s.Login == null) s.Login = "";
                    if (s.Scenery == null) s.Scenery = "";
                    if (s.PasswordEnc == null) s.PasswordEnc = "";
                    if (s.GameDir == null) s.GameDir = "";
                    if (s.ServerDir == null) s.ServerDir = "";
                    if (s.NodePath == null) s.NodePath = "";
                    return s;
                }
            }
        }
        catch { }
        return new LauncherSettings();
    }

    public static void SaveSettings(string path, LauncherSettings settings)
    {
        File.WriteAllText(path, JsonSerializer.Serialize(settings, JsonOptions), new UTF8Encoding(false));
    }
}
