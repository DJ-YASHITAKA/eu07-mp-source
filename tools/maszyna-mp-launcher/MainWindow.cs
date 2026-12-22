using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;

namespace MaszynaMpLauncher;

public sealed class MainWindow : Window
{
    private readonly string _configPath;
    private readonly LauncherSettings _settings;
    private readonly List<(Control Control, string Key)> _staticTexts = new();

    private string _lang;
    private bool _langGuard;
    private bool _busy;
    private Process _serverProcess;

    private TextBox _txtHost;
    private NumericUpDown _nudPort;
    private TextBox _txtLogin;
    private TextBox _txtPassword;
    private CheckBox _chkRemember;
    private CheckBox _chkShowPassword;
    private CheckBox _chkVerify;
    private CheckBox _chkMinimize;
    private TextBox _txtGameDir;
    private TextBox _txtScenery;
    private TextBlock _lblExeInfo;
    private TextBlock _lblStatus;
    private TextBlock _lblLang;
    private TextBlock _lblTitle;
    private TextBlock _lblHint;
    private ComboBox _cmbLang;
    private Button _btnTest;
    private Button _btnBrowse;
    private Button _btnLaunch;
    private Button _btnStartServer;
    private Button _btnAdmin;
    private TextBox _txtLog;

    private static readonly IBrush Ink = new SolidColorBrush(Color.Parse("#1f2328"));
    private static readonly IBrush Muted = new SolidColorBrush(Color.Parse("#6b7280"));
    private static readonly IBrush Good = new SolidColorBrush(Color.Parse("#1a7f37"));
    private static readonly IBrush Bad = new SolidColorBrush(Color.Parse("#b3261e"));

    public MainWindow()
    {
        _configPath = Path.Combine(AppContext.BaseDirectory, "maszyna-mp-launcher.json");
        _settings = LauncherUtil.LoadSettings(_configPath);
        _lang = NormalizeLanguage(_settings.Language);

        I18n.Current = "zh";
        BuildUi();
        I18n.Current = _lang;
        ApplySettings();
        ApplyLanguage();

        Closing += (s, e) => SaveSettings(true);
    }

    private static string NormalizeLanguage(string s)
    {
        return (s == "zh" || s == "pl") ? s : "en";
    }

    private static string LangCode(int index)
    {
        return index == 1 ? "en" : (index == 2 ? "pl" : "zh");
    }

    private static int LangIndex(string code)
    {
        return code == "en" ? 1 : (code == "pl" ? 2 : 0);
    }

    // ---------- UI construction ----------

    private TextBlock MakeText(string key, double size = 13, FontWeight? weight = null, IBrush brush = null)
    {
        var t = new TextBlock
        {
            Text = I18n.T(key),
            FontSize = size,
            TextWrapping = TextWrapping.Wrap
        };
        if (weight.HasValue) t.FontWeight = weight.Value;
        if (brush != null) t.Foreground = brush;
        _staticTexts.Add((t, key));
        return t;
    }

    private Button MakeButton(string key, EventHandler<RoutedEventArgs> onClick)
    {
        var b = new Button { Content = I18n.T(key) };
        _staticTexts.Add((b, key));
        if (onClick != null) b.Click += onClick;
        return b;
    }

    private CheckBox MakeCheck(string key, EventHandler<RoutedEventArgs> onClick = null)
    {
        var c = new CheckBox { Content = I18n.T(key) };
        _staticTexts.Add((c, key));
        if (onClick != null) c.Click += onClick;
        return c;
    }

    private static T Mid<T>(T c) where T : Control
    {
        c.VerticalAlignment = VerticalAlignment.Center;
        return c;
    }

