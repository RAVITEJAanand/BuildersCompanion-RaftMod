using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.UI;

namespace RaftModKit
{
    // ============================================================================
    //  KIT MENU  -  the "Modern Clean" settings window shared by the Konduri mods
    //  Ported from Collection QoL's tested Canvas menu (Raft 1.1.01 fixes included:
    //  sortingOrder 32700, "UI" action map, cursor/camera freeze, layout rebuild on
    //  open). A mod describes its screens in a MenuSpec and binds rows straight to
    //  its ConfigEntry objects, so every change persists to the .cfg like BepInEx's
    //  own ConfigurationManager would.
    //
    //  Usage (see templates/ModTemplate/Menu.cs):
    //      KitMenu.Create(new MenuSpec { ModName = ..., Screens = { new ScreenSpec { ..., Build = s => { ... } } } });
    // ============================================================================
    public sealed class MenuSpec
    {
        public string ModName = "My Mod";
        public string Subtitle = "";
        public string Monogram = "M";
        public string Version = "1.0.0";
        public string ObjectPrefix = "RaftMod";              // GameObject names, keep unique per mod
        public Func<bool> MenuKeyPressed = () => false;     // e.g. () => cfg.MenuKey.Value.IsDown()
        public Func<string> MenuKeyLabel = () => "";
        // Controller: set to the mod's on/off setting, e.g. () => cfg.ControllerMenu.Value, and the menu joins the
        // shared Konduri Mods picker (L3 + R3 opens it, B closes the menu; see KitControllerHub). null = no controller entry.
        public Func<bool> ControllerMenu;
        public Func<string> FooterHint = () => "";
        public string OverviewDescription = "Everything this mod is doing, at a glance.";
        public Func<IEnumerable<KeyValuePair<string, string>>> Hotkeys;   // (key label, what it does)
        public string CalloutTitle, CalloutText;            // optional gold notice on the overview
        public List<ScreenSpec> Screens = new List<ScreenSpec>();
    }

    public sealed class ScreenSpec
    {
        public string Title;
        public string Monogram;
        public string Description;       // shown under the screen title
        public string CardDescription;   // shown on the overview card
        public Action<KitScreen> Build;
    }

    public sealed class KitScreen
    {
        internal KitMenu Menu;
        internal GameObject Body;
        internal readonly List<Func<bool>> Toggles = new List<Func<bool>>();

        public GameObject Group(string label) { Menu.AddGroupLabel(Body, label); return Menu.CreateCard(Body); }

        public void Toggle(GameObject card, string mono, string title, string desc, ConfigEntry<bool> entry, bool secondary = false)
        {
            Toggles.Add(() => entry.Value);
            Menu.AddToggleRow(card, mono, title, desc, () => entry.Value, v => entry.Value = v, secondary);
        }

        public void Toggle(GameObject card, string mono, string title, string desc, Func<bool> get, Action<bool> set, bool secondary = false, bool countsAsFeature = true)
        {
            if (countsAsFeature) Toggles.Add(get);
            Menu.AddToggleRow(card, mono, title, desc, get, set, secondary);
        }

        // displayScale lets a 0..1 config value show as 0..100 % in the row.
        public void Slider(GameObject card, string mono, string title, string desc, ConfigEntry<float> entry, float min, float max, float step, string suffix, float displayScale = 1f, bool secondary = true)
        {
            Menu.AddStepperRow(card, mono, title, desc, min, max, step, suffix,
                () => entry.Value * displayScale, v => entry.Value = v / displayScale, secondary);
        }

        public void Slider(GameObject card, string mono, string title, string desc, ConfigEntry<int> entry, int min, int max, int step, string suffix, bool secondary = true)
        {
            Menu.AddStepperRow(card, mono, title, desc, min, max, step, suffix,
                () => entry.Value, v => entry.Value = Mathf.RoundToInt(v), secondary);
        }

        public void Button(GameObject card, string mono, string title, string desc, string label, Action onClick, bool secondary = false)
        {
            Menu.AddButtonRow(card, mono, title, desc, label, onClick, secondary);
        }

        public void Hotkey(GameObject card, string key, string desc) { Menu.AddHotkeyRow(card, key, desc); }
        public void Callout(string title, string text) { Menu.AddCallout(Body, title, text); }
    }

    public class KitMenu : MonoBehaviour
    {
        // ---------------- cross-mod registry ----------------
        // Every kit-based mod compiles its own copy of this class, so a static field is per mod.
        // The AppDomain slot is shared by all of them: it counts kit menus open right now, which is
        // what the cursor patch and the peer check need.
        const string OpenSlot = "RaftModKit.OpenMenus";
        public static int OpenKitMenus
        {
            get { object o = AppDomain.CurrentDomain.GetData(OpenSlot); return o is int ? (int)o : 0; }
            private set { AppDomain.CurrentDomain.SetData(OpenSlot, Mathf.Max(0, value)); }
        }

        public static KitMenu Instance { get; private set; }
        public MenuSpec Spec { get; private set; }
        public bool IsOpen { get { return _rootGO != null && _rootGO.activeSelf; } }
        public static bool IsWindowOpen { get { return Instance != null && Instance.IsOpen; } }

        public static KitMenu Create(MenuSpec spec)
        {
            if (Instance != null) return Instance;
            var go = new GameObject(spec.ObjectPrefix + "_KitMenu");
            go.hideFlags = HideFlags.HideAndDontSave;
            DontDestroyOnLoad(go);
            var m = go.AddComponent<KitMenu>();
            m.Spec = spec;
            Instance = m;
            try { m.BuildCanvasUI(); }
            catch (Exception e) { Debug.LogError("[" + spec.ModName + "] menu build FAILED: " + e); }
            if (spec.ControllerMenu != null)
            {
                try { KitControllerHub.Register(spec.ObjectPrefix, spec.ModName, spec.MenuKeyLabel, () => m.IsOpen, m.Open, m.Close, spec.ControllerMenu); }
                catch (Exception e) { Debug.LogWarning("[" + spec.ModName + "] controller menu registration failed: " + e.Message); }
            }
            return m;
        }

        private GameObject _canvasGO, _rootGO, _modWindowGO;
        private GraphicRaycaster _raycaster;
        private Font _gameFont;
        private GameObject[] _screens;
        private KitScreen[] _kitScreens;
        private Image[] _railBg, _railIcons;
        private Text[] _railTexts;
        private GameObject[] _railBars;
        private Text[] _ovStatus;
        private int _activeScreen;
        private float _lastToggleTime;

