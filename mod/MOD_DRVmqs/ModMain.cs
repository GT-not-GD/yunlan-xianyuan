using System;
using System.Reflection;
using UnityEngine;

// ============================================================================
// 云岚仙缘 v6 · 软甜废同款测试包（按用户指示：删掉旧内容、模仿 2815019297 软甜废）
//
// 包装模仿（软甜废＝实测唯一能跑代码的模组）：
//   cache    = 软甜废的 ModExportData.cache（已知能通过游戏校验的身份证）
//   dll 名   = MOD_oeEtAh.dll（与其 cache 身份一致）
//   无 ModMain.xml（软甜废也没有）
//   主命名空间 = MOD_oeEtAh（软甜废 dll 的真实命名空间）
//
// 事件模仿（解剖软甜废 IL 实锤的机制）：
//   1. g.timer.Frame(cb, 10, true) —— 每10帧心跳（Frame(Action,int,bool) 签名已验证）
//   2. g.world.mapEvent.AddGridEvent(玩家格, 6, null, false, true)
//      —— 大世界格子事件，软甜废同款调用（玩家走到该格子触发）
//   心跳里比对玩家格子坐标：首次移动 = 事件触发 → 右下提示 + 探针文件
// ============================================================================

/// <summary>共用实现（只有被 loader 选中的命名空间入口会执行）</summary>
internal static class YunLanCore
{
    private static TimerCoroutine corTick;
    private static bool booted;
    private static bool gridPlaced;
    private static string lastPoint;
    private static int moves;

    /// <summary>探针写盘（多落点：游戏根\MelonLoader\、BaseDirectory\MelonLoader\、DLL 旁）</summary>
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
        WriteProbe("YunLan_TypeCreated.txt", "v6 type created: " + ns + ".ModMain");
    }

    /// <summary>探针B：Init 被调用时触发；同时启动移动检测心跳</summary>
    public static void Boot(string who)
    {
        WriteProbe("YunLan_Init_Probe.txt", "v6 Init fired: " + who);

        if (booted) return;
        booted = true;

        try
        {
            corTick = g.timer.Frame(new Action(Tick), 10, true);
            Debug.Log("[云岚仙缘] v6 Init " + who + " 心跳已启动");
        }
        catch (Exception e)
        {
            WriteProbe("YunLan_Move_Event.txt", "v6 Frame subscribe failed: " + e.Message);
        }
    }

    /// <summary>每10帧：世界就绪后放一次格子事件 + 检测玩家是否移动</summary>
    private static void Tick()
    {
        try
        {
            Vector2Int p = g.world.playerUnit.data.unitData.GetPoint();

            // 1) 大世界格子事件（软甜废同款调用，只放一次，结果记探针）
            if (!gridPlaced)
            {
                gridPlaced = true;
                try
                {
                    g.world.mapEvent.AddGridEvent(p, 6, null, false, true);
                    WriteProbe("YunLan_GridEvent.txt", "v6 AddGridEvent ok at " + p);
                }
                catch (Exception e)
                {
                    WriteProbe("YunLan_GridEvent.txt", "v6 AddGridEvent failed: " + e.Message);
                }
            }

            // 2) 移动检测：格子坐标变化 = 在大世界移动了
            string s = p.ToString();
            if (lastPoint == null)
            {
                lastPoint = s;
                return;
            }
            if (!string.Equals(s, lastPoint))
            {
                lastPoint = s;
                moves++;
                if (moves == 1)
                {
                    WriteProbe("YunLan_Move_Event.txt", "v6 move detected: " + s);
                    try
                    {
                        UITipItem.AddTip("云岚仙缘 · 移动事件触发 v6");
                    }
                    catch
                    {
                    }
                    Debug.Log("[云岚仙缘] v6 大世界移动事件触发");
                }
            }
        }
        catch
        {
            // 不在大世界（主菜单/战斗/城镇）时 world 链可能为空 —— 静默跳过
        }
    }

    /// <summary>回到主菜单/卸载时由 loader 调用</summary>
    public static void Shut()
    {
        if (corTick != null)
        {
            g.timer.Stop(corTick);
            corTick = null;
        }
        booted = false;
        WriteProbe("YunLan_Init_Probe.txt", "v6 Destroy called");
        Debug.Log("[云岚仙缘] v6 MOD 已卸载");
    }
}

// ---- 命名空间入口（主入口＝软甜废身份 MOD_oeEtAh；其余为 key 兜底，命中哪个跑哪个）----

namespace MOD_oeEtAh
{
    public class ModMain
    {
        static ModMain()
        {
            YunLanCore.NoteCreated("MOD_oeEtAh");
        }

        public void Init()
        {
            YunLanCore.Boot("MOD_oeEtAh");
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

namespace oeEtAh
{
    public class ModMain
    {
        static ModMain()
        {
            YunLanCore.NoteCreated("oeEtAh");
        }

        public void Init()
        {
            YunLanCore.Boot("oeEtAh");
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

namespace MOD_DRVmqs
{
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

        public void OnUpdate()
        {
        }

        public void Destroy()
        {
            YunLanCore.Shut();
        }
    }
}

namespace Mod_DRVmqs
{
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
