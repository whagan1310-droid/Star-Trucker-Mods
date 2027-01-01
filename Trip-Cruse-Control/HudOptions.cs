using MelonLoader;
using UnityEngine;

namespace TripCruseControl;

// HUD options menu with a live preview, hosted by PopupGui.
internal static class HudOptions
{
    public static bool Open;
    private static readonly string[] Names = { "Top right", "Bottom center", "Bottom right", "Top center", "Left middle", "Right middle" };
    private static int _drag = -1;

    public static void Show() { Open = true; _drag = -1; }

    public static void Close()
    {
        if (!Open) return;
        Open = false; _drag = -1;
        ModConfig.Save();
    }

    private static MelonPreferences_Entry<bool>[] Switches => new[]
    {
        ModConfig.HudSpeedometer, ModConfig.HudSpeedLimit, ModConfig.HudDistance, ModConfig.HudFuel, ModConfig.HudProgress, ModConfig.HudKeyHints,
        ModConfig.HudInOutsideCamera, ModConfig.HudInSeat, ModConfig.HudWhileWalking, ModConfig.SpeedometerWithoutTrip,
        ModConfig.HudFollowMonitorColours
    };

    public static void Draw()
    {
        Rect preview = Hud.DrawPreview();

        const float W = 560f, H = 664f;
        var r = new Rect(Ui.W / 2f - W / 2f, Ui.H / 2f - H / 2f, W, H);
        // Move the menu aside when the preview would sit under it.
        if (r.Overlaps(preview))
        {
            int spot = ModConfig.HudSpot;
            if (spot == 1) r.y = Mathf.Max(10f, preview.y - H - 16f);
            else if (spot == 3) r.y = Mathf.Min(Ui.H - H - 10f, preview.yMax + 16f);
            else if (spot == 4) r.x = Mathf.Min(Ui.W - W - 10f, preview.xMax + 16f);
            else r.x = Mathf.Max(10f, preview.x - W - 16f);
        }
        Ui.Box(r);
        float x = r.x + 22f, y = r.y + 14f, w = r.width - 44f;
        Ui.Label(new Rect(x, y, w, 28f), "HUD OPTIONS", Ui.Title, 22); y += 42f;

        Ui.Label(new Rect(x, y, w, 22f), "POSITION", Ui.Title); y += 26f;
        float bw = (w - 12f) / 3f;
        for (int i = 0; i < Names.Length; i++)
        {
            int col = i % 3, row = i / 3;
            if (Ui.Button(new Rect(x + col * (bw + 6f), y + row * 38f, bw, 32f), Names[i], ModConfig.HudSpot == i)) ModConfig.HudPosition.Value = ModConfig.HudPositions[i];
        }
        y += 84f;

        Ui.Label(new Rect(x, y, w, 22f), "COLOUR", Ui.Title); y += 26f;
        float half = (w - 6f) / 2f;
        bool follow = ModConfig.HudFollowMonitorColours.Value;
        if (Ui.Button(new Rect(x, y, half, 32f), "Dash colours", follow)) ModConfig.HudFollowMonitorColours.Value = true;
        if (Ui.Button(new Rect(x + half + 6f, y, half, 32f), "Gold", !follow)) ModConfig.HudFollowMonitorColours.Value = false;
        y += 42f;

        Slider(0, x, y, w, "Size", ModConfig.HudSize, 0.6f, 1.6f); y += 34f;
        Slider(1, x, y, w, "Background", ModConfig.HudOpacity, 0f, 1f); y += 42f;

        Ui.Label(new Rect(x, y, w, 22f), "SHOW", Ui.Title); y += 26f;
        float cw = (w - 10f) / 2f;
        Toggle(x, y, cw, "Speedometer", ModConfig.HudSpeedometer); Toggle(x + cw + 10f, y, cw, "Speed limit", ModConfig.HudSpeedLimit); y += 36f;
        Toggle(x, y, cw, "Distance to next stop", ModConfig.HudDistance); Toggle(x + cw + 10f, y, cw, "Fuel level", ModConfig.HudFuel); y += 36f;
        Toggle(x, y, cw, "Progress bar", ModConfig.HudProgress); Toggle(x + cw + 10f, y, cw, "Key hints", ModConfig.HudKeyHints); y += 46f;

        Ui.Label(new Rect(x, y, w, 22f), "SHOW THE HUD IN", Ui.Title); y += 26f;
        Toggle(x, y, cw, "Outside camera", ModConfig.HudInOutsideCamera); Toggle(x + cw + 10f, y, cw, "Driver's seat", ModConfig.HudInSeat); y += 36f;
        Toggle(x, y, cw, "Walking in the cab", ModConfig.HudWhileWalking); y += 46f;
        Toggle(x, y, w, "Speedometer in the outside camera without a trip", ModConfig.SpeedometerWithoutTrip);

        if (!ModConfig.ShowHud.Value) Ui.Label(new Rect(x, r.yMax - 84f, w, 22f), "The trip panel is turned off (ShowHud in the config).", Ui.Warn, 13);

        float by = r.yMax - 56f;
        if (Ui.Button(new Rect(x, by, 200f, 38f), "Done", true)) Close();
        if (Ui.Button(new Rect(x + w - 180f, by, 180f, 38f), "Reset to defaults"))
        {
            ModConfig.HudPosition.ResetToDefault(); ModConfig.HudSize.ResetToDefault(); ModConfig.HudOpacity.ResetToDefault();
            foreach (var e in Switches) e.ResetToDefault();
        }
    }

