using System;
using System.Reflection;
using System.Text;
using UnityEngine;
using MelonLoader;

// ============================================================================
// YunLan mod v7.1.4 - MelonLoader direct-load route (own identity, no cache).
//
// Heartbeat is double-covered:
//   1) MelonMod.OnUpdate()  - ML native per-frame callback (primary)
//   2) reflection call of TimerMgr.Frame - adapts to whatever signature the
//      runtime assembly actually has (v7.1.x had MissingMethodException on a
//      compile-time bound Frame(Action,int,bool); reflection removes the guess)
// All runtime signatures are dumped to YunLan_Diag.txt for diagnosis.
// ============================================================================

[assembly: MelonInfo(typeof(YunLanMod), "[World Move Event] YunLan", "7.1.4", "YunLan")]

/// <summary>MelonLoader mod entry (ML 0.5.4 callbacks verified against Fatury/GGBH)</summary>
public class YunLanMod : MelonMod
{
    private object corTick;          // TimerCoroutine boxed (no compile-time return binding)
    private bool diagDone;
    private bool gridPlaced;
    private string lastPoint;
    private bool moveFired;

    /// <summary>Write probe as soon as ML loads us (earliest "code is alive" signal)</summary>
    public override void OnApplicationStart()
    {
        WriteProbe("YunLan_ML_Loaded.txt", "v7.1.4 MelonLoader loaded: YunLan");
        // Use ML's own logger: UnityEngine.Debug has assembly-binding risk
        // under IL2CPP (MissingMethodException observed on device in v7.1)
        MelonLogger.Msg("[YunLan] v7.1.4 MelonLoader direct-load OK");
        try
        {
            if (DumpDiag()) diagDone = true;
        }
        catch
        {
        }
    }

    /// <summary>Primary heartbeat: ML calls this every frame (no game API binding needed)</summary>
    public override void OnUpdate()
    {
        Tick();
    }

    /// <summary>Scene load: dump runtime signatures (retry until available) + reflection heartbeat</summary>
    public override void OnSceneWasLoaded(int buildIndex, string sceneName)
    {
        if (!diagDone)
        {
            try
            {
                diagDone = DumpDiag();
            }
            catch
            {
            }
        }
        if (corTick != null) return;
        try
        {
            corTick = StartFrameHeartbeat();
            string how = (corTick != null) ? "Frame-timer" : "OnUpdate-only";
            WriteProbe("YunLan_Heartbeat.txt", "v7.1.4 heartbeat (" + how + ") at scene " + sceneName);
        }
        catch (Exception e)
        {
            string m = e.Message;
            if (e.InnerException != null) m += " / inner: " + e.InnerException.Message;
            WriteProbe("YunLan_Heartbeat.txt", "v7.1.4 heartbeat start failed: " + m);
        }
    }

    /// <summary>Reflection: find any Frame(Action,...) overload and invoke it (signature-adaptive)</summary>
    private object StartFrameHeartbeat()
    {
        object timer = g.timer;
        if (timer == null) return null;
        Type t = timer.GetType();
        MethodInfo best = null;
        MethodInfo[] ms = t.GetMethods(BindingFlags.Public | BindingFlags.Instance);
        for (int i = 0; i < ms.Length; i++)
        {
            MethodInfo m = ms[i];
            if (m.Name != "Frame") continue;
            ParameterInfo[] ps = m.GetParameters();
            if (ps.Length < 1) continue;
            if (ps[0].ParameterType != typeof(Action)) continue;
            best = m;
            if (ps.Length == 3) break;
        }
        if (best == null) return null;
        ParameterInfo[] ps2 = best.GetParameters();
        object[] args = new object[ps2.Length];
        for (int i = 0; i < ps2.Length; i++)
        {
            Type pt = ps2[i].ParameterType;
            if (i == 0) args[i] = new Action(Tick);
            else if (pt == typeof(int)) args[i] = 10;
            else if (pt == typeof(float)) args[i] = (float)10;
            else if (pt == typeof(double)) args[i] = (double)10;
            else if (pt == typeof(bool)) args[i] = true;
            else if (pt.IsValueType) args[i] = Activator.CreateInstance(pt);
            else args[i] = null;
        }
        return best.Invoke(timer, args);
    }

