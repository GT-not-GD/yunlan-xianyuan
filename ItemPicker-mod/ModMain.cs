using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using MelonLoader;

// ============================================================================
// ItemPicker v1.5.4 - standalone "all game items" browser tool mod.
//
// Load channel: ModExportData package ONLY (game list + checkbox). The game
// instantiates namespace ItemPicker / class ModMain (namespace == cache
// modNamespace, same convention as YunLan and MUSI) and calls
// Init() / OnUpdate() / Destroy().
//
// Design rules carried over from YunLan lessons:
//   - C#5 only (legacy csc v4.0.30319 fallback): no ?., no $"", no nameof,
//     every local initialized at declaration (CS0165 lesson).
//   - all game access via reflection; no compile-time game types.
//   - NO managed delegates at all: cell clicks are poll+rect hit-tests,
//     scroll/search use native ScrollRect/InputField (EventSystem handles
//     them internally), so the Il2Cpp Action minefield is never entered.
//   - every window build step in its own try/catch so one missing member
//     cannot poison the rest.
//   - source is pure ASCII: Chinese UI strings are literal \uXXXX escapes.
// ============================================================================
namespace ItemPicker
{
    public class ModMain
    {
        // ---------------- game channel contract ----------------
        public void Init()
        {
            inst = this;
            if (inited) return;
            inited = true;
            entryEnabled = true;
            Log("game channel Init OK (ModExportData, checkbox)");
            try
            {
                HookFrameTimer();
                InstallPanelPatch();
            }
            catch (Exception e)
            {
                Exception ie = e.InnerException != null ? e.InnerException : e;
                Log("entry EX " + ie.GetType().Name + " " + ie.Message);
            }
        }

        public void OnUpdate()
        {
            try
            {
                Tick();
            }
            catch (Exception e)
            {
                Exception ie = e.InnerException != null ? e.InnerException : e;
                Log("tick EX " + ie.GetType().Name + " " + ie.Message);
            }
        }

        public void Destroy()
        {
            try
            {
                open = false;
                if (canvasGo != null) UnityEngine.Object.Destroy(canvasGo);
                canvasGo = null;
                built = false;
                if (panelEntry != null) UnityEngine.Object.Destroy(panelEntry);
                panelEntry = null;
                panelEntryRt = null;
                entryEnabled = false;
                inited = false;
                tickLogged = false;
                inst = null;
                Log("destroyed");
            }
            catch
            {
            }
        }

        // ---------------- entry pill (in-game button, MUSI wardrobe style) ----------------
        
        private static void TickStatic()
        {
            ModMain m = inst;
            if (m != null) m.Tick();
        }