        #region palette (shared across the mod family - do not change values)
        internal static readonly Color ColBg          = new Color32(0x0F, 0x15, 0x18, 0xFF);
        internal static readonly Color ColPanel       = new Color32(0x16, 0x1F, 0x24, 0xFF);
        internal static readonly Color ColPanel2      = new Color32(0x1C, 0x27, 0x2D, 0xFF);
        internal static readonly Color ColRow         = new Color32(0x1A, 0x24, 0x2A, 0xFF);
        internal static readonly Color ColBorder      = new Color32(0x26, 0x33, 0x3B, 0xFF);
        internal static readonly Color ColBorderSoft  = new Color32(0x1E, 0x29, 0x30, 0xFF);
        internal static readonly Color ColText        = new Color32(0xEA, 0xF3, 0xF1, 0xFF);
        internal static readonly Color ColTextMuted   = new Color32(0x8F, 0xA3, 0xA9, 0xFF);
        internal static readonly Color ColTextFaint   = new Color32(0x5E, 0x73, 0x79, 0xFF);
        internal static readonly Color ColAccent      = new Color32(0x2F, 0xC7, 0xB0, 0xFF);
        internal static readonly Color ColAccentWash  = new Color(0x2F / 255f, 0xC7 / 255f, 0xB0 / 255f, 0.16f);
        internal static readonly Color ColGold        = new Color32(0xE8, 0xB9, 0x4A, 0xFF);
        internal static readonly Color ColDanger      = new Color32(0xE0, 0x5A, 0x5A, 0xFF);
        internal static readonly Color ColOnAccentTxt = new Color32(0x06, 0x23, 0x1F, 0xFF);
        #endregion

        // ---------------------------------------------------------------- open / close
        public void Toggle()
        {
            if (Time.unscaledTime - _lastToggleTime < 0.25f) return;
            _lastToggleTime = Time.unscaledTime;
            if (IsOpen) Close(); else Open();
        }

        public void Open()
        {
            if (_rootGO == null) BuildCanvasUI();
            if (IsOpen) return;
            EnsureEventSystem();
            if (_raycaster != null && !_raycaster.enabled) _raycaster.enabled = true;
            _rootGO.SetActive(true);
            OpenKitMenus = OpenKitMenus + 1;

            // Raft drives input through the New Input System: without the "UI" action map the
            // menu's buttons don't reliably receive clicks.
            try { var cic = CustomInputConfig.Instance; if (cic != null) { cic.EnableInput(); cic.SwitchCurrentActionMap("UI"); } } catch { }
            // Raft re-asserts cursor state every frame; this is the call it honours.
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            try { Helper.SetCursorVisibleAndLockState(true, CursorLockMode.None); } catch { }
            // Stops world raycasts (placing blocks, hitting things) through the open menu.
            try { if (CanvasHelper.ActiveMenu == MenuType.None) CanvasHelper.ActiveMenu = MenuType.Cheat; } catch { }
            try { var np = ComponentManager<Network_Player>.Value; if (np != null && np.PlayerScript != null) np.PlayerScript.SetLockMouseLook(true); } catch { }

            RefreshValues();
            RefreshOverview();
            SelectScreen(_activeScreen);
            // Layout groups built while inactive never compute; force one rebuild per open.
            if (_modWindowGO != null)
            {
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(_modWindowGO.GetComponent<RectTransform>());
            }
        }

        public void Close()
        {
            if (!IsOpen) return;
            _rootGO.SetActive(false);
            OpenKitMenus = OpenKitMenus - 1;

            // Another mod's menu may still be up; re-locking the cursor would make it unusable.
            bool peerOpen = AnyPeerMenuOpen();
            try { if (CanvasHelper.ActiveMenu == MenuType.Cheat && !peerOpen) CanvasHelper.ActiveMenu = MenuType.None; } catch { }
            try { var np = ComponentManager<Network_Player>.Value; if (np != null && np.PlayerScript != null && !peerOpen) np.PlayerScript.SetLockMouseLook(false); } catch { }
            if (peerOpen) return;

            bool inGame = KitGame.InWorld();
            try { var cic = CustomInputConfig.Instance; if (cic != null) cic.SwitchCurrentActionMap(inGame ? "Player" : "UI"); } catch { }
            try { Helper.SetCursorVisibleAndLockState(!inGame, inGame ? CursorLockMode.Locked : CursorLockMode.None); }
            catch { Cursor.lockState = inGame ? CursorLockMode.Locked : CursorLockMode.None; Cursor.visible = !inGame; }
        }

        // Legacy sibling menus (built before the kit) are found by reflection; kit menus by the shared count.
        private static PropertyInfo[] _legacyPeers;
        public static bool AnyLegacyMenuOpen()
        {
            try
            {
                if (_legacyPeers == null)
                {
                    var found = new List<PropertyInfo>();
                    var wanted = new[]
                    {
                        new[] { "SailorsCompanion.UI.CanvasModUI", "IsWindowOpen" },
                        new[] { "SailorsCompanion.UI.CanvasInstalledModsUI", "IsOpen" },
                        new[] { "FarmersCompanion.UI.CanvasFarmersCompanionUI", "IsWindowOpen" },
                        new[] { "InventoryMaster.UI.CanvasInventoryMasterUI", "IsWindowOpen" },
                        new[] { "CollectionQoL.UI.CanvasCollectionQoLUI", "IsWindowOpen" },
                    };
                    foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                        foreach (var w in wanted)
                        {
                            var t = asm.GetType(w[0]);
                            if (t == null) continue;
                            var p = t.GetProperty(w[1], BindingFlags.Public | BindingFlags.Static);
                            if (p != null) found.Add(p);
                        }
                    _legacyPeers = found.ToArray();
                }
                foreach (var p in _legacyPeers) { try { if ((bool)p.GetValue(null, null)) return true; } catch { } }
            }
            catch { }
            return false;
        }

        private bool AnyPeerMenuOpen()
        {
            return AnyLegacyMenuOpen() || OpenKitMenus - (IsOpen ? 1 : 0) > 0;
        }

        private void EnsureEventSystem()
        {
            var es = UnityEngine.EventSystems.EventSystem.current;
            if (es == null)
            {
                var existing = FindObjectOfType<UnityEngine.EventSystems.EventSystem>();
                if (existing != null) { UnityEngine.EventSystems.EventSystem.current = existing; es = existing; }
                else
                {
                    var esGO = new GameObject(Spec.ObjectPrefix + "_EventSystem");
                    esGO.hideFlags = HideFlags.HideAndDontSave;
                    es = esGO.AddComponent<UnityEngine.EventSystems.EventSystem>();
                    esGO.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
                    DontDestroyOnLoad(esGO);
                    UnityEngine.EventSystems.EventSystem.current = es;
                }
            }
            if (es != null)
            {
                if (!es.enabled) es.enabled = true;
                if (!es.gameObject.activeInHierarchy) es.gameObject.SetActive(true);
                es.SetSelectedGameObject(null);
            }
        }

        void Update()
        {
            bool pressed = false;
            try { pressed = Spec.MenuKeyPressed(); } catch { }
            if (pressed) Toggle();
            if (IsOpen && Input.GetKeyDown(KeyCode.Escape) && Time.unscaledTime - _lastToggleTime >= 0.25f)
            {
                _lastToggleTime = Time.unscaledTime;
                Close();
            }
        }

        void OnDestroy() { if (IsOpen) OpenKitMenus = OpenKitMenus - 1; }

