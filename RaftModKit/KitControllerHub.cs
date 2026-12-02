using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace RaftModKit
{
    // ============================================================================
    //  CONTROLLER HUB  -  one gamepad entry point for every Konduri mod menu.
    //    L3 + R3 (both sticks pressed together)
    //        -> opens the "Konduri Mods" picker listing the installed mods' menus
    //           (with only one Konduri mod installed it opens that menu directly)
    //        -> pressed again: closes the picker or whichever Konduri menu is open
    //    B   -> closes the picker or the open Konduri menu
    //  The combo works in a world only (the main menu has no gamepad cursor).
    //  In the picker and in the menus Raft's own gamepad cursor does the rest: the left stick
    //  moves it, A clicks and the right stick scrolls. The picker's rows are Raft cursor magnets
    //  on the PauseMenu layer (as in Raft's pause menu), so the D-pad and the stick snap between them.
    //  While any Konduri menu or the picker is open, uGUI navigation events are switched off: Raft's UI
    //  map binds the left stick to Navigate and A to Submit, so a button selected by an earlier click
    //  would otherwise be moved around by the stick and pressed again by A ("A presses something else").
    //
    //  Every mod compiles its own copy of this file (the older mods don't use RaftModKit).
    //  The copies meet in one list kept in AppDomain data. It holds only mscorlib types, so it
    //  works across assemblies and with any mix of mods installed. The copy with the highest
    //  ImplVersion (the first registered on a tie) handles the combo and draws the picker;
    //  every copy closes its own mod's menu on B.
    //  Keep the copies identical apart from the namespace and class names.
    // ============================================================================
    public static class KitControllerHub
    {
        const string RegistryKey = "Konduri.ControllerHub.v1";
        const string PickerOpenKey = "Konduri.ControllerHub.v1.PickerOpen";
        const int ImplVersion = 1;

        // Entry layout (object[]), shared by every copy. Only append fields, never reorder:
        //  0 string id   1 string display name   2 Func<string> keyboard hint
        //  3 Func<bool> isOpen   4 Action open   5 Action close   6 Func<bool> enabled   7 int implVersion
        const int F_Id = 0, F_Name = 1, F_Hint = 2, F_IsOpen = 3, F_Open = 4, F_Close = 5, F_Enabled = 6, F_Version = 7;

        static object[] _mine;
        static string _tag = "[Controller Hub]";

        /// <summary>True while the picker is on screen (whichever mod draws it).</summary>
        public static bool PickerOpen
        {
            get { object o = AppDomain.CurrentDomain.GetData(PickerOpenKey); return o is bool && (bool)o; }
            private set { AppDomain.CurrentDomain.SetData(PickerOpenKey, value); }
        }

        /// <summary>Id of the mod whose copy runs the combo and the picker.</summary>
        public static string LeaderId
        {
            get { var l = Leader(Registry(false)); return l != null ? l[F_Id] as string : ""; }
        }

        /// <summary>One line for logs and the Test Bridge: leader, picker state and every registered menu.</summary>
        public static string State
        {
            get
            {
                var list = Registry(false);
                if (list == null) return "no hub";
                var parts = new List<string>();
                foreach (var e in list)
                {
                    if (!Valid(e)) continue;
                    parts.Add((e[F_Id] as string) + (Flag(e, F_Enabled) ? "" : "(off)") + (Flag(e, F_IsOpen) ? "=OPEN" : "=closed"));
                }
                string input = "";
                try { input += " activeMenu=" + CanvasHelper.ActiveMenu; } catch { }
                try
                {
                    var pi = CustomInputConfig.Instance != null ? CustomInputConfig.Instance.PlayerInput : null;
                    if (pi != null) input += " map=" + (pi.currentActionMap != null ? pi.currentActionMap.name : "-") + " scheme=" + pi.currentControlScheme;
                }
                catch { }
                try { input += " pad=" + (Gamepad.current != null ? Gamepad.current.layout : "none") + " cursorLock=" + Cursor.lockState; } catch { }
                try { var es = EventSystem.current; input += " nav=" + (es != null ? es.sendNavigationEvents.ToString() : "-"); } catch { }
                return "leader=" + LeaderId + " picker=" + (PickerOpen ? "OPEN" : "closed") + " menus: " + string.Join(", ", parts.ToArray()) + " |" + input;
            }
        }

        /// <summary>Adds this mod's menu to the hub. Call once at startup; the delegates are read every time they are needed.</summary>
        public static void Register(string id, string displayName, Func<string> keyHint, Func<bool> isOpen, Action open, Action close, Func<bool> enabled)
        {
            if (_mine != null) return;
            _tag = "[" + displayName + "]";
            _mine = new object[] { id, displayName, keyHint, isOpen, open, close, enabled, ImplVersion };
            var list = Registry(true);
            for (int i = list.Count - 1; i >= 0; i--)
                if (list[i] != null && list[i].Length > F_Id && (list[i][F_Id] as string) == id) list.RemoveAt(i);
            list.Add(_mine);

            var go = new GameObject(id + "_ControllerHub");
            go.hideFlags = HideFlags.HideAndDontSave;
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<KitControllerHubRunner>();
            Debug.Log(_tag + " Controller menu registered with the Konduri controller hub (L3 + R3, B closes).");
        }

        // ---------------------------------------------------------------- registry helpers
        static List<object[]> Registry(bool create)
        {
            var list = AppDomain.CurrentDomain.GetData(RegistryKey) as List<object[]>;
            if (list == null && create) { list = new List<object[]>(); AppDomain.CurrentDomain.SetData(RegistryKey, list); }
            return list;
        }

        static bool Valid(object[] e) { return e != null && e.Length > F_Version; }
        static int Version(object[] e) { return Valid(e) && e[F_Version] is int ? (int)e[F_Version] : 0; }
        static string Name(object[] e) { return Valid(e) ? (e[F_Name] as string ?? "") : ""; }

        static bool Flag(object[] e, int field)
        {
            try { var f = e[field] as Func<bool>; return f != null && f(); }
            catch { return false; }
        }

        static string Hint(object[] e)
        {
            try { var f = e[F_Hint] as Func<string>; return f != null ? (f() ?? "") : ""; }
            catch { return ""; }
        }

        static void Run(object[] e, int field)
        {
            try { var a = e[field] as Action; if (a != null) a(); }
            catch (Exception ex) { Debug.LogWarning(_tag + " controller hub: " + Name(e) + " call failed: " + ex.Message); }
        }

        static object[] Leader(List<object[]> list)
        {
            if (list == null) return null;
            object[] best = null;
            int bestV = int.MinValue;
            foreach (var e in list)
            {
                if (!Valid(e)) continue;
                int v = Version(e);
                if (v > bestV) { bestV = v; best = e; }
            }
            return best;
        }

        static bool AnyMenuOpen(List<object[]> list)
        {
            foreach (var e in list) if (Valid(e) && Flag(e, F_IsOpen)) return true;
            return false;
        }

        static List<object[]> EnabledEntries(List<object[]> list)
        {
            var res = new List<object[]>();
            foreach (var e in list) if (Valid(e) && Flag(e, F_Enabled)) res.Add(e);
            res.Sort((a, b) => string.Compare(Name(a), Name(b), StringComparison.OrdinalIgnoreCase));
            return res;
        }

        // ---------------------------------------------------------------- game state helpers
        static Network_Player LocalPlayer()
        {
            try { var net = ComponentManager<Raft_Network>.Value; return net != null ? net.GetLocalPlayer() : null; }
            catch { return null; }
        }

        static bool InWorld()
        {
            try
            {
                if (LoadSceneManager.IsLoadingScene || !LoadSceneManager.IsGameSceneLoaded) return false;
                if (SaveAndLoad.IsGameLoading) return false;
                return LocalPlayer() != null;
            }
            catch { return false; }
        }

        static bool CanOpenNow()
        {
            // Only in a world: Raft's gamepad cursor (left stick + A) exists only there. The main menu drives the
            // pad through button selection instead, so neither the picker nor the mod menus could be used by pad.
            if (!InWorld()) return false;
            try { if (ChatTextFieldController.IsChatWindowSelected) return false; } catch { }
            // Never on top of the inventory, a chest, the pause menu, a cutscene or the death screen.
            try { return CanvasHelper.ActiveMenu == MenuType.None; } catch { return true; }
        }

        static bool ComboPressed(Gamepad pad)
        {
            bool both = pad.leftStickButton.isPressed && pad.rightStickButton.isPressed;
            bool fresh = pad.leftStickButton.wasPressedThisFrame || pad.rightStickButton.wasPressedThisFrame;
            return both && fresh;
        }

        // ---------------------------------------------------------------- per-frame (every copy)
        static float _lastCombo;

        internal static void Tick()
        {
            if (_mine == null) return;
            var list = Registry(false);
            if (list == null) return;
            var pad = Gamepad.current;

            // Every copy: B closes this mod's own menu.
            if (pad != null && pad.buttonEast.wasPressedThisFrame && Flag(_mine, F_Enabled) && Flag(_mine, F_IsOpen))
            {
                Run(_mine, F_Close);
                Debug.Log(_tag + " menu closed with B (controller).");
            }

            if (!ReferenceEquals(Leader(list), _mine))
            {
                if (PickerVisible) HidePicker(true);   // a newer hub copy took over
                return;
            }
            LeaderTick(list, pad);
        }

        static void LeaderTick(List<object[]> list, Gamepad pad)
        {
            NavigationGuard(PickerVisible || AnyMenuOpen(list));

            if (PickerVisible)
            {
                bool handled = PickerTick(list, pad);
                if (handled) return;
            }

            if (pad == null || !ComboPressed(pad)) return;
            if (Time.unscaledTime - _lastCombo < 0.25f) return;
            _lastCombo = Time.unscaledTime;

            if (PickerVisible) { HidePicker(true); Debug.Log(_tag + " Konduri Mods picker closed (L3 + R3)."); return; }

            bool closed = false;
            foreach (var e in list)
                if (Valid(e) && Flag(e, F_Enabled) && Flag(e, F_IsOpen)) { Run(e, F_Close); closed = true; Debug.Log(_tag + " " + Name(e) + " menu closed (L3 + R3)."); }
            if (closed) return;

            if (!CanOpenNow()) return;
            var entries = EnabledEntries(list);
            if (entries.Count == 0) return;
            if (entries.Count == 1)
            {
                Run(entries[0], F_Open);
                Debug.Log(_tag + " " + Name(entries[0]) + " menu opened (L3 + R3, only Konduri mod).");
                return;
            }
            ShowPicker(entries);
        }

        // ---------------------------------------------------------------- navigation guard
        // Raft's in-game menus use only the gamepad cursor (click = A on the virtual mouse). The UI action
        // map also sends Navigate (left stick, D-pad) and Submit (A) to whatever button is selected, and a
        // click selects the button. In the mod menus that made one A press act twice, or press a different
        // button the stick had moved the hidden selection to (such as the close button).
        static bool _navOff, _navPrev = true;
        static EventSystem _navEs;

        static void NavigationGuard(bool menuOpen)
        {
            try
            {
                if (menuOpen && !_navOff)
                {
                    var es = EventSystem.current;
                    if (es == null) return;
                    _navEs = es;
                    _navPrev = es.sendNavigationEvents;
                    es.sendNavigationEvents = false;
                    var sel = es.currentSelectedGameObject;
                    if (sel != null && sel.GetComponent<InputField>() == null) es.SetSelectedGameObject(null);
                    _navOff = true;
                }
                else if (!menuOpen && _navOff)
                {
                    if (_navEs != null) _navEs.sendNavigationEvents = _navPrev;
                    _navOff = false;
                    _navEs = null;
                }
            }
            catch { }
        }

        // ================================================================ picker
        static float _shownAt;
        static GameObject _canvasGO, _rootGO, _panelGO, _listGO;
        static Font _font;
        static readonly List<UiMagnet> _magnets = new List<UiMagnet>();
        static bool _setCheat, _layerSwitched;
        static GamepadCursor _cursor;
        static GamepadCursorLayer _prevLayer = GamepadCursorLayer.Inventory;
        static FieldInfo _layerDataField;
        // While the picker is open Raft's gamepad cursor uses this layer, like Raft's own pause menu does:
        // the D-pad and the stick then snap between the picker rows only, never to the hotbar slots.
        const GamepadCursorLayer PickerLayer = GamepadCursorLayer.PauseMenu;

        static bool PickerVisible { get { return _rootGO != null && _rootGO.activeSelf; } }

        static readonly Color ColBg = new Color32(0x0F, 0x15, 0x18, 0xFF);
        static readonly Color ColPanel = new Color32(0x16, 0x1F, 0x24, 0xFF);
        static readonly Color ColRow = new Color32(0x1A, 0x24, 0x2A, 0xFF);
        static readonly Color ColRowHover = new Color32(0x1E, 0x45, 0x40, 0xFF);
        static readonly Color ColRowPress = new Color32(0x2F, 0xC7, 0xB0, 0xFF);
        static readonly Color ColBorder = new Color32(0x26, 0x33, 0x3B, 0xFF);
        static readonly Color ColText = new Color32(0xEA, 0xF3, 0xF1, 0xFF);
        static readonly Color ColTextMuted = new Color32(0x8F, 0xA3, 0xA9, 0xFF);
        static readonly Color ColAccent = new Color32(0x2F, 0xC7, 0xB0, 0xFF);

        // Returns true when the frame's input was used up by the picker.
        static bool PickerTick(List<object[]> list, Gamepad pad)
        {
            // A Konduri menu came up some other way (keyboard, mouse): get out of its way.
            if (AnyMenuOpen(list)) { HidePicker(false); return false; }
            if (!InWorld()) { HidePicker(true); return true; }   // leaving the world

            MenuType am = MenuType.Cheat;
            try { am = CanvasHelper.ActiveMenu; } catch { }
            if (am != MenuType.Cheat && am != MenuType.None) { HidePicker(false); return true; }   // death screen, cutscene...
            if (am == MenuType.None) { try { CanvasHelper.ActiveMenu = MenuType.Cheat; _setCheat = true; } catch { } }

            KeepCursorFree();

            if (Input.GetKeyDown(KeyCode.Escape)) { HidePicker(true); return true; }
            if (pad != null && pad.buttonEast.wasPressedThisFrame) { HidePicker(true); Debug.Log(_tag + " Konduri Mods picker closed with B."); return true; }
            return false;
        }

        static void ShowPicker(List<object[]> entries)
        {
            EnsureCanvas();
            BuildRows(entries);
            _rootGO.SetActive(true);   // also registers the rows' UiMagnets with Raft's gamepad cursor
            PickerOpen = true;
            _shownAt = Time.unscaledTime;
            NavigationGuard(true);

            EnsureEventSystem();
            try { var cic = CustomInputConfig.Instance; if (cic != null) { cic.EnableInput(); cic.SwitchCurrentActionMap("UI"); } } catch { }
            _setCheat = false;
            try { if (CanvasHelper.ActiveMenu == MenuType.None) { CanvasHelper.ActiveMenu = MenuType.Cheat; _setCheat = true; } } catch { }
            try { var np = LocalPlayer(); if (np != null && np.PlayerScript != null) np.PlayerScript.SetLockMouseLook(true); } catch { }
            KeepCursorFree();

            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(_panelGO.GetComponent<RectTransform>());

            // Same as PauseMenu.Pause(): switch the cursor layer and start on the first entry.
            try
            {
                _cursor = GameCursor();
                if (_cursor != null)
                {
                    _prevLayer = CurrentLayer(_cursor);
                    _cursor.SetLayer(PickerLayer);
                    _layerSwitched = true;
                    if (_magnets.Count > 0 && _magnets[0] != null) _cursor.FocusMagnet(_magnets[0]);
                }
            }
            catch (Exception ex) { Debug.LogWarning(_tag + " controller hub: gamepad cursor setup failed: " + ex.Message); }
            Debug.Log(_tag + " Konduri Mods picker opened (" + entries.Count + " mods).");
        }

        static void HidePicker(bool restoreGame)
        {
            bool was = PickerVisible;
            if (_rootGO != null) _rootGO.SetActive(false);   // the rows' UiMagnets unregister themselves
            PickerOpen = false;
            if (_layerSwitched)
            {
                _layerSwitched = false;
                try { if (_cursor != null) _cursor.SetLayer(_prevLayer); } catch { }
            }
            if (!was) return;

            try { var np = LocalPlayer(); if (np != null && np.PlayerScript != null) np.PlayerScript.SetLockMouseLook(false); } catch { }
            if (restoreGame) RestoreGame();
            else _setCheat = false;
        }

        // Gives input back to the game, unless a Konduri menu is now open (it owns the state then).
        static void RestoreGame()
        {
            var list = Registry(false);
            if (list != null && AnyMenuOpen(list)) { _setCheat = false; return; }

            bool inGame = InWorld();
            try { if (_setCheat && CanvasHelper.ActiveMenu == MenuType.Cheat) CanvasHelper.ActiveMenu = MenuType.None; } catch { }
            _setCheat = false;
            try { var cic = CustomInputConfig.Instance; if (cic != null) cic.SwitchCurrentActionMap(inGame ? "Player" : "UI"); } catch { }
            try { Helper.SetCursorVisibleAndLockState(!inGame, inGame ? CursorLockMode.Locked : CursorLockMode.None); }
            catch { Cursor.lockState = inGame ? CursorLockMode.Locked : CursorLockMode.None; Cursor.visible = !inGame; }
        }

        static void Pick(object[] e)
        {
            // A click left over from the button press that opened the picker is not a choice.
            if (Time.unscaledTime - _shownAt < 0.3f) { Debug.Log(_tag + " Konduri Mods picker: ignored a click on " + Name(e) + " right after opening."); return; }
            bool setCheat = _setCheat;
            HidePicker(false);
            Run(e, F_Open);
            Debug.Log(_tag + " Konduri Mods picker: opened " + Name(e) + ".");
            // The menu didn't come up (e.g. it failed to build): don't leave the player stuck in UI mode.
            if (!Flag(e, F_IsOpen)) { _setCheat = setCheat; RestoreGame(); }
        }

        static void KeepCursorFree()
        {
            Cursor.lockState = CursorLockMode.None;
            // The OS pointer only for a mouse: with a gamepad Raft draws its own cursor and hides the OS one.
            bool gamepad = false;
            try { gamepad = CustomInputConfig.Instance != null && CustomInputConfig.Instance.Gamepad; } catch { }
            Cursor.visible = !gamepad;
            try { Helper.CursorVisible = true; Helper.SetCursorLockState(CursorLockMode.None); } catch { }
        }

        static void EnsureEventSystem()
        {
            try
            {
                var es = EventSystem.current;
                if (es == null)
                {
                    es = UnityEngine.Object.FindObjectOfType<EventSystem>();
                    if (es != null) EventSystem.current = es;
                }
                if (es != null)
                {
                    if (!es.enabled) es.enabled = true;
                    if (!es.gameObject.activeInHierarchy) es.gameObject.SetActive(true);
                    es.SetSelectedGameObject(null);
                }
            }
            catch { }
        }

        static GamepadCursor GameCursor()
        {
            var ch = ComponentManager<CanvasHelper>.Value;
            return ch != null ? ch.GetComponent<GamepadCursor>() : null;
        }

        // GamepadCursor keeps its layer in a private field; Raft's own menus always go back to Inventory.
        static GamepadCursorLayer CurrentLayer(GamepadCursor c)
        {
            try
            {
                if (_layerDataField == null)
                    _layerDataField = typeof(GamepadCursor).GetField("currentLayerData", BindingFlags.Instance | BindingFlags.NonPublic);
                object data = _layerDataField != null ? _layerDataField.GetValue(c) : null;
                var lf = data != null ? data.GetType().GetField("layer") : null;
                if (lf != null) return (GamepadCursorLayer)lf.GetValue(data);
            }
            catch { }
            return GamepadCursorLayer.Inventory;
        }

        // ---------------------------------------------------------------- picker construction
        static void EnsureCanvas()
        {
            if (_canvasGO != null && _rootGO != null) return;
            int uiLayer = LayerMask.NameToLayer("UI") >= 0 ? LayerMask.NameToLayer("UI") : 5;

            _canvasGO = new GameObject("KonduriControllerHub_Canvas");
            _canvasGO.hideFlags = HideFlags.HideAndDontSave;
            _canvasGO.layer = uiLayer;
            UnityEngine.Object.DontDestroyOnLoad(_canvasGO);
            var canvas = _canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 32700;   // 16-bit: anything above 32767 wraps negative, under Raft's UI
            var scaler = _canvasGO.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            _canvasGO.AddComponent<GraphicRaycaster>();

            _rootGO = NewUI("Root", _canvasGO.transform, uiLayer);
            Stretch(_rootGO);
            _rootGO.SetActive(false);

            // Dimmer (a sibling of the panel, so clicks on the panel don't bubble up to it): a click outside closes.
            var dim = NewUI("Dimmer", _rootGO.transform, uiLayer);
            Stretch(dim);
            var dimImg = dim.AddComponent<Image>();
            dimImg.color = new Color(0f, 0f, 0f, 0.55f);
            var dimBtn = dim.AddComponent<Button>();
            dimBtn.transition = Selectable.Transition.None;
            dimBtn.navigation = new Navigation { mode = Navigation.Mode.None };
            dimBtn.onClick.AddListener(() => HidePicker(true));

            _panelGO = NewUI("Panel", _rootGO.transform, uiLayer);
            var prt = _panelGO.GetComponent<RectTransform>();
            prt.anchorMin = prt.anchorMax = prt.pivot = new Vector2(0.5f, 0.5f);
            prt.sizeDelta = new Vector2(560, 0);
            var pImg = _panelGO.AddComponent<Image>();
            pImg.sprite = Rounded(14); pImg.type = Image.Type.Sliced; pImg.color = ColBorder;
            AddFill(_panelGO, 14, ColPanel);
            var v = _panelGO.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(28, 28, 26, 22);
            v.spacing = 10;
            v.childControlWidth = true; v.childControlHeight = true;
            v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            var fit = _panelGO.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var accent = NewUI("Accent", _panelGO.transform, uiLayer);
            var aImg = accent.AddComponent<Image>(); aImg.color = ColAccent; aImg.raycastTarget = false;
            var aLe = accent.AddComponent<LayoutElement>(); aLe.preferredHeight = 3; aLe.preferredWidth = 48; aLe.flexibleWidth = 0;

            AddText(_panelGO, "Konduri Mods", 30, FontStyle.Bold, ColText, TextAnchor.MiddleLeft, 40);
            AddText(_panelGO, "Choose a mod's settings menu", 17, FontStyle.Normal, ColTextMuted, TextAnchor.MiddleLeft, 26);

            _listGO = NewUI("List", _panelGO.transform, uiLayer);
            var lv = _listGO.AddComponent<VerticalLayoutGroup>();
            lv.spacing = 8; lv.padding = new RectOffset(0, 0, 8, 8);
            lv.childControlWidth = true; lv.childControlHeight = true;
            lv.childForceExpandWidth = true; lv.childForceExpandHeight = false;

            AddText(_panelGO, "A  Open        B  Close        L3 + R3  Close", 15, FontStyle.Normal, ColTextMuted, TextAnchor.MiddleCenter, 24);
        }

        static void BuildRows(List<object[]> entries)
        {
            _magnets.Clear();
            for (int i = _listGO.transform.childCount - 1; i >= 0; i--)
            {
                var child = _listGO.transform.GetChild(i).gameObject;
                child.SetActive(false);
                UnityEngine.Object.Destroy(child);
            }

            int layer = _listGO.layer;
            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                var row = NewUI("Row_" + (entry[F_Id] as string), _listGO.transform, layer);
                var le = row.AddComponent<LayoutElement>(); le.preferredHeight = 62;
                var img = row.AddComponent<Image>();
                img.sprite = Rounded(10); img.type = Image.Type.Sliced; img.color = Color.white;
                var btn = row.AddComponent<Button>();
                btn.targetGraphic = img;
                // No UI navigation: a selected button would also fire on A (Submit) next to the cursor's click.
                btn.navigation = new Navigation { mode = Navigation.Mode.None };
                var cb = btn.colors;
                cb.normalColor = ColRow; cb.highlightedColor = ColRowHover; cb.pressedColor = ColRowPress;
                cb.selectedColor = ColRow; cb.disabledColor = ColRow; cb.colorMultiplier = 1f; cb.fadeDuration = 0.06f;
                btn.colors = cb;
                btn.onClick.AddListener(() => Pick(entry));

                // A Raft cursor magnet (registered when the picker shows): the D-pad and the stick snap to it.
                var magnet = row.AddComponent<UiMagnet>();
                magnet.Layer = PickerLayer;
                magnet.Radius = 70f;
                magnet.AllowDPad = true;
                magnet.AllowStick = true;
                _magnets.Add(magnet);

                var name = AddText(row, Name(entry), 22, FontStyle.Bold, ColText, TextAnchor.MiddleLeft, 0);
                var nrt = name.GetComponent<RectTransform>();
                nrt.anchorMin = new Vector2(0, 0); nrt.anchorMax = new Vector2(1, 1); nrt.offsetMin = new Vector2(22, 0); nrt.offsetMax = new Vector2(-120, 0);
                name.GetComponent<LayoutElement>().ignoreLayout = true;

                string hint = Hint(entry);
                var key = AddText(row, hint.Length > 0 ? "Key: " + hint : "", 16, FontStyle.Normal, ColTextMuted, TextAnchor.MiddleRight, 0);
                var krt = key.GetComponent<RectTransform>();
                krt.anchorMin = new Vector2(0, 0); krt.anchorMax = new Vector2(1, 1); krt.offsetMin = new Vector2(22, 0); krt.offsetMax = new Vector2(-22, 0);
                key.GetComponent<LayoutElement>().ignoreLayout = true;

            }
        }

        static GameObject NewUI(string name, Transform parent, int layer)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = layer;
            go.transform.SetParent(parent, false);
            return go;
        }

        static void Stretch(GameObject go)
        {
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        }

        static Text AddText(GameObject parent, string text, int size, FontStyle style, Color color, TextAnchor align, float height)
        {
            var go = NewUI("Text", parent.transform, parent.layer);
            var t = go.AddComponent<Text>();
            t.text = text; t.font = HubFont(); t.fontSize = size; t.fontStyle = style; t.color = color; t.alignment = align;
            t.raycastTarget = false; t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            var le = go.AddComponent<LayoutElement>();
            if (height > 0) le.preferredHeight = height;
            return t;
        }

        static void AddFill(GameObject go, int radius, Color c)
        {
            var f = NewUI("Fill", go.transform, go.layer);
            f.transform.SetAsFirstSibling();
            var rt = f.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = new Vector2(1.5f, 1.5f); rt.offsetMax = new Vector2(-1.5f, -1.5f);
            var img = f.AddComponent<Image>(); img.sprite = Rounded(radius); img.type = Image.Type.Sliced; img.color = c; img.raycastTarget = false;
            f.AddComponent<LayoutElement>().ignoreLayout = true;
        }

        static Font HubFont()
        {
            if (_font != null) return _font;
            try { _font = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI Semibold", "Segoe UI", "Arial", "Tahoma" }, 24); } catch { }
            if (_font == null)
                foreach (var t in Resources.FindObjectsOfTypeAll<Text>()) if (t != null && t.font != null) { _font = t.font; break; }
            if (_font == null) _font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            return _font;
        }

        static readonly Dictionary<int, Sprite> _rounded = new Dictionary<int, Sprite>();

        static Sprite Rounded(int radius)
        {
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
            s.name = "KonduriHub_Rounded_" + radius;
            _rounded[radius] = s;
            return s;
        }
    }

    // Per-frame host on its own HideAndDontSave object: Raft 1.1.01 destroys BepInEx's manager object.
    public class KitControllerHubRunner : MonoBehaviour
    {
        void Update()
        {
            try { KitControllerHub.Tick(); }
            catch (Exception e) { Debug.LogWarning("[Controller Hub] " + e.Message); }
        }
    }
}
