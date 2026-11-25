using UnityEngine;
using UnityEngine.UI;

internal sealed class TrackLoadingScreen
{
    private const float BarWidth = 1240f;
    private readonly Image fill;
    private readonly Text percent, phase;

    public TrackLoadingScreen(Transform parent, Font font)
    {
        var ui = new SessionOverlay("Track Loading Screen", parent, font, new Color32(12, 19, 27, 255));
        var frame = ui.Frame;
        for (int i = 0; i < 3; i++)
        {
            var stripe = SessionOverlay.Box("Speed stripe", frame, 1160 + i * 107, 188, 73, 480,
                i == 0 ? new Color32(68, 27, 42, 255) : new Color32(23, 35, 47, 255));
            stripe.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -27f);
        }
        SessionOverlay.Box("Top rule", frame, 216, 177, BarWidth, 2, SessionOverlay.Track);
        SessionOverlay.Box("Accent", frame, 216, 177, 116, 4, SessionOverlay.Red);
        ui.Label("Brand", frame, "CHASING HORIZON", 216, 108, 500, 60, 31, SessionOverlay.Paper);
        ui.Label("Session marker", frame, "01  /  FREE DRIVE", 920, 108, 536, 60, 27, SessionOverlay.Muted, TextAnchor.MiddleRight);
        ui.Label("Eyebrow", frame, "TRACK SESSION", 216, 281, 700, 46, 26, SessionOverlay.Red);
        ui.Label("Title", frame, "LOADING TRACK", 216, 326, 930, 140, 104, SessionOverlay.Paper);
        string car = GarageChoice.Selected == GarageCar.Tofu86 ? "TOFU86" : "RED COUPE";
        ui.Label("Selected car", frame, "GARAGE SELECTION  /  " + car, 220, 473, 830, 46, 27, SessionOverlay.Muted);
        phase = ui.Label("Load phase", frame, "", 216, 673, 850, 44, 25, SessionOverlay.Muted);
        percent = ui.Label("Percentage", frame, "", 1236, 666, 220, 54, 37, SessionOverlay.Paper, TextAnchor.MiddleRight);
        SessionOverlay.Box("Progress rail", frame, 216, 729, BarWidth, 9, SessionOverlay.Track);
        fill = SessionOverlay.Box("Progress fill", frame, 216, 729, 0, 9, SessionOverlay.Red);
        SetProgress(0);
    }

    public void SetProgress(float value)
    {
        fill.rectTransform.sizeDelta = new Vector2(BarWidth * value, 9);
        percent.text = MenuSettings.Percent(value);
        phase.text = value >= 1f ? "TRACK READY" : "PREPARING THE SESSION";
    }
}