        // ---------------------------------------------------------------- construction
        private void BuildCanvasUI()
        {
            if (_canvasGO != null && _rootGO != null) return;
            int uiLayer = LayerMask.NameToLayer("UI") >= 0 ? LayerMask.NameToLayer("UI") : 5;
            if (_canvasGO == null)
            {
                _canvasGO = new GameObject(Spec.ObjectPrefix + "_Canvas");
                _canvasGO.hideFlags = HideFlags.HideAndDontSave;
                _canvasGO.layer = uiLayer;
                DontDestroyOnLoad(_canvasGO);
                var canvas = _canvasGO.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.overrideSorting = true;
                // 16-bit sorting order: 33000 would wrap negative and sit UNDER Raft's own UI.
                canvas.sortingOrder = 32700;
                var scaler = _canvasGO.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 0.5f;
                _raycaster = _canvasGO.AddComponent<GraphicRaycaster>();
            }
            BuildWindow();
            SetLayerRecursively(_canvasGO, uiLayer);
            _rootGO.SetActive(false);
        }

        private void BuildWindow()
        {
            int n = Spec.Screens.Count + 1;
            _screens = new GameObject[n];
            _kitScreens = new KitScreen[n];
            _railBg = new Image[n]; _railIcons = new Image[n]; _railTexts = new Text[n]; _railBars = new GameObject[n];
            _ovStatus = new Text[n];

            _rootGO = new GameObject("Root");
            _rootGO.transform.SetParent(_canvasGO.transform, false);
            Fill(_rootGO.AddComponent<RectTransform>());

            var dimmer = new GameObject("Dimmer");
            dimmer.transform.SetParent(_rootGO.transform, false);
            Fill(dimmer.AddComponent<RectTransform>());
            var dimImg = dimmer.AddComponent<Image>();
            dimImg.color = new Color(0f, 0f, 0f, 0.6f);
            dimImg.raycastTarget = false;

            _modWindowGO = new GameObject("Window");
            _modWindowGO.transform.SetParent(_rootGO.transform, false);
            var winRt = _modWindowGO.AddComponent<RectTransform>();
            winRt.anchorMin = winRt.anchorMax = winRt.pivot = new Vector2(0.5f, 0.5f);
            winRt.sizeDelta = new Vector2(1260, 720);
            var winImg = _modWindowGO.AddComponent<Image>();
            winImg.sprite = Rounded(18); winImg.type = Image.Type.Sliced; winImg.color = ColBorder;
            AddInsetFill(_modWindowGO, 18, ColPanel);

            var rail = BuildRail();
            rail.transform.SetParent(_modWindowGO.transform, false);
            var railRt = rail.GetComponent<RectTransform>();
            railRt.anchorMin = new Vector2(0, 0); railRt.anchorMax = new Vector2(0, 1); railRt.pivot = new Vector2(0, 0.5f);
            railRt.sizeDelta = new Vector2(248, 0);

            var content = new GameObject("Content");
            content.transform.SetParent(_modWindowGO.transform, false);
            var contentRt = content.AddComponent<RectTransform>();
            contentRt.anchorMin = Vector2.zero; contentRt.anchorMax = Vector2.one;
            contentRt.offsetMin = new Vector2(248, 0); contentRt.offsetMax = Vector2.zero;
            BuildFooter(content);

            var host = new GameObject("Screens");
            host.transform.SetParent(content.transform, false);
            var hostRt = host.AddComponent<RectTransform>();
            hostRt.anchorMin = Vector2.zero; hostRt.anchorMax = Vector2.one;
            hostRt.offsetMin = new Vector2(0, 52); hostRt.offsetMax = Vector2.zero;

            for (int i = 0; i < Spec.Screens.Count; i++)
            {
                var s = Spec.Screens[i];
                GameObject body;
                _screens[i + 1] = CreateScreenShell(host, s.Title, s.Description, Spec.MenuKeyLabel(), out body);
                var ks = new KitScreen { Menu = this, Body = body };
                _kitScreens[i + 1] = ks;
                try { if (s.Build != null) s.Build(ks); }
                catch (Exception e) { Debug.LogError("[" + Spec.ModName + "] screen '" + s.Title + "' build FAILED: " + e); }
            }
            _screens[0] = BuildOverview(host);   // after the screens, so their toggles are known

            SelectScreen(0);
            BuildCloseButton();
        }

        private GameObject BuildOverview(GameObject host)
        {
            GameObject body;
            var screen = CreateScreenShell(host, "Overview", Spec.OverviewDescription, null, out body);
            if (Spec.Screens.Count > 0)
            {
                AddGroupLabel(body, "Categories");
                var grid = new GameObject("CatGrid");
                grid.transform.SetParent(body.transform, false);
                int cols = Mathf.Clamp(Spec.Screens.Count, 1, 4);
                int rows = Mathf.CeilToInt(Spec.Screens.Count / (float)cols);
                grid.AddComponent<LayoutElement>().preferredHeight = rows * 132 + (rows - 1) * 12;
                var gl = grid.AddComponent<GridLayoutGroup>();
                gl.spacing = new Vector2(12, 12);
                gl.cellSize = new Vector2((958f - 12f * (cols - 1)) / cols, 132);
                gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                gl.constraintCount = cols;
                for (int i = 0; i < Spec.Screens.Count; i++)
                {
                    int idx = i + 1;
                    var s = Spec.Screens[i];
                    BuildCategoryCard(grid.transform, s.Title, s.CardDescription ?? s.Description ?? "", out _ovStatus[idx], () => SelectScreen(idx));
                }
            }
            if (Spec.Hotkeys != null)
            {
                AddGroupLabel(body, "Hotkeys");
                var card = CreateCard(body);
                try { foreach (var kv in Spec.Hotkeys()) AddHotkeyRow(card, kv.Key, kv.Value); } catch { }
            }
            if (!string.IsNullOrEmpty(Spec.CalloutTitle)) AddCallout(body, Spec.CalloutTitle, Spec.CalloutText ?? "");
            return screen;
        }

        private void RefreshOverview()
        {
            if (_kitScreens == null) return;
            for (int i = 1; i < _kitScreens.Length; i++)
            {
                var ks = _kitScreens[i];
                var t = _ovStatus[i];
                if (ks == null || t == null) continue;
                int total = ks.Toggles.Count, on = 0;
                foreach (var g in ks.Toggles) { try { if (g()) on++; } catch { } }
                if (total == 0) { t.text = "open"; t.color = ColTextFaint; continue; }
                t.text = on + " of " + total + " active";
                t.color = on == total ? ColAccent : (on == 0 ? ColTextFaint : ColGold);
            }
        }

        public void SelectScreen(int index)
        {
            if (_screens == null || index < 0 || index >= _screens.Length) index = 0;
            _activeScreen = index;
            for (int i = 0; i < _screens.Length; i++)
            {
                bool active = i == index;
                if (_screens[i] != null) _screens[i].SetActive(active);
                if (_railBg[i] != null) _railBg[i].color = active ? ColAccentWash : Color.clear;
                if (_railTexts[i] != null) _railTexts[i].color = active ? ColText : ColTextMuted;
                if (_railIcons[i] != null) _railIcons[i].color = active ? ColAccent : ColBorderSoft;
                if (_railBars[i] != null) _railBars[i].SetActive(active);
            }
            if (index == 0) RefreshOverview();
            if (_screens[index] != null)
            {
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(_screens[index].GetComponent<RectTransform>());
            }
        }

