#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UdonSharp;
using UdonSharpEditor;
using VRC.SDK3.Components;
using VRC.Udon;
using neunOrchid.udonAtmos.Runtime;

namespace neunOrchid.udonAtmos.Editor
{
    public static class UdonAtmosMenuAutoSetup
    {
        private const string RootName = "UdonAtmos_MenuSystem";

        private static readonly Color BgDark = new Color(0.08f, 0.08f, 0.09f, 0.94f);
        private static readonly Color CardBg = new Color(0.12f, 0.12f, 0.13f, 0.95f);
        private static readonly Color TrackBg = new Color(0.06f, 0.06f, 0.07f, 1.0f);
        private static readonly Color BtnBg = new Color(0.17f, 0.17f, 0.19f, 1.0f);
        private static readonly Color Gold = new Color(0.84f, 0.72f, 0.48f, 1.0f);
        private static readonly Color Ivory = new Color(0.95f, 0.93f, 0.88f, 1.0f);

        [MenuItem("neunOrchid/udonAtmos/Setup Menu System (One-Click)", priority = 30)]
        public static void SetupMenuSystem()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded)
            {
                Debug.LogError("[udonAtmos] No valid active scene loaded.");
                return;
            }

            UdonSharpProgramAsset programAsset = UdonSharpEditorUtility.GetUdonSharpProgramAsset(typeof(UdonAtmosMenuSystem));
            if (programAsset == null)
            {
                Debug.LogError("[udonAtmos] 找不到 UdonAtmosMenuSystem 的 U# Program Asset。");
                return;
            }

            GameObject existing = FindRoot(scene, RootName);
            if (existing != null)
            {
                Undo.DestroyObjectImmediate(existing);
            }

            Font titleFont = LoadBrandFont("Cinzel-VariableFont_wght", "Cinzel");
            Font bodyFont = LoadBrandFont("SourceHanSerifCN-Regular-1", "SourceHanSerifCN") ?? titleFont;

