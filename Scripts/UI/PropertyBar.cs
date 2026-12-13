using Godot;
using System;

public partial class PropertyBar : Button
{
    [Export] private Control _panel;
    [Export] private Control _portraitFrame;
    [Export] public Label _strengthLabel;
    [Export] public Label _agilityLabel;
    [Export] public Label _intelligenceLabel;
    [Export] public TextureProgressBar _healthBar;
    [Export] public Label _healthText;

    // 头像露出主面板的部分也能点击，两个矩形之外的空白留给基地。
    public override bool _HasPoint(Vector2 point) =>
        _panel.GetRect().HasPoint(point) || _portraitFrame.GetRect().HasPoint(point);

    public override void _Ready()
    {
        // 延迟到当前帧末尾：保证 PlayerManager._Ready 已执行，Instance 已赋值
        CallDeferred(nameof(DeferredSetup));
    }

    public void RefreshDisplay()
    {
        var pm = PlayerManager.Instance;
        if (pm == null) return;
        SetNumber(_strengthLabel, pm.Strength.ToString(), 34);
        SetNumber(_agilityLabel, pm.Agility.ToString(), 34);
        SetNumber(_intelligenceLabel, pm.Intelligence.ToString(), 34);

        if (_healthBar != null)
        {
            _healthBar.MaxValue = pm.MaxHp;
            _healthBar.Value = Math.Clamp(pm.Hp, 0, pm.MaxHp);
        }
        SetNumber(_healthText, $"{Math.Round(pm.Hp, 1)} / {Math.Round(pm.MaxHp, 1)}", 32);
    }

    private void DeferredSetup()
    {
        var pm = PlayerManager.Instance;
        if (pm == null)
        {
            GD.PrintErr("[MainUI] PlayerManager.Instance 仍为 null，初始化失败！确认场景里已挂载 PlayerManager 节点。");
            return;
        }
        RefreshDisplay();
        pm.GetItem += RefreshDisplay;
    }

    public override void _ExitTree()
    {
        if (PlayerManager.Instance != null)
        {
            PlayerManager.Instance.GetItem -= RefreshDisplay;
        }
    }

    private static void SetNumber(Label label, string text, int fontSize)
    {
        if (label == null || label.Text == text) return;

        // 长数值在自己的格子里缩放，不挤动相邻图标。
        var font = label.GetThemeFont("font");
        float width = Math.Max(label.CustomMinimumSize.X, label.Size.X);
        while (fontSize > 12 && font.GetStringSize(text, fontSize: fontSize).X > width)
            fontSize--;
        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.Text = text;
    }
}

