using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using MelonLoader;

// ============================================================================
// YunLan mod v7.3.1 - MelonLoader direct-load route (own identity, no cache).
//
// Design lessons (v7.1.3 - v7.1.8 on-device evidence):
//   - compile refs MUST be the Unhollowed proxy (MelonLoader\Managed):
//     raw cpp2il dump shapes differ -> MissingMethod/MissingField exceptions.
//     Verified closed: [ref] path == runtime g location (YunLan_Diag.txt).
//   - every game-side member is resolved at RUNTIME via reflection
//     (field or property, any shape). Runtime truth:
//       g.world [property] -> WorldMgr -> playerUnit [property]
//       -> data [property] -> unitData [property] -> GetPoint()
//   - GetPoint() boxed proxy struct ToString() returns ONLY the type name
//     (proof: "point=UnityEngine.Vector2Int") -> detect moves with struct
//     Equals; display by reflecting the x/y fields.
//   - UITipItem.AddTip(String, Single durTime) runs but is easy to miss;
//     v7.1.9 adds an NPC-style dialogue panel built with Unity UI (the
//     same approach Fatury uses: Canvas + Image + Text). Texts come from
//     YunLanDialog.txt (DATA file - Chinese allowed there, not in code).
//   - RUNTIME STRIPPING (v7.1.9 on-device): the Il2Cpp proxy GameObject has
//     NO ctor(string, Type[]) -> MissingMethodException at JIT of the whole
//     method. Creation must use only game-proven members, each strategy in
//     its own method so one missing member cannot poison the rest.
//   - AddGridEvent THREW ArgumentOutOfRangeException inside game code and
//     is suspected of breaking the shared map-event system -> REMOVED in
//     v7.1.7. Do not call it.
//   - OnUpdate has a native try/catch + 500-error throttle: console never
//     spams; failures go to YunLan_TickErr.txt.
//   - DumpDramaApi() scans Assembly-CSharp for drama/dialogue types into
//     YunLan_DramaApi.txt: path toward the game's own story-dialogue UI
//     (the system RuanTianFei uses; Fatury references UIDramaBase).
// ============================================================================

[assembly: MelonInfo(typeof(YunLanMod), "[World Move Event] YunLan", "7.2.5", "YunLan")]

/// <summary>MelonLoader mod entry (ML 0.5.4 callbacks verified against Fatury/GGBH)</summary>
public class YunLanMod : MelonMod
{
    private object corTick;          // TimerCoroutine boxed (no compile-time return binding)
    private bool diagDone;
    private bool dramaDumped;
    private string lastPoint;
    private object lastPtObj;        // previous GetPoint result (struct Equals for move detection)
    private bool moveFired;
    private bool popupActive;     // game popup open (max 1 per step, v7.3.1)
    private bool apiDumped;       // GameApi dump done once (v7.3.1)
    private bool skillLoaded;     // skill state loaded (v7.3.1)
    private readonly List<string> skillAffixes = new List<string>();  // skill affixes
    private readonly List<string> skillFrags = new List<string>();    // fragment pool
    private readonly Queue<string> popupQueue = new Queue<string>();  // walk->popup queue (v7.3.1)
    private string busyWhat = "";               // current blocking popup (state-change probe)
    private DateTime busySince = DateTime.MinValue;
    private int pumpFails;                      // consecutive open failures (drop after 3)
    private readonly HashSet<string> uiDumpedTypes = new HashSet<string>();
    private bool chainLogged;
    private int tickCount;
    private int tickErr;

    // NPC-style dialogue panel (Unity UI, created lazily on first move)
    private GameObject dlgRoot;
    private Text dlgNameText;
    private Text dlgBodyText;
    private int hideAtTick = -1;
    private string[] dlgNames;
    private string[] dlgTexts;
    private int dlgLastIndex = -1;
    private System.Random rnd = new System.Random();

    // --- dual-channel coordination (ML channel vs ModExportData game channel) ---
    /// <summary>Set by YunLan.ModMain.Init: the game's package loader now
    /// drives execution; the MelonLoader-channel instance must yield.</summary>
    public static bool GameChannelActive;
    /// <summary>True on the instance created by the game channel.</summary>
    public bool isGameCore;
    /// <summary>v7.3.1: true only once the game-channel ModMain.OnUpdate has
    /// actually been called. The ML instance yields ONLY when this is proven —
    /// v7.2.3 yielded on GameChannelActive alone and ended up with zero ticks
    /// (no chain ready / no popup) when the game never drove us.</summary>
    public static bool GameDriving;
    /// <summary>Frames this instance spent yielding (probe cadence).</summary>
    private int yieldCount;
    /// <summary>One-shot latch for the chain-stop probe.</summary>
    private bool chainStopped;

    /// <summary>Write probe as soon as ML loads us (earliest "code is alive" signal)</summary>
    public override void OnApplicationStart()
    {
        WriteProbe("YunLan_ML_Loaded.txt", "v7.3.1 MelonLoader loaded: YunLan");
        // Use ML's own logger: UnityEngine.Debug has assembly-binding risk
        // under IL2CPP (MissingMethodException observed on device in v7.1)
        MelonLogger.Msg("[YunLan] v7.3.1 MelonLoader direct-load OK");
        try
        {
            if (DumpDiag()) diagDone = true;
        }
        catch
        {
        }
        try
        {
            DumpDramaApi();
        }
        catch
        {
        }
        try
        {
            DumpModsDir();
        }
        catch
        {
        }
    }

