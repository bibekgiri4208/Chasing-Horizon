using System;
using UnityEngine;
using UnityEngine.UI;
using Option = MenuSettings.Option;

public sealed partial class SettingsScreen
{
    private static readonly Color PauseRow = new Color32(38, 42, 49, 255);
    private static readonly Color PaperShade = new Color32(229, 224, 211, 255);
    private static readonly Color RedShade = new Color32(184, 0, 41, 255);
    private TrackPauseMenu pause;
    private SettingsButton cameraMode, rain, night;
    private Action refreshDriving;

    internal void BuildPause(TrackPauseMenu owner, bool canChangeView)
    {
        pause = owner;
        var island = owner.gameObject.scene.name == "Free Roam" ? FindAnyObjectByType<FreeRoamWorld>() : null;
        Initialize(new[] { "Graphics", "Camera", island ? "Map" : "Weather", "Sound", "Controls" }, 3);
        var shell = new Color32(15, 20, 27, 255);
        Face(frame, "Ink", 101, 149, 1449, 666, Ink, 29, .055f);
        Face(frame, "Red lower lip", 105, 159, 1437, 652, Red, 26, .055f);
        Face(frame, "Outer edge", 112, 150, 1434, 653, shell, 26, .055f, 3, new Color32(133, 133, 128, 255));
        Face(frame, "Panel", 112, 153, 1430, 650, shell, 26, .055f);
        Face(frame, "Title stripe ink", 156, 107, 405, 50, Ink, 5, .4f);
        Face(frame, "Title stripe", 165, 111, 327, 61, Red, 12, .4f);
        Stripes(497, 111, 41, 14);
        var title = Face(frame, "Resume", 121, 83, 356, 83, Paper, 17, .31f, 6, Ink);
        title.bottom = PaperShade;
        var left = Face(title.transform, "Bar", 47, 20, 26, 40, Ink, 2, .32f);
        var right = Face(title.transform, "Bar", 70, 20, 26, 40, Ink, 2, .32f);
        var titleText = Text(title.transform, "PAUSE", 110, 38, 218, 55, Ink, true);
        var resume = tabs[7] = Button(title, pause.Resume);
        resume.highlight = (focus, pressed) =>
        {
            titleText.text = focus ? "RESUME" : "PAUSE";
            titleText.fontSize = focus ? 46 : 55;
            titleText.color = left.color = right.color = focus ? Red : Ink;
        };

        Face(frame, "Submenu", 577, 195, 946, 593, Panel, 25, .08f, 7, Red);
        Face(frame, "Rule backing", 638, 183, 879, 30, Panel, 4, .5f);
        Face(frame, "Rule", 837, 187, 614, 21, Red, 1, .62f).bottom = RedShade;
        Stripes(1450, 187, 21, 16);
        var tab = Face(frame, "Category", 621, 165, 267, 59, Paper, 12, .38f, 5, Ink);
        tab.bottom = PaperShade;
        heading = Text(tab.transform, "", 5, 28, 252, 39, Ink, true);
        int[] cells = { 0, 1, island ? -2 : 15, 2, 3 };
        for (int i = 0; i < categories.Length; i++)
            PauseCard(i, categories[i], 173 - i * 3.7f, 211 + i * 76.5f, 420, 68, cells[i]);
        Face(frame, "Divider", 165, 614, 390, 4, Muted, 2);
        PauseCard(5, "Restart", 153, 639, 410, 64, 14);
        PauseCard(6, "Exit to Main Menu", 147, 710, 405, 64, -1);
        CreatePages();
        BuildPauseGraphics(pages[0].transform);
        BuildDrivingPages(canChangeView, island);
        BuildAudio(pages[SoundPage].transform);
        BuildControls(pages[ControlsPage].transform);
        BuildDialog();
    }

    private void Stripes(float x, float y, float h, float w)
    {
        float slope = h > 30 ? .4f : .65f;
        for (int i = 0; i < 3; i++)
            Face(frame, "Speed stripe", x + i * (w + 5) - h * slope / 2, y, w + h * slope, h, Red, 1, slope)
                .bottom = RedShade;
    }

    private void PauseCard(int index, string title, float x, float y, float w, float h, int cell)
    {
        bool action = index >= categories.Length;
        var face = Face(frame, title, x, y, w, h, Paper, 13, .29f, 2, Ink);
        var button = tabs[index] = Button(face, () =>
        {
            if (!action) Activate(index);
            else if (index == 5) pause.Restart();
            else pause.ExitToMenu();
        });
        Graphic icon;
        if (cell >= 0) icon = Icon(face.transform, cell, 60, h / 2, cell is 2 or 3 ? 56 : 49, Ink);
        else if (cell == -2)
        {
            icon = At(face.transform, "Map icon", 38, 13, 44, 42).gameObject.AddComponent<IslandMapIcon>();
            icon.raycastTarget = false;
        }
        else
        {
            var exit = At(face.transform, "Exit", 35, 9, 46, 46).gameObject.AddComponent<MenuIconGraphic>();
            exit.symbol = MenuIconGraphic.Symbol.Quit;
            exit.raycastTarget = false;
            icon = exit;
        }
        var label = Text(face.transform, title, 111, h / 2 - 2, action ? 276 : 237, action ? 31 : 35, Ink,
            false, action ? .87f : .94f);
        var arrow = action ? null : Icon(face.transform, 5, w - 32, h / 2, 31, Ink);
        button.highlight = (focus, pressed) =>
        {
            bool active = focus || index == category;
            face.color = active ? Red : Paper;
            face.bottom = active ? RedShade : PaperShade;
            face.edge = active ? Color.white : Ink;
            face.stroke = active ? 4 : 2;
            face.SetVerticesDirty();
            icon.color = label.color = active ? Color.white : Ink;
            if (arrow) arrow.color = label.color;
            face.canvasRenderer.SetAlpha(pressed ? .8f : 1);
        };
        button.highlight(false, false);
    }

