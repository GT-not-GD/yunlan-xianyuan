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
// 因此同一 DLL 内提供多个命名空间入口，无论 loader 用哪个 key 都能命中：
//   MOD_DRVmqs / MOD_BCtMGR / Mod_DRVmqs / Mod_BCtMGR / BCtMGR / 修改游戏UI
// （对照实证：软甜废文件夹名叫「2815019297 软甜废」但命名空间是 MOD_oeEtAh
//   → key 只可能来自 cache 或 dll 文件名，不可能是文件夹名/显示名）
// ============================================================================

/// <summary>两个入口共用的实现（只有被 loader 选中的那个会执行）</summary>
internal static class YunLanCore
{
    private static TimerCoroutine corUpdate;
    private static HarmonyLib.Harmony harmony;
    private static int heartbeats;
    private static bool booted;

    /// <summary>
    /// 探针写盘（多落点防迷路）：程序目录、游戏根目录、DLL 所在目录各写一份，
    /// 只要类型被实例化/Init 被调用，至少一份会出现。不依赖任何日志系统。
    /// </summary>
    private static void WriteProbe(string fileName, string body)
    {
        string stamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + body;
        string[] dirs = new string[3];
        try
        {
            dirs[0] = System.IO.Path.Combine(Environment.CurrentDirectory, "MelonLoader");
        }
        catch
        {
        }
        try
        {
            dirs[1] = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "MelonLoader");
        }
        catch
        {
        }
        try
        {
            dirs[2] = System.IO.Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
        }
        catch
        {
        }
        for (int i = 0; i < dirs.Length; i++)
        {
            if (dirs[i] == null) continue;
            try
            {
                System.IO.File.WriteAllText(System.IO.Path.Combine(dirs[i], fileName), stamp);
            }
            catch
            {
            }
        }
    }

    /// <summary>探针A：ModMain 被实例化时触发（static ctor）。内容＝loader 实际用的 key。</summary>
    public static void NoteCreated(string ns)
    {
        WriteProbe("YunLan_TypeCreated.txt", "v5 type created: " + ns + ".ModMain");
    }

    /// <summary>探针B：Init 被调用时触发</summary>
    public static void Boot(string who)
    {
        WriteProbe("YunLan_Init_Probe.txt", "v5 Init fired: " + who);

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
            UITipItem.AddTip("云岚仙缘 · 管线测试已加载 v5 (" + who + ")");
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
    /// <summary>借用 cache 的入口（样例 dll 文件名/程序集名的 key）</summary>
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

// ---- 备选 key（每个命名空间一个入口，命中哪个跑哪个；未命中的纯属死代码）----

namespace Mod_DRVmqs
{
    /// <summary>文件夹名原样（Mod_DRVmqs）作为 key 的保险</summary>
    public class ModMain
    {
        static ModMain()
        {
            YunLanCore.NoteCreated("Mod_DRVmqs");
        }

        public void Init()
        {
            YunLanCore.Boot("Mod_DRVmqs");
        }

        public void OnUpdate()
        {
        }

        public void Destroy()
        {
            YunLanCore.Shut();
        }
    }
}

namespace Mod_BCtMGR
{
    /// <summary>样例文件夹名原样（Mod_BCtMGR）作为 key 的保险</summary>
    public class ModMain
    {
        static ModMain()
        {
            YunLanCore.NoteCreated("Mod_BCtMGR");
        }

        public void Init()
        {
            YunLanCore.Boot("Mod_BCtMGR");
        }

        public void OnUpdate()
        {
        }

        public void Destroy()
        {
            YunLanCore.Shut();
        }
    }
}

namespace BCtMGR
{
    /// <summary>裸 ID（BCtMGR）作为 key 的保险</summary>
    public class ModMain
    {
        static ModMain()
        {
            YunLanCore.NoteCreated("BCtMGR");
        }

        public void Init()
        {
            YunLanCore.Boot("BCtMGR");
        }

        public void OnUpdate()
        {
        }

        public void Destroy()
        {
            YunLanCore.Shut();
        }
    }
}

namespace 修改游戏UI
{
    /// <summary>cache 显示名（修改游戏UI）作为 key 的保险</summary>
    public class ModMain
    {
        static ModMain()
        {
            YunLanCore.NoteCreated("修改游戏UI");
        }

        public void Init()
        {
            YunLanCore.Boot("修改游戏UI");
        }

        public void OnUpdate()
        {
        }

        public void Destroy()
        {
            YunLanCore.Shut();
        }
    }
}
