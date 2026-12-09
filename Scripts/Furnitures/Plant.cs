using Godot;
using System;
using MyProject;

public partial class Plant : Area2D
{
	private const int MaxTextureLevel = 4;

	private Sprite2D _sprite;
	private Sprite2D _sprite2;

	private Node2D _matureTip;
	private TextureRect _tipIcon;
	private Label _tipName;

	// Called when the node enters the scene tree for the first time.
	public override void _Ready()
	{
		_sprite = GetNodeOrNull<Sprite2D>("Plant");
		_sprite2 = GetNodeOrNull<Sprite2D>("Plant2");
		_matureTip = GetNodeOrNull<Node2D>("MatureTip");
		_tipIcon = _matureTip?.GetNode<TextureRect>("Card/IconTile/Icon");
		_tipName = _matureTip?.GetNode<Label>("Card/CropName");

		this.InputEvent += OnMousePressed;
		CallDeferred(nameof(DeferredInit));
	}

	// Called every frame. 'delta' is the elapsed time since the previous frame.
	public override void _Process(double delta)
	{
	}

	private void OnMousePressed(Node viewport, InputEvent @event, long shapeIdx)
	{
		if (@event is InputEventMouseButton mouseButton && mouseButton.Pressed && mouseButton.ButtonIndex == MouseButton.Left)
		{
			OpenPlantUI();
		}
	}

	private void DeferredInit()
	{
		if (PlayerManager.Instance == null)
		{
			GD.PrintErr("[Plant] PlayerManager 未就绪");
			return;
		}
		PlayerManager.Instance.GetItem += OnPlayerDataChanged;
		RefreshTexture();
	}

	internal void OpenPlantUI()
	{
		if (UIManager.Instance is { } ui && !ui.IsSceneClickBlocked()) ui.ShowUI(Paths.PlantUI);
	}

	private void OnPlayerDataChanged()
	{
		CallDeferred(nameof(RefreshTexture));
	}

	
	public override void _ExitTree()
	{
		if (PlayerManager.Instance is { } player) player.GetItem -= OnPlayerDataChanged;
	}

	private void RefreshMatureTip()
	{
		if (_matureTip == null) return;
		int cropId = PlantManager.Instance.GetLatestRipeCropId();
		if (ConfigManager.Instance?.roofPlantsItemDic?.TryGetValue(cropId, out var crop) != true)
		{
			_matureTip.Hide();
			return;
		}

		_tipIcon.Texture = PlantCropPicker.GetCropIcon(crop.ItemID);
		_tipName.Text = PlantCropPicker.GetCropName(crop.ItemID);
		_matureTip.Show();
	}

	public void RefreshTexture()
	{
		if (PlantManager.Instance == null) return;

		if (_sprite != null)
		{
			int level = Mathf.Clamp(PlantManager.Instance.PlantLevel, 1, MaxTextureLevel);
			bool isNight = GameManager.Instance?.CurrentTimePeriod == 3;
			string prefix = isNight ? "night_" : "";
			var tex = GD.Load<Texture2D>($"res://Assets/Images/Base/{prefix}plant_{level}.png");
			if (tex != null)
			{
				_sprite.Texture = tex;
				if (_sprite2 != null)
				{
					_sprite2.Texture = tex;
				}
			}
		}

		RefreshMatureTip();
	}
}
