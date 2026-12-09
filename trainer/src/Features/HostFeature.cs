// [FIXED] 仅房主功能：客户端启用会被框架拒绝。
namespace Thronefall.Trainer
{
    internal abstract class HostFeature : TrainerFeature
    {
        public override FeatureScope Scope => FeatureScope.Host;
    }
}
