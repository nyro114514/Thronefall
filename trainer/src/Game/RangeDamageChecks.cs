#if THRONEFALL_VERIFY
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Thronefall.Trainer.Host;

namespace Thronefall.Trainer
{
    internal static partial class GameAdapter
    {
        private static void RunRangeDamageChecks(List<string> lines, List<GameObject> objects, List<Action> restore, Harmony probe, Component[] sources)
        {
            var range = Feature("attack_range"); Entry(range, "_factor", 4f, restore); Mask(range, 1, restore);
            Check(range.TryEnable(), "命中链路与生成物补丁安装", lines);
            var origin = new Vector3(10000, 100, 10000);
            var target = Entity("ReachTarget", new[] { "EnemyOwned" }, objects);
            var hpType = GameApi.Type("Hp");
            var hp = target.gameObject.AddComponent(hpType);
            ((Behaviour)target).enabled = false; ((Behaviour)hp).enabled = false;
            Field(hp, "maxHp").SetValue(hp, 1000f); Field(hp, "taggedObject").SetValue(hp, target);
            var health = Field(hp, "hp");
            target.transform.position = origin + Vector3.forward * 6;
            var collider = target.gameObject.AddComponent(GameApi.Type("UnityEngine.SphereCollider", "UnityEngine.PhysicsModule"));
            collider.GetType().GetProperty("radius").SetValue(collider, 0.1f);
            target.gameObject.SetActive(true);
            var physics = GameApi.Type("UnityEngine.Physics", "UnityEngine.PhysicsModule");
            physics.GetMethod("SyncTransforms").Invoke(null, null);

            var fx = new GameObject("Verify_MeleeFX"); objects.Add(fx); fx.transform.position = origin;
            var areaObject = new GameObject("Verify_MeleeArea"); areaObject.transform.SetParent(fx.transform, false); areaObject.transform.localPosition = Vector3.forward;
            var area = areaObject.AddComponent(GameApi.Type("SplashDamageArea"));
            Field(area, "sphereRadius").SetValue(area, 1f); Field(area, "boxSize").SetValue(area, Vector3.one);
            Field(area, "layerMaskRecieveDamage").SetValue(area, (LayerMask)(-1));
            var weapon = ScriptableObject.CreateInstance(GameApi.Type("Weapon")); restore.Add(() => UnityEngine.Object.Destroy(weapon));
            foreach (string name in new[] { "directDamage", "splashDamage" })
            {
                var listField = Field(weapon, name); listField.SetValue(weapon, Activator.CreateInstance(listField.FieldType));
            }
            Field(weapon, "fxSpawnOnAttacker").SetValue(weapon, fx);
            var modifier = Activator.CreateInstance(GameApi.Type("DamageModifyer")); Field(modifier, "damageAdded").SetValue(modifier, 10f);
            ((IList)Field(weapon, "splashDamage").GetValue(weapon)).Add(modifier);
            RangeDamageProbe.Fx = fx;
            FeaturePatch.Prefix<RangeDamageProbe>(probe, Compatibility.Method(GameApi.Type("ObjectPools"), "GetPooledItemByObject", typeof(GameObject), new[] { typeof(GameObject) }, true), nameof(RangeDamageProbe.Pool));
            var attack = GameApi.Method("Weapon", "Attack", typeof(void), typeof(Vector3), hpType, typeof(Vector3), GameApi.TaggedType, typeof(float), typeof(float));
            void Hit(object source) { health.SetValue(hp, 1000f); attack.Invoke(weapon, new object[] { origin, hp, Vector3.forward, source, 1f, 1f }); }
            Entry(range, "_factor", 1f, restore); Hit(sources[0]);
            Check(Near((float)health.GetValue(hp), 1000), "复现原问题：6米敌人在原2米近战区域外不扣血", lines);
            Entry(range, "_factor", 4f, restore);
            foreach (var source in sources)
            {
                Hit(source);
                Check(Near((float)health.GetValue(hp), source == sources[0] ? 990 : 1000), "真实Weapon.Attack→物理球形区域→扣血按来源筛选 " + source.name, lines);
            }
            Check(Near((float)Field(area, "sphereRadius").GetValue(area), 1) && area.transform.localPosition == Vector3.forward, "球形半径/命中中心调用结束恢复，特效未放大", lines);
            Field(area, "boxSize").SetValue(area, new Vector3(float.NaN, float.NaN, float.NaN));
            Hit(sources[0]); Check(Near((float)health.GetValue(hp), 990), "球形特效未使用的NaN盒尺寸不再打断实际扣血", lines);
            Field(area, "boxSize").SetValue(area, Vector3.one);
            Field(area, "shape").SetValue(area, Enum.Parse(GameApi.Type("SplashDamageArea+EShape"), "Box"));
            Hit(sources[0]); Check(Near((float)health.GetValue(hp), 990), "真实矩形近战区域远距离扣血", lines);
            Check((Vector3)Field(area, "boxSize").GetValue(area) == Vector3.one, "矩形半尺寸调用结束恢复", lines);
            Field(area, "sphereRadius").SetValue(area, float.NaN);
            Hit(sources[0]); Check(Near((float)health.GetValue(hp), 990), "矩形特效未使用的NaN球半径不再打断实际扣血", lines);
            Field(area, "sphereRadius").SetValue(area, 1f);
            Check(!AttackReach.ShapeState.CanScale(area, new AttackReach.SplashContext(new Vector3(float.NaN, 0, 0), 4)), "无效特效坐标被隔离，不进入Math.Sign或物理查询", lines);
            Field(area, "boxSize").SetValue(area, new Vector3(float.NaN, 1, 1));
            Hit(sources[0]); Check(Near((float)health.GetValue(hp), 1000), "无效当前命中形状安全跳过，不抛异常", lines);
            Field(area, "boxSize").SetValue(area, Vector3.one);
            fx.transform.localScale = Vector3.zero;
            target.transform.position = origin + Vector3.forward * 3;
            physics.GetMethod("SyncTransforms").Invoke(null, null);
            Hit(sources[0]);
            Check(Near((float)health.GetValue(hp), 990) && area.transform.localPosition == Vector3.forward, "零缩放对象池特效仍能扩大判定且不写坏子物体坐标", lines);
            fx.transform.localScale = Vector3.one;
            target.transform.position = origin + Vector3.forward * 6;
            physics.GetMethod("SyncTransforms").Invoke(null, null);
            var duplicate = new GameObject("Verify_DuplicateArea"); duplicate.transform.SetParent(fx.transform, false); duplicate.transform.localPosition = Vector3.forward;
            var duplicateArea = duplicate.AddComponent(GameApi.Type("SplashDamageArea"));
            Field(duplicateArea, "sphereRadius").SetValue(duplicateArea, 1f); Field(duplicateArea, "layerMaskRecieveDamage").SetValue(duplicateArea, (LayerMask)(-1));
            Hit(sources[0]); Check(Near((float)health.GetValue(hp), 990), "多重命中区域不重复伤害", lines);
            duplicate.SetActive(false);
            Component Delayed(string name)
            {
                var go = new GameObject(name); go.SetActive(false); go.transform.position = origin; objects.Add(go);
                var value = go.AddComponent(GameApi.Type("SpawnAttackAfter")); Field(value, "spwanAttackOnDeath").SetValue(value, weapon); Field(value, "delay").SetValue(value, -1f); return value;
            }
            var delayed = Delayed("Verify_OwnedDelayedAttack");
            using (AttackReach.Enter(sources[0])) AttackReach.RememberSpawn(delayed.gameObject);
            health.SetValue(hp, 1000f); Call(delayed, "Update");
            Check(Near((float)health.GetValue(hp), 990), "延迟生成攻击在原施放栈结束后仍按来源扩大并真实扣血", lines);
            var unknownDelayed = Delayed("Verify_UnknownDelayedAttack");
            health.SetValue(hp, 1000f); Call(unknownDelayed, "Update");
            Check(Near((float)health.GetValue(hp), 1000), "未知来源的延迟攻击保持原命中范围", lines);
            var lingeringObj = new GameObject("Verify_LingeringArea"); lingeringObj.SetActive(false); objects.Add(lingeringObj);
            var lingering = lingeringObj.AddComponent(GameApi.Type("HealAndDamageArea")); Field(lingering, "range").SetValue(lingering, 2f);
            using (AttackReach.Enter(sources[0])) AttackReach.AreaEnabled(lingering);
            AttackReach.AreaPrefix(lingering, out var lingeringFrame);
            Check(Near((float)Field(lingering, "range").GetValue(lingering), 8), "持续伤害区域保留施放者并扩大后续Tick范围", lines);
            AttackReach.AreaPostfix(lingeringFrame); AttackReach.AreaDisabled(lingering);
            AttackReach.AreaPrefix(lingering, out var reusedFrame);
            Check(reusedFrame == null && Near((float)Field(lingering, "range").GetValue(lingering), 2), "持续区域归池后清除来源且恢复原值", lines);
            range.Disable(); Hit(sources[0]); Check(Near((float)health.GetValue(hp), 1000), "停用后远处目标不再受到近战伤害", lines);
            Check(range.TryEnable(), "再次启用有效范围", lines);

            // 真实标签管理器+爆炸伤害，无伪造查询结果。
            var managerObj = new GameObject("Verify_ReachTags"); managerObj.SetActive(false); objects.Add(managerObj);
            var manager = managerObj.AddComponent(GameApi.Type("TagManager"));
            var managerInstance = Compatibility.Field(GameApi.Type("TagManager"), "instance", GameApi.Type("TagManager"), true);
            object previousManager = managerInstance.GetValue(null); restore.Add(() => managerInstance.SetValue(null, previousManager));
            Call(manager, "OnEnable"); Call(target, "SetTagBitfieldFromTags");
            GameApi.Method("TagManager", "AddTaggedObject", typeof(void), GameApi.TaggedType).Invoke(manager, new object[] { target });
            var explosion = ScriptableObject.CreateInstance(GameApi.Type("ExplosionWeapon")); restore.Add(() => UnityEngine.Object.Destroy(explosion));
            Field(explosion, "maxKnockbackForce").SetValue(explosion, 0f);
            ((IList)Field(explosion, "damageModifyers").GetValue(explosion)).Add(modifier);
            var priority = Activator.CreateInstance(GameApi.PriorityType); GameApi.PriorityRange.SetValue(priority, 2f);
            ((IList)Field(priority, "mustHaveTags").GetValue(priority)).Add(Enum.Parse(GameApi.Type("TagManager+ETag"), "EnemyOwned"));
            Field(explosion, "targetPriority").SetValue(explosion, priority);
            var explode = GameApi.Method("ExplosionWeapon", "Explode", typeof(int), typeof(Transform), typeof(Action), typeof(Action), typeof(float), typeof(float));
            health.SetValue(hp, 1000f); explode.Invoke(explosion, new object[] { fx.transform, null, null, -1f, 1f });
            Check(Near((float)health.GetValue(hp), 1000), "原生霰弹/爆炸距离外不扣血", lines);
            using (AttackReach.Enter(sources[0])) explode.Invoke(explosion, new object[] { fx.transform, null, null, -1f, 1f });
            Check(Near((float)health.GetValue(hp), 990), "真实爆炸查询与扣血使用扩大后的有效距离", lines);
            Check(Near((float)GameApi.PriorityRange.GetValue(priority), 2), "共享爆炸Weapon与TargetPriority未改写", lines);
            Entry(range, "_factor", 0f, restore); health.SetValue(hp, 1000f);
            using (AttackReach.Enter(sources[0])) explode.Invoke(explosion, new object[] { fx.transform, null, null, 10f, 1f });
            Check(Near((float)health.GetValue(hp), 1000), "0倍有效范围不会被原生负值哨兵恢复成原爆炸射程", lines);
            Entry(range, "_factor", 4f, restore);

            // 奖励关固定技能会直接调用ExplosionWeapon/区域Tick，原生不传_damageComingFrom。
            var damageFeature = Feature("damage_multiplier"); Entry(damageFeature, "_factor", 3f, restore); Mask(damageFeature, 1, restore);
            Check(damageFeature.TryEnable(), "伤害来源跟踪与伤害补丁独立启用", lines);
            var upgrade = sources[0].gameObject.AddComponent(GameApi.Type("PlayerUpgradeManager"));
            Field(upgrade, "playerDamageMultiplyer").SetValue(upgrade, 1f);
            var shotgun = sources[0].gameObject.AddComponent(GameApi.Type("ShotgunMA"));
            Field(shotgun, "upgradeManager").SetValue(shotgun, upgrade); Field(shotgun, "shotgunWeapon").SetValue(shotgun, explosion);
            Field(shotgun, "transformForAttackDirection").SetValue(shotgun, fx.transform);
            range.Disable(); GameApi.PriorityRange.SetValue(priority, 10f); health.SetValue(hp, 1000f);
            Call(shotgun, "OnAttackHandler");
            Check(Near((float)health.GetValue(hp), 970), "范围功能关闭时真实霰弹技能的无来源参数伤害仍放大3倍", lines);
            health.SetValue(hp, 1000f); explode.Invoke(explosion, new object[] { fx.transform, null, null, 10f, 1f });
            Check(Near((float)health.GetValue(hp), 990), "未知来源爆炸不被误判成国王伤害", lines);
            Check(DamageSources.Current == null, "原生技能调用结束清除伤害来源上下文", lines);
            GameApi.PriorityRange.SetValue(priority, 2f); Check(range.TryEnable(), "范围与伤害来源跟踪可共同启用", lines);
            health.SetValue(hp, 1000f); Call(shotgun, "OnAttackHandler");
            Check(Near((float)health.GetValue(hp), 970), "真实远处霰弹技能同时应用范围和伤害倍率", lines);
            var delayedDamage = Delayed("Verify_DamageSourceDelayed");
            using (DamageSources.Enter(sources[0])) DamageSources.RememberSpawn(delayedDamage.gameObject);
            using (AttackReach.Enter(sources[0])) AttackReach.RememberSpawn(delayedDamage.gameObject);
            health.SetValue(hp, 1000f); Call(delayedDamage, "Update");
            Check(Near((float)health.GetValue(hp), 970), "真实延迟攻击跨帧保留来源并扣3倍伤害", lines);
            var upgradeInstance = Compatibility.Field(GameApi.Type("PlayerUpgradeManager"), "instance", GameApi.Type("PlayerUpgradeManager"), true);
            object previousUpgrade = upgradeInstance.GetValue(null); restore.Add(() => upgradeInstance.SetValue(null, previousUpgrade)); upgradeInstance.SetValue(null, upgrade);
            var healSkill = sources[0].gameObject.AddComponent(GameApi.Type("HealAndDamageAreaMA"));
            Field(healSkill, "areaOfEffect").SetValue(healSkill, lingeringObj);
            ((IList)Field(lingering, "damageModifyers").GetValue(lingering)).Add(modifier);
            ((IList)Field(lingering, "mustHaveTags").GetValue(lingering)).Add(Enum.Parse(GameApi.Type("TagManager+ETag"), "EnemyOwned"));
            RangeDamageProbe.Fx = lingeringObj;
            Vector3 previousTargetPosition = target.transform.position;
            target.transform.position = sources[0].transform.position + Vector3.forward * 6;
            health.SetValue(hp, 1000f); GameApi.Method("HealAndDamageAreaMA", "Attack", typeof(void)).Invoke(healSkill, null);
            Check(Near((float)health.GetValue(hp), 970), "真实持续区域首Tick同时应用范围与3倍伤害，观察HP=" + health.GetValue(hp), lines);
            lingeringObj.SetActive(false); RangeDamageProbe.Fx = fx; target.transform.position = previousTargetPosition; upgradeInstance.SetValue(null, previousUpgrade);
            damageFeature.Disable(); health.SetValue(hp, 1000f); Call(shotgun, "OnAttackHandler");
            Check(Near((float)health.GetValue(hp), 990), "关闭伤害功能后技能仍保留范围但恢复原伤害", lines);

            // 额外的有效距离判定：横扫和自适应攻击。
            var sweep = sources[0].gameObject.AddComponent(GameApi.Type("RoundSweepMA"));
            Field(sweep, "_innerRadius").SetValue(sweep, 0.5f); Field(sweep, "_outerRadius").SetValue(sweep, 2f);
            var inside = GameApi.Method("RoundSweepMA", "IsInsideSegment", typeof(bool), GameApi.TaggedType, typeof(Vector3), typeof(float), typeof(float));
            Check((bool)inside.Invoke(sweep, new object[] { target, origin, 0f, 180f }), "横扫技能第二道实际半径检查同步扩大", lines);
            Check(Near((float)Field(sweep, "_outerRadius").GetValue(sweep), 2) && Near((float)Field(sweep, "_innerRadius").GetValue(sweep), 0.5f), "横扫外半径恢复且最小距离保持原值", lines);
            var adaptive = sources[0].gameObject.AddComponent(GameApi.Type("AutoAttackPlayerUnitAdaptiveWeapons"));
            var priorityExt = Activator.CreateInstance(GameApi.Type("TargetPriorityExt")); GameApi.PriorityRange.SetValue(priorityExt, 2f); AttackReach.PriorityAttackDistance.SetValue(priorityExt, 2f);
            var listType = typeof(List<>).MakeGenericType(priorityExt.GetType()); var list = (IList)Activator.CreateInstance(listType); list.Add(priorityExt); Field(adaptive, "targetPriorityExts").SetValue(adaptive, list);
            AttackRange.Prefix(adaptive, out var adaptiveFrame);
            Check(Near((float)GameApi.PriorityRange.GetValue(priorityExt), 8) && Near((float)AttackReach.PriorityAttackDistance.GetValue(priorityExt), 8), "自适应武器索敌与实际开火距离共同扩大", lines);
            AttackRange.Postfix(adaptiveFrame);
            Check(Near((float)AttackReach.PriorityAttackDistance.GetValue(priorityExt), 2), "自适应开火距离恢复", lines);

            // 实际投射物飞行至远处目标并扣血，而不是直接追加伤害。
            ((IList)Field(weapon, "splashDamage").GetValue(weapon)).Clear(); ((IList)Field(weapon, "directDamage").GetValue(weapon)).Add(modifier);
            Field(weapon, "fxSpawnOnAttacker").SetValue(weapon, null); Field(weapon, "projectileSpeed").SetValue(weapon, 0f);
            var projectileObj = new GameObject("Verify_RangedProjectile"); projectileObj.SetActive(false); objects.Add(projectileObj); projectileObj.transform.position = origin;
            var projectile = projectileObj.AddComponent(GameApi.Type("AimbotProjectile")); health.SetValue(hp, 1000f);
            GameApi.Method("AimbotProjectile", "Fire", typeof(void), GameApi.Type("Weapon"), hpType, typeof(float), typeof(Vector3), GameApi.TaggedType, typeof(float), typeof(float))
                .Invoke(projectile, new object[] { weapon, hp, 2f, Vector3.zero, sources[0], 1f, 1f });
            Check(Near((float)Field(projectile, "remainingRange").GetValue(projectile), 8), "投射物获得选定来源的追踪距离倍率", lines);
            Field(projectile, "speed").SetValue(projectile, 100000f); Call(projectile, "Update");
            Check(Near((float)health.GetValue(hp), 990), "真实远程投射物命中6米目标并仅扣一次原伤害", lines);
            range.Disable(); RangeDamageProbe.Fx = null;
            target.gameObject.SetActive(false);
            managerInstance.SetValue(null, previousManager);
        }
    }
    internal sealed class RangeDamageProbe
    {
        internal static GameObject Fx;
        internal static bool Pool(GameObject __0, ref GameObject __result)
        {
            if (__0 != Fx) return true;
            __result = Fx; return false;
        }
    }
}
#endif
