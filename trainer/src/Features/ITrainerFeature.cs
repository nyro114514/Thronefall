// [FIXED] 功能接口：面板、开关、补丁事务都通过它。
namespace Thronefall.Trainer
{
    internal interface ITrainerFeature : IFeatureSwitch
    {
        string Page { get; }
        string Title { get; }
        string Note { get; }
        Persistence Persistence { get; }
        FeatureScope Scope { get; }
        string Error { get; }

        void Tick();
        void BuildControls(FeatureControls ui);
    }

    internal enum FeatureScope
    {
        Local,
        Host,
        Presentation
    }
}