        private void BuildCloseButton()
        {
            var go = new GameObject("CloseBtn");
            go.transform.SetParent(_modWindowGO.transform, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1, 1);
            rt.sizeDelta = new Vector2(32, 32);
            rt.anchoredPosition = new Vector2(-16, -16);
            var img = go.AddComponent<Image>();
            img.sprite = Rounded(16); img.type = Image.Type.Sliced; img.color = ColPanel2;
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            // A ColorTint multiplies the graphic's own colour; tinting a dark colour by a dark colour
            // comes out black, so the tints are relative to white (and red for hover on this one).
            var cb = btn.colors; cb.normalColor = Color.white; cb.highlightedColor = new Color(2.2f, 1.2f, 1.2f); cb.pressedColor = new Color(1.8f, 1f, 1f); cb.colorMultiplier = 1.6f; btn.colors = cb;
            btn.onClick.AddListener(Close);
            var txt = CreateText(go, "✕", 15, FontStyle.Bold, ColTextMuted, TextAnchor.MiddleCenter);
            Fill(txt.gameObject);
        }

        private GameObject BuildRail()
        {
            var rail = new GameObject("Rail");
            rail.AddComponent<Image>().color = ColPanel2;
            var vl = rail.AddComponent<VerticalLayoutGroup>();
            vl.padding = new RectOffset(14, 14, 20, 16); vl.spacing = 2;
            vl.childForceExpandWidth = true; vl.childForceExpandHeight = false; vl.childControlWidth = true; vl.childControlHeight = true;

            var brand = new GameObject("Brand");
            brand.transform.SetParent(rail.transform, false);
            var ble = brand.AddComponent<LayoutElement>(); ble.preferredHeight = 66; ble.flexibleHeight = 0;
            var bl = brand.AddComponent<HorizontalLayoutGroup>();
            bl.childControlWidth = true; bl.childControlHeight = true; bl.spacing = 10;
            bl.childAlignment = TextAnchor.MiddleLeft; bl.childForceExpandWidth = false; bl.childForceExpandHeight = true;

            var mark = new GameObject("Mark");
            mark.transform.SetParent(brand.transform, false);
            var mle = mark.AddComponent<LayoutElement>(); mle.preferredWidth = 38; mle.preferredHeight = 38;
            var markImg = mark.AddComponent<Image>(); markImg.sprite = Rounded(9); markImg.type = Image.Type.Sliced; markImg.color = ColAccent;
            Fill(CreateText(mark, Spec.Monogram, 18, FontStyle.Bold, ColOnAccentTxt, TextAnchor.MiddleCenter).gameObject);

            var bt = new GameObject("BrandText");
            bt.transform.SetParent(brand.transform, false);
            bt.AddComponent<LayoutElement>().flexibleWidth = 1f;
            var btl = bt.AddComponent<VerticalLayoutGroup>();
            btl.childControlWidth = true; btl.childControlHeight = true; btl.childForceExpandWidth = true; btl.childForceExpandHeight = false; btl.spacing = 1;
            CreateText(bt, Spec.ModName, 16, FontStyle.Bold, ColText, TextAnchor.MiddleLeft).gameObject.AddComponent<LayoutElement>().preferredHeight = 17;
            var sub = new GameObject("Sub");
            sub.transform.SetParent(bt.transform, false);
            sub.AddComponent<LayoutElement>().preferredHeight = 15;
            Fill(CreateText(sub, Spec.Subtitle, 13, FontStyle.Normal, ColTextFaint, TextAnchor.MiddleLeft).gameObject);

            AddDivider(rail.transform);

            var labels = new List<string> { "Overview" };
            var monos = new List<string> { "O" };
            foreach (var s in Spec.Screens) { labels.Add(s.Title); monos.Add(string.IsNullOrEmpty(s.Monogram) ? s.Title.Substring(0, 1) : s.Monogram); }
            for (int i = 0; i < labels.Count; i++)
            {
                int idx = i;
                var item = BuildRailItem(idx, labels[i], monos[i], () => SelectScreen(idx));
                item.transform.SetParent(rail.transform, false);
                var le = item.AddComponent<LayoutElement>(); le.preferredHeight = 44; le.flexibleHeight = 0;
            }

            var spacer = new GameObject("Spacer");
            spacer.transform.SetParent(rail.transform, false);
            spacer.AddComponent<LayoutElement>().flexibleHeight = 1f;
            AddDivider(rail.transform);

            var status = new GameObject("Status");
            status.transform.SetParent(rail.transform, false);
            var sle = status.AddComponent<LayoutElement>(); sle.preferredHeight = 26; sle.flexibleHeight = 0;
            var sl = status.AddComponent<HorizontalLayoutGroup>();
            sl.childControlWidth = true; sl.childControlHeight = true; sl.spacing = 7; sl.padding = new RectOffset(6, 0, 0, 0);
            sl.childAlignment = TextAnchor.MiddleLeft; sl.childForceExpandWidth = false; sl.childForceExpandHeight = true;
            var dot = new GameObject("Dot");
            dot.transform.SetParent(status.transform, false);
            var dle = dot.AddComponent<LayoutElement>(); dle.preferredWidth = 6; dle.preferredHeight = 6;
            var dimg = dot.AddComponent<Image>(); dimg.sprite = Rounded(3); dimg.type = Image.Type.Sliced; dimg.color = ColAccent;
            CreateText(status, Spec.MenuKeyLabel() + " menu", 15f, FontStyle.Normal, ColTextFaint, TextAnchor.MiddleLeft).gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            return rail;
        }

        private GameObject BuildRailItem(int index, string label, string monogram, Action onClick)
        {
            var go = new GameObject("Rail_" + label);
            var img = go.AddComponent<Image>();
            img.sprite = Rounded(9); img.type = Image.Type.Sliced; img.color = Color.clear;
            _railBg[index] = img;
            var l = go.AddComponent<HorizontalLayoutGroup>();
            l.childControlWidth = true; l.childControlHeight = true; l.padding = new RectOffset(10, 8, 0, 0); l.spacing = 9;
            l.childAlignment = TextAnchor.MiddleLeft; l.childForceExpandWidth = false; l.childForceExpandHeight = true;

            var bar = new GameObject("Bar");
            bar.transform.SetParent(go.transform, false);
            var barRt = bar.AddComponent<RectTransform>();
            barRt.anchorMin = barRt.anchorMax = new Vector2(0, 0.5f); barRt.pivot = new Vector2(0.5f, 0.5f);
            barRt.sizeDelta = new Vector2(3, 16); barRt.anchoredPosition = new Vector2(-11, 0);
            var barImg = bar.AddComponent<Image>(); barImg.sprite = Rounded(2); barImg.type = Image.Type.Sliced; barImg.color = ColAccent;
            bar.AddComponent<LayoutElement>().ignoreLayout = true;
            bar.SetActive(false);
            _railBars[index] = bar;

            var mono = new GameObject("Mono");
            mono.transform.SetParent(go.transform, false);
            var mle = mono.AddComponent<LayoutElement>(); mle.preferredWidth = 20; mle.preferredHeight = 20;
            var monoImg = mono.AddComponent<Image>(); monoImg.sprite = Rounded(6); monoImg.type = Image.Type.Sliced; monoImg.color = ColBorderSoft;
            _railIcons[index] = monoImg;
            Fill(CreateText(mono, monogram, 13, FontStyle.Bold, ColTextMuted, TextAnchor.MiddleCenter).gameObject);

            var lbl = new GameObject("Label");
            lbl.transform.SetParent(go.transform, false);
            lbl.AddComponent<LayoutElement>().flexibleWidth = 1f;
            var lt = CreateText(lbl, label, 15.5f, FontStyle.Normal, ColTextMuted, TextAnchor.MiddleLeft);
            Fill(lt.gameObject);
            _railTexts[index] = lt;

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => onClick());
            return go;
        }

