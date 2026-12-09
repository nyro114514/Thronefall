using System.Collections.Generic;

namespace Thronefall.Trainer
{
    public sealed partial class TrainerBehaviour
    {
        private FeatureStateController _featureStates;
        private readonly Dictionary<string, ConfigEntry<bool>> _featureChoices = new Dictionary<string, ConfigEntry<bool>>();
        private void InitializeFeatureStates()
        {
            _featureStates = new FeatureStateController(Features,
                id => { var entry = Config.Bind("功能启用状态", id, false, "进入可用上下文后自动恢复此功能；临时全部停用不会改写此选择。"); _featureChoices.Add(id, entry); return entry.Value; },
                (id, selected) => _featureChoices[id].Value = selected);
            _menuStatus = "参数和功能选择已载入；进入可用场景后自动恢复。";
        }
        private void RestoreSelectedFeatures()
        {
            _featureStates?.Reconcile(feature => CanActivate((ITrainerFeature)feature));
        }
        private bool CanActivate(ITrainerFeature feature)
        {
            if (!GameplayAvailable) return false;
            if (feature.Scope == FeatureScope.Presentation) return true;
            var role = RoleOverride.Effective(GameAdapter.Role);
            if (role == NetworkRole.Unknown || GameAdapter.LocalPlayer == null) return false;
            return feature.Scope != FeatureScope.Host || role != NetworkRole.Client;
        }
        private void ToggleAllFeatures()
        {
            if (_featureStates == null) return;
            _featureStates.SetSuspended(!_featureStates.Suspended);
            GameAdapter.DisableFeatures();
            RestoreSelectedFeatures();
            _menuStatus = _featureStates.Suspended ? "全部功能已临时停用；再次点击恢复之前的组合。" : "已恢复之前的功能组合；未就绪的功能等待可用场景。";
        }
    }
}
