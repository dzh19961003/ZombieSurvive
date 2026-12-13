using Godot;
using System.Collections.Generic;

public partial class RoomChooseRoute : Control
{
    [Export] private Texture2D direction;
    [Export] private Texture2D cleared;
    [Export] private Texture2D dash;
    private readonly List<(float Center, bool Done)> branches = new();

    // 路线端点和卡片共享宽度及间距，已完成的房间改用勾号。
    public void SetRooms(HBoxContainer row, float width, int gap)
    {
        branches.Clear();
        int count = row.GetChildCount();
        for (int i = 0; i < count; i++)
        {
            float x = Size.X / 2 + (i - (count - 1) / 2f) * (width + gap);
            branches.Add((x, row.GetChild<RoomCard>(i).IsFinished));
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        for (int i = 1; i < branches.Count; i++)
        {
            float x = branches[i - 1].Center;
            float span = branches[i].Center - x;
            int segments = Mathf.Max(1, Mathf.RoundToInt(span / 30));
            for (int j = 0; j < segments; j++)
                DrawTexture(dash, new Vector2(Mathf.Round(x + (j + 0.5f) * span / segments) - 10, 77));
        }
        foreach (var branch in branches)
            DrawTexture(branch.Done ? cleared : direction, new Vector2(branch.Center - 26, 70));
    }
}
