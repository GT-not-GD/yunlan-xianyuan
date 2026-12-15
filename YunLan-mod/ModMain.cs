using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using MelonLoader;

// ============================================================================
// YunLan mod v7.7.3 - MelonLoader direct-load route (own identity, no cache).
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
    private bool popupActive;     // game popup open (max 1 per step, v7.5.5)
    private bool apiDumped;       // GameApi dump done once (v7.5.5)
    private bool skillLoaded;     // skill state loaded (v7.5.5)
    private readonly List<string> skillAffixes = new List<string>();  // skill affixes
    private readonly List<string> skillFrags = new List<string>();    // fragment pool
    private bool triggerPending;    // a step armed the grant trigger (manual fallback)
    private string triggerPt = "";
    private int triggerWait;        // settle ticks before deciding (let same-step task popups open first)
    private bool grantDone;         // grant popup opened once this session
    private string busyWhat = "";   // current blocking popup (state-change probe)
    private readonly HashSet<string> uiDumpedTypes = new HashSet<string>();
    private bool nativeMode;        // always false since v7.7.3 (AddGridEvent banned) -> manual mode only
    private bool gridDumped;        // grid event object member dump done (once)
    private bool gridWiredLogged;   // callback wiring success logged once
    private readonly HashSet<string> ourGridPts = new HashSet<string>();  // tiles we own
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
    /// <summary>v7.5.5: true only once the game-channel ModMain.OnUpdate has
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
        WriteProbe("YunLan_ML_Loaded.txt", "v7.7.3 MelonLoader loaded: YunLan");
        // Use ML's own logger: UnityEngine.Debug has assembly-binding risk
        // under IL2CPP (MissingMethodException observed on device in v7.1)
        MelonLogger.Msg("[YunLan] v7.7.3 MelonLoader direct-load OK");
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
        // v7.6.0: native realize (CanWu) hooks - cost swap + flow probes
        TryInitHarmony();
    }

    /// <summary>Primary heartbeat: ML native per-frame callback. Native try/catch
    /// (survives JIT inlining, unlike a callee's handler) + throttle = no console spam.</summary>
    public override void OnUpdate()
    {
        // v7.5.5: yield ONLY when the game channel is PROVEN to drive
        // (GameDriving set by ModMain.OnUpdate first call). Otherwise keep
        // ticking — double-tick for one frame at most is benign (move
        // detection is idempotent: the second caller sees no change).
        if (GameChannelActive && !isGameCore && GameDriving)
        {
            yieldCount++;
            if (yieldCount == 1 || yieldCount % 600 == 0)
                WriteProbe("YunLan_MLYield.txt", "v7.5.5 ML instance yielding #" + yieldCount + " (game channel driving)");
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
                WriteProbe("YunLan_TickErr.txt", "v7.5.5 tick error #" + tickErr + ": " + e.GetType().Name + " " + e.Message);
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
            WriteProbe("YunLan_Heartbeat.txt", "v7.5.5 heartbeat (" + how + ") at scene " + sceneName);
        }
        catch (Exception e)
        {
            string m = e.Message;
            if (e.InnerException != null) m += " / inner: " + e.InnerException.Message;
            WriteProbe("YunLan_Heartbeat.txt", "v7.5.5 heartbeat failed: " + m);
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
            WriteProbe("YunLan_Move_Event.txt", "v7.5.5 AddTip failed: " + e.GetType().Name + " " + m);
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
            WriteProbe("YunLan_Popup.txt", "v7.5.5 UI created font=" + (dlgBodyText != null && dlgBodyText.font != null ? "ok" : "NULL"));
            return true;
        }
        catch (Exception e)
        {
            WriteProbe("YunLan_Popup.txt", "v7.5.5 build failed: " + e.GetType().Name + " " + e.Message);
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
            WriteProbe("YunLan_Popup.txt", "v7.5.5 font resolve failed: " + e.GetType().Name + " " + e.Message);
        }
        nt.fontSize = 24;
        nt.color = new Color(1f, 0.84f, 0.35f);
        nt.alignment = TextAnchor.MiddleLeft;
        bt.fontSize = 26;
        bt.color = new Color(0.95f, 0.95f, 0.95f);
        bt.alignment = TextAnchor.UpperLeft;
        TrySetFont(nt, bt, f);
        // v7.5.5: verify the assignment STUCK; if not, walk every Font loaded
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

    /// <summary>Font candidates for the Chinese dialogue. v7.5.5: EVERY source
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
            WriteProbe("YunLan_Popup.txt", "v7.5.5 dialog shown idx=" + idx + " font=" + (dlgBodyText.font != null ? "ok" : "NULL"));
        }
        catch (Exception e)
        {
            WriteProbe("YunLan_Popup.txt", "v7.5.5 show failed: " + e.GetType().Name + " " + e.Message);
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
    // AddGridEvent is BANNED again (v7.7.3): v7.5.5 re-enabled it for the
    // native queue, and Latest-19/20 reproduced the v7.1.7 failure -
    // ArgumentOutOfRangeException inside game code that corrupts the shared
    // map-event system (symptom: one task re-fires forever). Registration
    // is now a read-only probe; manual fallback is the only mode.
    // ------------------------------------------------------------------
    private void Tick()
    {
        // v7.5.5: per-step popup trigger (settle, then open-or-skip)
        PumpPopupTrigger();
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
            MelonLogger.Msg("[YunLan] v7.5.5 world chain ready at " + s);
            WriteProbe("YunLan_Chain.txt", "v7.5.5 chain OK at " + s);
            // v7.5.5: register our one-shot task in the GAME's map-event queue
            // (proven args from soft-mod TestWorld) - the game decides when it
            // fires. Any exception -> manual trigger fallback for this session.
            RegisterGridEvent(pt, s);
        }
        // periodic walk-state probe: proves whether GetPoint changes at all
        if (tickCount % 600 == 0)
            WriteProbe("YunLan_Tick.txt", "v7.5.5 tick#" + tickCount + " point=" + s + " last=" + (lastPoint == null ? "null" : lastPoint));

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
            MelonLogger.Msg("[YunLan] v7.5.5 point -> " + s);
            if (!moveFired)
            {
                moveFired = true;
                // v7.5.5: "World move event" AddTip (the black box) removed on
                // user request - detection is recorded in probe/console only.
                WriteProbe("YunLan_Move_Event.txt", "v7.5.5 move detected: " + s);
                MelonLogger.Msg("[YunLan] v7.5.5 move detected at " + s);
            }
            // v7.5.5 native queue: keep our event standing on the tile we are
            // on; the game fires it when the queue says it is our turn.
            if (nativeMode && !grantDone)
            {
                try
                {
                    StringBuilder glog = new StringBuilder();
                    glog.AppendLine("grid follow pt=" + s);
                    EnsureGridAt(pt, s, glog);
                    SkillProbe(glog.ToString().Trim());
                }
                catch (Exception ge)
                {
                    SkillProbe("grid follow FAIL " + ge.GetType().Name + " " + ge.Message);
                }
            }
            // manual fallback: arm the trigger on EVERY step until granted
            // (a busy step just skips; the next free step arms again)
            if (!nativeMode) TryGamePopup(s);
            // Black per-step dialog retired in v7.5.5: the walk feature now uses
            // the game-native popup above (user requirement: no black popup).
            // try { ShowDialog(); } catch (Exception e) { ... } -> removed;
            // per-step game popup is gated by popupActive (one at a time).
        }
    }

    /// <summary>v7.5.5: one-shot probe of WHERE the world chain broke
    /// (recovers: a later successful chain resets the latch).</summary>
    private void ChainStop(string why)
    {
        if (chainStopped) return;
        chainStopped = true;
        WriteProbe("YunLan_Chain.txt", "v7.5.5 chain stop: " + why);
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
        sb.AppendLine("v7.5.5 runtime diagnostics");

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
        sb.AppendLine("v7.5.5 drama/dialogue API scan");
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
        WriteProbe("YunLan_ML_Unload.txt", "v7.5.5 quit");
    }

    /// <summary>Write a probe file (multiple locations: game root\MelonLoader\, BaseDirectory\MelonLoader\, next to Mods\)</summary>
    // ── YunLan Skill v0.1 (v7.5.5): walk -> game-native popup -> grant ──
    // Design doc: SkillDesign.md. Probes: YunLan_GameApi.txt / YunLan_Skill.txt.
    // Black panel popup is retired for this flow (user requirement: game popup).

    private static void SkillProbe(string content)
    {
        WriteProbe("YunLan_Skill.txt", "[v7.7.3] " + content);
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
            int mc = 0;
            foreach (MethodInfo m in t.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                sb.AppendLine("  " + (m.IsStatic ? "static " : "") + m.Name + (m.IsGenericMethod ? "<>" : "") + "(" + ParamsOf(m) + ")");
                if (++mc >= 80) { sb.AppendLine("  ...(method cap)"); break; }
            }
            int pc = 0;
            foreach (PropertyInfo pp in t.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                if (pp.GetIndexParameters().Length > 0) continue;
                sb.AppendLine("  prop " + pp.PropertyType.Name + " " + pp.Name + (pp.CanWrite ? " {set}" : ""));
                if (++pc >= 60) { sb.AppendLine("  ...(prop cap)"); break; }
            }
        }
        catch (Exception e) { sb.AppendLine("  dump FAIL " + e.Message); }
    }

    private static bool IsGrantish(string name)
    {
        string mn = name.ToLower();
        return mn.StartsWith("add") || mn.StartsWith("gain") || mn.StartsWith("give") ||
               mn.StartsWith("receive") || mn.StartsWith("reward") || mn.StartsWith("getitem") ||
               mn.StartsWith("put") || mn.StartsWith("createitem") || mn.StartsWith("award") ||
               mn.StartsWith("store");
    }

    /// <summary>Reflection enumerator over any dictionary's keys (works for
    /// both System and Il2Cpp collections via runtime-type methods).</summary>
    private static IEnumerable<object> EnumerateKeys(object dict)
    {
        MethodInfo getEnum = dict.GetType().GetMethod("GetEnumerator", Type.EmptyTypes);
        if (getEnum == null) yield break;
        object en = null;
        try { en = getEnum.Invoke(dict, null); }
        catch { yield break; }
        if (en == null) yield break;
        MethodInfo moveNext = en.GetType().GetMethod("MoveNext", Type.EmptyTypes);
        PropertyInfo current = en.GetType().GetProperty("Current");
        if (moveNext == null || current == null) yield break;
        while (true)
        {
            object ok;
            try { ok = moveNext.Invoke(en, null); }
            catch { yield break; }
            if (!(ok is bool) || !(bool)ok) yield break;
            object k = null;
            try { k = current.GetValue(en, null); }
            catch { yield break; }
            // Dictionary enumerators yield KeyValuePair`2 - unwrap to the KEY,
            // otherwise callers comparing k.ToString() against ids (and get_Item
            // lookups) silently always fail. List enumerators yield the element
            // itself (no Key property) and pass through untouched.
            if (k != null && k.GetType().Name.StartsWith("KeyValuePair"))
            {
                PropertyInfo kp = k.GetType().GetProperty("Key");
                if (kp != null)
                {
                    object real = null;
                    try { real = kp.GetValue(k, null); } catch { yield break; }
                    k = real;
                }
            }
            yield return k;
        }
    }

    private static void DumpRowMembers(StringBuilder sb, object row)
    {
        if (row == null) { sb.AppendLine("    (null row)"); return; }
        try
        {
            Type t = row.GetType();
            sb.AppendLine("    type=" + t.Name);
            int c = 0;
            foreach (FieldInfo f in t.GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                object v = null;
                try { v = f.GetValue(row); } catch { }
                sb.AppendLine("    f " + f.FieldType.Name + " " + f.Name + " = " + (v == null ? "null" : v.ToString()));
                if (++c >= 30) break;
            }
            foreach (PropertyInfo p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (c >= 30) break;
                if (p.GetIndexParameters().Length > 0 || !p.CanRead) continue;
                Type pt = p.PropertyType;
                if (!(pt.IsPrimitive || pt == typeof(string) || pt.IsEnum)) continue;
                object v = null;
                try { v = p.GetValue(row, null); } catch { }
                sb.AppendLine("    p " + pt.Name + " " + p.Name + " = " + (v == null ? "null" : v.ToString()));
                c++;
            }
        }
        catch (Exception e) { sb.AppendLine("    row dump FAIL " + e.Message); }
    }

    private static void DumpSampleRows(StringBuilder sb, object table, int max)
    {
        try
        {
            Type t = table.GetType();
            List<object> colls = new List<object>();
            List<string> collNames = new List<string>();
            foreach (FieldInfo f in t.GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                string fn = f.FieldType.Name;
                if (fn.IndexOf("Dictionary") < 0 && fn.IndexOf("List") < 0 && fn.IndexOf("Collection") < 0) continue;
                object v = null; try { v = f.GetValue(table); } catch { }
                if (v == null) continue;
                colls.Add(v); collNames.Add("field " + f.Name);
            }
            foreach (PropertyInfo p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (p.GetIndexParameters().Length > 0 || !p.CanRead) continue;
                string pn = p.PropertyType.Name;
                if (pn.IndexOf("Dictionary") < 0 && pn.IndexOf("List") < 0 && pn.IndexOf("Collection") < 0) continue;
                object v = null; try { v = p.GetValue(table, null); } catch { }
                if (v == null) continue;
                colls.Add(v); collNames.Add("prop " + p.Name);
            }
            if (colls.Count == 0) { sb.AppendLine("  (no collection members)"); return; }
            int dumped = 0;
            for (int ci = 0; ci < colls.Count && dumped < max; ci++)
            {
                object coll = colls[ci];
                int cnt = -1;
                try
                {
                    MethodInfo gc = coll.GetType().GetMethod("get_Count", Type.EmptyTypes);
                    if (gc != null) cnt = Convert.ToInt32(gc.Invoke(coll, null));
                }
                catch { }
                sb.AppendLine("  coll " + collNames[ci] + " : " + coll.GetType().Name + " Count=" + cnt);
                if (cnt == 0) continue;
                bool isDict = coll.GetType().Name.IndexOf("Dictionary") >= 0;
                int before = dumped;
                foreach (object k in EnumerateKeys(coll))
                {
                    if (dumped >= max) break;
                    object row = k;
                    if (isDict)
                    {
                        try
                        {
                            foreach (MethodInfo mm in coll.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance))
                                if (mm.Name == "get_Item" && mm.GetParameters().Length == 1)
                                { row = mm.Invoke(coll, new object[] { k }); break; }
                        }
                        catch { continue; }
                        sb.AppendLine("  row key=" + k);
                    }
                    else sb.AppendLine("  row:");
                    DumpRowMembers(sb, row);
                    dumped++;
                }
                if (dumped == before && cnt > 0)
                    sb.AppendLine("  (enumerate yielded 0 despite Count=" + cnt + ")");
            }
            if (dumped == 0) sb.AppendLine("  (all empty)");
        }
        catch (Exception e) { sb.AppendLine("  sample FAIL " + e.Message); }
    }

    /// <summary>Filtered ConfMgr deep-dive: item/book/martial/skill/reward
    /// tables with sample rows - the schema source for our skill-book row.</summary>
    private void DumpConfTargeted(StringBuilder sb)
    {
        try
        {
            Type gT = FindType("g");
            object conf = gT != null ? StaticProp(gT, "conf") : null;
            if (conf == null) { sb.AppendLine("conf targeted: g.conf null"); return; }
            string[] want = { "item", "book", "martial", "skill", "props", "prop", "reward", "goods", "ware" };
            int hit = 0;
            foreach (PropertyInfo p in conf.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (hit >= 60) break;
                if (p.GetIndexParameters().Length > 0 || !p.CanRead) continue;
                string pn = p.Name.ToLower();
                string tn = p.PropertyType.Name;
                bool ok = false;
                foreach (string w in want) if (pn.IndexOf(w) >= 0) { ok = true; break; }
                // the base item table may be named unexpectedly - force-include
                // by its CONF TYPE name (ConfItem*/ConfProps*)
                if (!ok && (tn.StartsWith("ConfItem") || tn.StartsWith("ConfProp"))) ok = true;
                if (!ok) continue;
                object table = null;
                try { table = p.GetValue(conf, null); } catch { }
                sb.AppendLine("== conf." + p.Name + " : " + (table == null ? p.PropertyType.Name : table.GetType().Name) + " ==");
                hit++;
                if (table == null) continue;
                DumpTypeSig(sb, table.GetType());
                DumpSampleRows(sb, table, 3);
            }
            sb.AppendLine("conf targeted hits=" + hit);
        }
        catch (Exception e) { sb.AppendLine("conf targeted FAIL " + e.Message); }
    }

    /// <summary>Is OUR GameItemReward row actually loaded into the game?
    /// (also checks the soft-mod sample id as a baseline)</summary>
    private void DumpRewardRowCheck(StringBuilder sb)
    {
        try
        {
            Type gT = FindType("g");
            object conf = gT != null ? StaticProp(gT, "conf") : null;
            if (conf == null) { sb.AppendLine("reward check: conf null"); return; }
            object cit = null;
            foreach (PropertyInfo p in conf.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (p.GetIndexParameters().Length > 0 || !p.CanRead) continue;
                if (p.PropertyType.Name.IndexOf("GameItemReward") < 0 &&
                    p.Name.ToLower().IndexOf("gameitemreward") < 0) continue;
                try { cit = p.GetValue(conf, null); } catch { }
                break;
            }
            if (cit == null) { sb.AppendLine("reward check: conf instance not found"); return; }
            object dict = null;
            foreach (FieldInfo f in cit.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (f.FieldType.Name.IndexOf("Dictionary") < 0) continue;
                try { dict = f.GetValue(cit); } catch { }
                if (dict != null) break;
            }
            if (dict == null)
            {
                foreach (PropertyInfo p in cit.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (p.GetIndexParameters().Length > 0 || !p.CanRead) continue;
                    if (p.PropertyType.Name.IndexOf("Dictionary") < 0) continue;
                    try { dict = p.GetValue(cit, null); } catch { }
                    if (dict != null) break;
                }
            }
            if (dict == null) { sb.AppendLine("reward check: reward dict not found"); return; }
            bool hasOurs = false, hasSoft = false;
            int cnt = 0;
            string sample = "";
            foreach (object k in EnumerateKeys(dict))
            {
                cnt++;
                string ks = k == null ? "null" : k.ToString();
                if (cnt <= 8) sample += (cnt > 1 ? "," : "") + ks;
                if (ks == "973000001") hasOurs = true;
                if (ks == "1036953978") hasSoft = true;
                if (cnt >= 8000) break;
            }
            sb.AppendLine("rewardIDs count=" + cnt + " sample[" + sample + "] has973000001=" + hasOurs + " has1036953978=" + hasSoft);
        }
        catch (Exception e) { sb.AppendLine("reward check FAIL " + e.Message); }
    }

    /// <summary>DataGloble surface - most likely home of player inventory.</summary>
    private void DumpGloble(StringBuilder sb)
    {
        try
        {
            Type gT = FindType("g");
            object data = gT != null ? StaticProp(gT, "data") : null;
            object gl = data != null ? GetMember(data, null, "globle") : null;
            if (gl == null) { sb.AppendLine("data.globle: null"); return; }
            Type t = gl.GetType();
            sb.AppendLine("== data.globle : " + t.FullName + " ==");
            DumpTypeSig(sb, t);
            int pc = 0;
            foreach (PropertyInfo p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                if (p.GetIndexParameters().Length > 0) continue;
                sb.AppendLine("  member " + p.PropertyType.Name + " " + p.Name);
                if (++pc >= 100) { sb.AppendLine("  ...(member cap)"); break; }
            }
            DumpSampleRows(sb, gl, 3);
        }
        catch (Exception e) { sb.AppendLine("data.globle FAIL " + e.Message); }
    }

    /// <summary>Every ConfMgr table-property name - the map for picking the
    /// base item table (the filtered pass can miss oddly-named ones).</summary>
    private void DumpConfNames(StringBuilder sb)
    {
        try
        {
            Type gT = FindType("g");
            object conf = gT != null ? StaticProp(gT, "conf") : null;
            if (conf == null) { sb.AppendLine("conf names: g.conf null"); return; }
            List<string> names = new List<string>();
            foreach (PropertyInfo p in conf.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (p.GetIndexParameters().Length > 0) continue;
                names.Add(p.Name);
            }
            sb.AppendLine("conf props (" + names.Count + "):");
            for (int i = 0; i < names.Count; i += 25)
            {
                StringBuilder line = new StringBuilder();
                for (int j = i; j < names.Count && j < i + 25; j++)
                {
                    if (line.Length > 0) line.Append(", ");
                    line.Append(names[j]);
                }
                sb.AppendLine("  " + line.ToString());
            }
        }
        catch (Exception e) { sb.AppendLine("conf names FAIL " + e.Message); }
    }

    /// <summary>Read OUR ModExportData.cache straight from the game folder
    /// (inline decrypt) - proves whether the fixed row is deployed on disk.</summary>
    private void DumpCacheDeployCheck(StringBuilder sb)
    {
        try
        {
            string root = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ModExportData");
            if (!System.IO.Directory.Exists(root)) { sb.AppendLine("cache check: no ModExportData dir (" + root + ")"); return; }
            byte[] marker = Encoding.ASCII.GetBytes("973000001");
            byte[] ours = Encoding.ASCII.GetBytes("YunLan");
            int seen = 0;
            foreach (string dir in System.IO.Directory.GetDirectories(root))
            {
                string f = System.IO.Path.Combine(dir, "ModExportData.cache");
                if (!System.IO.File.Exists(f)) continue;
                seen++;
                byte[] enc = System.IO.File.ReadAllBytes(f);
                bool claimsOurs = ContainsBytes(enc, ours);
                byte[] pt;
                try { pt = DecryptModCache(enc); }
                catch (Exception e)
                {
                    if (claimsOurs) sb.AppendLine("cache check: " + System.IO.Path.GetFileName(dir) + " decrypt FAIL " + e.Message);
                    continue;
                }
                bool hasRow = ContainsBytes(pt, marker);
                bool isOurs = ContainsBytes(pt, ours);
                if (isOurs || hasRow)
                    sb.AppendLine("cache check: " + System.IO.Path.GetFileName(dir) + " bytes=" + pt.Length + " hasRow973000001=" + hasRow + " ours=" + isOurs);
            }
            sb.AppendLine("cache check done, caches scanned=" + seen);
        }
        catch (Exception e) { sb.AppendLine("cache check FAIL " + e.Message); }
    }

    /// <summary>TOI ModExportData.cache: 21B header (validationKey XOR3) +
    /// body[i] = (body[i] - MOD_KEY[i%23]) & 0xFF. Keys as byte literals to
    /// keep this source file pure ASCII.</summary>
    private static byte[] DecryptModCache(byte[] data)
    {
        byte[] vk = new byte[] { 50, 97, 59, 97, 100, 46, 44, 38, 102, 83, 102, 94, 83, 88, 46, 44, 58, 49, 50, 64, 68 };
        if (data.Length < vk.Length + 1) throw new Exception("too short");
        for (int i = 0; i < vk.Length; i++)
            if ((data[i] ^ 3) != vk[i]) throw new Exception("bad header");
        byte[] key = new byte[] { 44, 46, 63, 60, 97, 72, 46, 53, 58, 46, 76, 59, 95, 61, 45, 65, 37, 75, 47, 68, 70, 52, 115 };
        byte[] pt = new byte[data.Length - vk.Length];
        for (int i = 0; i < pt.Length; i++)
            pt[i] = (byte)((data[vk.Length + i] - key[i % key.Length] + 256) & 0xFF);
        return pt;
    }

    private static bool ContainsBytes(byte[] hay, byte[] needle)
    {
        if (hay == null || needle == null || needle.Length == 0) return false;
        for (int i = 0; i + needle.Length <= hay.Length; i++)
        {
            bool ok = true;
            for (int j = 0; j < needle.Length; j++)
                if (hay[i + j] != needle[j]) { ok = false; break; }
            if (ok) return true;
        }
        return false;
    }

    /// <summary>Direct single-table dump by exact property name (bypasses the
    /// keyword cap) + membership test for our custom row/key.</summary>
    private void DumpOneConf(StringBuilder sb, string prop, string wanted)
    {
        try
        {
            Type gT = FindType("g");
            object conf = gT != null ? StaticProp(gT, "conf") : null;
            if (conf == null) { sb.AppendLine(prop + ": conf null"); return; }
            PropertyInfo pi = conf.GetType().GetProperty(prop, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
            if (pi == null) { sb.AppendLine(prop + ": property not found"); return; }
            object table = null;
            try { table = pi.GetValue(conf, null); } catch { }
            if (table == null) { sb.AppendLine(prop + ": table null"); return; }
            sb.AppendLine("== conf." + prop + " : " + table.GetType().Name + " want=" + wanted + " ==");
            DumpTypeSig(sb, table.GetType());
            DumpSampleRows(sb, table, 3);
            bool? has = ConfHasKey(table, wanted);
            sb.AppendLine("conf." + prop + " has[" + wanted + "]=" + (has.HasValue ? has.Value.ToString() : "unknown"));
        }
        catch (Exception e) { sb.AppendLine(prop + " dump FAIL " + e.Message); }
    }

    /// <summary>Scan every collection member of a conf table for a key (dict
    /// key) or row id/key member matching wanted.</summary>
    private static bool? ConfHasKey(object table, string wanted)
    {
        try
        {
            Type t = table.GetType();
            List<object> colls = new List<object>();
            foreach (FieldInfo f in t.GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                string fn = f.FieldType.Name;
                if (fn.IndexOf("Dictionary") < 0 && fn.IndexOf("List") < 0 && fn.IndexOf("Collection") < 0) continue;
                object v = null; try { v = f.GetValue(table); } catch { }
                if (v != null) colls.Add(v);
            }
            foreach (PropertyInfo p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (p.GetIndexParameters().Length > 0 || !p.CanRead) continue;
                string pn = p.PropertyType.Name;
                if (pn.IndexOf("Dictionary") < 0 && pn.IndexOf("List") < 0 && pn.IndexOf("Collection") < 0) continue;
                object v = null; try { v = p.GetValue(table, null); } catch { }
                if (v != null) colls.Add(v);
            }
            bool anyColl = false;
            foreach (object coll in colls)
            {
                anyColl = true;
                bool isDict = coll.GetType().Name.IndexOf("Dictionary") >= 0;
                foreach (object k in EnumerateKeys(coll))
                {
                    if (k != null && k.ToString() == wanted) return true;
                    if (isDict)
                    {
                        // also check the value's id/key member (localText may be keyed by int id)
                        try
                        {
                            foreach (MethodInfo mm in coll.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance))
                                if (mm.Name == "get_Item" && mm.GetParameters().Length == 1)
                                {
                                    object row = mm.Invoke(coll, new object[] { k });
                                    foreach (string mn in new string[] { "key", "id" })
                                    {
                                        object mv = GetMember(row, null, mn);
                                        if (mv != null && mv.ToString() == wanted) return true;
                                    }
                                    break;
                                }
                        }
                        catch { }
                    }
                    else
                    {
                        foreach (string mn in new string[] { "key", "id" })
                        {
                            object mv = GetMember(k, null, mn);
                            if (mv != null && mv.ToString() == wanted) return true;
                        }
                    }
                }
            }
            return anyColl ? (bool?)false : null;
        }
        catch { return null; }
    }

    /// <summary>Player inventory: unitData.propData.allProps - ids + counts,
    /// with explicit has-checks for our book and the old coin item.</summary>
    private void DumpBag(StringBuilder sb)
    {
        try
        {
            Type gT = FindType("g");
            object world = gT != null ? StaticProp(gT, "world") : null;
            object unit = world != null ? GetMember(world, null, "playerUnit") : null;
            object data = unit != null ? GetMember(unit, null, "data") : null;
            object ud = data != null ? GetMember(data, null, "unitData") : null;
            object pd = ud != null ? GetMember(ud, null, "propData") : null;
            object all = pd != null ? GetMember(pd, null, "allProps") : null;
            if (all == null) { sb.AppendLine("bag: path missing (playerUnit.data.unitData.propData.allProps)"); return; }
            int n = 0, hasBook = 0, hasCoin = 0;
            StringBuilder rows = new StringBuilder();
            foreach (object row in EnumerateKeys(all))
            {
                n++;
                object item = GetMember(row, null, "propsItem");
                object idm = item != null ? GetMember(item, null, "id") : GetMember(row, null, "id");
                object cnt = GetMember(row, null, "propsCount");
                string idStr = idm == null ? "?" : idm.ToString();
                if (idStr == "973000003") hasBook++;
                if (idStr == "10001") hasCoin++;
                if (n <= 15)
                    rows.AppendLine("  bag row#" + n + " id=" + idStr + " count=" + (cnt == null ? "?" : cnt.ToString()) + " type=" + (row == null ? "null" : row.GetType().Name));
            }
            sb.AppendLine("bag rows=" + n + " has973000003=" + hasBook + " has10001=" + hasCoin);
            if (rows.Length > 0) sb.Append(rows.ToString());
            if (n == 0) sb.AppendLine("  (bag empty)");
        }
        catch (Exception e) { sb.AppendLine("bag dump FAIL " + e.Message); }
    }

    /// <summary>Does rewardIDs contain this key? (null = could not check).</summary>
    private bool? RewardHasKey(int key)
    {
        try
        {
            Type gT = FindType("g");
            object conf = gT != null ? StaticProp(gT, "conf") : null;
            if (conf == null) return null;
            object cit = null;
            foreach (PropertyInfo p in conf.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (p.GetIndexParameters().Length > 0 || !p.CanRead) continue;
                if (p.PropertyType.Name.IndexOf("GameItemReward") < 0 && p.Name.ToLower().IndexOf("gameitemreward") < 0) continue;
                try { cit = p.GetValue(conf, null); } catch { }
                break;
            }
            if (cit == null) return null;
            object dict = null;
            foreach (FieldInfo f in cit.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (f.FieldType.Name.IndexOf("Dictionary") < 0) continue;
                try { dict = f.GetValue(cit); } catch { }
                if (dict != null) break;
            }
            if (dict == null)
            {
                foreach (PropertyInfo p in cit.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (p.GetIndexParameters().Length > 0 || !p.CanRead) continue;
                    if (p.PropertyType.Name.IndexOf("Dictionary") < 0) continue;
                    try { dict = p.GetValue(cit, null); } catch { }
                    if (dict != null) break;
                }
            }
            if (dict == null) return null;
            string want = key.ToString();
            foreach (object k in EnumerateKeys(dict))
                if (k != null && k.ToString() == want) return true;
            return false;
        }
        catch { return null; }
    }

    /// <summary>One-shot runtime dump: popup/grant/event API surface + item-like
    /// classes with grant methods (drives the v0.2 wiring decision).</summary>
    private void DumpGameApi()
    {
        if (apiDumped) return;
        apiDumped = true;
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("YunLan GameApi dump v7.5.5 " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        string[] exact = {
            "g", "DramaData", "DramaTool", "UICustomDramaDyn", "UICustomDramaBase",
            "UICheckPopup", "UITextInfo", "UITextInfoLong", "UIMgr", "UIType",
            "WorldMapEventMgr", "DramaFunctionTool", "UITipItem",
            "EventsMgr", "MapEventBase", "EventData", "DataObjectData",
            "ConfWorldFortuitousEventBaseItem", "ConfItemReward", "ConfGameItemReward",
            "ModImportTool", "UnitInfoData", "DataObject", "DataUnit", "PropsData"
        };
        foreach (string n in exact)
        {
            Type t = FindType(n);
            if (t == null) sb.AppendLine("== " + n + " == NOT FOUND");
            else DumpTypeSig(sb, t);
        }
        // where inventory likely lives: dump g.cache / g.data / g.conf surface
        Type gDumpT = FindType("g");
        if (gDumpT != null)
        {
            foreach (string pn in new string[] { "cache", "data", "conf" })
            {
                try
                {
                    PropertyInfo gp = gDumpT.GetProperty(pn, BindingFlags.Public | BindingFlags.Static);
                    if (gp == null) { sb.AppendLine("== g." + pn + " == no property"); continue; }
                    Type mt = gp.PropertyType;
                    sb.AppendLine("== g." + pn + " : " + mt.FullName + " ==");
                    DumpTypeSig(sb, mt);
                    int pc = 0;
                    foreach (PropertyInfo ip in mt.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
                    {
                        sb.AppendLine("  member " + ip.PropertyType.Name + " " + ip.Name);
                        if (++pc >= 120) { sb.AppendLine("  ...(member cap)"); break; }
                    }
                }
                catch (Exception e) { sb.AppendLine("g." + pn + " dump FAIL " + e.Message); }
            }
        }
        DumpConfNames(sb);
        DumpCacheDeployCheck(sb);
        DumpConfTargeted(sb);
        DumpRewardRowCheck(sb);
        DumpGloble(sb);
        DumpOneConf(sb, "itemProps", "973000003");
        DumpOneConf(sb, "localText", "item_name973000003");
        DumpBag(sb);
        sb.AppendLine("== keyword scan: item/bag/reward/equip/store ==");
        int typeCap = 0, lineCap = 0;
        foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (typeCap >= 40 || lineCap >= 500) break;
            string an = "";
            try { an = asm.GetName().Name; } catch { }
            if (an.StartsWith("System") || an.StartsWith("UnityEngine") || an == "mscorlib" ||
                an.StartsWith("Newtonsoft") || an.StartsWith("Steamworks") || an.StartsWith("netstandard") ||
                an.StartsWith("Mono.") || an.StartsWith("Il2Cpp") || an == "UnhollowerBaseLib" ||
                an == "UnhollowerRuntimeLib" || an == "MelonLoader" || an.StartsWith("TMPro")) continue;
            Type[] arr;
            try { arr = asm.GetTypes(); }
            catch (ReflectionTypeLoadException rtle) { arr = rtle.Types; }
            catch { continue; }
            foreach (Type t in arr)
            {
                if (typeCap >= 40 || lineCap >= 500) break;
                if (t == null) continue;
                string nm;
                try { nm = t.Name.ToLower(); }
                catch { continue; }
                if (nm.IndexOf("item") < 0 && nm.IndexOf("bag") < 0 && nm.IndexOf("reward") < 0 &&
                    nm.IndexOf("equip") < 0 && nm.IndexOf("prop") < 0 && nm.IndexOf("inventor") < 0 &&
                    nm.IndexOf("store") < 0 && nm.IndexOf("ware") < 0 && nm.IndexOf("award") < 0 &&
                    nm.IndexOf("thing") < 0 && nm.IndexOf("box") < 0 && nm.IndexOf("money") < 0 &&
                    nm.IndexOf("coin") < 0) continue;
                MethodInfo[] ms;
                try { ms = t.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly); }
                catch { continue; }
                bool interesting = false;
                foreach (MethodInfo m in ms)
                {
                    if (IsGrantish(m.Name)) { interesting = true; break; }
                }
                if (!interesting) continue;
                typeCap++;
                sb.AppendLine("== " + t.FullName + " ==");
                foreach (MethodInfo m in ms)
                {
                    if (!IsGrantish(m.Name)) continue;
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

    // ── native map-event queue (v7.5.5): THE GAME decides when our step task
    // fires. Registration args are the exact pattern proven in the soft-mod
    // TestWorld IL: AddGridEvent(GetPoint(), type=6, DataObjectData=null,
    // false, true). Any exception at first registration -> manual fallback.

    /// <summary>First chain-ready: READ-ONLY probe of the tile under the
    /// player. v7.7.3: AddGridEvent is banned again - Latest-19/20 showed it
    /// throwing IndexOutOfRange inside game code, which corrupts the shared
    /// map-event system (one task re-fires forever). Manual fallback (the
    /// proven grant-popup path) is now the only mode. Any event already
    /// standing on the tile is dumped to YunLan_GridEvent.txt so the next
    /// round can identify and clean it.</summary>
    private void RegisterGridEvent(object ptObj, string ptStr)
    {
        nativeMode = false;
        StringBuilder log = new StringBuilder();
        log.AppendLine("grid probe at " + ptStr + " (AddGridEvent banned -> manual mode)");
        try
        {
            object world = GetMember(null, typeof(g), "world");
            object mapEvent = world != null ? GetMember(world, null, "mapEvent") : null;
            if (mapEvent == null)
            {
                log.AppendLine("grid: mapEvent null");
            }
            else
            {
                bool found;
                object ev = InvokeMethod(mapEvent, "GetGridEvent", 1, "Vector2Int",
                    new object[] { ptObj }, out found);
                if (!found) log.AppendLine("grid: GetGridEvent not found");
                else if (ev == null) log.AppendLine("grid: tile free (no event)");
                else
                {
                    log.AppendLine("grid: event present type=" + ev.GetType().Name
                        + " -> dump only, not touched");
                    DumpObjectMembersOnce(ev, log);
                }
            }
        }
        catch (Exception e)
        {
            string inner = e.InnerException != null ? " | inner: " + e.InnerException.GetType().Name + " " + e.InnerException.Message : "";
            log.AppendLine("grid probe FAIL " + e.GetType().Name + " " + e.Message + inner);
        }
        SkillProbe(log.ToString().Trim());
        MelonLogger.Msg("[YunLan] grid probe done -> manual mode (AddGridEvent banned, see YunLan_Skill.txt)");
    }

    /// <summary>Ensure our grid event stands at ptStr: registers when the tile
    /// is free, skips when another event owns it, re-wires our callback when
    /// it is already ours.</summary>
    private bool EnsureGridAt(object ptObj, string ptStr, StringBuilder log)
    {
        object world = GetMember(null, typeof(g), "world");
        if (world == null) { log.AppendLine("grid: world null"); return false; }
        object mapEvent = GetMember(world, null, "mapEvent");
        if (mapEvent == null) { log.AppendLine("grid: mapEvent null"); return false; }
        bool found;
        object ev = InvokeMethod(mapEvent, "GetGridEvent", 1, "Vector2Int",
            new object[] { ptObj }, out found);
        if (!found) { log.AppendLine("grid: GetGridEvent(Vector2Int) not found"); return false; }
        if (ev != null)
        {
            if (ourGridPts.Contains(ptStr))
            {
                DumpObjectMembersOnce(ev, log);
                TryWireEventCallback(ev, log);
                return true; // ours already stands there
            }
            log.AppendLine("grid: tile " + ptStr + " owned by other event, skip");
            return false;
        }
        object result = InvokeMethod(mapEvent, "AddGridEvent", 5, "Vector2Int",
            new object[] { ptObj, 6, null, false, true }, out found);
        if (!found) { log.AppendLine("grid: AddGridEvent not found"); return false; }
        ourGridPts.Add(ptStr);
        if (result != null)
        {
            DumpObjectMembersOnce(result, log);
            TryWireEventCallback(result, log);
        }
        log.AppendLine("grid: added at " + ptStr + " ret=" + (result == null ? "null" : result.GetType().Name));
        return true;
    }

    /// <summary>Find a non-generic public instance method by name + param count
    /// (optional type-name hint on param0) and invoke it.</summary>
    private static object InvokeMethod(object target, string name, int paramCount,
        string hint0, object[] args, out bool found)
    {
        found = false;
        foreach (MethodInfo m in target.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance))
        {
            if (m.Name != name || m.IsGenericMethodDefinition) continue;
            ParameterInfo[] ps = m.GetParameters();
            if (ps.Length != paramCount) continue;
            if (hint0 != null && ps[0].ParameterType.Name.IndexOf(hint0) < 0) continue;
            found = true;
            return m.Invoke(target, args);
        }
        return null;
    }

    /// <summary>One-shot full member dump of the game's event object - tells us
    /// the real callback surface for the next round.</summary>
    private void DumpObjectMembersOnce(object obj, StringBuilder log)
    {
        if (gridDumped || obj == null) return;
        gridDumped = true;
        try
        {
            Type t = obj.GetType();
            StringBuilder b = new StringBuilder();
            b.AppendLine("grid event object type=" + t.FullName);
            foreach (FieldInfo f in t.GetFields(BindingFlags.Public | BindingFlags.Instance))
                b.AppendLine("  field " + f.FieldType.Name + " " + f.Name);
            foreach (PropertyInfo p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance))
                b.AppendLine("  prop " + p.PropertyType.Name + " " + p.Name + (p.CanWrite ? " {set}" : ""));
            foreach (MethodInfo m in t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                if (!m.IsSpecialName) b.AppendLine("  method " + m.Name + "(" + ParamsOf(m) + ")");
            WriteProbe("YunLan_GridEvent.txt", b.ToString());
            log.AppendLine("grid object dumped -> YunLan_GridEvent.txt");
        }
        catch (Exception e) { log.AppendLine("grid dump FAIL " + e.Message); }
    }

    /// <summary>Assign our fire handler to the event object's Action-typed
    /// public field/property (name/type surface revealed by the dump).</summary>
    private void TryWireEventCallback(object ev, StringBuilder log)
    {
        if (ev == null) return;
        Type t = ev.GetType();
        foreach (FieldInfo f in t.GetFields(BindingFlags.Public | BindingFlags.Instance))
        {
            if (!IsHandlerShaped(f.FieldType)) continue;
            try
            {
                Delegate d = MakeHandler(f.FieldType);
                if (d == null) { if (!gridWiredLogged) log.AppendLine("wire: field " + f.Name + " type " + f.FieldType.Name + " unsupported"); continue; }
                f.SetValue(ev, d);
                if (!gridWiredLogged) { gridWiredLogged = true; log.AppendLine("wire: field " + f.Name + " OK (" + f.FieldType.Name + ")"); }
                return;
            }
            catch (Exception e) { if (!gridWiredLogged) log.AppendLine("wire: field " + f.Name + " FAIL " + e.Message); }
        }
        foreach (PropertyInfo p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (!p.CanWrite || !IsHandlerShaped(p.PropertyType)) continue;
            try
            {
                Delegate d = MakeHandler(p.PropertyType);
                if (d == null) continue;
                p.SetValue(ev, d, null);
                if (!gridWiredLogged) { gridWiredLogged = true; log.AppendLine("wire: prop " + p.Name + " OK (" + p.PropertyType.Name + ")"); }
                return;
            }
            catch (Exception e) { if (!gridWiredLogged) log.AppendLine("wire: prop " + p.Name + " FAIL " + e.Message); }
        }
    }

    private static bool IsHandlerShaped(Type t)
    {
        if (typeof(Delegate).IsAssignableFrom(t)) return true;
        return t.Name.IndexOf("Action") >= 0 || t.Name.IndexOf("Delegate") >= 0;
    }

    private Delegate MakeHandler(Type delegateType)
    {
        if (delegateType == typeof(Action)) return (Action)OnGridEventFired;
        try { return Delegate.CreateDelegate(delegateType, this, "OnGridEventFired"); }
        catch { return null; }
    }

    /// <summary>The game fired OUR map event (the queue arbitrated - game
    /// decided). Open the popup directly: no settle, no busy check.</summary>
    public void OnGridEventFired()
    {
        StringBuilder log = new StringBuilder();
        log.AppendLine("GRID EVENT FIRED (game decided) done=" + grantDone + " active=" + popupActive);
        MelonLogger.Msg("[YunLan] grid event fired (game decided)");
        if (grantDone || popupActive)
        {
            log.AppendLine("already done/active -> ignore");
            SkillProbe(log.ToString().Trim());
            return;
        }
        EnsureSkillState();
        if (TryCheckPopup(log))
        {
            grantDone = true;
        }
        else
        {
            grantDone = true;
            log.AppendLine("CheckPopup FAIL -> tip fallback");
            CallAddTip("\u83b7\u5f97\u88c5\u5907\uff1a\u8fdc\u7a0b\u653b\u51fb+10\u7269\u7406\uff08\u5f39\u7a97\u63a5\u53e3\u89c1 YunLan_GameApi.txt\uff09");
        }
        SkillProbe(log.ToString().Trim());
    }

    /// <summary>Walk step -> ARM the grant trigger. PumpPopupTrigger decides
    /// once per step: if another task popup is up the step is SKIPPED entirely
    /// (one step triggers at most one task, v7.5.5).</summary>
    private void TryGamePopup(string point)
    {
        EnsureSkillState();
        if (!apiDumped) DumpGameApi();
        if (nativeMode)
        {
            SkillProbe("native mode: game queue decides, manual trigger off pt=" + point);
            return;
        }
        if (grantDone || popupActive)
        {
            SkillProbe("popup skip state pt=" + point + " done=" + grantDone + " active=" + popupActive);
            return;
        }
        triggerPt = point;
        triggerPending = true;
        triggerWait = 0;
        SkillProbe("trigger armed pt=" + point + " settle=15t");
    }

    /// <summary>After the settle window decide once for this step: other task
    /// popup visible -> SKIP (no defer, no second chance for this step);
    /// screen clear -> open ours. A later free step may arm again.</summary>
    private void PumpPopupTrigger()
    {
        if (!triggerPending) return;
        if (grantDone || popupActive) { triggerPending = false; return; }
        if (triggerWait < 15)
        {
            triggerWait++;
            return;
        }
        triggerPending = false;
        triggerWait = 0;
        StringBuilder log = new StringBuilder();
        log.AppendLine("trigger tick=" + tickCount + " pt=" + triggerPt);
        if (IsGameUiBusy(log))
        {
            log.AppendLine("other task popup up -> SKIP (one task per step)");
            SkillProbe(log.ToString().Trim());
            return;
        }
        if (TryCheckPopup(log))
        {
            grantDone = true;
        }
        else
        {
            log.AppendLine("CheckPopup FAIL -> tip fallback (grantDone)");
            grantDone = true;
            CallAddTip("\u83b7\u5f97\u88c5\u5907\uff1a\u8fdc\u7a0b\u653b\u51fb+10\u7269\u7406\uff08\u5f39\u7a97\u63a5\u53e3\u89c1 YunLan_GameApi.txt\uff09");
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
                log.AppendLine("busy: " + what);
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
                "\u83b7\u5f97\u3010\u6b66\u6280/\u7075\u6280\u3011\u79d8\u7c4d\u00b7\u4e91\u5c9a\u98de\u5251",
                "\u70b9\u51fb\u300c\u9886\u53d6\u300d\u6536\u5165\u56ca\u4e2d\u5e76\u9886\u609f",
                "" });
            ParameterInfo[] ps = init.GetParameters();
            object[] vals = new object[ps.Length];
            for (int i = 0; i < ps.Length; i++)
            {
                Type pt = ps[i].ParameterType;
                if (pt == typeof(string)) vals[i] = text.Count > 0 ? text.Dequeue() : "";
                else if (pt == typeof(int)) vals[i] = 1; // v7.5.5: ONE button only (user: no "no" option)
                else if (pt == typeof(bool)) vals[i] = false;
                else if (pt == typeof(Action)) vals[i] = (Action)OnGrantClicked;
                else if (pt.Name == "Action" && pt.FullName != null && pt.FullName.StartsWith("Il2CppSystem"))
                {
                    // Il2CppSystem.Action: CreateDelegate cannot build an il2cpp
                    // delegate from a managed method (throws -> we passed null
                    // -> popup opened but yes-click did NOTHING, no logs). Use
                    // the generated implicit conversion System.Action -> Il2Cpp.
                    try
                    {
                        System.Action sa = OnGrantClicked;
                        MethodInfo conv = null;
                        foreach (MethodInfo cm in pt.GetMethods(BindingFlags.Public | BindingFlags.Static))
                            if (cm.Name == "op_Implicit" && cm.GetParameters().Length == 1 && cm.GetParameters()[0].ParameterType == typeof(Action))
                            { conv = cm; break; }
                        vals[i] = conv != null ? conv.Invoke(null, new object[] { sa }) : null;
                    }
                    catch { vals[i] = null; }
                }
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
            try
            {
                PropertyInfo oy = popup.GetType().GetProperty("onYesCall");
                object yes = oy != null ? oy.GetValue(popup, null) : null;
                PropertyInfo on = popup.GetType().GetProperty("onNoCall");
                object no = on != null ? on.GetValue(popup, null) : null;
                string wiring = "yes=" + (yes == null ? "NULL" : yes.GetType().FullName)
                    + " no=" + (no == null ? "NULL" : no.GetType().FullName);
                log.AppendLine("wiring " + wiring);
                MelonLogger.Msg("[YunLan] popup open " + wiring + " btn=1");
            }
            catch (Exception e) { log.AppendLine("wiring readback EX " + e.GetType().Name + " " + e.Message); }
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
        // v7.5.5: log FIRST - historical logs never showed this callback, so
        // every step is isolated: one failing step must not kill the grant.
        MelonLogger.Msg("[YunLan] grant clicked ENTER");
        popupActive = false;
        grantDone = true;
        try { EnsureSkillState(); }
        catch (Exception e) { MelonLogger.Msg("[YunLan] grant state EX " + e.GetType().Name + " " + e.Message); }
        try { SaveSkillState(); }
        catch (Exception e) { MelonLogger.Msg("[YunLan] grant save EX " + e.GetType().Name + " " + e.Message); }
        try { CallAddTip("\u5df2\u83b7\u5f97\u3010\u6b66\u6280/\u7075\u6280\u3011\u8fdc\u7a0b\u653b\u51fb+10\u7269\u7406"); }
        catch (Exception e) { MelonLogger.Msg("[YunLan] grant tip EX " + e.GetType().Name + " " + e.Message); }
        try { SkillProbe("grant clicked affixes=" + skillAffixes.Count + " frags=" + skillFrags.Count); }
        catch { }
        TryGrantReward();
        // v7.5.5: the granted book is opened right here -> learn the
        // flying-sword martial 973000101 (our OWN battle rows; the missile
        // model only references the game asset AttackJian - assets cannot
        // be invented).
        try { TryLearnFlyingSword(); }
        catch (Exception e) { MelonLogger.Msg("[YunLan] learn wrapper EX " + e.GetType().Name + " " + e.Message); }
        MelonLogger.Msg("[YunLan] grant clicked (popup callback)");
    }

    /// <summary>Game-native item grant: DramaFunctionTool.OptionsFunction
    /// parses "rewardCount_<rewardID>_<n>" and pulls the GameItemReward row
    /// (schema + working sample recovered from the soft-mod data cache).
    /// Tries OUR row first, then the soft-mod sample row.</summary>
    private void TryGrantReward()
    {
        try
        {
            Type t = FindType("DramaFunctionTool");
            if (t == null) { SkillProbe("grant: DramaFunctionTool not found"); return; }
            MethodInfo m = null;
            foreach (MethodInfo mm in t.GetMethods(BindingFlags.Public | BindingFlags.Static))
            {
                if (mm.Name != "OptionsFunction") continue;
                ParameterInfo[] ps = mm.GetParameters();
                if (ps.Length == 2 && ps[0].ParameterType == typeof(string)) { m = mm; break; }
            }
            if (m == null) { SkillProbe("grant: OptionsFunction(string, X) not found"); return; }
            // v7.5.5: rewardID in the cache is 973000001 (9 digits). The old
            // string said 9730000001 (10 digits, left over from the rejected
            // overflow id) -> lookup always missed and the grant silently did
            // nothing. Pre-check the key, then issue exactly one command.
            bool? has = RewardHasKey(973000001);
            MelonLogger.Msg("[YunLan] grant pre-check rewardIDs has973000001=" + (has.HasValue ? has.Value.ToString() : "unknown"));
            string[] cmds = { "rewardCount_973000001_1" };
            foreach (string cmd in cmds)
            {
                try
                {
                    object ret = m.Invoke(null, new object[] { cmd, null });
                    SkillProbe("grant issued: " + cmd + " ret=" + (ret == null ? "null" : ret.ToString()));
                    MelonLogger.Msg("[YunLan] reward issued " + cmd + " ret=" + (ret == null ? "null" : ret.ToString()));
                }
                catch (Exception e)
                {
                    Exception ie = e.InnerException != null ? e.InnerException : e;
                    SkillProbe("grant FAIL " + cmd + ": " + ie.GetType().Name + " " + ie.Message);
                    MelonLogger.Msg("[YunLan] reward FAIL " + cmd + ": " + ie.GetType().Name + " " + ie.Message);
                }
            }
        }
        catch (Exception e) { SkillProbe("grant EX " + e.GetType().Name + " " + e.Message); }
    }

    /// <summary>v7.5.5: open the granted book -> learn OUR flying-sword
    /// martial 973000101. The game cache importer has a CLOSED whitelist
    /// (ModData* classes = reward/props/localtext only), so battle tables
    /// cannot ship in the cache - inject the three rows at RUNTIME via
    /// conf.AddItem, verify with GetItem, then CreateSkillData + AddProps.
    /// Verdict first, injection second, create in its own try (v7.5.1 died
    /// inside CreateSkillData with NRE before any probe could run).</summary>
    private void TryLearnFlyingSword()
    {
        const int SID = 973000101;
        // Phase 1: verdict - are our rows in the confs? (runs unconditionally)
        ConfRowLog("battleSkillAttack", SID);
        ConfRowLog("battleSkillBase", SID);
        ConfRowLog("battleMissile", SID);
        // Phase 2: runtime-inject whatever is missing (the actual data edit)
        InjectBattleRow("battleSkillAttack", "ConfBattleSkillAttackItem", SID, new string[] {
            "id=973000101", "name=skill_name_middle973000101", "icon=dao_001",
            "className=0", "type=1", "gradeMin=1", "gradeMax=1", "skillID=973000101",
            "mpCost=0", "condition=0", "slowDown=0", "talent=0", "growExp=0",
            "basType=0", "basRequire=0", "alertID=0", "animTrigger=0", "sounds=0",
            "desc=skill_attack_desc973000101" });
        InjectBattleRow("battleSkillBase", "ConfBattleSkillBaseItem", SID, new string[] {
            "id=973000101", "mainSkill=0", "className=0", "phycicalDmg=100", "weaponType=3",
            "magicDmg=0", "magicType=0", "crit=0", "chargeValue=0", "missileID=973000101",
            "shotCD=500", "skillEffect=0", "skillDire=0", "offsetPosi=0", "shotPos=0",
            "loadTime=0", "skillSub=0" });
        InjectBattleRow("battleMissile", "ConfBattleMissileItem", SID, new string[] {
            "id=973000101", "type=1", "model=AttackJian", "size=100", "speed=1200",
            "range=1000", "shake=0", "shotID=99001", "shotType=99", "trailID=10011",
            "trailType=10", "lifecycle=5000", "condition=0", "reflectPower=0",
            "throughPower=0", "resist=1", "backType=0", "shakeID=0" });
        InjectBattleRow("battleSkillValue", "ConfBattleSkillValueItem", 973000111, new string[] {
            "id=973000111", "key=&973000101_dmg", "value1=100", "value2=100", "value3=100", "value4=100", "value5=100", "value6=100", "value7=100", "value8=100", "value9=100", "value10=100",
            "valueMon=Disable", "colorBind=0", "icon=shanghaiweili", "valueScale=x1|f0" });
        InjectBattleRow("battleSkillValue", "ConfBattleSkillValueItem", 973000112, new string[] {
            "id=973000112", "key=&973000101_range", "value1=1000", "value2=1000", "value3=1000", "value4=1000", "value5=1000", "value6=1000", "value7=1000", "value8=1000", "value9=1000", "value10=1000",
            "valueMon=Disable", "colorBind=0", "icon=fanwei", "valueScale=x1|f0" });
        InjectBattleRow("battleSkillValue", "ConfBattleSkillValueItem", 973000113, new string[] {
            "id=973000113", "key=&973000101_cd", "value1=500", "value2=500", "value3=500", "value4=500", "value5=500", "value6=500", "value7=500", "value8=500", "value9=500", "value10=500",
            "valueMon=Disable", "colorBind=0", "icon=jinenglengque", "valueScale=x0.001|f2" });
        InjectBattleRow("battleSkillValue", "ConfBattleSkillValueItem", 973000114, new string[] {
            "id=973000114", "key=&973000101_mpCost", "value1=0", "value2=0", "value3=0", "value4=0", "value5=0", "value6=0", "value7=0", "value8=0", "value9=0", "value10=0",
            "valueMon=Disable", "colorBind=0", "icon=lingli", "valueScale=x1|f0" });
        // v7.6.0: native realize support - prefix pool (4 designed affixes)
        // + bonus value rows (the ladders D applies) + reference fields.
        InjectRowToItems("battleSkillPrefixValue", "ConfBattleSkillPrefixValueItem", 973000201, new string[] {
            "id=973000201", "skillType=1", "skillID=973000101", "number=1", "require=0", "multi=1",
            "basRequire=&zizhiAdd_2", "talent=&talentZuoAdd_1", "abilityPoint=0",
            "weight1=30", "weight2=30", "weight3=30", "weight4=30", "weight5=30", "weight6=30",
            "weight7=30", "weight8=30", "weight9=30", "weight10=30", "weight11=30",
            "desc=prefix_desc973000201", "equipEffect=0", "skillEffect=0",
            "prefixKey=&973000101_w_fengrui", "selectType=1" });
        InjectRowToItems("battleSkillPrefixValue", "ConfBattleSkillPrefixValueItem", 973000202, new string[] {
            "id=973000202", "skillType=1", "skillID=973000101", "number=2", "require=0", "multi=1",
            "basRequire=&zizhiAdd_2", "talent=&talentZuoAdd_1", "abilityPoint=0",
            "weight1=30", "weight2=30", "weight3=30", "weight4=30", "weight5=30", "weight6=30",
            "weight7=30", "weight8=30", "weight9=30", "weight10=30", "weight11=30",
            "desc=prefix_desc973000202", "equipEffect=0", "skillEffect=0",
            "prefixKey=&973000101_w_range", "selectType=1" });
        InjectRowToItems("battleSkillPrefixValue", "ConfBattleSkillPrefixValueItem", 973000203, new string[] {
            "id=973000203", "skillType=1", "skillID=973000101", "number=3", "require=0", "multi=1",
            "basRequire=&zizhiAdd_2", "talent=&talentZuoAdd_1", "abilityPoint=0",
            "weight1=30", "weight2=30", "weight3=30", "weight4=30", "weight5=30", "weight6=30",
            "weight7=30", "weight8=30", "weight9=30", "weight10=30", "weight11=30",
            "desc=prefix_desc973000203", "equipEffect=0", "skillEffect=0",
            "prefixKey=&973000101_w_cd", "selectType=1" });
        InjectRowToItems("battleSkillPrefixValue", "ConfBattleSkillPrefixValueItem", 973000204, new string[] {
            "id=973000204", "skillType=1", "skillID=973000101", "number=4", "require=0", "multi=1",
            "basRequire=&zizhiAdd_2", "talent=&talentZuoAdd_1", "abilityPoint=0",
            "weight1=30", "weight2=30", "weight3=30", "weight4=30", "weight5=30", "weight6=30",
            "weight7=30", "weight8=30", "weight9=30", "weight10=30", "weight11=30",
            "desc=prefix_desc973000204", "equipEffect=0", "skillEffect=0",
            "prefixKey=&973000101_w_mp", "selectType=1" });
        PrefixPoolProbe();
        InjectBattleRow("battleSkillValue", "ConfBattleSkillValueItem", 973000121, new string[] {
            "id=973000121", "key=&973000101_w_fengrui",
            "value1=2", "value2=4", "value3=6", "value4=8", "value5=10", "value6=12", "value7=14", "value8=16", "value9=18", "value10=20",
            "valueMon=Disable", "colorBind=1", "icon=shanghaiweili", "valueScale=x1|f0" });
        InjectBattleRow("battleSkillValue", "ConfBattleSkillValueItem", 973000122, new string[] {
            "id=973000122", "key=&973000101_w_range",
            "value1=50", "value2=100", "value3=150", "value4=200", "value5=250", "value6=300", "value7=350", "value8=400", "value9=450", "value10=500",
            "valueMon=Disable", "colorBind=1", "icon=fanwei", "valueScale=x1|f0" });
        InjectBattleRow("battleSkillValue", "ConfBattleSkillValueItem", 973000123, new string[] {
            "id=973000123", "key=&973000101_w_cd",
            "value1=25", "value2=50", "value3=75", "value4=100", "value5=125", "value6=150", "value7=175", "value8=200", "value9=225", "value10=250",
            "valueMon=Disable", "colorBind=1", "icon=jinenglengque", "valueScale=x1|f0" });
        InjectBattleRow("battleSkillValue", "ConfBattleSkillValueItem", 973000124, new string[] {
            "id=973000124", "key=&973000101_w_mp",
            "value1=1", "value2=2", "value3=3", "value4=4", "value5=5", "value6=6", "value7=7", "value8=8", "value9=9", "value10=10",
            "valueMon=Disable", "colorBind=1", "icon=lingli", "valueScale=x1|f0" });
        TryRefBattleFields();
        ConfRowLog("battleSkillValue", 973000121);
        ConfRowLog("battleSkillValue", 973000124);
        ConfSampleLog("battleSkillPrefixValue", 3);
        ConfSampleLog("battleSkillPrefixLevel", 6);
        ConfSampleLog("battleSkillPrefixName", 3);
        ConfSampleLog("battleSkillRealizeCost", 3);
        ConfHasIdLog("itemProps", 5021462);
        ConfHasIdLog("itemProps", 973000004);
        ValueProbe("post-inject");
        // Phase 1b: verdict again after injection
        ConfRowLog("battleSkillAttack", SID);
        ConfRowLog("battleSkillBase", SID);
        ConfRowLog("battleMissile", SID);
        // Phase 3: create the skill prop - OWN try (v7.5.1 died here)
        object sdata = null;
        try
        {
            Type mt = FindType("MartialTool");
            MethodInfo mk = null;
            if (mt != null)
                foreach (MethodInfo mm in mt.GetMethods(BindingFlags.Public | BindingFlags.Static))
                    if (mm.Name == "CreateSkillData" && mm.GetParameters().Length == 2) { mk = mm; break; }
            if (mk == null)
            {
                MelonLogger.Msg("[YunLan] learn: MartialTool.CreateSkillData not found");
                SkillProbe("learn: CreateSkillData missing");
                return;
            }
            object skill = mk.Invoke(null, new object[] { SID, 1 });
            sdata = skill != null ? GetMember(skill, null, "data") : null;
            if (sdata == null)
            {
                MelonLogger.Msg("[YunLan] learn: skill.data null (skill=" + (skill == null ? "null" : skill.GetType().Name) + ")");
                SkillProbe("learn: skill.data null");
                return;
            }
            MelonLogger.Msg("[YunLan] learn: CreateSkillData(973000101,1) ok data=" + sdata.GetType().Name);
            // v7.6.1: prefix draw + value rewrite moved to the UI InitData /
            // UpdateUI hooks - at learn time skill.data is PropsData, not the
            // MartialData instance the realize UI operates on.
        }
        catch (Exception e)
        {
            Exception ie = e.InnerException != null ? e.InnerException : e;
            MelonLogger.Msg("[YunLan] learn create EX " + ie.GetType().Name + " " + ie.Message);
            SkillProbe("learn create EX " + ie.GetType().Name + " " + ie.Message);
            return;
        }
        // Phase 4: add the skill prop to the bag
        try
        {
            Type gT = FindType("g");
            object world = gT != null ? StaticProp(gT, "world") : null;
            object unit = world != null ? GetMember(world, null, "playerUnit") : null;
            object udata = unit != null ? GetMember(unit, null, "data") : null;
            object ud = udata != null ? GetMember(udata, null, "unitData") : null;
            object pd = ud != null ? GetMember(ud, null, "propData") : null;
            if (pd == null)
            {
                MelonLogger.Msg("[YunLan] learn: propData missing");
                SkillProbe("learn: propData missing");
                return;
            }
            MethodInfo add = null;
            foreach (MethodInfo am in pd.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance))
            {
                if (am.Name != "AddProps") continue;
                ParameterInfo[] aps = am.GetParameters();
                if (aps.Length == 1 && aps[0].ParameterType.IsInstanceOfType(sdata)) { add = am; break; }
            }
            if (add == null)
                foreach (MethodInfo am in pd.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance))
                    if (am.Name == "AddProps" && am.GetParameters().Length == 1) { add = am; break; }
            if (add == null)
            {
                MelonLogger.Msg("[YunLan] learn: AddProps not found on propData");
                SkillProbe("learn: AddProps missing");
                return;
            }
            object added = add.Invoke(pd, new object[] { sdata });
            int n = -1;
            try { int c2 = 0; foreach (object _x in EnumerateKeys(added)) c2++; n = c2; } catch { }
            MelonLogger.Msg("[YunLan] learn 973000101 grade1 added=" + n);
            SkillProbe("learn ok sid=973000101 grade=1 added=" + n);
            GrantFragments(pd, 100);   // v7.6.0: realize material for our skill
            if (added != null)
            {
                int i = 0;
                foreach (object row in EnumerateKeys(added))
                {
                    if (i >= 4) break;
                    i++;
                    object item = GetMember(row, null, "propsItem");
                    object idm = item != null ? GetMember(item, null, "id") : null;
                    object cls = item != null ? GetMember(item, null, "className") : null;
                    object cnt = GetMember(row, null, "propsCount");
                    MelonLogger.Msg("[YunLan] learn added#" + i + " id=" + (idm == null ? "?" : idm.ToString())
                        + " class=" + (cls == null ? "?" : cls.ToString())
                        + " count=" + (cnt == null ? "?" : cnt.ToString()));
                }
            }
        }
        catch (Exception e)
        {
            Exception ie = e.InnerException != null ? e.InnerException : e;
            MelonLogger.Msg("[YunLan] learn add EX " + ie.GetType().Name + " " + ie.Message);
            SkillProbe("learn add EX " + ie.GetType().Name + " " + ie.Message);
            return;
        }
        DumpActionMartials("after-learn");
    }

    // ---------------- v7.6.0: native realize (CanWu) support ----------------
    // Flow (names read from the reference assembly):
    //   UIMartialTrain/UIMartialUpGrade btnRealize -> UIMartialRealize popup ->
    //   OnRealizeClick -> UnitActionMartialRealize(actionMartialData) ->
    //   OnCreate (martialData + realm cost row) -> CostItem (consume).
    // Every handler is gated on baseID == 973000101 so vanilla skills keep
    // their native sand cost and pools. No CJK in this file (ASCII rule).

    private const int RealizeSid = 973000101;
    private const int FragId = 973000004;
    private const int FusionCost = 10;
    private const int FusionMaxLevel = 6;

    // v7.7.0: self-made fusion window state (entry = button injected into
    // the skill info panel; controls built with the GuiUI CreateUI factory
    // that ships in the same ModCode\dll folder as this dll).
    private static GameObject fusionWin;
    private static GameObject fusionPanel;
    private static object fusionMd;
    private static object fusionUi;
    private static int fusionSel = -1;
    private static GameObject fusionEntryBtn;
    private static Dictionary<string, string> fusionTxt;
    private static string fusionMsgKey;
    private static int realizeUiLogs;
    private static bool fragTopped;

    /// <summary>Install the realize hooks (ctor/OnCreate postfix + CostItem
    /// prefix swap the realm cost row to our fragment; the UI/flow methods
    /// only log probes and re-apply our value rows).</summary>
    private void TryInitHarmony()
    {
        try
        {
            HarmonyLib.Harmony h = new HarmonyLib.Harmony("com.yunlan.skill.realize");
            int n = 0;
            MethodInfo postInit = typeof(YunLanMod).GetMethod("RealizeActionInitPostfix", BindingFlags.Static | BindingFlags.NonPublic);
            MethodInfo preSwap = typeof(YunLanMod).GetMethod("RealizeCostSwapPrefix", BindingFlags.Static | BindingFlags.NonPublic);
            MethodInfo postProbe = typeof(YunLanMod).GetMethod("RealizeCostProbePostfix", BindingFlags.Static | BindingFlags.NonPublic);
            Type ta = FindType("UnitActionMartialRealize");
            if (ta != null)
            {
                foreach (ConstructorInfo ci in ta.GetConstructors(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (ci.GetParameters().Length != 1) continue;
                    h.Patch(ci, null, new HarmonyLib.HarmonyMethod(postInit));
                    n++;
                    break;
                }
                MethodInfo m1 = FindMethodBySig(ta, "OnCreate", 0);
                if (m1 != null) { h.Patch(m1, null, new HarmonyLib.HarmonyMethod(postInit)); n++; }
                MethodInfo m2 = FindMethodBySig(ta, "CostItem", 0);
                if (m2 != null) { h.Patch(m2, new HarmonyLib.HarmonyMethod(preSwap), new HarmonyLib.HarmonyMethod(postProbe)); n++; }
                else MelonLogger.Msg("[YunLan] realize hooks: CostItem not found");
            }
            else MelonLogger.Msg("[YunLan] realize hooks: UnitActionMartialRealize missing");
            Type tr = FindType("UIMartialRealize");
            if (tr != null)
            {
                MethodInfo m3 = FindMethodBySig(tr, "OnRealizeClick", 0);
                if (m3 != null) { h.Patch(m3, new HarmonyLib.HarmonyMethod(typeof(YunLanMod).GetMethod("RealizeClickPrefix", BindingFlags.Static | BindingFlags.NonPublic)), null); n++; }
                MethodInfo m4 = FindMethodBySig(tr, "UpdateRealizeResult", 0);
                if (m4 != null) { h.Patch(m4, null, new HarmonyLib.HarmonyMethod(typeof(YunLanMod).GetMethod("RealizeResultPostfix", BindingFlags.Static | BindingFlags.NonPublic))); n++; }
                MethodInfo m5 = FindMethodBySig(tr, "UpdateUI", 0);
                if (m5 != null)
                {
                    h.Patch(m5, new HarmonyLib.HarmonyMethod(typeof(YunLanMod).GetMethod("RealizeUiUpdatePrePrefix", BindingFlags.Static | BindingFlags.NonPublic)), new HarmonyLib.HarmonyMethod(typeof(YunLanMod).GetMethod("RealizeUiProbePostfix", BindingFlags.Static | BindingFlags.NonPublic)));
                    n++;
                }
                MethodInfo m7 = FindMethodBySig(tr, "InitData", 1);
                if (m7 != null) { h.Patch(m7, null, new HarmonyLib.HarmonyMethod(typeof(YunLanMod).GetMethod("RealizeUiInitPostfix", BindingFlags.Static | BindingFlags.NonPublic))); n++; }
            }
            else MelonLogger.Msg("[YunLan] realize hooks: UIMartialRealize missing");
            Type ti = FindType("UIMartialInfo");
            if (ti != null)
            {
                MethodInfo m6 = FindMethodBySig(ti, "InitData", 3);
                if (m6 != null) { h.Patch(m6, null, new HarmonyLib.HarmonyMethod(typeof(YunLanMod).GetMethod("InfoInitDataPostfix", BindingFlags.Static | BindingFlags.NonPublic))); n++; }
            }
            MelonLogger.Msg("[YunLan] realize hooks installed=" + n);
            SkillProbe("realize hooks installed=" + n);
        }
        catch (Exception e)
        {
            Exception ie = e.InnerException != null ? e.InnerException : e;
            MelonLogger.Msg("[YunLan] realize hooks EX " + ie.GetType().Name + " " + ie.Message);
            SkillProbe("realize hooks EX " + ie.GetType().Name + " " + ie.Message);
        }
    }

    private static MethodInfo FindMethodBySig(Type t, string name, int paramCount)
    {
        if (t == null) return null;
        BindingFlags F = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        foreach (MethodInfo m in t.GetMethods(F))
        {
            if (m.Name != name) continue;
            if (m.GetParameters().Length != paramCount) continue;
            return m;
        }
        return null;
    }

    private static void RealizeActionInitPostfix(object __instance)
    {
        RealizeCostSwap(__instance, "init");
    }

    /// <summary>v7.6.1: at UI open (after InitData set martialData) top up
    /// fragments below 10, roll the initial prefix set and bake the bonus
    /// value rows - all gated on our baseID.</summary>
    private static void RealizeUiInitPostfix(object __instance)
    {
        try
        {
            object md = GetMemberDeep(__instance, "martialData");
            int baseId = md != null ? AsIntMember(md, "baseID") : -1;
            MelonLogger.Msg("[YunLan] realize ui init: baseID=" + baseId + " md=" + (md == null ? "null" : md.GetType().Name));
            if (baseId != RealizeSid) return;
            if (!fragTopped)
            {
                fragTopped = true;
                try
                {
                    Type gT2 = FindType("g");
                    object world2 = gT2 != null ? StaticProp(gT2, "world") : null;
                    object unit2 = world2 != null ? GetMember(world2, null, "playerUnit") : null;
                    object udata2 = unit2 != null ? GetMember(unit2, null, "data") : null;
                    object ud2 = udata2 != null ? GetMember(udata2, null, "unitData") : null;
                    object pd2 = ud2 != null ? GetMember(ud2, null, "propData") : null;
                    int have = CountFragments(pd2);
                    MelonLogger.Msg("[YunLan] frag topup: have=" + have + " pd=" + (pd2 == null ? "null" : pd2.GetType().Name));
                    if (have < 10 && pd2 != null) GrantFragments(pd2, 10);
                }
                catch (Exception te) { MelonLogger.Msg("[YunLan] frag topup EX " + te.GetType().Name + " " + te.Message); }
            }
            PrefixAutoDraw(md);
            RewriteValuesFromPrefixes(md, "uiinit");
        }
        catch (Exception e)
        {
            Exception ie = e.InnerException != null ? e.InnerException : e;
            MelonLogger.Msg("[YunLan] realize ui init EX " + ie.GetType().Name + " " + ie.Message);
        }
    }

    /// <summary>UpdateUI prefix: guarantee prefixes exist before native code
    /// builds the list (covers InitData calling UpdateUI internally).</summary>
    private static void RealizeUiUpdatePrePrefix(object __instance)
    {
        try
        {
            object md = GetMemberDeep(__instance, "martialData");
            if (md == null) return;
            if (AsIntMember(md, "baseID") != RealizeSid) return;
            if (CountPrefixes(md) == 0)
            {
                MelonLogger.Msg("[YunLan] realize update-pre: empty prefixes -> draw");
                PrefixAutoDraw(md);
                RewriteValuesFromPrefixes(md, "updatepre");
            }
        }
        catch (Exception e)
        {
            Exception ie = e.InnerException != null ? e.InnerException : e;
            MelonLogger.Msg("[YunLan] realize update-pre EX " + ie.GetType().Name + " " + ie.Message);
        }
    }

    private static void RealizeCostSwapPrefix(object __instance)
    {
        RealizeCostSwap(__instance, "cost");
    }

    /// <summary>Replace the realm cost row with a clone that consumes our
    /// fragment (973000004 x10). Clone keeps the vanilla row shared state
    /// untouched; isCostItem is forced true because our learn flow grants a
    /// stack of fragments up front.</summary>
    private static void RealizeCostSwap(object act, string tag)
    {
        try
        {
            object md = GetMemberDeep(act, "martialData");
            if (md == null)
            {
                MelonLogger.Msg("[YunLan] realize " + tag + ": martialData not ready");
                return;
            }
            int baseId = AsIntMember(md, "baseID");
            if (baseId != RealizeSid) return;
            object cur = GetMemberDeep(act, "realizeCostItem");
            object clone = null;
            if (cur != null)
            {
                MethodInfo cm = null;
                foreach (MethodInfo m in cur.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (m.Name == "Clone" && m.GetParameters().Length == 0) { cm = m; break; }
                }
                if (cm != null) clone = cm.Invoke(cur, null);
            }
            if (clone == null)
            {
                MelonLogger.Msg("[YunLan] realize " + tag + ": cost clone failed (cur=" + (cur == null ? "null" : cur.GetType().Name) + ")");
                return;
            }
            SetMemberDeep(clone, "item", FragId);
            SetMemberDeep(clone, "num", 10);
            SetMemberDeep(act, "realizeCostItem", clone);
            SetMemberDeep(act, "isCostItem", true);
            MelonLogger.Msg("[YunLan] realize " + tag + ": cost -> frag x10 (" + DescribeCost(clone) + ")");
            SkillProbe("realize cost swap via " + tag + " item=" + FragId + " num=10");
        }
        catch (Exception e)
        {
            Exception ie = e.InnerException != null ? e.InnerException : e;
            MelonLogger.Msg("[YunLan] realize " + tag + " swap EX " + ie.GetType().Name + " " + ie.Message);
        }
    }

    private static void RealizeCostProbePostfix(object __instance)
    {
        try
        {
            object cost = GetMemberDeep(__instance, "realizeCostItem");
            object ici = GetMemberDeep(__instance, "isCostItem");
            MelonLogger.Msg("[YunLan] realize CostItem ran: " + DescribeCost(cost) + " isCostItem=" + (ici == null ? "?" : ici.ToString()));
        }
        catch { }
    }

    private static string DescribeCost(object cost)
    {
        if (cost == null) return "null";
        object it = GetMemberDeep(cost, "item");
        object nu = GetMemberDeep(cost, "num");
        object mo = GetMemberDeep(cost, "money");
        return "item=" + (it == null ? "?" : it.ToString()) + " num=" + (nu == null ? "?" : nu.ToString()) + " money=" + (mo == null ? "?" : mo.ToString());
    }

    private static void RealizeClickPrefix(object __instance)
    {
        try
        {
            object md = GetMemberDeep(__instance, "martialData");
            int baseId = md != null ? AsIntMember(md, "baseID") : -1;
            int pc = CountPrefixes(md);
            MelonLogger.Msg("[YunLan] realize click: baseID=" + baseId + " prefixes=" + pc);
            if (baseId == RealizeSid) SkillProbe("realize click ours prefixes=" + pc);
        }
        catch (Exception e)
        {
            MelonLogger.Msg("[YunLan] realize click probe EX " + e.GetType().Name + " " + e.Message);
        }
    }

    private static void RealizeResultPostfix(object __instance)
    {
        try
        {
            object md = GetMemberDeep(__instance, "martialData");
            int baseId = md != null ? AsIntMember(md, "baseID") : -1;
            int pc = CountPrefixes(md);
            MelonLogger.Msg("[YunLan] realize result: baseID=" + baseId + " prefixes=" + pc);
            if (baseId != RealizeSid) return;
            RewriteValuesFromPrefixes(md, "realize");
            SkillProbe("realize reroll prefixes=" + pc);
        }
        catch (Exception e)
        {
            Exception ie = e.InnerException != null ? e.InnerException : e;
            MelonLogger.Msg("[YunLan] realize result EX " + ie.GetType().Name + " " + ie.Message);
        }
    }

    private static void RealizeUiProbePostfix(object __instance)
    {
        try
        {
            if (realizeUiLogs >= 8) return;
            realizeUiLogs++;
            object md = GetMemberDeep(__instance, "martialData");
            int baseId = md != null ? AsIntMember(md, "baseID") : -1;
            object tp = GetMemberDeep(__instance, "textCostProps");
            object tt = GetMemberDeep(__instance, "textCostTitle");
            object ci = GetMemberDeep(__instance, "goCostIcon");
            object tm = GetMemberDeep(__instance, "textCostMonet");
            object pds = GetMemberDeep(__instance, "prefixDatas");
            string tps = "null";
            if (tp != null)
            {
                object v = GetMemberDeep(tp, "text");
                tps = v == null ? "null" : v.ToString();
            }
            string tts = "null";
            if (tt != null)
            {
                object v = GetMemberDeep(tt, "text");
                tts = v == null ? "null" : v.ToString();
            }
            string tms = "null";
            if (tm != null)
            {
                object v = GetMemberDeep(tm, "text");
                tms = v == null ? "null" : v.ToString();
            }
            int pdc = 0;
            try { foreach (object _p in EnumerateKeys(pds)) pdc++; } catch { }
            string icon = "null";
            if (ci != null)
            {
                object an = GetMemberDeep(ci, "name");
                object ac = GetMemberDeep(ci, "activeSelf");
                icon = (an == null ? "?" : an.ToString()) + (ac == null ? "" : ("|" + ac.ToString()));
            }
            MelonLogger.Msg("[YunLan] realize ui#" + realizeUiLogs + ": baseID=" + baseId + " costTitle='" + tts + "' costProps='" + tps + "' costMonet='" + tms + "' icon=" + icon + " prefixDatas=" + pdc);
            if (baseId == RealizeSid && realizeUiLogs <= 2) SkillProbe("realize ui ours props=" + tps + " monet=" + tms + " pd=" + pdc);
        }
        catch { }
    }

    private static void InfoInitDataPostfix(object __instance, object __0, object __1, object __2)
    {
        try
        {
            // v7.6.1: read martialData off the UI itself (param __1 is
            // ActionMartialData whose .data is PropsData, not MartialData).
            object md = GetMemberDeep(__instance, "martialData");
            if (md == null && __1 != null) md = GetMemberDeep(__1, "martialData");
            if (md == null) return;
            int baseId = AsIntMember(md, "baseID");
            if (baseId != RealizeSid) return;
            int pc = CountPrefixes(md);
            MelonLogger.Msg("[YunLan] skill info open: baseID=" + baseId + " prefixes=" + pc);
            SkillProbe("skill info open prefixes=" + pc);
            PrefixAutoDraw(md);
            RewriteValuesFromPrefixes(md, "info");
            fusionMd = md;
            fusionUi = __instance;
            FusionAttachButton(__instance);
        }
        catch (Exception e)
        {
            MelonLogger.Msg("[YunLan] skill info probe EX " + e.GetType().Name + " " + e.Message);
        }
    }

    // ---- v7.7.0: self-made fusion window ---------------------------------
    // Entry: a GuiUI button injected into the skill info panel (only for
    // baseID == RealizeSid). Rule v1: select one affix on the skill, pay
    // FragId x FusionCost shards, native SetPrefixLevel(index, level + 1)
    // (max FusionMaxLevel; persists inside the game save), then the value
    // rewrite re-bakes the ladder rows with the level-shifted columns.
    // Labels live in YunLanFusionText.txt (DATA file, key=value, Chinese
    // allowed there - code stays pure ASCII).

    private static string FusionT(string key, string fallback)
    {
        try
        {
            if (fusionTxt == null)
            {
                fusionTxt = new Dictionary<string, string>();
                string path = null;
                try { path = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Mods", "YunLanFusionText.txt"); }
                catch { }
                try
                {
                    if (path == null || !System.IO.File.Exists(path))
                    {
                        string dir = System.IO.Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
                        if (!string.IsNullOrEmpty(dir)) path = System.IO.Path.Combine(dir, "YunLanFusionText.txt");
                    }
                    if (path != null && System.IO.File.Exists(path))
                    {
                        string[] ls = System.IO.File.ReadAllLines(path);
                        for (int i = 0; i < ls.Length; i++)
                        {
                            string line = ls[i].Trim();
                            if (line.Length == 0 || line[0] == '#') continue;
                            int eq = line.IndexOf('=');
                            if (eq > 0) fusionTxt[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
                        }
                    }
                }
                catch (Exception fe) { MelonLogger.Msg("[YunLan] fusion text load EX " + fe.GetType().Name + " " + fe.Message); }
            }
            string v = null;
            if (fusionTxt.TryGetValue(key, out v) && v != null && v.Length > 0) return v;
        }
        catch { }
        return fallback;
    }

    private static object FusionResolvePd()
    {
        try
        {
            Type gT = FindType("g");
            object world = gT != null ? StaticProp(gT, "world") : null;
            object unit = world != null ? GetMember(world, null, "playerUnit") : null;
            object udata = unit != null ? GetMember(unit, null, "data") : null;
            object ud = udata != null ? GetMember(udata, null, "unitData") : null;
            return ud != null ? GetMember(ud, null, "propData") : null;
        }
        catch { return null; }
    }

    private static void FusionAttachButton(object ui)
    {
        try
        {
            if (ui == null) return;
            if (fusionEntryBtn != null) return;
            object tr = GetMemberDeep(ui, "transform");
            if (tr == null) { MelonLogger.Msg("[YunLan] fusion btn: no transform"); return; }
            GameObject btn = GuiBaseUI.CreateUI.NewButton(new System.Action(FusionToggle), null);
            if (btn == null) { MelonLogger.Msg("[YunLan] fusion btn: NewButton null"); return; }
            btn.name = "YunLanFusionBtn";
            btn.transform.SetParent((Transform)tr, false);
            RectTransform rt = btn.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchorMin = new Vector2(1f, 1f);
                rt.anchorMax = new Vector2(1f, 1f);
                rt.pivot = new Vector2(1f, 1f);
                rt.anchoredPosition = new Vector2(-14f, -14f);
                rt.sizeDelta = new Vector2(96f, 36f);
            }
            GameObject lo = new GameObject("YunLanFusionBtnLabel");
            lo.transform.SetParent(btn.transform, false);
            Text lt = lo.AddComponent<Text>();
            RectTransform lrt = lo.GetComponent<RectTransform>();
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.sizeDelta = Vector2.zero;
            lt.text = FusionT("btn", "Fusion");
            lt.font = GetUiFont();
            lt.fontSize = 22;
            lt.alignment = TextAnchor.MiddleCenter;
            lt.color = new Color(1f, 0.87f, 0.4f, 1f);
            MelonLogger.Msg("[YunLan] fusion btn attached");
            SkillProbe("fusion btn attached");
        }
        catch (Exception e)
        {
            MelonLogger.Msg("[YunLan] fusion btn EX " + e.GetType().Name + " " + e.Message);
        }
    }

    private static void FusionToggle()
    {
        try
        {
            if (fusionWin != null) { FusionClose(); return; }
            FusionOpen();
        }
        catch (Exception e) { MelonLogger.Msg("[YunLan] fusion toggle EX " + e.GetType().Name + " " + e.Message); }
    }

    private static void FusionClose()
    {
        try
        {
            if (fusionWin != null) GameObject.Destroy(fusionWin);
        }
        catch (Exception e) { MelonLogger.Msg("[YunLan] fusion close EX " + e.GetType().Name + " " + e.Message); }
        fusionWin = null;
        fusionPanel = null;
        fusionSel = -1;
        fusionMsgKey = null;
    }

    private static void FusionOpen()
    {
        try
        {
            if (fusionMd == null) { MelonLogger.Msg("[YunLan] fusion open: no martialData"); SkillProbe("fusion open no md"); return; }
            // v7.7.1: no CreateUI.InitFont here - it is private static
            // (CS0117 on old csc); our labels use GetUiFont() anyway.
            GameObject canvas = GuiBaseUI.CreateUI.NewCanvas(5000);
            if (canvas == null) { MelonLogger.Msg("[YunLan] fusion open: NewCanvas null"); SkillProbe("fusion open no canvas"); return; }
            canvas.name = "YunLanFusionCanvas";
            fusionWin = canvas;
            GameObject panel = new GameObject("YunLanFusionPanel");
            panel.transform.SetParent(canvas.transform, false);
            Image bg = panel.AddComponent<Image>();
            RectTransform pr = panel.GetComponent<RectTransform>();
            pr.anchorMin = new Vector2(0.5f, 0.5f);
            pr.anchorMax = new Vector2(0.5f, 0.5f);
            pr.pivot = new Vector2(0.5f, 0.5f);
            pr.sizeDelta = new Vector2(580f, 470f);
            pr.anchoredPosition = Vector2.zero;
            bg.color = new Color(0.05f, 0.06f, 0.10f, 0.95f);
            fusionPanel = panel;
            MelonLogger.Msg("[YunLan] fusion open");
            SkillProbe("fusion open");
            FusionRender();
        }
        catch (Exception e)
        {
            Exception ie = e.InnerException != null ? e.InnerException : e;
            MelonLogger.Msg("[YunLan] fusion open EX " + ie.GetType().Name + " " + ie.Message);
            SkillProbe("fusion open EX " + ie.GetType().Name);
            FusionClose();
        }
    }

    private static void FusionChildText(GameObject parent, string txt, Vector2 pos, Color col, int size, TextAnchor align, Vector2 dim)
    {
        GameObject o = new GameObject("YunLanFusionTxt");
        o.transform.SetParent(parent.transform, false);
        Text t = o.AddComponent<Text>();
        RectTransform r = o.GetComponent<RectTransform>();
        r.anchorMin = new Vector2(0.5f, 0.5f);
        r.anchorMax = new Vector2(0.5f, 0.5f);
        r.pivot = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = pos;
        r.sizeDelta = dim;
        t.text = txt;
        t.font = GetUiFont();
        t.fontSize = size;
        t.alignment = align;
        t.color = col;
    }

    private static string FusionAffixName(int num)
    {
        if (num >= 1 && num <= 4) return FusionT("n" + num, "Affix " + num);
        return FusionT("n0", "Affix") + " " + num;
    }

    private static void FusionRender()
    {
        try
        {
            if (fusionPanel == null || fusionMd == null) return;
            Transform pt = fusionPanel.transform;
            for (int i = pt.childCount - 1; i >= 0; i--)
            {
                try { GameObject.Destroy(pt.GetChild(i).gameObject); } catch { }
            }
            FusionChildText(fusionPanel, FusionT("title", "Fusion Affixes"), new Vector2(0f, 205f),
                new Color(1f, 0.87f, 0.4f, 1f), 26, TextAnchor.MiddleCenter, new Vector2(540f, 36f));
            object prefixes = CallNoArg(fusionMd, "GetPrefixs");
            List<object> ps = new List<object>();
            if (prefixes != null)
            {
                foreach (object x in EnumerateKeys(prefixes)) if (x != null) ps.Add(x);
            }
            if (ps.Count == 0)
            {
                FusionChildText(fusionPanel, FusionT("empty", "No affixes yet - realize first"), new Vector2(0f, 40f),
                    new Color(0.8f, 0.8f, 0.8f, 1f), 22, TextAnchor.MiddleCenter, new Vector2(540f, 40f));
            }
            for (int i = 0; i < ps.Count && i < 8; i++)
            {
                object p = ps[i];
                int idx = i;
                object row = GetMemberDeep(p, "prefixValueItem");
                int num = row != null ? AsIntMember(row, "number") : -1;
                int lvl = 1;
                try { object lv0 = GetMemberDeep(p, "prefixLevel"); if (lv0 != null) lvl = Convert.ToInt32(lv0); } catch { }
                if (lvl < 1) lvl = 1;
                string line = FusionAffixName(num) + "  Lv." + lvl;
                bool sel = (fusionSel == i);
                GameObject b = GuiBaseUI.CreateUI.NewButton(new System.Action(delegate { FusionSelect(idx); }), null);
                if (b == null) continue;
                b.name = "YunLanFusionRow" + i;
                b.transform.SetParent(fusionPanel.transform, false);
                RectTransform br = b.GetComponent<RectTransform>();
                if (br != null)
                {
                    br.anchorMin = new Vector2(0f, 0.5f);
                    br.anchorMax = new Vector2(1f, 0.5f);
                    br.pivot = new Vector2(0.5f, 0.5f);
                    br.anchoredPosition = new Vector2(0f, 145f - i * 40f);
                    br.sizeDelta = new Vector2(-60f, 36f);
                }
                Image bimg = b.GetComponent<Image>();
                if (bimg != null) bimg.color = sel ? new Color(0.22f, 0.34f, 0.16f, 0.95f) : new Color(0.13f, 0.15f, 0.20f, 0.95f);
                GameObject lo = new GameObject("label");
                lo.transform.SetParent(b.transform, false);
                Text lt = lo.AddComponent<Text>();
                RectTransform lr = lo.GetComponent<RectTransform>();
                lr.anchorMin = Vector2.zero;
                lr.anchorMax = Vector2.one;
                lr.sizeDelta = Vector2.zero;
                lt.text = line;
                lt.font = GetUiFont();
                lt.fontSize = 22;
                lt.alignment = TextAnchor.MiddleLeft;
                lt.color = sel ? new Color(0.55f, 1f, 0.6f, 1f) : new Color(0.93f, 0.93f, 0.93f, 1f);
            }
            int have = CountFragments(FusionResolvePd());
            FusionChildText(fusionPanel, FusionT("cost", "Cost: Heart Shard x10") + "   " + FusionT("have", "Have:") + " " + have,
                new Vector2(0f, -170f), new Color(0.75f, 0.85f, 1f, 1f), 20, TextAnchor.MiddleCenter, new Vector2(540f, 28f));
            FusionChildText(fusionPanel, FusionT("rule", "Select an affix, fuse to gain +1 level (max 6)"),
                new Vector2(0f, -200f), new Color(0.62f, 0.62f, 0.62f, 1f), 18, TextAnchor.MiddleCenter, new Vector2(540f, 24f));
            if (fusionMsgKey != null)
            {
                FusionChildText(fusionPanel, FusionT(fusionMsgKey, ""), new Vector2(0f, -142f),
                    new Color(1f, 0.6f, 0.45f, 1f), 20, TextAnchor.MiddleCenter, new Vector2(540f, 26f));
            }
            // fuse + close buttons
            GameObject fb = GuiBaseUI.CreateUI.NewButton(new System.Action(FusionDo), null);
            if (fb != null)
            {
                fb.name = "YunLanFusionGo";
                fb.transform.SetParent(fusionPanel.transform, false);
                RectTransform fr = fb.GetComponent<RectTransform>();
                if (fr != null)
                {
                    fr.anchorMin = new Vector2(0.5f, 0.5f);
                    fr.anchorMax = new Vector2(0.5f, 0.5f);
                    fr.pivot = new Vector2(0.5f, 0.5f);
                    fr.anchoredPosition = new Vector2(-80f, -108f);
                    fr.sizeDelta = new Vector2(150f, 42f);
                }
                Image fimg = fb.GetComponent<Image>();
                if (fimg != null) fimg.color = new Color(0.20f, 0.30f, 0.46f, 0.98f);
                FusionButtonLabel(fb, FusionT("fuse", "Fuse"));
            }
            GameObject cb = GuiBaseUI.CreateUI.NewButton(new System.Action(FusionClose), null);
            if (cb != null)
            {
                cb.name = "YunLanFusionClose";
                cb.transform.SetParent(fusionPanel.transform, false);
                RectTransform cr2 = cb.GetComponent<RectTransform>();
                if (cr2 != null)
                {
                    cr2.anchorMin = new Vector2(0.5f, 0.5f);
                    cr2.anchorMax = new Vector2(0.5f, 0.5f);
                    cr2.pivot = new Vector2(0.5f, 0.5f);
                    cr2.anchoredPosition = new Vector2(80f, -108f);
                    cr2.sizeDelta = new Vector2(150f, 42f);
                }
                Image cimg = cb.GetComponent<Image>();
                if (cimg != null) cimg.color = new Color(0.30f, 0.30f, 0.32f, 0.98f);
                FusionButtonLabel(cb, FusionT("close", "Close"));
            }
        }
        catch (Exception e)
        {
            Exception ie = e.InnerException != null ? e.InnerException : e;
            MelonLogger.Msg("[YunLan] fusion render EX " + ie.GetType().Name + " " + ie.Message);
            SkillProbe("fusion render EX " + ie.GetType().Name);
        }
    }

    private static void FusionButtonLabel(GameObject btn, string txt)
    {
        GameObject lo = new GameObject("label");
        lo.transform.SetParent(btn.transform, false);
        Text lt = lo.AddComponent<Text>();
        RectTransform lr = lo.GetComponent<RectTransform>();
        lr.anchorMin = Vector2.zero;
        lr.anchorMax = Vector2.one;
        lr.sizeDelta = Vector2.zero;
        lt.text = txt;
        lt.font = GetUiFont();
        lt.fontSize = 22;
        lt.alignment = TextAnchor.MiddleCenter;
        lt.color = new Color(1f, 1f, 1f, 1f);
    }

    private static void FusionSelect(int idx)
    {
        try
        {
            fusionSel = idx;
            fusionMsgKey = null;
            MelonLogger.Msg("[YunLan] fusion select: idx=" + idx);
            FusionRender();
        }
        catch (Exception e) { MelonLogger.Msg("[YunLan] fusion select EX " + e.GetType().Name + " " + e.Message); }
    }

    private static void FusionDo()
    {
        try
        {
            object md = fusionMd;
            if (md == null) { MelonLogger.Msg("[YunLan] fusion do: no md"); return; }
            object prefixes = CallNoArg(md, "GetPrefixs");
            if (prefixes == null) { MelonLogger.Msg("[YunLan] fusion do: GetPrefixs null"); return; }
            List<object> ps = new List<object>();
            foreach (object x in EnumerateKeys(prefixes)) if (x != null) ps.Add(x);
            if (fusionSel < 0 || fusionSel >= ps.Count)
            {
                fusionMsgKey = "select";
                MelonLogger.Msg("[YunLan] fusion do: nothing selected");
                SkillProbe("fusion do no selection");
                FusionRender();
                return;
            }
            object p = ps[fusionSel];
            int lvl = 1;
            try { object lv0 = GetMemberDeep(p, "prefixLevel"); if (lv0 != null) lvl = Convert.ToInt32(lv0); } catch { }
            if (lvl < 1) lvl = 1;
            if (lvl >= FusionMaxLevel)
            {
                fusionMsgKey = "max";
                MelonLogger.Msg("[YunLan] fusion do: max level (" + lvl + ")");
                SkillProbe("fusion do max");
                FusionRender();
                return;
            }
            object pd = FusionResolvePd();
            int have = CountFragments(pd);
            if (pd == null || have < FusionCost)
            {
                fusionMsgKey = "nofrag";
                MelonLogger.Msg("[YunLan] fusion do: fragments have=" + have);
                SkillProbe("fusion do nofrag");
                FusionRender();
                return;
            }
            int idx = AsIntMember(p, "index");
            if (!FusionPay(pd, have, FusionCost)) { MelonLogger.Msg("[YunLan] fusion do: pay failed"); return; }
            bool ok = false;
            try
            {
                MethodInfo spl = null;
                foreach (MethodInfo m in md.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (m.Name != "SetPrefixLevel") continue;
                    ParameterInfo[] sps = m.GetParameters();
                    if (sps.Length == 2 && sps[0].ParameterType == typeof(int) && sps[1].ParameterType == typeof(int)) { spl = m; break; }
                }
                if (spl == null) throw new InvalidOperationException("SetPrefixLevel missing");
                spl.Invoke(md, new object[] { idx, lvl + 1 });
                ok = true;
            }
            catch (Exception se)
            {
                Exception ie = se.InnerException != null ? se.InnerException : se;
                MelonLogger.Msg("[YunLan] fusion SetPrefixLevel EX " + ie.GetType().Name + " " + ie.Message);
                try { FusionRefund(pd, have); } catch { }
            }
            if (!ok) return;
            RewriteValuesFromPrefixes(md, "fusion");
            fusionMsgKey = null;
            MelonLogger.Msg("[YunLan] fusion ok: idx=" + idx + " lv=" + lvl + "->" + (lvl + 1)
                + " frag=" + have + "->" + (have - FusionCost));
            SkillProbe("fusion ok lv=" + (lvl + 1) + " frag=" + (have - FusionCost));
            try
            {
                if (fusionUi != null) CallNoArg(fusionUi, "UpdateUI");
            }
            catch (Exception ue) { MelonLogger.Msg("[YunLan] fusion panel refresh EX " + ue.GetType().Name + " " + ue.Message); }
            try { if (fusionUi != null && fusionEntryBtn == null) FusionAttachButton(fusionUi); } catch { }
            FusionRender();
        }
        catch (Exception e)
        {
            Exception ie = e.InnerException != null ? e.InnerException : e;
            MelonLogger.Msg("[YunLan] fusion do EX " + ie.GetType().Name + " " + ie.Message);
            SkillProbe("fusion do EX " + ie.GetType().Name);
        }
    }

    private static bool FusionPay(object pd, int have, int cost)
    {
        try
        {
            MethodInfo gep = null;
            foreach (MethodInfo am in pd.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance))
            {
                if (am.Name != "GetEquipProps") continue;
                ParameterInfo[] aps = am.GetParameters();
                if (aps.Length == 2 && aps[0].ParameterType == typeof(bool) && aps[1].ParameterType == typeof(bool)) { gep = am; break; }
            }
            if (gep == null) return false;
            object lst = gep.Invoke(pd, new object[] { true, false });
            foreach (object p in EnumerateKeys(lst))
            {
                if (p == null) continue;
                if (AsIntMember(p, "propsID") != FragId) continue;
                int c = AsIntMember(p, "propsCount");
                if (c < cost) return false;
                SetMemberDeep(p, "propsCount", c - cost);
                MelonLogger.Msg("[YunLan] fusion pay: frag " + c + "->" + (c - cost));
                return true;
            }
        }
        catch (Exception e) { MelonLogger.Msg("[YunLan] fusion pay EX " + e.GetType().Name + " " + e.Message); }
        return false;
    }

    private static void FusionRefund(object pd, int have)
    {
        try
        {
            MethodInfo gep = null;
            foreach (MethodInfo am in pd.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance))
            {
                if (am.Name != "GetEquipProps") continue;
                ParameterInfo[] aps = am.GetParameters();
                if (aps.Length == 2 && aps[0].ParameterType == typeof(bool) && aps[1].ParameterType == typeof(bool)) { gep = am; break; }
            }
            if (gep == null) return;
            object lst = gep.Invoke(pd, new object[] { true, false });
            foreach (object p in EnumerateKeys(lst))
            {
                if (p == null) continue;
                if (AsIntMember(p, "propsID") != FragId) continue;
                SetMemberDeep(p, "propsCount", have);
                MelonLogger.Msg("[YunLan] fusion refund frag=" + have);
                return;
            }
        }
        catch (Exception e) { MelonLogger.Msg("[YunLan] fusion refund EX " + e.GetType().Name + " " + e.Message); }
    }

    /// <summary>Draw the first prefix set when CreateSkillData came back with
    /// an empty pool. Signatures from the reference assembly: RandomPrefixs
    /// (martialType, skillID, grade, level, seed) -> rows, SetPrefixsID
    /// (martialData, int[]). Tries numbers first (SetPrefixID names its arg
    /// "number"), then row ids when GetPrefixs stays empty.</summary>
    private static void PrefixAutoDraw(object sdata)
    {
        try
        {
            if (sdata == null) { MelonLogger.Msg("[YunLan] prefix draw: sdata null"); return; }
            bool hasGet = false;
            foreach (MethodInfo mm in sdata.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance))
                if (mm.Name == "GetPrefixs" && mm.GetParameters().Length == 0) { hasGet = true; break; }
            if (!hasGet)
            {
                MelonLogger.Msg("[YunLan] prefix draw: target not MartialData (" + sdata.GetType().Name + "), skip");
                SkillProbe("prefix draw skip type=" + sdata.GetType().Name);
                return;
            }
            int before = CountPrefixes(sdata);
            if (before > 0)
            {
                MelonLogger.Msg("[YunLan] prefix draw: already " + before + " prefixes");
                SkillProbe("prefix draw skip already=" + before);
                return;
            }
            object table = ConfGetTable("battleSkillPrefixValue");
            if (table == null) { MelonLogger.Msg("[YunLan] prefix draw: table missing"); return; }
            MethodInfo rp = null;
            foreach (MethodInfo m in table.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance))
            {
                if (m.Name != "RandomPrefixs") continue;
                if (m.GetParameters().Length == 5) { rp = m; break; }
            }
            if (rp == null) { MelonLogger.Msg("[YunLan] prefix draw: RandomPrefixs(5) missing"); SkillProbe("prefix draw no RandomPrefixs"); return; }
            int seed = Environment.TickCount & 0x7fffffff;
            // v7.6.1: RandomPrefixs takes RandomSeedData (seed is a field, ctor
            // is parameterless); martialType is the MartialType enum - prefer
            // the target's own value, then fall back to 1/0.
            object seedObj = null;
            try
            {
                Type sdt = FindType("RandomSeedData");
                if (sdt != null)
                {
                    seedObj = Activator.CreateInstance(sdt);
                    SetMemberDeep(seedObj, "seed", seed);
                }
            }
            catch (Exception se) { MelonLogger.Msg("[YunLan] prefix draw: seed EX " + se.GetType().Name + " " + se.Message); }
            if (seedObj == null) { MelonLogger.Msg("[YunLan] prefix draw: RandomSeedData missing"); SkillProbe("prefix draw no RandomSeedData"); return; }
            List<int> mtTry = new List<int>();
            try
            {
                object mtv = GetMemberDeep(sdata, "martialType");
                if (mtv != null) mtTry.Add(Convert.ToInt32(mtv));
            }
            catch { }
            if (!mtTry.Contains(1)) mtTry.Add(1);
            if (!mtTry.Contains(0)) mtTry.Add(0);
            for (int ai = 0; ai < mtTry.Count; ai++)
            {
                object rolled = null;
                try { rolled = rp.Invoke(table, new object[] { mtTry[ai], RealizeSid, 1, 1, seedObj }); }
                catch (Exception e)
                {
                    Exception ie = e.InnerException != null ? e.InnerException : e;
                    MelonLogger.Msg("[YunLan] prefix draw: RandomPrefixs EX " + ie.GetType().Name + " " + ie.Message);
                    SkillProbe("prefix draw RandomPrefixs EX " + ie.GetType().Name + " " + ie.Message);
                    return;
                }
                if (rolled == null) { MelonLogger.Msg("[YunLan] prefix draw: rolled null (martialType=" + mtTry[ai] + ")"); continue; }
                List<int> numbers = new List<int>();
                List<int> ids = new List<int>();
                foreach (object row in EnumerateKeys(rolled))
                {
                    object num = GetMemberDeep(row, "number");
                    object idm = GetMemberDeep(row, "id");
                    int nv = num != null ? Convert.ToInt32(num) : -1;
                    int iv = idm != null ? Convert.ToInt32(idm) : -1;
                    numbers.Add(nv);
                    ids.Add(iv);
                    MelonLogger.Msg("[YunLan] prefix draw row: id=" + iv + " number=" + nv + " (martialType=" + mtTry[ai] + ")");
                }
                if (numbers.Count == 0) { MelonLogger.Msg("[YunLan] prefix draw: 0 rows (martialType=" + mtTry[ai] + ")"); continue; }
                MethodInfo sp = null;
                foreach (MethodInfo m in table.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (m.Name != "SetPrefixsID") continue;
                    ParameterInfo[] ps = m.GetParameters();
                    if (ps.Length == 2 && ps[1].ParameterType == typeof(int[])) { sp = m; break; }
                }
                if (sp == null) { MelonLogger.Msg("[YunLan] prefix draw: SetPrefixsID missing"); SkillProbe("prefix draw no SetPrefixsID"); return; }
                try { sp.Invoke(table, new object[] { sdata, numbers.ToArray() }); }
                catch (Exception e)
                {
                    Exception ie = e.InnerException != null ? e.InnerException : e;
                    MelonLogger.Msg("[YunLan] prefix draw: SetPrefixsID(numbers) EX " + ie.GetType().Name + " " + ie.Message);
                }
                int after = CountPrefixes(sdata);
                if (after == 0)
                {
                    try { sp.Invoke(table, new object[] { sdata, ids.ToArray() }); }
                    catch (Exception e)
                    {
                        Exception ie = e.InnerException != null ? e.InnerException : e;
                        MelonLogger.Msg("[YunLan] prefix draw: SetPrefixsID(ids) EX " + ie.GetType().Name + " " + ie.Message);
                    }
                    after = CountPrefixes(sdata);
                }
                MelonLogger.Msg("[YunLan] prefix draw: rolled=" + numbers.Count + " after=" + after);
                SkillProbe("prefix draw rolled=" + numbers.Count + " after=" + after);
                if (after > 0) return;
            }
        }
        catch (Exception e)
        {
            Exception ie = e.InnerException != null ? e.InnerException : e;
            MelonLogger.Msg("[YunLan] prefix draw EX " + ie.GetType().Name + " " + ie.Message);
            SkillProbe("prefix draw EX " + ie.GetType().Name + " " + ie.Message);
        }
    }

    /// <summary>Bake our four param prefixes into the four BattleSkillValue
    /// rows. The base constants are fixed here (they are the values this mod
    /// injects) so repeated runs stay idempotent: final = base +/- sum of the
    /// bonus ladders (rows 121-124, prefixKey of prefix rows 201-204).
    /// Desc placeholders and the &amp;key&amp; battle fields read the same
    /// rows, so display and damage stay in sync.</summary>
    private static void RewriteValuesFromPrefixes(object md, string tag)
    {
        try
        {
            if (md == null) return;
            object prefixes = CallNoArg(md, "GetPrefixs");
            if (prefixes == null) { MelonLogger.Msg("[YunLan] value rewrite[" + tag + "]: no prefixes yet (GetPrefixs null)"); return; }
            int[] baseDmg = new int[10] { 100, 100, 100, 100, 100, 100, 100, 100, 100, 100 };
            int[] baseRange = new int[10] { 1000, 1000, 1000, 1000, 1000, 1000, 1000, 1000, 1000, 1000 };
            int[] baseCd = new int[10] { 500, 500, 500, 500, 500, 500, 500, 500, 500, 500 };
            int[] baseMp = new int[10] { 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 };
            int[] addDmg = new int[10];
            int[] addRange = new int[10];
            int[] subCd = new int[10];
            int[] subMp = new int[10];
            int total = 0;
            int ours = 0;
            foreach (object p in EnumerateKeys(prefixes))
            {
                total++;
                object row = GetMemberDeep(p, "prefixValueItem");
                if (row == null) continue;
                int rid = AsIntMember(row, "id");
                int bonusRowId = -1;
                int[] target = null;
                if (rid == 973000201) { bonusRowId = 973000121; target = addDmg; }
                else if (rid == 973000202) { bonusRowId = 973000122; target = addRange; }
                else if (rid == 973000203) { bonusRowId = 973000123; target = subCd; }
                else if (rid == 973000204) { bonusRowId = 973000124; target = subMp; }
                if (target == null)
                {
                    // v7.6.1: Item may not expose a readable id (id lives on
                    // the base row or only as a ctor arg) - map by number.
                    int pnum = AsIntMember(row, "number");
                    if (pnum == 1) { bonusRowId = 973000121; target = addDmg; }
                    else if (pnum == 2) { bonusRowId = 973000122; target = addRange; }
                    else if (pnum == 3) { bonusRowId = 973000123; target = subCd; }
                    else if (pnum == 4) { bonusRowId = 973000124; target = subMp; }
                }
                if (target == null) continue;
                ours++;
                object brow = ConfGetItem("battleSkillValue", bonusRowId);
                if (brow == null) continue;
                // v7.7.0: affix level shifts the ladder - level L reads
                // value(min(i+L,10)) so level 1 keeps today's behaviour.
                int lvl = 1;
                try { object lv0 = GetMemberDeep(p, "prefixLevel"); if (lv0 != null) lvl = Convert.ToInt32(lv0); } catch { }
                if (lvl < 1) lvl = 1;
                if (lvl > FusionMaxLevel) lvl = FusionMaxLevel;
                for (int i = 0; i < 10; i++)
                {
                    int eff = i + (lvl - 1);
                    if (eff > 9) eff = 9;
                    int bv = AsIntMember(brow, "value" + (eff + 1));
                    target[i] += bv;
                }
            }
            WriteValueRow(973000111, baseDmg, addDmg, false);
            WriteValueRow(973000112, baseRange, addRange, false);
            WriteValueRow(973000113, baseCd, subCd, true);
            WriteValueRow(973000114, baseMp, subMp, true);
            MelonLogger.Msg("[YunLan] value rewrite[" + tag + "]: prefixes=" + total + " ours=" + ours
                + " dmg+" + addDmg[0] + " range+" + addRange[0] + " cd-" + subCd[0] + " mp-" + subMp[0]);
            SkillProbe("value rewrite " + tag + " ours=" + ours + " dmg+" + addDmg[0]);
        }
        catch (Exception e)
        {
            Exception ie = e.InnerException != null ? e.InnerException : e;
            MelonLogger.Msg("[YunLan] value rewrite[" + tag + "] EX " + ie.GetType().Name + " " + ie.Message);
        }
    }

    private static void WriteValueRow(int rowId, int[] baseVals, int[] bonus, bool subtract)
    {
        try
        {
            object row = ConfGetItem("battleSkillValue", rowId);
            if (row == null) { MelonLogger.Msg("[YunLan] value rewrite: row " + rowId + " missing"); return; }
            for (int i = 0; i < 10; i++)
            {
                int v = baseVals[i];
                if (subtract)
                {
                    v = v - bonus[i];
                    if (v < 0) v = 0;
                }
                else v = v + bonus[i];
                SetMemberDeep(row, "value" + (i + 1), v);
            }
        }
        catch (Exception e)
        {
            Exception ie = e.InnerException != null ? e.InnerException : e;
            MelonLogger.Msg("[YunLan] value rewrite row " + rowId + " EX " + ie.GetType().Name + " " + ie.Message);
        }
    }

    /// <summary>Point battle fields at our value rows (vanilla pattern:
    /// BattleSkillBase.phycicalDmg = "&amp;12111_dmg"). A non-string field
    /// keeps its literal - logged either way.</summary>
    private void TryRefBattleFields()
    {
        try
        {
            object baserow = ConfGetItem("battleSkillBase", RealizeSid);
            if (baserow == null) { MelonLogger.Msg("[YunLan] ref fields: base row missing"); return; }
            SetMemberDeep(baserow, "phycicalDmg", "&973000101_dmg");
            SetMemberDeep(baserow, "shotCD", "&973000101_cd");
            object mrow = ConfGetItem("battleMissile", RealizeSid);
            if (mrow != null) SetMemberDeep(mrow, "range", "&973000101_range");
            MelonLogger.Msg("[YunLan] ref fields: phycicalDmg=" + GetMemberDeep(baserow, "phycicalDmg")
                + " shotCD=" + GetMemberDeep(baserow, "shotCD")
                + " range=" + (mrow == null ? "row missing" : "" + GetMemberDeep(mrow, "range")));
            SkillProbe("ref fields attempted dmg/cd/range");
        }
        catch (Exception e)
        {
            Exception ie = e.InnerException != null ? e.InnerException : e;
            MelonLogger.Msg("[YunLan] ref fields EX " + ie.GetType().Name + " " + ie.Message);
        }
    }

    /// <summary>Grant the fragment consumable used as our realize material.</summary>
    private static void GrantFragments(object pd, int count)
    {
        try
        {
            if (pd == null) { MelonLogger.Msg("[YunLan] grant frag: propData null"); return; }
            MethodInfo add = null;
            bool three = false;
            foreach (MethodInfo am in pd.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance))
            {
                if (am.Name != "AddProps") continue;
                ParameterInfo[] aps = am.GetParameters();
                if (aps.Length == 3 && aps[0].ParameterType == typeof(int) && aps[1].ParameterType == typeof(int) && aps[2].ParameterType == typeof(string)) { add = am; three = true; break; }
            }
            if (add == null)
                foreach (MethodInfo am in pd.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (am.Name != "AddProps") continue;
                    ParameterInfo[] aps = am.GetParameters();
                    if (aps.Length == 2 && aps[0].ParameterType == typeof(int) && aps[1].ParameterType == typeof(int)) { add = am; break; }
                }
            if (add == null) { MelonLogger.Msg("[YunLan] grant frag: AddProps(int,int[,string]) missing"); SkillProbe("grant frag AddProps missing"); return; }
            object r;
            if (three)
            {
                try { r = add.Invoke(pd, new object[] { FragId, count, null }); }
                catch { r = add.Invoke(pd, new object[] { FragId, count, "" }); }
            }
            else r = add.Invoke(pd, new object[] { FragId, count });
            MelonLogger.Msg("[YunLan] grant frag " + FragId + " x" + count + " -> " + (r == null ? "null" : r.GetType().Name));
            SkillProbe("grant frag ok id=" + FragId + " n=" + count);
        }
        catch (Exception e)
        {
            Exception ie = e.InnerException != null ? e.InnerException : e;
            MelonLogger.Msg("[YunLan] grant frag EX " + ie.GetType().Name + " " + ie.Message);
            SkillProbe("grant frag EX " + ie.GetType().Name + " " + ie.Message);
        }
    }

    /// <summary>Insert a row into a conf table that has no AddItem method
    /// (battleSkillPrefixValue keeps rows in an "items" field - List or
    /// Dictionary). Construction mirrors InjectBattleRow.</summary>
    private void InjectRowToItems(string confProp, string itemTypeName, int sid, string[] pairs)
    {
        try
        {
            object table = ConfGetTable(confProp);
            if (table == null) { MelonLogger.Msg("[YunLan] inject2 " + confProp + ": table missing"); return; }
            object items = GetMemberDeep(table, "items");
            if (items == null) { MelonLogger.Msg("[YunLan] inject2 " + confProp + ": items field missing"); return; }
            Dictionary<string, string> vals = new Dictionary<string, string>();
            foreach (string pr in pairs)
            {
                int eq = pr.IndexOf('=');
                if (eq > 0) vals[pr.Substring(0, eq)] = pr.Substring(eq + 1);
            }
            int vSkillType = 1;
            int vSkillID = sid;
            int vNumber = 0;
            try { if (vals.ContainsKey("skillType")) vSkillType = int.Parse(vals["skillType"]); } catch { }
            try { if (vals.ContainsKey("skillID")) vSkillID = int.Parse(vals["skillID"].Split(',')[0].Trim()); } catch { }
            try { if (vals.ContainsKey("number")) vNumber = int.Parse(vals["number"]); } catch { }
            MethodInfo gget = null;
            foreach (MethodInfo gm in table.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance))
            {
                if (gm.Name != "GetItem") continue;
                ParameterInfo[] gps = gm.GetParameters();
                if (gps.Length == 3 && gps[0].ParameterType == typeof(int) && gps[1].ParameterType == typeof(int) && gps[2].ParameterType == typeof(int)) { gget = gm; break; }
            }
            if (gget != null)
            {
                try
                {
                    object hit = gget.Invoke(table, new object[] { vSkillType, vSkillID, vNumber });
                    // v7.6.2: GetItem matches the native universal rows (skillID=[0])
                    // for ANY skillID, so a foreign hit must not skip - only OUR row
                    // (same id) counts as already present.
                    if (hit != null && AsIntMember(hit, "id") == sid)
                    { MelonLogger.Msg("[YunLan] inject2 " + confProp + ": already present via GetItem, skip"); return; }
                    if (hit != null)
                    MelonLogger.Msg("[YunLan] inject2 " + confProp + ": precheck hit foreign id=" + AsIntMember(hit, "id") + " -> proceed");
                }
                catch { }
            }
            System.Collections.IDictionary dict = items as System.Collections.IDictionary;
            if (dict != null)
            {
                Type[] ga0 = items.GetType().GetGenericArguments();
                object key0 = ga0.Length > 0 ? Convert.ChangeType(sid, ga0[0]) : (object)sid;
                if (dict.Contains(key0)) { MelonLogger.Msg("[YunLan] inject2 " + confProp + ": already present, skip"); return; }
            }
            else
            {
                foreach (object existing in EnumerateKeys(items))
                {
                    if (existing == null) continue;
                    object eid = GetMemberDeep(existing, "id");
                    if (eid != null && AsIntMember(existing, "id") == sid)
                    { MelonLogger.Msg("[YunLan] inject2 " + confProp + ": already present, skip"); return; }
                }
            }
            Type it = FindType(itemTypeName);
            if (it == null) { MelonLogger.Msg("[YunLan] inject2 " + confProp + ": type " + itemTypeName + " not found"); return; }
            ConstructorInfo best = null;
            bool bestFull = false;
            foreach (ConstructorInfo ci in it.GetConstructors(BindingFlags.Public | BindingFlags.Instance))
            {
                ParameterInfo[] ps = ci.GetParameters();
                if (ps.Length < 3) continue;
                bool all = true;
                foreach (ParameterInfo pp in ps)
                    if (pp.Name == null || !vals.ContainsKey(pp.Name)) { all = false; break; }
                if (all)
                {
                    if (best == null || !bestFull || ps.Length > best.GetParameters().Length) { best = ci; bestFull = true; }
                }
                else if (!bestFull && (best == null || ps.Length > best.GetParameters().Length))
                {
                    best = ci;
                }
            }
            if (best == null) { MelonLogger.Msg("[YunLan] inject2 " + confProp + ": no ctor found"); return; }
            ParameterInfo[] bp = best.GetParameters();
            object[] args = new object[bp.Length];
            for (int i = 0; i < bp.Length; i++)
            {
                string v = null;
                bool have = bp[i].Name != null && vals.TryGetValue(bp[i].Name, out v);
                if (!have) v = "0";
                args[i] = CoerceArg(confProp, bp[i].Name, v, bp[i].ParameterType);
            }
            object row = null;
            try { row = best.Invoke(args); }
            catch (Exception ce)
            {
                Exception ie2 = ce.InnerException != null ? ce.InnerException : ce;
                MelonLogger.Msg("[YunLan] inject2 " + confProp + " ctor FAIL " + ie2.GetType().Name + " " + ie2.Message + " -> field-set fallback");
                ConstructorInfo dc = it.GetConstructor(Type.EmptyTypes);
                if (dc == null) { MelonLogger.Msg("[YunLan] inject2 " + confProp + ": no parameterless ctor"); return; }
                row = dc.Invoke(null);
            }
            foreach (KeyValuePair<string, string> kv in vals)
            {
                try
                {
                    FieldInfo fi2 = it.GetField(kv.Key, BindingFlags.Public | BindingFlags.Instance);
                    if (fi2 != null) { fi2.SetValue(row, CoerceArg(confProp, kv.Key, kv.Value, fi2.FieldType)); continue; }
                    PropertyInfo ppi = it.GetProperty(kv.Key, BindingFlags.Public | BindingFlags.Instance);
                    if (ppi != null && ppi.CanWrite) ppi.SetValue(row, CoerceArg(confProp, kv.Key, kv.Value, ppi.PropertyType), null);
                }
                catch (Exception fe) { MelonLogger.Msg("[YunLan] inject2 " + confProp + "." + kv.Key + " field FAIL " + fe.GetType().Name + " " + fe.Message); }
            }
            MelonLogger.Msg("[YunLan] inject2 " + confProp + " items shape " + DescribeType(items.GetType())
                + " idict=" + (items is System.Collections.IDictionary) + " ilist=" + (items is System.Collections.IList));
            // v7.6.1: items may be nested (skillType -> skillID -> list) or flat.
            // Try the game's own GetItems accessor first (may be a live list),
            // then a generic dict walk with rollback; verify every add with
            // GetItem(skillType, skillID, number).
            // v7.6.2: GetItem-based verify false-positives on universal rows -
            // verify by locating OUR id inside the live items container instead.
            Func<bool> verify = delegate
            {
                try { return FindRowById(items, sid, 0) != null; }
                catch { return false; }
            };
            bool added = false;
            MethodInfo gitems = null;
            foreach (MethodInfo gm in table.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance))
            {
                if (gm.Name != "GetItems") continue;
                ParameterInfo[] gps = gm.GetParameters();
                if (gps.Length == 2 && gps[0].ParameterType == typeof(int) && gps[1].ParameterType == typeof(int)) { gitems = gm; break; }
            }
            if (gitems != null)
            {
                try
                {
                    object lst = gitems.Invoke(table, new object[] { vSkillType, vSkillID });
                    System.Collections.IList il = lst as System.Collections.IList;
                    if (il != null)
                    {
                        il.Add(row);
                        if (verify()) { added = true; MelonLogger.Msg("[YunLan] inject2 " + confProp + " added via GetItems"); }
                        else MelonLogger.Msg("[YunLan] inject2 " + confProp + " GetItems add not verified");
                    }
                    else if (lst != null && ProxyListAdd(lst, row))
                    {
                        // v7.7.2: Il2Cpp List proxy - no mscorlib IList, add by reflection.
                        if (verify()) { added = true; MelonLogger.Msg("[YunLan] inject2 " + confProp + " added via GetItems+proxy"); }
                        else { ProxyListRemove(lst, row); MelonLogger.Msg("[YunLan] inject2 " + confProp + " GetItems proxy add not verified"); }
                    }
                }
                catch (Exception ge) { MelonLogger.Msg("[YunLan] inject2 " + confProp + " GetItems FAIL " + ge.GetType().Name + " " + ge.Message); }
            }
            if (!added && dict != null)
            {
                int[][] keyAttempts = new int[][] { new int[] { vSkillType, vSkillID }, new int[] { vSkillID }, new int[] { vSkillType } };
                for (int ka = 0; ka < keyAttempts.Length && !added; ka++)
                {
                    List<System.Collections.IDictionary> madeCd = new List<System.Collections.IDictionary>();
                    List<object> madeKey = new List<object>();
                    List<System.Collections.IList> touched = new List<System.Collections.IList>();
                    try
                    {
                        object container = dict;
                        int ki = 0;
                        bool shape = true;
                        while (shape)
                        {
                            Type[] ga = container.GetType().GetGenericArguments();
                            if (ga.Length < 2) { shape = false; break; }
                            Type vt = ga[1];
                            bool vtDict = typeof(System.Collections.IDictionary).IsAssignableFrom(vt);
                            bool vtList = typeof(System.Collections.IList).IsAssignableFrom(vt);
                            if (ki >= keyAttempts[ka].Length) { shape = false; break; }
                            object k = Convert.ChangeType(keyAttempts[ka][ki++], ga[0]);
                            System.Collections.IDictionary cd = (System.Collections.IDictionary)container;
                            if (vtDict)
                            {
                                object inner;
                                if (!cd.Contains(k)) { inner = Activator.CreateInstance(vt); cd.Add(k, inner); madeCd.Add(cd); madeKey.Add(k); }
                                else inner = cd[k];
                                container = inner;
                                continue;
                            }
                            if (vtList)
                            {
                                object l2;
                                if (!cd.Contains(k)) { l2 = Activator.CreateInstance(vt); cd.Add(k, l2); madeCd.Add(cd); madeKey.Add(k); }
                                else l2 = cd[k];
                                System.Collections.IList lil = (System.Collections.IList)l2;
                                lil.Add(row);
                                touched.Add(lil);
                                added = true;
                                break;
                            }
                            if (cd.Contains(k)) { shape = false; break; }
                            cd.Add(k, row); madeCd.Add(cd); madeKey.Add(k);
                            added = true;
                            break;
                        }
                        if (added && !verify())
                        {
                            MelonLogger.Msg("[YunLan] inject2 " + confProp + " walk attempt" + ka + " not verified -> rollback");
                            added = false;
                        }
                        else if (added) break;
                    }
                    catch (Exception we)
                    {
                        MelonLogger.Msg("[YunLan] inject2 " + confProp + " walk attempt" + ka + " FAIL " + we.GetType().Name + " " + we.Message);
                        added = false;
                    }
                    if (!added)
                    {
                        for (int ti = 0; ti < touched.Count; ti++)
                        {
                            try { touched[ti].Remove(row); } catch { }
                        }
                        for (int r = madeCd.Count - 1; r >= 0; r--)
                        {
                            try { madeCd[r].Remove(madeKey[r]); } catch { }
                        }
                    }
                }
            }
            if (!added)
            {
                // v7.7.2: the pool container is an Il2Cpp proxy Dictionary -
                // it implements neither IDictionary nor IList, so every managed
                // cast above silently no-ops (Latest-19: ADD FAILED x4 with
                // zero intermediate logs, pool rows=0). Insert through the
                // proxy's own ContainsKey/get_Item/Add and roll back on a
                // failed verify.
                List<object[]> madeN = new List<object[]>();
                try
                {
                    object leaf = NestedInsert(items, new int[] { vSkillType, vSkillID }, 0, row, madeN);
                    if (leaf != null && verify())
                    {
                        added = true;
                        MelonLogger.Msg("[YunLan] inject2 " + confProp + " added via proxy nested insert");
                    }
                    else if (leaf != null)
                    {
                        ProxyListRemove(leaf, row);
                        for (int r = madeN.Count - 1; r >= 0; r--) ProxyRemoveKey(madeN[r][0], madeN[r][1]);
                        MelonLogger.Msg("[YunLan] inject2 " + confProp + " proxy nested insert not verified -> rollback");
                    }
                    else MelonLogger.Msg("[YunLan] inject2 " + confProp + " proxy nested insert declined");
                }
                catch (Exception ne)
                {
                    MelonLogger.Msg("[YunLan] inject2 " + confProp + " proxy insert FAIL " + ne.GetType().Name + " " + ne.Message);
                }
            }
            if (!added && dict == null)
            {
                System.Collections.IList top = items as System.Collections.IList;
                if (top != null) { top.Add(row); added = true; }
                else
                {
                    // v7.6.2: Il2Cpp List<T> implements neither IList nor IDictionary -
                    // call its own Add(T) via reflection.
                    MethodInfo addM = null;
                    foreach (MethodInfo am in items.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance))
                    {
                        if (am.Name != "Add") continue;
                        ParameterInfo[] aps = am.GetParameters();
                        if (aps.Length == 1 && aps[0].ParameterType.IsAssignableFrom(row.GetType())) { addM = am; break; }
                    }
                    if (addM != null)
                    {
                        try { addM.Invoke(items, new object[] { row }); added = true; MelonLogger.Msg("[YunLan] inject2 " + confProp + " added via Add()"); }
                        catch (Exception ae) { MelonLogger.Msg("[YunLan] inject2 " + confProp + " Add FAIL " + ae.GetType().Name + " " + ae.Message); }
                    }
                }
            }
            if (!added)
            {
                MelonLogger.Msg("[YunLan] inject2 " + confProp + ": ADD FAILED (shape above)");
                SkillProbe("inject2 " + confProp + " ADD FAILED");
                return;
            }
            if (!verify())
            {
                // v7.6.2: id-based verify failed - roll the row back so a dead
                // container never counts as injected.
                try
                {
                    MethodInfo rm = items.GetType().GetMethod("Remove", new Type[] { row.GetType() });
                    if (rm != null) rm.Invoke(items, new object[] { row });
                }
                catch { }
                MelonLogger.Msg("[YunLan] inject2 " + confProp + " added but id-verify miss -> rollback / ADD FAILED");
                SkillProbe("inject2 " + confProp + " verify miss");
                return;
            }
            MelonLogger.Msg("[YunLan] inject2 " + confProp + " " + itemTypeName + " OK (" + bp.Length + " ctor fields)");
            SkillProbe("inject2 " + confProp + " OK");
        }
        catch (Exception e)
        {
            Exception ie = e.InnerException != null ? e.InnerException : e;
            MelonLogger.Msg("[YunLan] inject2 " + confProp + " EX " + ie.GetType().Name + " " + ie.Message);
            SkillProbe("inject2 " + confProp + " EX " + ie.GetType().Name + " " + ie.Message);
        }
    }

    /// <summary>v7.6.2: locate a row by id across list / dict / nested
    /// (skillType -> skillID -> list) item shapes. Dicts are walked via their
    /// Values property, everything else via EnumerateKeys (reflection
    /// GetEnumerator also works on Il2Cpp lists).</summary>
    // ------------------------------------------------------------------
    // v7.7.2: Il2Cpp proxy collection helpers. The prefix pool container is
    // an Il2Cpp Dictionary<Int32, Dictionary<Int32, List<row>>>: it implements
    // neither System.Collections.IDictionary nor IList, so the managed-cast
    // walk in InjectRowToItems no-ops on it. These helpers call the proxy's
    // own methods by reflection (int keys are System.Int32 on both sides).

    private static MethodInfo ProxyMethod(Type t, string name, Type[] ps)
    {
        try { return t.GetMethod(name, BindingFlags.Public | BindingFlags.Instance, null, ps, null); }
        catch { return null; }
    }

    private static bool ProxyContains(object d, object k)
    {
        try
        {
            MethodInfo m = ProxyMethod(d.GetType(), "ContainsKey", new Type[] { k.GetType() });
            if (m == null) m = ProxyMethod(d.GetType(), "Contains", new Type[] { k.GetType() });
            if (m == null) return false;
            object r = m.Invoke(d, new object[] { k });
            return r is bool && (bool)r;
        }
        catch { return false; }
    }

    private static object ProxyGet(object d, object k)
    {
        try
        {
            MethodInfo m = ProxyMethod(d.GetType(), "get_Item", new Type[] { k.GetType() });
            if (m == null) return null;
            return m.Invoke(d, new object[] { k });
        }
        catch { return null; }
    }

    private static bool ProxyPut(object d, object k, object v)
    {
        try
        {
            MethodInfo m = ProxyMethod(d.GetType(), "Add", new Type[] { k.GetType(), v.GetType() });
            if (m == null) m = ProxyMethod(d.GetType(), "set_Item", new Type[] { k.GetType(), v.GetType() });
            if (m == null) return false;
            m.Invoke(d, new object[] { k, v });
            return true;
        }
        catch (Exception pe)
        {
            MelonLogger.Msg("[YunLan] nested put FAIL " + pe.GetType().Name + " " + pe.Message);
            return false;
        }
    }

    private static bool ProxyRemoveKey(object d, object k)
    {
        try
        {
            MethodInfo m = ProxyMethod(d.GetType(), "Remove", new Type[] { k.GetType() });
            if (m == null) return false;
            object r = m.Invoke(d, new object[] { k });
            return !(r is bool) || (bool)r;
        }
        catch { return false; }
    }

    private static bool ProxyListAdd(object list, object item)
    {
        try
        {
            foreach (MethodInfo am in list.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance))
            {
                if (am.Name != "Add") continue;
                ParameterInfo[] aps = am.GetParameters();
                if (aps.Length == 1 && aps[0].ParameterType.IsAssignableFrom(item.GetType()))
                {
                    am.Invoke(list, new object[] { item });
                    return true;
                }
            }
        }
        catch (Exception le) { MelonLogger.Msg("[YunLan] nested list add FAIL " + le.GetType().Name + " " + le.Message); }
        return false;
    }

    private static bool ProxyListRemove(object list, object item)
    {
        try
        {
            foreach (MethodInfo am in list.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance))
            {
                if (am.Name != "Remove") continue;
                ParameterInfo[] aps = am.GetParameters();
                if (aps.Length == 1 && aps[0].ParameterType.IsAssignableFrom(item.GetType()))
                {
                    am.Invoke(list, new object[] { item });
                    return true;
                }
            }
        }
        catch { }
        return false;
    }

    /// <summary>Insert row at container[keys[0]][keys[1]]...[list]. Missing
    /// dict levels are created and recorded for rollback. Returns the leaf
    /// list on success, null otherwise.</summary>
    private static object NestedInsert(object container, int[] keys, int ki, object row, List<object[]> created)
    {
        if (container == null || ki >= keys.Length) return null;
        Type[] ga = container.GetType().GetGenericArguments();
        if (ga.Length < 2) return null;
        Type kt = ga[0];
        Type vt = ga[1];
        object key = Convert.ChangeType(keys[ki], kt);
        bool vtIsDict = false;
        bool vtIsList = false;
        foreach (MethodInfo mm in vt.GetMethods(BindingFlags.Public | BindingFlags.Instance))
        {
            if (mm.Name != "Add") continue;
            int pc = mm.GetParameters().Length;
            if (pc == 2) vtIsDict = true;
            if (pc == 1) vtIsList = true;
        }
        object child = ProxyContains(container, key) ? ProxyGet(container, key) : null;
        if (vtIsDict)
        {
            if (ki + 1 >= keys.Length) return null;
            if (child == null)
            {
                child = Activator.CreateInstance(vt);
                if (!ProxyPut(container, key, child)) return null;
                created.Add(new object[] { container, key });
            }
            return NestedInsert(child, keys, ki + 1, row, created);
        }
        if (vtIsList)
        {
            if (child == null)
            {
                child = Activator.CreateInstance(vt);
                if (!ProxyPut(container, key, child)) return null;
                created.Add(new object[] { container, key });
            }
            if (ProxyListAdd(child, row)) return child;
            return null;
        }
        return null;
    }

    private object FindRowById(object container, int id, int depth)
    {
        if (container == null || depth > 6) return null;
        try
        {
            FieldInfo fid = container.GetType().GetField("id", BindingFlags.Public | BindingFlags.Instance);
            if (fid != null) return AsIntMember(container, "id") == id ? container : null;
        }
        catch { }
        object seq = null;
        try
        {
            PropertyInfo vp = container.GetType().GetProperty("Values", BindingFlags.Public | BindingFlags.Instance);
            if (vp != null) seq = vp.GetValue(container, null);
        }
        catch { }
        if (seq == null) seq = container;
        foreach (object e in EnumerateKeys(seq))
        {
            object r = FindRowById(e, id, depth + 1);
            if (r != null) return r;
        }
        return null;
    }

    /// <summary>v7.6.2: end-to-end pool probe at load time - draws with the
    /// same args PrefixAutoDraw uses so an inject failure is visible in the
    /// boot log instead of only when the realize window opens.</summary>
    private void PrefixPoolProbe()
    {
        try
        {
            object table = ConfGetTable("battleSkillPrefixValue");
            if (table == null) { MelonLogger.Msg("[YunLan] prefix pool probe: table missing"); return; }
            MethodInfo rp = null;
            foreach (MethodInfo m in table.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance))
            {
                if (m.Name != "RandomPrefixs") continue;
                if (m.GetParameters().Length == 5) { rp = m; break; }
            }
            if (rp == null) { MelonLogger.Msg("[YunLan] prefix pool probe: RandomPrefixs missing"); return; }
            Type sdt = FindType("RandomSeedData");
            if (sdt == null) { MelonLogger.Msg("[YunLan] prefix pool probe: RandomSeedData missing"); return; }
            object seedObj = Activator.CreateInstance(sdt);
            SetMemberDeep(seedObj, "seed", Environment.TickCount & 0x7fffffff);
            object rolled = rp.Invoke(table, new object[] { 1, RealizeSid, 1, 1, seedObj });
            int n = 0;
            string ids = "";
            if (rolled != null)
            {
                foreach (object row in EnumerateKeys(rolled))
                {
                    n++;
                    if (ids.Length < 60) ids = ids + "," + AsIntMember(row, "id");
                }
            }
            MelonLogger.Msg("[YunLan] prefix pool probe: rows=" + n + (ids.Length > 0 ? " ids=" + ids.Substring(1) : ""));
        }
        catch (Exception e)
        {
            Exception ie = e.InnerException != null ? e.InnerException : e;
            MelonLogger.Msg("[YunLan] prefix pool probe EX " + ie.GetType().Name + " " + ie.Message);
        }
    }

    /// <summary>Log the first rows of a conf table (pool semantics probe).</summary>
    private void ConfSampleLog(string prop, int max)
    {
        try
        {
            object table = ConfGetTable(prop);
            if (table == null) { MelonLogger.Msg("[YunLan] confSample " + prop + ": table missing"); return; }
            object items = GetMemberDeep(table, "items");
            if (items == null) { MelonLogger.Msg("[YunLan] confSample " + prop + ": items missing"); return; }
            int n = 0;
            System.Collections.IDictionary dict = items as System.Collections.IDictionary;
            System.Collections.IEnumerable enumr = dict != null ? dict.Values : (items as System.Collections.IEnumerable);
            if (enumr == null) { MelonLogger.Msg("[YunLan] confSample " + prop + ": not enumerable"); return; }
            foreach (object row in enumr)
            {
                if (n >= max) break;
                n++;
                StringBuilder sb = new StringBuilder();
                sb.Append("[YunLan] confSample ").Append(prop).Append("#").Append(n).Append(":");
                foreach (FieldInfo f in row.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (sb.Length > 760) break;
                    object v = null;
                    try { v = f.GetValue(row); } catch { }
                    sb.Append(" ").Append(f.Name).Append("=").Append(v == null ? "null" : v.ToString());
                }
                MelonLogger.Msg(sb.ToString());
            }
            MelonLogger.Msg("[YunLan] confSample " + prop + ": rows=" + n);
        }
        catch (Exception e)
        {
            MelonLogger.Msg("[YunLan] confSample " + prop + " EX " + e.GetType().Name + " " + e.Message);
        }
    }

    /// <summary>Membership test for tables without GetItem(int).</summary>
    private void ConfHasIdLog(string prop, int id)
    {
        try
        {
            object table = ConfGetTable(prop);
            if (table == null) { MelonLogger.Msg("[YunLan] confHasId " + prop + ": table missing"); return; }
            object items = GetMemberDeep(table, "items");
            if (items == null) { MelonLogger.Msg("[YunLan] confHasId " + prop + ": items missing"); return; }
            bool found = false;
            System.Collections.IDictionary dict = items as System.Collections.IDictionary;
            if (dict != null)
            {
                Type[] ga = items.GetType().GetGenericArguments();
                object key = ga.Length > 0 ? Convert.ChangeType(id, ga[0]) : (object)id;
                found = dict.Contains(key);
            }
            else
            {
                foreach (object row in EnumerateKeys(items))
                {
                    if (row == null) continue;
                    object eid = GetMemberDeep(row, "id");
                    if (eid != null && AsIntMember(row, "id") == id) { found = true; break; }
                }
            }
            MelonLogger.Msg("[YunLan] confHasId " + prop + "[" + id + "]=" + found);
        }
        catch (Exception e)
        {
            MelonLogger.Msg("[YunLan] confHasId " + prop + " EX " + e.GetType().Name + " " + e.Message);
        }
    }

    private static object ConfGetTable(string prop)
    {
        try
        {
            Type gT = FindType("g");
            object conf = gT != null ? StaticProp(gT, "conf") : null;
            if (conf == null) return null;
            foreach (PropertyInfo p in conf.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (p.GetIndexParameters().Length > 0 || !p.CanRead) continue;
                if (!string.Equals(p.Name, prop, StringComparison.OrdinalIgnoreCase)) continue;
                try { return p.GetValue(conf, null); } catch { return null; }
            }
        }
        catch { }
        return null;
    }

    private static object ConfGetItem(string prop, int id)
    {
        try
        {
            object table = ConfGetTable(prop);
            if (table == null) return null;
            foreach (MethodInfo mm in table.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance))
            {
                if (mm.Name != "GetItem") continue;
                ParameterInfo[] ps = mm.GetParameters();
                if (ps.Length == 1 && ps[0].ParameterType == typeof(int))
                    return mm.Invoke(table, new object[] { id });
            }
        }
        catch (Exception e)
        {
            MelonLogger.Msg("[YunLan] ConfGetItem " + prop + "[" + id + "] EX " + e.GetType().Name + " " + e.Message);
        }
        return null;
    }

    /// <summary>GetMember that walks base types (UI widget fields live on the
    /// generated Base class).</summary>
    private static object GetMemberDeep(object target, string name)
    {
        if (target == null) return null;
        const BindingFlags F = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        Type t = target.GetType();
        while (t != null)
        {
            try
            {
                FieldInfo fi = t.GetField(name, F | BindingFlags.DeclaredOnly);
                if (fi != null) return fi.GetValue(target);
                PropertyInfo pi = t.GetProperty(name, F | BindingFlags.DeclaredOnly);
                if (pi != null) return pi.GetValue(target, null);
            }
            catch { }
            t = t.BaseType;
        }
        return null;
    }

    private static void SetMemberDeep(object target, string name, object value)
    {
        if (target == null) return;
        const BindingFlags F = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        Type t = target.GetType();
        while (t != null)
        {
            try
            {
                FieldInfo fi = t.GetField(name, F | BindingFlags.DeclaredOnly);
                if (fi != null)
                {
                    object cv = value;
                    if (value != null && fi.FieldType != value.GetType()) cv = Convert.ChangeType(value, fi.FieldType);
                    fi.SetValue(target, cv);
                    return;
                }
                PropertyInfo pi = t.GetProperty(name, F | BindingFlags.DeclaredOnly);
                if (pi != null && pi.CanWrite)
                {
                    object cv = value;
                    if (value != null && pi.PropertyType != value.GetType()) cv = Convert.ChangeType(value, pi.PropertyType);
                    pi.SetValue(target, cv, null);
                    return;
                }
            }
            catch (Exception e)
            {
                MelonLogger.Msg("[YunLan] SetMemberDeep " + name + " EX " + e.GetType().Name + " " + e.Message);
                return;
            }
            t = t.BaseType;
        }
        MelonLogger.Msg("[YunLan] SetMemberDeep " + name + " not found on " + target.GetType().Name);
    }

    private static int AsIntMember(object target, string name)
    {
        object v = GetMemberDeep(target, name);
        if (v == null) return 0;
        try { return Convert.ToInt32(v); } catch { return 0; }
    }

    private static int CountPrefixes(object md)
    {
        try
        {
            if (md == null) return -1;
            object list = CallNoArg(md, "GetPrefixs");
            if (list == null) return -1;
            int n = 0;
            foreach (object x in EnumerateKeys(list)) n++;
            return n;
        }
        catch { return -1; }
    }

    private static int CountFragments(object pd)
    {
        try
        {
            if (pd == null) return 0;
            MethodInfo gep = null;
            foreach (MethodInfo am in pd.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance))
            {
                if (am.Name != "GetEquipProps") continue;
                ParameterInfo[] aps = am.GetParameters();
                if (aps.Length == 2 && aps[0].ParameterType == typeof(bool) && aps[1].ParameterType == typeof(bool)) { gep = am; break; }
            }
            if (gep == null) return 0;
            object lst = gep.Invoke(pd, new object[] { true, false });
            int total = 0;
            foreach (object p in EnumerateKeys(lst))
            {
                if (p == null) continue;
                if (AsIntMember(p, "propsID") != FragId) continue;
                total += AsIntMember(p, "propsCount");
            }
            return total;
        }
        catch { return 0; }
    }

    private static string DescribeType(Type t)
    {
        try
        {
            if (t == null) return "null";
            if (t.IsGenericType)
            {
                Type[] gas = t.GetGenericArguments();
                System.Text.StringBuilder dsb = new System.Text.StringBuilder(t.Name);
                dsb.Append('<');
                for (int i = 0; i < gas.Length; i++)
                {
                    if (i > 0) dsb.Append(',');
                    dsb.Append(DescribeType(gas[i]));
                }
                dsb.Append('>');
                return dsb.ToString();
            }
            return t.Name;
        }
        catch { return t.Name; }
    }

    /// <summary>v7.5.5: inject one battle-conf row at RUNTIME (cache whitelist
    /// is closed, ModData* only). pairs = "field=value" matched to ctor param
    /// names and coerced to the parameter type. Skips if the row is already
    /// present. This is the actual "edit the game data" step.</summary>
    private void InjectBattleRow(string confProp, string itemTypeName, int sid, string[] pairs)
    {
        try
        {
            Type gT = FindType("g");
            object conf = gT != null ? StaticProp(gT, "conf") : null;
            if (conf == null) { MelonLogger.Msg("[YunLan] inject " + confProp + ": g.conf null"); return; }
            object table = null;
            foreach (PropertyInfo p in conf.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (p.GetIndexParameters().Length > 0 || !p.CanRead) continue;
                if (!string.Equals(p.Name, confProp, StringComparison.OrdinalIgnoreCase)) continue;
                try { table = p.GetValue(conf, null); } catch { }
                break;
            }
            if (table == null) { MelonLogger.Msg("[YunLan] inject " + confProp + ": table missing"); return; }
            foreach (MethodInfo gm in table.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance))
            {
                if (gm.Name != "GetItem") continue;
                ParameterInfo[] ps = gm.GetParameters();
                if (ps.Length == 1 && ps[0].ParameterType == typeof(int))
                {
                    object ex = gm.Invoke(table, new object[] { sid });
                    if (ex != null) { MelonLogger.Msg("[YunLan] inject " + confProp + ": already present, skip"); return; }
                    break;
                }
            }
            Type it = FindType(itemTypeName);
            if (it == null) { MelonLogger.Msg("[YunLan] inject " + confProp + ": type " + itemTypeName + " not found"); return; }
            Dictionary<string, string> vals = new Dictionary<string, string>();
            foreach (string pr in pairs)
            {
                int eq = pr.IndexOf('=');
                if (eq > 0) vals[pr.Substring(0, eq)] = pr.Substring(eq + 1);
            }
            // Pass 1: ctor whose params ALL have values. Pass 2: the param
            // ctor with most params (missing ones get defaults) - the game's
            // interop ctor can carry params our reference dll never showed
            // (battleSkillBase has className, battleSkillAttack sounds is an
            // Il2CppStringArray). v7.5.5: both failure modes hit in test.
            ConstructorInfo best = null;
            bool bestFull = false;
            foreach (ConstructorInfo ci in it.GetConstructors(BindingFlags.Public | BindingFlags.Instance))
            {
                ParameterInfo[] ps = ci.GetParameters();
                if (ps.Length < 5) continue;
                bool all = true;
                foreach (ParameterInfo pp in ps)
                    if (pp.Name == null || !vals.ContainsKey(pp.Name)) { all = false; break; }
                if (all)
                {
                    if (best == null || !bestFull || ps.Length > best.GetParameters().Length) { best = ci; bestFull = true; }
                }
                else if (!bestFull && (best == null || ps.Length > best.GetParameters().Length))
                {
                    best = ci;
                }
            }
            if (best == null) { MelonLogger.Msg("[YunLan] inject " + confProp + ": no param ctor found"); return; }
            ParameterInfo[] bp = best.GetParameters();
            object[] args = new object[bp.Length];
            for (int i = 0; i < bp.Length; i++)
            {
                string v = null;
                bool have = bp[i].Name != null && vals.TryGetValue(bp[i].Name, out v);
                if (!have)
                {
                    MelonLogger.Msg("[YunLan] inject " + confProp + ": param " + bp[i].Name + " not in data -> default");
                    v = "0";
                }
                args[i] = CoerceArg(confProp, bp[i].Name, v, bp[i].ParameterType);
            }
            object row = best.Invoke(args);
            try { FieldInfo fm = it.GetField("isModExtend"); if (fm != null) fm.SetValue(row, true); } catch { }
            // v7.6.0: mirror ctor pairs onto public fields/properties the ctor
            // did not carry (id frequently lives only as a field).
            foreach (KeyValuePair<string, string> kv in vals)
            {
                try
                {
                    FieldInfo fi2 = it.GetField(kv.Key, BindingFlags.Public | BindingFlags.Instance);
                    if (fi2 != null) { fi2.SetValue(row, CoerceArg(confProp, kv.Key, kv.Value, fi2.FieldType)); continue; }
                    PropertyInfo ppi = it.GetProperty(kv.Key, BindingFlags.Public | BindingFlags.Instance);
                    if (ppi != null && ppi.CanWrite) ppi.SetValue(row, CoerceArg(confProp, kv.Key, kv.Value, ppi.PropertyType), null);
                }
                catch { }
            }
            MethodInfo add = null;
            foreach (MethodInfo am in table.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance))
            {
                if (am.Name != "AddItem") continue;
                ParameterInfo[] aps = am.GetParameters();
                if (aps.Length == 1 && aps[0].ParameterType.IsInstanceOfType(row)) { add = am; break; }
            }
            if (add == null) { MelonLogger.Msg("[YunLan] inject " + confProp + ": AddItem not found"); return; }
            add.Invoke(table, new object[] { row });
            MelonLogger.Msg("[YunLan] inject " + confProp + " " + itemTypeName + " OK (" + bp.Length + " fields)");
            SkillProbe("inject " + confProp + " OK");
        }
        catch (Exception e)
        {
            Exception ie = e.InnerException != null ? e.InnerException : e;
            MelonLogger.Msg("[YunLan] inject " + confProp + " EX " + ie.GetType().Name + " " + ie.Message);
            SkillProbe("inject " + confProp + " EX " + ie.GetType().Name + " " + ie.Message);
        }
    }

    /// <summary>v7.5.5: coerce a config string to a ctor param type -
    /// strings pass through, numerics parse, Il2CppStringArray is built via
    /// reflection (native 'sounds' field; value "0" = empty), anything else
    /// falls back to ChangeType then to the raw string.</summary>
    private object CoerceArg(string confProp, string field, string v, Type pt)
    {
        try
        {
            if (pt == typeof(string)) return v;
            if (pt == typeof(int)) return int.Parse(v);
            if (pt == typeof(long)) return long.Parse(v);
            if (pt == typeof(bool)) return v == "1" || string.Equals(v, "true", StringComparison.OrdinalIgnoreCase);
            if (pt.IsEnum) return Enum.Parse(pt, v, true);
            if (pt.IsGenericType && pt.Name.StartsWith("Il2CppStructArray"))
            {
                Type et = pt.GetGenericArguments()[0];
                string raw2 = v == null ? "" : v;
                string[] se = raw2.Split(new char[] { ',', '|', ' ' }, StringSplitOptions.RemoveEmptyEntries);
                Array ma = Array.CreateInstance(et, se.Length);
                for (int i = 0; i < se.Length; i++) ma.SetValue(Convert.ChangeType(se[i].Trim(), et), i);
                foreach (ConstructorInfo cc in pt.GetConstructors(BindingFlags.Public | BindingFlags.Instance))
                {
                    ParameterInfo[] cps = cc.GetParameters();
                    if (cps.Length == 1 && cps[0].ParameterType == ma.GetType()) return cc.Invoke(new object[] { ma });
                }
                MethodInfo opi = pt.GetMethod("op_Implicit", BindingFlags.Public | BindingFlags.Static, null, new Type[] { ma.GetType() }, null);
                if (opi != null) return opi.Invoke(null, new object[] { ma });
                throw new InvalidOperationException("Il2CppStructArray ctor/op missing for " + et.Name);
            }
            if (pt.IsArray || pt.Name.IndexOf("StringArray") >= 0)
            {
                string[] elems = (v == null || v == "0" || v == "") ? new string[0] : v.Split('|');
                object arr = Activator.CreateInstance(pt, new object[] { elems.Length });
                MethodInfo set = null;
                foreach (MethodInfo sm in pt.GetMethods(BindingFlags.Public | BindingFlags.Instance))
                    if (sm.Name == "set_Item" && sm.GetParameters().Length == 2) { set = sm; break; }
                if (set != null)
                    for (int i = 0; i < elems.Length; i++) set.Invoke(arr, new object[] { i, elems[i] });
                return arr;
            }
            return Convert.ChangeType(v, pt);
        }
        catch (Exception e)
        {
            MelonLogger.Msg("[YunLan] inject " + confProp + "." + field + " coerce fallback: " + e.GetType().Name);
            try { return Convert.ChangeType(v, pt); } catch { return v; }
        }
    }

    /// <summary>v7.5.5: verify the four injected BattleSkillValue rows and
    /// probe the table's key query (desc '&amp;id_field&amp;' tokens resolve
    /// through this table). Logs row count plus any (string)-key method hit.</summary>
    private void ValueProbe(string tag)
    {
        try
        {
            Type gT = FindType("g");
            object conf = gT != null ? StaticProp(gT, "conf") : null;
            object table = conf != null ? GetMember(conf, null, "battleSkillValue") : null;
            if (table == null) { MelonLogger.Msg("[YunLan] valueProbe " + tag + ": battleSkillValue missing"); return; }
            int found = 0;
            MethodInfo getItem = null;
            foreach (MethodInfo gm in table.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance))
            {
                if (gm.Name != "GetItem") continue;
                ParameterInfo[] ps = gm.GetParameters();
                if (ps.Length == 1 && ps[0].ParameterType == typeof(int)) { getItem = gm; break; }
            }
            foreach (int rid in new int[] { 973000111, 973000112, 973000113, 973000114 })
            {
                try { if (getItem != null && getItem.Invoke(table, new object[] { rid }) != null) found++; } catch { }
            }
            MelonLogger.Msg("[YunLan] valueProbe " + tag + ": rows " + found + "/4");
            foreach (MethodInfo m in table.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance))
            {
                ParameterInfo[] ps = m.GetParameters();
                if (ps.Length < 1 || ps.Length > 2 || ps[0].ParameterType != typeof(string)) continue;
                if (!m.Name.StartsWith("Get") && !m.Name.StartsWith("Find") && !m.Name.StartsWith("Query")) continue;
                try
                {
                    object r = ps.Length == 1 ? m.Invoke(table, new object[] { "&973000101_dmg" })
                                              : m.Invoke(table, new object[] { "&973000101_dmg", 1 });
                    MelonLogger.Msg("[YunLan] valueProbe " + tag + ": " + m.Name + " -> " + (r == null ? "null" : r.ToString()));
                }
                catch { }
            }
            SkillProbe("valueProbe " + tag + " rows=" + found + "/4");
        }
        catch (Exception e)
        {
            MelonLogger.Msg("[YunLan] valueProbe " + tag + " EX " + e.GetType().Name + " " + e.Message);
        }
    }

    /// <summary>v7.5.5: learned-martial slots (unitData.allActionMartial)
    /// - count + first keys, so we can see the book landing in the
    /// martial panel (wuji/lingji) state.</summary>
    private void DumpActionMartials(string tag)
    {
        try
        {
            Type gT = FindType("g");
            object world = gT != null ? StaticProp(gT, "world") : null;
            object unit = world != null ? GetMember(world, null, "playerUnit") : null;
            object udata = unit != null ? GetMember(unit, null, "data") : null;
            object ud = udata != null ? GetMember(udata, null, "unitData") : null;
            object dict = ud != null ? GetMember(ud, null, "allActionMartial") : null;
            if (dict == null)
            {
                MelonLogger.Msg("[YunLan] actionMartials " + tag + " : allActionMartial missing");
                SkillProbe("actionMartials " + tag + " missing");
                return;
            }
            int c = -1;
            try { object cv = GetMember(dict, null, "Count"); if (cv != null) c = Convert.ToInt32(cv); } catch { }
            MelonLogger.Msg("[YunLan] actionMartials " + tag + " count=" + c);
            SkillProbe("actionMartials " + tag + " count=" + c);
            int i = 0;
            foreach (object key in EnumerateKeys(dict))
            {
                if (i >= 8) break;
                i++;
                MelonLogger.Msg("[YunLan] actionMartial#" + i + " key=" + (key == null ? "null" : key.ToString()));
            }
        }
        catch (Exception e) { MelonLogger.Msg("[YunLan] actionMartials EX " + e.GetType().Name + " " + e.Message); }
    }

    /// <summary>v7.5.5: does conf.&lt;prop&gt; hold a row for id? (GetItem(int)
    /// with a string fallback - battle tables must contain our skill973000101.)</summary>
    private void ConfRowLog(string prop, int id)
    {
        try
        {
            Type gT = FindType("g");
            object conf = gT != null ? StaticProp(gT, "conf") : null;
            if (conf == null) { MelonLogger.Msg("[YunLan] conf." + prop + " : g.conf null"); return; }
            object table = null;
            foreach (PropertyInfo p in conf.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (p.GetIndexParameters().Length > 0 || !p.CanRead) continue;
                if (!string.Equals(p.Name, prop, StringComparison.OrdinalIgnoreCase)) continue;
                try { table = p.GetValue(conf, null); } catch { }
                break;
            }
            if (table == null) { MelonLogger.Msg("[YunLan] conf." + prop + " : table missing"); return; }
            MethodInfo get = null;
            foreach (MethodInfo mm in table.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance))
            {
                if (mm.Name != "GetItem") continue;
                ParameterInfo[] ps = mm.GetParameters();
                if (ps.Length == 1 && ps[0].ParameterType == typeof(int)) { get = mm; break; }
            }
            if (get != null)
            {
                object row = get.Invoke(table, new object[] { id });
                MelonLogger.Msg("[YunLan] conf." + prop + "[" + id + "] " + (row == null ? "null" : "OK " + row.GetType().Name));
                return;
            }
            foreach (MethodInfo mm in table.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance))
            {
                if (mm.Name != "GetItem") continue;
                ParameterInfo[] ps = mm.GetParameters();
                if (ps.Length == 1 && ps[0].ParameterType == typeof(string))
                {
                    object row = mm.Invoke(table, new object[] { id.ToString() });
                    MelonLogger.Msg("[YunLan] conf." + prop + "[" + id + "] " + (row == null ? "null" : "OK(string) " + row.GetType().Name));
                    return;
                }
            }
            MelonLogger.Msg("[YunLan] conf." + prop + " : GetItem not found");
        }
        catch (Exception e)
        {
            Exception ie = e.InnerException != null ? e.InnerException : e;
            MelonLogger.Msg("[YunLan] conf." + prop + " EX " + ie.GetType().Name + " " + ie.Message);
        }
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
                YunLanMod.WriteProbe("YunLan_GameChannel.txt", "v7.5.5 game channel Init OK (ModExportData)");
            }
            catch (System.Exception e)
            {
                YunLanMod.WriteProbe("YunLan_GameChannel.txt", "v7.5.5 game channel Init FAILED: " + e.GetType().Name + " " + e.Message);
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
                        YunLanMod.WriteProbe("YunLan_GameTick.txt", "v7.5.5 game OnUpdate called but core is NULL");
                    }
                    return;
                }
                gameUpd++;
                if (!YunLanMod.GameDriving)
                {
                    YunLanMod.GameDriving = true;
                    YunLanMod.WriteProbe("YunLan_GameTick.txt", "v7.5.5 game OnUpdate driving #" + gameUpd);
                }
                else if (gameUpd % 600 == 0)
                {
                    YunLanMod.WriteProbe("YunLan_GameTick.txt", "v7.5.5 game OnUpdate #" + gameUpd);
                }
                core.OnUpdate();
            }
            catch (System.Exception e)
            {
                YunLanMod.WriteProbe("YunLan_GameTick.txt", "v7.5.5 game OnUpdate threw " + e.GetType().Name + ": " + e.Message);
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
