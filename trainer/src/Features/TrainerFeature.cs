// [FIXED] 功能基类：身份门控、独立 Harmony 组、异常回滚。
using System;
using HarmonyLib;

namespace Thronefall.Trainer
{
    internal abstract class TrainerFeature : ITrainerFeature
    {
        private Harmony _harmony;
        private string _harmonyId;

        public abstract string Id { get; }
        public abstract string Page { get; }
        public abstract string Title { get; }
        public virtual string Note => "";
        public abstract Persistence Persistence { get; }
        public abstract FeatureScope Scope { get; }
        public bool Enabled { get; private set; }
        public string Error { get; private set; }

        public void BuildControls(FeatureControls ui) => OnBuildControls(ui);
        protected virtual void OnBuildControls(FeatureControls ui) { }
        protected abstract void OnEnable(Harmony harmony);
        protected abstract void OnDisable();
        protected virtual void OnTick() { }

        public bool TryEnable()
        {
            if (Enabled) return true;
            Error = null;
            if (TrainerBehaviour.Instance == null || !TrainerBehaviour.Instance.GameplayAvailable)
            { Error = "游戏版本未通过检查或启动器已关闭。"; return false; }

            if (Scope != FeatureScope.Presentation && (RoleOverride.Effective(GameAdapter.Role) == NetworkRole.Unknown || GameAdapter.LocalPlayer == null))
            {
                Error = "身份未知，功能已锁定。";
                return false;
            }
            if (Scope == FeatureScope.Host && RoleOverride.Effective(GameAdapter.Role) == NetworkRole.Client)
            {
                Error = "仅房主可用。";
                return false;
            }
            if (Scope == FeatureScope.Local && GameAdapter.LocalPlayer == null)
            {
                Error = "尚未定位本地玩家。";
                return false;
            }

            var harmonyId = "thronefall.trainer." + Id;
            var harmony = new Harmony(harmonyId);
            try
            {
                OnEnable(harmony);
                _harmony = harmony;
                _harmonyId = harmonyId;
                Enabled = true;
                return true;
            }
            catch (Exception ex)
            {
                try { OnDisable(); } catch { }
                try { HarmonyCompat.Unpatch(harmony, harmonyId); } catch { }
                Error = "启用失败：" + ex.Message;
                return false;
            }
        }

        public void Disable()
        {
            if (!Enabled && _harmony == null)
            {
                Error = null;
                return;
            }
            try { OnDisable(); }
            catch (Exception ex) { Error = "停用失败：" + ex.Message; }
            finally
            {
                try { HarmonyCompat.Unpatch(_harmony, _harmonyId); } catch { }
                _harmony = null;
                _harmonyId = null;
                Enabled = false;
            }
        }

        public void Tick()
        {
            if (!Enabled) return;
            try { OnTick(); }
            catch (Exception ex)
            {
                Disable();
                Error = "运行异常：" + ex.Message;
            }
        }
    }
}
