#if THRONEFALL_BONUS_DIAG
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Thronefall.Trainer
{
    internal static partial class GameAdapter
    {
        private static IEnumerator ExerciseBonus()
        {
            var exercise = ExerciseBonusCore();
            while (true)
            {
                bool next;
                try { next = exercise.MoveNext(); }
                catch (Exception ex) { File.AppendAllText(DiagPath, "FAIL EXERCISE " + ex + "\n"); yield break; }
                if (!next) yield break;
                yield return exercise.Current;
            }
        }
        private static IEnumerator ExerciseBonusCore()
        {
            string scene = SceneManager.GetActiveScene().name;
            var cleanup = new List<Action>();
            var trainer = TrainerBehaviour.Instance;
            var states = (FeatureStateController)Read(trainer, "_featureStates");
            var probe = new Harmony("thronefall.trainer.bonus.exercise");
            GameObject dummy = null;
            try
            {
                File.AppendAllText(DiagPath, "EXERCISE " + scene + "\n");
                if (LocalPlayer == null) throw new Exception("本关未定位到国王");
                var interaction = GameApi.Interaction;
                var auto = interaction == null ? null : GameApi.Live(GameApi.AutoWeapon.GetValue(interaction)) as Behaviour;
                var skill = interaction == null ? null : GameApi.Live(GameApi.ManualWeapon.GetValue(interaction));
                foreach (string id in new[] { "attack_range", "damage_multiplier", "attack_speed", "king_cooldown", "gold" })
                {
                    bool before = states.Selected(id); cleanup.Add(() => states.Select(id, before)); states.Select(id, true);
                }
                typeof(TrainerBehaviour).GetMethod("RestoreSelectedFeatures", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(trainer, null);
                foreach (var feature in trainer.Features) if (states.Selected(feature.Id) && !feature.Enabled) throw new Exception(feature.Id + ": " + feature.Error);
                Result(true, "角色就绪后保存的玩法功能可启用");
                if (interaction != null)
                {
                    var gold = trainer.Features.Find(f => f.Id == "gold");
                    var balance = Compatibility.Field(interaction.GetType(), "balance", typeof(int));
                    int before = (int)balance.GetValue(interaction);
                    var amount = (ConfigEntry<int>)Read(gold, "_amount"); int oldAmount = amount.Value;
                    var textField = gold.GetType().GetField("_text", BindingFlags.Instance | BindingFlags.NonPublic); var text = textField.GetValue(gold);
                    cleanup.Add(() => { balance.SetValue(interaction, before); amount.Value = oldAmount; textField.SetValue(gold, text); });
                    amount.Value = Math.Min(1000000, before + 123); textField.SetValue(gold, amount.Value.ToString());
                    gold.GetType().GetMethod("Apply", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(gold, new object[] { false });
                    Result((int)balance.GetValue(interaction) == amount.Value, "真实金币入口可修改本关余额");
                    balance.SetValue(interaction, before); amount.Value = oldAmount; textField.SetValue(gold, text);
                }
                if (skill != null && !(bool)GameApi.ManualAuto.GetValue(skill))
                {
                    var instant = (ConfigEntry<bool>)Read(trainer.Features.Find(f => f.Id == "king_cooldown"), "_instant"); bool old = instant.Value;
                    float before = (float)GameApi.ManualCooldown.GetValue(skill), buffer = (float)GameApi.ManualBuffer.GetValue(skill);
                    try
                    {
                        instant.Value = true; GameApi.ManualCooldown.SetValue(skill, 10f); GameApi.ManualBuffer.SetValue(skill, -1f);
                        GameApi.Method("ManualAttack", "Tick", typeof(void)).Invoke(skill, null);
                        Result((float)GameApi.ManualCooldown.GetValue(skill) <= 0, "真实主动技能Tick无冷却");
                    }
                    finally { instant.Value = old; GameApi.ManualCooldown.SetValue(skill, before); GameApi.ManualBuffer.SetValue(skill, buffer); }
                }
                else File.AppendAllText(DiagPath, "INFO 本关没有主动攻击技能\n");
                if (!auto)
                {
                    File.AppendAllText(DiagPath, "INFO 本关国王没有普通攻击；应选择本关士兵/建筑。\n");
                    yield break;
                }
                bool wasEnabled = auto.enabled; auto.enabled = false; cleanup.Add(() => { if (auto) auto.enabled = wasEnabled; });
                var range = (ConfigEntry<float>)Read(trainer.Features.Find(f => f.Id == "attack_range"), "_factor"); float oldRange = range.Value;
                var damage = (ConfigEntry<float>)Read(trainer.Features.Find(f => f.Id == "damage_multiplier"), "_factor"); float oldDamage = damage.Value;
                var speed = (ConfigEntry<float>)Read(trainer.Features.Find(f => f.Id == "attack_speed"), "_factor"); float oldSpeed = speed.Value;
                cleanup.Add(() => { range.Value = oldRange; damage.Value = oldDamage; speed.Value = oldSpeed; });
                float oldCooldown = (float)GameApi.ManualCooldown.GetValue(auto), oldBuffer = (float)GameApi.ManualBuffer.GetValue(auto);
                try
                {
                    speed.Value = 3; GameApi.ManualCooldown.SetValue(auto, 1000f); GameApi.ManualBuffer.SetValue(auto, -1f);
                    GameApi.Method("ManualAttack", "Tick", typeof(void)).Invoke(auto, null);
                    Result(Math.Abs((float)GameApi.ManualCooldown.GetValue(auto) - (1000 - Time.deltaTime * 3)) < 0.001f, "真实普通攻击Tick三倍攻速");
                }
                finally { GameApi.ManualCooldown.SetValue(auto, oldCooldown); GameApi.ManualBuffer.SetValue(auto, oldBuffer); }
                var priorities = (IList)Read(auto, "targetPriorities");
                object priority = priorities.Count > 0 ? priorities[0] : null;
                if (priority == null) throw new Exception("没有真实普通攻击优先级");
                float baseRange = (float)GameApi.PriorityRange.GetValue(priority);
                float distance = Math.Max(4, baseRange * 2.5f);
                dummy = new GameObject("Verify_BonusDamageTarget"); dummy.SetActive(false);
                var tagged = dummy.AddComponent(GameApi.TaggedType); ((Behaviour)tagged).enabled = false;
                var tags = (IList)GameApi.Tags.GetValue(tagged);
                foreach (var tag in (IEnumerable)Read(priority, "mustHaveTags")) if (!tags.Contains(tag)) tags.Add(tag);
                object enemyTag = Enum.Parse(GameApi.Type("TagManager+ETag"), "EnemyOwned"); if (!tags.Contains(enemyTag)) tags.Add(enemyTag);
                object practiceTag = Enum.Parse(GameApi.Type("TagManager+ETag"), "PracticeTargets"); if (!tags.Contains(practiceTag)) tags.Add(practiceTag);
                foreach (var item in priorities)
                {
                    var required = (IList)Read(item, "mustHaveTags");
                    if (!required.Contains(practiceTag)) { required.Add(practiceTag); cleanup.Add(() => required.Remove(practiceTag)); }
                }
                var hp = dummy.AddComponent(GameApi.Type("Hp")); ((Behaviour)hp).enabled = false;
                var hpField = hp.GetType().GetField("hp", BindingFlags.Instance | BindingFlags.NonPublic);
                hp.GetType().GetField("maxHp").SetValue(hp, 100000f);
                hp.GetType().GetField("taggedObject", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(hp, tagged);
                hpField.SetValue(hp, 100000f);
                dummy.transform.position = auto.transform.position + Vector3.forward * distance;
                var collider = dummy.AddComponent(GameApi.Type("UnityEngine.SphereCollider", "UnityEngine.PhysicsModule"));
                collider.GetType().GetProperty("radius").SetValue(collider, 0.25f);
                var weapon = Read(auto, "weapon");
                var fx = Read(weapon, "fxSpawnOnAttacker") as GameObject;
                if (fx)
                    foreach (var area in fx.GetComponentsInChildren(GameApi.Type("SplashDamageArea"), true))
                    {
                        int mask = ((LayerMask)Read(area, "layerMaskRecieveDamage")).value;
                        for (int layer = 0; layer < 32; layer++) if ((mask & (1 << layer)) != 0) { dummy.layer = layer; break; }
                        break;
                    }
                dummy.SetActive(true);
                GameApi.Type("UnityEngine.Physics", "UnityEngine.PhysicsModule").GetMethod("SyncTransforms").Invoke(null, null);
                tagged.GetType().GetMethod("SetTagBitfieldFromTags", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(tagged, null);
                var manager = ReadStatic("TagManager", "instance");
                GameApi.Method("TagManager", "AddTaggedObject", typeof(void), GameApi.TaggedType).Invoke(manager, new object[] { tagged });
                cleanup.Add(() => GameApi.Method("TagManager", "RemoveTaggedObject", typeof(void), GameApi.TaggedType).Invoke(manager, new object[] { tagged }));
                BonusDamageProbe.Target = hp; BonusDamageProbe.Source = GameApi.Owner(LocalPlayer);
                FeaturePatch.Prefix<BonusDamageProbe>(probe, GameApi.Method("Hp", "TakeDamage", typeof(bool), typeof(float), GameApi.TaggedType, typeof(bool), typeof(bool)), nameof(BonusDamageProbe.OnlyKing));
                var attack = GameApi.Method("ManualAttack", "Attack", typeof(void));
                range.Value = 1; damage.Value = 1;
                attack.Invoke(auto, null); yield return new WaitForSecondsRealtime(2);
                Result(Math.Abs((float)hpField.GetValue(hp) - 100000) < 0.001f, "本关真实武器原范围无法命中远处测试目标");
                range.Value = 4; hpField.SetValue(hp, 100000f);
                attack.Invoke(auto, null); yield return new WaitForSecondsRealtime(3);
                float normal = 100000 - (float)hpField.GetValue(hp);
                Result(normal > 0, "本关真实武器扩大范围后扣血，距离=" + distance + " 伤害=" + normal);
                damage.Value = 3; hpField.SetValue(hp, 100000f);
                attack.Invoke(auto, null); yield return new WaitForSecondsRealtime(3);
                float boosted = 100000 - (float)hpField.GetValue(hp);
                Result(normal > 0 && Math.Abs(boosted - normal * 3) < 0.05f, "本关真实武器三倍伤害，观察=" + boosted + " 基础=" + normal);
            }
            finally
            {
                HarmonyCompat.Unpatch(probe, "thronefall.trainer.bonus.exercise");
                for (int i = cleanup.Count - 1; i >= 0; i--) cleanup[i]();
                if (dummy) UnityEngine.Object.Destroy(dummy);
                BonusDamageProbe.Target = null; BonusDamageProbe.Source = null;
                File.AppendAllText(DiagPath, "EXERCISE END " + scene + "\n");
            }
        }
        private static void Result(bool okay, string label) => File.AppendAllText(DiagPath, (okay ? "PASS " : "FAIL ") + label + "\n");
    }
    internal sealed class BonusDamageProbe
    {
        internal static object Target, Source;
        internal static bool OnlyKing(object __instance, object __1, ref bool __result)
        {
            if (!ReferenceEquals(__instance, Target) || ReferenceEquals(__1, Source)) return true;
            __result = false; return false;
        }
    }
}
#endif
