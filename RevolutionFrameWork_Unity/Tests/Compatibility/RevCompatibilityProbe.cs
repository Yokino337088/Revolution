using System;
using System.IO;
using System.Reflection;
using Revolution;
using UnityEditor;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;
using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
#endif

/// <summary>在隔离宿主中核对脚本、包资源与 UI 输入选择。入口用于编辑态验收。</summary>
public static class RevCompatibilityProbe
{
    /// <summary>读本轮输入和安装参数，实例化测试 EventSystem，再写入编译验收回执。</summary>
    public static void Run()
    {
        string mode = Argument("-revCompatibilityMode");
        string input = Argument("-revCompatibilityInput");
        if (EditorUtility.scriptCompilationFailed ||
            (mode == "upm") != (PackageInfo.FindForAssembly(typeof(RevInput).Assembly) != null))
        {
            throw new InvalidOperationException("编译状态或框架安装方式与本轮预期不符。");
        }
        RequireType("Revolution.Gal.RevGal, Revolution.Gal");
        RequireType("Revolution.HotUpdate.RevHotUpdate, Revolution.HotUpdate");
        RequireType("Revolution.RevAsset.RevAsset, Revolution.RevAsset");
        Type showtime = RequireType("Revolution.ShowTime.RevShowTime, Revolution.ShowTime");
        // 所有可选舞台能力必须来自同一份 ShowTime 安装。
        foreach (string module in new[] { "RevShowTimePortrait", "RevShowTimeLighting", "RevShowTimeHistory", "RevShowTimeFrame" })
        {
            if (RequireType($"Revolution.ShowTime.{module}, Revolution.ShowTime").Assembly != showtime.Assembly)
            {
                throw new InvalidOperationException($"ShowTime 安装缺少 {module}。");
            }
        }
        if ((mode == "upm") != (PackageInfo.FindForAssembly(showtime.Assembly) != null))
        {
            throw new InvalidOperationException("ShowTime 未从本轮指定的安装位置编译。");
        }
        RequireType("Revolution.Editor.ABBuildSetting, Revolution.Editor");
        if (Resources.Load<GameObject>("RevUIPrefab/RevUICanvas") == null)
        {
            throw new InvalidOperationException("框架的默认 UI 画布无法从当前安装位置加载。");
        }

        GameObject probe = new GameObject("RevCompatibilityProbe", typeof(EventSystem));
        try
        {
            Type root = RequireType("Revolution.RevUIRoot, Revolution.Runtime");
            root.GetMethod("AddInputModule", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { probe });
            BaseInputModule module = probe.GetComponent<BaseInputModule>();
            string expected = input == "new" ? "InputSystemUIInputModule" : "StandaloneInputModule";
            if (module == null || module.GetType().Name != expected)
            {
                throw new InvalidOperationException("UI 使用了与宿主不符的输入模块，预期 " + expected);
            }
            if (input == "new")
            {
                Type device = RequireType("Revolution.RevInputSystemDevice, Revolution.InputSystem");
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
                VerifyKeyboard(device);
#else
                throw new InvalidOperationException("宿主未启用预期的新输入独占模式。");
#endif
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(probe);
        }
        File.WriteAllText("Library/RevCompatibility.txt", $"{Application.unityVersion} {mode} {input}\n");
        Debug.Log("Revolution 兼容性导入已通过。");
    }

#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
    /// <summary>用临时的 Input System 键盘验证真实采样入口的按下与释放，结束即移除测试设备。</summary>
    private static void VerifyKeyboard(Type device)
    {
        Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
        try
        {
            object sampler = Activator.CreateInstance(device, nonPublic: true);
            MethodInfo poll = device.GetMethod("Poll", BindingFlags.Instance | BindingFlags.NonPublic);
            int space = (int)RevKey.Space;
            var pressed = new RevInputSnapshot();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
            InputSystem.Update();
            poll.Invoke(sampler, new object[] { pressed });
            var released = new RevInputSnapshot();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            InputSystem.Update();
            poll.Invoke(sampler, new object[] { released });
            if (!pressed.KeyHeld.Get(space) || released.KeyHeld.Get(space))
            {
                throw new InvalidOperationException("新输入键盘状态未进入框架快照。");
            }
        }
        finally
        {
            InputSystem.RemoveDevice(keyboard);
        }
    }
#endif

    /// <summary>通过程序集限定名确认目标扩展确实已编译并加载。</summary>
    private static Type RequireType(string name)
    {
        return Type.GetType(name, throwOnError: true);
    }

    /// <summary>读取由验证工作流传入的参数，缺失时让本轮验证失败。</summary>
    private static string Argument(string key)
    {
        string[] arguments = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(arguments, key);
        if (index < 0 || index + 1 >= arguments.Length)
        {
            throw new ArgumentException("缺少兼容性验证参数：" + key);
        }
        return arguments[index + 1];
    }
}
