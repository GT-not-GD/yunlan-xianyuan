using System;
using System.Reflection;
using System.Text;
using MelonLoader;

// ============================================================================
// YunLan mod v7.1.8 - MelonLoader direct-load route (own identity, no cache).
//
// Design lessons (v7.1.3 - v7.1.6 on-device evidence):
//   - compile refs MUST be the Unhollowed proxy (MelonLoader\Managed):
//     raw cpp2il dump shapes differ (static field vs property) ->
//     MissingMethodException / MissingFieldException. Verified closed:
//     [ref] path == runtime g location (YunLan_Diag.txt).
//   - every game-side member is resolved at RUNTIME via reflection
//     (field or property, any shape). Runtime truth from YunLan_Diag.txt:
//       g.world [property] -> WorldMgr
//       WorldMgr.playerUnit [property] -> WorldUnitBase
//       ... .data [property] -> WorldUnitData
//       ... .unitData [property] -> DataUnit+UnitInfoData
//       GetPoint() -> UnityEngine.Vector2Int
//       UITipItem.AddTip(System.String, Single)   <-- TWO params (v7.1.8 fix:
//         the old tutorial showed a 1-arg API; we now match both shapes)
//   - AddGridEvent(Vector2Int,int,DataObjectData,bool,bool) THREW
//     ArgumentOutOfRangeException inside game code with our args and is
//     suspected of breaking the shared map-event system (content mods such
//     as RuanTianFei stopped triggering) -> call REMOVED in v7.1.7.
//   - OnUpdate has a native try/catch + 500-error throttle: console never
//     spams; failures go to YunLan_TickErr.txt.
// ============================================================================

[assembly: MelonInfo(typeof(YunLanMod), "[World Move Event] YunLan", "7.1.8", "YunLan")]

/// <summary>MelonLoader mod entry (ML 0.5.4 callbacks verified against Fatury/GGBH)</summary>
public class YunLanMod : MelonMod
{
    private object corTick;          // TimerCoroutine boxed (no compile-time return binding)
    private bool diagDone;
    private string lastPoint;
    private object lastPtObj;        // previous GetPoint result (struct Equals for move detection)
    private bool moveFired;
    private bool chainLogged;
    private int tickCount;
    private int tickErr;