        private void HookFrameTimer()
        {
            try
            {
                if (frameHooked)
                {
                    Log("frame hook reuse (already registered)");
                    return;
                }
                Type gT = FindType("g");
                object timer = gT != null ? StaticProp(gT, "timer") : null;
                if (timer == null)
                {
                    Log("frame hook: g.timer missing");
                    return;
                }
                Type tm = timer.GetType();
                MethodInfo frame = null;
                foreach (MethodInfo m in tm.GetMethods(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (m.Name != "Frame") continue;
                    ParameterInfo[] ps0 = m.GetParameters();
                    if (ps0.Length >= 1 && ps0.Length <= 3 && IsDelegateType(ps0[0].ParameterType))
                    {
                        frame = m;
                        break;
                    }
                }
                if (frame == null)
                {
                    Log("frame hook: Frame(delegate) not found on " + tm.Name);
                    return;
                }
                ParameterInfo[] ps = frame.GetParameters();
                MethodInfo tickMi = typeof(ModMain).GetMethod("Tick", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                object del = null;
                string how = "";
                if (ps[0].ParameterType == typeof(System.Action))
                {
                    del = new System.Action(TickStatic);
                    how = "System.Action";
                }
                if (del == null)
                {
                    try
                    {
                        MethodInfo conv = ps[0].ParameterType.GetMethod("op_Implicit", BindingFlags.Public | BindingFlags.Static, null, new Type[] { typeof(System.Action) }, null);
                        if (conv != null)
                        {
                            del = conv.Invoke(null, new object[] { new System.Action(TickStatic) });
                            how = "op_Implicit";
                        }
                    }
                    catch (Exception ce) { Log("frame hook: conv EX " + ce.GetType().Name + " " + ce.Message); }
                }
                if (del == null && tickMi != null)
                {
                    try
                    {
                        del = Delegate.CreateDelegate(ps[0].ParameterType, this, tickMi);
                        how = "CreateDelegate";
                    }
                    catch (Exception ce) { Log("frame hook: cdeleg EX " + ce.GetType().Name + " " + ce.Message); }
                }
                if (del == null && tickMi != null)
                {
                    try
                    {
                        IntPtr fp = tickMi.MethodHandle.GetFunctionPointer();
                        del = Activator.CreateInstance(ps[0].ParameterType, new object[] { this, fp });
                        how = "ctor(obj,ptr)";
                    }
                    catch (Exception ce) { Log("frame hook: ctor EX " + ce.GetType().Name + " " + ce.Message); }
                }
                if (del == null)
                {
                    Log("frame hook: no delegate for " + ps[0].ParameterType.FullName);
                    return;
                }
                object[] args = new object[ps.Length];
                args[0] = del;
                for (int i = 1; i < ps.Length; i++)
                {
                    Type pt = ps[i].ParameterType;
                    if (pt == typeof(bool)) args[i] = true;
                    else if (pt == typeof(float)) args[i] = 1f;
                    else if (pt == typeof(double)) args[i] = 1.0;
                    else args[i] = 1;
                }
                frame.Invoke(timer, args);
                frameHooked = true;
                Log("frame hook OK via " + how + " -> " + tm.Name + ".Frame");
            }
            catch (Exception e)
            {
                Exception ie = e.InnerException != null ? e.InnerException : e;
                Log("frame hook EX " + ie.GetType().Name + " " + ie.Message);
            }
        }

        private static bool IsDelegateType(Type t)
        {
            if (t == null) return false;
            if (typeof(Delegate).IsAssignableFrom(t)) return true;
            string n = t.Name;
            return n.IndexOf("Action") >= 0 || n.IndexOf("Delegate") >= 0 || n.IndexOf("Func") >= 0;
        }

        
        
        
        
        
        
        private void ToggleOpen()
        {
            if (open) Close();
            else Open();
        }

        
        // ---------------- state ----------------
        private bool inited;
        private bool built;
        private bool open;
        private bool dataReady;
        private bool iconTried;
        private bool iconBroken;
        private int iconFails;
        private int grantCount;
        private string query = "";
        private int boundFirst = -1;
        private float boundY = -99999f;
        private Vector3 downPos;
        private float downTime;
        private bool tickLogged;
        private static GameObject panelEntry;
        private static RectTransform panelEntryRt;
        private static Font panelFont;
        private static Canvas panelCanvas;
        private static bool entryEnabled;
        private static string entryPlaceMode;
        private static int anchorRetry;
        private static float lastAnchorRetry;
        internal static ModMain inst;
        private int tickErrCount;
        private static bool frameHooked;

        private GameObject canvasGo;
        private GameObject panelGo;
        private RectTransform panelRt;
        private RectTransform bgRt;
        private RectTransform closeRt;
        private RectTransform viewportRt;
        private RectTransform contentRt;
        private InputField search;
        private Text countText;
        private Font uiFont;
        private MethodInfo iconMethod;
        private bool iconStatic;
        private object iconTarget;

        private readonly List<ItemRow> all = new List<ItemRow>();
        private readonly List<ItemRow> filtered = new List<ItemRow>();
        private readonly List<Cell> pool = new List<Cell>();
        private readonly Dictionary<Type, MethodInfo> listGetCache = new Dictionary<Type, MethodInfo>();

        private const int COLS = 6;
        private const int CELL_W = 132;
        private const int CELL_H = 150;
        private const int GAP = 6;
        private const int STEP = 156;
        private const int POOL_ROWS = 7;
        private const int POOL_N = COLS * POOL_ROWS;

        private class ItemRow
        {
            public int id;
            public string name;
            public string nameKey;
            public string icon;
            public int level;
            public int type;
        }

        private class Cell
        {
            public GameObject go;
            public RectTransform rt;
            public Text nameText;
            public Text idText;
            public Image icon;
            public int boundIdx = -2;
        }

        // ---------------- per-frame loop ----------------
        internal void Tick()
        {
            try
            {
                TickInner();
            }
            catch (Exception e)
            {
                tickErrCount++;
                if (tickErrCount <= 5 || tickErrCount % 300 == 0)
                {
                    Exception ie = e.InnerException != null ? e.InnerException : e;
                    Log("tick EX #" + tickErrCount + " " + ie.GetType().Name + " " + ie.Message);
                }
            }
        }

        private void TickInner()
        {
            if (!tickLogged)
            {
                tickLogged = true;
                Log("tick #1 (frame driver alive)");
            }
            if (!inited) return;
            if (panelEntry != null && entryPlaceMode != "equip" && Time.unscaledTime - lastAnchorRetry > 1f && anchorRetry < 120)
            {
                lastAnchorRetry = Time.unscaledTime;
                anchorRetry++;
                TryRelocateEquip();
            }
            if (Input.GetMouseButtonDown(0))
            {
                downPos = Input.mousePosition;
                downTime = Time.unscaledTime;
            }
            if (Input.GetMouseButtonUp(0))
            {
                Vector3 cur = Input.mousePosition;
                float dx = cur.x - downPos.x;
                float dy = cur.y - downPos.y;
                if (dx * dx + dy * dy < 225f && Time.unscaledTime - downTime < 0.5f)
                {
                    if (open)
                    {
                        HandleClick(cur);
                    }
                }
            }
            if (!open) return;

            if (search != null)
            {
                string t = search.text;
                if (t == null) t = "";
                if (!string.Equals(t, query))
                {
                    query = t;
                    Refilter();
                }
            }

            if (contentRt != null)
            {
                float y = contentRt.anchoredPosition.y;
                if (Mathf.Abs(y - boundY) > 0.5f) Rebind();
            }

        }

        private void Open()
        {
            try
            {
                if (!built) BuildWindow();
                if (canvasGo == null)
                {
                    Log("open failed: no canvas");
                    return;
                }
                if (!dataReady) LoadData();
                canvasGo.SetActive(true);
                open = true;
                Refilter();
                Log("open items=" + all.Count + " shown=" + filtered.Count);
            }
            catch (Exception e)
            {
                Exception ie = e.InnerException != null ? e.InnerException : e;
                Log("open EX " + ie.GetType().Name + " " + ie.Message);
            }
        }

        private void Close()
        {
            open = false;
            if (canvasGo != null) canvasGo.SetActive(false);
            Log("close");
        }

        // ---------------- window build ----------------
        private void BuildWindow()
        {
            built = true;
            try
            {
                uiFont = panelFont != null ? panelFont : PickFont();
            }
            catch
            {
                uiFont = null;
            }

            try
            {
                canvasGo = new GameObject("ItemPickerCanvas");
                UnityEngine.Object.DontDestroyOnLoad(canvasGo);
                Canvas cv = canvasGo.AddComponent<Canvas>();
                cv.renderMode = RenderMode.ScreenSpaceOverlay;
                cv.sortingOrder = 32010;
                CanvasScaler cs = canvasGo.AddComponent<CanvasScaler>();
                cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                cs.referenceResolution = new Vector2(1600f, 900f);
                cs.matchWidthOrHeight = 0.5f;
                canvasGo.AddComponent<GraphicRaycaster>();
            }
            catch (Exception e)
            {
                Log("build canvas EX " + e.GetType().Name + " " + e.Message);
                return;
            }

            try
            {
                GameObject bg = new GameObject("ItemPickerBg");
                bg.transform.SetParent(canvasGo.transform, false);
                bgRt = (RectTransform)bg.transform;
                bgRt.anchorMin = new Vector2(0f, 0f);
                bgRt.anchorMax = new Vector2(1f, 1f);
                bgRt.offsetMin = Vector2.zero;
                bgRt.offsetMax = Vector2.zero;
                Image bgi = bg.AddComponent<Image>();
                bgi.color = new Color(0f, 0f, 0f, 0.55f);
            }
            catch (Exception e)
            {
                Log("build bg EX " + e.GetType().Name + " " + e.Message);
            }

            try
            {
                GameObject p = new GameObject("ItemPickerPanel");
                p.transform.SetParent(canvasGo.transform, false);
                panelGo = p;
                panelRt = (RectTransform)p.transform;
                panelRt.anchorMin = new Vector2(0.5f, 0.5f);
                panelRt.anchorMax = new Vector2(0.5f, 0.5f);
                panelRt.pivot = new Vector2(0.5f, 0.5f);
                panelRt.sizeDelta = new Vector2(960f, 660f);
                panelRt.anchoredPosition = Vector2.zero;
                Image pi = p.AddComponent<Image>();
                pi.color = new Color(0.10f, 0.10f, 0.13f, 0.97f);
            }
            catch (Exception e)
            {
                Log("build panel EX " + e.GetType().Name + " " + e.Message);
                return;
            }

            try
            {
                GameObject t = new GameObject("ItemPickerTitle");
                t.transform.SetParent(panelGo.transform, false);
                Text tt = t.AddComponent<Text>();
                tt.text = TITLE;
                tt.fontSize = 30;
                tt.fontStyle = FontStyle.Bold;
                tt.color = new Color(0.95f, 0.95f, 1f, 1f);
                tt.alignment = TextAnchor.MiddleLeft;
                RectTransform trt = (RectTransform)t.transform;
                trt.anchorMin = new Vector2(0f, 1f);
                trt.anchorMax = new Vector2(0f, 1f);
                trt.pivot = new Vector2(0f, 1f);
                trt.anchoredPosition = new Vector2(24f, -14f);
                trt.sizeDelta = new Vector2(460f, 46f);
                if (uiFont != null) tt.font = uiFont;
            }
            catch (Exception e)
            {
                Log("build title EX " + e.GetType().Name + " " + e.Message);
            }

            try
            {
                GameObject c = new GameObject("ItemPickerClose");
                c.transform.SetParent(panelGo.transform, false);
                Text ct = c.AddComponent<Text>();
                ct.text = "X";
                ct.fontSize = 34;
                ct.color = new Color(0.9f, 0.6f, 0.6f, 1f);
                ct.alignment = TextAnchor.MiddleCenter;
                closeRt = (RectTransform)c.transform;
                closeRt.anchorMin = new Vector2(1f, 1f);
                closeRt.anchorMax = new Vector2(1f, 1f);
                closeRt.pivot = new Vector2(1f, 1f);
                closeRt.anchoredPosition = new Vector2(-16f, -12f);
                closeRt.sizeDelta = new Vector2(44f, 44f);
                if (uiFont != null) ct.font = uiFont;
            }
            catch (Exception e)
            {
                Log("build close EX " + e.GetType().Name + " " + e.Message);
            }

            try
            {
                GameObject s = new GameObject("ItemPickerSearch");
                s.transform.SetParent(panelGo.transform, false);
                Image si = s.AddComponent<Image>();
                si.color = new Color(0.06f, 0.06f, 0.09f, 1f);
                RectTransform srt = (RectTransform)s.transform;
                srt.anchorMin = new Vector2(1f, 1f);
                srt.anchorMax = new Vector2(1f, 1f);
                srt.pivot = new Vector2(1f, 1f);
                srt.anchoredPosition = new Vector2(-74f, -16f);
                srt.sizeDelta = new Vector2(300f, 40f);

                GameObject tg = new GameObject("Text");
                tg.transform.SetParent(s.transform, false);
                Text st = tg.AddComponent<Text>();
                st.fontSize = 20;
                st.color = Color.white;
                st.alignment = TextAnchor.MiddleLeft;
                st.supportRichText = false;
                RectTransform trt = (RectTransform)tg.transform;
                trt.anchorMin = new Vector2(0f, 0f);
                trt.anchorMax = new Vector2(1f, 1f);
                trt.offsetMin = new Vector2(12f, 6f);
                trt.offsetMax = new Vector2(-12f, -6f);
                if (uiFont != null) st.font = uiFont;

                GameObject pg = new GameObject("Placeholder");
                pg.transform.SetParent(s.transform, false);
                Text pt = pg.AddComponent<Text>();
                pt.text = SEARCH_PH;
                pt.fontSize = 20;
                pt.color = new Color(0.55f, 0.55f, 0.6f, 1f);
                pt.alignment = TextAnchor.MiddleLeft;
                pt.fontStyle = FontStyle.Italic;
                RectTransform prt = (RectTransform)pg.transform;
                prt.anchorMin = new Vector2(0f, 0f);
                prt.anchorMax = new Vector2(1f, 1f);
                prt.offsetMin = new Vector2(12f, 6f);
                prt.offsetMax = new Vector2(-12f, -6f);
                if (uiFont != null) pt.font = uiFont;

                search = s.AddComponent<InputField>();
                search.textComponent = st;
                search.placeholder = pt;
            }
            catch (Exception e)
            {
                Log("build search EX " + e.GetType().Name + " " + e.Message);
            }

            try
            {
                GameObject v = new GameObject("ItemPickerViewport");
                v.transform.SetParent(panelGo.transform, false);
                viewportRt = (RectTransform)v.transform;
                viewportRt.anchorMin = new Vector2(0f, 0f);
                viewportRt.anchorMax = new Vector2(1f, 1f);
                viewportRt.offsetMin = new Vector2(20f, 56f);
                viewportRt.offsetMax = new Vector2(-20f, -66f);
                Image vi = v.AddComponent<Image>();
                vi.color = new Color(0.07f, 0.07f, 0.10f, 1f);
                v.AddComponent<RectMask2D>();

                GameObject cg = new GameObject("ItemPickerContent");
                cg.transform.SetParent(v.transform, false);
                contentRt = (RectTransform)cg.transform;
                contentRt.anchorMin = new Vector2(0f, 1f);
                contentRt.anchorMax = new Vector2(1f, 1f);
                contentRt.pivot = new Vector2(0.5f, 1f);
                contentRt.anchoredPosition = Vector2.zero;
                contentRt.sizeDelta = new Vector2(0f, 100f);

                ScrollRect sr = v.AddComponent<ScrollRect>();
                sr.content = contentRt;
                sr.horizontal = false;
                sr.vertical = true;
                sr.movementType = ScrollRect.MovementType.Clamped;
                sr.inertia = true;
                sr.scrollSensitivity = 40f;
            }
            catch (Exception e)
            {
                Log("build viewport EX " + e.GetType().Name + " " + e.Message);
                return;
            }

            try
            {
                for (int i = 0; i < POOL_N; i++)
                {
                    Cell cell = BuildCell(i);
                    if (cell != null) pool.Add(cell);
                }
            }
            catch (Exception e)
            {
                Log("build cells EX " + e.GetType().Name + " " + e.Message);
            }

            try
            {
                GameObject f = new GameObject("ItemPickerCount");
                f.transform.SetParent(panelGo.transform, false);
                countText = f.AddComponent<Text>();
                countText.fontSize = 17;
                countText.color = new Color(0.75f, 0.78f, 0.85f, 1f);
                countText.alignment = TextAnchor.MiddleLeft;
                RectTransform frt = (RectTransform)f.transform;
                frt.anchorMin = new Vector2(0f, 0f);
                frt.anchorMax = new Vector2(0f, 0f);
                frt.pivot = new Vector2(0f, 0f);
                frt.anchoredPosition = new Vector2(24f, 16f);
                frt.sizeDelta = new Vector2(340f, 30f);
                if (uiFont != null) countText.font = uiFont;

                GameObject h = new GameObject("ItemPickerHint");
                h.transform.SetParent(panelGo.transform, false);
                Text ht = h.AddComponent<Text>();
                ht.text = HINT;
                ht.fontSize = 17;
                ht.color = new Color(0.62f, 0.66f, 0.75f, 1f);
                ht.alignment = TextAnchor.MiddleRight;
                RectTransform hrt = (RectTransform)h.transform;
                hrt.anchorMin = new Vector2(1f, 0f);
                hrt.anchorMax = new Vector2(1f, 0f);
                hrt.pivot = new Vector2(1f, 0f);
                hrt.anchoredPosition = new Vector2(-24f, 16f);
                hrt.sizeDelta = new Vector2(520f, 30f);
                if (uiFont != null) ht.font = uiFont;
            }
            catch (Exception e)
            {
                Log("build footer EX " + e.GetType().Name + " " + e.Message);
            }

            Log("window built pool=" + pool.Count + " font=" + (uiFont != null ? uiFont.name : "NULL"));
        }

        private Cell BuildCell(int i)
        {
            try
            {
                GameObject g = new GameObject("Cell" + i);
                g.transform.SetParent(contentRt, false);
                Image bg = g.AddComponent<Image>();
                bg.color = new Color(0.16f, 0.17f, 0.22f, 1f);
                bg.raycastTarget = false;
                Cell cell = new Cell();
                cell.go = g;
                cell.rt = (RectTransform)g.transform;
                int col = i % COLS;
                int row = i / COLS;
                cell.rt.anchorMin = new Vector2(0f, 1f);
                cell.rt.anchorMax = new Vector2(0f, 1f);
                cell.rt.pivot = new Vector2(0f, 1f);
                cell.rt.anchoredPosition = new Vector2(8f + col * (CELL_W + GAP), -(8f + row * STEP));
                cell.rt.sizeDelta = new Vector2(CELL_W, CELL_H);

                GameObject ig = new GameObject("Icon");
                ig.transform.SetParent(g.transform, false);
                cell.icon = ig.AddComponent<Image>();
                cell.icon.color = Color.white;
                cell.icon.enabled = false;
                cell.icon.raycastTarget = false;
                RectTransform irt = (RectTransform)ig.transform;
                irt.anchorMin = new Vector2(0f, 1f);
                irt.anchorMax = new Vector2(1f, 1f);
                irt.pivot = new Vector2(0.5f, 1f);
                irt.offsetMin = new Vector2(8f, -86f);
                irt.offsetMax = new Vector2(-8f, -8f);

                GameObject ng = new GameObject("Name");
                ng.transform.SetParent(g.transform, false);
                cell.nameText = ng.AddComponent<Text>();
                cell.nameText.fontSize = 15;
                cell.nameText.color = new Color(0.92f, 0.93f, 0.96f, 1f);
                cell.nameText.alignment = TextAnchor.UpperCenter;
                cell.nameText.horizontalOverflow = HorizontalWrapMode.Wrap;
                cell.nameText.verticalOverflow = VerticalWrapMode.Truncate;
                cell.nameText.raycastTarget = false;
                RectTransform nrt = (RectTransform)ng.transform;
                nrt.anchorMin = new Vector2(0f, 0f);
                nrt.anchorMax = new Vector2(1f, 0f);
                nrt.pivot = new Vector2(0.5f, 0f);
                nrt.offsetMin = new Vector2(4f, 6f);
                nrt.offsetMax = new Vector2(-4f, 52f);
                if (uiFont != null) cell.nameText.font = uiFont;

                GameObject dg = new GameObject("Id");
                dg.transform.SetParent(g.transform, false);
                cell.idText = dg.AddComponent<Text>();
                cell.idText.fontSize = 12;
                cell.idText.color = new Color(0.55f, 0.60f, 0.70f, 1f);
                cell.idText.alignment = TextAnchor.UpperRight;
                cell.idText.raycastTarget = false;
                RectTransform drt = (RectTransform)dg.transform;
                drt.anchorMin = new Vector2(1f, 1f);
                drt.anchorMax = new Vector2(1f, 1f);
                drt.pivot = new Vector2(1f, 1f);
                drt.anchoredPosition = new Vector2(-6f, -88f);
                drt.sizeDelta = new Vector2(70f, 18f);
                if (uiFont != null) cell.idText.font = uiFont;

                return cell;
            }
            catch (Exception e)
            {
                Log("cell " + i + " EX " + e.GetType().Name + " " + e.Message);
                return null;
            }
        }

        // ---------------- data ----------------
        private void LoadData()
        {
            int start = Environment.TickCount;
            try
            {
                Type gT = FindType("g");
                object conf = gT != null ? StaticProp(gT, "conf") : null;
                if (conf == null)
                {
                    Log("data: g.conf missing");
                    return;
                }
                object itemProps = GetMember(conf, null, "itemProps");
                object list = itemProps != null ? GetMember(itemProps, null, "_allConfList") : null;
                if (list == null)
                {
                    Log("data: itemProps._allConfList missing");
                    return;
                }
                Dictionary<string, string> names = BuildItemNameDict(conf);
                int count = ToInt(GetMember(list, null, "Count"));
                for (int i = 0; i < count; i++)
                {
                    object row = ListGet(list, i);
                    if (row == null) continue;
                    ItemRow r = new ItemRow();
                    r.id = ToInt(GetMember(row, null, "id"));
                    r.nameKey = AsString(GetMember(row, null, "name"));
                    r.icon = AsString(GetMember(row, null, "icon"));
                    r.level = ToInt(GetMember(row, null, "level"));
                    r.type = ToInt(GetMember(row, null, "type"));
                    string disp = null;
                    if (r.nameKey != null) names.TryGetValue(r.nameKey, out disp);
                    if (disp == null || disp.Length == 0) disp = r.nameKey;
                    if (disp == null) disp = "#" + r.id;
                    r.name = disp;
                    all.Add(r);
                }
                dataReady = true;
                Log("data loaded items=" + all.Count + " nameKeys=" + names.Count + " ms=" + (Environment.TickCount - start));
            }
            catch (Exception e)
            {
                Exception ie = e.InnerException != null ? e.InnerException : e;
                Log("data EX " + ie.GetType().Name + " " + ie.Message);
            }
        }

        private Dictionary<string, string> BuildItemNameDict(object conf)
        {
            Dictionary<string, string> d = new Dictionary<string, string>();
            try
            {
                object lt = GetMember(conf, null, "localText");
                object llist = lt != null ? GetMember(lt, null, "_allConfList") : null;
                if (llist == null)
                {
                    Log("names: localText._allConfList missing");
                    return d;
                }
                int c = ToInt(GetMember(llist, null, "Count"));
                for (int i = 0; i < c; i++)
                {
                    object row = ListGet(llist, i);
                    if (row == null) continue;
                    string key = AsString(GetMember(row, null, "key"));
                    if (key == null || !key.StartsWith("item_name")) continue;
                    string ch = AsString(GetMember(row, null, "ch"));
                    if (ch != null) d[key] = ch;
                }
            }
            catch (Exception e)
            {
                Log("names EX " + e.GetType().Name + " " + e.Message);
            }
            return d;
        }

        private void Refilter()
        {
            try
            {
                filtered.Clear();
                string q = query == null ? "" : query.Trim();
                if (q.Length == 0)
                {
                    for (int i = 0; i < all.Count; i++) filtered.Add(all[i]);
                }
                else
                {
                    for (int i = 0; i < all.Count; i++)
                    {
                        ItemRow r = all[i];
                        bool hit = r.id.ToString().IndexOf(q, StringComparison.Ordinal) >= 0;
                        if (!hit && r.name != null && r.name.IndexOf(q, StringComparison.Ordinal) >= 0) hit = true;
                        if (hit) filtered.Add(r);
                    }
                }
                if (countText != null) countText.text = filtered.Count + " / " + all.Count;
                if (contentRt != null)
                {
                    contentRt.sizeDelta = new Vector2(0f, filtered.Count * STEP + 24f);
                    contentRt.anchoredPosition = Vector2.zero;
                }
                boundFirst = -1;
                boundY = -99999f;
                Rebind();
            }
            catch (Exception e)
            {
                Log("refilter EX " + e.GetType().Name + " " + e.Message);
            }
        }

        private void Rebind()
        {
            try
            {
                if (contentRt == null || pool.Count == 0) return;
                float y = contentRt.anchoredPosition.y;
                int first = Mathf.FloorToInt(y / STEP);
                if (first < 0) first = 0;
                for (int k = 0; k < pool.Count; k++)
                {
                    Cell c = pool[k];
                    if (c == null || c.go == null) continue;
                    int idx = first + k;
                    if (idx >= filtered.Count)
                    {
                        if (c.go.activeSelf) c.go.SetActive(false);
                        c.boundIdx = -1;
                        continue;
                    }
                    if (!c.go.activeSelf) c.go.SetActive(true);
                    if (c.boundIdx == idx) continue;
                    c.boundIdx = idx;
                    ItemRow r = filtered[idx];
                    if (c.nameText != null) c.nameText.text = r.name;
                    if (c.idText != null) c.idText.text = r.id.ToString();
                    if (c.icon != null)
                    {
                        c.icon.sprite = null;
                        c.icon.enabled = false;
                        if (!iconBroken && r.icon != null && r.icon.Length > 0) TrySetIcon(c.icon, r);
                    }
                }
                boundFirst = first;
                boundY = y;
            }
            catch (Exception e)
            {
                Log("rebind EX " + e.GetType().Name + " " + e.Message);
            }
        }

        // ---------------- click handling (poll based, no delegates) ----------------
        private void HandleClick(Vector3 mouse)
        {
            try
            {
                if (closeRt != null && Rtc(closeRt, mouse))
                {
                    Close();
                    return;
                }
                if (viewportRt != null && Rtc(viewportRt, mouse))
                {
                    for (int i = 0; i < pool.Count; i++)
                    {
                        Cell c = pool[i];
                        if (c == null || c.go == null || !c.go.activeSelf) continue;
                        if (c.boundIdx < 0 || c.boundIdx >= filtered.Count) continue;
                        if (Rtc(c.rt, mouse))
                        {
                            Grant(filtered[c.boundIdx]);
                            return;
                        }
                    }
                    return;
                }
                if (panelRt != null && !Rtc(panelRt, mouse))
                {
                    Close();
                }
            }
            catch (Exception e)
            {
                Log("click EX " + e.GetType().Name + " " + e.Message);
            }
        }

        private static bool Rtc(RectTransform rt, Vector3 screenPos)
        {
            try
            {
                return RectTransformUtility.RectangleContainsScreenPoint(rt, screenPos, null);
            }
            catch
            {
                return false;
            }
        }

        // ---------------- grant ----------------
        private void Grant(ItemRow r)
        {
            try
            {
                Type gT = FindType("g");
                object world = gT != null ? StaticProp(gT, "world") : null;
                object unit = world != null ? GetMember(world, null, "playerUnit") : null;
                object data = unit != null ? GetMember(unit, null, "data") : null;
                object udata = data != null ? GetMember(data, null, "unitData") : null;
                object bag = udata != null ? GetMember(udata, null, "propData") : null;
                if (bag == null)
                {
                    Log("grant: bag (propData) missing id=" + r.id);
                    return;
                }
                MethodInfo add = null;
                MethodInfo addOne = null;
                foreach (MethodInfo m in bag.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (m.Name != "AddProps") continue;
                    ParameterInfo[] ps = m.GetParameters();
                    if (ps.Length == 2 && ps[0].ParameterType == typeof(int) && ps[1].ParameterType == typeof(int))
                    {
                        add = m;
                        break;
                    }
                    if (ps.Length == 1 && ps[0].ParameterType == typeof(int)) addOne = m;
                }
                if (add == null) add = addOne;
                if (add == null)
                {
                    Log("grant: AddProps(int...) not found on " + bag.GetType().Name);
                    return;
                }
                object res;
                if (add.GetParameters().Length == 2) res = add.Invoke(bag, new object[] { r.id, 1 });
                else res = add.Invoke(bag, new object[] { r.id });
                grantCount++;
                Log("grant ok id=" + r.id + " name=" + r.name + " total=" + grantCount + (res != null ? " ret=" + res.GetType().Name : ""));
                CallAddTip(TOAST_GET + r.name);
            }
            catch (Exception e)
            {
                Exception ie = e.InnerException != null ? e.InnerException : e;
                Log("grant EX id=" + r.id + " " + ie.GetType().Name + " " + ie.Message);
            }
        }

        // ---------------- icons (probe + graceful fallback) ----------------
        private void TrySetIcon(Image img, ItemRow r)
        {
            if (!iconTried)
            {
                iconTried = true;
                FindIconMethod();
            }
            if (iconMethod == null || iconBroken) return;
            try
            {
                ParameterInfo[] ps = iconMethod.GetParameters();
                object ret;
                if (ps[0].ParameterType == typeof(int)) ret = iconMethod.Invoke(iconTarget, new object[] { r.id });
                else ret = iconMethod.Invoke(iconTarget, new object[] { r.icon });
                Sprite s = ret as Sprite;
                if (s != null)
                {
                    img.sprite = s;
                    img.enabled = true;
                }
            }
            catch
            {
                iconFails++;
                if (iconFails >= 8)
                {
                    iconBroken = true;
                    Log("icons: loader broken after " + iconFails + " fails - cells stay text-only");
                }
            }
        }

        private void FindIconMethod()
        {
            try
            {
                Type gT = FindType("g");
                StringBuilder sb = new StringBuilder();
                // 1) direct candidates on g itself
                string[] names = { "GetIcon", "LoadSpriteInFile", "GetSprite", "LoadSprite", "GameSprite" };
                if (gT != null)
                {
                    foreach (MethodInfo m in gT.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance))
                    {
                        foreach (string want in names)
                        {
                            if (m.Name != want) continue;
                            ParameterInfo[] ps = m.GetParameters();
                            if (ps.Length < 1 || ps.Length > 2) continue;
                            if (ps[0].ParameterType != typeof(string) && ps[0].ParameterType != typeof(int)) continue;
                            if (m.ReturnType.Name != "Sprite") continue;
                            iconMethod = m;
                            iconStatic = m.IsStatic;
                            iconTarget = m.IsStatic ? null : GetStatic(gT, "instance") ?? GetStatic(gT, "inst");
                            if (sb.Length < 400) sb.Append(" ").Append(gT.Name).Append(".").Append(m.Name);
                            break;
                        }
                        if (iconMethod != null) break;
                    }
                }
                // 2) scan g static members' types for *Icon*/*Sprite* (string|int)->Sprite
                if (iconMethod == null && gT != null)
                {
                    foreach (PropertyInfo pi in gT.GetProperties(BindingFlags.Public | BindingFlags.Static))
                    {
                        if (iconMethod != null) break;
                        if (pi.PropertyType.Name.IndexOf("Sprite") < 0 && pi.PropertyType.Name.IndexOf("Icon") < 0) continue;
                        object mgr;
                        try { mgr = pi.GetValue(null, null); } catch { continue; }
                        if (mgr == null) continue;
                        ScanTypeForIcon(mgr.GetType(), mgr, sb);
                    }
                    foreach (FieldInfo fi in gT.GetFields(BindingFlags.Public | BindingFlags.Static))
                    {
                        if (iconMethod != null) break;
                        object mgr;
                        try { mgr = fi.GetValue(null); } catch { continue; }
                        if (mgr == null) continue;
                        ScanTypeForIcon(mgr.GetType(), mgr, sb);
                    }
                }
                Log("icon probe: " + (iconMethod != null
                    ? "BOUND " + iconMethod.DeclaringType.Name + "." + iconMethod.Name + "(" + iconMethod.GetParameters()[0].ParameterType.Name + ")"
                    : "none found, text-only cells; candidates:" + sb.ToString()));
            }
            catch (Exception e)
            {
                Log("icon probe EX " + e.GetType().Name + " " + e.Message);
            }
        }

        private void ScanTypeForIcon(Type t, object target, StringBuilder sb)
        {
            foreach (MethodInfo m in t.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance))
            {
                if (iconMethod != null) return;
                string n = m.Name;
                if (n.IndexOf("Icon") < 0 && n.IndexOf("Sprite") < 0) continue;
                ParameterInfo[] ps = m.GetParameters();
                if (ps.Length != 1) continue;
                if (ps[0].ParameterType != typeof(string) && ps[0].ParameterType != typeof(int)) continue;
                if (m.ReturnType.Name != "Sprite") continue;
                iconMethod = m;
                iconStatic = m.IsStatic;
                iconTarget = m.IsStatic ? null : target;
                if (sb.Length < 400) sb.Append(" ").Append(t.Name).Append(".").Append(n);
            }
        }

