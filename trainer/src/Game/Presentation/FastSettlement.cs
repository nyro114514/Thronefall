using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace Thronefall.Trainer.Presentation
{
    internal sealed class FastSettlement : PresentationFeature
    {
        private static FastSettlement _active;
        private static readonly Type ScoreType = GameApi.Type("EndOfMatchScoreUIHelper");
        private static readonly Type FrameType = GameApi.Type("UIFrame");
        private static readonly FieldInfo ManagerInstance = Compatibility.Field(GameApi.Type("UIFrameManager"), "instance", GameApi.Type("UIFrameManager"), true);
        private static readonly FieldInfo ActiveFrame = Compatibility.Field(GameApi.Type("UIFrameManager"), "activeFrame", FrameType);
        private static readonly FieldInfo RewardFrame = Compatibility.Field(ScoreType, "rewardFrame", FrameType);
        private static readonly FieldInfo RewardButton = Compatibility.Field(ScoreType, "rewardAcceptButton", GameApi.Type("ThronefallUIElement"));
        private static readonly FieldInfo RewardWait = Compatibility.Field(ScoreType, "rewardWaitIndicator", typeof(GameObject));
        private static readonly MethodInfo CloseFrame = GameApi.Method("UIFrameManager", "CloseActiveFrame", typeof(void));
        private static readonly MethodInfo InputButton = Compatibility.Method(GameApi.Type("Rewired.Player", "Rewired_Core"), "GetButtonDown", typeof(bool), new[] { typeof(string) });
        private static readonly MethodInfo DeltaGetter = typeof(Time).GetProperty("unscaledDeltaTime").GetGetMethod();
        private static readonly ConstructorInfo WaitConstructor = typeof(WaitForSecondsRealtime).GetConstructor(new[] { typeof(float) });
        private Component _current;
        public override string Id => "fast_settlement";
        public override string Page => "物品与资源";
        public override string Title => "快速结算与升级";
        public override string Note => "缩短结算分数、经验条和升级展示的等待，自动收起已展示的解锁提示；保留正常奖励、存档和最终结算按钮。不会自动返回选关。";
        public override Persistence Persistence => Persistence.LocalOnly;
        protected override void OnBuildControls(FeatureControls ui) => ui.Label("开启后直接使用原生结算与奖励流程，只加快展示；停用后后续动画恢复原速。");
        protected override void OnEnable(Harmony harmony)
        {
            // 只改已核实的展示协程，不替换整个结算方法，不改全局时间。
            foreach (string name in new[] { "ActivateAnimation", "ClassicModeAnimationSequence", "ShowCampaignLevelBeatenRewards", "UnrollScores", "AddToOverallScore", "LockInScoreBump", "Bump", "PopShowTransform", "FillUpXPBar" })
                PatchIterator(harmony, ScoreType, name);
            PatchIterator(harmony, GameApi.Type("LevelUpScreenAnimation"), "Animation");
            FeaturePatch.Prefix<FastSettlement>(harmony, GameApi.Method("EndOfMatchScoreUIHelper", "OnActivate", typeof(void)), nameof(Observe));
            _active = this;
            // 允许在结算动画已经开始后启用；只在启用时查找一次，之后保留引用。
            var find = typeof(UnityEngine.Object).GetMethod("FindFirstObjectByType", new[] { typeof(Type) })
                ?? typeof(UnityEngine.Object).GetMethod("FindObjectOfType", new[] { typeof(Type) });
            _current = find?.Invoke(null, new object[] { ScoreType }) as Component;
        }
        protected override void OnDisable() { _active = null; _current = null; }
        protected override void OnTick()
        {
            if (!_current || !_current.gameObject.activeInHierarchy) return;
            var manager = GameApi.Live(ManagerInstance.GetValue(null));
            var reward = GameApi.Live(RewardFrame.GetValue(_current));
            var button = RewardButton.GetValue(_current) as Component;
            var wait = RewardWait.GetValue(_current) as GameObject;
            // 仅确认本结算拥有的奖励弹窗，绝不关闭最终结果页、选关或其他菜单。
            if (manager != null && reward != null && ReferenceEquals(ActiveFrame.GetValue(manager), reward)
                && button && button.gameObject.activeInHierarchy && wait && !wait.activeSelf)
                CloseFrame.Invoke(manager, null);
        }
        internal static void Observe(object __instance) { if (_active != null) _active._current = __instance as Component; }
        private static void PatchIterator(Harmony harmony, Type owner, string name)
        {
            Type iterator = null;
            foreach (var nested in owner.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic))
                if (nested.Name.StartsWith("<" + name + ">d__", StringComparison.Ordinal) && typeof(IEnumerator).IsAssignableFrom(nested))
                { if (iterator != null) throw new AmbiguousMatchException(name); iterator = nested; }
            if (iterator == null) throw new MissingMethodException(owner.FullName, name + " iterator");
            FeaturePatch.Transpiler<FastSettlement>(harmony, Compatibility.Method(iterator, "MoveNext", typeof(bool), Type.EmptyTypes), nameof(AnimationOnly));
        }
        internal static float AnimationDelta() => _active == null ? Time.unscaledDeltaTime : Mathf.Max(Time.unscaledDeltaTime, 10f);
        internal static WaitForSecondsRealtime AnimationWait(float seconds) => new WaitForSecondsRealtime(_active == null ? seconds : 0.001f);
        internal static bool AnimationInteract(object player, string button)
        {
            // 原生Interact分支使用剩余XP并限制在下一级门槛，避免大delta导致额外奖励。
            return _active != null && button == "Interact" || (bool)InputButton.Invoke(player, new object[] { button });
        }
        internal static IEnumerable<CodeInstruction> AnimationOnly(IEnumerable<CodeInstruction> instructions)
        {
            foreach (var instruction in instructions)
            {
                if (instruction.Calls(DeltaGetter)) { instruction.opcode = OpCodes.Call; instruction.operand = AccessTools.Method(typeof(FastSettlement), nameof(AnimationDelta)); }
                else if (instruction.opcode == OpCodes.Newobj && Equals(instruction.operand, WaitConstructor))
                { instruction.opcode = OpCodes.Call; instruction.operand = AccessTools.Method(typeof(FastSettlement), nameof(AnimationWait)); }
                else if (instruction.Calls(InputButton))
                { instruction.opcode = OpCodes.Call; instruction.operand = AccessTools.Method(typeof(FastSettlement), nameof(AnimationInteract)); }
                yield return instruction;
            }
        }
    }
}
