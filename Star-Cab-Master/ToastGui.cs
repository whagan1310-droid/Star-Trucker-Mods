using UnityEngine;

namespace StarCabMaster;

internal static class ToastGui
{
    private static string _toast = "";
    private static float _until;

    public static void Show(string msg, float secs)
    {
        _toast = msg ?? "";
        _until = Time.realtimeSinceStartup + secs;
    }

    public static void Draw()
    {
        if (string.IsNullOrEmpty(_toast) || Time.realtimeSinceStartup > _until)
            return;

        float scale = Mathf.Max(0.75f, Screen.height / 1080f);
        var old = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        float w = Screen.width / scale;
        var rect = new Rect((w - 640f) * 0.5f, 48f, 640f, 52f);

        GUI.color = new Color(0.07f, 0.05f, 0.03f, 0.92f);
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = new Color(0.86f, 0.48f, 0.10f, 1f);
        GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 3f), Texture2D.whiteTexture);
        GUI.color = Color.white;

        var style = GUI.skin.label;
        int oldSize = style.fontSize;
        var oldAlign = style.alignment;
        bool oldWrap = style.wordWrap;
        style.fontSize = 18;
        style.alignment = TextAnchor.MiddleCenter;
        style.wordWrap = true;
        GUI.contentColor = new Color(1f, 0.82f, 0.45f, 1f);
        GUI.Label(rect, _toast);
        GUI.contentColor = Color.white;
        style.fontSize = oldSize;
        style.alignment = oldAlign;
        style.wordWrap = oldWrap;
        GUI.matrix = old;
    }
}
