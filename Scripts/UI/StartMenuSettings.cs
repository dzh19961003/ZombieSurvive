using Godot;

public partial class StartMenuSettings : ColorRect
{
    private const string SettingsPath = "user://audio_settings.cfg";
    private readonly ConfigFile _config = new();
    private bool _dirty;

    public override void _Ready()
    {
        if (FileAccess.FileExists(SettingsPath) && _config.Load(SettingsPath) != Error.Ok)
            GD.PushWarning("读取音量设置失败，将使用默认音量。");

        BindVolume("Music");
        BindVolume("Ambience");
        BindVolume("Effects");
        GetNode<Button>("%Done").Pressed += Hide;
        VisibilityChanged += OnVisibilityChanged;
    }

    private void BindVolume(string busName)
    {
        var slider = GetNode<HSlider>("%" + busName);
        var label = GetNode<Label>("%" + busName + "Value");
        int bus = AudioServer.GetBusIndex(busName);
        if (bus < 0)
        {
            GD.PushWarning($"找不到音频总线 {busName}");
            slider.Editable = false;
            return;
        }

        // 总线音量叠加在各播放器的淡入淡出之上，100% 保持原来的混音。
        void Apply(double value)
        {
            AudioServer.SetBusMute(bus, value <= 0);
            AudioServer.SetBusVolumeDb(bus, Mathf.LinearToDb(Mathf.Max(0.0001f, (float)value / 100f)));
            label.Text = $"{value:0}%";
        }

        slider.Value = _config.GetValue("volume", busName, 100).AsDouble();
        Apply(slider.Value);
        slider.ValueChanged += value =>
        {
            Apply(value);
            _config.SetValue("volume", busName, value);
            _dirty = true;
        };
    }

    private void OnVisibilityChanged()
    {
        if (!IsVisibleInTree()) SaveSettings();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!IsVisibleInTree() || !@event.IsActionPressed("ui_cancel")) return;
        GetViewport().SetInputAsHandled();
        Hide();
    }

    public override void _ExitTree() => SaveSettings();

    private void SaveSettings()
    {
        if (!_dirty) return;
        if (_config.Save(SettingsPath) == Error.Ok)
            _dirty = false;
        else
            GD.PushWarning("保存音量设置失败。");
    }
}
