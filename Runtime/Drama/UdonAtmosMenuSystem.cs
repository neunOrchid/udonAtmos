using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;
using VRC.Udon;
using VRC.Udon.Common;

namespace neunOrchid.udonAtmos.Runtime
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class UdonAtmosMenuSystem : UdonSharpBehaviour
    {
        [Header("Menu Root")]
        public GameObject menuRoot;
        public bool anchorToWorld = false;        // 勾选后固定在场景位置，不跟随头部
        public Transform worldAnchor;             // 可选：指定固定点，留空则停在 MenuPanel_Canvas 原本摆放的位置
        public Vector3 hudOffset = new Vector3(0f, -0.04f, 0.90f);
        public float followLerp = 12f;
        public bool followContinuously = false;   // 默认关闭，呼出后定在原地方便 PC 点击按钮
        public float autoHideSeconds = 0f;

        [Header("Direct Module Sync (Single Source of Truth)")]
        public UdonAtmosTime timeMod;
        public UdonAtmosWeather weatherMod;
        public UdonAtmosWind windMod;

        [Header("Drama Link (Optional)")]
        public UdonBehaviour dramaRunner;
        public float sunAzimuth = 35f;

        [Header("Wind Control (Stepless)")]
        public float windSpeed = 1.0f;            // 0 ~ 3
        public float windAngle = 45.0f;           // 0 ~ 360
        public Slider windSpeedSlider;
        public Slider windAngleSlider;

        [Header("Language (0=EN, 1=JA, 2=ZH)")]
        public int currentLang = 0;

        [Header("UI Text References")]
        public Text presetsHeaderText;
        public Text[] presetButtonTexts; // 长度 8：Dawn, Noon, Cloudy, Sunset, Rain, Storm, Night, Overcast
        public Text windHeaderText;
        public Text windSpeedLabelText;
        public Text windSpeedValueText;
        public Text windAngleLabelText;
        public Text windAngleValueText;
        public Text dramaStateText;
        public Text dramaToggleText;
        public Text dramaResetText;
        public Text statusText;

        [Header("PC Trigger")]
        public MenuTriggerMode desktopTriggerMode = MenuTriggerMode.SingleInput;
        public MenuSingleInput desktopSingleInput = MenuSingleInput.Jump;

        [Header("VR Trigger")]
        public MenuTriggerMode vrTriggerMode = MenuTriggerMode.VrHoldCombo;
        public MenuSingleInput vrSingleInput = MenuSingleInput.Grab;
        public bool vrComboRequireGrabAndUse = true;
        public float vrComboHoldSeconds = 0.35f;

        [Header("Cooldown")]
        public float toggleCooldown = 0.35f;

        private bool _isOpen = false;
        private float _hideTimer = 0f;
        private float _cooldownTimer = 0f;

        private bool _useHeld = false;
        private bool _grabHeld = false;
        private float _comboHoldTimer = 0f;
        private bool _comboFired = false;

        private bool _dramaPlaying = true;
        private float _currentHour = 14.0f;
        private float _currentDayFactor = 1.0f;

        private void Start()
        {
            if (windMod != null)
            {
                windSpeed = windMod.overrideSpeed ? windMod.manualWindSpeed : windMod.currentWindSpeed;
                windAngle = windMod.windAngle;
            }

            SyncWindSliders();
            ApplyLanguage();
            SetMenuOpen(false);
            RefreshStatusUI();
        }

        public override void Interact()
        {
            TryToggle();
        }

        public override void InputUse(bool value, UdonInputEventArgs args)
        {
            _useHeld = value;
            if (!value)
            {
                _comboFired = false;
                return;
            }
            CheckSingleInput(MenuSingleInput.Use);
        }

        public override void InputGrab(bool value, UdonInputEventArgs args)
        {
            _grabHeld = value;
            if (!value)
            {
                _comboFired = false;
                return;
            }
            CheckSingleInput(MenuSingleInput.Grab);
        }

        public override void InputDrop(bool value, UdonInputEventArgs args)
        {
            if (value) CheckSingleInput(MenuSingleInput.Drop);
        }

        public override void InputJump(bool value, UdonInputEventArgs args)
        {
            if (value) CheckSingleInput(MenuSingleInput.Jump);
        }

        private void CheckSingleInput(MenuSingleInput input)
        {
            VRCPlayerApi local = Networking.LocalPlayer;
            if (local == null || !local.IsValid()) return;

            bool inVR = local.IsUserInVR();
            MenuTriggerMode mode = inVR ? vrTriggerMode : desktopTriggerMode;
            MenuSingleInput target = inVR ? vrSingleInput : desktopSingleInput;

            if (mode == MenuTriggerMode.SingleInput && target == input)
            {
                TryToggle();
            }
        }

        public void TryToggle()
        {
            if (_cooldownTimer > 0f) return;
            _cooldownTimer = toggleCooldown;
            ToggleMenu();
        }

        public void ToggleMenu()
        {
            SetMenuOpen(!_isOpen);
        }

        public void OpenMenu()
        {
            SetMenuOpen(true);
        }

        public void CloseMenu()
        {
            SetMenuOpen(false);
        }

        // ---- 兼容保留：若 Slider 仍绑了事件也不会报错 ----
        public void OnWindSpeedSliderChanged()
        {
            if (windSpeedSlider != null)
            {
                ApplyWindSpeed(windSpeedSlider.value);
            }
        }

        public void OnWindAngleSliderChanged()
        {
            if (windAngleSlider != null)
            {
                ApplyWindAngle(windAngleSlider.value);
            }
        }

        private void ApplyWindSpeed(float spd)
        {
            windSpeed = Mathf.Clamp(spd, 0f, 3f);
            if (windMod != null)
            {
                windMod.overrideSpeed = true;
                windMod.manualWindSpeed = windSpeed;
            }
            RefreshWindUI();
        }

        private void ApplyWindAngle(float angle)
        {
            windAngle = Mathf.Repeat(angle, 360f);
            if (windMod != null)
            {
                windMod.windAngle = windAngle;
            }
            RefreshWindUI();
        }

        private void SyncWindSliders()
        {
            if (windSpeedSlider != null)
            {
                windSpeedSlider.SetValueWithoutNotify(Mathf.Clamp(windSpeed, 0f, 3f));
            }
            if (windAngleSlider != null)
            {
                windAngleSlider.SetValueWithoutNotify(Mathf.Repeat(windAngle, 360f));
            }
            RefreshWindUI();
        }

        private void RefreshWindUI()
        {
            if (windSpeedValueText != null)
            {
                windSpeedValueText.text = windSpeed.ToString("F2");
            }
            if (windAngleValueText != null)
            {
                windAngleValueText.text = Mathf.RoundToInt(windAngle).ToString() + "°";
            }
        }

        // ---- 多语言切换 ----
        public void SetLangEN() { currentLang = 0; ApplyLanguage(); RefreshStatusUI(); }
        public void SetLangJA() { currentLang = 1; ApplyLanguage(); RefreshStatusUI(); }
        public void SetLangZH() { currentLang = 2; ApplyLanguage(); RefreshStatusUI(); }

        private void ApplyLanguage()
        {
            if (presetsHeaderText != null)
            {
                if (currentLang == 1) presetsHeaderText.text = "プリセット";
                else if (currentLang == 2) presetsHeaderText.text = "快捷预设";
                else presetsHeaderText.text = "Presets";
            }

            if (presetButtonTexts != null && presetButtonTexts.Length >= 8)
            {
                if (currentLang == 1)
                {
                    presetButtonTexts[0].text = "夜明け";
                    presetButtonTexts[1].text = "快晴";
                    presetButtonTexts[2].text = "曇り";
                    presetButtonTexts[3].text = "夕焼け";
                    presetButtonTexts[4].text = "雨";
                    presetButtonTexts[5].text = "嵐";
                    presetButtonTexts[6].text = "晴夜";
                    presetButtonTexts[7].text = "曇夜";
                }
                else if (currentLang == 2)
                {
                    presetButtonTexts[0].text = "拂晓";
                    presetButtonTexts[1].text = "正午晴";
                    presetButtonTexts[2].text = "多云";
                    presetButtonTexts[3].text = "黄昏";
                    presetButtonTexts[4].text = "阴雨";
                    presetButtonTexts[5].text = "暴风雨";
                    presetButtonTexts[6].text = "月夜晴";
                    presetButtonTexts[7].text = "月夜厚云";
                }
                else
                {
                    presetButtonTexts[0].text = "Dawn";
                    presetButtonTexts[1].text = "Noon";
                    presetButtonTexts[2].text = "Cloudy";
                    presetButtonTexts[3].text = "Sunset";
                    presetButtonTexts[4].text = "Rain";
                    presetButtonTexts[5].text = "Storm";
                    presetButtonTexts[6].text = "Night";
                    presetButtonTexts[7].text = "Overcast";
                }
            }

            if (windHeaderText != null)
            {
                if (currentLang == 1) windHeaderText.text = "風力・風向";
                else if (currentLang == 2) windHeaderText.text = "风力与风向";
                else windHeaderText.text = "Wind Control";
            }

            if (windSpeedLabelText != null)
            {
                if (currentLang == 1) windSpeedLabelText.text = "風速";
                else if (currentLang == 2) windSpeedLabelText.text = "风速";
                else windSpeedLabelText.text = "Speed";
            }

            if (windAngleLabelText != null)
            {
                if (currentLang == 1) windAngleLabelText.text = "風向";
                else if (currentLang == 2) windAngleLabelText.text = "风向";
                else windAngleLabelText.text = "Angle";
            }

            if (dramaToggleText != null)
            {
                if (currentLang == 1) dramaToggleText.text = "再生 / 一時停止";
                else if (currentLang == 2) dramaToggleText.text = "播放 / 暂停";
                else dramaToggleText.text = "Play / Pause";
            }

            if (dramaResetText != null)
            {
                if (currentLang == 1) dramaResetText.text = "リセット";
                else if (currentLang == 2) dramaResetText.text = "重置";
                else dramaResetText.text = "Reset";
            }
        }

        // ---- 8 个快捷预设（直接同步给 Time / Weather / Wind 模块） ----
        // weatherIndex: 0=晴天, 1=多云, 2=雨天, 3=雷暴, 4=雪天
        public void PresetDawn()     { ApplyManualPreset(6.1f,  0, 0.8f); }
        public void PresetNoon()     { ApplyManualPreset(12.5f, 0, 0.6f); }
        public void PresetCloudy()   { ApplyManualPreset(13.5f, 1, 1.0f); }
        public void PresetSunset()   { ApplyManualPreset(17.9f, 1, 0.9f); }
        public void PresetRain()     { ApplyManualPreset(14.0f, 2, 1.6f); }
        public void PresetStorm()    { ApplyManualPreset(15.5f, 3, 3.0f); }
        public void PresetNight()    { ApplyManualPreset(23.0f, 0, 0.6f); }
        public void PresetOvercast() { ApplyManualPreset(1.5f,  1, 1.1f); }

        public void ToggleDrama()
        {
            _dramaPlaying = !_dramaPlaying;
            if (dramaRunner != null)
            {
                dramaRunner.SendCustomEvent(_dramaPlaying ? "ResumeDrama" : "PauseDrama");
            }
            RefreshStatusUI();
        }

        public void ResetDrama()
        {
            _dramaPlaying = true;
            if (dramaRunner != null)
            {
                dramaRunner.SendCustomEvent("ResetDrama");
            }
            RefreshStatusUI();
        }

        private void ApplyManualPreset(float hour, int weatherIndex, float targetWindSpeed)
        {
            _currentHour = hour;
            windSpeed = Mathf.Clamp(targetWindSpeed, 0f, 3f);

            if (timeMod != null)
            {
                timeMod.timeOfDay = Mathf.Repeat(hour / 24f, 1f);
            }

            if (weatherMod != null)
            {
                weatherMod.SetWeatherPreset(weatherIndex);
            }

            if (windMod != null)
            {
                windMod.overrideSpeed = true;
                windMod.manualWindSpeed = windSpeed;
                windMod.windAngle = windAngle;
            }

            SyncWindSliders();

            if (dramaRunner != null)
            {
                _dramaPlaying = false;
                dramaRunner.SendCustomEvent("PauseDrama");
            }

            RefreshStatusUI();
        }

        private void RefreshStatusUI()
        {
            if (timeMod != null)
            {
                _currentHour = timeMod.timeOfDay * 24f;
                _currentDayFactor = timeMod.dayFactor;
            }

            if (statusText != null)
            {
                int hh = Mathf.FloorToInt(_currentHour);
                int mm = Mathf.FloorToInt((_currentHour - hh) * 60f);
                string hhStr = hh < 10 ? "0" + hh : hh.ToString();
                string mmStr = mm < 10 ? "0" + mm : mm.ToString();
                float displayWind = windMod != null ? windMod.currentWindSpeed : windSpeed;
                statusText.text = hhStr + ":" + mmStr + "   ·   Day " + _currentDayFactor.ToString("F2") + "   ·   Wind " + displayWind.ToString("F2");
            }

            if (dramaStateText != null)
            {
                if (currentLang == 1)
                    dramaStateText.text = _dramaPlaying ? "ドラマ · 再生中" : "ドラマ · 一時停止";
                else if (currentLang == 2)
                    dramaStateText.text = _dramaPlaying ? "剧情 · 播放中" : "剧情 · 已暂停";
                else
                    dramaStateText.text = _dramaPlaying ? "DRAMA · PLAYING" : "DRAMA · PAUSED";
            }
        }

        private void SetMenuOpen(bool open)
        {
            _isOpen = open;
            _hideTimer = open ? Mathf.Max(0f, autoHideSeconds) : 0f;

            if (menuRoot != null)
            {
                menuRoot.SetActive(open);
                if (open)
                {
                    SnapToHead();
                    RefreshStatusUI();
                }
            }
        }

        private void SnapToHead()
        {
            if (menuRoot == null) return;

            if (anchorToWorld)
            {
                if (worldAnchor != null)
                {
                    menuRoot.transform.position = worldAnchor.position;
                    menuRoot.transform.rotation = worldAnchor.rotation;
                }
                return;
            }

            VRCPlayerApi local = Networking.LocalPlayer;
            if (local == null || !local.IsValid()) return;

            VRCPlayerApi.TrackingData head = local.GetTrackingData(VRCPlayerApi.TrackingDataType.Head);
            menuRoot.transform.position = head.position + head.rotation * hudOffset;
            Vector3 lookDir = menuRoot.transform.position - head.position;
            if (lookDir.sqrMagnitude > 0.0001f)
                menuRoot.transform.rotation = Quaternion.LookRotation(lookDir.normalized, Vector3.up);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_cooldownTimer > 0f) _cooldownTimer -= dt;

            // 实时轮询滑条变化，直接同步给 UdonAtmosWind（不依赖 onValueChanged 持久化绑定）
            if (_isOpen)
            {
                if (windSpeedSlider != null && Mathf.Abs(windSpeedSlider.value - windSpeed) > 0.001f)
                {
                    ApplyWindSpeed(windSpeedSlider.value);
                }

                if (windAngleSlider != null && Mathf.Abs(Mathf.DeltaAngle(windAngleSlider.value, windAngle)) > 0.1f)
                {
                    ApplyWindAngle(windAngleSlider.value);
                }

                RefreshStatusUI();
            }

            VRCPlayerApi local = Networking.LocalPlayer;
            if (local != null && local.IsValid())
            {
                bool inVR = local.IsUserInVR();
                MenuTriggerMode mode = inVR ? vrTriggerMode : desktopTriggerMode;

                if (mode == MenuTriggerMode.VrHoldCombo && vrComboRequireGrabAndUse)
                {
                    if (_grabHeld && _useHeld)
                    {
                        _comboHoldTimer += dt;
                        if (!_comboFired && _comboHoldTimer >= Mathf.Max(0.1f, vrComboHoldSeconds))
                        {
                            _comboFired = true;
                            TryToggle();
                        }
                    }
                    else
                    {
                        _comboHoldTimer = 0f;
                    }
                }
            }

            if (_isOpen && autoHideSeconds > 0f)
            {
                _hideTimer -= dt;
                if (_hideTimer <= 0f) SetMenuOpen(false);
            }
        }

        private void LateUpdate()
        {
            if (!_isOpen || anchorToWorld || !followContinuously || menuRoot == null) return;

            VRCPlayerApi local = Networking.LocalPlayer;
            if (local == null || !local.IsValid()) return;

            VRCPlayerApi.TrackingData head = local.GetTrackingData(VRCPlayerApi.TrackingDataType.Head);
            Vector3 targetPos = head.position + head.rotation * hudOffset;
            Vector3 lookDir = menuRoot.transform.position - head.position;
            Quaternion targetRot = lookDir.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(lookDir.normalized, Vector3.up)
                : head.rotation;

            float t = 1f - Mathf.Exp(-Mathf.Max(1f, followLerp) * Time.deltaTime);
            menuRoot.transform.position = Vector3.Lerp(menuRoot.transform.position, targetPos, t);
            menuRoot.transform.rotation = Quaternion.Slerp(menuRoot.transform.rotation, targetRot, t);
        }
    }
}