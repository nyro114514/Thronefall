// [FIXED] 注入入口：全局命名空间且无参数，供注入器按名称查找。
using System;
using System.IO;
using System.Reflection;
using System.Threading;
using HarmonyLib;
using Thronefall.Trainer;

public static class TrainerBootstrap
{
    private static Harmony _harmony;
    private static string _harmonyId;
    private static int _created;

    public static void Install()
    {
        try
        {
            string payloadDirectory = Path.GetDirectoryName(typeof(TrainerBootstrap).Assembly.Location) ?? "";
            AppDomain.CurrentDomain.AssemblyResolve += (sender, args) => Resolve(args, payloadDirectory);
            TrainerLog.Bootstrap.LogInfo("注入入口已进入：" + payloadDirectory);

            Compatibility.CheckFiles(TrainerBehaviour.ManagedDirectory);

            MethodInfo anchor = GameAdapter.MainThreadAnchor ?? GenericAnchor();
            if (anchor == null)
            {
                TrainerLog.Bootstrap.LogError("未配置主线程锚点，面板不会加载。");
                return;
            }

            _harmonyId = "thronefall.trainer.bootstrap";
            _harmony = new Harmony(_harmonyId);
            _harmony.Patch(anchor, postfix: new HarmonyMethod(typeof(TrainerBootstrap), nameof(OnMainThread)));
            TrainerLog.Bootstrap.LogInfo("已挂载主线程锚点：" + anchor.DeclaringType?.FullName + "." + anchor.Name);
        }
        catch (Exception ex)
        {
            TrainerLog.Bootstrap.LogError(ex);
        }
    }

    private static void OnMainThread()
    {
        if (Interlocked.Exchange(ref _created, 1) != 0) return;
        try
        {
            var host = new UnityEngine.GameObject("Thronefall.Trainer");
            UnityEngine.Object.DontDestroyOnLoad(host);
            host.AddComponent<TrainerBehaviour>();
            try { HarmonyCompat.Unpatch(_harmony, _harmonyId); } catch { }
            _harmony = null;
            _harmonyId = null;
        }
        catch (Exception ex)
        {
            TrainerLog.Bootstrap.LogError(ex);
        }
    }

    private static MethodInfo GenericAnchor()
    {
        Type type = Type.GetType("UnityEngine.EventSystems.EventSystem, UnityEngine.UI");
        return type?.GetMethod("Update", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
    }

    private static Assembly Resolve(ResolveEventArgs args, string directory)
    {
        try
        {
            string name = new AssemblyName(args.Name).Name;
            string path = Path.Combine(directory, name + ".dll");
            return File.Exists(path) ? Assembly.LoadFrom(path) : null;
        }
        catch
        {
            return null;
        }
    }
}