    /// <summary>Primary heartbeat: ML native per-frame callback. Native try/catch
    /// (survives JIT inlining, unlike a callee's handler) + throttle = no console spam.</summary>
    public override void OnUpdate()
    {
        // v7.3.1: yield ONLY when the game channel is PROVEN to drive
        // (GameDriving set by ModMain.OnUpdate first call). Otherwise keep
        // ticking — double-tick for one frame at most is benign (move
        // detection is idempotent: the second caller sees no change).
        if (GameChannelActive && !isGameCore && GameDriving)
        {
            yieldCount++;
            if (yieldCount == 1 || yieldCount % 600 == 0)
                WriteProbe("YunLan_MLYield.txt", "v7.3.1 ML instance yielding #" + yieldCount + " (game channel driving)");
            return;
        }
        if (tickErr >= 500) return;
        try
        {
            Tick();
        }
        catch (Exception e)
        {
            tickErr++;
            if (tickErr == 1 || tickErr % 100 == 0)
                WriteProbe("YunLan_TickErr.txt", "v7.3.1 tick error #" + tickErr + ": " + e.GetType().Name + " " + e.Message);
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
            // hide the dialogue panel when the scene changes (it may be gone anyway)
            hideAtTick = -1;
            try
            {
                if (dlgRoot != null) dlgRoot.SetActive(false);
            }
            catch
            {
            }
            if (corTick != null) return;
            corTick = StartFrameHeartbeat();
            string how = (corTick != null) ? "Frame-timer" : "OnUpdate-only";
            WriteProbe("YunLan_Heartbeat.txt", "v7.3.1 heartbeat (" + how + ") at scene " + sceneName);
        }
        catch (Exception e)
        {
            string m = e.Message;
            if (e.InnerException != null) m += " / inner: " + e.InnerException.Message;
            WriteProbe("YunLan_Heartbeat.txt", "v7.3.1 heartbeat failed: " + m);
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
    /// match BOTH so either API works. Float = durTime seconds (2f).</summary>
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
            WriteProbe("YunLan_Move_Event.txt", "v7.3.1 AddTip failed: " + e.GetType().Name + " " + m);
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
    // NPC-style dialogue panel (built once with Unity UI, like Fatury)
    // ------------------------------------------------------------------

    /// <summary>Load lines from YunLanDialog.txt next to the dll (DATA file:
    /// format "Speaker|Line", # comments; English fallback if missing).</summary>
    private void LoadDialogue()
    {
        if (dlgTexts != null) return;
        List<string> names = new List<string>();
        List<string> texts = new List<string>();
        string path = null;
        try
        {
            // ML 0.5.4 leaves Assembly.Location empty ("Invalid path" on
            // GetDirectoryName) - BaseDirectory is the game root and works
            // (WriteProbe dirs[1] has always landed there).
            path = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Mods", "YunLanDialog.txt");
        }
        catch
        {
        }
        try
        {
            if (path == null || !System.IO.File.Exists(path))
            {
                string dir = System.IO.Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
                if (!string.IsNullOrEmpty(dir)) path = System.IO.Path.Combine(dir, "YunLanDialog.txt");
            }
            if (path != null && System.IO.File.Exists(path))
            {
                string[] ls = System.IO.File.ReadAllLines(path);
                for (int i = 0; i < ls.Length; i++)
                {
                    string line = ls[i].Trim();
                    if (line.Length == 0 || line[0] == '#') continue;
                    int bar = line.IndexOf('|');
                    if (bar > 0)
                    {
                        names.Add(line.Substring(0, bar).Trim());
                        texts.Add(line.Substring(bar + 1).Trim());
                    }
                    else
                    {
                        names.Add("YunLan");
                        texts.Add(line);
                    }
                }
            }
        }
        catch
        {
        }
        if (texts.Count == 0)
        {
            names.Add("YunLan");
            texts.Add("You took a step - the mountains stir around you.");
        }
        dlgNames = names.ToArray();
        dlgTexts = texts.ToArray();
    }

    /// <summary>Create the dialogue panel. RUNTIME TRUTH accumulated:
    ///   v7.1.9: GameObject(String,Type[]) is stripped -> MissingMethod.
    ///   v7.1.10: AddComponent&lt;RectTransform&gt;() does NOT convert a
    ///   Transform -> InvalidCastException; ML gives Assembly no Location.
    ///   v7.1.11 (transcribed from Fatury.dll IL for THIS game): new
    ///   GameObject(name) + AddComponent of a UI component -> Unity's
    ///   RequireComponent adds the RectTransform natively -> then
    ///   GetComponent&lt;RectTransform&gt;(). Every member used here appears
    ///   in Fatury's real IL (name-ctor x12, AddComponent, GetComponent,
    ///   anchor*/color/text/fontSize/alignment setters, Canvas renderMode).</summary>
    private bool EnsureDialogueUi()
    {
        if (dlgRoot != null) return true;
        try
        {
            LoadDialogue();
        }
        catch
        {
        }
        try
        {
            BuildDialogParts();
            WriteProbe("YunLan_Popup.txt", "v7.3.1 UI created font=" + (dlgBodyText != null && dlgBodyText.font != null ? "ok" : "NULL"));
            return true;
        }
        catch (Exception e)
        {
            WriteProbe("YunLan_Popup.txt", "v7.3.1 build failed: " + e.GetType().Name + " " + e.Message);
            return false;
        }
    }

    /// <summary>Fatury pattern: GO with name ctor, add UI component (its
    /// RequireComponent supplies the RectTransform), SetParent, then
    /// GetComponent&lt;RectTransform&gt; for anchors.</summary>
    private void BuildDialogParts()
    {
        GameObject c = new GameObject("YunLanDialogCanvas");
        Canvas canvas = c.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        TryBoostCanvas(canvas);

        GameObject p = new GameObject("YunLanDialogPanel");
        Image img = p.AddComponent<Image>();
        p.transform.SetParent(c.transform, false);
        RectTransform pr = p.GetComponent<RectTransform>();
        pr.anchorMin = new Vector2(0.02f, 0.03f);
        pr.anchorMax = new Vector2(0.98f, 0.24f);
        pr.anchoredPosition = new Vector2(0f, 0f);
        pr.sizeDelta = new Vector2(0f, 0f);
        img.color = new Color(0.04f, 0.05f, 0.08f, 0.87f);

        GameObject n = new GameObject("YunLanDialogName");
        Text nt = n.AddComponent<Text>();
        n.transform.SetParent(p.transform, false);
        RectTransform nr = n.GetComponent<RectTransform>();
        nr.anchorMin = new Vector2(0.02f, 0.70f);
        nr.anchorMax = new Vector2(0.98f, 0.95f);
        nr.anchoredPosition = new Vector2(0f, 0f);
        nr.sizeDelta = new Vector2(0f, 0f);

        GameObject b = new GameObject("YunLanDialogBody");
        Text bt = b.AddComponent<Text>();
        b.transform.SetParent(p.transform, false);
        RectTransform br = b.GetComponent<RectTransform>();
        br.anchorMin = new Vector2(0.02f, 0.08f);
        br.anchorMax = new Vector2(0.98f, 0.68f);
        br.anchoredPosition = new Vector2(0f, 0f);
        br.sizeDelta = new Vector2(0f, 0f);

        Font f = null;
        try
        {
            f = GetUiFont();
        }
        catch (Exception e)
        {
            WriteProbe("YunLan_Popup.txt", "v7.3.1 font resolve failed: " + e.GetType().Name + " " + e.Message);
        }
        nt.fontSize = 24;
        nt.color = new Color(1f, 0.84f, 0.35f);
        nt.alignment = TextAnchor.MiddleLeft;
        bt.fontSize = 26;
        bt.color = new Color(0.95f, 0.95f, 0.95f);
        bt.alignment = TextAnchor.UpperLeft;
        TrySetFont(nt, bt, f);
        // v7.3.1: verify the assignment STUCK; if not, walk every Font loaded
        // in memory (CJK-preferred first) until one takes.
        if (nt.font == null)
        {
            try
            {
                Font[] fs = Resources.FindObjectsOfTypeAll<Font>();
                Font first = PickBestFont(fs);
                if (first != null)
                {
                    try { nt.font = first; bt.font = first; } catch { }
                    WriteProbe("YunLan_Font.txt", "retry first=" + first.name + " stuck=" + (nt.font != null));
                }
                if (nt.font == null && fs != null)
                {
                    for (int i = 0; i < fs.Length; i++)
                    {
                        if (fs[i] == null || fs[i] == first) continue;
                        try { nt.font = fs[i]; bt.font = fs[i]; } catch { continue; }
                        if (nt.font != null)
                        {
                            WriteProbe("YunLan_Font.txt", "retry stuck=" + fs[i].name);
                            break;
                        }
                    }
                }
            }
            catch (Exception e)
            {
                WriteProbe("YunLan_Font.txt", "retry ex=" + e.GetType().Name + " " + e.Message);
            }
        }

        dlgNameText = nt;
        dlgBodyText = bt;
        dlgRoot = c;
        SetupDontDestroy(c);
    }

    /// <summary>Isolated methods: a JIT-time missing member in them must not
    /// poison BuildDialogParts (v7.1.9 lesson).</summary>
    private static void TryBoostCanvas(Canvas canvas)
    {
        canvas.sortingOrder = 32000;
    }

    private static void TrySetFont(Text nt, Text bt, Font f)
    {
        if (f == null) return;
        nt.font = f;
        bt.font = f;
    }

    private static void SetupDontDestroy(GameObject c)
    {
        UnityEngine.Object.DontDestroyOnLoad(c);
    }

    /// <summary>Font candidates for the Chinese dialogue. v7.3.1: EVERY source
    /// logs to YunLan_Font.txt (separate file — later probes cannot overwrite
    /// it), two new sources added (all Fonts loaded in memory / OS font array),
    /// and callers re-try until the assignment actually sticks.</summary>
    private static Font GetUiFont()
    {
        try
        {
            Text[] ts = UnityEngine.Object.FindObjectsOfType<Text>();
            int noFont = 0;
            for (int i = 0; i < ts.Length; i++)
            {
                if (ts[i] == null) continue;
                if (ts[i].font != null)
                {
                    WriteProbe("YunLan_Font.txt", "src=uiText font=" + ts[i].font.name);
                    return ts[i].font;
                }
                noFont++;
            }
            WriteProbe("YunLan_Font.txt", "uiText no-font count=" + noFont + " total=" + ts.Length);
        }
        catch (Exception e)
        {
            WriteProbe("YunLan_Font.txt", "uiText ex=" + e.GetType().Name + " " + e.Message);
        }
        try
        {
            // any Font object already loaded in memory (game UI / builtin)
            Font[] fs = Resources.FindObjectsOfTypeAll<Font>();
            Font best = PickBestFont(fs);
            if (best != null)
            {
                WriteProbe("YunLan_Font.txt", "src=loaded font=" + best.name + " total=" + fs.Length);
                return best;
            }
            WriteProbe("YunLan_Font.txt", "loaded none total=" + (fs == null ? -1 : fs.Length));
        }
        catch (Exception e)
        {
            WriteProbe("YunLan_Font.txt", "loaded ex=" + e.GetType().Name + " " + e.Message);
        }
        try
        {
            // Windows Chinese-capable OS fonts (array overload: any one name)
            string[] names = new string[] { "Microsoft YaHei", "SimHei", "SimSun", "Microsoft JhengHei", "Arial" };
            Font os = Font.CreateDynamicFontFromOSFont(names, 24);
            if (os != null)
            {
                WriteProbe("YunLan_Font.txt", "src=os font=" + os.name);
                return os;
            }
            WriteProbe("YunLan_Font.txt", "os=null");
        }
        catch (Exception e)
        {
            WriteProbe("YunLan_Font.txt", "os ex=" + e.GetType().Name + " " + e.Message);
        }
        try
        {
            Font b = TryBuiltinFont();
            WriteProbe("YunLan_Font.txt", "src=builtin " + (b == null ? "null" : b.name));
            return b;
        }
        catch (Exception e)
        {
            WriteProbe("YunLan_Font.txt", "builtin ex=" + e.GetType().Name + " " + e.Message);
        }
        return null;
    }

    /// <summary>Prefer a CJK-capable face (dialogue is Chinese), else any.</summary>
    private static Font PickBestFont(Font[] fs)
    {
        if (fs == null || fs.Length == 0) return null;
        string[] prefer = new string[] { "YaHei", "SimHei", "SimSun", "JhengHei", "Noto", "Han", "Hei", "Song" };
        for (int p = 0; p < prefer.Length; p++)
            for (int i = 0; i < fs.Length; i++)
                if (fs[i] != null && fs[i].name != null && fs[i].name.IndexOf(prefer[p]) >= 0)
                    return fs[i];
        for (int i = 0; i < fs.Length; i++)
            if (fs[i] != null) return fs[i];
        return null;
    }

    private static Font TryBuiltinFont()
    {
        try { return Resources.GetBuiltinResource<Font>("Arial.ttf"); }
        catch { }
        try { return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); }
        catch { }
        return null;
    }

    /// <summary>Show a fresh random dialogue line at the bottom of the screen.</summary>
    private void ShowDialog()
    {
        if (!EnsureDialogueUi()) return;
        try
        {
            LoadDialogue();
            int idx = rnd.Next(dlgTexts.Length);
            if (dlgTexts.Length > 1)
            {
                int guard = 0;
                while (idx == dlgLastIndex && guard < 8)
                {
                    idx = rnd.Next(dlgTexts.Length);
                    guard++;
                }
            }
            dlgLastIndex = idx;
            dlgNameText.text = dlgNames[idx];
            dlgBodyText.text = dlgTexts[idx];
            dlgRoot.SetActive(true);
            hideAtTick = tickCount + 360; // ~6s at 60fps; refreshed by every step
            WriteProbe("YunLan_Popup.txt", "v7.3.1 dialog shown idx=" + idx + " font=" + (dlgBodyText.font != null ? "ok" : "NULL"));
        }
        catch (Exception e)
        {
            WriteProbe("YunLan_Popup.txt", "v7.3.1 show failed: " + e.GetType().Name + " " + e.Message);
        }
    }

    private void HideDialogIfDue()
    {
        if (hideAtTick < 0) return;
        if (tickCount < hideAtTick) return;
        hideAtTick = -1;
        try
        {
            if (dlgRoot != null) dlgRoot.SetActive(false);
        }
        catch
        {
        }
    }

    // ------------------------------------------------------------------
    // Tick: entire game chain resolved at RUNTIME (field or property)
    //   g -> world -> playerUnit -> data -> unitData -> GetPoint()
    // AddGridEvent is intentionally NOT called anymore (v7.1.7): it threw
    // ArgumentOutOfRangeException inside game code and is suspected of
    // breaking the shared map-event system used by content mods.
    // ------------------------------------------------------------------
    private void Tick()
    {
        // v7.3.1: pump the popup queue every heartbeat (independent of world
        // chain, so a transient chain stop cannot stall queued popups)
        PumpPopupQueue();
        HideDialogIfDue();

        object world = GetMember(null, typeof(g), "world");
        if (world == null) { ChainStop("g.world null"); return; }
        object pu = GetMember(world, null, "playerUnit");
        if (pu == null) { ChainStop("world.playerUnit null"); return; }
        object data = GetMember(pu, null, "data");
        if (data == null) { ChainStop("playerUnit.data null"); return; }
        object ud = GetMember(data, null, "unitData");
        if (ud == null) { ChainStop("data.unitData null"); return; }
        object pt = CallNoArg(ud, "GetPoint");
        if (pt == null) { ChainStop("unitData.GetPoint() null"); return; }
        // display string via reflection on x/y: the boxed proxy struct's
        // ToString() returns ONLY the type name (on-device proof: Tick probe
        // showed "point=UnityEngine.Vector2Int"), so never compare ToString.
        string s = ExtractPoint(pt);

        tickCount++;
        if (!chainLogged)
        {
            chainLogged = true;
            chainStopped = false;
            MelonLogger.Msg("[YunLan] v7.3.1 world chain ready at " + s);
            WriteProbe("YunLan_Chain.txt", "v7.3.1 chain OK at " + s);
        }
        // periodic walk-state probe: proves whether GetPoint changes at all
        if (tickCount % 600 == 0)
            WriteProbe("YunLan_Tick.txt", "v7.3.1 tick#" + tickCount + " point=" + s + " last=" + (lastPoint == null ? "null" : lastPoint));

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
            MelonLogger.Msg("[YunLan] v7.3.1 point -> " + s);
            if (!moveFired)
            {
                moveFired = true;
                bool tip = CallAddTip("World move event - YunLan v7.3.1");
                WriteProbe("YunLan_Move_Event.txt", "v7.3.1 move detected: " + s + " tip=" + (tip ? "ok" : "FAILED"));
                MelonLogger.Msg("[YunLan] v7.3.1 world move event fired, tip=" + (tip ? "ok" : "FAILED"));
                // v7.3.1: first step -> game-native popup (walk -> popup -> grant).
                TryGamePopup(s);
            }
            // Black per-step dialog retired in v7.3.1: the walk feature now uses
            // the game-native popup above (user requirement: no black popup).
            // try { ShowDialog(); } catch (Exception e) { ... } -> removed;
            // per-step game popup is gated by popupActive (one at a time).
        }
    }

