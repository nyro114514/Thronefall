#if THRONEFALL_BONUS_DIAG
// 仅本机诊断构建：一次性场景/对象信息，命令只接受已存在的LevelInfo场景。
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Thronefall.Trainer
{
    internal static partial class GameAdapter
    {
        private static float _diagNext, _diagDumpAt;
        private static bool _diagStarted;
        private static string DiagPath => Path.Combine(TrainerPaths.DataDirectory, "bonus-diagnostics.txt");
        private static string CommandPath => Path.Combine(TrainerPaths.DataDirectory, "bonus-diagnostic-command.txt");
        static partial void RunChecks()
        {
            if (Time.unscaledTime < _diagNext) return;
            _diagNext = Time.unscaledTime + 1f;
            try
            {
                if (!_diagStarted)
                {
                    QualitySettings.vSyncCount = 0; Application.targetFrameRate = 30;
                    _diagStarted = true; File.WriteAllText(DiagPath, "BONUS DIAGNOSTICS\n"); DumpBonusState();
                }
                if (_diagDumpAt > 0 && Time.unscaledTime >= _diagDumpAt) { _diagDumpAt = 0; DumpBonusState(); }
                if (!File.Exists(CommandPath)) return;
                string command = File.ReadAllText(CommandPath).Trim(); File.Delete(CommandPath);
                if (command == "dump") DumpBonusState();
                else if (command == "exercise") TrainerBehaviour.Instance.StartCoroutine(ExerciseBonus());
                else if (command == "select")
                {
                    GameApi.Method("SceneTransitionManager", "TransitionFromNullToLevelSelect", typeof(void)).Invoke(ReadStatic("SceneTransitionManager", "instance"), null);
                    _diagDumpAt = Time.unscaledTime + 8;
                }
                else if (command.StartsWith("load=", StringComparison.Ordinal))
                {
                    string scene = command.Substring(5); object chosen = null;
                    foreach (var info in Infos()) if ((string)Read(info, "sceneName") == scene) chosen = info;
                    if (chosen == null) throw new InvalidOperationException("不是已登记的关卡：" + scene);
                    var perks = ReadStatic("PerkManager", "instance");
                    var equipped = (IList)perks.GetType().GetProperty("CurrentlyEquipped").GetValue(perks);
                    var preset = (IList)Read(chosen, "fixedLoadout");
                    if (preset.Count > 0) { equipped.Clear(); foreach (var item in preset) equipped.Add(item); }
                    var mode = GameApi.Type("LocalGamestate").GetProperty("SelectedGameMode"); mode.SetValue(null, Enum.Parse(mode.PropertyType, "Classic"));
                    GameApi.Method("SceneTransitionManager", "TransitionFromNullToLevel", typeof(void), typeof(string))
                        .Invoke(ReadStatic("SceneTransitionManager", "instance"), new object[] { scene });
                    File.AppendAllText(DiagPath, "LOAD " + scene + "\n"); _diagDumpAt = Time.unscaledTime + 10;
                }
            }
            catch (Exception ex) { File.AppendAllText(DiagPath, "ERROR " + ex + "\n"); }
        }
        private static object ReadStatic(string type, string name) => GameApi.Type(type).GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
        private static object Read(object target, string name)
        {
            if (target == null) return null;
            for (var type = target.GetType(); type != null; type = type.BaseType)
            {
                var field = type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (field != null) return field.GetValue(target);
            }
            return null;
        }
        private static IEnumerable<object> Infos()
        {
            var manager = ReadStatic("LevelProgressManager", "instance");
            if (manager == null) yield break;
            foreach (var info in (IEnumerable)Read(manager, "levelInfos")) yield return info;
        }
        private static string PathOf(object value)
        {
            if (!(value is Component component) || !component) return value == null ? "null" : value.GetType().Name;
            string path = component.name;
            for (var parent = component.transform.parent; parent; parent = parent.parent) path = parent.name + "/" + path;
            return component.GetType().Name + " " + component.gameObject.scene.name + ":" + path;
        }
        private static void DumpBonusState()
        {
            var lines = new List<string> { "SNAPSHOT " + Time.unscaledTime, "ROLE " + Role, "PLAYER " + PathOf(LocalPlayer), "INTERACTION " + PathOf(GameApi.Interaction) };
            for (int i = 0; i < SceneManager.sceneCount; i++) lines.Add("SCENE " + SceneManager.GetSceneAt(i).name);
            foreach (var info in Infos())
                lines.Add("LEVEL " + Read(info, "sceneName") + " subtitle=" + Read(info, "useSubtitle") + " display=" + Read(info, "displayName") + " preset=" + ((IList)Read(info, "fixedLoadout")).Count);
            var player = LocalPlayer as Component;
            if (player)
            {
                var root = GameApi.Owner(player) ?? player;
                lines.Add("ROOT " + PathOf(root) + " group=" + GameApi.Group(root));
                foreach (var component in root.GetComponentsInChildren<MonoBehaviour>(true))
                    if (component && (GameApi.ManualType.IsInstanceOfType(component) || GameApi.AutoType.IsInstanceOfType(component)))
                        lines.Add("ATTACK " + PathOf(component) + " active=" + component.gameObject.activeInHierarchy + " enabled=" + component.enabled + " group=" + GameApi.Group(component) + " source=" + PathOf(Read(component, "myTaggedObj") ?? Read(component, "taggedObject")));
            }
            foreach (var feature in TrainerBehaviour.Instance.Features) lines.Add("FEATURE " + feature.Id + " enabled=" + feature.Enabled + " error=" + feature.Error);
            File.AppendAllLines(DiagPath, lines);
        }
    }
}
#endif