        private void BuildCategoryCard(Transform parent, string title, string desc, out Text statusText, Action onClick)
        {
            var go = new GameObject("Cat_" + title);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>(); img.sprite = Rounded(11); img.type = Image.Type.Sliced; img.color = ColBorderSoft;
            var fill = AddInsetFill(go, 11, ColRow);
            var l = go.AddComponent<VerticalLayoutGroup>();
            l.childControlWidth = true; l.childControlHeight = true; l.padding = new RectOffset(14, 14, 12, 12); l.spacing = 6;
            l.childForceExpandWidth = true; l.childForceExpandHeight = false;
            CreateText(go, title, 16, FontStyle.Bold, ColText, TextAnchor.MiddleLeft).gameObject.AddComponent<LayoutElement>().preferredHeight = 18;
            var dle = CreateText(go, desc, 13.5f, FontStyle.Normal, ColTextMuted, TextAnchor.UpperLeft).gameObject.AddComponent<LayoutElement>();
            dle.preferredHeight = 44; dle.flexibleHeight = 1f;
            statusText = CreateText(go, "-- active", 16f, FontStyle.Bold, ColAccent, TextAnchor.MiddleLeft);
            // A 16 pt line needs ~20 px; with Truncate overflow Unity would draw nothing at all.
            statusText.verticalOverflow = VerticalWrapMode.Overflow;
            statusText.gameObject.AddComponent<LayoutElement>().preferredHeight = 20;
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = fill;
            SoftTint(btn);
            btn.onClick.AddListener(() => onClick());
        }

        private void BuildFooter(GameObject parent)
        {
            var foot = new GameObject("Footer");
            foot.transform.SetParent(parent.transform, false);
            var fRt = foot.AddComponent<RectTransform>();
            fRt.anchorMin = new Vector2(0, 0); fRt.anchorMax = new Vector2(1, 0); fRt.pivot = new Vector2(0.5f, 0);
            fRt.sizeDelta = new Vector2(0, 52);

            var line = new GameObject("TopLine");
            line.transform.SetParent(foot.transform, false);
            var lRt = line.AddComponent<RectTransform>();
            lRt.anchorMin = new Vector2(0, 1); lRt.anchorMax = new Vector2(1, 1); lRt.pivot = new Vector2(0.5f, 1); lRt.sizeDelta = new Vector2(0, 1);
            line.AddComponent<Image>().color = ColBorderSoft;
            line.AddComponent<LayoutElement>().ignoreLayout = true;

            var l = foot.AddComponent<HorizontalLayoutGroup>();
            l.childControlWidth = true; l.childControlHeight = true; l.padding = new RectOffset(28, 26, 8, 8);
            l.childForceExpandHeight = true; l.childAlignment = TextAnchor.MiddleLeft;

            var ver = new GameObject("Ver");
            ver.transform.SetParent(foot.transform, false);
            ver.AddComponent<LayoutElement>().flexibleWidth = 1f;
            var vt = CreateText(ver, Spec.ModName + "  <color=#8FA3A9>v" + Spec.Version + "</color>", 15f, FontStyle.Normal, ColTextMuted, TextAnchor.MiddleLeft);
            vt.horizontalOverflow = HorizontalWrapMode.Overflow;
            Fill(vt.gameObject);

            var hint = new GameObject("Hint");
            hint.transform.SetParent(foot.transform, false);
            hint.AddComponent<LayoutElement>().preferredWidth = 520;
            string h = "";
            try { h = Spec.FooterHint(); } catch { }
            var ht = CreateText(hint, h, 13f, FontStyle.Normal, ColTextFaint, TextAnchor.MiddleRight);
            ht.horizontalOverflow = HorizontalWrapMode.Overflow;
            Fill(ht.gameObject);
        }

        // ---------------------------------------------------------------- screen + rows
        private GameObject CreateScreenShell(GameObject parent, string title, string desc, string hotkey, out GameObject body)
        {
            var screen = new GameObject("Screen_" + title);
            screen.transform.SetParent(parent.transform, false);
            Fill(screen.AddComponent<RectTransform>());

            var head = new GameObject("Head");
            head.transform.SetParent(screen.transform, false);
            var headRt = head.AddComponent<RectTransform>();
            headRt.anchorMin = new Vector2(0, 1); headRt.anchorMax = new Vector2(1, 1); headRt.pivot = new Vector2(0.5f, 1);
            headRt.sizeDelta = new Vector2(0, 112);
            var hl = head.AddComponent<HorizontalLayoutGroup>();
            hl.childControlWidth = true; hl.childControlHeight = true; hl.padding = new RectOffset(28, 60, 16, 12);
            hl.childForceExpandWidth = false; hl.childForceExpandHeight = true;

            var col = new GameObject("TitleCol");
            col.transform.SetParent(head.transform, false);
            col.AddComponent<LayoutElement>().flexibleWidth = 1f;
            var cl = col.AddComponent<VerticalLayoutGroup>();
            cl.childControlWidth = true; cl.childControlHeight = true; cl.spacing = 3; cl.childForceExpandWidth = true;
            CreateText(col, title, 24, FontStyle.Bold, ColText, TextAnchor.MiddleLeft).gameObject.AddComponent<LayoutElement>().preferredHeight = 30;
            var dle = CreateText(col, desc ?? "", 15, FontStyle.Normal, ColTextMuted, TextAnchor.UpperLeft).gameObject.AddComponent<LayoutElement>();
            dle.preferredHeight = 44; dle.flexibleHeight = 1f;

            if (!string.IsNullOrEmpty(hotkey))
            {
                var hk = new GameObject("Hotkey");
                hk.transform.SetParent(head.transform, false);
                hk.AddComponent<LayoutElement>().preferredWidth = 110;
                var hkl = hk.AddComponent<HorizontalLayoutGroup>();
                hkl.childControlWidth = true; hkl.childControlHeight = true; hkl.childAlignment = TextAnchor.MiddleRight; hkl.spacing = 6;
                hkl.childForceExpandWidth = false; hkl.childForceExpandHeight = true;
                CreateText(hk, "Menu", 13, FontStyle.Normal, ColTextFaint, TextAnchor.MiddleRight).gameObject.AddComponent<LayoutElement>().preferredWidth = 34;
                CreateKeyChip(hk.transform, hotkey);
            }

            var div = new GameObject("Divider");
            div.transform.SetParent(screen.transform, false);
            var dRt = div.AddComponent<RectTransform>();
            dRt.anchorMin = new Vector2(0, 1); dRt.anchorMax = new Vector2(1, 1); dRt.pivot = new Vector2(0.5f, 1);
            dRt.sizeDelta = new Vector2(0, 1); dRt.anchoredPosition = new Vector2(0, -112);
            div.AddComponent<Image>().color = ColBorderSoft;

            var scroll = new GameObject("ScrollArea");
            scroll.transform.SetParent(screen.transform, false);
            var sRt = scroll.AddComponent<RectTransform>();
            sRt.anchorMin = Vector2.zero; sRt.anchorMax = Vector2.one; sRt.offsetMin = new Vector2(28, 20); sRt.offsetMax = new Vector2(-26, -112);
            var vp = new GameObject("Viewport");
            vp.transform.SetParent(scroll.transform, false);
            var vpRt = vp.AddComponent<RectTransform>();
            Fill(vpRt);
            vp.AddComponent<RectMask2D>();

            body = new GameObject("Body");
            body.transform.SetParent(vp.transform, false);
            var bRt = body.AddComponent<RectTransform>();
            bRt.anchorMin = new Vector2(0, 1); bRt.anchorMax = new Vector2(1, 1); bRt.pivot = new Vector2(0.5f, 1);
            bRt.anchoredPosition = Vector2.zero; bRt.sizeDelta = Vector2.zero;
            var bl = body.AddComponent<VerticalLayoutGroup>();
            bl.childControlWidth = true; bl.childControlHeight = true; bl.spacing = 14; bl.childForceExpandWidth = true; bl.childForceExpandHeight = false;
            body.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var sr = scroll.AddComponent<ScrollRect>();
            sr.content = bRt; sr.viewport = vpRt; sr.horizontal = false; sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped; sr.scrollSensitivity = 28f;
            return screen;
        }