            GameObject root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, scene);

            UdonAtmosMenuSystem sys = root.AddUdonSharpComponent<UdonAtmosMenuSystem>();
            UdonBehaviour udon = UdonSharpEditorUtility.GetBackingUdonBehaviour(sys);

            // 自动直连场景里的 Time / Weather / Wind 模块（单一数据源）
            sys.timeMod = Object.FindObjectOfType<UdonAtmosTime>();
            sys.weatherMod = Object.FindObjectOfType<UdonAtmosWeather>();
            sys.windMod = Object.FindObjectOfType<UdonAtmosWind>();

            GameObject runnerGo = FindRoot(scene, "UdonAtmos_DramaRunner");
            if (runnerGo != null)
            {
                sys.dramaRunner = runnerGo.GetComponent<UdonBehaviour>();
            }

            // World Space Canvas + VRCUiShape（PC/VR 射线点击必需）
            GameObject canvasGo = new GameObject(
                "MenuPanel_Canvas",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(GraphicRaycaster),
                typeof(VRCUiShape));
            canvasGo.transform.SetParent(root.transform, false);

            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            RectTransform rt = canvasGo.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(560f, 440f);
            rt.localScale = Vector3.one * 0.00105f;

            // 外框底板
            GameObject bg = MakePanel("Background", canvasGo.transform, Vector2.zero, Vector2.one, BgDark);

            // 金色细边框（顶部 & 底部）
            MakePanel("TopGoldLine", bg.transform, new Vector2(0f, 0.993f), Vector2.one, Gold);
            MakePanel("BottomGoldLine", bg.transform, Vector2.zero, new Vector2(1f, 0.007f), new Color(Gold.r, Gold.g, Gold.b, 0.55f));

            // Header: 品牌标题
            MakeText("BrandTitle", bg.transform, new Vector2(0.06f, 0.84f), new Vector2(0.56f, 0.97f),
                "UDONATMOS", 28, Ivory, TextAnchor.MiddleLeft, titleFont);
            MakeText("BrandSub", bg.transform, new Vector2(0.06f, 0.78f), new Vector2(0.56f, 0.85f),
                "NEUNORCHID  ·  STUDIO", 12, Gold, TextAnchor.MiddleLeft, titleFont);

            // 多语言切换条：EN / 日本語 / 中文
            MakeUdonButton("LangEN", bg.transform, new Vector2(0.56f, 0.85f), new Vector2(0.64f, 0.93f),
                "EN", 12, Ivory, BtnBg, bodyFont, udon, "SetLangEN");
            MakeUdonButton("LangJA", bg.transform, new Vector2(0.65f, 0.85f), new Vector2(0.75f, 0.93f),
                "日本語", 12, Ivory, BtnBg, bodyFont, udon, "SetLangJA");
            MakeUdonButton("LangZH", bg.transform, new Vector2(0.76f, 0.85f), new Vector2(0.84f, 0.93f),
                "中文", 12, Ivory, BtnBg, bodyFont, udon, "SetLangZH");

            // 右上角关闭按钮
            MakeUdonButton("CloseBtn", bg.transform, new Vector2(0.86f, 0.84f), new Vector2(0.95f, 0.94f),
                "×", 22, Ivory, BtnBg, bodyFont, udon, "CloseMenu");

            // 标题分割线
            MakePanel("HeaderDivider", bg.transform, new Vector2(0.05f, 0.755f), new Vector2(0.95f, 0.758f), new Color(Gold.r, Gold.g, Gold.b, 0.65f));

            // 快捷预设区域卡片
            GameObject presetCard = MakePanel("PresetsCard", bg.transform, new Vector2(0.05f, 0.43f), new Vector2(0.95f, 0.73f), CardBg);
            sys.presetsHeaderText = MakeText("PresetsLabel", presetCard.transform, new Vector2(0.03f, 0.76f), new Vector2(0.6f, 0.96f),
                "Presets", 14, Ivory, TextAnchor.MiddleLeft, bodyFont);

            string[] names = { "Dawn", "Noon", "Cloudy", "Sunset", "Rain", "Storm", "Night", "Overcast" };
            string[] events = { "PresetDawn", "PresetNoon", "PresetCloudy", "PresetSunset", "PresetRain", "PresetStorm", "PresetNight", "PresetOvercast" };
            sys.presetButtonTexts = new Text[8];

            for (int i = 0; i < 8; i++)
            {
                int row = i / 4;
                int col = i % 4;
                float xMin = 0.03f + col * 0.24f;
                float xMax = xMin + 0.22f;
                float yMax = row == 0 ? 0.70f : 0.36f;
                float yMin = yMax - 0.29f;

                sys.presetButtonTexts[i] = MakeUdonButton("Preset_" + events[i], presetCard.transform,
                    new Vector2(xMin, yMin), new Vector2(xMax, yMax),
                    names[i], 15, Ivory, BtnBg, bodyFont, udon, events[i]);
            }

            // 风力与风向无级控制卡片
            GameObject windCard = MakePanel("WindCard", bg.transform, new Vector2(0.05f, 0.235f), new Vector2(0.95f, 0.41f), CardBg);
            sys.windHeaderText = MakeText("WindHeader", windCard.transform, new Vector2(0.03f, 0.68f), new Vector2(0.6f, 0.94f),
                "Wind Control", 14, Ivory, TextAnchor.MiddleLeft, bodyFont);

            // 风速滑条（运行时由 UdonAtmosMenuSystem.Update() 直接轮询同步，无需持久化 Lambda）
            sys.windSpeedLabelText = MakeText("WindSpeedLabel", windCard.transform, new Vector2(0.03f, 0.37f), new Vector2(0.18f, 0.64f),
                "Speed", 13, Ivory, TextAnchor.MiddleLeft, bodyFont);
            sys.windSpeedSlider = MakeGoldSlider("WindSpeedSlider", windCard.transform,
                new Vector2(0.19f, 0.39f), new Vector2(0.83f, 0.62f),
                0f, 3f, sys.windSpeed);
            sys.windSpeedValueText = MakeText("WindSpeedVal", windCard.transform, new Vector2(0.84f, 0.37f), new Vector2(0.97f, 0.64f),
                "1.00", 13, Gold, TextAnchor.MiddleRight, titleFont);

            // 风向滑条
            sys.windAngleLabelText = MakeText("WindAngleLabel", windCard.transform, new Vector2(0.03f, 0.08f), new Vector2(0.18f, 0.35f),
                "Angle", 13, Ivory, TextAnchor.MiddleLeft, bodyFont);
            sys.windAngleSlider = MakeGoldSlider("WindAngleSlider", windCard.transform,
                new Vector2(0.19f, 0.10f), new Vector2(0.83f, 0.33f),
                0f, 360f, sys.windAngle);
            sys.windAngleValueText = MakeText("WindAngleVal", windCard.transform, new Vector2(0.84f, 0.08f), new Vector2(0.97f, 0.35f),
                "45°", 13, Gold, TextAnchor.MiddleRight, titleFont);

            // Drama 控制卡片
            GameObject dramaCard = MakePanel("DramaCard", bg.transform, new Vector2(0.05f, 0.105f), new Vector2(0.95f, 0.215f), CardBg);
            sys.dramaStateText = MakeText("DramaState", dramaCard.transform, new Vector2(0.03f, 0.1f), new Vector2(0.46f, 0.9f),
                "DRAMA · PLAYING", 14, Gold, TextAnchor.MiddleLeft, titleFont);

            sys.dramaToggleText = MakeUdonButton("DramaToggleBtn", dramaCard.transform, new Vector2(0.48f, 0.16f), new Vector2(0.73f, 0.84f),
                "Play / Pause", 14, Ivory, BtnBg, bodyFont, udon, "ToggleDrama");
            sys.dramaResetText = MakeUdonButton("DramaResetBtn", dramaCard.transform, new Vector2(0.75f, 0.16f), new Vector2(0.97f, 0.84f),
                "Reset", 14, Ivory, BtnBg, bodyFont, udon, "ResetDrama");

            // 底部实时状态条
            GameObject statusBar = MakePanel("StatusBar", bg.transform, new Vector2(0.05f, 0.025f), new Vector2(0.95f, 0.088f), CardBg);
            sys.statusText = MakeText("StatusText", statusBar.transform, new Vector2(0.03f, 0f), new Vector2(0.97f, 1f),
                "14:00   ·   Day 1.00   ·   Wind 1.00", 13, Gold, TextAnchor.MiddleLeft, titleFont);

            sys.menuRoot = canvasGo;
            canvasGo.SetActive(false);

            // 刚 AddUdonSharpComponent 完不立刻调用 CopyProxyToUdon，交给 UdonSharp 自动同步
            EditorUtility.SetDirty(sys);
            if (udon != null) EditorUtility.SetDirty(udon);
            EditorUtility.SetDirty(root);
            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = root;

            Debug.Log("[udonAtmos] 黑金 Studio 风格菜单装配完成（已自动直连 Time/Weather/Wind、MenuRoot、VRCUiShape 与三语言）。");
        }

        private static Slider MakeGoldSlider(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
            float min, float max, float value)
        {
            GameObject sliderGo = new GameObject(name, typeof(RectTransform), typeof(Slider));
            sliderGo.transform.SetParent(parent, false);
            RectTransform rt = sliderGo.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            // 轨道底色
            MakePanel("Background", sliderGo.transform, new Vector2(0f, 0.34f), new Vector2(1f, 0.66f), TrackBg);

            // Fill 区域
            GameObject fillArea = new GameObject("Fill Area", typeof(RectTransform));
            fillArea.transform.SetParent(sliderGo.transform, false);
            RectTransform fillAreaRt = fillArea.GetComponent<RectTransform>();
            fillAreaRt.anchorMin = new Vector2(0f, 0.34f);
            fillAreaRt.anchorMax = new Vector2(1f, 0.66f);
            fillAreaRt.offsetMin = Vector2.zero;
            fillAreaRt.offsetMax = Vector2.zero;

            GameObject fillGo = MakePanel("Fill", fillArea.transform, Vector2.zero, Vector2.one, Gold);

            // Handle 滑块
            GameObject handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleArea.transform.SetParent(sliderGo.transform, false);
            RectTransform handleAreaRt = handleArea.GetComponent<RectTransform>();
            handleAreaRt.anchorMin = Vector2.zero;
            handleAreaRt.anchorMax = Vector2.one;
            handleAreaRt.offsetMin = new Vector2(6f, 0f);
            handleAreaRt.offsetMax = new Vector2(-6f, 0f);

            GameObject handleGo = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handleGo.transform.SetParent(handleArea.transform, false);
            RectTransform handleRt = handleGo.GetComponent<RectTransform>();
            handleRt.sizeDelta = new Vector2(12f, 20f);
            handleGo.GetComponent<Image>().color = Ivory;

            Slider slider = sliderGo.GetComponent<Slider>();
            slider.minValue = min;
            slider.maxValue = max;
            slider.value = value;
            slider.fillRect = fillGo.GetComponent<RectTransform>();
            slider.handleRect = handleRt;
            slider.targetGraphic = handleGo.GetComponent<Image>();

            return slider;
        }

        private static GameObject MakePanel(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            go.GetComponent<Image>().color = color;
            return go;
        }

        private static Text MakeText(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
            string content, int fontSize, Color color, TextAnchor align, Font font)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            Text txt = go.GetComponent<Text>();
            txt.text = content;
            txt.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            txt.fontSize = fontSize;
            txt.alignment = align;
            txt.color = color;
            return txt;
        }

        private static Text MakeUdonButton(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
            string label, int fontSize, Color textColor, Color bgColor, Font font, UdonBehaviour target, string eventName)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            go.GetComponent<Image>().color = bgColor;

            Text txt = MakeText("Label", go.transform, Vector2.zero, Vector2.one, label, fontSize, textColor, TextAnchor.MiddleCenter, font);

            Button btn = go.GetComponent<Button>();
            if (target != null && !string.IsNullOrEmpty(eventName))
            {
                UnityEventTools.AddStringPersistentListener(btn.onClick, target.SendCustomEvent, eventName);
            }
            return txt;
        }

        private static Font LoadBrandFont(string exactName, string fallbackKeyword)
        {
            string brandingDir = "Assets/neunOrchid/udonAtmos/Branding";
            if (!AssetDatabase.IsValidFolder(brandingDir)) return null;

            string[] guids = AssetDatabase.FindAssets("t:Font", new[] { brandingDir });
            Font fallback = null;
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string fileName = Path.GetFileNameWithoutExtension(path);
                if (string.Equals(fileName, exactName, System.StringComparison.OrdinalIgnoreCase))
                    return AssetDatabase.LoadAssetAtPath<Font>(path);
                if (fallback == null && fileName.IndexOf(fallbackKeyword, System.StringComparison.OrdinalIgnoreCase) >= 0)
                    fallback = AssetDatabase.LoadAssetAtPath<Font>(path);
            }
            return fallback;
        }

        private static GameObject FindRoot(Scene scene, string name)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i].name == name) return roots[i];
            }
            return null;
        }
    }
}
#endif