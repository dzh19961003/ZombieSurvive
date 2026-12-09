extends Node2D

# Mid-to-rear belt positions in the texture of each unfolded treadmill.
const BELT_ANCHORS := {
	2: Vector2(125, 211),
	3: Vector2(124, 210),
	4: Vector2(123, 209),
	5: Vector2(121, 201),
}

@onready var equipment: Sprite2D = $"../Train"

func _ready() -> void:
	equipment.texture_changed.connect(_refresh)
	_refresh()

func _refresh() -> void:
	var texture := equipment.texture
	var file := texture.resource_path.get_file().get_basename() if texture != null else ""
	var level := file.get_slice("_", file.get_slice_count("_") - 1).to_int() if not file.is_empty() else 0
	if not BELT_ANCHORS.has(level):
		return

	var anchor: Vector2 = BELT_ANCHORS[level]
	position = equipment.transform * (equipment.get_rect().position + anchor)
	modulate = Color(0.55, 0.67, 0.91) if file.begins_with("night_") else Color.WHITE
