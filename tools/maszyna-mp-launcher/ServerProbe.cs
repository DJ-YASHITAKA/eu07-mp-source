using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace MaszynaMpLauncher;

public sealed class ProbeResult
{
    public bool Ok;
    public string Text = "";
    public string Role = "driver";
    public bool Muted;
    public int DispatcherCount;
    public string Scenery = "";
    public List<string> Players = new List<string>();
}

internal static class ServerProbe
{
    public static async Task<ProbeResult> RunAsync(string host, int port, string login, string password, string scenery, int timeoutMs)
    {
        var result = new ProbeResult();
        using var ws = new ClientWebSocket();
        try { ws.Options.Proxy = null; } catch { }
        using var cts = new CancellationTokenSource(timeoutMs);
        try
        {
            try
            {
                await ws.ConnectAsync(new Uri("ws://" + host + ":" + port + "/"), cts.Token);
            }
            catch (Exception ex)
            {
                result.Text = I18n.T("连接服务器失败: ") + ex.Message;
                return result;
            }

            var auth = new Dictionary<string, object>
            {
                ["type"] = "auth",
                ["login"] = login,
                ["password"] = password,
                ["scenery"] = scenery
            };
            byte[] bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(auth));
            await ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, cts.Token);

            byte[] buffer = new byte[65536];
            while (true)
            {
                using var ms = new MemoryStream();
                WebSocketReceiveResult rr;
                do
                {
                    rr = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), cts.Token);
                    if (rr.MessageType == WebSocketMessageType.Close)
                    {
                        result.Text = I18n.T("服务器关闭了连接") + (rr.CloseStatus.HasValue ? " (" + rr.CloseStatusDescription + ")" : "");
                        return result;
                    }
                    ms.Write(buffer, 0, rr.Count);
                } while (!rr.EndOfMessage);

                string text = Encoding.UTF8.GetString(ms.ToArray());
                JsonDocument doc;
                try { doc = JsonDocument.Parse(text); }
                catch { continue; }

                using (doc)
                {
                    var root = doc.RootElement;
                    if (root.ValueKind != JsonValueKind.Object) continue;
                    if (!root.TryGetProperty("type", out var typeEl) || typeEl.ValueKind != JsonValueKind.String) continue;
                    string type = typeEl.GetString() ?? "";

                    if (type == "auth_ok")
                    {
                        result.Ok = true;
                        result.Role = Str(root, "role", "driver");
                        result.Muted = Bool(root, "muted");
                        result.Scenery = Str(root, "scenery", scenery);
                        result.DispatcherCount = Int(root, "dispatcherCount");
                        if (root.TryGetProperty("players", out var playersEl) && playersEl.ValueKind == JsonValueKind.Array)
                        {
                            foreach (var it in playersEl.EnumerateArray())
                            {
                                if (it.ValueKind == JsonValueKind.Object && it.TryGetProperty("login", out var le) && le.ValueKind == JsonValueKind.String)
                                    result.Players.Add(le.GetString() ?? "");
                            }
                        }
                        result.Text = I18n.T("登录成功");
                        break;
                    }
                    if (type == "auth_error")
                    {
                        result.Text = Str(root, "reason", I18n.T("认证失败"));
                        return result;
                    }
                }
            }

            try
            {
                using var closeCts = new CancellationTokenSource(1500);
                await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "probe", closeCts.Token);
            }
            catch { }
            return result;
        }
        catch (OperationCanceledException)
        {
            result.Text = I18n.T("超时：服务器没有响应");
            return result;
        }
        catch (Exception ex)
        {
            result.Text = I18n.T("出错: ") + ex.Message;
            return result;
        }
        finally
        {
            try { ws.Abort(); } catch { }
        }
    }

    private static string Str(JsonElement root, string name, string fallback)
    {
        if (root.TryGetProperty(name, out var e) && e.ValueKind == JsonValueKind.String)
            return e.GetString() ?? fallback;
        return fallback;
    }

    private static bool Bool(JsonElement root, string name)
    {
        if (root.TryGetProperty(name, out var e) && (e.ValueKind == JsonValueKind.True || e.ValueKind == JsonValueKind.False))
            return e.GetBoolean();
        return false;
    }

    private static int Int(JsonElement root, string name)
    {
        if (root.TryGetProperty(name, out var e) && e.ValueKind == JsonValueKind.Number && e.TryGetInt32(out var v))
            return v;
        return 0;
    }
}
