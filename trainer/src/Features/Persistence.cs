// [FIXED] 功能效果的实际持久化方式；每个功能必须声明。
namespace Thronefall.Trainer
{
    internal enum Persistence
    {
        LocalOnly,
        NativePath,
        HostAuthority
    }
}
