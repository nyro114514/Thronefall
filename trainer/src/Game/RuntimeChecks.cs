#if THRONEFALL_VERIFY
// 仅验证构建包含。正式产物不编译本文件；在 Unity 主线程用隔离对象验证真实 Harmony 调用。
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Thronefall.Trainer.Host;

namespace Thronefall.Trainer
{
    internal static partial class GameAdapter
    {
        private static bool _checksRun;
        private static float _captureAt, _closeAt;
        private static bool _captured;
        private static ConfigEntry<float> _previewEntry;
        private static float _previewOriginal;
        static partial void RunChecks()
        {
            if (!_checksRun) { QualitySettings.vSyncCount = 0; Application.targetFrameRate = 30; }
            if (_checksRun)
            {
                if (!_captured && Time.unscaledTime > _captureAt)
                {
                    _captured = true;
                    File.AppendAllText(Path.Combine(TrainerPaths.DataDirectory, "verification-report.txt"),
                        (_previewEntry.Value == 50.25f ? "PASS: 实际菜单连续重绘保留手动倍率 50.25" : "FAIL: 菜单重绘错误地限制了手动倍率") + Environment.NewLine);
                    GameApi.Type("UnityEngine.ScreenCapture", "UnityEngine.ScreenCaptureModule")
                        .GetMethod("CaptureScreenshot", new[] { typeof(string) })?.Invoke(null, new object[] { Path.Combine(TrainerPaths.DataDirectory, "verification-menu.png") });
                }
                if (_closeAt > 0 && Time.unscaledTime > _closeAt) { _closeAt = 0; Menu(false); _previewEntry.Value = _previewOriginal; }
                return;
            }
            if (Time.unscaledTime < 2) return;
            _checksRun = true;
            var lines = new List<string>();
            var objects = new List<GameObject>();
            var restore = new List<Action>();
            object previousPlayer = GameApi.PlayerInstance.GetValue(null), previousInteraction = GameApi.InteractionInstance.GetValue(null);
            var probe = new Harmony("thronefall.trainer.verification");
            try
            {
                Check(TrainerBehaviour.Instance.CoreCompatible, "真实程序集指纹与单一兼容表", lines);
                Check((bool)typeof(TrainerBehaviour).GetMethod("HasGroup", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(TrainerBehaviour.Instance, new object[] { "菜单输入保护" }), "输入保护补丁安装", lines);
                var king = Entity("King", new[] { "Player", "PlayerOwned" }, objects);
                var movement = king.gameObject.AddComponent(GameApi.Type("PlayerMovement"));
                var interaction = king.gameObject.AddComponent(GameApi.Type("PlayerInteraction"));
                GameApi.PlayerInstance.SetValue(null, movement); GameApi.InteractionInstance.SetValue(null, interaction);
                var soldier = Entity("Soldier", new[] { "PlayerOwned", "PlayerUnit" }, objects);
                var building = Entity("Building", new[] { "PlayerOwned", "Building" }, objects);
                var enemy = Entity("Enemy", new[] { "EnemyOwned" }, objects);
                var enemyBuilding = Entity("EnemyBuilding", new[] { "EnemyOwned", "Building" }, objects);
                var unknown = Entity("Unknown", Array.Empty<string>(), objects);
                Component[] sources = { king, soldier, building, enemy, enemyBuilding, unknown };
                TargetGroup[] groups = { TargetGroup.King, TargetGroup.Soldiers, TargetGroup.Buildings, TargetGroup.Enemies, TargetGroup.EnemyBuildings, TargetGroup.None };
                for (int i = 0; i < sources.Length; i++) Check(GameApi.Group(sources[i]) == groups[i], "对象分类 " + sources[i].name, lines);

                var gold = Feature("gold");
                // 在任何按钮模拟之前保存配置，验证结束恢复原来的目标余额。
                Entry(gold, "_amount", 1000, restore);
                Check(gold.TryEnable(), "金币启用", lines);
                Text(gold, "_text", "1234"); Call(gold, "Apply", false);
                var balance = Field(interaction, "balance");
                Check((int)balance.GetValue(interaction) == 1234, "设置真实金币余额", lines);
                Text(gold, "_text", "66"); Call(gold, "Apply", true);
                Check((int)balance.GetValue(interaction) == 1300, "增加金币", lines);
                Text(gold, "_text", "-1"); Call(gold, "Apply", false);
                Check((int)balance.GetValue(interaction) == 1300, "非法金币输入被拒绝", lines);
                Entry(gold, "_amount", 500, restore); Entry(gold, "_locked", true, restore);
                gold.Tick(); Check((int)balance.GetValue(interaction) == 500, "锁定金币", lines);
                balance.SetValue(interaction, 499); gold.Tick(); Check((int)balance.GetValue(interaction) == 500, "消费后恢复锁定金币", lines);
                gold.Disable(); balance.SetValue(interaction, 490); gold.Tick();
                Check((int)balance.GetValue(interaction) == 490, "停用后不再锁定、不撤销消费", lines);

                var damage = Feature("damage_multiplier");
                Entry(damage, "_factor", 3f, restore); Mask(damage, 7, restore);
                Check(damage.TryEnable(), "伤害补丁启用", lines);
                var victim = unknown.gameObject.AddComponent(GameApi.Type("Hp"));
                var hp = Field(victim, "hp"); Field(victim, "maxHp").SetValue(victim, 10000f);
                var takeDamage = GameApi.Method("Hp", "TakeDamage", typeof(bool), typeof(float), GameApi.TaggedType, typeof(bool), typeof(bool));
                for (int i = 0; i < sources.Length; i++)
                {
                    hp.SetValue(victim, 1000f); takeDamage.Invoke(victim, new object[] { 10f, sources[i], false, false });
                    Check(Near((float)hp.GetValue(victim), i < 3 ? 970 : 990), "真实受伤调用按来源筛选 " + sources[i].name, lines);
                }
                hp.SetValue(victim, 1000f); takeDamage.Invoke(victim, new object[] { -10f, king, false, false });
                Check(Near((float)hp.GetValue(victim), 1010), "治疗不乘伤害倍率", lines);
                Entry(damage, "_factor", 50.25f, restore);
                hp.SetValue(victim, 1000f); takeDamage.Invoke(victim, new object[] { 1f, king, false, false });
                Check(Near((float)hp.GetValue(victim), 949.75f), "手动伤害倍率 50.25 不受滑杆限制", lines);
                damage.Disable(); hp.SetValue(victim, 1000f); takeDamage.Invoke(victim, new object[] { 10f, king, false, false });
                Check(Near((float)hp.GetValue(victim), 990), "停用后恢复原始伤害", lines);

                FeaturePatch.Prefix<RuntimeProbe>(probe, GameApi.Method("TargetPriority", "FindClosestTaggedObject", GameApi.TaggedType, typeof(Vector3)), nameof(RuntimeProbe.Target));
                var range = Feature("attack_range"); Entry(range, "_factor", 2f, restore); Mask(range, 7, restore);
                Check(range.TryEnable(), "全部范围补丁启用", lines);
                var find = GameApi.Method("AutoAttack", "FindAutoAttackTarget", GameApi.TaggedType);
                Component firstAttack = null; object firstPriority = null;
                for (int i = 0; i < sources.Length; i++)
                {
                    var attack = sources[i].gameObject.AddComponent(GameApi.AutoType);
                    var priority = Activator.CreateInstance(GameApi.PriorityType); GameApi.PriorityRange.SetValue(priority, 10f);
                    ((IList)Field(attack, "targetPriorities").GetValue(attack)).Add(priority);
                    RuntimeProbe.Priority = priority; RuntimeProbe.Range = -1;
                    find.Invoke(attack, null);
                    Check(Near(RuntimeProbe.Range, i < 3 ? 20 : 10), "真实索敌调用按来源筛选 " + sources[i].name + "，观察=" + RuntimeProbe.Range + "，类别=" + GameApi.Group(attack), lines);
                    Check(Near((float)GameApi.PriorityRange.GetValue(priority), 10), "调用后原始范围恢复 " + sources[i].name, lines);
                    find.Invoke(attack, null); Check(Near(RuntimeProbe.Range, i < 3 ? 20 : 10), "连续调用倍率不叠加 " + sources[i].name, lines);
                    if (i == 0) { firstAttack = attack; firstPriority = priority; }
                }
                RuntimeProbe.Priority = firstPriority;
                AttackRange.Prefix(firstAttack, out var frame);
                Check(Near((float)GameApi.PriorityRange.GetValue(firstPriority), 20), "临时范围覆盖", lines);
                AttackRange.Prefix(firstAttack, out var nested);
                Check(nested == null && Near((float)GameApi.PriorityRange.GetValue(firstPriority), 20), "嵌套调用不叠乘", lines);
                AttackRange.RestorePending(); Check(Near((float)GameApi.PriorityRange.GetValue(firstPriority), 10), "异常恢复兜底", lines);
                Entry(range, "_factor", 50.25f, restore); find.Invoke(firstAttack, null);
                Check(Near(RuntimeProbe.Range, 502.5f), "手动范围倍率 50.25 不受滑杆限制", lines);
                Check(Near((float)GameApi.PriorityRange.GetValue(firstPriority), 10), "大倍率调用结束恢复原始范围", lines);
                range.Disable(); find.Invoke(firstAttack, null); Check(Near(RuntimeProbe.Range, 10), "停用范围补丁后恢复", lines);

                RunRangeDamageChecks(lines, objects, restore, probe, sources);

                var skill = king.gameObject.AddComponent(GameApi.ManualType);
                Field(interaction, "manualAttack").SetValue(interaction, skill); GameApi.ManualAuto.SetValue(skill, false);
                var cooldown = Feature("king_cooldown"); Entry(cooldown, "_speed", 5f, restore); Entry(cooldown, "_instant", false, restore);
                FeaturePatch.Prefix<RuntimeProbe>(probe, GameApi.Method("ManualAttack", "Tick", typeof(void)), nameof(RuntimeProbe.SkipTick));
                Check(cooldown.TryEnable(), "技能冷却补丁启用", lines);
                GameApi.ManualCooldown.SetValue(skill, 10f);
                GameApi.Method("ManualAttack", "Tick", typeof(void)).Invoke(skill, null);
                Check(Near((float)GameApi.ManualCooldown.GetValue(skill), Mathf.Max(0, 10 - Time.deltaTime * 4)), "实际 Tick 入口冷却加速", lines);
                Entry(cooldown, "_instant", true, restore); GameApi.ManualCooldown.SetValue(skill, 10f);
                GameApi.Method("ManualAttack", "Tick", typeof(void)).Invoke(skill, null);
                Check(Near((float)GameApi.ManualCooldown.GetValue(skill), 0), "无冷却", lines);
                GameApi.ManualAuto.SetValue(skill, true); GameApi.ManualCooldown.SetValue(skill, 10f);
                GameApi.Method("ManualAttack", "Tick", typeof(void)).Invoke(skill, null);
                Check(Near((float)GameApi.ManualCooldown.GetValue(skill), 10), "普通自动攻击冷却不变", lines);
                GameApi.ManualAuto.SetValue(skill, false); cooldown.Disable();
                GameApi.Method("ManualAttack", "Tick", typeof(void)).Invoke(skill, null);
                Check(Near((float)GameApi.ManualCooldown.GetValue(skill), 10), "停用冷却补丁后不再加速", lines);

                var speed = Feature("attack_speed"); Entry(speed, "_factor", 3f, restore); Mask(speed, 7, restore);
                Check(speed.TryEnable(), "攻速全部计时器补丁安装", lines);
                for (int i = 0; i < sources.Length; i++)
                {
                    var attack = sources[i].gameObject.GetComponent(GameApi.AutoType);
                    Check(Near(AttackSpeed.AttackDelta(attack), Time.deltaTime * (i < 3 ? 3 : 1)), "攻速按对象筛选 " + sources[i].name, lines);
                }
                GameApi.ManualAuto.SetValue(skill, true);
                Check(Near(AttackSpeed.AttackDelta(skill), Time.deltaTime * 3), "国王普通攻击加速", lines);
                GameApi.ManualAuto.SetValue(skill, false);
                Check(Near(AttackSpeed.AttackDelta(skill), Time.deltaTime), "主动技能不受攻速影响", lines);
                // 调用真实 AutoAttack.Update，使用隔离昼夜对象，不进入任何存档流程。
                var dayObject = new GameObject("Verify_DayNight"); dayObject.SetActive(false); objects.Add(dayObject);
                var day = dayObject.AddComponent(GameApi.Type("DayNightCycle"));
                var dayInstance = Compatibility.Field(GameApi.Type("DayNightCycle"), "instance", GameApi.Type("DayNightCycle"), true);
                object previousDay = dayInstance.GetValue(null);
                restore.Add(() => dayInstance.SetValue(null, previousDay)); dayInstance.SetValue(null, day);
                Field(day, "currentTimestate").SetValue(day, Enum.Parse(GameApi.Type("DayNightCycle+Timestate"), "Night"));
                var autoCooldown = Field(firstAttack, "cooldown");
                autoCooldown.SetValue(firstAttack, 1000f);
                var autoUpdate = GameApi.Method("AutoAttack", "Update", typeof(void));
                autoUpdate.Invoke(firstAttack, null);
                Check(Near((float)autoCooldown.GetValue(firstAttack), 1000 - Time.deltaTime * 3), "真实自动攻击 Update 按3倍递减", lines);
                Entry(speed, "_factor", 0f, restore); autoUpdate.Invoke(firstAttack, null);
                Check(Near((float)autoCooldown.GetValue(firstAttack), 1000 - Time.deltaTime * 3), "0倍暂停普通攻击", lines);
                Entry(speed, "_factor", float.MaxValue, restore);
                Check(!float.IsInfinity(AttackSpeed.AdvanceTimer(-1, firstAttack)), "极高攻速不产生无穷计时或负数积压", lines);
                speed.Disable(); autoCooldown.SetValue(firstAttack, 1000f); autoUpdate.Invoke(firstAttack, null);
                Check(Near((float)autoCooldown.GetValue(firstAttack), 1000 - Time.deltaTime), "攻速停用后原计时恢复", lines);

                var settlement = Feature("fast_settlement");
                Check(settlement.TryEnable(), "快速结算全部展示协程补丁安装", lines);
                Check(Presentation.FastSettlement.AnimationDelta() >= 10, "展示动画独立加速", lines);
                Check(Presentation.FastSettlement.AnimationWait(2).waitTime < 0.01f, "展示等待缩短", lines);
                Check(Presentation.FastSettlement.AnimationInteract(null, "Interact"), "XP使用原生剩余经验分支", lines);
                var levelAnimation = unknown.gameObject.AddComponent(GameApi.Type("LevelUpScreenAnimation"));
                Field(levelAnimation, "target").SetValue(levelAnimation, unknown.transform);
                Field(levelAnimation, "scaleCurve").SetValue(levelAnimation, AnimationCurve.Linear(0, 0, 1, 1));
                var animation = (IEnumerator)Call(levelAnimation, "Animation"); unknown.transform.localScale = Vector3.zero;
                int steps = 0; while (animation.MoveNext() && ++steps < 10) { }
                Check(steps < 3 && unknown.transform.localScale == Vector3.one, "真实升级协程快速结束且恢复最终尺寸", lines);
                settlement.Disable();
                Check(Near(Presentation.FastSettlement.AnimationDelta(), Time.unscaledDeltaTime) && Near(Presentation.FastSettlement.AnimationWait(2).waitTime, 2), "快速结算停用后恢复原速", lines);

                var trainer = TrainerBehaviour.Instance;
                var states = (FeatureStateController)Field(trainer, "_featureStates").GetValue(trainer);
                var choices = new Dictionary<string, bool>();
                foreach (var feature in trainer.Features) choices.Add(feature.Id, states.Selected(feature.Id));
                bool pausedBefore = states.Suspended;
                restore.Add(() =>
                {
                    foreach (var pair in choices) states.Select(pair.Key, pair.Value);
                    states.SetSuspended(pausedBefore);
                });
                foreach (var feature in trainer.Features) states.Select(feature.Id, false);
                states.SetSuspended(false);
                states.Select("attack_speed", true); states.Select("attack_range", true); states.Select("fast_settlement", true);
                Call(trainer, "RestoreSelectedFeatures");
                Check(speed.Enabled && range.Enabled && settlement.Enabled && !gold.Enabled, "实际注册功能恢复精确组合", lines);
                Call(trainer, "ToggleAllFeatures"); trainer.Config.Save();
                var loadedChoices = new TrainerConfig(trainer.Config.ConfigFilePath);
                Check(states.Suspended && !speed.Enabled && !range.Enabled && !settlement.Enabled, "实际全部临时停用撤回补丁", lines);
                Check(loadedChoices.Bind("功能启用状态", "attack_speed", false).Value && loadedChoices.Bind("功能启用状态", "attack_range", false).Value
                    && !loadedChoices.Bind("功能启用状态", "gold", false).Value, "暂停期间保存到真实配置仍保留启用组合", lines);
                Call(trainer, "ToggleAllFeatures");
                Check(speed.Enabled && range.Enabled && settlement.Enabled && !gold.Enabled, "实际再次点击恢复之前组合", lines);
                states.ResetContext();
                GameApi.PlayerInstance.SetValue(null, previousPlayer);
                Call(trainer, "RestoreSelectedFeatures");
                Check(!speed.Enabled && !range.Enabled && settlement.Enabled, "角色丢失时战斗等待而结算展示继续可用", lines);
                GameApi.PlayerInstance.SetValue(null, movement);
                Call(trainer, "RestoreSelectedFeatures");
                Check(speed.Enabled && range.Enabled, "实际角色就绪后自动恢复战斗选择", lines);

                Environment.SetEnvironmentVariable("Thronefall.Trainer_FORCE_ROLE", "client");
                try { Check(!Feature("gold").TryEnable(), "强制客户端锁定功能", lines); }
                finally { Environment.SetEnvironmentVariable("Thronefall.Trainer_FORCE_ROLE", null); }
                lines.Add("全部运行期检查通过；隔离对象未写入游戏存档。未覆盖实际战斗、所有武器和长时间稳定性。");
            }
            catch (Exception ex) { lines.Add("FAIL: " + ex); }
            finally
            {
                foreach (var feature in TrainerBehaviour.Instance.Features) feature.Disable();
                HarmonyCompat.Unpatch(probe, "thronefall.trainer.verification");
                for (int i = restore.Count - 1; i >= 0; i--) restore[i]();
                GameApi.PlayerInstance.SetValue(null, previousPlayer); GameApi.InteractionInstance.SetValue(null, previousInteraction);
                foreach (var obj in objects) UnityEngine.Object.Destroy(obj);
                File.WriteAllLines(Path.Combine(TrainerPaths.DataDirectory, "verification-report.txt"), lines);
            }
            typeof(TrainerBehaviour).GetField("_page", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(TrainerBehaviour.Instance, 1);
            _previewEntry = (ConfigEntry<float>)Field(Feature("attack_range"), "_factor").GetValue(Feature("attack_range"));
            _previewOriginal = _previewEntry.Value; _previewEntry.Value = 50.25f;
            Menu(true); _captureAt = Time.unscaledTime + 1; _closeAt = Time.unscaledTime + 3;
        }
        private static void Menu(bool visible) => typeof(TrainerBehaviour).GetMethod("SetMenuVisible", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(TrainerBehaviour.Instance, new object[] { visible });
        private static Component Entity(string name, string[] tags, List<GameObject> all)
        {
            var obj = new GameObject("Verify_" + name); obj.SetActive(false); all.Add(obj);
            var component = obj.AddComponent(GameApi.TaggedType);
            var list = (IList)GameApi.Tags.GetValue(component);
            foreach (string tag in tags) list.Add(Enum.Parse(GameApi.Type("TagManager+ETag"), tag));
            return component;
        }
        private static ITrainerFeature Feature(string id) => TrainerBehaviour.Instance.Features.Find(feature => feature.Id == id);
        private static FieldInfo Field(object target, string name)
        {
            for (var type = target.GetType(); type != null; type = type.BaseType)
            {
                var field = type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly);
                if (field != null) return field;
            }
            throw new MissingFieldException(name);
        }
        private static void Text(object target, string name, string text) => Field(target, name).SetValue(target, text);
        private static object Call(object target, string name, params object[] args) => target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, args);
        private static void Entry(object target, string field, object value, List<Action> restore)
        {
            object entry = Field(target, field).GetValue(target);
            var property = entry.GetType().GetProperty("Value", BindingFlags.Instance | BindingFlags.NonPublic);
            object before = property.GetValue(entry); restore.Add(() => property.SetValue(entry, before)); property.SetValue(entry, value);
        }
        private static void Mask(object target, int value, List<Action> restore) => Entry(Field(target, "_targets").GetValue(target), "_value", value, restore);
        private static bool Near(float a, float b) => Math.Abs(a - b) < 0.001f;
        private static void Check(bool okay, string label, List<string> lines)
        {
            if (!okay) throw new Exception(label);
            lines.Add("PASS: " + label);
        }
    }
    internal sealed class RuntimeProbe
    {
        internal static object Priority;
        internal static float Range;
        internal static bool Target(object __instance, ref object __result)
        {
            if (!ReferenceEquals(__instance, Priority)) return true;
            Range = (float)GameApi.PriorityRange.GetValue(__instance); __result = null; return false;
        }
        [HarmonyPriority(HarmonyLib.Priority.Last)]
        internal static bool SkipTick() => false;
    }
}
#endif
