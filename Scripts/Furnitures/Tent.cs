using Godot;
using System;

public partial class Tent : Area2D
{
    private const int MaxTextureLevel = 3;

    internal static int TextureLevel => Mathf.Clamp(PlayerManager.Instance?.TentLevel ?? 1, 1, MaxTextureLevel);

    // 各级雨天贴图内的坐姿脚点，以贴图中心为原点。
    internal static Vector2 RainSeatOffset => TextureLevel switch
    {
        2 => new Vector2(2.5f, 184f),
        3 => new Vector2(0.5f, 185f),
        _ => new Vector2(-3.5f, 152f),
    };

	private Sprite2D _sprite;
	// Called when the node enters the scene tree for the first time.
	public override void _Ready()
	{
		_sprite = GetNodeOrNull<Sprite2D>("Tent");
		
		this.InputEvent += OnMousePressed;
		CallDeferred(nameof(DeferredInit));
	}

  
    // Called every frame. 'delta' is the elapsed time since the previous frame.
    public override void _Process(double delta)
	{
	}
    private void OnMousePressed(Node viewport, InputEvent @event, long shapeIdx)
    {
		if (@event is InputEventMouseButton mouseButton && mouseButton.Pressed && mouseButton.ButtonIndex == MouseButton.Left )
		{
			OpenTentUI();
        }
    }
	private void DeferredInit()
	{
		if (PlayerManager.Instance == null)
		{
			GD.PrintErr("[Tent] PlayerManager 未就绪");
			return;
		}
		PlayerManager.Instance.GetItem += OnPlayerDataChanged;
		RefreshTexture();
	}

    internal void OpenTentUI()
	{
		if (UIManager.Instance is { } ui && !ui.IsSceneClickBlocked()) ui.ShowUI(Paths.TentUI);
	}
	private void OnPlayerDataChanged()
	{
		CallDeferred(nameof(RefreshTexture));
	}
	public void RefreshTexture()
	{
		if (PlayerManager.Instance == null || _sprite == null) return;

		var tex = GD.Load<Texture2D>($"{Base.FurnitureTexturePrefix}tent_{TextureLevel}.png");
		if (tex != null)
		{
			_sprite.Texture = tex;
		}
	}
}