        // ---------------- reflection helpers ----------------
        private static Type FindType(string name)
        {
            try
            {
                Assembly[] asms = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < asms.Length; i++)
                {
                    Type t = null;
                    try { t = asms[i].GetType(name); } catch { }
                    if (t != null) return t;
                }
                for (int i = 0; i < asms.Length; i++)
                {
                    Type[] types = null;
                    try { types = asms[i].GetTypes(); } catch (ReflectionTypeLoadException ex) { types = ex.Types; } catch { continue; }
                    if (types == null) continue;
                    for (int j = 0; j < types.Length; j++)
                    {
                        if (types[j] != null && types[j].Name == name) return types[j];
                    }
                }
            }
            catch
            {
            }
            return null;
        }

        private static object StaticProp(Type t, string name)
        {
            try
            {
                PropertyInfo p = t.GetProperty(name, BindingFlags.Public | BindingFlags.Static);
                if (p != null) return p.GetValue(null, null);
            }
            catch
            {
            }
            try
            {
                FieldInfo f = t.GetField(name, BindingFlags.Public | BindingFlags.Static);
                if (f != null) return f.GetValue(null);
            }
            catch
            {
            }
            return null;
        }

        private static object GetStatic(Type t, string name)
        {
            return StaticProp(t, name);
        }

