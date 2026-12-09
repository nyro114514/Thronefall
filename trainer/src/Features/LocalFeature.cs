// [FIXED] 本地可用范围功能：客户端与房主都可启用。
namespace Thronefall.Trainer
{
    internal abstract class LocalFeature : TrainerFeature
    {
        public override FeatureScope Scope => FeatureScope.Local;
    }
}
