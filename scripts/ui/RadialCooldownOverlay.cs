using Godot;
using System.Collections.Generic;

namespace AetherSurge.UI;

public partial class RadialCooldownOverlay : Control
{
    [Export(PropertyHint.Range, "0,1,0.001")] public float FillAmount { get; set; }
    [Export] public Color OverlayColor { get; set; } = new(0f, 0f, 0f, 0.72f);
    [Export] public int SegmentCount { get; set; } = 40;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;
    }

    public void SetFill(float amount)
    {
        FillAmount = Mathf.Clamp(amount, 0f, 1f);
        Visible = FillAmount > 0.001f;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (FillAmount <= 0.001f)
            return;

        Vector2 size = Size;
        Vector2 center = size * 0.5f;
        float radius = Mathf.Max(size.X, size.Y) * 0.8f;
        int segments = Mathf.Max(6, Mathf.RoundToInt(SegmentCount * FillAmount));
        float startAngle = -Mathf.Pi * 0.5f;
        float endAngle = startAngle + Mathf.Tau * FillAmount;

        var points = new List<Vector2>(segments + 2) { center };
        for (int i = 0; i <= segments; i++)
        {
            float t = i / (float)segments;
            float angle = Mathf.Lerp(startAngle, endAngle, t);
            points.Add(center + Vector2.Right.Rotated(angle) * radius);
        }

        DrawColoredPolygon(points.ToArray(), OverlayColor);
    }
}
