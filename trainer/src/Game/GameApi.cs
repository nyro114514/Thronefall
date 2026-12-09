using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace Thronefall.Trainer
{
    internal static class GameApi
    {
        internal static Type Type(string name, string assembly = "Assembly-CSharp") => System.Type.GetType(name + ", " + assembly, true);
        internal static MethodInfo Method(string type, string name, Type result, params Type[] args) => Compatibility.Method(Type(type), name, result, args);
        internal static readonly Type TaggedType = Type("TaggedObject");
        internal static readonly Type ManualType = Type("ManualAttack");
        internal static readonly Type AutoType = Type("AutoAttack");
        internal static readonly Type PriorityType = Type("TargetPriority");
        internal static readonly FieldInfo PlayerInstance = Compatibility.Field(Type("PlayerMovement"), "instance", Type("PlayerMovement"), true);
        internal static readonly FieldInfo InteractionInstance = Compatibility.Field(Type("PlayerInteraction"), "instance", Type("PlayerInteraction"), true);
        internal static readonly FieldInfo ManualCooldown = Compatibility.Field(ManualType, "cooldown", typeof(float));
        internal static readonly FieldInfo ManualBuffer = Compatibility.Field(ManualType, "inputBuffer", typeof(float));
        internal static readonly FieldInfo ManualAuto = Compatibility.Field(ManualType, "autoAttack", typeof(bool));
        internal static readonly FieldInfo PriorityRange = Compatibility.Field(PriorityType, "range", typeof(float));
        internal static readonly PropertyInfo Tags = TaggedType.GetProperty("Tags") ?? throw new MissingMemberException("TaggedObject.Tags");
        internal static readonly PropertyInfo ManualWeapon = Type("PlayerInteraction").GetProperty("ManualAttack") ?? throw new MissingMemberException("PlayerInteraction.ManualAttack");
        internal static readonly PropertyInfo AutoWeapon = Type("PlayerInteraction").GetProperty("AutoAttack") ?? throw new MissingMemberException("PlayerInteraction.AutoAttack");

        internal static object Live(object value) => value is UnityEngine.Object obj ? (obj ? value : null) : value;
        internal static object Interaction => Live(InteractionInstance.GetValue(null));
        internal static Component Owner(object entity)
        {
            if (!(entity is Component component) || !component) return null;
            return TaggedType.IsInstanceOfType(component) ? component : component.GetComponentInParent(TaggedType, true);
        }
        internal static bool HasTag(Component owner, string tag)
        {
            if (!owner) return false;
            foreach (object value in (IEnumerable)Tags.GetValue(owner)) if (value.ToString() == tag) return true;
            return false;
        }
        internal static TargetGroup Group(object entity)
        {
            var owner = Owner(entity);
            if (!owner) return TargetGroup.None;
            if (HasTag(owner, "Player")) return GameAdapter.IsLocalPlayer(owner) ? TargetGroup.King : TargetGroup.None;
            bool building = HasTag(owner, "Building");
            if (HasTag(owner, "EnemyOwned")) return building ? TargetGroup.EnemyBuildings : TargetGroup.Enemies;
            if (!HasTag(owner, "PlayerOwned")) return TargetGroup.None;
            if (building) return TargetGroup.Buildings;
            return HasTag(owner, "PlayerUnit") ? TargetGroup.Soldiers : TargetGroup.None;
        }
        internal static IEnumerable<MethodInfo> AttackMethods()
        {
            var names = new HashSet<string> { "Update", "Tick", "Attack", "OnAttack", "OnAttackHandler", "CheckAndDamageTargets", "IsInsideSegment", "EffectDisable", "FindAutoAttackTarget", "FindAutoAttackTargets", "FindAttackTarget", "FindAttackTargetWithInfiniteRange" };
            foreach (var type in ManualType.Assembly.GetTypes())
            {
                if (!ManualType.IsAssignableFrom(type) && !AutoType.IsAssignableFrom(type)) continue;
                foreach (var method in type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    if (names.Contains(method.Name) && !method.IsAbstract && !method.ContainsGenericParameters && method.GetMethodBody() != null) yield return method;
            }
        }
    }

    [Flags]
    internal enum TargetGroup { None = 0, King = 1, Soldiers = 2, Buildings = 4, Enemies = 8, EnemyBuildings = 16 }

    internal sealed class TargetSelection
    {
        private readonly ConfigEntry<int> _value;
        internal TargetSelection(string section) => _value = TrainerBehaviour.Instance.Config.Bind(section, "作用对象", (int)TargetGroup.King);
        internal bool Matches(object entity) => (((TargetGroup)_value.Value) & GameApi.Group(entity)) != 0;
        internal void Draw(FeatureControls ui)
        {
            ui.Label("作用对象（可多选）");
            Item(ui, "国王", TargetGroup.King); Item(ui, "我方士兵", TargetGroup.Soldiers); Item(ui, "我方建筑", TargetGroup.Buildings);
            Item(ui, "敌方单位", TargetGroup.Enemies); Item(ui, "敌方建筑", TargetGroup.EnemyBuildings);
            var interaction = GameApi.Interaction;
            if (interaction != null && GameApi.Live(GameApi.AutoWeapon.GetValue(interaction)) == null && GameApi.Live(GameApi.ManualWeapon.GetValue(interaction)) == null)
                ui.Label("本关国王未装备攻击武器。若要增强塔或军队，请勾选我方建筑或我方士兵；只选国王不会改变它们。");
        }
        private void Item(FeatureControls ui, string name, TargetGroup flag) => ui.Toggle(name,
            () => (_value.Value & (int)flag) != 0,
            on => _value.Value = on ? _value.Value | (int)flag : _value.Value & ~(int)flag);
    }
}
