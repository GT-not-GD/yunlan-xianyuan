using System;
using System.Reflection;
using UnityEngine;
using MelonLoader;

// ============================================================================
// YunLan mod v7.1.3 - MelonLoader direct-load route (own identity, no cache).
//
// Evidence (verified on device):
//   modkit/Latest.log shows MelonLoader loading GGBH from Mods\ ("1 Mod
//   Loaded ... by GGBH_MOD"). Our dll carries its own MelonInfo, so ML
//   loads it directly -- no ModExportData.cache, no borrowed identity.
//
// Event wiring (same mechanism as the reference mod; signatures recovered
// from the game metadata):
//   g.timer.Frame(cb, 10, true)   - heartbeat every 10 frames
//   g.world.mapEvent.AddGridEvent(point, 6, null, false, true)
//   heartbeat compares the player grid coordinate: first move = fire
//   -> bottom-right tip + probe file
// ============================================================================

[assembly: MelonInfo(typeof(YunLanMod), "[World Move Event] YunLan", "7.1.3", "YunLan")]

/// <summary>MelonLoader mod entry (ML 0.5.4 callbacks verified against Fatury/GGBH)</summary>
public class YunLanMod : MelonMod
{
    private TimerCoroutine corTick;
    private bool gridPlaced;
    private string lastPoint;
    private bool moveFired;

    /// <summary>Write probe as soon as ML loads us (earliest "code is alive" signal)</summary>
    public override void OnApplicationStart()
    {
        WriteProbe("YunLan_ML_Loaded.txt", "v7.1.3 MelonLoader loaded: YunLan");
        // Use ML's own logger: UnityEngine.Debug has assembly-binding risk
        // under IL2CPP (MissingMethodException observed on device in v7.1)
        MelonLogger.Msg("[YunLan] v7.1.3 MelonLoader direct-load OK");
    }

    /// <summary>Start the heartbeat on each scene load (retry next scene if g.timer not ready)</summary>
    public override void OnSceneWasLoaded(int buildIndex, string sceneName)
    {
        if (corTick != null) return;
        try
        {
            corTick = g.timer.Frame(new Action(Tick), 10, true);
            WriteProbe("YunLan_Heartbeat.txt", "v7.1.3 heartbeat started at scene " + sceneName);
        }
        catch
        {
            // game globals not initialized yet -- retry on the next scene
        }
    }

    /// <summary>Every 10 frames: place the grid event once after world is ready + detect player move</summary>
    private void Tick()
    {
        try
        {
            Vector2Int p = g.world.playerUnit.data.unitData.GetPoint();

            // 1) world-map grid event (reference-mod call pattern, placed once)
            if (!gridPlaced)
            {
                gridPlaced = true;
                try
                {
                    g.world.mapEvent.AddGridEvent(p, 6, null, false, true);
                    WriteProbe("YunLan_GridEvent.txt", "v7.1.3 AddGridEvent ok at " + p);
                }
                catch (Exception e)
                {
                    WriteProbe("YunLan_GridEvent.txt", "v7.1.3 AddGridEvent failed: " + e.Message);
                }
            }

            // 2) move detection: grid coordinate change = moved on the world map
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
                    WriteProbe("YunLan_Move_Event.txt", "v7.1.3 move detected: " + s);
                    try
                    {
                        UITipItem.AddTip("World move event - YunLan v7.1.3");
                    }
                    catch
                    {
                    }
                    MelonLogger.Msg("[YunLan] v7.1.3 world move event fired");
                }
            }
        }
        catch
        {
            // not on the world map (menu/battle/town): world chain may be null -- skip silently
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
        WriteProbe("YunLan_ML_Unload.txt", "v7.1.3 quit");
    }

    /// <summary>Write a probe file (multiple locations: game root\MelonLoader\, BaseDirectory\MelonLoader\, next to Mods\)</summary>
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
