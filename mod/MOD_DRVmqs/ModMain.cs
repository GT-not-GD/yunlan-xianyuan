using System;
using System.Reflection;
using UnityEngine;

// ============================================================================
// 云岚仙缘 · 管线测试模组（免编辑器路线）
//
// 加载规则（反汇编 GGBH_MOD.dll 所得，实证于官方样例）：
//   1. loader 执行 asm.GetType(key + ".ModMain") → CreateInstance
//      → GetMethod("Init").Invoke(obj, null)；回到主界面时调 Destroy
//   2. key 来自模组 cache 的命名空间字段（LoadDll 命令的 values[1]）
//   3. ModMain.xml 只是编译器 XML 文档，与加载无关
//      （软甜废里这份是从样例抄的旧文件，名字都没改，照样能跑）
//   4. 官方模板的 ModMain = 普通类（无需继承基类），public Init/Destroy 即可
//
// 本模组借用样例 Mod_BCtMGR 的 cache（加密身份证，编辑器产物，暂时借一张），
// 因此同一 DLL 内提供两个命名空间入口，无论 loader 用哪个 key 都能命中：
//   MOD_DRVmqs.ModMain  = 我们自己的身份
//   MOD_BCtMGR.ModMain  = 借用 cache 的 key
// ============================================================================

/// <summary>两个入口共用的实现（只有被 loader 选中的那个会执行）</summary>
internal static class YunLanCore
{
    private static TimerCoroutine corUpdate;
    private static HarmonyLib.Harmony harmony;
    private static int heartbeats;
    private static bool booted;

    /// <summary>
    /// 探针A：ModMain 被实例化时触发（static ctor）。文件内容直接揭示 loader 用的 key。
    /// 写在 MelonLoader\ 下（与 GGBH_MOD 自己的标记文件同处），不依赖任何日志系统。
    /// </summary>
    public static void NoteCreated(string ns)
    {
        try
        {
            string p = System.IO.Path.Combine(
                Environment.CurrentDirectory, "MelonLoader", "YunLan_TypeCreated.txt");
            System.IO.File.WriteAllText(p,
                DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  type created: " + ns + ".ModMain");
        }
        catch
        {
        }
    }

    /// <summary>探针B：Init 被调用时触发</summary>
    public static void Boot(string who)
    {
        try
        {
            string p = System.IO.Path.Combine(
                Environment.CurrentDirectory, "MelonLoader", "YunLan_Init_Probe.txt");
            System.IO.File.WriteAllText(p,
                DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  Init fired: " + who);
        }
        catch
        {
        }

        if (booted) return;
        booted = true;

        // Harmony 装载（与官方模板一致；当前无补丁，PatchAll 为空操作）
        try
        {
            if (harmony != null)
            {
                harmony.UnpatchSelf();
                harmony = null;
            }
            harmony = new HarmonyLib.Harmony("MOD_DRVmqs");
            harmony.PatchAll(Assembly.GetExecutingAssembly());
        }
        catch (Exception e)
        {
            Debug.Log("[云岚仙缘] Harmony 失败: " + e.Message);
        }

        // 右下角浮动提示：进游戏一眼可见的验收信号
        try
        {
            UITipItem.AddTip("云岚仙缘 · 管线测试已加载 (" + who + ")");
        }
        catch (Exception e)
        {
            Debug.Log("[云岚仙缘] 提示失败: " + e.Message);
        }

        // 每 60 帧心跳一次，验证帧回调链路（g.timer）
        heartbeats = 0;
        corUpdate = g.timer.Frame(new Action(OnUpdate), 60, true);

        Debug.Log("[云岚仙缘] " + who + ".ModMain Init 完成，管线测试运行中");
    }

    private static void OnUpdate()
    {
        heartbeats++;
        if (heartbeats == 1)
        {
            Debug.Log("[云岚仙缘] 帧回调心跳 OK");
        }
    }

    public static void Shut()
    {
        if (corUpdate != null)
        {
            g.timer.Stop(corUpdate);
            corUpdate = null;
        }
        if (harmony != null)
        {
            harmony.UnpatchSelf();
            harmony = null;
        }
        booted = false;
        Debug.Log("[云岚仙缘] MOD 已卸载");
    }
}

namespace MOD_DRVmqs
{
    /// <summary>主入口（我们自己的命名空间）</summary>
    public class ModMain
    {
        static ModMain()
        {
            YunLanCore.NoteCreated("MOD_DRVmqs");
        }

        public void Init()
        {
            YunLanCore.Boot("MOD_DRVmqs");
        }

        /// <summary>每帧调用（官方模板同名方法，保持形状一致）</summary>
        public void OnUpdate()
        {
        }

        public void Destroy()
        {
            YunLanCore.Shut();
        }
    }
}

namespace MOD_BCtMGR
{
    /// <summary>借用 cache 的入口（样例 Mod_BCtMGR 的 key）</summary>
    public class ModMain
    {
        static ModMain()
        {
            YunLanCore.NoteCreated("MOD_BCtMGR");
        }

        public void Init()
        {
            YunLanCore.Boot("MOD_BCtMGR");
        }

        /// <summary>每帧调用（官方模板同名方法，保持形状一致）</summary>
        public void OnUpdate()
        {
        }

        public void Destroy()
        {
            YunLanCore.Shut();
        }
    }
}
