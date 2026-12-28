using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace RB26DETT
{
    // Scene-local runtime UI. All positions are in the 1280 x 720 design frame.
    internal sealed class BenchPanel
    {
        private static readonly Color Ink = new Color32(12, 16, 22, 255);
        private static readonly Color Panel = new Color32(25, 32, 42, 255);
        private static readonly Color Track = new Color32(54, 66, 80, 255);
        private static readonly Color White = new Color32(239, 244, 249, 255);
        private static readonly Color Muted = new Color32(161, 179, 197, 255);
        private static readonly Color Amber = new Color32(255, 181, 61, 255);
        private static readonly Color Mint = new Color32(90, 222, 202, 255);
        private static readonly Color Red = new Color32(255, 106, 87, 255);
        private readonly Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        private readonly Controls controls;
        private readonly RectTransform root;
        private readonly Text rpm, boost, state, start, pedal, gear, speed, brake;
        private readonly Text six, eight, hemi, ten, four, blacktop, gt3, description, timing, meterTitle;
        private readonly Text[] scale = new Text[6];
        private readonly Text[] modes = new Text[5];
        private readonly Text help, releaseFx;
        private readonly Button shiftDown, shiftUp;
        private readonly Image[] tach, pressure;
        private readonly Slider throttle, manualRpm;
        private readonly string[] percentages = new string[101];
        private const int TachThousands = 9;
        private readonly string[] speeds = new string[TachThousands * 100 + 1], pressures = new string[101], roadSpeeds = new string[401];
        private readonly string[] gears = { "N", "1", "2", "3", "4", "5", "6" };
        private Action refresh;
        private bool switching;
        private bool held, braking;
        private int highlighted = -1;

        public BenchPanel(Transform parent, Controls controls)
        {
            this.controls = controls;
            var canvas = new GameObject("Audio instruments", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas.transform.SetParent(parent, false);
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var events = new GameObject("Bench input", typeof(EventSystem), typeof(InputSystemUIInputModule));
            events.transform.SetParent(parent, false);
            events.GetComponent<EventSystem>().sendNavigationEvents = false;
            root = Box(canvas.transform, "Bench", 0, 0, 1280, 720);
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(0.5f, 0.5f);
            root.anchoredPosition = Vector2.zero;

            for (int i = 0; i < speeds.Length; i++) speeds[i] = (i * 10).ToString("N0");
            for (int i = 0; i < pressures.Length; i++)
            {
                pressures[i] = (i * 0.01f).ToString("F2");
                percentages[i] = i.ToString();
            }
            for (int i = 0; i < roadSpeeds.Length; i++) roadSpeeds[i] = i.ToString();
            Label(root, "ENGINE PROFILE", 36, 11, 300, 24, 15, Muted, true);
            six = ProfileButton(1, controls.Six, 36, 108);
            eight = ProfileButton(2, controls.Eight, 150, 88);
            hemi = ProfileButton(3, controls.Hemi, 244, 94);
            ten = ProfileButton(4, controls.Ten, 344, 96);
            four = ProfileButton(5, controls.Four, 446, 78);
            blacktop = ProfileButton(6, controls.Blacktop, 530, 78);
            gt3 = ProfileButton(7, controls.Gt3, 614, 92);
            description = Label(root, "", 722, 24, 340, 27, 15, White, true);
            timing = Label(root, "", 722, 53, 340, 25, 15, Muted);
            state = Label(root, "OFF", 486, 11, 220, 24, 15, Muted, true, TextAnchor.MiddleRight);
            start = ButtonAt(root, "START ENGINE", 1074, 26, 170, 50, Amber, ToggleEngine);

            Bar(root, 36, 98, 1208, 140, Panel);
            Bar(root, 865, 118, 1, 100, Track);
            rpm = Label(root, "0", 58, 105, 180, 68, 56, White, true);
            Label(root, "RPM", 244, 128, 110, 36, 19, Muted, true);
            Bar(root, 384, 118, 1, 43, Track);
            gear = Label(root, "N", 415, 109, 52, 62, 49, Amber, true);
            Label(root, "GEAR", 470, 128, 86, 36, 17, Muted, true);
            Bar(root, 570, 118, 1, 43, Track);
            speed = Label(root, "0", 591, 109, 135, 62, 49, White, true, TextAnchor.MiddleRight);
            Label(root, "KM/H", 744, 128, 96, 36, 17, Muted, true);
            boost = Label(root, "0.00", 895, 109, 153, 62, 49, White, true);
            meterTitle = Label(root, "", 1040, 129, 178, 34, 17, Mint, true, TextAnchor.MiddleRight);
            tach = Meter(60, 778, TachThousands * 8, 8);
            pressure = Meter(896, 322, 25, 5);

            RectTransform drive = Section("01", "ENGINE", 36, Amber);
            releaseFx = ButtonAt(drive, "SHIFT + FLUTTER", 204, 8, 166, 36, Track, ToggleReleaseFx);
            refresh += () => Highlight(releaseFx, controls.Profile.ReleaseFx);
            modes[(int)BenchMode.WhineTest] = ButtonAt(drive, "WHINE TEST  /  W", 204, 8, 166, 36, Track, ToggleWhineTest);
            throttle = Fader(drive, 0, "Throttle", () => controls.Throttle, null, Amber);
            pedal = ButtonAt(drive, "HOLD TO REV    /    SPACE", 22, 116, 348, 40, Amber, null);
            WhileHeld(pedal, active => held = active);
            Fader(drive, 2, "Engine load", () => controls.Load, x => controls.Load = x, Amber);
            manualRpm = Fader(drive, 3, "Manual RPM", () => controls.ManualRpm, x =>
            {
                controls.ManualRpm = x;
                if (!switching) controls.Mode = BenchMode.RpmHold;
            }, Amber, controls.Profile.Idle, controls.Profile.Redline, "N0");
            ModeButton(drive, BenchMode.Auto, "AUTO", 22, 72);
            ModeButton(drive, BenchMode.Manual, "MANUAL", 100, 89);
            ModeButton(drive, BenchMode.Neutral, "N", 195, 51);
            ModeButton(drive, BenchMode.RpmHold, "RPM HOLD", 252, 118);
            shiftDown = ButtonAt(drive, "Q   /   SHIFT DOWN", 22, 333, 170, 41, Track,
                () => controls.RequestShift(-1)).transform.parent.GetComponent<Button>();
            shiftUp = ButtonAt(drive, "SHIFT UP   /   E", 200, 333, 170, 41, Track,
                () => controls.RequestShift(1)).transform.parent.GetComponent<Button>();

            RectTransform mix = Section("02", "CHANNEL MIX", 444, Mint);
            Fader(mix, 0, "Exhaust", () => controls.Profile.Exhaust, x => controls.Profile.Exhaust = x, Mint);
            Fader(mix, 1, "Intake", () => controls.Profile.Intake, x => controls.Profile.Intake = x, Mint);
            Fader(mix, 2, "Combustion", () => controls.Profile.Combustion, x => controls.Profile.Combustion = x, Mint);
            Fader(mix, 3, controls.Profile.ChannelName, () => controls.Profile.ChannelLevel,
                x => controls.Profile.ChannelLevel = x, Mint, dynamicTitle: () => controls.Profile.ChannelName);
            Fader(mix, 4, "Mechanical", () => controls.Profile.Mechanical, x => controls.Profile.Mechanical = x, Mint);
            Fader(mix, 5, "Master", () => controls.Master, x => controls.Master = x, White);

            RectTransform tune = Section("03", "ACOUSTICS", 852, White);
            Fader(tune, 0, "Exhaust length", () => controls.Profile.Length, x => controls.Profile.Length = x, White, 1.8f, 3.8f, "0.00 m");
            Fader(tune, 1, "Pipe reflection", () => controls.Profile.Reflection, x => controls.Profile.Reflection = x, White, 0f, 0.8f);
            Fader(tune, 2, "Intake resonance", () => controls.Profile.PlenumHz, x => controls.Profile.PlenumHz = x, White, 180f, 540f, "0 Hz");
            Fader(tune, 3, "Pulse sharpness", () => controls.Profile.Edge, x => controls.Profile.Edge = x, White);
            Fader(tune, 4, "Cycle variation", () => controls.Profile.Variation, x => controls.Profile.Variation = x, White);
            ButtonAt(tune, "RESET MIX & ACOUSTICS", 22, 330, 348, 42, Track, () =>
            {
                controls.Profile.Reset();
                controls.Master = 0.75f;
                refresh();
            });
            help = Label(root, "", 36, 661, 1000, 35, 17, Muted);
            brake = ButtonAt(root, "BRAKE   /   S", 1050, 659, 194, 40, Track, null);
            WhileHeld(brake, active => braking = active);
            SelectProfile(controls.Profile);
        }

        private Text ProfileButton(int key, EngineProfile profile, int x, int width)
        {
            Text label = ButtonAt(root, key + "  " + profile.Name, x, 39, width, 42, Track, () => SelectProfile(profile));
            label.fontSize = 14;
            return label;
        }

        public void SelectProfile(EngineProfile profile)
        {
            if (!profile.Supercharged && controls.Mode == BenchMode.WhineTest)
                controls.Mode = BenchMode.Auto;
            modes[(int)BenchMode.WhineTest].transform.parent.gameObject.SetActive(profile.Supercharged);
            releaseFx.transform.parent.gameObject.SetActive(profile.Turbocharged);
            bool atIdle = manualRpm.value == manualRpm.minValue;
            switching = true;
            manualRpm.minValue = profile.Idle;
            manualRpm.maxValue = profile.Redline;
            if (atIdle) manualRpm.value = profile.Idle;
            switching = false;
            controls.Profile = profile;
            Highlight(six, profile == controls.Six);
            Highlight(eight, profile == controls.Eight);
            Highlight(hemi, profile == controls.Hemi);
            Highlight(ten, profile == controls.Ten);
            Highlight(four, profile == controls.Four);
            Highlight(blacktop, profile == controls.Blacktop);
            Highlight(gt3, profile == controls.Gt3);
            description.text = profile.Description;
            timing.text = profile.Timing;
            meterTitle.text = profile.Boosted ? "BOOST  /  BAR" : "THROTTLE  /  %";
            for (int i = 0; i < scale.Length; i++)
                scale[i].text = profile.Boosted ? pressures[i * 20] : percentages[i * 20];
            refresh();
        }

        private static void Highlight(Text button, bool active)
        {
            button.color = active ? Ink : White;
            button.transform.parent.GetComponent<Image>().color = active ? Amber : Track;
        }

        private void ModeButton(RectTransform parent, BenchMode mode, string title, int x, int width)
        {
            modes[(int)mode] = ButtonAt(parent, title, x, 282, width, 40, Track, () => controls.Mode = mode);
        }

        private void ToggleEngine()
        {
            controls.Running = !controls.Running;
            start.text = controls.Running ? "STOP ENGINE" : "START ENGINE";
            start.transform.parent.GetComponent<Image>().color = controls.Running ? Red : Amber;
        }

        private void ToggleReleaseFx()
        {
            EngineProfile profile = controls.Profile;
            profile.ReleaseFx = !profile.ReleaseFx;
            Highlight(releaseFx, profile.ReleaseFx);
        }

        public void ToggleWhineTest()
        {
            if (!controls.Profile.Supercharged) return;
            controls.Mode = controls.Mode == BenchMode.WhineTest ? BenchMode.Auto : BenchMode.WhineTest;
        }

        public void Update(EngineSynth synth, bool space, bool brakeKey)
        {
            if (!Application.isFocused) held = braking = false;
            BenchMode mode = controls.Mode;
            bool drive = mode == BenchMode.Auto || mode == BenchMode.Manual;
            bool shifting = synth != null && synth.Shifting;
            int selectedGear = synth != null ? synth.Gear : 0;
            controls.Brake = drive && (braking || brakeKey);
            bool rev = held || space;
            controls.Throttle = rev ? 1f : throttle.value;
            pedal.text = rev && !controls.Brake ? "FULL THROTTLE" : "HOLD TO REV    /    SPACE";
            brake.color = controls.Brake ? Red : White;
            if (highlighted != (int)mode)
            {
                highlighted = (int)mode;
                for (int i = 0; i < modes.Length; i++)
                    Highlight(modes[i], i == highlighted);
                help.text = mode == BenchMode.WhineTest
                    ? "Set throttle to 0%.   Hold SPACE for 0.4 s, release for 0.3 s and repeat.   W   Return to Auto"
                    : "SPACE   Throttle       Q / E   Shift       A   Auto       M   Manual       N   Free rev       Drag Manual RPM to hold speed.";
            }
            bool canShift = drive && controls.Running && !shifting;
            shiftDown.interactable = canShift && selectedGear > 1;
            shiftUp.interactable = canShift && selectedGear > 0 && selectedGear < 6;
            gear.text = gears[selectedGear];
            speed.text = roadSpeeds[Mathf.Clamp(Mathf.RoundToInt(synth != null ? synth.SpeedKmh : 0f), 0, 400)];
            float current = synth != null ? synth.CurrentRpm : 0f;
            bool boosted = controls.Profile.Boosted;
            float meter = synth == null ? 0f : (boosted ? synth.BoostBar : synth.Pedal);
            rpm.text = speeds[Mathf.Clamp(Mathf.RoundToInt(current * 0.1f), 0, speeds.Length - 1)];
            boost.text = (boosted ? pressures : percentages)[Mathf.Clamp(Mathf.RoundToInt(meter * 100), 0, 100)];
            state.text = controls.Running ? (current < 650f ? "STARTING" : "RUNNING")
                : (current > 0f ? "STOPPING" : "OFF");
            state.color = controls.Running ? Mint : Muted;
            if (controls.Running && shifting) state.text = "SHIFTING";
            if (controls.Running && synth != null && synth.ShiftBlocked)
            {
                state.text = "OVERREV PROTECTION";
                state.color = Red;
            }
            int limit = Mathf.RoundToInt(controls.Profile.Redline / 125f);
            for (int i = 0; i < tach.Length; i++)
                tach[i].color = i >= limit ? Ink : i < Mathf.RoundToInt(current / 125f) ? (i >= limit - 8 ? Red : Amber) : Track;
            for (int i = 0; i < pressure.Length; i++)
                pressure[i].color = i < Mathf.RoundToInt(meter * pressure.Length) ? Mint : Track;
        }

        private RectTransform Section(string number, string title, int x, Color color)
        {
            var panel = Bar(root, x, 255, 392, 392, Panel).rectTransform;
            panel.name = title;
            Label(panel, number, 22, 9, 40, 36, 16, color, true);
            Label(panel, title, 62, 9, 270, 36, 18, White, true);
            Bar(panel, 22, 51, 348, 1, Track);
            return panel;
        }

        private Image[] Meter(float x, float width, int count, int major)
        {
            var segments = new Image[count];
            float step = width / count;
            for (int i = 0; i < count; i++)
                segments[i] = Bar(root, x + step * i, 178, step - 3, 19, Track);
            for (int i = 0; i <= count / major; i++)
            {
                bool isTach = count == TachThousands * 8;
                string mark = isTach ? i.ToString() : (0.2f * i).ToString("F1");
                var label = Label(root, mark, x + step * major * i - 20, 201, 40, 24, 14, Muted, true, TextAnchor.MiddleCenter);
                if (!isTach) scale[i] = label;
            }
            return segments;
        }

        private Slider Fader(RectTransform parent, int row, string title, Func<float> read, Action<float> change,
            Color color, float min = 0, float max = 1, string format = "0%", Func<string> dynamicTitle = null)
        {
            float initial = read();
            int y = 61 + 54 * row;
            var label = Label(parent, title, 22, y, 230, 25, 18, White);
            var value = Label(parent, initial.ToString(format), 246, y, 124, 25, 17, color, true, TextAnchor.MiddleRight);
            var area = Box(parent, title, 22, y + 23, 348, 27);
            area.gameObject.AddComponent<Image>().color = Color.clear;
            var track = Bar(area, 6, 11, 336, 5, Track).rectTransform;
            var fill = Bar(track, 0, 0, 0, 0, color).rectTransform;
            var handle = Bar(track, 0, 0, 10, 13, White);
            handle.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            var slider = area.gameObject.AddComponent<Slider>();
            slider.minValue = min;
            slider.maxValue = max;
            slider.fillRect = fill;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.value = initial;
            slider.onValueChanged.AddListener(x =>
            {
                value.text = x.ToString(format);
                change?.Invoke(x);
            });
            if (change != null) refresh += () =>
            {
                slider.SetValueWithoutNotify(read());
                value.text = slider.value.ToString(format);
                if (dynamicTitle != null) label.text = area.name = dynamicTitle();
            };
            return slider;
        }

        private Text ButtonAt(RectTransform parent, string title, int x, int y, int w, int h, Color color, Action click)
        {
            Image surface = Bar(parent, x, y, w, h, color);
            surface.name = title;
            surface.raycastTarget = true;
            Button button = surface.gameObject.AddComponent<Button>();
            button.targetGraphic = surface;
            if (click != null) button.onClick.AddListener(() => click());
            return Label(surface.rectTransform, title, 0, 0, w, h, 16, color == Track ? White : Ink, true, TextAnchor.MiddleCenter);
        }

        private static void WhileHeld(Text label, Action<bool> change)
        {
            var trigger = label.transform.parent.gameObject.AddComponent<EventTrigger>();
            OnPointer(trigger, EventTriggerType.PointerDown, () => change(true));
            OnPointer(trigger, EventTriggerType.PointerUp, () => change(false));
        }

        private static void OnPointer(EventTrigger trigger, EventTriggerType type, Action action)
        {
            var entry = new EventTrigger.Entry { eventID = type };
            entry.callback.AddListener(_ => action());
            trigger.triggers.Add(entry);
        }

        private Text Label(Transform parent, string title, float x, float y, float w, float h, int size,
            Color color, bool bold = false, TextAnchor align = TextAnchor.MiddleLeft)
        {
            Text text = Box(parent, title, x, y, w, h).gameObject.AddComponent<Text>();
            text.font = font;
            text.text = title;
            text.fontSize = size;
            text.color = color;
            text.alignment = align;
            text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            text.raycastTarget = false;
            return text;
        }

        private static Image Bar(Transform parent, float x, float y, float w, float h, Color color)
        {
            Image bar = Box(parent, "Bar", x, y, w, h).gameObject.AddComponent<Image>();
            bar.color = color;
            bar.raycastTarget = false;
            return bar;
        }

        private static RectTransform Box(Transform parent, string name, float x, float y, float w, float h)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.sizeDelta = new Vector2(w, h);
            rect.anchoredPosition = new Vector2(x, -y);
            return rect;
        }
    }
}
