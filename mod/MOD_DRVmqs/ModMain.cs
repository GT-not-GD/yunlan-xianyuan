using System;
using System.Reflection;
using UnityEngine;
using MelonLoader;

// ============================================================================
// 云岚仙缘 v7.1 · MelonLoader 直载路线（自己的身份证，不借任何人的 cache）
//
// 依据（实锤）：
//   modkit/Latest.log = 真机 MelonLoader 会话：「Loading Mods... →
//   1 Mod Loaded → ModName v1.0.0.0 by GGBH_MOD」
//   → GGBH 自己就是从游戏目录 Mods\ 由 MelonLoader 直接加载的模组。
//   我们的 dll 只要带上自己的 MelonInfo，ML 同样会加载 ——
//   完全绕开 ModExportData.cache（加密身份证，短期无法自制）。
//
// 事件（软甜废同款机制，签名均从游戏元数据反解）：
//   g.timer.Frame(cb, 10, true)                    —— 每10帧心跳
//   g.world.mapEvent.AddGridEvent(玩家格, 6, null, false, true)
//   心跳里比对玩家格子坐标：首次移动 = 触发 → 右下提示 + 探针文件
// ============================================================================

[assembly: MelonInfo(typeof(YunLanMod), "【大世界移动事件】云岚仙缘", "7.1.0", "云岚")]

/// <summary>MelonLoader 模组入口（ML 0.5.4 回调签名已对照 Fatury/GGBH 实证）</summary>
public class YunLanMod : MelonMod
{
    private TimerCoroutine corTick;
    private bool gridPlaced;
    private string lastPoint;
    private bool moveFired;

    /// <summary>ML 加载成功即写探针（最早的“代码活着”信号）</summary>
    public override void OnApplicationStart()
    {
        WriteProbe("YunLan_ML_Loaded.txt", "v7.1 MelonLoader loaded: 云岚仙缘");
        // 用 ML 自己的日志器：UnityEngine.Debug 在 IL2CPP 下有程序集绑定风险（v7.1 实测 MissingMethodException）
        MelonLogger.Msg("[云岚仙缘] v7.1 MelonLoader 直载成功");
    }

    /// <summary>每个场景加载时启动心跳（g.timer 未就绪则等下个场景重试）</summary>
    public override void OnSceneWasLoaded(int buildIndex, string sceneName)
    {
        if (corTick != null) return;
        try
        {
            corTick = g.timer.Frame(new Action(Tick), 10, true);
            WriteProbe("YunLan_Heartbeat.txt", "v7.1 heartbeat started at scene " + sceneName);
        }
        catch
        {
            // 游戏全局尚未初始化 —— 下个场景再试
        }
    }

    /// <summary>每10帧：世界就绪后放一次格子事件 + 检测玩家是否移动</summary>
    private void Tick()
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
                    WriteProbe("YunLan_GridEvent.txt", "v7.1 AddGridEvent ok at " + p);
                }
                catch (Exception e)
                {
                    WriteProbe("YunLan_GridEvent.txt", "v7.1 AddGridEvent failed: " + e.Message);
                }
            }

            // 2) 移动检测：格子坐标变化 = 在大世界移动了
            string s = p.x + "," + p.y;
            if (lastPoint == null)
            {
                lastPoint = s;
                return;
            }
            if (!string.Equals(s, lastPoint))
            {
                lastPoint = s;
                if (!moveFired)
                {
                    moveFired = true;
                    WriteProbe("YunLan_Move_Event.txt", "v7.1 move detected: " + s);
                    try
                    {
                        UITipItem.AddTip("云岚仙缘 · 移动事件触发 v7.1");
                    }
                    catch
                    {
                    }
                    MelonLogger.Msg("[云岚仙缘] v7.1 大世界移动事件触发");
                }
            }
        }
        catch
        {
            // 不在大世界（主菜单/战斗/城镇）时 world 链可能为空 —— 静默跳过
        }
    }

    public override void OnApplicationQuit()
    {
        if (corTick != null)
        {
            try
            {
                g.timer.Stop(corTick);
            }
            catch
            {
            }
            corTick = null;
        }
        WriteProbe("YunLan_ML_Unload.txt", "v7.1 quit");
    }

    /// <summary>探针写盘（多落点：游戏根\MelonLoader\、BaseDirectory\MelonLoader\、Mods\ 旁）</summary>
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
}