    private static void Toggle(float x, float y, float w, string name, MelonPreferences_Entry<bool> e)
    {
        bool on = e.Value;
        var r = new Rect(x, y, w, 31f);
        if (Ui.Button(r, "", on)) e.Value = !on;
        Ui.Label(new Rect(x + 10f, y, w - 60f, 31f), name, on ? Color.white : Ui.Text, 14, TextAnchor.MiddleLeft);
        Ui.Label(new Rect(x, y, w - 10f, 31f), on ? "On" : "Off", on ? Color.white : Ui.Muted, 14, TextAnchor.MiddleRight);
    }

    private static void Slider(int id, float x, float y, float w, string name, MelonPreferences_Entry<float> e, float min, float max)
    {
        Ui.Label(new Rect(x, y, 110f, 26f), name, Ui.Text, 15, TextAnchor.MiddleLeft);
        Ui.Label(new Rect(x, y, w, 26f), Mathf.RoundToInt(e.Value * 100f) + "%", Ui.Text, 15, TextAnchor.MiddleRight);
        var track = new Rect(x + 120f, y, w - 190f, 26f);
        var ev = Event.current;
        if (ev != null)
        {
            if (ev.type == EventType.MouseDown && ev.button == 0 && track.Contains(ev.mousePosition)) _drag = id;
            if (_drag == id)
            {
                if (ev.type == EventType.MouseUp || (ev.type == EventType.Repaint && !Input.GetMouseButton(0))) _drag = -1;
                else
                {
                    float v = Mathf.Lerp(min, max, Mathf.InverseLerp(track.x + 8f, track.xMax - 8f, ev.mousePosition.x));
                    e.Value = Mathf.Clamp(Mathf.Round(v * 20f) / 20f, min, max);
                    if (ev.type == EventType.MouseDown || ev.type == EventType.MouseDrag) ev.Use();
                }
            }
        }
        float t = Mathf.InverseLerp(min, max, e.Value), len = track.width - 16f;
        Ui.Fill(new Rect(track.x + 8f, y + 10f, len, 6f), Ui.Btn);
        Ui.Fill(new Rect(track.x + 8f, y + 10f, len * t, 6f), Ui.Edge);
        Ui.Fill(new Rect(track.x + len * t, y + 3f, 16f, 20f), Ui.Text);
    }
}
