// [FIXED] 不修改 csproj 也能按真实 API 绑定游戏类型和私有字段。
using System;
using System.Collections.Concurrent;
using System.Reflection;

namespace Thronefall.Trainer
{
    internal static class GameMembers
    {
        private static readonly ConcurrentDictionary<string, Type> Types = new ConcurrentDictionary<string, Type>();
        internal static Type Type(string name, string assembly = "Assembly-CSharp") =>
            Types.GetOrAdd(name + ", " + assembly, key => System.Type.GetType(key, true));
        internal static MethodInfo Method(string type, string name, Type result, Type[] parameters = null, bool isStatic = false, string assembly = "Assembly-CSharp") =>
            Compatibility.Method(Type(type, assembly), name, result, parameters ?? System.Type.EmptyTypes, isStatic);
        internal static FieldInfo Field(string type, string name, Type valueType, bool isStatic = false, string assembly = "Assembly-CSharp") =>
            Compatibility.Field(Type(type, assembly), name, valueType, isStatic);
    }
}
