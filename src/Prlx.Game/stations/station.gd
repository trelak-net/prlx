# SPDX-License-Identifier: MIT
extends Node3D
## Presentation of a PRLX station. The simulation owns time and movement.
## The host calls these functions on the main thread after all children are ready.
const CollisionBuilder = preload("res://stations/parts/contact.gd")
@export var build_contact_meshes := false
@export_flags_3d_physics var contact_layer := 1
## Appearance and lighting. GDScript and C# clients may use the same public methods.
@export_enum("auto", "eu", "usa", "helix", "vector", "custom") var operator_id: String = "auto"
@export var hull_color := Color("f6f7ff")
@export var stripe_color := Color("2452ac")
@export var trim_color := Color("ffc444")
@export var operator_badge: Texture2D
@export var steady_lights := false
@export var allow_work_lights := true
var finish := preload("res://stations/logic/finish.gd").new()
var signal_seconds := 0.0
var ports: Dictionary = {}
var machines: Dictionary = {}


func _ready() -> void:
	for child in get_children():
		if child.has_method("set_extension"):
			ports[str(child.name)] = child.get_node("Dock")
		elif child.has_method("receiver_transform"):
			ports[str(child.name)] = child
	for id in [
		"Habitat",
		"DishYaw",
		"DishPitch",
		"SolarNorth",
		"SolarSouth",
		"FeedA",
		"FeedB",
		"ElbowA",
		"ElbowB"
	]:
		var part := $Hull.find_child(id, true, false)
		if part:
			machines[id] = part
	configure_appearance()
	if build_contact_meshes:
		CollisionBuilder.attach(self, contact_layer)


func get_dock(id: String) -> Node3D:
	return ports.get(id)


func get_mate(id: String) -> Transform3D:
	return get_dock(id).get_node("Mate").global_transform


func port_ids() -> PackedStringArray:
	return PackedStringArray(ports.keys())


func set_habitat(angle_rad: float) -> void:
	if machines.has("Habitat"):
		machines.Habitat.rotation.z = angle_rad


func point_observatory(yaw_rad: float, pitch_rad: float, panel_rad: float) -> void:
	if not machines.has("DishYaw"):
		return
	machines.DishYaw.basis = Basis(Vector3.UP, clampf(yaw_rad, -0.25, 0.25))
	machines.DishPitch.basis = (
		Basis(Vector3.UP, -PI / 2) * Basis(Vector3.RIGHT, clampf(pitch_rad, -0.25, 0.25))
	)
	machines.SolarNorth.basis = Basis(Vector3.UP, panel_rad)
	machines.SolarSouth.basis = Basis(Vector3.UP, panel_rad) * Basis(Vector3.BACK, PI)


func set_transfer(fraction: float) -> void:
	if not machines.has("FeedA"):
		return
	var angle := (1.0 - clampf(fraction, 0, 1)) * 0.77
	machines.FeedA.rotation.y = -angle
	machines.FeedB.basis = Basis(Vector3.UP, PI - angle)
	machines.ElbowA.rotation.y = 1.4 * angle
	machines.ElbowB.rotation.y = 1.4 * angle


func configure_appearance() -> void:
	finish.bind(self)
	if operator_id == "auto":
		operator_id = finish.home_for(scene_file_path.get_file().get_basename())
	if operator_id == "custom":
		set_livery(hull_color, stripe_color, trim_color, operator_badge)
	else:
		set_operator(operator_id)
	for port in ports.values():
		port.lights.enabled = allow_work_lights
	set_signal_time(0.0)


func set_operator(id: String) -> bool:
	if not finish.choose(id):
		return false
	operator_id = id
	var spec: Dictionary = finish.PROFILES.data[id]
	hull_color = Color(spec.body)
	stripe_color = Color(spec.stripe)
	trim_color = Color(spec.trim)
	operator_badge = finish.MARKS[spec.badge]
	return true


func set_livery(body: Color, stripe: Color, trim: Color, badge: Texture2D = null) -> void:
	hull_color = body
	stripe_color = stripe
	trim_color = trim
	if badge != null:
		operator_badge = badge
	if not operator_badge:
		operator_badge = finish.MARKS["eu"]
	finish.paint(body, stripe, trim, operator_badge)
	operator_id = "custom"


func set_signal_time(seconds: float) -> void:
	signal_seconds = seconds
	finish.sample(seconds, steady_lights)
	for port in ports.values():
		port.lights.sample(seconds, steady_lights)


func set_steady_lights(enabled: bool) -> void:
	steady_lights = enabled
	set_signal_time(signal_seconds)


func set_badge(badge: Texture2D) -> void:
	set_livery(hull_color, stripe_color, trim_color, badge)


## Subpixel hardware uses hysteresis. Keep sampling its pose when hidden.
func show_details(focal_pixels: float) -> void:
	for dock in ports.values():
		var scale_px := focal_pixels / maxf(dock.global_position.length(), 0.01)
		dock.visible = scale_px > 0.5
		if not dock.visible:
			continue
		var detailed: bool = dock.dogs[0].visible
		if (detailed and scale_px < 7.0) or (not detailed and scale_px > 9.0):
			for dog in dock.dogs:
				dog.visible = not detailed