    /// <summary>v7.3.1: one-shot probe of WHERE the world chain broke
    /// (recovers: a later successful chain resets the latch).</summary>
    private void ChainStop(string why)
    {
        if (chainStopped) return;
        chainStopped = true;
        WriteProbe("YunLan_Chain.txt", "v7.3.1 chain stop: " + why);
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
        sb.AppendLine("v7.3.1 runtime diagnostics");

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

        try
        {
            // RUNTIME TRUTH for UI creation: which GameObject ctors survive Il2Cpp stripping
            ConstructorInfo[] ctors = typeof(GameObject).GetConstructors();
            sb.AppendLine("GameObject ctors: " + ctors.Length);
            for (int i = 0; i < ctors.Length; i++)
            {
                ParameterInfo[] ps = ctors[i].GetParameters();
                StringBuilder pb = new StringBuilder();
                for (int k = 0; k < ps.Length; k++)
                {
                    if (k > 0) pb.Append(",");
                    pb.Append(ps[k].ParameterType.Name);
                }
                sb.AppendLine("  GameObject(" + pb.ToString() + ")");
            }
        }
        catch (Exception e)
        {
            sb.AppendLine("ctor dump failed: " + e.GetType().Name + " " + e.Message);
        }

        WriteProbe("YunLan_Diag.txt", sb.ToString());
        return gT != null;
    }

