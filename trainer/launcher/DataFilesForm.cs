using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Timer = System.Windows.Forms.Timer;

internal sealed class DataFilesForm : Form
{
    private readonly UserDataFiles _files;
    private readonly Func<bool> _gameRunning;
    private readonly Action _logsCleared;
    private readonly Label _status = new Label();
    private readonly Timer _refresh = new Timer { Interval = 750 };
    private readonly ToolTip _tips = new ToolTip();
    private readonly System.Collections.Generic.List<Tuple<UserDataFile, Button>> _clearButtons = new System.Collections.Generic.List<Tuple<UserDataFile, Button>>();

    internal DataFilesForm(UserDataFiles files, Func<bool> gameRunning, Action logsCleared)
    {
        _files = files; _gameRunning = gameRunning; _logsCleared = logsCleared;
        Text = "配置与日志文件";
        Font = new Font("Microsoft YaHei", 9F);
        AutoScaleDimensions = new SizeF(96F, 96F); AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(1140, 430); MinimumSize = new Size(1060, 460);
        StartPosition = FormStartPosition.CenterParent;
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(14) };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 70));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        root.Controls.Add(new Label { Text = "下面显示的是本机实际完整路径，可复制或打开所在目录。\n" + files.Description, Dock = DockStyle.Fill }, 0, 0);
        var rows = new TableLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, ColumnCount = 5, RowCount = files.Items.Count };
        rows.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 134));
        rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 3; i++) rows.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        for (int i = 0; i < files.Items.Count; i++)
        {
            var file = files.Items[i];
            rows.RowStyles.Add(new RowStyle(SizeType.Absolute, 68));
            rows.Controls.Add(new Label { Text = file.Label, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, i);
            var path = new TextBox { Text = file.Path, ReadOnly = true, Multiline = true, WordWrap = true,
                ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, Margin = new Padding(2, 8, 8, 8) };
            _tips.SetToolTip(path, file.Path); rows.Controls.Add(path, 1, i);
            var open = RowButton("打开目录", () => OpenDirectory(file));
            var copy = RowButton("复制路径", () => { Clipboard.SetText(file.Path); Status("已复制：" + file.Label, false); });
            var clear = RowButton(file.IsLog ? "清理日志" : "清理配置", () => ClearFile(file));
            if (file.RequiresGameExit) _tips.SetToolTip(clear, "退出游戏后可清理，避免旧参数被写回。");
            rows.Controls.Add(open, 2, i); rows.Controls.Add(copy, 3, i); rows.Controls.Add(clear, 4, i);
            _clearButtons.Add(Tuple.Create(file, clear));
        }
        root.Controls.Add(rows, 0, 1);
        _status.Dock = DockStyle.Fill; _status.TextAlign = ContentAlignment.MiddleLeft;
        _status.Text = "仅清理你点击的具体文件，不删除游戏存档或整个目录。";
        root.Controls.Add(_status, 0, 2);
        var close = new Button { Text = "关闭", Width = 100, Height = 32, Anchor = AnchorStyles.Right };
        close.Click += (_, __) => Close(); root.Controls.Add(close, 0, 3); Controls.Add(root);
        _refresh.Tick += (_, __) => RefreshButtons();
        Shown += (_, __) => { RefreshButtons(); _refresh.Start(); };
        RefreshButtons();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _refresh.Dispose(); _tips.Dispose(); }
        base.Dispose(disposing);
    }
    private Button RowButton(string title, Action action)
    {
        var button = new Button { Text = title, Dock = DockStyle.Fill, Margin = new Padding(3, 16, 3, 14) };
        button.Click += (_, __) => { try { action(); } catch (Exception ex) { Status("未完成：" + ex.Message, true); } };
        return button;
    }
    private void RefreshButtons()
    {
        bool running = _gameRunning();
        foreach (var entry in _clearButtons) entry.Item2.Enabled = !entry.Item1.RequiresGameExit || !running;
    }
    private void Status(string message, bool error)
    { _status.Text = message; _status.ForeColor = error ? Color.Firebrick : Color.FromArgb(35, 90, 140); }
    private void OpenDirectory(UserDataFile file)
    {
        string directory = Path.GetDirectoryName(file.Path);
        Directory.CreateDirectory(directory);
        Process.Start(new ProcessStartInfo { FileName = directory, UseShellExecute = true });
    }
    private void ClearFile(UserDataFile file)
    {
        bool removed = _files.Clear(file.Key, _gameRunning());
        if (removed && file.IsLog) _logsCleared();
        // 成功提示只写界面，不能写回刚清理的日志文件。
        Status(removed ? "已清理：" + file.Path + (file.IsLog ? "；继续使用时可能生成新日志。" : "；下次启动游戏使用默认配置。") : "该路径目前没有文件，无需清理：" + file.Path, false);
        RefreshButtons();
    }

    internal static void SavePreview(UserDataFiles files, string output)
    {
        using (var form = new DataFilesForm(files, () => false, () => { }))
        {
            // 在屏幕外完成真实布局与控件句柄创建，预览过程不打扰用户。
            form.ShowInTaskbar = false; form.StartPosition = FormStartPosition.Manual;
            form.Location = new Point(-30000, -30000); form.Show();
            form.PerformLayout(); Application.DoEvents();
            using (var bitmap = new Bitmap(form.Width, form.Height))
            {
                form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, form.Size));
                bitmap.Save(output, System.Drawing.Imaging.ImageFormat.Png);
            }
            form.Close();
        }
    }
}
