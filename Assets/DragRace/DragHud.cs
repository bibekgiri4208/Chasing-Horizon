using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static SessionOverlay;
using Theme = RallyMenuTheme;

namespace ChasingHorizon.Drag
{
    internal sealed class DragHud
    {
        private static readonly string[] Countdown = { "READY", "3", "2", "1" };
        private readonly TMP_FontAsset font;
        private readonly TMP_Text speed, gear, throttle, clock, metres, cue, signal, result, stats;
        private readonly RectTransform root, progress, pedal, timing, message, sheet;
        private readonly DragTachometer tach;
        private readonly Button again;

        public DragHud(DragRace race)
        {
            font = race.font;
            var ui = new SessionOverlay("Drag telemetry", race.transform, null, Color.clear);
            root = ui.Root;
            timing = Rect("Timing", root, 36, 32, 312, 112);
            Surround(timing, 24, 312, 88);
            Card(timing, "Timer face", 0, 0, 312, 64);
            Card(timing, "Time tab", -4, -2, 111, 67, true);
            TextAt(timing, "TIME", -4, -2, 111, 67, 28, Color.white, TextAlignmentOptions.Center);
            clock = TextAt(timing, "0.000", 107, -2, 178, 64, 49, Theme.Ink, TextAlignmentOptions.Center);
            progress = Bar(timing, "Distance", 24, 86, 122, 8, Theme.Accent);
            metres = TextAt(timing, "", 150, 72, 130, 35, 18, Theme.Paper, TextAlignmentOptions.Right);

            var cluster = Rect("Instruments", root, -382, -321, 346, 285);
            cluster.anchorMin = cluster.anchorMax = Vector2.right;
            Card(cluster, "Gear tab", 23, 125, 128, 78, true);
            gear = TextAt(cluster, "", 26, 120, 76, 82, 63, Color.white, TextAlignmentOptions.Center);
            var dial = Rect("Analog tachometer", cluster, 100, 0, 244, 244);
            tach = dial.gameObject.AddComponent<DragTachometer>();
            tach.Initialize(race.dialShader);
            float maximum = DragTachometer.MaximumFor(race.drive.redline);
            int thousands = Mathf.RoundToInt(maximum / 1000);
            for (int i = 0; i <= thousands; i++)
            {
                float angle = DragTachometer.Angle((float)i / thousands) * Mathf.Deg2Rad;
                float x = 122 + 83 * Mathf.Cos(angle), y = 122 - 83 * Mathf.Sin(angle);
                TextAt(dial, i.ToString(), x - 15, y - 17, 30, 34, 24, Theme.Paper, TextAlignmentOptions.Center);
            }
            TextAt(dial, "RPM\nx1000", 78, 64, 88, 40, 15, Theme.Paper, TextAlignmentOptions.Center);
            speed = TextAt(dial, "", 72, 149, 100, 48, 44, Theme.Paper, TextAlignmentOptions.Center);
            TextAt(dial, "KM/H", 80, 192, 84, 28, 19, Theme.Paper, TextAlignmentOptions.Center);
            tach.CreateNeedle();
            DragTachometer.CreateHub(dial);
            var strip = Rect("Throttle plate", cluster, 0, 238, 346, 47);
            var plate = Rect("Throttle surround", strip, 0, 0, 346 / .55f, 47 / .55f);
            plate.localScale = Vector3.one * .55f;
            var recess = plate.gameObject.AddComponent<GaragePanelGraphic>();
            recess.profile = GaragePanelGraphic.Profile.Recess;
            recess.raycastTarget = false;
            var rim = plate.gameObject.AddComponent<MenuComicOutline>();
            rim.SetInsideColor(Theme.Accent);
            rim.SetIntensity(1);
            TextAt(strip, "THROTTLE", 16, 6, 105, 34, 17, Theme.Paper);
            pedal = Bar(strip, "Throttle", 120, 20, 143, 9, Theme.Accent);
            throttle = TextAt(strip, "", 270, 6, 55, 34, 18, Theme.Paper, TextAlignmentOptions.Right);
            cue = TextAt(cluster, "", 0, -51, 340, 43, 30, Theme.Focus, TextAlignmentOptions.Right);
            cue.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2, -3);

            message = Rect("Start signal", root, -74, 37, 148, 60);
            message.anchorMin = message.anchorMax = new Vector2(.5f, 1);
            Card(message, "Signal face", 0, 0, 148, 60, true);
            signal = TextAt(message, "", 0, -2, 146, 60, 32, Color.white, TextAlignmentOptions.Center);

            sheet = Rect("Time slip", ui.Frame, 54, 226, 470, 454);
            Surround(sheet, 0, 470, 454);
            TextAt(sheet, $"CHASING HORIZON    /    {DragDrive.Finish} M", 55, 25, 352, 32, 20, Theme.Paper);
            result = TextAt(sheet, "", 51, 53, 390, 83, 56, Theme.Paper);
            stats = TextAt(sheet, "", 55, 142, 375, 119, 25, Theme.Paper);
            again = Action("RESTART RACE", 279, true);
            again.onClick.AddListener(race.Restart);
            Action("RETURN TO MENU", 359, false).onClick.AddListener(race.ReturnToMenu);
            sheet.gameObject.SetActive(false);

