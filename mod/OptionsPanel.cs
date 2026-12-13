using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace SailawayRevival
{
    // Full replacement for MainMenu's native tabbed Options screen (see
    // CODING_NOTES-worthy history: a single toggle clone dropped into that
    // screen's own unknown grid layout rendered invisibly, overlapping an
    // existing control - the native screen has no auto-layout at all).
    // This builds its own Canvas with its own tab bar and a VerticalLayoutGroup
    // per tab, so every row's position is ours to control. Each row still
    // clones the matching native control (Toggle/Slider/Dropdown) from
    // SettingsPanel's own fields - that's zero reimplementation of settings
    // logic (dropdown option lists, current values, persistence all stay
    // exactly as the game already built them) - but reparents the clone into
    // our own layout instead of hoping it lands somewhere sane in theirs.
    public static class OptionsPanel
    {
        // Sampled from the game's own UI (main menu header/sidebar and its
        // orange accent line), not the generic Half-Life-style colors used
        // during layout prototyping - that reference was for the tabbed
        // structure, not Sailaway's actual palette.
        static readonly Color PanelBackground = new Color(0.11f, 0.16f, 0.16f, 0.98f);
        static readonly Color ControlBackground = new Color(0.20f, 0.27f, 0.26f);
        static readonly Color ControlHighlight = new Color(0.30f, 0.38f, 0.37f);
        static readonly Color Accent = new Color(0.64f, 0.365f, 0.055f); // #A35D0E
        static readonly Color Warning = new Color(0.95f, 0.65f, 0.3f); // the accent's hue, light enough to read as text

        static GameObject canvasGO;
        static GameObject window;
        static readonly List<(Button button, GameObject content)> tabs = new List<(Button, GameObject)>();
        static MainMenu mainMenu;
        static Font font;

        public static void Show(MainMenu menu)
        {
            mainMenu = menu;
            if (canvasGO == null)
            {
                Build(menu.settingsPanel);
            }
            canvasGO.SetActive(true);
            SelectTab(0);
            PersistentToggle.Refresh();
        }

        static void Close()
        {
            canvasGO.SetActive(false);
            mainMenu?.Close(); // otherwise the background blur never clears - see BoatSwitcher.cs
        }

        static void Build(SettingsPanel settings)
        {
            // The native flow always calls these before showing the panel
            // (see MainMenu.SubMenuOptionClicked) - skipping ShowSubMenuOptions
            // skips that too, so every control's field would otherwise still
            // hold whatever stale/default value it last had, not the
            // player's real current setting.
            settings.RefreshValues();
            settings.ShowCurrentValues();

            font = settings.skillsLevelExplainText != null ? settings.skillsLevelExplainText.font : null;

            canvasGO = new GameObject("OptionsPanelCanvas");
            var canvas = canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 2000;
            var scaler = canvasGO.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            canvasGO.AddComponent<GraphicRaycaster>();

            window = CreatePanel(canvasGO.transform, new Vector2(1100, 720), PanelBackground);

            var title = CreateText(window.transform, "OPTIONS", 24, FontStyle.Bold);
            SetRect(title.rectTransform, new Vector2(0, 330), new Vector2(1000, 40));

            // Sailaway's own signature accent line under a header.
            var accentLine = CreatePanel(window.transform, new Vector2(1040, 3), Accent);
            SetRect(accentLine.GetComponent<RectTransform>(), new Vector2(0, 310), new Vector2(1040, 3));

            var tabBarGO = new GameObject("TabBar");
            tabBarGO.transform.SetParent(window.transform, false);
            SetRect(tabBarGO.AddComponent<RectTransform>(), new Vector2(0, 285), new Vector2(1040, 36));
            var tabBarLayout = tabBarGO.AddComponent<HorizontalLayoutGroup>();
            tabBarLayout.spacing = 6;
            tabBarLayout.childForceExpandWidth = true;
            tabBarLayout.childForceExpandHeight = true;

            var content = new GameObject("Content");
            content.transform.SetParent(window.transform, false);
            SetRect(content.AddComponent<RectTransform>(), new Vector2(0, -40), new Vector2(1040, 560));

            AddTab(tabBarGO.transform, content.transform, "GAMEPLAY", t => BuildGameplayTab(t, settings));
            AddTab(tabBarGO.transform, content.transform, "AUDIO", t => BuildAudioTab(t, settings));
            AddTab(tabBarGO.transform, content.transform, "VIDEO", t => BuildVideoTab(t, settings));
            AddTab(tabBarGO.transform, content.transform, "MOUSE", t => BuildMouseTab(t, settings));
            AddTab(tabBarGO.transform, content.transform, "ACCOUNT", t => BuildAccountTab(t, settings));
            AddTab(tabBarGO.transform, content.transform, "SERVER", t => BuildServerTab(t, settings));

            var back = CreateButton(window.transform, "BACK", Close);
            SetRect(back.GetComponent<RectTransform>(), new Vector2(0, -330), new Vector2(160, 40));
        }

        // ---------------------------------------------------------- tabs

        static void AddTab(Transform tabBar, Transform contentParent, string label, Action<Transform> build)
        {
            int index = tabs.Count;
            var contentGO = new GameObject("Tab_" + label);
            contentGO.transform.SetParent(contentParent, false);
            SetRect(contentGO.AddComponent<RectTransform>(), Vector2.zero, new Vector2(1040, 560));
            var layout = contentGO.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 6;
            layout.padding = new RectOffset(10, 10, 10, 10);
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            build(contentGO.transform);
            contentGO.SetActive(false);

            var button = CreateButton(tabBar, label, () => SelectTab(index));
            tabs.Add((button.GetComponent<Button>(), contentGO));
        }

        static void SelectTab(int index)
        {
            for (int i = 0; i < tabs.Count; i++)
            {
                tabs[i].content.SetActive(i == index);
                // Setting Selectable.colors alone doesn't repaint until the
                // next pointer-state transition, so the active tab's color
                // never actually changed on screen - set the Image directly.
                var color = i == index ? Accent : ControlBackground;
                var colors = tabs[i].button.colors;
                colors.normalColor = color;
                tabs[i].button.colors = colors;
                tabs[i].button.GetComponent<Image>().color = color;
            }
        }

        // ---------------------------------------------------------- per-tab content

        static void BuildGameplayTab(Transform parent, SettingsPanel s)
        {
            AddToggleRow(parent, s.showCockpitLabelsToggle, "Show Cockpit Labels", s.ShowCockpitLabelsToggleChanged);
            AddToggleRow(parent, s.showTipsToggle, "Show Tips", s.ShowTipsToggleChanged);
            AddToggleRow(parent, s.showBlueCirclesToggle, "Show Blue Circles", s.ShowBlueCirclesToggleChanged);
            AddToggleRow(parent, s.autoZoomToggle, "Auto Zoom", s.AutoZoomToggleChanged);
            AddDropdownRow(parent, s.autoSailDropdown, "Auto Sailing", s.AutoSailingChanged);
            AddDropdownRow(parent, s.depthUnitDropdown, "Depth Unit", s.DepthUnitChanged);
            AddDropdownRow(parent, s.skillsLevelDropdown, "Skills Level", s.SkillsLevelChanged);
        }

        static void BuildAudioTab(Transform parent, SettingsPanel s)
        {
            AddSliderRow(parent, s.volumeAmbianceSlider, "Ambiance Volume", s.VolumeAmbianceSliderChanged);
            AddSliderRow(parent, s.volumeBoatSlider, "Boat Volume", s.VolumeBoatSliderChanged);
            AddSliderRow(parent, s.volumeMenuSlider, "Menu Volume", s.VolumeMenuSliderChanged);
            AddSliderRow(parent, s.volumeMusicSlider, "Music Volume", s.VolumeMusicSliderChanged);
            AddToggleRow(parent, s.dampenSoundToggle, "Dampen Sound Underwater", s.DampenSoundToggleChanged);
        }

        static void BuildVideoTab(Transform parent, SettingsPanel s)
        {
            AddDropdownRow(parent, s.resolutionDropdown, "Resolution", s.ResolutionChanged);
            AddToggleRow(parent, s.fullScreenToggle, "Full Screen", s.FullScreenToggleChanged);
            AddToggleRow(parent, s.undetectedResToggle, "Force Undetected Resolution", s.UndetectedResToggleChanged);
            AddSliderRow(parent, s.graphicsQualitySlider, "Graphics Quality", s.QualitySliderChanged);
            AddSliderRow(parent, s.fovSlider, "Field of View", s.FovSliderChanged);
            AddSliderRow(parent, s.mastVerticalSlider, "Mast Vertical FOV", s.MastVerticalSliderChanged);
            AddToggleRow(parent, s.afterEffectsToggle, "After Effects", s.AfterEffectsToggleChanged);
            AddToggleRow(parent, s.afterEffectsDofToggle, "Depth of Field", s.AfterEffectsDofToggleChanged);
            AddToggleRow(parent, s.autoFocusToggle, "Auto Focus", s.AutoFocusToggleChanged);
            AddToggleRow(parent, s.colorCorrectionToggle, "Color Correction", s.ColorCorrectionToggleChanged);
            AddToggleRow(parent, s.environmentEffectsToggle, "Environment Effects", s.EnvironmentEffectsToggleChanged);
        }

        static void BuildMouseTab(Transform parent, SettingsPanel s)
        {
            AddDropdownRow(parent, s.keyboardDropdown, "Keyboard Layout", s.KeyboardChanged);
            AddToggleRow(parent, s.reverseMouseLookXToggle, "Reverse Mouse Look X", s.ReverseMouseLookXChanged);
            AddToggleRow(parent, s.reverseMouseLookYToggle, "Reverse Mouse Look Y", s.ReverseMouseLookYChanged);
            AddToggleRow(parent, s.reverseZoomToggle, "Reverse Zoom", s.ReverseZoomChanged);
            AddSliderRow(parent, s.zoomSpeedSlider, "Zoom Speed", s.ZoomSpeedSliderChanged);
        }

        static void BuildAccountTab(Transform parent, SettingsPanel s)
        {
            if (s.emailAddressInfo != null)
            {
                AddTextRow(parent, "Email", s.emailAddressInfo.text);
            }
            AddDropdownRow(parent, s.emailFreqDropdown, "Email Frequency", s.EmailFreqChanged);
            AddButtonRow(parent, "Change Email", s.GotoWebPageChangeEmail);
            AddButtonRow(parent, "Change Password", s.GotoWebPageChangePwd);
            AddButtonRow(parent, "Open Profile", s.OpenUserProfile);
        }

        static void BuildServerTab(Transform parent, SettingsPanel s)
        {
            AddTextRow(parent, "Stand-in server", "Controls the local stand-in server, not part of the original game.");
            PersistentToggle.BuildRow(parent, CreateToggle, CreateWarningText);
        }

        static Text CreateWarningText(Transform parent)
        {
            var text = CreateText(parent, "", 16, FontStyle.Normal);
            text.color = Warning;
            return text;
        }

        // ---------------------------------------------------------- row builders

        static void AddToggleRow(Transform parent, UIButton native, string label, UnityAction<bool> onChanged)
        {
            if (native == null)
            {
                return;
            }
            CreateToggle(parent, label, native.isOn, onChanged);
        }

        // Cloning the game's own UIButton (its custom toggle-button class)
        // rendered nothing at all - no checkbox, no checkmark, in any state,
        // confirmed live at two different skill levels - while cloned
        // Dropdowns and Sliders both render correctly. Rather than keep
        // guessing at UIButton's internal rendering pipeline, this builds a
        // plain UnityEngine.UI.Toggle from scratch: a background box plus a
        // solid-color checkmark square, guaranteed to render since we
        // control every part of it. Still forwards to the same real
        // SettingsPanel handler, so behavior/persistence is unchanged.
        public static GameObject CreateToggle(Transform parent, string label, bool initial, UnityAction<bool> onChanged)
        {
            var go = new GameObject("Toggle_" + label);
            var rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = new Vector2(28, 28);
            var background = go.AddComponent<Image>();
            background.color = ControlBackground;
            var toggle = go.AddComponent<Toggle>();
            toggle.targetGraphic = background;

            var checkGO = new GameObject("Checkmark");
            checkGO.transform.SetParent(go.transform, false);
            var checkRT = checkGO.AddComponent<RectTransform>();
            checkRT.anchorMin = new Vector2(0.2f, 0.2f);
            checkRT.anchorMax = new Vector2(0.8f, 0.8f);
            checkRT.sizeDelta = Vector2.zero;
            var checkImage = checkGO.AddComponent<Image>();
            checkImage.color = Accent;
            toggle.graphic = checkImage;

            toggle.isOn = initial;
            if (onChanged != null)
            {
                toggle.onValueChanged.AddListener(onChanged);
            }

            var row = CreateRow(parent, label, go);
            var le = go.GetComponent<LayoutElement>() ?? go.AddComponent<LayoutElement>();
            le.preferredWidth = 28;
            le.preferredHeight = 28;
            return row;
        }

        static void AddSliderRow(Transform parent, Slider native, string label, UnityAction<float> onChanged)
        {
            if (native == null)
            {
                return;
            }
            var clone = UnityEngine.Object.Instantiate(native.gameObject);
            var slider = clone.GetComponent<Slider>();
            slider.onValueChanged.RemoveAllListeners();
            slider.onValueChanged.AddListener(onChanged);
            CreateRow(parent, label, clone);
        }

        static void AddDropdownRow(Transform parent, Dropdown native, string label, UnityAction<int> onChanged)
        {
            if (native == null)
            {
                return;
            }
            var clone = UnityEngine.Object.Instantiate(native.gameObject);
            var dropdown = clone.GetComponent<Dropdown>();
            dropdown.onValueChanged.RemoveAllListeners();
            dropdown.onValueChanged.AddListener(onChanged);
            CreateRow(parent, label, clone);
        }

        static void AddButtonRow(Transform parent, string label, UnityAction onClick)
        {
            var button = CreateButton(parent, label, onClick);
            SetLayoutHeight(button, 36);
        }

        static void AddTextRow(Transform parent, string label, string value)
        {
            var row = CreateRow(parent, label, null);
            var text = CreateText(row.transform, value, 16, FontStyle.Normal);
            SetRect(text.rectTransform, Vector2.zero, new Vector2(620, 30));
        }

        static GameObject CreateRow(Transform parent, string label, GameObject control)
        {
            var row = new GameObject("Row_" + label);
            row.transform.SetParent(parent, false);
            var layout = row.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.spacing = 20;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false; // default true stretched the toggle to the row's full height
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            var le = row.AddComponent<LayoutElement>();
            le.preferredHeight = 36;

            var labelText = CreateText(row.transform, label, 16, FontStyle.Normal);
            labelText.GetComponent<LayoutElement>().preferredWidth = 360;

            if (control != null)
            {
                control.transform.SetParent(row.transform, false);
                var controlLE = control.GetComponent<LayoutElement>() ?? control.AddComponent<LayoutElement>();
                controlLE.preferredWidth = 400;
                controlLE.preferredHeight = 32;
            }
            return row;
        }

        static void SetLayoutHeight(GameObject go, float height)
        {
            var le = go.GetComponent<LayoutElement>() ?? go.AddComponent<LayoutElement>();
            le.preferredHeight = height;
        }

        // ---------------------------------------------------------- UI primitives

        static GameObject CreatePanel(Transform parent, Vector2 size, Color color)
        {
            var go = new GameObject("Panel");
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = Vector2.zero;
            go.AddComponent<Image>().color = color;
            return go;
        }

        static Text CreateText(Transform parent, string value, int size, FontStyle style)
        {
            var go = new GameObject("Text");
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();
            go.AddComponent<LayoutElement>();
            var text = go.AddComponent<Text>();
            text.text = value;
            text.font = font != null ? font : Resources.GetBuiltinResource<Font>("Arial.ttf");
            text.fontSize = size;
            text.fontStyle = style;
            text.color = Color.white;
            text.alignment = TextAnchor.MiddleLeft;
            return text;
        }

        static GameObject CreateButton(Transform parent, string label, UnityAction onClick)
        {
            var go = new GameObject("Button_" + label);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();
            var image = go.AddComponent<Image>();
            image.color = ControlBackground;
            var button = go.AddComponent<Button>();
            var colors = button.colors;
            colors.highlightedColor = ControlHighlight;
            colors.pressedColor = Accent;
            button.colors = colors;
            button.onClick.AddListener(onClick);

            var textGO = new GameObject("Label");
            textGO.transform.SetParent(go.transform, false);
            var textRT = textGO.AddComponent<RectTransform>();
            textRT.anchorMin = Vector2.zero;
            textRT.anchorMax = Vector2.one;
            textRT.sizeDelta = Vector2.zero;
            var text = textGO.AddComponent<Text>();
            text.text = label;
            text.font = font != null ? font : Resources.GetBuiltinResource<Font>("Arial.ttf");
            text.fontSize = 15;
            text.color = Color.white;
            text.alignment = TextAnchor.MiddleCenter;
            return go;
        }

        static void SetRect(RectTransform rt, Vector2 anchoredPosition, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = anchoredPosition;
        }
    }
}
