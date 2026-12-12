using System;
using System.Reflection;
using System.Text;
using MelonLoader;

// ============================================================================
// YunLan mod v7.1.5 - MelonLoader direct-load route (own identity, no cache).
//
// Lessons from v7.1.3/v7.1.4 console errors:
//   - MissingMethodException on TimerMgr.Frame  (compile ref != runtime shape)
//   - MissingFieldException on WorldMgr.playerUnit (same root cause: the raw
//     cpp2il dump exposes static fields as fields, the Unhollowed proxy the
//     game actually loads exposes them as properties)
// Fix: EVERY game-side member is resolved at RUNTIME via reflection
// (field or property, any shape). Compile-time binds only MelonMod base
// and the type names g / (MelonLoader types). Console is throttled:
// OnUpdate has a native try/catch + error cap so nothing can ever spam.
// ============================================================================

[assembly: MelonInfo(typeof(YunLanMod), "[World Move Event] YunLan", "7.1.5", "YunLan")]

/// <summary>MelonLoader mod entry (ML 0.5.4 callbacks verified against Fatury/GGBH)</summary>
public class YunLanMod : MelonMod
{
    private object corTick;          // TimerCoroutine boxed (no compile-time return binding)
    private bool diagDone;
    private bool gridPlaced;
    private string lastPoint;
    private bool moveFired;
    private int tickErr;

    /// <summary>Write probe as soon as ML loads us (earliest "code is alive" signal)</summary>
    public override void OnApplicationStart()
    {
        WriteProbe("YunLan_ML_Loaded.txt", "v7.1.5 MelonLoader loaded: YunLan");
        // Use ML's own logger: UnityEngine.Debug has assembly-binding risk
        // under IL2CPP (MissingMethodException observed on device in v7.1)
        MelonLogger.Msg("[YunLan] v7.1.5 MelonLoader direct-load OK");
        try
        {
            if (DumpDiag()) diagDone = true;
        }
        catch
        {
        }
    }

    /// <summary>Primary heartbeat: ML native per-frame callback. Native try/catch
    /// (survives JIT inlining, unlike a callee's handler) + throttle = no console spam.</summary>
    public override void OnUpdate()
    {
        if (tickErr >= 500) return;
        try
        {
            Tick();
        }
        catch (Exception e)
        {
            tickErr++;
            if (tickErr == 1 || tickErr % 100 == 0)
                WriteProbe("YunLan_TickErr.txt", "v7.1.5 tick error #" + tickErr + ": " + e.GetType().Name + " " + e.Message);
        }
    }