    /// <summary>Dump runtime member signatures to YunLan_Diag.txt (works without game instances)</summary>
    private bool DumpDiag()
    {
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("v7.1.4 runtime diagnostics");

        Type tt = GetMemberType(typeof(g), "timer");
        if (tt == null)
        {
            sb.AppendLine("g.timer member not found");
        }
        else
        {
            sb.AppendLine("timer type: " + tt.FullName);
            sb.AppendLine("timer assembly: " + tt.Assembly.FullName);
            sb.AppendLine("timer location: " + tt.Assembly.Location);
            MethodInfo[] ms = tt.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static);
            for (int i = 0; i < ms.Length; i++)
            {
                if (ms[i].Name == "Frame" || ms[i].Name == "Stop")
                    sb.AppendLine("  " + ms[i].ToString());
            }
        }

        try
        {
            Type wt = GetMemberType(typeof(g), "world");
            Type met = (wt == null) ? null : GetMemberType(wt, "mapEvent");
            if (met == null)
            {
                sb.AppendLine("world/mapEvent member not found");
            }
            else
            {
                sb.AppendLine("mapEvent type: " + met.FullName + " @ " + met.Assembly.Location);
                MethodInfo[] ms = met.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static);
                for (int i = 0; i < ms.Length; i++)
                {
                    if (ms[i].Name == "AddGridEvent")
                        sb.AppendLine("  " + ms[i].ToString());
                }
            }
        }
        catch (Exception e)
        {
            sb.AppendLine("mapEvent diag failed: " + e.Message);
        }

        try
        {
            MethodInfo[] ms = typeof(UITipItem).GetMethods(BindingFlags.Public | BindingFlags.Static);
            for (int i = 0; i < ms.Length; i++)
            {
                if (ms[i].Name == "AddTip")
                    sb.AppendLine("  " + ms[i].ToString());
            }
        }
        catch (Exception e)
        {
            sb.AppendLine("tip diag failed: " + e.Message);
        }

        WriteProbe("YunLan_Diag.txt", sb.ToString());
        return tt != null;
    }

    private static Type GetMemberType(Type t, string name)
    {
        FieldInfo f = t.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance);
        if (f != null) return f.FieldType;
        PropertyInfo p = t.GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance);
        if (p != null) return p.PropertyType;
        return null;
    }

    /// <summary>Every frame: place the grid event once after world is ready + detect player move</summary>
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
                    WriteProbe("YunLan_GridEvent.txt", "v7.1.4 AddGridEvent ok at " + p);
                }
                catch (Exception e)
                {
                    WriteProbe("YunLan_GridEvent.txt", "v7.1.4 AddGridEvent failed: " + e.Message);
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
                    WriteProbe("YunLan_Move_Event.txt", "v7.1.4 move detected: " + s);
                    try
                    {
                        UITipItem.AddTip("World move event - YunLan v7.1.4");
                    }
                    catch
                    {
                    }
                    MelonLogger.Msg("[YunLan] v7.1.4 world move event fired");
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
                object timer = g.timer;
                if (timer != null)
                {
                    Type t = timer.GetType();
                    MethodInfo[] ms = t.GetMethods(BindingFlags.Public | BindingFlags.Instance);
                    for (int i = 0; i < ms.Length; i++)
                    {
                        if (ms[i].Name != "Stop") continue;
                        ParameterInfo[] ps = ms[i].GetParameters();
                        if (ps.Length == 1)
                        {
                            ms[i].Invoke(timer, new object[] { corTick });
                            break;
                        }
                    }
                }
            }
            catch
            {
            }
            corTick = null;
        }
        WriteProbe("YunLan_ML_Unload.txt", "v7.1.4 quit");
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
