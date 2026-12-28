using UnityEngine;
using UnityEngine.UI;

public sealed partial class SettingsScreen
{
    // ArcadeCarController, RacingChaseCamera and TrackPauseMenu read devices
    // directly. The generic Player map's Attack / Jump etc. aren't driving actions.
    private void BuildControls(Transform parent)
    {
        if (pause)
        {
            var fit = At(parent, "Controls frame", 263, 64, 1672, 941);
            fit.localScale = new Vector3(.747f, .84f, 1);
            parent = fit;
        }
        var viewport = Face(parent, "Bindings", 510, 205, 1090, 617, Panel, 8);
        viewport.gameObject.AddComponent<RectMask2D>();
        var content = At(viewport.transform, "Instructions", 0, 0, 1090, 0);
        controls = viewport.gameObject.AddComponent<ScrollRect>();
        controls.viewport = viewport.rectTransform;
        controls.content = content;
        controls.horizontal = false;
        controls.movementType = ScrollRect.MovementType.Clamped;
        controls.scrollSensitivity = 48;
        scrollFocus = Button(viewport, () => Focus(scrollFocus));
        var rail = Face(parent, "Scroll track", 1590, 208, 6, 610, Line, 3);
        var thumb = Face(rail.transform, "Thumb", 0, 0, 0, 0, Muted, 3);
        Stretch(thumb.rectTransform);
        var bar = rail.gameObject.AddComponent<Scrollbar>();
        rail.raycastTarget = true;
        bar.navigation = new Navigation { mode = Navigation.Mode.None };
        bar.transition = Selectable.Transition.None;
        bar.direction = Scrollbar.Direction.BottomToTop;
        bar.handleRect = thumb.rectTransform;
        controls.verticalScrollbar = bar;
        scrollFocus.highlight = (focus, pressed) => thumb.color = focus ? Red : Muted;

        int y = 0;
        bool gamepad = false;
        void Header(string title)
        {
            Text(content, title, 7, y + 21, 210, 33, Muted);
            Face(content, "Separator", 209, y + 21, 856, 3, Muted, 1.5f);
            y += 51;
        }
        void Binding(string action, params string[] keys)
        {
            var row = Face(content, action, 7, y, 1059, 45, Row, 10);
            Text(row.transform, action, 35, 21.5f, 580, 27, Paper);
            float right = 1031;
            for (int i = keys.Length - 1; i >= 0; i--)
            {
                string key = keys[i];
                if (gamepad)
                {
                    int cell = key switch
                    {
                        "RT" or "LT" => 8, "RB" or "LB" => 9, "LS" or "RS" => 11,
                        "Menu" => 12, "View" => 13, _ => 10
                    };
                    right -= 48;
                    if (cell >= 12) Icon(row.transform, 10, right + 24, 22.5f, 38, Paper);
                    var icon = Icon(row.transform, cell, right + 24, 22.5f, cell == 13 ? 31 : 40,
                        cell >= 12 ? Ink : Paper, key == "LT" || key == "LB");
                    if (cell < 10)
                    {
                        icon.rectTransform.sizeDelta = new Vector2(58, 40);
                        icon.rectTransform.anchoredPosition -= new Vector2(9, 0);
                    }
                    if (cell < 12) Text(row.transform, key, right, cell == 8 ? 19 : 21, 48,
                        cell == 11 ? 16 : cell == 10 ? 24 : 19, Ink, true);
                    right -= 18;
                    continue;
                }
                float width = Mathf.Max(49, 22 + key.Length * 14);
                right -= width;
                var cap = Face(row.transform, key, right, 5, width, 35, Paper, 7);
                Text(cap.transform, key, 0, 16.5f, width, 21, Ink, true);
                right -= 10;
            }
            y += 52;
        }
        Header("KEYBOARD");
        Binding("Accelerate", "W", "Up");
        Binding("Brake / Reverse", "S", "Down");
        Binding("Steer left", "A", "Left");
        Binding("Steer right", "D", "Right");
        Binding("Handbrake", "Space");
        Binding("Reset car", "R");
        Binding("Toggle free look", "V");
        Binding("Look around", "Mouse");
        Binding("Recapture free look", "Left click");
        Binding("Pause / Resume", "Esc");
        Binding("Restart at finish · Touge", "Enter");
        Binding("Accelerate / Brake · Drag Race", "W", "S");
        Binding("Shift up / down · Drag Race", "E", "Q");
        Binding("Restart · Drag Race", "R");
        y += 17;
        gamepad = true;
        Header("GAMEPAD");
        Binding("Accelerate", "RT");
        Binding("Brake / Reverse", "LT");
        Binding("Steer", "LS");
        Binding("Handbrake", "B");
        Binding("Reset car", "View");
        Binding("Toggle free look", "Y");
        Binding("Look around", "RS");
        Binding("Pause / Resume", "Menu");
        Binding("Restart at finish · Touge", "A");
        Binding("Shift up / down · Drag Race", "RB", "LB");
        // The last scroll position starts exactly at the Gamepad heading.
        content.sizeDelta = new Vector2(1090, y + 46);
    }
}
