extends Node2D

# Foot anchor in the corresponding tent texture, just outside the lit mat.
# Z controls the warmth; W controls the contribution from the left rim.
const TENT_LIGHTS := {
	"night_tent_1.png": Vector4(283.0, 443.0, 1.00, 1.0),
	"night_tent_2.png": Vector4(296.0, 491.0, 0.92, 0.7),
	"night_tent_3.png": Vector4(292.0, 485.0, 1.08, 0.2),
}

@onready var tent: Sprite2D = $"../Tent"
@onready var reader: AnimatedSprite2D = $ReadingSprite

func _ready() -> void:
	tent.texture_changed.connect(_refresh)
	_refresh()

func _refresh() -> void:
	var texture := tent.texture
	var file := texture.resource_path.get_file() if texture != null else ""
	if not TENT_LIGHTS.has(file):
		return

	var light: Vector4 = TENT_LIGHTS[file]
	position = tent.transform * (tent.get_rect().position + Vector2(light.x, light.y))
	var material := reader.material as ShaderMaterial
	material.set_shader_parameter("tent_warmth", light.z)
	material.set_shader_parameter("tent_left_light", light.w)
	var tent_material := tent.material as ShaderMaterial
	if tent_material != null:
		material.set_shader_parameter("tent_phase", tent_material.get_shader_parameter("phase"))
		material.set_shader_parameter("tent_flicker_strength", tent_material.get_shader_parameter("strength"))
