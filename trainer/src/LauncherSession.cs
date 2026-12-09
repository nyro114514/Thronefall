// [FIXED] 启动器会话守卫：启动器关闭或心跳超时后自动停用全部功能。
using System;
using System.Globalization;
using System.IO;

namespace Thronefall.Trainer
{
    public sealed partial class TrainerBehaviour
    {
        private string _launcherSessionFile;
        private bool _launcherSessionSeen;
        private bool _launcherSessionClosed;
        private float _launcherSessionNextCheck;

        private void InitializeLauncherSession()
        {
            try { _launcherSessionFile = TrainerPaths.SessionFile; }
            catch (Exception ex) { Logger.LogWarning("无法定位启动器会话文件：" + ex.Message); }
        }

        private void UpdateLauncherSession()
        {
            if (string.IsNullOrEmpty(_launcherSessionFile)) return;
            if (UnityEngine.Time.unscaledTime < _launcherSessionNextCheck) return;
            _launcherSessionNextCheck = UnityEngine.Time.unscaledTime + 0.5f;
            bool closed = false;
            try
            {
                if (!File.Exists(_launcherSessionFile))
                {
                    closed = _launcherSessionSeen;
                }
                else
                {
                    _launcherSessionSeen = true;
                    string state = null;
                    long heartbeat = 0;
                    foreach (var line in File.ReadAllLines(_launcherSessionFile))
                    {
                        if (line.StartsWith("state=", StringComparison.Ordinal)) state = line.Substring(6).Trim();
                        else if (line.StartsWith("heartbeat=", StringComparison.Ordinal))
                            long.TryParse(line.Substring(10).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out heartbeat);
                    }
                    if (string.Equals(state, "closed", StringComparison.OrdinalIgnoreCase)) closed = true;
                    else if (string.Equals(state, "running", StringComparison.OrdinalIgnoreCase))
                    {
                        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                        closed = heartbeat <= 0 || now - heartbeat > 20;
                    }
                }
            }
            catch (Exception ex)
            {
                if (UnityEngine.Time.unscaledTime >= _nextErrorLog)
                {
                    _nextErrorLog = UnityEngine.Time.unscaledTime + 5f;
                    Logger.LogWarning("读取启动器会话失败：" + ex.Message);
                }
                return;
            }
            if (closed && !_launcherSessionClosed)
            {
                _launcherSessionClosed = true;
                try { SetMenuVisible(false); } catch { }
                try { DisableGameplay(); } catch (Exception ex) { Logger.LogError(ex); }
                _menuStatus = "启动器已关闭，全部增强已停用。";
                Logger.LogInfo(_menuStatus);
            }
            else if (!closed && _launcherSessionClosed)
            {
                _launcherSessionClosed = false;
                _menuStatus = "启动器会话已恢复。";
            }
        }
    }
}
