using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Thronefall.Trainer;
using Timer = System.Windows.Forms.Timer;

internal sealed class MainForm : Form
{
    private readonly TextBox _gamePath = new TextBox();
    private readonly Button _browse = new Button();
    private readonly Button _start = new Button();
    private readonly Button _inject = new Button();
    private readonly Button _exit = new Button();
    private readonly Button _manageFiles = new Button();
    private readonly Label _status = new Label();
    private readonly TextBox _log = new TextBox();
    private readonly Timer _heartbeat = new Timer { Interval = 5000 };
    private readonly Timer _process = new Timer { Interval = 1000 };
    private string _payloadDir;
    private string _sessionId;
    private bool _closing;

    internal MainForm()
    {
        Text = "Thronefall 修改器 启动器 0.3.0";
        Font = new Font("Microsoft YaHei", 9F);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(780, 520);
        MinimumSize = new Size(700, 460);
        StartPosition = FormStartPosition.CenterScreen;
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

        var gameLabel = new Label
        {
            Text = "游戏目录",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = new Padding(0, 0, 8, 0)
        };
        _gamePath.Dock = DockStyle.Fill;
        _gamePath.Margin = new Padding(0, 6, 8, 6);
        _browse.Text = "浏览...";
        _browse.Dock = DockStyle.Fill;
        _browse.Margin = new Padding(0, 6, 0, 6);
        _browse.Click += (_, __) => BrowseGame();

        _status.Dock = DockStyle.Fill;
        _status.TextAlign = ContentAlignment.MiddleLeft;
        _status.Margin = new Padding(0, 2, 0, 2);
        _status.Text = "正在查找游戏目录...";

        _start.Text = "启动并注入";
        _start.Width = 140;
        _start.Height = 34;
        _start.Margin = new Padding(0, 0, 10, 0);
        _start.Click += (_, __) => StartGame();

        _inject.Text = "注入到运行中";
        _inject.Width = 140;
        _inject.Height = 34;
        _inject.Margin = new Padding(0, 0, 10, 0);
        _inject.Click += (_, __) => InjectRunning();

        _exit.Text = "退出并停用";
        _exit.Width = 140;
        _exit.Height = 34;
        _exit.Margin = new Padding(0);
        _exit.Click += (_, __) => CloseAndUndo();

        _manageFiles.Text = "配置与日志";
        _manageFiles.Width = 140; _manageFiles.Height = 34; _manageFiles.Margin = new Padding(10, 0, 0, 0);
        _manageFiles.Click += (_, __) => ManageDataFiles();

        _log.Dock = DockStyle.Fill;
        _log.Multiline = true;
        _log.ReadOnly = true;
        _log.ScrollBars = ScrollBars.Vertical;
        _log.BackColor = Color.White;
        _log.Margin = new Padding(0, 8, 0, 0);

        var pathRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Margin = new Padding(0) };
        pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96));
        pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96));
        pathRow.Controls.Add(gameLabel, 0, 0);
        pathRow.Controls.Add(_gamePath, 1, 0);
        pathRow.Controls.Add(_browse, 2, 0);

        var buttonRow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = new Padding(0),
            Padding = new Padding(0, 6, 0, 0)
        };
        buttonRow.Controls.Add(_start);
        buttonRow.Controls.Add(_inject);
        buttonRow.Controls.Add(_exit);
        buttonRow.Controls.Add(_manageFiles);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            Padding = new Padding(12, 10, 12, 10)
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.Controls.Add(pathRow, 0, 0);
        root.Controls.Add(_status, 0, 1);
        root.Controls.Add(buttonRow, 0, 2);
        root.Controls.Add(_log, 0, 3);
        Controls.Add(root);

        Load += (_, __) =>
        {
            string game = GameLocator.Find();
            if (!string.IsNullOrEmpty(game)) _gamePath.Text = game;
            UpdateStatus();
            Log(string.IsNullOrEmpty(game)
                ? "未自动找到游戏目录，请点击“浏览...”选择包含 thronefall.exe 的目录。"
                : "已找到游戏目录。启动或注入后按 Insert 打开面板；关闭启动器会停用全部功能。");
        };
        FormClosing += (_, e) =>
        {
            if (_closing) return;
            e.Cancel = true;
            CloseAndUndo();
        };
        _heartbeat.Tick += (_, __) => Heartbeat();
        _process.Tick += (_, __) => UpdateStatus();
    }

    private void ManageDataFiles()
    {
        string gameDirectory = null;
        try { if (ValidGameDir(out string selected)) gameDirectory = selected; } catch { }
        using (var dialog = new DataFilesForm(UserDataFiles.ForGame(gameDirectory), GameLocator.IsGameRunning, () => _log.Clear()))
        {
            dialog.Icon = Icon;
            dialog.ShowDialog(this);
        }
    }

    private void BrowseGame()
    {
        using (var dialog = new FolderBrowserDialog { Description = "选择包含 thronefall.exe 的游戏目录" })
        {
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            _gamePath.Text = NormalizeGameDir(dialog.SelectedPath);
            UpdateStatus();
        }
    }

    private static string NormalizeGameDir(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        string path = Path.GetFullPath(value.Trim().Trim('"'));
        string inner = Path.Combine(path, "thronefall");
        if (File.Exists(Path.Combine(inner, GameLocator.GameExe))) return inner;
        return path;
    }

    private bool ValidGameDir(out string gameDir)
    {
        gameDir = NormalizeGameDir(_gamePath.Text);
        return !string.IsNullOrEmpty(gameDir) && File.Exists(Path.Combine(gameDir, GameLocator.GameExe));
    }

    private void UpdateStatus()
    {
        bool valid = ValidGameDir(out _);
        bool running = GameLocator.IsGameRunning();
        if (!valid) _status.Text = "未找到有效的游戏目录，请选择包含 thronefall.exe 的目录。";
        else if (running) _status.Text = "游戏正在运行：可注入到当前进程；关闭启动器会停用全部功能。";
        else if (_payloadDir != null) _status.Text = "已注入。关闭启动器会停用功能，退出游戏后清理临时文件。";
        else _status.Text = "就绪。确认游戏已启动，或点击“启动并注入”。";
        _start.Enabled = valid && !running;
        _inject.Enabled = valid && running;
        _exit.Enabled = true;
    }

    private async void StartGame()
    {
        if (!ValidGameDir(out string gameDir))
        {
            MessageBox.Show(this, "请选择包含 thronefall.exe 的有效游戏目录。", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (GameLocator.IsGameRunning())
        {
            InjectRunning();
            return;
        }
        try
        {
            _start.Enabled = false;
            _inject.Enabled = false;
            _payloadDir = Payload.Extract();
            _sessionId = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            GameLocator.Launch(gameDir);
            Log("已请求启动游戏，等待进程...");
            Process process = await System.Threading.Tasks.Task.Run(() => WaitForProcess(120));
            if (process == null) throw new InvalidOperationException("游戏未在 120 秒内启动。");
            await InjectInto(process);
        }
        catch (Exception ex)
        {
            Fail(ex);
        }
    }

    private async void InjectRunning()
    {
        Process process = GameLocator.FindProcess();
        if (process == null)
        {
            MessageBox.Show(this, "没有检测到游戏进程。请先启动游戏。", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            UpdateStatus();
            return;
        }
        try
        {
            _start.Enabled = false;
            _inject.Enabled = false;
            if (_payloadDir == null) _payloadDir = Payload.Extract();
            if (_sessionId == null) _sessionId = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            await InjectInto(process);
        }
        catch (Exception ex)
        {
            Fail(ex);
        }
    }

    private async System.Threading.Tasks.Task InjectInto(Process process)
    {
        _start.Enabled = false;
        _inject.Enabled = false;
        string payload = _payloadDir;
        string sessionId = _sessionId;
        string summary = await System.Threading.Tasks.Task.Run(() => MonoBridge.Inject(process.Id, payload));
        if (_closing) return;
        Session.Write("running", sessionId, payload);
        _heartbeat.Start();
        _process.Start();
        Log("注入成功：" + summary);
        UpdateStatus();
    }

    private static Process WaitForProcess(int seconds)
    {
        for (int i = 0; i < seconds; i++)
        {
            Process process = GameLocator.FindProcess();
            if (process != null) return process;
            System.Threading.Thread.Sleep(1000);
        }
        return null;
    }

    private void Fail(Exception ex)
    {
        Log("注入失败：" + ex.Message);
        ShowLogTail();
        try { Payload.Delete(_payloadDir); } catch { }
        _payloadDir = null;
        _heartbeat.Stop();
        _process.Stop();
        UpdateStatus();
    }

    private void ShowLogTail()
    {
        try
        {
            if (!File.Exists(TrainerPaths.LogFile)) return;
            string[] lines = File.ReadAllLines(TrainerPaths.LogFile);
            int start = Math.Max(0, lines.Length - 20);
            for (int i = start; i < lines.Length; i++) Log("插件日志：" + lines[i]);
        }
        catch { }
    }

    private void Heartbeat()
    {
        if (_payloadDir == null) return;
        try { Session.Write("running", _sessionId, _payloadDir); }
        catch (Exception ex) { Log("心跳失败：" + ex.Message); }
    }

    private void CloseAndUndo()
    {
        if (_closing) return;
        _closing = true;
        _heartbeat.Stop();
        _process.Stop();

        if (_payloadDir != null)
        {
            try { Session.Write("closed", _sessionId, _payloadDir); } catch { }
            if (GameLocator.IsGameRunning())
            {
                try
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = Environment.ProcessPath,
                        Arguments = "--cleanup",
                        UseShellExecute = true,
                        WindowStyle = ProcessWindowStyle.Hidden
                    });
                    Log("游戏仍在运行：功能已停用，临时文件会在游戏退出后清理。");
                }
                catch (Exception ex)
                {
                    Log("启动清理进程失败：" + ex.Message);
                }
            }
            else
            {
                try { Payload.Delete(_payloadDir); Session.Clear(); Log("已删除临时文件。"); }
                catch (Exception ex) { Log("清理失败：" + ex.Message); }
            }
        }

        _payloadDir = null;
        Close();
    }

    private void Log(string message)
    {
        if (_log.Lines.Length > 400)
        {
            string[] lines = _log.Lines;
            var kept = new string[200];
            Array.Copy(lines, lines.Length - 200, kept, 0, 200);
            _log.Lines = kept;
        }
        _log.AppendText(DateTime.Now.ToString("HH:mm:ss") + "  " + message + Environment.NewLine);
        Program.LogToFile(message);
    }
}