        private static object GetMember(object obj, Type hint, string name)
        {
            if (obj == null) return null;
            try
            {
                Type t = obj.GetType();
                PropertyInfo p = t.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
                if (p != null && p.GetIndexParameters().Length == 0) return p.GetValue(obj, null);
            }
            catch
            {
            }
            try
            {
                FieldInfo f = obj.GetType().GetField(name, BindingFlags.Public | BindingFlags.Instance);
                if (f != null) return f.GetValue(obj);
            }
            catch
            {
            }
            return null;
        }

        private object ListGet(object list, int idx)
        {
            if (list == null) return null;
            Type t = list.GetType();
            MethodInfo m;
            if (!listGetCache.TryGetValue(t, out m))
            {
                m = null;
                foreach (MethodInfo mi in t.GetMethods(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (mi.Name != "get_Item") continue;
                    ParameterInfo[] ps = mi.GetParameters();
                    if (ps.Length == 1 && ps[0].ParameterType == typeof(int))
                    {
                        m = mi;
                        break;
                    }
                }
                if (m == null)
                {
                    try
                    {
                        PropertyInfo pi = t.GetProperty("Item", BindingFlags.Public | BindingFlags.Instance);
                        if (pi != null)
                        {
                            MethodInfo g = pi.GetGetMethod();
                            if (g != null) m = g;
                        }
                    }
                    catch
                    {
                    }
                }
                listGetCache[t] = m;
            }
            if (m == null) return null;
            try { return m.Invoke(list, new object[] { idx }); }
            catch { return null; }
        }

