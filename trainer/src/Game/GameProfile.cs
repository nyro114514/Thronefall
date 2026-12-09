using System.Collections.Generic;
using System.Reflection;

namespace Thronefall.Trainer
{
    internal static class GameProfile
    {
        internal static readonly Dictionary<string, string> AssemblyHashes = new Dictionary<string, string>
        {
            { "Assembly-CSharp.dll", "18204F1DCB9FECFBB26606E28CD1593E814D1D6D93524FA322EF005233C0230B" }
        };

        internal static MethodInfo MainThreadAnchor => Compatibility.Method(typeof(UnityEngine.EventSystems.EventSystem), "Update", typeof(void), System.Type.EmptyTypes);
        internal static ITrainerFeature[] CreateFeatures() => new ITrainerFeature[]
        {
            new Host.KingCooldown(), new Host.AttackRange(), new Host.DamageMultiplier(), new Host.AttackSpeed(), new Host.Gold(),
            new Presentation.FastSettlement()
        };
    }
}
