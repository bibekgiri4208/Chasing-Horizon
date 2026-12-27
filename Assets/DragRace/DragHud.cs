using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static SessionOverlay;

namespace ChasingHorizon.Drag
{
    internal sealed class DragHud
    {
        private static readonly Color Mint = new Color32(75, 244, 182, 255);
        private static readonly Color Panel = new Color32(12, 19, 27, 222);
        private readonly TMP_FontAsset font;
        private readonly TMP_Text speed, gear, rpm, throttle, clock, metres, cue, prompt, result, stats;
        private readonly RectTransform progress, pedal, cluster, timing, message, sheet, zone;
        private readonly Image[] tach = new Image[40];
        private readonly Button again;

        public DragHud(DragRace race)
        {
            font = race.font;
            var ui = new SessionOverlay("Drag telemetry", race.transform, null, Color.clear);
            timing = Box("Timing", ui.Root, 36, 32, 306, 107, Panel).rectTransform;
            Box("Stripe", timing, 0, 0, 6, 107, Red);
            TextAt(timing, "ELAPSED", 23, 8, 110, 24, 17, Muted);
            clock = TextAt(timing, "0.000", 20, 27, 154, 60, 44, Paper);
            metres = TextAt(timing, "", 166, 44, 120, 36, 17, Paper, TextAlignmentOptions.Right);
            progress = Bar(timing, "Distance", 22, 88, 263, 5, Red);

            cluster = Box("Instruments", ui.Root, -453, -233, 417, 197, Panel).rectTransform;
            cluster.anchorMin = cluster.anchorMax = Vector2.right;
            Box("Gear tab", cluster, 19, 18, 84, 85, Red);
            gear = TextAt(cluster, "", 19, 13, 84, 90, 68, Paper, TextAlignmentOptions.Center);
            speed = TextAt(cluster, "", 109, -1, 174, 113, 86, Paper, TextAlignmentOptions.Right);
            TextAt(cluster, "KM/H", 301, 59, 99, 36, 26, Muted);
            rpm = TextAt(cluster, "", 301, 14, 106, 33, 19, Paper);
            for (int i = 0; i < tach.Length; i++)
                tach[i] = Box("Rev", cluster, 20 + 9.45f * i, 116, 7.4f, 21, Track);
            zone = Box("Shift window", cluster, 20, 141, 0, 5, Mint).rectTransform;
            TextAt(cluster, "THROTTLE", 20, 151, 113, 34, 17, Muted);
            pedal = Bar(cluster, "Throttle", 133, 164, 192, 9, Paper);
            throttle = TextAt(cluster, "", 328, 152, 70, 32, 19, Paper, TextAlignmentOptions.Right);
            cue = TextAt(cluster, "", 20, -58, 377, 54, 34, Mint, TextAlignmentOptions.Right);
            cue.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2, -3);

            message = Box("Launch procedure", ui.Root, -246, 35, 492, 57, Panel).rectTransform;
            message.anchorMin = message.anchorMax = new Vector2(.5f, 1);
            prompt = TextAt(message, "", 8, 0, 476, 57, 23, Paper, TextAlignmentOptions.Center);
            var keys = Box("Controls", ui.Root, 36, -108, 391, 72, Panel).rectTransform;
            keys.anchorMin = keys.anchorMax = Vector2.zero;
            TextAt(keys, "W   GAS       S   BRAKE       Q / E   SHIFT", 17, 4, 362, 35, 20, Paper);
            TextAt(keys, "R   RESTART                 ESC   MENU", 17, 35, 354, 29, 17, Muted);

            sheet = Box("Time slip", ui.Frame, 75, 226, 470, 454, RallyMenuTheme.Panel).rectTransform;
            Box("Stripe", sheet, 0, 0, 470, 8, Red);
            TextAt(sheet, $"CHASING HORIZON    /    {DragDrive.Finish} M", 32, 25, 405, 32, 20, Muted);
            result = TextAt(sheet, "", 29, 53, 418, 83, 60, Paper);
            stats = TextAt(sheet, "", 33, 142, 406, 119, 25, Paper);
            again = Action("RESTART RACE", 279, true);
            again.onClick.AddListener(race.Restart);
            Action("RETURN TO MENU", 359, false).onClick.AddListener(race.ReturnToMenu);
            sheet.gameObject.SetActive(false);