        private static int ToInt(object o)
        {
            if (o == null) return 0;
            if (o is int) return (int)o;
            if (o is long) return (int)(long)o;
            try { return Convert.ToInt32(o); }
            catch { return 0; }
        }

        private static string AsString(object o)
        {
            if (o == null) return null;
            string s = o as string;
            if (s != null) return s;
            try { return o.ToString(); }
            catch { return null; }
        }

        // ---------------- toast (game tip, proven path) ----------------
        private static MethodInfo tipMethod;
        private static bool tipTried;

        private void CallAddTip(string text)
        {
            if (!tipTried)
            {
                tipTried = true;
                Type t = FindType("UITipItem");
                if (t != null)
                {
                    foreach (MethodInfo m in t.GetMethods(BindingFlags.Public | BindingFlags.Static))
                    {
                        if (m.Name != "AddTip") continue;
                        ParameterInfo[] ps = m.GetParameters();
                        if (ps.Length == 2 && ps[0].ParameterType == typeof(string) && ps[1].ParameterType == typeof(float))
                        {
                            tipMethod = m;
                            break;
                        }
                        if (ps.Length == 1 && ps[0].ParameterType == typeof(string)) tipMethod = m;
                    }
                }
                Log("toast: " + (tipMethod != null ? "AddTip bound" : "UITipItem.AddTip not found"));
            }
            if (tipMethod == null) return;
            try
            {
                if (tipMethod.GetParameters().Length == 2) tipMethod.Invoke(null, new object[] { text, 2.5f });
                else tipMethod.Invoke(null, new object[] { text });
            }
            catch
            {
            }
        }