    /// <summary>Write probe as soon as ML loads us (earliest "code is alive" signal)</summary>
    public override void OnApplicationStart()
    {
        WriteProbe("YunLan_ML_Loaded.txt", "v7.1.8 MelonLoader loaded: YunLan");
        // Use ML's own logger: UnityEngine.Debug has assembly-binding risk
        // under IL2CPP (MissingMethodException observed on device in v7.1)
        MelonLogger.Msg("[YunLan] v7.1.8 MelonLoader direct-load OK");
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
                WriteProbe("YunLan_TickErr.txt", "v7.1.8 tick error #" + tickErr + ": " + e.GetType().Name + " " + e.Message);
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
            WriteProbe("YunLan_Heartbeat.txt", "v7.1.8 heartbeat (" + how + ") at scene " + sceneName);
        }
        catch (Exception e)
        {
            string m = e.Message;
            if (e.InnerException != null) m += " / inner: " + e.InnerException.Message;
            WriteProbe("YunLan_Heartbeat.txt", "v7.1.8 heartbeat failed: " + m);
        }
    }

    /// <summary>Reflection: find any Frame(Action,...) overload and invoke it.
    /// Runtime shape is Frame(Il2CppSystem.Action, Int32, Boolean) so the
    /// System.Action match normally fails and we stay OnUpdate-only (fine).</summary>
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

    /// <summary>UITipItem.AddTip via runtime type lookup. Runtime shape is
    /// (String, Single) [v7.1.6 Diag]; the old tutorial used (String) only --
    /// match BOTH so either API works. Float = display seconds (2f).</summary>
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
                ParameterInfo[] ps = ms[i].GetParameters();
                object[] a = null;
                if (ps.Length == 1 && ps[0].ParameterType == typeof(string))
                    a = new object[] { text };
                else if (ps.Length == 2 && ps[0].ParameterType == typeof(string) && ps[1].ParameterType == typeof(float))
                    a = new object[] { text, 2f };
                if (a == null) continue;
                ms[i].Invoke(null, a);
                return true;
            }
        }
        catch (Exception e)
        {
            string m = e.Message;
            if (e.InnerException != null) m = e.InnerException.Message;
            WriteProbe("YunLan_Move_Event.txt", "v7.1.8 AddTip failed: " + e.GetType().Name + " " + m);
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
    // AddGridEvent is intentionally NOT called anymore (v7.1.8): it threw
    // ArgumentOutOfRangeException inside game code and is suspected of
    // breaking the shared map-event system used by content mods.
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
        // display string via reflection on x/y: the boxed proxy struct's
        // ToString() returns ONLY the type name (on-device proof: Tick probe
        // showed "point=UnityEngine.Vector2Int"), so never compare ToString.
        string s = ExtractPoint(pt);

        tickCount++;
        if (!chainLogged)
        {
            chainLogged = true;
            MelonLogger.Msg("[YunLan] v7.1.8 world chain ready at " + s);
        }
        // periodic walk-state probe: proves whether GetPoint changes at all
        if (tickCount % 600 == 0)
            WriteProbe("YunLan_Tick.txt", "v7.1.8 tick#" + tickCount + " point=" + s + " last=" + (lastPoint == null ? "null" : lastPoint));

        // move detection: compare the boxed structs field-by-field
        // (ValueType.Equals works even when ToString does not)
        if (lastPtObj == null)
        {
            lastPtObj = pt;
            lastPoint = s;
            return;
        }
        bool changed = !pt.Equals(lastPtObj);
        lastPtObj = pt;
        if (changed)
        {
            lastPoint = s;
            // log EVERY step so the console shows detection even if the tip fails
            MelonLogger.Msg("[YunLan] v7.1.8 point -> " + s);
            if (!moveFired)
            {
                moveFired = true;
                bool tip = CallAddTip("World move event - YunLan v7.1.8");
                WriteProbe("YunLan_Move_Event.txt", "v7.1.8 move detected: " + s + " tip=" + (tip ? "ok" : "FAILED"));
                MelonLogger.Msg("[YunLan] v7.1.8 world move event fired, tip=" + (tip ? "ok" : "FAILED"));
            }
        }
    }

    /// <summary>"x,y" extracted by reflecting the boxed proxy struct's fields.
    /// Fallback is ToString() (type name only) - detection does not depend on it.</summary>
    private static string ExtractPoint(object pt)
    {
        try
        {
            object xo = GetMember(pt, null, "x");
            object yo = GetMember(pt, null, "y");
            if (xo != null && yo != null) return xo.ToString() + "," + yo.ToString();
        }
        catch
        {
        }
        return pt.ToString();
    }

    // ------------------------------------------------------------------
    // Diagnostics: dump runtime member shapes to YunLan_Diag.txt
    // ------------------------------------------------------------------

    /// <summary>Dump runtime signatures. Returns true when the g type resolved (no retry needed).</summary>
    private bool DumpDiag()
    {
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("v7.1.8 runtime diagnostics");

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
                        sb.AppendLine("  " + DescribeMethod(ms[i]));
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
                    if (ms[i].Name == "AddTip") sb.AppendLine("  " + DescribeMethod(ms[i]));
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

    /// <summary>Method + parameter names (names tell us what the float means).</summary>
    private static string DescribeMethod(MethodInfo m)
    {
        StringBuilder sb = new StringBuilder();
        sb.Append(m.ToString());
        ParameterInfo[] ps = m.GetParameters();
        sb.Append("  params:");
        for (int i = 0; i < ps.Length; i++)
            sb.Append(" [" + i + "]" + ps[i].ParameterType.Name + " " + ps[i].Name);
        return sb.ToString();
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
        WriteProbe("YunLan_ML_Unload.txt", "v7.1.8 quit");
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