            Button Action(string label, float y, bool primary)
            {
                var rect = Rect(label, sheet, 43, y, 370, 58);
                var button = Theme.AddCardButton(rect, primary);
                ((MenuCardGraphic)button.targetGraphic).toonOutline = true;
                TextAt(rect, label, 0, 0, 370, 58, 27, primary ? Color.white : Theme.Ink, TextAlignmentOptions.Center);
                return button;
            }
        }

        // Scale the menu artwork separately so its ink and bevels stay in
        // proportion on small gauges without shrinking the telemetry text.
        private static void Surround(RectTransform parent, float y, float w, float h)
        {
            const float scale = .6f;
            var rect = Rect("Surround", parent, 0, y, w / scale, h / scale);
            rect.localScale = Vector3.one * scale;
            var panel = rect.gameObject.AddComponent<GaragePanelGraphic>();
            panel.profile = GaragePanelGraphic.Profile.Garage;
            panel.raycastTarget = false;
        }

        private static void Card(RectTransform parent, string name, float x, float y, float w, float h, bool red = false)
        {
            const float scale = .65f;
            var rect = Rect(name, parent, x, y, w / scale, h / scale);
            rect.localScale = Vector3.one * scale;
            var card = rect.gameObject.AddComponent<MenuCardGraphic>();
            card.primary = red;
            card.toonOutline = true;
            card.raycastTarget = false;
        }

        public void SetVisible(bool visible)
        {
            if (root.gameObject.activeSelf == visible) return;
            root.gameObject.SetActive(visible);
            if (visible && sheet.gameObject.activeSelf) EventSystem.current.SetSelectedGameObject(again.gameObject);
        }

        private TMP_Text TextAt(Transform parent, string value, float x, float y, float width, float height,
            float size, Color color, TextAlignmentOptions alignment = TextAlignmentOptions.Left)
        {
            var text = Rect(value.Length > 0 ? value : "Readout", parent, x, y, width, height)
                .gameObject.AddComponent<TextMeshProUGUI>();
            text.font = font;
            text.fontSize = size;
            text.text = value;
            text.color = color;
            text.alignment = alignment;
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            return text;
        }

        private static RectTransform Bar(Transform parent, string name, float x, float y, float w, float h, Color color)
        {
            var rail = Box(name, parent, x, y, w, h, Theme.Control);
            var fill = Box("Fill", rail.transform, 0, 0, w, h, color).rectTransform;
            fill.pivot = Vector2.up;
            return fill;
        }

        public void Refresh(DragDrive car)
        {
            bool foul = car.State == Stage.Foul;
            bool done = foul || car.State == Stage.Finished;
            if (sheet.gameObject.activeSelf != done)
            {
                sheet.gameObject.SetActive(done);
                timing.gameObject.SetActive(!done);
                if (done)
                {
                    result.text = foul ? "FALSE START" : $"{car.Elapsed:0.000} S";
                    result.color = foul ? Theme.Accent : Theme.Focus;
                    stats.text = foul ? "Brake released before green." :
                        $"REACTION<pos=48%>{car.Reaction:0.000} S\nTRAP SPEED<pos=48%>{car.TrapKmh:0.0} KM/H\nFINISH GEAR<pos=48%>{car.Gear}";
                    EventSystem.current.SetSelectedGameObject(again.gameObject);
                }
                else EventSystem.current.SetSelectedGameObject(null);
            }
            bool launching = !done && (car.Reaction < 0 || car.Elapsed - car.Reaction < .55f);
            message.gameObject.SetActive(launching);
            if (launching)
            {
                signal.text = car.State == Stage.Green ? "GO!" : Countdown[car.Lamps];
                signal.fontSize = car.State == Stage.Countdown && car.Lamps == 0 ? 32 : 45;
            }
            if (!done)
            {
                clock.SetText("{0:0.000}", car.Elapsed);
                metres.SetText("{0:0} / {1:0} M", Mathf.Floor(car.Distance), DragDrive.Finish);
                progress.localScale = new Vector3(car.Distance / DragDrive.Finish, 1, 1);
            }
            speed.SetText("{0:0}", Mathf.Round(car.Kmh));
            gear.SetText("{0:0}", car.Gear);
            throttle.SetText("{0:0}%", Mathf.Round(car.Throttle * 100));
            pedal.localScale = new Vector3(car.Throttle, 1, 1);
            tach.Follow(car);
            cue.color = car.Grade == ShiftGrade.Perfect || tach.Ready ? DragTachometer.PerfectGreen :
                car.Grade == ShiftGrade.Late || car.Limiting || car.Rpm >= tach.WarningRpm ? Theme.Accent : Theme.Focus;
            cue.text = done || car.Reaction < 0 ? "" : car.Grade switch
            {
                ShiftGrade.Early => "EARLY",
                ShiftGrade.Perfect => "PERFECT",
                ShiftGrade.Late => "LATE",
                _ => car.Spinning ? "WHEELSPIN" : car.CanPerfectShift ? "SHIFT" : ""
            };
        }
    }
}