        // ---------------- font (stolen from loaded game fonts) ----------------
        private static Font PickFont()
        {
            try
            {
                Text[] ts = UnityEngine.Object.FindObjectsOfType<Text>();
                if (ts != null)
                {
                    for (int i = 0; i < ts.Length; i++)
                    {
                        if (ts[i] == null) continue;
                        Font f = ts[i].font;
                        if (f != null)
                        {
                            Log("font pick (uiText) " + f.name);
                            return f;
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Log("font uitext EX " + e.GetType().Name + " " + e.Message);
            }
            try
            {
                Font[] fs = Resources.FindObjectsOfTypeAll<Font>();
                if (fs != null && fs.Length > 0)
                {
                    string[] prefer = { "msyh", "simhei", "simsun", "youyuan", "dengxian", "noto", "sourcehan", "wqy", "wenquanyi", "stzhong", "simkai", "fangsong", "kaiti", "msjh", "pingfang", "hiragino", "malgun", "arial unicode", "droid sans fallback" };
                    for (int i = 0; i < fs.Length; i++)
                    {
                        if (fs[i] == null) continue;
                        string n = fs[i].name.ToLower();
                        for (int j = 0; j < prefer.Length; j++)
                        {
                            if (n.IndexOf(prefer[j]) >= 0)
                            {
                                Log("font pick (preferred) " + fs[i].name);
                                return fs[i];
                            }
                        }
                    }
                    for (int i = 0; i < fs.Length; i++)
                    {
                        if (fs[i] == null) continue;
                        Log("font pick (first) " + fs[i].name);
                        return fs[i];
                    }
                }
            }
            catch (Exception e)
            {
                Log("font scan EX " + e.GetType().Name + " " + e.Message);
            }
            try { return Resources.GetBuiltinResource<Font>("Arial.ttf"); }
            catch { }
            try { return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); }
            catch { }
            return null;
        }

        // ---------------- panel-embedded entry (MUSI wardrobe-entry replica) ----------------
        private static void InstallPanelPatch()
        {
            try
            {
                Type t = FindType("UIPlayerInfoProperty");
                if (t == null)
                {
                    Log("patch: UIPlayerInfoProperty not found");
                    return;
                }
                MethodInfo upd = null;
                MethodInfo des = null;
                MethodInfo[] ms = t.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                for (int i = 0; i < ms.Length; i++)
                {
                    if (ms[i].Name == "UpdateUI" && ms[i].GetParameters().Length == 0 && upd == null)
                    {
                        upd = ms[i];
                    }
                    if (ms[i].Name == "DestroyUI" && des == null)
                    {
                        des = ms[i];
                    }
                }
                HarmonyLib.Harmony h = new HarmonyLib.Harmony("com.yunlan.itempicker.entry");
                if (upd != null)
                {
                    MethodInfo post = typeof(ModMain).GetMethod("PanelPostfix", BindingFlags.Static | BindingFlags.NonPublic);
                    h.Patch(upd, null, new HarmonyLib.HarmonyMethod(post));
                    Log("patch: UpdateUI postfix installed");
                }
                else
                {
                    Log("patch: UpdateUI() not found on UIPlayerInfoProperty");
                }
                if (des != null)
                {
                    MethodInfo rel = typeof(ModMain).GetMethod("PanelRelease", BindingFlags.Static | BindingFlags.NonPublic);
                    h.Patch(des, null, new HarmonyLib.HarmonyMethod(rel));
                }
            }
            catch (Exception e)
            {
                Exception ie = e.InnerException != null ? e.InnerException : e;
                Log("patch EX " + ie.GetType().Name + " " + ie.Message);
            }
        }

        
        private static void PanelPostfix(object __instance)
        {
            if (!entryEnabled) return;
            try
            {
                if (panelEntry != null) return;
                if (__instance == null) return;
                object anchor = GetMember(__instance, null, "textInTrait");
                string anchorName = "textInTrait";
                if (anchor == null)
                {
                    anchor = GetMember(__instance, null, "textStand1");
                    anchorName = "textStand1";
                }
                if (anchor == null)
                {
                    anchor = GetMember(__instance, null, "textStand2");
                    anchorName = "textStand2";
                }
                if (anchor == null)
                {
                    Log("panel entry: anchor missing (textInTrait/textStand1/textStand2)");
                    return;
                }
                Component anchorComp = anchor as Component;
                if (anchorComp == null)
                {
                    Log("panel entry: anchor not a Component (" + anchor.GetType().Name + ")");
                    return;
                }
                Transform anchorT = anchorComp.transform;
                // v1.5.3: game-code anchor - UIPlayerInfo.textPropTitle1 (equip label), then BFS
                string placeMode = "head";
                string how;
                Transform equipT = LocateEquipAnchor(anchorT, out how);
                if (equipT != null)
                {
                    anchorT = equipT;
                    placeMode = "equip";
                    Log("equip anchor via " + how);
                }
                else
                {
                    Log("equip anchor pending: " + how);
                    Transform bagT = FindBagNode(anchorT);
                    if (bagT != null)
                    {
                        anchorT = bagT;
                        placeMode = "bag";
                    }
                }
                entryPlaceMode = placeMode;
                anchorRetry = 0;
                lastAnchorRetry = Time.unscaledTime;
                Font f = null;
                Text at = anchor as Text;
                if (at != null) f = at.font;
                if (f == null)
                {
                    try { f = PickFont(); }
                    catch { f = null; }
                }
                panelFont = f;
                GameObject b = new GameObject("ItemPickerPanelEntry");
                b.transform.SetParent(anchorT, false);
                Image img = b.AddComponent<Image>();
                img.color = new Color(0.93f, 0.88f, 0.74f, 0.96f);
                img.raycastTarget = true;
                RectTransform rt = b.GetComponent<RectTransform>();
                if (placeMode == "equip")
                {
                    // centered above the label: button bottom sits 6px over label top
                    rt.anchorMin = new Vector2(0.5f, 1f);
                    rt.anchorMax = new Vector2(0.5f, 1f);
                    rt.pivot = new Vector2(0.5f, 0f);
                    rt.anchoredPosition = new Vector2(0f, 6f);
                    rt.sizeDelta = new Vector2(64f, 64f);
                }
                else if (placeMode == "bag")
                {
                    rt.anchorMin = new Vector2(0f, 1f);
                    rt.anchorMax = new Vector2(0f, 1f);
                    rt.pivot = new Vector2(0f, 1f);
                    rt.anchoredPosition = new Vector2(12f, -12f);
                    rt.sizeDelta = new Vector2(64f, 64f);
                }
                else
                {
                    rt.anchorMin = new Vector2(0f, 0.5f);
                    rt.anchorMax = new Vector2(0f, 0.5f);
                    rt.pivot = new Vector2(0.5f, 0.5f);
                    rt.anchoredPosition = new Vector2(-52f, 0f);
                    rt.sizeDelta = new Vector2(70f, 70f);
                }
                GameObject tgo = new GameObject("Label");
                tgo.transform.SetParent(b.transform, false);
                Text txt = tgo.AddComponent<Text>();
                txt.font = f;
                txt.text = "\u9053\u5177\n\u63d0\u53d6";
                txt.fontSize = 20;
                txt.alignment = TextAnchor.MiddleCenter;
                txt.color = new Color(0.16f, 0.10f, 0.04f, 1f);
                txt.raycastTarget = false;
                RectTransform trt = tgo.GetComponent<RectTransform>();
                trt.anchorMin = Vector2.zero;
                trt.anchorMax = Vector2.one;
                trt.offsetMin = Vector2.zero;
                trt.offsetMax = Vector2.zero;
                panelEntry = b;
                panelEntryRt = rt;
                // MUSI/Fatury recipe: AddComponent<Button> + targetGraphic + onClick
                // .AddListener(UnityAction). Direct construction yields the same final
                // delegate state as their Action -> op_Implicit conversion (that operator
                // is plain managed wrapping inside the Unity assembly), and it compiles
                // against this machine UnityDependencies which declares no op_Implicit.
                Button ub = b.AddComponent<Button>();
                ub.targetGraphic = img;
                ub.onClick.AddListener(new UnityEngine.Events.UnityAction(EntryClick));
                Log("entry click wired: Button.onClick + new UnityAction");
                // canvas above entry: hit-test must map world rect to screen coords
                panelCanvas = null;
                Transform tt = b.transform;
                while (tt != null)
                {
                    panelCanvas = tt.GetComponent<Canvas>();
                    if (panelCanvas != null) break;
                    tt = tt.parent;
                }
                Log("panel entry built anchor=" + anchorName + " node=" + anchorT.name + " place=" + placeMode +
                    " font=" + (f != null ? f.name : "null") +
                    " canvas=" + (panelCanvas != null ? panelCanvas.name + " mode=" + ((int)panelCanvas.renderMode).ToString() : "none"));
            }
            catch (Exception e)
            {
                Exception ie = e.InnerException != null ? e.InnerException : e;
                Log("panel entry EX " + ie.GetType().Name + " " + ie.Message);
            }
        }

        private static void PanelRelease()
        {
            try
            {
                if (panelEntry != null) UnityEngine.Object.Destroy(panelEntry);
                panelEntry = null;
                panelEntryRt = null;
                panelCanvas = null;
                entryPlaceMode = null;
                anchorRetry = 0;
                lastAnchorRetry = 0f;
                Log("panel entry released");
            }
            catch
            {
            }
        }

        
        // ---------------- MUSI-style click + game-code anchor (v1.5.3) ----------------
        private static Component FindPanelComponent(Transform start, Type want)
        {
            Transform t = start;
            for (int i = 0; i < 10 && t != null; i++)
            {
                Component c = t.GetComponent(want);
                if (c != null) return c;
                t = t.parent;
            }
            return null;
        }

        private static Transform LocateEquipAnchor(Transform start, out string how)
        {
            how = "start";
            try
            {
                Type piT = FindType("UIPlayerInfo");
                if (piT == null)
                {
                    how = "UIPlayerInfo type missing";
                    return null;
                }
                Component panel = FindPanelComponent(start, piT);
                if (panel == null)
                {
                    how = "panel component not found";
                    return null;
                }
                object title = GetMember(panel, null, "textPropTitle1");
                if (title == null)
                {
                    try
                    {
                        MethodInfo gm = panel.GetType().GetMethod("get_textPropTitle1", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (gm != null) title = gm.Invoke(panel, null);
                    }
                    catch (Exception e1)
                    {
                        how = "get_textPropTitle1 EX " + e1.GetType().Name;
                    }
                }
                Component titleC = title as Component;
                if (titleC != null)
                {
                    string tx = null;
                    try
                    {
                        object o = GetMember(title, null, "text");
                        tx = o as string;
                    }
                    catch
                    {
                    }
                    how = "title1 text=" + (tx != null ? tx : "null");
                    if (tx != null && tx.IndexOf("\u88c5\u5907\u9053\u5177") >= 0)
                    {
                        return titleC.transform;
                    }
                }
                else
                {
                    how = "title1=" + (title == null ? "null" : title.GetType().Name);
                }
                Transform bt = FindTextNode(panel.transform, "\u88c5\u5907\u9053\u5177");
                if (bt != null)
                {
                    how = how + " | bfs ok";
                    return bt;
                }
                how = how + " | bfs miss";
                return null;
            }
            catch (Exception e)
            {
                how = "EX " + e.GetType().Name + " " + e.Message;
                return null;
            }
        }

        private static void TryRelocateEquip()
        {
            try
            {
                if (panelEntry == null || panelEntryRt == null) return;
                string how;
                Transform t = LocateEquipAnchor(panelEntry.transform.parent, out how);
                if (t == null)
                {
                    if (anchorRetry == 1 || anchorRetry % 30 == 0) Log("equip retry #" + anchorRetry + " pending: " + how);
                    return;
                }
                panelEntry.transform.SetParent(t, false);
                RectTransform rt = panelEntryRt;
                rt.anchorMin = new Vector2(0.5f, 1f);
                rt.anchorMax = new Vector2(0.5f, 1f);
                rt.pivot = new Vector2(0.5f, 0f);
                rt.anchoredPosition = new Vector2(0f, 6f);
                rt.sizeDelta = new Vector2(64f, 64f);
                entryPlaceMode = "equip";
                Log("equip anchor relocated via " + how + " node=" + t.name);
            }
            catch (Exception e)
            {
                Log("relocate EX " + e.GetType().Name + " " + e.Message);
            }
        }

        private static void EntryClick()
        {
            if (inst != null)
            {
                inst.ToggleOpen();
            }
        }

        private static Transform FindTextNode(Transform start, string want)
        {
            try
            {
                Transform up = start;
                for (int lv = 0; lv < 3 && up != null; lv++)
                {
                    Queue<Transform> q = new Queue<Transform>();
                    Dictionary<Transform, int> seen = new Dictionary<Transform, int>();
                    q.Enqueue(up);
                    seen[up] = 0;
                    int processed = 0;
                    while (q.Count > 0 && processed < 2500)
                    {
                        Transform cur = q.Dequeue();
                        processed++;
                        int d = seen[cur];
                        Text tx = cur.GetComponent<Text>();
                        if (tx != null)
                        {
                            string t = tx.text;
                            if (t != null && t.IndexOf(want) >= 0)
                            {
                                Log("equip label found: node=" + cur.name + " lv=" + lv + " d=" + d + " text=" + t);
                                return cur;
                            }
                        }
                        if (d < 7)
                        {
                            for (int c = 0; c < cur.childCount; c++)
                            {
                                Transform ch = cur.GetChild(c);
                                if (ch != null && !seen.ContainsKey(ch))
                                {
                                    seen[ch] = d + 1;
                                    q.Enqueue(ch);
                                }
                            }
                        }
                    }
                }
                Log("equip label not found: " + want);
                return null;
            }
            catch (Exception e)
            {
                Log("findtext EX " + e.GetType().Name + " " + e.Message);
                return null;
            }
        }

        
        private static bool ContainsAny(string low, string[] keys)
        {
            for (int i = 0; i < keys.Length; i++)
            {
                if (low.IndexOf(keys[i]) >= 0) return true;
            }
            return false;
        }

        private static Transform FindBagNode(Transform start)
        {
            try
            {
                string[] t1 = { "gird", "grid", "bag", "backpack", "chest" };
                string[] t2 = { "pageitem", "itempage", "itemroot", "itemview", "contentitem", "tabitem", "itemtab" };
                Transform best = null;
                int bestTier = 99;
                int bestDepth = 99;
                List<string> report = new List<string>();
                Transform up = start;
                for (int lv = 0; lv < 6 && up != null; lv++)
                {
                    Queue<Transform> q = new Queue<Transform>();
                    Dictionary<Transform, int> seen = new Dictionary<Transform, int>();
                    q.Enqueue(up);
                    seen[up] = 0;
                    int processed = 0;
                    while (q.Count > 0 && processed < 400)
                    {
                        Transform cur = q.Dequeue();
                        processed++;
                        int d = seen[cur];
                        string low = cur.name.ToLower();
                        int tier = 0;
                        if (ContainsAny(low, t1)) tier = 1;
                        else if (ContainsAny(low, t2)) tier = 2;
                        else if (low == "item" || low == "prop") tier = 3;
                        if (tier > 0)
                        {
                            if (report.Count < 10) report.Add(cur.name + "(t" + tier + ",d" + d + ",lv" + lv + ")");
                            if (tier < bestTier || (tier == bestTier && d < bestDepth))
                            {
                                best = cur;
                                bestTier = tier;
                                bestDepth = d;
                            }
                        }
                        if (d < 4)
                        {
                            for (int c = 0; c < cur.childCount; c++)
                            {
                                Transform ch = cur.GetChild(c);
                                if (ch != null && !seen.ContainsKey(ch))
                                {
                                    seen[ch] = d + 1;
                                    q.Enqueue(ch);
                                }
                            }
                        }
                    }
                }
                if (report.Count > 0) Log("bag node candidates: " + string.Join(", ", report.ToArray()));
                if (best != null) Log("bag node chosen: " + best.name + " tier=" + bestTier + " depth=" + bestDepth);
                return best;
            }
            catch (Exception e)
            {
                Log("bagnode EX " + e.GetType().Name + " " + e.Message);
                return null;
            }
        }

        
        // ---------------- logging ----------------
        private static void Log(string msg)
        {
            try { MelonLogger.Msg("[ItemPicker] " + msg); }
            catch { }
            try
            {
                string dir = System.IO.Path.GetDirectoryName(Application.dataPath);
                dir = System.IO.Path.Combine(dir, "MelonLoader");
                string file = System.IO.Path.Combine(dir, "ItemPicker.txt");
                System.IO.File.AppendAllText(file, DateTime.Now.ToString("HH:mm:ss.fff") + " " + msg + "\r\n");
            }
            catch
            {
            }
        }

        // ---------------- UI strings (Chinese as literal escapes, source stays ASCII) ----------------
        private static readonly string TITLE = "\u9053\u5177\u63d0\u53d6 \u00b7 \u5168\u9053\u5177\u6d4f\u89c8\uff08YunLan \u5de5\u5177\uff09";
        private static readonly string SEARCH_PH = "\u641c\u7d22\uff1a\u540d\u79f0\u6216 ID";
        private static readonly string HINT = "\u70b9\u51fb\u5361\u7247\u5165\u5305 \u00b7 \u6eda\u8f6e\u7ffb\u9875 \u00b7 \u70b9\u51fb\u00d7\u5173\u95ed";
        private static readonly string TOAST_GET = "\u5df2\u83b7\u5f97\uff1a";
    }
}
