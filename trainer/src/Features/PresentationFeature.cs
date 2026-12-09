// 仅用于本机菜单/动画显示，不授予修改游戏对象的权限。
namespace Thronefall.Trainer
{
    internal abstract class PresentationFeature : TrainerFeature
    {
        public override FeatureScope Scope => FeatureScope.Presentation;
    }
}