    private static float PauseRowX(float y) => 648 - (y - 233) * .056f;

    private void BuildPauseGraphics(Transform parent)
    {
        displayNotice = Text(parent, "", 896, 220, 595, 17, Paper, true);
        displayNotice.enableAutoSizing = true;
        displayNotice.fontSizeMax = 17;
        displayNotice.fontSizeMin = 13;
        Setting(parent, Option.Mode, "Display Mode", 234, 43);
        Setting(parent, Option.Resolution, "Resolution", 283, 43);
        Setting(parent, Option.Sync, "V-Sync", 333, 43);
        Setting(parent, Option.Limit, "Frame Limit", 384, 43);
        Text(parent, "QUALITY", 649, 461, 150, 32, Muted);
        Face(parent, "Separator", 794, 461, 671, 3, Muted, 1.5f);
        Setting(parent, Option.Overall, "Overall Quality", 487, 35);
        Setting(parent, Option.Scale, "Render Scale", 526, 34);
        Setting(parent, Option.Shadows, "Shadows", 564, 34);
        Setting(parent, Option.Textures, "Textures", 602, 34);
        Setting(parent, Option.Effects, "Effects", 640, 34);
        Setting(parent, Option.AA, "Anti-Aliasing", 678, 34);
        Setting(parent, Option.Post, "Post Processing", 716, 38);
    }

    private void BuildDrivingPages(bool canChangeView, FreeRoamWorld island)
    {
        var cameraPage = pages[1].transform;
        var weatherPage = pages[2].transform;
        if (canChangeView)
        {
            var face = Face(cameraPage, "Camera View", 646, 240, 846, 56, PauseRow, 12, .15f);
            Text(face.transform, "Camera View", 30, 26, 420, 28, Paper);
            var rail = Face(face.transform, "Selector", 480, 6, 350, 44, Panel, 22, 0, 2.6f, Line);
            Icon(rail.transform, 7, 30, 22, 29, Paper, true);
            Icon(rail.transform, 7, 320, 22, 29, Paper);
            var view = Text(rail.transform, "", 48, 21, 254, 26, Paper, true);
            refreshDriving += () => view.text = MenuSettings.FirstPerson ? "1st Person" : "3rd Person";
            cameraMode = Button(face, () =>
            {
                MenuSettings.SetFirstPerson(!MenuSettings.FirstPerson);
                refreshDriving();
                pause.CaptureBackdrop();
            });
            cameraMode.clickAt = p => { if (p >= 480) cameraMode.onClick.Invoke(); };
            HighlightRow(cameraMode, face, rail, false);
        }
        else Text(cameraPage, "This race uses a fixed camera.", 662, 268, 785, 28, Muted);

        if (island)
        {
            var chart = At(weatherPage, "Driving map", 664, 242, 520, 520).gameObject.AddComponent<IslandChart>();
            chart.Bind(island);
            Text(weatherPage, "SAKURA ISLAND", 1214, 268, 250, 29, Paper);
            Text(weatherPage, "NORTH UP", 1214, 306, 226, 19, Muted);
            string[] legend={"Main highway","Mountain touge","Hill climb","Lakeside","Village","Connectors"};
            for(int i=0;i<legend.Length;i++)
                Text(weatherPage,legend[i],1214,366+i*37,250,23,IslandChart.Ink[i]);
            Text(weatherPage, "Harbour", 1214, 614, 240, 23, IslandChart.Harbour);
            Text(weatherPage, "Lighthouse", 1214, 648, 240, 23, IslandChart.Beacon);
            Text(weatherPage, "You are here", 1214, 701, 240, 23, IslandChart.Position);
            return;
        }
        if (!pause.weather)
        {
            Text(weatherPage, "Rain and Night are available on Touge Downhill.", 662, 268, 810, 28, Muted);
            return;
        }
        rain = WeatherRow("Rain", 240, () => pause.weather.Rainy, pause.weather.SetRainy);
        night = WeatherRow("Night", 306, () => pause.weather.NightMode, pause.weather.SetNightMode);
        Text(weatherPage, "Weather changes gradually when you resume.", 654, 401, 810, 23, Muted);

        SettingsButton WeatherRow(string name, float y, Func<bool> read, Action<bool> set)
        {
            var face = Face(weatherPage, name, PauseRowX(y), y, 846, 56, PauseRow, 12, .15f);
            Text(face.transform, name, 30, 26, 425, 28, Paper);
            var rail = Face(face.transform, "Selector", 617, 6, 212, 44, Panel, 22, 0, 2.6f, Line);
            var button = Button(face, () => { set(!read()); refreshDriving(); });
            HighlightRow(button, face, rail, true);
            refreshDriving += ToggleFace(button, rail, read);
            return button;
        }
    }
}