            Button Action(string label, float y, bool primary)
            {
                var rect = Rect(label, sheet, 35, y, 400, 58);
                var button = RallyMenuTheme.AddCardButton(rect, primary);
                TextAt(rect, label, 0, 0, 400, 58, 27, primary ? Paper : RallyMenuTheme.Ink, TextAlignmentOptions.Center);
                return button;
            }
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
            var rail = Box(name, parent, x, y, w, h, Track);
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
                    result.color = foul ? Red : Mint;
                    stats.text = foul ? "Brake released before green.\nHold S through all three ambers." :
                        $"REACTION<pos=48%>{car.Reaction:0.000} S\nTRAP SPEED<pos=48%>{car.TrapKmh:0.0} KM/H\nFINISH GEAR<pos=48%>{car.Gear}";
                    EventSystem.current.SetSelectedGameObject(again.gameObject);
                }
                else EventSystem.current.SetSelectedGameObject(null);
            }
            bool launching = !done && (car.Reaction < 0 || car.Elapsed - car.Reaction < .55f);
            message.gameObject.SetActive(launching);
            if (launching)
            {
                prompt.color = car.State == Stage.Green ? Mint : Paper;
                prompt.text = car.State switch
                {
                    Stage.Grid => "HOLD S TO STAGE    /    W TO REV",
                    Stage.Countdown => "HOLD S    /    RELEASE ON GREEN",
                    _ => car.Reaction < 0 ? "GO!    RELEASE S  +  HOLD W" : "GO!"
                };
            }
            if (!done)
            {
                clock.SetText("{0:0.000}", car.Elapsed);
                metres.SetText("{0:0} / {1:0} M", Mathf.Floor(car.Distance), DragDrive.Finish);
                progress.localScale = new Vector3(car.Distance / DragDrive.Finish, 1, 1);
            }
            speed.SetText("{0:0}", Mathf.Round(car.Kmh));
            gear.SetText("{0:0}", car.Gear);
            rpm.SetText("{0:0} RPM", Mathf.Round(car.Rpm));
            throttle.SetText("{0:0}%", Mathf.Round(car.Throttle * 100));
            pedal.localScale = new Vector3(car.Throttle, 1, 1);
            float low = car.ShiftTarget - car.shiftWindow;
            float high = car.ShiftTarget + 90;
            float scale = car.redline * 1.055f;
            zone.gameObject.SetActive(car.CanUpshift);
            zone.anchoredPosition = new Vector2(20 + 378 * low / scale, -141);
            zone.sizeDelta = new Vector2(378 * (high - low) / scale, 5);
            for (int i = 0; i < tach.Length; i++)
            {
                float mark = (i + .5f) * scale / tach.Length;
                bool lit = car.Rpm >= mark;
                tach[i].color = mark >= car.redline - 120 ? (lit ? Red : new Color32(142, 32, 52, 255)) :
                    car.CanUpshift && mark >= low && mark <= high ? (lit ? Mint : new Color32(28, 108, 90, 255)) :
                    lit ? Paper : Track;
            }
            cue.color = car.Grade == ShiftGrade.Early || car.Spinning ? RallyMenuTheme.Focus :
                car.Grade == ShiftGrade.Late || car.Limiting ? Red : Mint;
            cue.text = done || car.Reaction < 0 ? "" : car.Grade switch
            {
                ShiftGrade.Early => "EARLY",
                ShiftGrade.Perfect => "PERFECT",
                ShiftGrade.Late => "LATE",
                _ => car.Spinning ? "WHEELSPIN" : car.CanUpshift && car.Rpm >= low && car.Speed > 3 ? "SHIFT  /  E" : ""
            };
        }
    }
}