    /// <summary>List Mods\ at OUR load time (answers the GGBH question
    /// definitively: was the file there when MelonLoader started?).</summary>
    private static void DumpModsDir()
    {
        try
        {
            string dir = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Mods");
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Mods dir: " + dir);
            string[] fs = System.IO.Directory.GetFiles(dir, "*.dll");
            for (int i = 0; i < fs.Length; i++)
                sb.AppendLine("  " + System.IO.Path.GetFileName(fs[i]));
            sb.AppendLine("GGBH present: " + System.IO.File.Exists(System.IO.Path.Combine(dir, "GGBH_MOD.dll")));
            WriteProbe("YunLan_ModsList.txt", sb.ToString());
        }
        catch (Exception e)
        {
            WriteProbe("YunLan_ModsList.txt", "mods list failed: " + e.GetType().Name + " " + e.Message);
        }
    }

    /// <summary>Scan Assembly-CSharp for drama/dialogue/tips/message types and
    /// their public methods -> YunLan_DramaApi.txt. Path toward the game's own
    /// story-dialogue UI (what RuanTianFei uses; Fatury refs UIDramaBase).</summary>
    private void DumpDramaApi()
    {
        if (dramaDumped) return;
        dramaDumped = true;
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("v7.3.1 drama/dialogue API scan");
        try
        {
            Assembly asm = typeof(g).Assembly;
            sb.AppendLine("assembly: " + asm.FullName);
            Type[] types = null;
            try
            {
                types = asm.GetTypes();
            }
            catch (ReflectionTypeLoadException e)
            {
                types = e.Types;
            }
            if (types == null)
            {
                sb.AppendLine("GetTypes failed");
            }
            else
            {
                int shown = 0;
                for (int i = 0; i < types.Length && shown < 80; i++)
                {
                    Type t = types[i];
                    if (t == null) continue;
                    string n = t.Name;
                    if (n.IndexOf("Drama") < 0 && n.IndexOf("Dialog") < 0 && n.IndexOf("Tips") < 0 &&
                        n.IndexOf("Notice") < 0 && n.IndexOf("Message") < 0 && n.IndexOf("MessageBox") < 0)
                        continue;
                    sb.AppendLine("TYPE " + t.FullName);
                    shown++;
                    try
                    {
                        MethodInfo[] ms = t.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly);
                        int cap = ms.Length < 25 ? ms.Length : 25;
                        for (int k = 0; k < cap; k++)
                            sb.AppendLine("  " + ms[k].ToString());
                    }
                    catch
                    {
                    }
                }
                sb.AppendLine("types shown: " + shown);
            }
        }
        catch (Exception e)
        {
            sb.AppendLine("scan failed: " + e.GetType().Name + " " + e.Message);
        }
        WriteProbe("YunLan_DramaApi.txt", sb.ToString());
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
        WriteProbe("YunLan_ML_Unload.txt", "v7.3.1 quit");
    }

    /// <summary>Write a probe file (multiple locations: game root\MelonLoader\, BaseDirectory\MelonLoader\, next to Mods\)</summary>
    // ── YunLan Skill v0.1 (v7.3.1): walk -> game-native popup -> grant ──
    // Design doc: SkillDesign.md. Probes: YunLan_GameApi.txt / YunLan_Skill.txt.
    // Black panel popup is retired for this flow (user requirement: game popup).

    private void SkillProbe(string content)
    {
        WriteProbe("YunLan_Skill.txt", "[v7.3.1] " + content);
    }

    private static string[] ProbeDirs()
    {
        List<string> d = new List<string>();
        try { d.Add(System.IO.Path.Combine(Environment.CurrentDirectory, "MelonLoader")); }
        catch { }
        try { d.Add(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "MelonLoader")); }
        catch { }
        try { d.Add(System.IO.Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)); }
        catch { }
        return d.ToArray();
    }

    private static string ParamsOf(MethodBase m)
    {
        StringBuilder p = new StringBuilder();
        foreach (ParameterInfo pi in m.GetParameters())
        {
            if (p.Length > 0) p.Append(", ");
            p.Append(pi.ParameterType.Name);
        }
        return p.ToString();
    }

    private static void DumpTypeSig(StringBuilder sb, Type t)
    {
        sb.AppendLine("== " + t.FullName + " ==");
        try
        {
            foreach (ConstructorInfo c in t.GetConstructors(BindingFlags.Public | BindingFlags.Instance))
                sb.AppendLine("  .ctor(" + ParamsOf(c) + ")");
            foreach (MethodInfo m in t.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                sb.AppendLine("  " + (m.IsStatic ? "static " : "") + m.Name + (m.IsGenericMethod ? "<>" : "") + "(" + ParamsOf(m) + ")");
        }
        catch (Exception e) { sb.AppendLine("  dump FAIL " + e.Message); }
    }

    /// <summary>One-shot runtime dump: popup/grant/event API surface + item-like
    /// classes with grant methods (drives the v0.2 wiring decision).</summary>
    private void DumpGameApi()
    {
        if (apiDumped) return;
        apiDumped = true;
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("YunLan GameApi dump v7.3.1 " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        string[] exact = {
            "g", "DramaData", "DramaTool", "UICustomDramaDyn", "UICustomDramaBase",
            "UICheckPopup", "UITextInfo", "UITextInfoLong", "UIMgr", "UIType",
            "WorldMapEventMgr", "DramaFunctionTool", "UITipItem"
        };
        foreach (string n in exact)
        {
            Type t = FindType(n);
            if (t == null) sb.AppendLine("== " + n + " == NOT FOUND");
            else DumpTypeSig(sb, t);
        }
        sb.AppendLine("== keyword scan: item/bag/reward/equip/prop ==");
        int typeCap = 0, lineCap = 0;
        foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (typeCap >= 40 || lineCap >= 500) break;
            Type[] arr;
            try { arr = asm.GetTypes(); }
            catch { continue; }
            foreach (Type t in arr)
            {
                if (typeCap >= 40 || lineCap >= 500) break;
                string nm;
                try { nm = t.Name.ToLower(); }
                catch { continue; }
                if (nm.IndexOf("item") < 0 && nm.IndexOf("bag") < 0 && nm.IndexOf("reward") < 0 &&
                    nm.IndexOf("equip") < 0 && nm.IndexOf("prop") < 0 && nm.IndexOf("inventor") < 0) continue;
                MethodInfo[] ms;
                try { ms = t.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly); }
                catch { continue; }
                bool interesting = false;
                foreach (MethodInfo m in ms)
                {
                    string mn = m.Name.ToLower();
                    if (mn.StartsWith("add") || mn.StartsWith("gain") || mn.StartsWith("give") ||
                        mn.StartsWith("receive") || mn.StartsWith("reward") || mn.StartsWith("getitem") ||
                        mn.StartsWith("put"))
                    { interesting = true; break; }
                }
                if (!interesting) continue;
                typeCap++;
                sb.AppendLine("== " + t.FullName + " ==");
                foreach (MethodInfo m in ms)
                {
                    string mn = m.Name.ToLower();
                    if (!(mn.StartsWith("add") || mn.StartsWith("gain") || mn.StartsWith("give") ||
                          mn.StartsWith("receive") || mn.StartsWith("reward") || mn.StartsWith("getitem") ||
                          mn.StartsWith("put"))) continue;
                    sb.AppendLine("  " + (m.IsStatic ? "static " : "") + m.Name + "(" + ParamsOf(m) + ")");
                    lineCap++;
                }
            }
        }
        WriteProbe("YunLan_GameApi.txt", sb.ToString());
        MelonLogger.Msg("[YunLan] GameApi dump written, types=" + typeCap);
    }

    private static object StaticProp(Type t, string name)
    {
        try
        {
            PropertyInfo p = t.GetProperty(name, BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance | BindingFlags.FlattenHierarchy);
            if (p != null) return p.GetValue(null);
        }
        catch { }
        return null;
    }

    private void EnsureSkillState()
    {
        if (skillLoaded) return;
        skillLoaded = true;
        skillAffixes.Add("+10\u7269\u7406"); // base skill affix (preset): +10 physical
        try
        {
            foreach (string dir in ProbeDirs())
            {
                if (dir == null) continue;
                string path = System.IO.Path.Combine(dir, "YunLan_Skill.state");
                if (!System.IO.File.Exists(path)) continue;
                foreach (string raw in System.IO.File.ReadAllLines(path))
                {
                    string line = raw.Trim();
                    if (line.StartsWith("affix=") && line.Length > 6) skillAffixes.Add(line.Substring(6));
                    else if (line.StartsWith("frag=") && line.Length > 5) skillFrags.Add(line.Substring(5));
                }
                break;
            }
            if (skillFrags.Count == 0) // preset fragments (feature 2, kept ready)
            {
                skillFrags.Add("\u3010\u529f\u6cd5\u788e\u7247\u3011+\u51b0\u5c5e\u602710");
                skillFrags.Add("\u3010\u529f\u6cd5\u788e\u7247\u3011+\u51b0\u5c5e\u602710");
                skillFrags.Add("\u3010\u529f\u6cd5\u788e\u7247\u3011+\u51b0\u5c5e\u602710");
            }
            SkillProbe("state loaded affixes=" + skillAffixes.Count + " frags=" + skillFrags.Count);
        }
        catch (Exception e) { SkillProbe("state load FAIL " + e.Message); }
    }

    private void SaveSkillState()
    {
        try
        {
            StringBuilder sb = new StringBuilder();
            foreach (string a in skillAffixes) sb.AppendLine("affix=" + a);
            foreach (string f in skillFrags) sb.AppendLine("frag=" + f);
            foreach (string dir in ProbeDirs())
            {
                if (dir == null) continue;
                try { System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "YunLan_Skill.state"), sb.ToString()); }
                catch { }
            }
            SkillProbe("state saved affixes=" + skillAffixes.Count + " frags=" + skillFrags.Count);
        }
        catch (Exception e) { SkillProbe("state save FAIL " + e.Message); }
    }

    /// <summary>Walk step -> ENQUEUE the grant popup. PumpPopupQueue opens it
    /// only when no other game popup is up (queue semantics, v7.3.1).</summary>
    private void TryGamePopup(string point)
    {
        EnsureSkillState();
        if (!apiDumped) DumpGameApi();
        if (popupActive) { SkillProbe("popup skip active step=" + tickCount + " pt=" + point); return; }
        popupQueue.Enqueue(point);
        SkillProbe("enqueued pt=" + point + " queue=" + popupQueue.Count);
        PumpPopupQueue();
    }

    /// <summary>Open the queue head only while the screen is idle. Busy check
    /// defers with a state-change probe; a 30s busy timeout force-opens so a
    /// wrong "busy" reading can never deadlock the queue.</summary>
    private void PumpPopupQueue()
    {
        if (popupActive || popupQueue.Count == 0) return;
        StringBuilder log = new StringBuilder();
        log.AppendLine("pump queue=" + popupQueue.Count + " tick=" + tickCount);
        if (IsGameUiBusy(log)) { SkillProbe(log.ToString().Trim()); return; }
        string pt = popupQueue.Dequeue();
        if (!TryCheckPopup(log))
        {
            pumpFails++;
            log.AppendLine("CheckPopup FAIL #" + pumpFails);
            if (pumpFails >= 3)
            {
                pumpFails = 0;
                log.AppendLine("drop after 3 fails -> tip fallback");
                CallAddTip("\u83b7\u5f97\u88c5\u5907\uff1a\u8fdc\u7a0b\u653b\u51fb+10\u7269\u7406\uff08\u5f39\u7a97\u63a5\u53e3\u89c1 YunLan_GameApi.txt\uff09");
            }
            else
            {
                popupQueue.Enqueue(pt); // rotate to back, retry next tick
            }
        }
        else
        {
            pumpFails = 0;
        }
        SkillProbe(log.ToString().Trim());
    }

    /// <summary>True while a drama dialog is open or any watched popup UI is
    /// currently shown. Watched set = the UIType popups other tasks use.</summary>
    private bool IsGameUiBusy(StringBuilder log)
    {
        bool busy = false;
        string what = "";
        try
        {
            Type dramaT = FindType("DramaTool");
            object open = dramaT != null ? StaticProp(dramaT, "isOpenDrama") : null;
            if (open is bool && (bool)open) { busy = true; what = "drama"; }
        }
        catch { }
        if (!busy)
        {
            object uiMgr = GetUiMgr();
            Type uiTypeT = FindType("UIType");
            if (uiMgr != null && uiTypeT != null)
            {
                string[] watch = {
                    "CheckPopup", "CheckPopup1", "TextInfo", "TextInfoLong", "TextInfoLongWindow",
                    "DramaDialogue", "DramaFortuitous", "IntoGameDrama", "GetReward", "StartGameTip" };
                foreach (string n in watch)
                {
                    object tval = StaticProp(uiTypeT, n);
                    if (tval == null) continue;
                    object ui = CallGetUI(uiMgr, tval);
                    if (ui == null) continue;
                    what = n;
                    busy = true;
                    DumpUiInstanceOnce(log, ui, n);
                    break;
                }
            }
        }
        if (busy)
        {
            if (busyWhat != what)
            {
                busyWhat = what;
                busySince = DateTime.Now;
                log.AppendLine("busy: " + what + " (wait)");
            }
            else if ((DateTime.Now - busySince).TotalSeconds > 30)
            {
                busy = false;
                log.AppendLine("busy timeout 30s force (" + what + ")");
                busyWhat = "";
            }
        }
        else if (busyWhat != "")
        {
            log.AppendLine("busy clear: " + busyWhat);
            busyWhat = "";
        }
        return busy;
    }

    private object GetUiMgr()
    {
        Type gT = FindType("g");
        object uiMgr = gT != null ? StaticProp(gT, "ui") : null;
        if (uiMgr == null)
        {
            Type umT = FindType("UIMgr");
            if (umT != null)
            {
                uiMgr = StaticProp(umT, "ui");
                if (uiMgr == null) uiMgr = StaticProp(umT, "instance");
                if (uiMgr == null) uiMgr = StaticProp(umT, "Instance");
            }
        }
        return uiMgr;
    }

    private static object CallGetUI(object uiMgr, object typeVal)
    {
        try
        {
            foreach (MethodInfo m in uiMgr.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance))
            {
                if (m.Name != "GetUI") continue;
                if (m.IsGenericMethodDefinition) continue;
                ParameterInfo[] ps = m.GetParameters();
                if (ps.Length == 1 && ps[0].ParameterType.IsInstanceOfType(typeVal))
                    return m.Invoke(uiMgr, new object[] { typeVal });
            }
        }
        catch { }
        return null;
    }

    /// <summary>First time a watched popup reads non-null, dump its bool
    /// properties so the next round can refine the open/closed test.</summary>
    private void DumpUiInstanceOnce(StringBuilder log, object ui, string name)
    {
        if (!uiDumpedTypes.Add(name)) return;
        try
        {
            StringBuilder b = new StringBuilder();
            b.Append("ui open sample " + name + " type=" + ui.GetType().Name + " bools:");
            foreach (PropertyInfo p in ui.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (p.PropertyType != typeof(bool) || !p.CanRead) continue;
                try { b.Append(" " + p.Name + "=" + p.GetValue(ui)); }
                catch { }
            }
            log.AppendLine(b.ToString());
        }
        catch { }
    }

    private bool TryCheckPopup(StringBuilder log)
    {
        try
        {
            object uiMgr = GetUiMgr();
            log.AppendLine("ui=" + (uiMgr != null));
            if (uiMgr == null) return false;
            Type uiTypeT = FindType("UIType");
            object checkT = uiTypeT != null ? StaticProp(uiTypeT, "CheckPopup") : null;
            Type popupT = FindType("UICheckPopup");
            log.AppendLine("UIType=" + (uiTypeT != null) + " CheckPopup=" + (checkT != null) + " UICheckPopup=" + (popupT != null));
            if (checkT == null || popupT == null) return false;
            MethodInfo open = null;
            foreach (MethodInfo m in uiMgr.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance))
                if (m.Name == "OpenUI" && m.IsGenericMethodDefinition && m.GetParameters().Length == 1)
                { open = m; break; }
            if (open == null) { log.AppendLine("OpenUI<T> not found"); return false; }
            object popup = open.MakeGenericMethod(popupT).Invoke(uiMgr, new object[] { checkT });
            if (popup == null) { log.AppendLine("OpenUI null"); return false; }
            log.AppendLine("opened " + popup.GetType().Name);
            MethodInfo init = null;
            foreach (MethodInfo m in popup.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance))
            {
                if (m.Name != "InitData") continue;
                int strs = 0;
                foreach (ParameterInfo p in m.GetParameters()) if (p.ParameterType == typeof(string)) strs++;
                if (strs >= 2) { init = m; break; }
            }
            if (init == null) { log.AppendLine("InitData(string,string,...) not found"); return false; }
            Queue<string> text = new Queue<string>(new string[] {
                "\u83b7\u5f97\u88c5\u5907\uff1a\u8fdc\u7a0b\u653b\u51fb+10\u7269\u7406",
                "\u70b9\u51fb\u300c\u9886\u53d6\u300d\u6536\u5165\u56ca\u4e2d",
                "" });
            ParameterInfo[] ps = init.GetParameters();
            object[] vals = new object[ps.Length];
            for (int i = 0; i < ps.Length; i++)
            {
                Type pt = ps[i].ParameterType;
                if (pt == typeof(string)) vals[i] = text.Count > 0 ? text.Dequeue() : "";
                else if (pt == typeof(int)) vals[i] = 2;
                else if (pt == typeof(bool)) vals[i] = false;
                else if (pt == typeof(Action)) vals[i] = (Action)OnGrantClicked;
                else if (typeof(Delegate).IsAssignableFrom(pt))
                {
                    try { vals[i] = Delegate.CreateDelegate(pt, this, "OnGrantClicked"); }
                    catch { vals[i] = null; }
                }
                else vals[i] = null;
            }
            init.Invoke(popup, vals);
            popupActive = true;
            log.AppendLine("InitData ok args=" + ps.Length);
            return true;
        }
        catch (Exception e)
        {
            log.AppendLine("CheckPopup EX " + e.GetType().Name + " " + e.Message);
            if (e.InnerException != null) log.AppendLine("inner " + e.InnerException.Message);
            return false;
        }
    }

    /// <summary>Popup "grant" callback: release the lock, bookkeep, confirm tip.
    /// Real item injection lands in v0.2 once GameApi dump picks the API.</summary>
    public void OnGrantClicked()
    {
        popupActive = false;
        EnsureSkillState();
        SaveSkillState();
        CallAddTip("\u5df2\u83b7\u5f97\uff1a\u8fdc\u7a0b\u653b\u51fb+10\u7269\u7406");
        SkillProbe("grant clicked affixes=" + skillAffixes.Count + " frags=" + skillFrags.Count);
        MelonLogger.Msg("[YunLan] grant clicked (popup callback)");
    }

    public static void WriteProbe(string fileName, string body)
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

