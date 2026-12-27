# SPDX-License-Identifier: MIT
extends SceneTree
## Measure frame-to-frame changes on a stationary ship in camera 4. See docs/hull-flicker.md.

const REGION := Rect2i(320, 135, 640, 450)
const HULLS := ["kepler", "polaris", "manta", "gemini"]
const PREPASS := "rendering/driver/depth_prepass/enable"
const LIMIT := 20
const CHECKPOINT := "user://earth-checkpoint.json"


func _initialize() -> void:
	run.call_deferred()


func press(keys: Array) -> void:
	for key in keys:
		for down in [true, false]:
			var event := InputEventKey.new()
			event.physical_keycode = key
			event.keycode = key
			event.pressed = down
			Input.parse_input_event(event)
		await process_frame
	await process_frame


func frame() -> void:
	await process_frame
	await RenderingServer.frame_post_draw


func capture(count: int) -> Array[PackedByteArray]:
	var frames: Array[PackedByteArray] = []
	for i in count:
		await frame()
		var image := root.get_texture().get_image().get_region(REGION)
		image.convert(Image.FORMAT_RGB8)
		frames.append(image.get_data())
	return frames


func interior(model: Node3D) -> PackedInt32Array:
	# Render one object ID after sampling. Ignore the background and three pixels at the silhouette.
	var paint := StandardMaterial3D.new()
	paint.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	paint.albedo_color = Color(1, 0, 1)
	for mesh in model.find_children("*", "MeshInstance3D", true, false):
		mesh.material_override = paint
	for i in 3:
		await frame()
	var data := (await capture(1))[0]
	var mask := PackedByteArray()
	var width := REGION.size.x
	mask.resize(REGION.get_area())
	for i in mask.size():
		var p := 3 * i
		mask[i] = int(data[p] > 180 and data[p + 1] < 40 and data[p + 2] > 180)
	for step in 3:
		var smaller := PackedByteArray()
		smaller.resize(mask.size())
		for y in range(1, REGION.size.y - 1):
			for x in range(1, width - 1):
				var p := y * width + x
				smaller[p] = mask[p] & mask[p - 1] & mask[p + 1] & mask[p - width] & mask[p + width]
		mask = smaller
	var offsets := PackedInt32Array()
	for i in mask.size():
		if mask[i]:
			offsets.append(3 * i)
	return offsets


func measure(label: String, frames: Array[PackedByteArray], offsets: PackedInt32Array) -> void:
	var counts := PackedInt32Array()
	var total := 0
	var peak := 0
	for i in range(1, frames.size()):
		var a := frames[i - 1]
		var b := frames[i]
		var changes := 0
		for p in offsets:
			if (
				absi(a[p] - b[p]) >= LIMIT
				or absi(a[p + 1] - b[p + 1]) >= LIMIT
				or absi(a[p + 2] - b[p + 2]) >= LIMIT
			):
				changes += 1
		counts.append(changes)
		total += changes
		peak = maxi(peak, changes)
	print("Pairs ", label, " ", counts)
	print(
		(
			"Hull %s pixels=%d mean=%.2f peak=%d"
			% [label, offsets.size(), float(total) / counts.size(), peak]
		)
	)


func run() -> void:
	var data := OS.get_environment("PRLX_BENCH_DATA")
	var args := OS.get_cmdline_user_args()
	var hull := args[0] if args.size() == 1 else ""
	if (
		data.is_empty()
		or not OS.get_user_data_dir().begins_with(data + "/")
		or FileAccess.file_exists(CHECKPOINT)
		or hull not in HULLS
		or root.size != Vector2i(1280, 720)
		or DisplayServer.get_name() == "headless"
	):
		push_error("Use a fresh benchmark directory, a 1280 x 720 window and a hull name.")
		quit(1)
		return
	var scene := load("res://Session.tscn").instantiate() as Node
	root.add_child(scene)
	for i in 6:
		await process_frame
	await press([KEY_ENTER, KEY_1 + HULLS.find(hull)])
	await press([KEY_ENTER, KEY_ESCAPE, KEY_4])
	for i in 7:
		await frame()
	var model := scene.find_child(hull, true, false) as Node3D
	if not model or not FileAccess.file_exists(CHECKPOINT):
		push_error("Could not board the requested ship.")
		quit(1)
		return
	var paused := await capture(6)
	await press([KEY_SPACE])
	var running := await capture(60)
	scene.set_process(false)
	var offsets := await interior(model)
	if offsets.is_empty():
		push_error("Empty silhouette.")
		quit(1)
		return
	print(
		"Hull ",
		hull,
		" prepass=",
		ProjectSettings.get_setting(PREPASS),
		" ",
		RenderingServer.get_video_adapter_name()
	)
	measure("paused", paused, offsets)
	measure("running", running, offsets)
	scene.set_process(true)
	await press(
		[KEY_F10, KEY_UP, KEY_ENTER, KEY_UP, KEY_ENTER, KEY_UP, KEY_ENTER, KEY_UP, KEY_ENTER]
	)
	await create_timer(2.0).timeout
	push_error("The session did not exit.")
	quit(1)