    /// <summary>Scene load: dump runtime signatures (retry until available) + reflection heartbeat</summary>
    public override void OnSceneWasLoaded(int buildIndex, string sceneName)
    {
        try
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
            corTick = StartFrameHeartbeat();
            string how = (corTick != null) ? "Frame-timer" : "OnUpdate-only";
            WriteProbe("YunLan_Heartbeat.txt", "v7.1.5 heartbeat (" + how + ") at scene " + sceneName);
        }
        catch (Exception e)
        {
            string m = e.Message;
            if (e.InnerException != null) m += " / inner: " + e.InnerException.Message;
            WriteProbe("YunLan_Heartbeat.txt", "v7.1.5 heartbeat failed: " + m);
        }
    }

    /// <summary>Reflection: find any Frame(Action,...) overload and invoke it (signature-adaptive)</summary>
    private object StartFrameHeartbeat()
    {
        object timer = GetMember(null, typeof(g), "timer");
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

    // ------------------------------------------------------------------
    // Runtime reflection helpers: adaptive to field-or-property, any shape
    // ------------------------------------------------------------------

    /// <summary>Get a member value (field first, then property; instance or static). Null on any failure.</summary>
    private static object GetMember(object target, Type targetType, string name)
    {
        try
        {
            Type t = (target != null) ? target.GetType() : targetType;
            if (t == null) return null;
            const BindingFlags F = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
            FieldInfo fi = t.GetField(name, F);
            if (fi != null) return fi.GetValue(target);
            PropertyInfo pi = t.GetProperty(name, F);
            if (pi != null) return pi.GetValue(target, null);
        }
        catch
        {
        }
        return null;
    }

    /// <summary>Invoke a no-arg method by name on target. Result object or null.</summary>
    private static object CallNoArg(object target, string name)
    {
        try
        {
            if (target == null) return null;
            MethodInfo[] ms = target.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static);
            for (int i = 0; i < ms.Length; i++)
            {
                if (ms[i].Name != name) continue;
                if (ms[i].GetParameters().Length != 0) continue;
                return ms[i].Invoke(target, null);
            }
        }
        catch
        {
        }
        return null;
    }

    /// <summary>AddGridEvent with runtime-shaped arguments (fills by parameter type).</summary>
    private static bool CallAddGridEvent(object mapEvent, object point, string at)
    {
        try
        {
            if (mapEvent == null) return false;
            MethodInfo[] ms = mapEvent.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static);
            for (int i = 0; i < ms.Length; i++)
            {
                if (ms[i].Name != "AddGridEvent") continue;
                ParameterInfo[] ps = ms[i].GetParameters();
                if (ps.Length < 2) continue;
                if (point != null && !ps[0].ParameterType.IsInstanceOfType(point)) continue;
                int boolSeen = 0;
                object[] a = new object[ps.Length];
                for (int k = 0; k < ps.Length; k++)
                {
                    Type t = ps[k].ParameterType;
                    if (point != null && t.IsInstanceOfType(point)) a[k] = point;
                    else if (t == typeof(int)) a[k] = 6;
                    else if (t == typeof(bool)) { a[k] = (boolSeen == 0); boolSeen++; }
                    else if (t == typeof(float)) a[k] = (float)10;
                    else if (t == typeof(double)) a[k] = (double)10;
                    else if (t.IsValueType) a[k] = Activator.CreateInstance(t);
                    else a[k] = null;
                }
                ms[i].Invoke(mapEvent, a);
                WriteProbe("YunLan_GridEvent.txt", "v7.1.5 AddGridEvent ok at " + at);
                return true;
            }
            WriteProbe("YunLan_GridEvent.txt", "v7.1.5 AddGridEvent not found on " + mapEvent.GetType().FullName);
        }
        catch (Exception e)
        {
            string m = e.Message;
            if (e.InnerException != null) m = e.InnerException.Message;
            WriteProbe("YunLan_GridEvent.txt", "v7.1.5 AddGridEvent failed: " + e.GetType().Name + " " + m);
        }
        return false;
    }

    /// <summary>UITipItem.AddTip via runtime type lookup (no compile-time game type bind).</summary>
    private static bool CallAddTip(string text)
    {
        try
        {
            Type t = FindType("UITipItem");
            if (t == null) return false;
            MethodInfo[] ms = t.GetMethods(BindingFlags.Public | BindingFlags.Static);
            for (int i = 0; i < ms.Length; i++)
            {
                if (ms[i].Name != "AddTip") continue;
                if (ms[i].GetParameters().Length != 1) continue;
                ms[i].Invoke(null, new object[] { text });
                return true;
            }
        }
        catch
        {
        }
        return false;
    }

    private static Type FindType(string fullName)
    {
        try
        {
            Assembly[] asms = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < asms.Length; i++)
            {
                Type t = asms[i].GetType(fullName, false);
                if (t != null) return t;
            }
        }
        catch
        {
        }
        return null;
    }

    // ------------------------------------------------------------------
    // Tick: entire game chain resolved at RUNTIME (field or property)
    //   g -> world -> playerUnit -> data -> unitData -> GetPoint()
    // ------------------------------------------------------------------
    private void Tick()
    {
        object world = GetMember(null, typeof(g), "world");
        if (world == null) return;
        object pu = GetMember(world, null, "playerUnit");
        if (pu == null) return;
        object data = GetMember(pu, null, "data");
        if (data == null) return;
        object ud = GetMember(data, null, "unitData");
        if (ud == null) return;
        object pt = CallNoArg(ud, "GetPoint");
        if (pt == null) return;
        string s = pt.ToString();

        // 1) world-map grid event (reference-mod call pattern, placed once)
        if (!gridPlaced)
        {
            gridPlaced = true;
            object me = GetMember(world, null, "mapEvent");
            if (me == null)
                WriteProbe("YunLan_GridEvent.txt", "v7.1.5 mapEvent member missing on " + world.GetType().FullName);
            else
                CallAddGridEvent(me, pt, s);
        }

        // 2) move detection: point string change = moved on the world map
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
                WriteProbe("YunLan_Move_Event.txt", "v7.1.5 move detected: " + s);
                CallAddTip("World move event - YunLan v7.1.5");
                MelonLogger.Msg("[YunLan] v7.1.5 world move event fired");
            }
        }
    }

    // ------------------------------------------------------------------
    // Diagnostics: dump runtime member shapes to YunLan_Diag.txt
    // ------------------------------------------------------------------

    /// <summary>Dump runtime signatures. Returns true when the g type resolved (no retry needed).</summary>
    private bool DumpDiag()
    {
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("v7.1.5 runtime diagnostics");

        Type gT = null;
        try
        {
            gT = typeof(g);
            sb.AppendLine("g type: " + gT.FullName);
            // THE decisive line: which Assembly-CSharp the runtime really uses
            sb.AppendLine("g assembly: " + gT.Assembly.FullName);
            sb.AppendLine("g location: " + gT.Assembly.Location);
        }
        catch (Exception e)
        {
            sb.AppendLine("g diag failed: " + e.Message);
        }

        try
        {
            Type wT = GetMemberType(gT, "world");
            sb.AppendLine("  world: " + DescribeMember(gT, "world") + " -> " + TypeName(wT));
            if (wT != null)
            {
                Type puT = GetMemberType(wT, "playerUnit");
                sb.AppendLine("    playerUnit: " + DescribeMember(wT, "playerUnit") + " -> " + TypeName(puT));
                if (puT == null)
                {
                    sb.AppendLine("    world members mentioning unit/player:");
                    MemberInfo[] all = wT.GetMembers(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static);
                    for (int i = 0; i < all.Length; i++)
                    {
                        string n = all[i].Name.ToLower();
                        if (n.Contains("unit") || n.Contains("player"))
                            sb.AppendLine("      " + all[i].MemberType + " " + all[i].Name);
                    }
                }
                else
                {
                    Type dT = GetMemberType(puT, "data");
                    sb.AppendLine("      data: " + DescribeMember(puT, "data") + " -> " + TypeName(dT));
                    if (dT != null)
                    {
                        Type udT = GetMemberType(dT, "unitData");
                        sb.AppendLine("        unitData: " + DescribeMember(dT, "unitData") + " -> " + TypeName(udT));
                        if (udT != null)
                        {
                            MethodInfo[] ms = udT.GetMethods(BindingFlags.Public | BindingFlags.Instance);
                            for (int i = 0; i < ms.Length; i++)
                                if (ms[i].Name == "GetPoint") sb.AppendLine("          " + ms[i].ToString());
                        }
                    }
                }
                Type meT = GetMemberType(wT, "mapEvent");
                sb.AppendLine("    mapEvent: " + DescribeMember(wT, "mapEvent") + " -> " + TypeName(meT));
                if (meT != null)
                {
                    MethodInfo[] ms = meT.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static);
                    for (int i = 0; i < ms.Length; i++)
                        if (ms[i].Name == "AddGridEvent") sb.AppendLine("      " + ms[i].ToString());
                }
            }
        }
        catch (Exception e)
        {
            sb.AppendLine("world chain diag failed: " + e.Message);
        }

        try
        {
            Type tt = GetMemberType(gT, "timer");
            if (tt == null)
            {
                sb.AppendLine("timer: " + DescribeMember(gT, "timer") + " -> null");
            }
            else
            {
                sb.AppendLine("timer type: " + tt.FullName + " @ " + tt.Assembly.Location);
                MethodInfo[] ms = tt.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static);
                for (int i = 0; i < ms.Length; i++)
                {
                    if (ms[i].Name == "Frame" || ms[i].Name == "Stop")
                        sb.AppendLine("  " + ms[i].ToString());
                }
            }
        }
        catch (Exception e)
        {
            sb.AppendLine("timer diag failed: " + e.Message);
        }

        try
        {
            Type tipT = FindType("UITipItem");
            if (tipT == null)
            {
                sb.AppendLine("UITipItem type not found in loaded assemblies");
            }
            else
            {
                sb.AppendLine("tip type: " + tipT.FullName + " @ " + tipT.Assembly.Location);
                MethodInfo[] ms = tipT.GetMethods(BindingFlags.Public | BindingFlags.Static);
                for (int i = 0; i < ms.Length; i++)
                {
                    if (ms[i].Name == "AddTip") sb.AppendLine("  " + ms[i].ToString());
                }
            }
        }
        catch (Exception e)
        {
            sb.AppendLine("tip diag failed: " + e.Message);
        }

        WriteProbe("YunLan_Diag.txt", sb.ToString());
        return gT != null;
    }

    private static Type GetMemberType(Type t, string name)
    {
        if (t == null) return null;
        const BindingFlags F = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        try
        {
            FieldInfo f = t.GetField(name, F);
            if (f != null) return f.FieldType;
            PropertyInfo p = t.GetProperty(name, F);
            if (p != null) return p.PropertyType;
        }
        catch
        {
        }
        return null;
    }

    private static string DescribeMember(Type t, string name)
    {
        if (t == null) return name + ": (no declaring type)";
        const BindingFlags F = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        try
        {
            if (t.GetField(name, F) != null) return name + " [field]";
            if (t.GetProperty(name, F) != null) return name + " [property]";
        }
        catch
        {
        }
        return name + " [MISSING]";
    }

    private static string TypeName(Type t)
    {
        return (t == null) ? "null" : t.FullName;
    }

    public override void OnApplicationQuit()
    {
        if (corTick != null)
        {
            try
            {
                object timer = GetMember(null, typeof(g), "timer");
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
        WriteProbe("YunLan_ML_Unload.txt", "v7.1.5 quit");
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
