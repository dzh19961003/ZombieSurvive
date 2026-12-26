using Godot;
using System.Collections.Generic;

public partial class NightLightSprite : Sprite2D
{
    private const string FlickerShaderPath = "res://Assets/Images/Base/night_light_flicker.gdshader";

    // Centers (X, Y) and radii (Z, W) in pixels of the corresponding night texture.
    private readonly record struct LightAreas(Vector4 Main, Vector4 Spill, Vector4 Left = default, Vector4 Right = default);

    private static readonly Dictionary<string, LightAreas> AreasByTexture = new()
    {
        ["night_warehouse.png"] = new(new(187, 209, 44, 37), new(186, 266, 84, 116)),
        ["night_door.png"] = new(new(170, 183, 47, 39), new(171, 234, 63, 76)),
        ["night_tent_1.png"] = new(new(283, 364, 110, 82), new(280, 330, 91, 123),
            new(65, 374, 53, 60), new(501, 373, 58, 66)),
        ["night_tent_2.png"] = new(new(293, 407, 117, 99), new(295, 330, 77, 112),
            new(90, 351, 57, 84), new(492, 353, 61, 86)),
        ["night_tent_3.png"] = new(new(292, 312, 59, 52), new(292, 382, 116, 113)),
        ["night_workspace_2.png"] = new(new(303, 75, 65, 63), new(235, 140, 133, 63)),
        ["night_workspace_3.png"] = new(new(292, 68, 52, 42), new(255, 144, 94, 38), Right: new(289, 130, 29, 15)),
        ["night_workspace_4.png"] = new(new(286, 63, 52, 42), new(255, 144, 94, 38), Right: new(286, 130, 29, 15)),
        ["night_workspace_5.png"] = new(new(286, 63, 52, 42), new(255, 144, 94, 38), Right: new(286, 130, 29, 15)),
    };

    [Export(PropertyHint.Range, "0,1,0.01")] private float _strength = 1f;
    [Export] private float _phase;

    private Material _originalMaterial;
    private ShaderMaterial _flickerMaterial;

    public override void _EnterTree()
    {
        _originalMaterial = Material;
        TextureChanged += RefreshLight;
        RefreshLight();
    }

    public override void _ExitTree()
    {
        TextureChanged -= RefreshLight;
        RestoreMaterial();
    }

    private void RefreshLight()
    {
        if (Texture is not { } texture || !AreasByTexture.TryGetValue(texture.ResourcePath.GetFile(), out var areas))
        {
            RestoreMaterial();
            return;
        }

        _flickerMaterial ??= new ShaderMaterial { Shader = GD.Load<Shader>(FlickerShaderPath) };
        _flickerMaterial.SetShaderParameter("strength", _strength);
        _flickerMaterial.SetShaderParameter("phase", _phase);
        _flickerMaterial.SetShaderParameter("main_area", areas.Main);
        _flickerMaterial.SetShaderParameter("spill_area", areas.Spill);
        _flickerMaterial.SetShaderParameter("left_area", areas.Left);
        _flickerMaterial.SetShaderParameter("right_area", areas.Right);
        Material = _flickerMaterial;
    }

    private void RestoreMaterial()
    {
        if (Material == _flickerMaterial)
            Material = _originalMaterial;
    }
}