        internal void AddGroupLabel(GameObject parent, string text)
        {
            var go = new GameObject("GroupLabel");
            go.transform.SetParent(parent.transform, false);
            go.AddComponent<LayoutElement>().preferredHeight = 16;
            Fill(CreateText(go, text.ToUpperInvariant(), 13, FontStyle.Bold, ColTextFaint, TextAnchor.MiddleLeft).gameObject);
        }

        internal void AddCallout(GameObject parent, string title, string desc)
        {
            var go = new GameObject("Callout");
            go.transform.SetParent(parent.transform, false);
            go.AddComponent<LayoutElement>().preferredHeight = 88;
            var img = go.AddComponent<Image>(); img.sprite = Rounded(11); img.type = Image.Type.Sliced;
            img.color = new Color(ColGold.r, ColGold.g, ColGold.b, 0.12f);
            var l = go.AddComponent<VerticalLayoutGroup>();
            l.childControlWidth = true; l.childControlHeight = true; l.padding = new RectOffset(16, 16, 8, 8); l.spacing = 2;
            l.childForceExpandWidth = true; l.childForceExpandHeight = false;
            var t = CreateText(go, title, 15, FontStyle.Bold, ColGold, TextAnchor.MiddleLeft);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.gameObject.AddComponent<LayoutElement>().preferredHeight = 18;
            CreateText(go, desc, 14, FontStyle.Normal, ColTextMuted, TextAnchor.UpperLeft).gameObject.AddComponent<LayoutElement>().preferredHeight = 46;
        }

        internal GameObject CreateCard(GameObject parent)
        {
            var go = new GameObject("Card");
            go.transform.SetParent(parent.transform, false);
            var img = go.AddComponent<Image>(); img.sprite = Rounded(11); img.type = Image.Type.Sliced; img.color = ColBorderSoft;
            AddInsetFill(go, 11, ColRow);
            var l = go.AddComponent<VerticalLayoutGroup>();
            l.childControlWidth = true; l.childControlHeight = true; l.childForceExpandWidth = true; l.childForceExpandHeight = false;
            go.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            go.AddComponent<LayoutElement>().flexibleHeight = 0f;
            return go;
        }

        internal void AddToggleRow(GameObject card, string mono, string title, string desc, Func<bool> get, Action<bool> set, bool secondary)
        {
            var row = CreateRowShell(card, mono, title, desc, secondary);
            bool initial = false;
            try { initial = get(); } catch { }
            CreateToggleSwitch(row.transform, initial, set, get);
        }

        internal void AddButtonRow(GameObject card, string mono, string title, string desc, string label, Action onClick, bool secondary)
        {
            var row = CreateRowShell(card, mono, title, desc, secondary);
            var b = CreateGhostButton(row.transform, label, onClick);
            b.AddComponent<LayoutElement>().preferredWidth = 170;
        }

        internal void AddStepperRow(GameObject card, string mono, string title, string desc, float min, float max, float step, string suffix, Func<float> get, Action<float> set, bool secondary)
        {
            var row = CreateRowShell(card, mono, title, desc, secondary);
            var st = new GameObject("Stepper");
            st.transform.SetParent(row.transform, false);
            st.AddComponent<LayoutElement>().preferredWidth = 175;
            var sl = st.AddComponent<HorizontalLayoutGroup>();
            sl.childControlWidth = true; sl.childControlHeight = true; sl.spacing = 8; sl.childAlignment = TextAnchor.MiddleRight;
            sl.childForceExpandWidth = false; sl.childForceExpandHeight = true;

            var track = new GameObject("Track");
            track.transform.SetParent(st.transform, false);
            track.AddComponent<LayoutElement>().preferredWidth = 100;
            // The track object is as tall as the row (the slider needs that hit area); only a thin
            // centred line is drawn, so the slider reads as a line with a knob.
            var hit = track.AddComponent<Image>(); hit.color = new Color(0, 0, 0, 0);
            var line = new GameObject("Line");
            line.transform.SetParent(track.transform, false);
            var lineRt = line.AddComponent<RectTransform>();
            lineRt.anchorMin = new Vector2(0, 0.5f); lineRt.anchorMax = new Vector2(1, 0.5f); lineRt.sizeDelta = new Vector2(0, 5);
            var trackImg = line.AddComponent<Image>(); trackImg.sprite = Rounded(2); trackImg.type = Image.Type.Sliced; trackImg.color = ColBorder; trackImg.raycastTarget = false;

            // Unity's Slider stretches fillRect/handleRect to their parent's full height, so each sits
            // in a thin centred area (the same structure as Unity's default slider).
            var fillArea = new GameObject("FillArea");
            fillArea.transform.SetParent(track.transform, false);
            var faRt = fillArea.AddComponent<RectTransform>();
            faRt.anchorMin = new Vector2(0, 0.5f); faRt.anchorMax = new Vector2(1, 0.5f); faRt.sizeDelta = new Vector2(0, 5);
            var fill = new GameObject("Fill");
            fill.transform.SetParent(fillArea.transform, false);
            var fRt = fill.AddComponent<RectTransform>();
            fRt.sizeDelta = Vector2.zero;
            var fImg = fill.AddComponent<Image>(); fImg.sprite = Rounded(2); fImg.type = Image.Type.Sliced; fImg.color = ColAccent;

            var handleArea = new GameObject("HandleArea");
            handleArea.transform.SetParent(track.transform, false);
            var haRt = handleArea.AddComponent<RectTransform>();
            haRt.anchorMin = new Vector2(0, 0.5f); haRt.anchorMax = new Vector2(1, 0.5f); haRt.sizeDelta = new Vector2(-12, 14);
            var thumb = new GameObject("Thumb");
            thumb.transform.SetParent(handleArea.transform, false);
            var tRt = thumb.AddComponent<RectTransform>();
            tRt.sizeDelta = new Vector2(14, 0);
            var tImg = thumb.AddComponent<Image>(); tImg.sprite = Rounded(6); tImg.type = Image.Type.Sliced; tImg.color = ColText;

            var val = new GameObject("Val");
            val.transform.SetParent(st.transform, false);
            val.AddComponent<LayoutElement>().preferredWidth = 56;
            var vt = CreateText(val, "", 14, FontStyle.Normal, ColText, TextAnchor.MiddleRight);
            Fill(vt.gameObject);

            var slider = track.AddComponent<Slider>();
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = min; slider.maxValue = max;
            slider.wholeNumbers = step >= 1f && Mathf.Approximately(step, Mathf.Round(step));
            slider.fillRect = fRt; slider.handleRect = tRt; slider.targetGraphic = tImg;

            string fmt = step < 1f ? "F1" : "F0";
            Action<float> refresh = v => vt.text = v.ToString(fmt, CultureInfo.InvariantCulture) + suffix;
            float initial = min;
            try { initial = get(); } catch { }
            slider.value = initial;
            refresh(initial);
            slider.onValueChanged.AddListener(v =>
            {
                if (step > 0f) v = Mathf.Clamp(Mathf.Round(v / step) * step, min, max);
                set(v);
                refresh(v);
            });
            // Re-read the config when the menu opens: it may have changed in the .cfg or elsewhere.
            _refreshers.Add(() => { float v = get(); slider.SetValueWithoutNotify(v); refresh(v); });
        }

