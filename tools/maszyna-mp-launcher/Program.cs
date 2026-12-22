using Avalonia;
using System.Text;

namespace MaszynaMpLauncher;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "--selftest") return SelfTest(args);
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        return 0;
    }

    // --selftest <outfile> <host> <port> <login> <password> [scenery]
    private static int SelfTest(string[] args)
    {
        try
        {
            if (args.Length < 6) return 2;
            string outfile = args[1];
            int port = int.Parse(args[3]);
            string scenery = args.Length > 6 ? args[6] : "probe";
            ProbeResult r = ServerProbe.RunAsync(args[2], port, args[4], args[5], scenery, 8000).GetAwaiter().GetResult();
            var sb = new System.Text.StringBuilder();
            sb.AppendLine(r.Ok ? "OK" : "FAIL");
            sb.AppendLine("text=" + r.Text);
            sb.AppendLine("role=" + r.Role);
            sb.AppendLine("muted=" + (r.Muted ? "true" : "false"));
            sb.AppendLine("scenery=" + r.Scenery);
            sb.AppendLine("dispatcherCount=" + r.DispatcherCount);
            sb.AppendLine("players=" + string.Join(",", r.Players.ToArray()));
            File.WriteAllText(outfile, sb.ToString(), new UTF8Encoding(false));
            return r.Ok ? 0 : 1;
        }
        catch (Exception ex)
        {
            try { File.WriteAllText(args.Length > 1 ? args[1] : "selftest-error.txt", "EXCEPTION " + ex); }
            catch { }
            return 3;
        }
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .LogToTrace();
}
