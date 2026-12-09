extends Node2D

const POUR_FRAME := 2
const DROP_LIFETIME := 0.32
const WATER_COLOR := Color("#8bcde1")

@onready var pose: AnimatedSprite2D = $"../Pose"

func _ready() -> void:
	pose.frame_changed.connect(queue_redraw)

func _process(_delta: float) -> void:
	if pose.frame == POUR_FRAME:
		queue_redraw()

func _draw() -> void:
	if not is_instance_valid(pose) or pose.frame != POUR_FRAME:
		return

	for stream in range(3):
		for drop in range(5):
			var age := pose.frame_progress - (0.14 * drop + 0.025 * stream)
			if age < 0.0 or age >= DROP_LIFETIME:
				continue
			var travel := age / DROP_LIFETIME
			var point := Vector2(-1.0 - travel * (15.0 + 6.0 * stream), stream + 7.0 * travel + 22.0 * travel * travel)
			var tint := WATER_COLOR
			tint.a = 1.0 - smoothstep(0.78, 1.0, travel)
			draw_rect(Rect2(point.round(), Vector2(2, 3)), tint)