        private readonly List<Action> _refreshers = new List<Action>();

        private void RefreshValues()
        {
            foreach (var r in _refreshers) { try { r(); } catch { } }
        }

        internal void AddHotkeyRow(GameObject card, string key, string desc)
        {
            var row = new GameObject("HkRow");
            row.transform.SetParent(card.transform, false);
            row.AddComponent<LayoutElement>().preferredHeight = 48;
            var l = row.AddComponent<HorizontalLayoutGroup>();
            l.childControlWidth = true; l.childControlHeight = true; l.padding = new RectOffset(18, 18, 8, 8); l.spacing = 14;
            l.childAlignment = TextAnchor.MiddleLeft; l.childForceExpandWidth = false; l.childForceExpandHeight = true;
            int existing = 0;
            foreach (Transform t in card.transform) if (t.name == "HkRow") existing++;
            if (existing > 1) AddRowSeparator(row);

            var chip = new GameObject("Chip");
            chip.transform.SetParent(row.transform, false);
            chip.AddComponent<LayoutElement>().preferredWidth = 110;
            var ci = chip.AddComponent<Image>(); ci.sprite = Rounded(6); ci.type = Image.Type.Sliced; ci.color = ColBorder;
            AddInsetFill(chip, 6, ColRow);
            Fill(CreateText(chip, key, 14f, FontStyle.Bold, ColTextMuted, TextAnchor.MiddleCenter).gameObject);
            CreateText(row, desc, 14, FontStyle.Normal, ColTextMuted, TextAnchor.MiddleLeft).gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
        }

        private GameObject CreateRowShell(GameObject card, string mono, string title, string desc, bool secondary)
        {
            var row = new GameObject("Row");
            row.transform.SetParent(card.transform, false);
            row.AddComponent<RectTransform>();
            row.AddComponent<LayoutElement>().preferredHeight = 72;
            var l = row.AddComponent<HorizontalLayoutGroup>();
            l.childControlWidth = true; l.childControlHeight = true; l.padding = new RectOffset(18, 18, 12, 12); l.spacing = 16;
            l.childAlignment = TextAnchor.MiddleLeft; l.childForceExpandWidth = false; l.childForceExpandHeight = true;
            int existing = 0;
            foreach (Transform t in card.transform) if (t.name == "Row") existing++;
            if (existing > 1) AddRowSeparator(row);

            var icon = new GameObject("Icon");
            icon.transform.SetParent(row.transform, false);
            icon.AddComponent<LayoutElement>().preferredWidth = 40;
            var ii = icon.AddComponent<Image>(); ii.sprite = Rounded(11); ii.type = Image.Type.Sliced; ii.color = ColPanel2;
            Fill(CreateText(icon, mono, 14, FontStyle.Bold, secondary ? ColGold : ColAccent, TextAnchor.MiddleCenter).gameObject);

            var tc = new GameObject("Text");
            tc.transform.SetParent(row.transform, false);
            tc.AddComponent<LayoutElement>().flexibleWidth = 1f;
            var tl = tc.AddComponent<VerticalLayoutGroup>();
            tl.childControlWidth = true; tl.childControlHeight = true; tl.childForceExpandWidth = true; tl.spacing = 2; tl.childAlignment = TextAnchor.MiddleLeft;
            CreateText(tc, title, 18, FontStyle.Bold, ColText, TextAnchor.MiddleLeft).gameObject.AddComponent<LayoutElement>().preferredHeight = 24;
            CreateText(tc, desc, 14, FontStyle.Normal, ColTextMuted, TextAnchor.UpperLeft).gameObject.AddComponent<LayoutElement>().preferredHeight = 34;
            return row;
        }

        private void AddRowSeparator(GameObject row)
        {
            var sep = new GameObject("Sep");
            sep.transform.SetParent(row.transform, false);
            sep.transform.SetAsFirstSibling();
            var rt = sep.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(1, 1); rt.pivot = new Vector2(0.5f, 1); rt.sizeDelta = new Vector2(0, 1);
            sep.AddComponent<Image>().color = ColBorderSoft;
            sep.AddComponent<LayoutElement>().ignoreLayout = true;
        }

        private const float SwitchW = 48, SwitchH = 27, KnobSize = 21, KnobMargin = 3;

