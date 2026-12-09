// [FIXED] Unity 宿主：生命周期、配置、日志、功能注册；不要在这里写游戏逻辑。
using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Thronefall.Trainer
{
    public sealed partial class TrainerBehaviour : MonoBehaviour
    {
        public const string Guid = "thronefall.trainer";
        public const string Name = "Thronefall 修改器";
        public const string Version = "0.4.0";

        internal static TrainerBehaviour Instance;
        internal bool GameplayAvailable => CoreCompatible && !_launcherSessionClosed;
        internal bool CoreCompatible { get; private set; }
        internal string CompatibilityError { get; private set; }
        internal TrainerConfig Config { get; private set; }
        internal List<ITrainerFeature> Features { get; private set; }
        internal readonly TrainerLog Logger = new TrainerLog("Thronefall.Trainer");

        private readonly Dictionary<string, Harmony> _groups = new Dictionary<string, Harmony>();
        private readonly Dictionary<string, string> _groupErrors = new Dictionary<string, string>();
        private float _nextErrorLog;
        private float _nextConfigFlush;

        internal static string ManagedDirectory => System.IO.Path.GetDirectoryName(typeof(UnityEngine.Object).Assembly.Location);

        private void Awake()
        {
            Instance = this;
            TrainerPaths.Ensure();
            TrainerLog.MirrorInfo = line => UnityEngine.Debug.Log(line);
            TrainerLog.MirrorWarning = line => UnityEngine.Debug.LogWarning(line);
            TrainerLog.MirrorError = line => UnityEngine.Debug.LogError(line);

            Config = new TrainerConfig(TrainerPaths.ConfigFile);
            try
            {
                Compatibility.CheckFiles(ManagedDirectory);
                CoreCompatible = true;
            }
            catch (Exception ex)
            {
                CompatibilityError = ex.Message;
                Logger.LogError(ex.Message);
            }

            Features = new List<ITrainerFeature>();
            var declared = GameProfile.CreateFeatures();
            if (declared != null)
                foreach (var feature in declared)
                    if (feature != null)
                    {
                        if (Features.Exists(existing => existing.Id == feature.Id)) throw new InvalidOperationException("重复的功能 Id：" + feature.Id);
                        Features.Add(feature);
                    }

            InitializeMenu();
            InitializeLauncherSession();
            InitializeFeatureStates();
            SceneManager.activeSceneChanged += SceneChanged;
            Logger.LogInfo(Name + " " + Version + " 已加载，热键=" + MenuHotkeyLabel + "；配置=" + Config.ConfigFilePath);
        }

        private void Update()
        {
            try
            {
                UpdateLauncherSession();
                UpdateMenu();
                if (CoreCompatible && !_launcherSessionClosed)
                {
                    RestoreSelectedFeatures();
                    GameAdapter.Tick();
                    foreach (var feature in Features) feature.Tick();
                }
                if (Config.Dirty && UnityEngine.Time.unscaledTime >= _nextConfigFlush)
                {
                    _nextConfigFlush = UnityEngine.Time.unscaledTime + 2f;
                    Config.Save();
                }
            }
            catch (Exception ex)
            {
                SetMenuVisible(false);
                _featureStates?.SetSuspended(true);
                DisableGameplay();
                _menuStatus = "运行异常，增强已停用：" + ex.Message;
                if (UnityEngine.Time.unscaledTime >= _nextErrorLog)
                {
                    _nextErrorLog = UnityEngine.Time.unscaledTime + 5f;
                    Logger.LogError(ex);
                }
            }
        }

        private bool HasGroup(string name) => _groups.ContainsKey(name);

        private bool TryInstall(string name, Action<Harmony> install)
        {
            if (!CoreCompatible || _groups.ContainsKey(name)) return _groups.ContainsKey(name);
            var harmony = new Harmony(Guid + "." + name);
            try
            {
                install(harmony);
                _groups.Add(name, harmony);
                return true;
            }
            catch (Exception ex)
            {
                HarmonyCompat.Unpatch(harmony, Guid + "." + name);
                _groupErrors[name] = name + "不可用：" + ex.Message;
                Logger.LogError(ex);
                return false;
            }
        }

        private void RemoveGroup(string name)
        {
            if (_groups.TryGetValue(name, out var harmony))
            {
                HarmonyCompat.Unpatch(harmony, Guid + "." + name);
                _groups.Remove(name);
            }
        }

        private void DisableGameplay()
        {
            if (_featureStates != null) _featureStates.ResetContext();
            else foreach (var feature in Features) feature.Disable();
            GameAdapter.DisableFeatures();
        }

        private void SceneChanged(Scene previous, Scene current)
        {
            SetMenuVisible(false);
            DisableGameplay();
        }

        private void OnDestroy()
        {
            SceneManager.activeSceneChanged -= SceneChanged;
            try { DisableGameplay(); }
            finally
            {
                try { Config?.Save(); } catch { }
                DisposeMenu();
                foreach (var pair in _groups) HarmonyCompat.Unpatch(pair.Value, Guid + "." + pair.Key);
                _groups.Clear();
                Instance = null;
            }
        }

        internal List<ITrainerFeature> FeaturesOnPage(string page)
        {
            var list = new List<ITrainerFeature>();
            foreach (var feature in Features) if (feature.Page == page) list.Add(feature);
            return list;
        }

        internal string RoleLabel
        {
            get
            {
                switch (RoleOverride.Effective(GameAdapter.Role))
                {
                    case NetworkRole.Singleplayer: return "单人";
                    case NetworkRole.Host: return "房主";
                    case NetworkRole.Client: return "客户端";
                    default: return "身份未知";
                }
            }
        }
    }
}
