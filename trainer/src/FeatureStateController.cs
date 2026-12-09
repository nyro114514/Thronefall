// 保存用户选择与临时实际效果分离；切关、会话失效、异常都不覆盖保存的组合。
using System;
using System.Collections.Generic;

namespace Thronefall.Trainer
{
    internal interface IFeatureSwitch
    {
        string Id { get; }
        bool Enabled { get; }
        bool TryEnable();
        void Disable();
    }

    internal sealed class FeatureStateController
    {
        private readonly List<IFeatureSwitch> _features;
        private readonly Dictionary<string, bool> _selected = new Dictionary<string, bool>(StringComparer.Ordinal);
        private readonly HashSet<string> _attempted = new HashSet<string>(StringComparer.Ordinal);
        private readonly Action<string, bool> _save;
        internal bool Suspended { get; private set; }

        internal FeatureStateController(IEnumerable<IFeatureSwitch> features, Func<string, bool> load, Action<string, bool> save)
        {
            _features = new List<IFeatureSwitch>(features); _save = save;
            foreach (var feature in _features) _selected.Add(feature.Id, load(feature.Id));
        }
        internal bool Selected(string id) => _selected.TryGetValue(id, out var value) && value;
        internal void Select(string id, bool value)
        {
            if (!_selected.ContainsKey(id)) throw new ArgumentException("未注册的功能：" + id);
            _selected[id] = value; _save(id, value); _attempted.Remove(id);
            if (!value) _features.Find(feature => feature.Id == id).Disable();
        }
        internal void SetSuspended(bool value)
        {
            Suspended = value;
            ResetContext();
        }
        internal void ResetContext()
        {
            foreach (var feature in _features) feature.Disable();
            _attempted.Clear();
        }
        internal void Reconcile(Func<IFeatureSwitch, bool> available)
        {
            foreach (var feature in _features)
            {
                bool ready = !Suspended && Selected(feature.Id) && available(feature);
                if (!ready)
                {
                    if (feature.Enabled) feature.Disable();
                    _attempted.Remove(feature.Id);
                }
                // 同一上下文中失败不每帧重试；用户重选、恢复或切关后才再次尝试。
                else if (!feature.Enabled && _attempted.Add(feature.Id)) feature.TryEnable();
            }
        }
    }
}