    private static StackPanel Row(params Control[] children)
    {
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Margin = new Thickness(0, 3, 0, 0)
        };
        foreach (var c in children)
        {
            c.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(c);
        }
        return row;
    }

    private static Border Divider()
    {
        return new Border
        {
            Height = 1,
            Background = new SolidColorBrush(Color.Parse("#d9d9d9")),
            Margin = new Thickness(0, 8, 0, 6)
        };
    }

    private void BuildUi()
    {
        Width = 720;
        Height = 650;
        MinWidth = 720;
        MinHeight = 600;
        MaxWidth = 1100;
        MaxHeight = 1000;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = new SolidColorBrush(Color.Parse("#f7f7f5"));

        var root = new StackPanel();

        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        var heading = new StackPanel { Spacing = 2 };
        _lblTitle = MakeText("MaSzyna 多人联机客户端", 19, FontWeight.SemiBold, Ink);
        heading.Children.Add(_lblTitle);
        header.Children.Add(heading);

        var langRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Top
        };
        _lblLang = new TextBlock { Text = "Language:", Foreground = Muted, VerticalAlignment = VerticalAlignment.Center, FontSize = 12 };
        langRow.Children.Add(_lblLang);
        _cmbLang = new ComboBox { Width = 100, ItemsSource = new[] { "中文", "English", "Polski" } };
        _cmbLang.SelectionChanged += OnLanguageChanged;
        langRow.Children.Add(_cmbLang);
        Grid.SetColumn(langRow, 1);
        header.Children.Add(langRow);
        root.Children.Add(header);
        root.Children.Add(Divider());

        root.Children.Add(MakeText("服务器", 14, FontWeight.SemiBold));
        _txtHost = new TextBox { Width = 180 };
        _nudPort = new NumericUpDown { Width = 140, Minimum = 1, Maximum = 65535, Value = 42400, Increment = 1 };
        _btnTest = MakeButton("测试登录", OnTestClick);
        _btnTest.MinWidth = 110;
        root.Children.Add(Row(MakeText("地址"), _txtHost, MakeText("端口"), _nudPort, _btnTest));

        root.Children.Add(Divider());

        root.Children.Add(MakeText("账号", 14, FontWeight.SemiBold));
        _txtLogin = new TextBox { Width = 160 };
        _txtPassword = new TextBox { Width = 160, PasswordChar = '●' };
        _chkShowPassword = MakeCheck("显示密码", OnShowPasswordClick);
        root.Children.Add(Row(MakeText("账号"), _txtLogin, MakeText("密码"), _txtPassword, _chkShowPassword));

        _chkRemember = MakeCheck("记住密码（本机加密保存）");
        _chkVerify = MakeCheck("启动前验证登录");
        _chkMinimize = MakeCheck("启动后最小化启动器");
        root.Children.Add(Row(_chkRemember));
        root.Children.Add(Row(_chkVerify, _chkMinimize));

        root.Children.Add(Divider());

        root.Children.Add(MakeText("游戏", 14, FontWeight.SemiBold));
        _txtGameDir = new TextBox { Width = 480 };
        _btnBrowse = MakeButton("浏览...", OnBrowseClick);
        root.Children.Add(Row(MakeText("游戏目录"), _txtGameDir, _btnBrowse));

        _txtScenery = new TextBox { Width = 220 };
        _lblHint = MakeText("留空 = 使用 eu07.ini 的 sceneryfile", 12, null, Muted);
        root.Children.Add(Row(MakeText("场景（可选）"), _txtScenery, _lblHint));

        _lblExeInfo = new TextBlock { Text = "", FontSize = 12, Foreground = Muted, Margin = new Thickness(0, 4, 0, 0), TextWrapping = TextWrapping.Wrap };
        root.Children.Add(_lblExeInfo);

        _btnStartServer = MakeButton("启动本地服务器", OnStartServerClick);
        _btnAdmin = MakeButton("打开管理员面板 (端口 5000)", OnAdminClick);
        root.Children.Add(Row(_btnStartServer, _btnAdmin));

        root.Children.Add(Divider());

        var launchRow = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        _btnLaunch = MakeButton("启动游戏并登录", OnLaunchClick);
        _btnLaunch.Classes.Add("accent");
        _btnLaunch.FontSize = 15;
        _btnLaunch.FontWeight = FontWeight.SemiBold;
        _btnLaunch.MinHeight = 40;
        _btnLaunch.MinWidth = 230;
        _btnLaunch.HorizontalContentAlignment = HorizontalAlignment.Center;
        launchRow.Children.Add(_btnLaunch);

        _lblStatus = new TextBlock
        {
            Text = "",
            Foreground = Muted,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(12, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            FontSize = 12
        };
        Grid.SetColumn(_lblStatus, 1);
        launchRow.Children.Add(_lblStatus);
        root.Children.Add(launchRow);

        root.Children.Add(Divider());
        root.Children.Add(MakeText("状态 / 日志", 14, FontWeight.SemiBold));

        _txtLog = new TextBox
        {
            MinHeight = 100,
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.NoWrap,
            FontFamily = new FontFamily("Consolas"),
            FontSize = 12,
            Margin = new Thickness(0, 4, 0, 0)
        };
        ScrollViewer.SetVerticalScrollBarVisibility(_txtLog, ScrollBarVisibility.Auto);
        ScrollViewer.SetHorizontalScrollBarVisibility(_txtLog, ScrollBarVisibility.Auto);

        var outer = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*"),
            Margin = new Thickness(12, 8, 12, 8)
        };
        outer.Children.Add(root);
        Grid.SetRow(_txtLog, 1);
        outer.Children.Add(_txtLog);
        Content = outer;
    }

    // ---------- settings ----------

    private void ApplySettings()
    {
        _txtHost.Text = _settings.Host;
        _nudPort.Value = Math.Clamp(_settings.Port, 1, 65535);
        _txtLogin.Text = _settings.Login;
        _chkRemember.IsChecked = _settings.RememberPassword;
        if (_settings.RememberPassword && !string.IsNullOrEmpty(_settings.PasswordEnc))
            _txtPassword.Text = LauncherUtil.UnprotectPassword(_settings.PasswordEnc);
        _txtGameDir.Text = _settings.GameDir;
        _txtScenery.Text = _settings.Scenery;
        _chkVerify.IsChecked = _settings.VerifyBeforeLaunch;
        _chkMinimize.IsChecked = _settings.MinimizeAfterLaunch;
        _chkShowPassword.IsChecked = false;
        _txtPassword.PasswordChar = '●';

        _langGuard = true;
        _cmbLang.SelectedIndex = LangIndex(_lang);
        _langGuard = false;
    }

    private void SaveSettings(bool quiet)
    {
        try
        {
            _settings.Host = _txtHost.Text?.Trim() ?? "";
            _settings.Port = (int)(_nudPort.Value ?? 42400);
            _settings.Login = _txtLogin.Text?.Trim() ?? "";
            _settings.RememberPassword = _chkRemember.IsChecked == true;
            _settings.PasswordEnc = _settings.RememberPassword ? LauncherUtil.ProtectPassword(_txtPassword.Text ?? "") : "";
            _settings.GameDir = _txtGameDir.Text?.Trim() ?? "";
            _settings.Scenery = _txtScenery.Text?.Trim() ?? "";
            _settings.VerifyBeforeLaunch = _chkVerify.IsChecked == true;
            _settings.MinimizeAfterLaunch = _chkMinimize.IsChecked == true;
            _settings.Language = _lang;
            LauncherUtil.SaveSettings(_configPath, _settings);
        }
        catch (Exception ex)
        {
            if (!quiet) AppendLog(I18n.T("保存设置失败: ") + ex.Message);
        }
    }

    // ---------- language ----------

    private void OnLanguageChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_langGuard) return;
        if (_cmbLang.SelectedIndex < 0) return;
        string code = LangCode(_cmbLang.SelectedIndex);
        if (code == _lang) return;
        _lang = code;
        I18n.Current = _lang;
        ApplyLanguage();
        SaveSettings(true);
    }

    private void ApplyLanguage()
    {
        I18n.Current = _lang;
        foreach (var item in _staticTexts)
        {
            string text = I18n.T(item.Key);
            if (item.Control is TextBlock tb) tb.Text = text;
            else if (item.Control is ContentControl cc) cc.Content = text;
        }
        Title = I18n.T("MaSzyna 多人联机客户端");
        _lblLang.Text = _lang == "zh" ? "语言:" : (_lang == "pl" ? "Język:" : "Language:");
        _langGuard = true;
        _cmbLang.SelectedIndex = LangIndex(_lang);
        _langGuard = false;

        _lblStatus.Foreground = Muted;
        _lblStatus.Text = I18n.T("就绪。填写账号后点「测试登录」，或直接点「启动游戏并登录」。");
        UpdateExeInfo();
    }

    // ---------- small helpers ----------

    private void AppendLog(string line)
    {
        if (_txtLog == null) return;
        _txtLog.Text = (_txtLog.Text ?? "") + "[" + DateTime.Now.ToString("HH:mm:ss") + "] " + line + Environment.NewLine;
        string text = _txtLog.Text ?? "";
        _txtLog.CaretIndex = text.Length;
        int lastLine = 0;
        foreach (char c in text) if (c == '\n') lastLine++;
        _txtLog.ScrollToLine(lastLine);
    }

    private void SetStatus(string text, bool error)
    {
        _lblStatus.Text = text;
        _lblStatus.Foreground = error ? Bad : Muted;
    }

    private void Fail(string message)
    {
        SetStatus(message, true);
        AppendLog(message);
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        _btnTest.IsEnabled = !busy;
        _btnLaunch.IsEnabled = !busy;
        _btnStartServer.IsEnabled = !busy;
        _btnBrowse.IsEnabled = !busy;
    }

    private void OnShowPasswordClick(object sender, RoutedEventArgs e)
    {
        _txtPassword.PasswordChar = _chkShowPassword.IsChecked == true ? '\0' : '●';
    }

    private void UpdateExeInfo()
    {
        try
        {
            string dir = _txtGameDir.Text?.Trim() ?? "";
            if (dir.Length == 0)
            {
                _lblExeInfo.Text = I18n.T("将在游戏目录中查找最新的 eu07*.exe");
                _lblExeInfo.Foreground = Muted;
                return;
            }
            if (!Directory.Exists(dir))
            {
                _lblExeInfo.Text = I18n.T("游戏目录不存在: ") + dir;
                _lblExeInfo.Foreground = Bad;
                return;
            }
            string exe = LauncherUtil.FindGameExe(dir);
            if (exe == null)
            {
                _lblExeInfo.Text = I18n.T("未在游戏目录里找到 eu07*.exe");
                _lblExeInfo.Foreground = Bad;
                return;
            }
            var fi = new FileInfo(exe);
            _lblExeInfo.Text = I18n.T("将启动: ") + fi.Name + "    (" + fi.LastWriteTime.ToString("yyyy-MM-dd HH:mm") + ")";
            _lblExeInfo.Foreground = Good;
        }
        catch (Exception ex)
        {
            _lblExeInfo.Text = I18n.T("检查游戏目录出错: ") + ex.Message;
            _lblExeInfo.Foreground = Bad;
        }
    }

    private string GetProbeScenery()
    {
        string manual = _txtScenery.Text?.Trim() ?? "";
        if (manual.Length > 0) return manual;
        string ini = LauncherUtil.TryReadSceneryFromIni(_txtGameDir.Text?.Trim() ?? "");
        if (!string.IsNullOrEmpty(ini)) return ini;
        return "probe";
    }

    private bool ValidateConnection(out string host, out int port, out string login, out string password)
    {
        host = _txtHost.Text?.Trim() ?? "";
        port = (int)(_nudPort.Value ?? 42400);
        login = _txtLogin.Text?.Trim() ?? "";
        password = _txtPassword.Text ?? "";

        if (host.Length == 0)
        {
            Fail(I18n.T("请填写服务器地址（本机服务器填 127.0.0.1）。"));
            _txtHost.Focus();
            return false;
        }
        if (login.Length == 0)
        {
            Fail(I18n.T("请填写账号。"));
            _txtLogin.Focus();
            return false;
        }
        if (password.Length == 0)
        {
            Fail(I18n.T("请填写密码。"));
            _txtPassword.Focus();
            return false;
        }
        return true;
    }

    private void ShowProbeResult(ProbeResult res)
    {
        if (res.Ok)
        {
            string roleText = res.Role == "dispatcher" ? I18n.T("调度员 (dyżurny ruchu)") : I18n.T("司机");
            string who = res.Players.Count == 0 ? I18n.T("没有其他人") : string.Join(", ", res.Players.ToArray());
            AppendLog(I18n.T("登录成功: 角色=") + roleText + (res.Muted ? I18n.T(" [已静音]") : "") + I18n.T(" | 场景房间=") + res.Scenery);
            AppendLog(I18n.T("同房间在线玩家: ") + who);
            _lblStatus.Foreground = Good;
            _lblStatus.Text = I18n.T("登录成功 · ") + roleText + I18n.T(" · 同房间 ") + res.Players.Count + I18n.T(" 人");
        }
        else
        {
            AppendLog(I18n.T("登录失败: ") + res.Text);
            _lblStatus.Foreground = Bad;
            _lblStatus.Text = I18n.T("登录失败: ") + res.Text;
        }
    }

    // ---------- event handlers ----------

    private async void OnTestClick(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        if (!ValidateConnection(out string host, out int port, out string login, out string pwd)) return;

        string scenery = GetProbeScenery();
        SetBusy(true);
        _lblStatus.Foreground = Muted;
        _lblStatus.Text = I18n.T("正在连接并验证登录...");
        AppendLog(I18n.T("正在连接 ") + host + ":" + port + I18n.T(" ，验证账号 \"") + login + "\" ...");
        ProbeResult res = await ServerProbe.RunAsync(host, port, login, pwd, scenery, 8000);
        SetBusy(false);
        ShowProbeResult(res);
        SaveSettings(true);
    }

    private async void OnBrowseClick(object sender, RoutedEventArgs e)
    {
        try
        {
            var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = I18n.T("选择 MaSzyna 游戏目录（里面有 eu07*.exe 和 eu07.ini）"),
                AllowMultiple = false
            });
            foreach (var folder in folders)
            {
                string path = folder.TryGetLocalPath();
                if (!string.IsNullOrEmpty(path))
                {
                    _txtGameDir.Text = path;
                    UpdateExeInfo();
                }
                break;
            }
        }
        catch (Exception ex)
        {
            AppendLog(I18n.T("出错: ") + ex.Message);
        }
    }

    private async void OnLaunchClick(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        if (!ValidateConnection(out string host, out int port, out string login, out string pwd)) return;

        string dir = _txtGameDir.Text?.Trim() ?? "";
        if (dir.Length == 0 || !Directory.Exists(dir))
        {
            Fail(I18n.T("游戏目录不存在:\r\n") + dir);
            return;
        }
        string exe = LauncherUtil.FindGameExe(dir);
        if (exe == null)
        {
            Fail(I18n.T("没有在游戏目录里找到 eu07*.exe。\r\n请确认目录选对了。"));
            return;
        }

        if (_chkVerify.IsChecked == true)
        {
            string scenery = GetProbeScenery();
            SetBusy(true);
            _lblStatus.Foreground = Muted;
            _lblStatus.Text = I18n.T("启动前验证登录...");
            AppendLog(I18n.T("启动前验证登录 \"") + login + "\" ...");
            ProbeResult res = await ServerProbe.RunAsync(host, port, login, pwd, scenery, 8000);
            SetBusy(false);
            ShowProbeResult(res);
            if (!res.Ok)
            {
                AppendLog(I18n.T("登录验证没有通过，未启动游戏:\r\n") + res.Text);
                return;
            }
        }

        try
        {
            SaveSettings(true);
            var psi = new ProcessStartInfo
            {
                FileName = exe,
                Arguments = LauncherUtil.BuildGameArguments(host, port, login, pwd, _txtScenery.Text?.Trim() ?? ""),
                WorkingDirectory = dir,
                UseShellExecute = false
            };
            Process.Start(psi);
            AppendLog(I18n.T("已启动游戏: ") + Path.GetFileName(exe));
            AppendLog(I18n.T("连接: ") + host + ":" + port + I18n.T("  账号: ") + login);
            _lblStatus.Foreground = Good;
            _lblStatus.Text = I18n.T("已启动游戏。游戏窗口打开后...");
            if (_chkMinimize.IsChecked == true)
                WindowState = WindowState.Minimized;
        }
        catch (Exception ex)
        {
            Fail(I18n.T("启动游戏失败: ") + ex.Message);
        }
    }

    private async void OnStartServerClick(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        int port = (int)(_nudPort.Value ?? 42400);
        if (LauncherUtil.IsPortListening("127.0.0.1", port, 400))
        {
            Fail(I18n.T("端口 ") + port + I18n.T(" 已经在监听，服务器可能已经在运行了。"));
            return;
        }

        string serverDir = _settings.ServerDir;
        if (string.IsNullOrEmpty(serverDir) || !Directory.Exists(serverDir))
        {
            Fail(I18n.T("找不到本地服务器目录:\r\n") + serverDir + I18n.T("\r\n可以编辑 maszyna-mp-launcher.json 里的 ServerDir。"));
            return;
        }

        string node = LauncherUtil.FindNodePath(_settings.NodePath);
        if (node == null)
        {
            Fail(I18n.T("找不到 node.exe。\r\n请确认 Node.js 已安装，或编辑 maszyna-mp-launcher.json 里的 NodePath。"));
            return;
        }

        try
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                string cmdArgs = "/k title MaSzyna MP Server && cd /d \"" + serverDir + "\" && \"" + node + "\" src\\index.js";
                Process.Start(new ProcessStartInfo("cmd.exe", cmdArgs) { UseShellExecute = true, WorkingDirectory = serverDir });
            }
            else
            {
                var psi = new ProcessStartInfo
                {
                    FileName = node,
                    Arguments = "src/index.js",
                    WorkingDirectory = serverDir,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                _serverProcess = new Process { StartInfo = psi, EnableRaisingEvents = true };
                _serverProcess.OutputDataReceived += (s, ev) =>
                {
                    if (ev.Data != null) Avalonia.Threading.Dispatcher.UIThread.Post(() => AppendLog("[srv] " + ev.Data));
                };
                _serverProcess.ErrorDataReceived += (s, ev) =>
                {
                    if (ev.Data != null) Avalonia.Threading.Dispatcher.UIThread.Post(() => AppendLog("[srv] " + ev.Data));
                };
                _serverProcess.Start();
                _serverProcess.BeginOutputReadLine();
                _serverProcess.BeginErrorReadLine();
            }

            AppendLog(I18n.T("正在启动本地服务器（新窗口）..."));
            _lblStatus.Foreground = Muted;
            _lblStatus.Text = I18n.T("正在等待本地服务器启动...");
            SetBusy(true);
            bool up = false;
            for (int i = 0; i < 30; i++)
            {
                await Task.Delay(500);
                if (LauncherUtil.IsPortListening("127.0.0.1", port, 300)) { up = true; break; }
            }
            SetBusy(false);
            if (up)
            {
                AppendLog(I18n.T("本地服务器已启动，可以点「测试登录」了。"));
                _lblStatus.Foreground = Good;
                _lblStatus.Text = I18n.T("本地服务器已启动。现在可以测试登录 / 启动游戏。");
            }
            else
            {
                AppendLog(I18n.T("等待本地服务器端口超时，请看弹出的服务器窗口里有什么报错。"));
                _lblStatus.Foreground = Bad;
                _lblStatus.Text = I18n.T("本地服务器没有响应，请看服务器窗口。");
            }
        }
        catch (Exception ex)
        {
            SetBusy(false);
            Fail(I18n.T("启动本地服务器失败:\r\n") + ex.Message);
        }
    }

    private void OnAdminClick(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo("http://127.0.0.1:5000/") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            AppendLog(I18n.T("打开管理员面板失败: ") + ex.Message);
        }
    }
}