// ============================================================================
// ModExportData (game list) channel. The game's package loader scans
// ModCode\dll for a class literally named ModMain and calls
// Init() / OnUpdate() / Destroy() - reverse-engineered from Fatury.dll
// (Fatury.ModMain { Init, OnUpdate, Destroy }, all void/no-args).
// This channel claims control; the MelonLoader-channel instance yields.
// ============================================================================
namespace YunLan
{
    /// <summary>Game-channel entry: appears in the local mod list with a
    /// checkbox (folder name = display name).</summary>
    public class ModMain
    {
        private YunLanMod core;

        public void Init()
        {
            try
            {
                core = new YunLanMod();
                core.isGameCore = true;
                core.OnApplicationStart();
                YunLanMod.GameChannelActive = true;
                YunLanMod.WriteProbe("YunLan_GameChannel.txt", "v7.3.1 game channel Init OK (ModExportData)");
            }
            catch (System.Exception e)
            {
                YunLanMod.WriteProbe("YunLan_GameChannel.txt", "v7.3.1 game channel Init FAILED: " + e.GetType().Name + " " + e.Message);
            }
        }

        private static int gameUpd;

        public void OnUpdate()
        {
            try
            {
                if (core == null)
                {
                    if (gameUpd == 0)
                    {
                        gameUpd = -1; // one-shot: core never created
                        YunLanMod.WriteProbe("YunLan_GameTick.txt", "v7.3.1 game OnUpdate called but core is NULL");
                    }
                    return;
                }
                gameUpd++;
                if (!YunLanMod.GameDriving)
                {
                    YunLanMod.GameDriving = true;
                    YunLanMod.WriteProbe("YunLan_GameTick.txt", "v7.3.1 game OnUpdate driving #" + gameUpd);
                }
                else if (gameUpd % 600 == 0)
                {
                    YunLanMod.WriteProbe("YunLan_GameTick.txt", "v7.3.1 game OnUpdate #" + gameUpd);
                }
                core.OnUpdate();
            }
            catch (System.Exception e)
            {
                YunLanMod.WriteProbe("YunLan_GameTick.txt", "v7.3.1 game OnUpdate threw " + e.GetType().Name + ": " + e.Message);
            }
        }

        public void Destroy()
        {
            try
            {
                if (core != null) core.OnApplicationQuit();
            }
            catch
            {
            }
            YunLanMod.GameChannelActive = false;
        }
    }
}
