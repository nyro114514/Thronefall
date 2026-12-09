// [FIXED] 目标守卫：补丁方法用它判断目标是否属于本地可用范围。
namespace Thronefall.Trainer
{
    internal interface ITargetPolicy
    {
        bool IsOtherPlayer(object entity);
        bool IsLocalUsable(object entity);
    }

    internal static class TargetGuard
    {
        internal static bool CanModify(object target, ITargetPolicy policy)
        {
            if (target == null || policy == null) return false;
            if (policy.IsOtherPlayer(target)) return false;
            return policy.IsLocalUsable(target);
        }

        internal static bool CanModify(object target) => CanModify(target, GameAdapter.Policy);
    }
}