        private void CreateToggleSwitch(Transform parent, bool initial, Action<bool> onChange, Func<bool> get)
        {
            var go = new GameObject("Switch");
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>().sizeDelta = new Vector2(SwitchW, SwitchH);
            var le = go.AddComponent<LayoutElement>(); le.preferredWidth = SwitchW; le.preferredHeight = SwitchH;
            var track = go.AddComponent<Image>(); track.sprite = Rounded((int)(SwitchH / 2)); track.type = Image.Type.Sliced;
            track.color = initial ? ColAccent : ColBorder;

            var knob = new GameObject("Knob");
            knob.transform.SetParent(go.transform, false);
            var kRt = knob.AddComponent<RectTransform>();
            kRt.anchorMin = kRt.anchorMax = new Vector2(0, 0.5f); kRt.pivot = new Vector2(0, 0.5f); kRt.sizeDelta = new Vector2(KnobSize, KnobSize);
            kRt.anchoredPosition = new Vector2(initial ? SwitchW - KnobSize - KnobMargin : KnobMargin, 0);
            var ki = knob.AddComponent<Image>(); ki.sprite = Rounded((int)(KnobSize / 2)); ki.type = Image.Type.Sliced; ki.color = ColBg;

            bool state = initial;
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = track;
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() =>
            {
                state = !state;
                try { onChange(state); } catch (Exception e) { Debug.LogError("[" + Spec.ModName + "] toggle failed: " + e); }
                StartCoroutine(AnimateSwitch(kRt, track, state));
            });
            _refreshers.Add(() =>
            {
                state = get();
                kRt.anchoredPosition = new Vector2(state ? SwitchW - KnobSize - KnobMargin : KnobMargin, 0);
                track.color = state ? ColAccent : ColBorder;
            });
        }

        private IEnumerator AnimateSwitch(RectTransform knob, Image track, bool on)
        {
            float t = 0f, dur = 0.12f, fromX = knob.anchoredPosition.x, toX = on ? SwitchW - KnobSize - KnobMargin : KnobMargin;
            Color fromC = track.color, toC = on ? ColAccent : ColBorder;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / dur);
                knob.anchoredPosition = new Vector2(Mathf.Lerp(fromX, toX, k), 0);
                track.color = Color.Lerp(fromC, toC, k);
                yield return null;
            }
            knob.anchoredPosition = new Vector2(toX, 0);
            track.color = toC;
        }

        private GameObject CreateGhostButton(Transform parent, string label, Action onClick)
        {
            var go = new GameObject("GhostBtn");
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>(); img.sprite = Rounded(8); img.type = Image.Type.Sliced; img.color = ColBorder;
            var fill = AddInsetFill(go, 8, ColPanel2);
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = fill;
            SoftTint(btn);
            btn.onClick.AddListener(() => { try { onClick(); } catch (Exception e) { Debug.LogError("[" + Spec.ModName + "] button failed: " + e); } });
            Fill(CreateText(go, label, 15f, FontStyle.Bold, ColText, TextAnchor.MiddleCenter).gameObject);
            return go;
        }

        private void CreateKeyChip(Transform parent, string text)
        {
            var go = new GameObject("Chip");
            go.transform.SetParent(parent, false);
            go.AddComponent<LayoutElement>().preferredWidth = Mathf.Max(36, text.Length * 10 + 16);
            var img = go.AddComponent<Image>(); img.sprite = Rounded(5); img.type = Image.Type.Sliced; img.color = ColBorder;
            AddInsetFill(go, 5, ColRow);
            Fill(CreateText(go, text, 16f, FontStyle.Bold, ColTextMuted, TextAnchor.MiddleCenter).gameObject);
        }

        private void AddDivider(Transform parent)
        {
            var go = new GameObject("Divider");
            go.transform.SetParent(parent, false);
            go.AddComponent<LayoutElement>().preferredHeight = 1;
            go.AddComponent<Image>().color = ColBorderSoft;
        }

        // ---------------------------------------------------------------- primitives
        // Hover/press tints relative to white: the graphic keeps its own colour normally and gets a
        // little brighter on hover (multiplier > 1), a little darker when pressed.
        private static void SoftTint(Button btn)
        {
            var cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1f, 1f, 1f);
            cb.selectedColor = Color.white;
            cb.pressedColor = new Color(0.75f, 0.75f, 0.75f);
            cb.colorMultiplier = 1f;
            btn.colors = cb;
            // Brighten on hover without exceeding Unity's clamp: swap to a lighter colour instead.
            var trig = btn.gameObject.AddComponent<UnityEngine.EventSystems.EventTrigger>();
            var g = btn.targetGraphic;
            Color baseC = g.color, hoverC = Color.Lerp(baseC, ColAccent, 0.18f);
            var enter = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ => g.color = hoverC);
            var exit = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerExit };
            exit.callback.AddListener(_ => g.color = baseC);
            trig.triggers.Add(enter);
            trig.triggers.Add(exit);
        }

        private static readonly Dictionary<int, Sprite> _rounded = new Dictionary<int, Sprite>();

        internal static Sprite Rounded(int radius)
        {
            radius = Mathf.Max(2, radius);
            Sprite cached;
            if (_rounded.TryGetValue(radius, out cached) && cached != null) return cached;
            int size = radius * 2 + 4;
            var tex = new Texture2D(size, size, TextureFormat.ARGB32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    bool cx = x < radius || x >= size - radius, cy = y < radius || y >= size - radius;
                    float a = 1f;
                    if (cx && cy)
                    {
                        float ox = x < radius ? radius : size - radius - 1, oy = y < radius ? radius : size - radius - 1;
                        a = Mathf.Clamp01(radius - Mathf.Sqrt((x - ox) * (x - ox) + (y - oy) * (y - oy)) + 0.5f);
                    }
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            tex.Apply();
            var s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
            s.name = "Kit_Rounded_" + radius;
            _rounded[radius] = s;
            return s;
        }

        private Image AddInsetFill(GameObject go, int radius, Color c, float inset = 1.5f)
        {
            var f = new GameObject("Fill");
            f.transform.SetParent(go.transform, false);
            f.transform.SetAsFirstSibling();
            var rt = f.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = new Vector2(inset, inset); rt.offsetMax = new Vector2(-inset, -inset);
            var img = f.AddComponent<Image>(); img.sprite = Rounded(radius); img.type = Image.Type.Sliced; img.color = c; img.raycastTarget = false;
            f.AddComponent<LayoutElement>().ignoreLayout = true;
            return img;
        }

        private Font GameFont()
        {
            if (_gameFont != null) return _gameFont;
            try { _gameFont = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI Semibold", "Segoe UI", "Arial", "Tahoma" }, 24); } catch { }
            if (_gameFont == null)
                foreach (var t in Resources.FindObjectsOfTypeAll<Text>()) if (t != null && t.font != null) { _gameFont = t.font; break; }
            if (_gameFont == null) _gameFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
            return _gameFont;
        }

        private Text CreateText(GameObject parent, string text, float size, FontStyle style, Color color, TextAnchor align)
        {
            var go = new GameObject("Text");
            go.transform.SetParent(parent.transform, false);
            var t = go.AddComponent<Text>();
            t.text = text; t.font = GameFont(); t.fontSize = Mathf.RoundToInt(size); t.fontStyle = style; t.color = color;
            t.alignment = align; t.raycastTarget = false; t.supportRichText = true; t.horizontalOverflow = HorizontalWrapMode.Wrap;
            return t;
        }

        private static void Fill(GameObject go) { Fill(go.GetComponent<RectTransform>() ?? go.AddComponent<RectTransform>()); }
        private static void Fill(RectTransform rt) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero; }

        private static void SetLayerRecursively(GameObject o, int layer)
        {
            if (o == null) return;
            o.layer = layer;
            for (int i = 0; i < o.transform.childCount; i++) SetLayerRecursively(o.transform.GetChild(i).gameObject, layer);
        }
    }
}
