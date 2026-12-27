# SPDX-License-Identifier: MIT
# Keep material overrides and lamp nodes local to this vessel.
extends Node

const CATALOG = preload("res://liveries.json")
const BADGES := {
	"eu": preload("res://marks/eu.png"),
	"pl": preload("res://marks/pl.png"),
	"us": preload("res://marks/us.png"),
	"prlx": preload("res://marks/prlx.png"),
	"tethys": preload("res://marks/tethys.png"),
	"asterion": preload("res://marks/asterion.png"),
}
const MODULES := [
	"PortRed", "StarboardGreen", "SternWhite", "WarningBeacon", "ApproachLamp", "FloodLamp"
]
const TINT := {
	"PortRed": "ff1b28",
	"StarboardGreen": "13ff68",
	"SternWhite": "edf7ff",
	"WarningBeacon": "f8fcff",
	"ApproachLamp": "bde6ff",
	"FloodLamp": "ffe5ba"
}
const SECTORS := {"Hull": "body", "Band": "band", "Edge": "edge", "Inset": "edge"}
const PHASE_PERIOD := 1.5
var coats := {}
var role_mats := {}
var auxiliaries := []
var lamps := []
var mode := "flight"
var steady := false
var preset := ""
var badge := ""
var glow: GradientTexture2D


func _init() -> void:
	glow = GradientTexture2D.new()
	glow.width = 96
	glow.height = 96
	glow.fill = GradientTexture2D.FILL_RADIAL
	glow.fill_from = Vector2(0.5, 0.5)
	glow.fill_to = Vector2(1.0, 0.5)
	var g := Gradient.new()
	g.offsets = PackedFloat32Array([0.0, 0.066, 0.173, 0.474, 1.0])
	g.colors = PackedColorArray(
		[
			Color.WHITE,
			Color(1, 1, 1, 0.88),
			Color(1, 1, 1, 0.42),
			Color(1, 1, 1, 0.10),
			Color(1, 1, 1, 0)
		]
	)
	glow.gradient = g


func bind_model(model: Node3D, metadata: Dictionary) -> bool:
	var current_id: String = metadata.model
	# Never edit a shared imported material. Reuse an override only within this instance.
	var overrides: Dictionary = {}
	for obj in model.find_children("*", "MeshInstance3D", true, false):
		var surface: MeshInstance3D = obj
		if not surface.mesh is ArrayMesh:
			continue
		for j in surface.mesh.get_surface_count():
			var src = surface.mesh.surface_get_material(j)
			if not src is StandardMaterial3D:
				continue
			var mat_name: String = src.resource_name
			var key := mat_name.trim_suffix("_" + current_id)
			if not (
				SECTORS.has(key)
				or key == "Badge"
				or key in MODULES
				or key in ["Aqua", "Lamp", "Safety"]
			):
				continue
			if not overrides.has(mat_name):
				var local := src.duplicate() as StandardMaterial3D
				local.resource_name = mat_name
				overrides[mat_name] = local
				if key in MODULES:
					local.emission_enabled = true
					local.emission = Color(TINT[key])
					role_mats[key] = local
				elif key in ["Aqua", "Lamp", "Safety"]:
					auxiliaries.append([local, local.emission_energy_multiplier])
				else:
					coats[key] = local
			surface.set_surface_override_material(j, overrides[mat_name])
	for spec in metadata.lights:
		var anchor := model.find_child(spec.node, true, false) as Node3D
		if anchor == null:
			return false
		var role: String = spec.role
		var emitter: Light3D
		if role == "ApproachLamp" or role == "FloodLamp":
			var spot := SpotLight3D.new()
			spot.spot_angle = 37 if role == "ApproachLamp" else 51
			spot.spot_range = 28 if role == "ApproachLamp" else 20
			spot.spot_attenuation = 1.2
			emitter = spot
		else:
			var bulb := OmniLight3D.new()
			bulb.omni_range = 3.65 if role == "WarningBeacon" else 1.80
			bulb.omni_attenuation = 1.9
			emitter = bulb
		emitter.light_color = Color(TINT[role])
		emitter.shadow_enabled = false
		emitter.light_energy = 0.0
		anchor.add_child(emitter)
		var halo := Sprite3D.new()
		halo.texture = glow
		halo.shaded = false
		halo.billboard = BaseMaterial3D.BILLBOARD_ENABLED
		halo.double_sided = true
		halo.no_depth_test = false
		halo.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		anchor.add_child(halo)
		lamps.append([role, emitter, halo, anchor])
	return coats.has_all(["Hull", "Band", "Inset", "Badge"]) and role_mats.has_all(MODULES)


func set_finish(paint_id: String, badge_id: String) -> void:
	if preset == paint_id and badge == badge_id:
		return
	var colors: Dictionary = {}
	for option in CATALOG.data.options:
		if option.id == paint_id:
			colors = option
			break
	if colors.is_empty():
		colors = CATALOG.data.options[0]
	preset = colors.id
	badge = badge_id if BADGES.has(badge_id) else colors.badge
	for key in coats:
		var mat: StandardMaterial3D = coats[key]
		if key == "Badge":
			mat.albedo_texture = BADGES[badge]
			mat.albedo_color = Color.WHITE
		else:
			mat.albedo_color = Color(colors[SECTORS[key]])


static func flash(t: float) -> float:
	var p := fposmod(t, PHASE_PERIOD)
	return smoothstep(0.0, 0.046, p) * (1.0 - smoothstep(0.116, 0.26, p))


func levels(t: float) -> Dictionary:
	var base := 0.0 if mode == "observe" else (0.44 if mode == "eva" else 1.0)
	var pulse := 0.0
	if mode == "approach":
		pulse = 0.40 if steady else flash(t)
	return {
		"PortRed": base,
		"StarboardGreen": base,
		"SternWhite": base,
		"WarningBeacon": pulse,
		"ApproachLamp": 1.0 if mode == "dock" else 0.0,
		"FloodLamp": 1.0 if mode == "eva" else 0.0
	}


func update_lights(t: float, camera: Camera3D, operation: String, fixed_lights: bool) -> void:
	mode = operation
	steady = fixed_lights
	var powers := levels(t)
	for item in auxiliaries:
		item[0].emission_energy_multiplier = 0.0 if mode == "observe" else item[1]
	for role in role_mats:
		var gain := 14.0 if role == "WarningBeacon" else 5.2
		role_mats[role].emission_energy_multiplier = gain * powers[role]
	for row in lamps:
		var role: String = row[0]
		var lamp: Light3D = row[1]
		var halo: Sprite3D = row[2]
		var anchor: Node3D = row[3]
		var on: float = powers[role]
		var beam := role == "ApproachLamp" or role == "FloodLamp"
		var peak := role == "WarningBeacon"
		lamp.light_energy = on * (6.6 if beam else (3.3 if peak else 0.51))
		# Distant lights remain visible as emissive lenses.
		var near := (
			anchor.global_position.distance_squared_to(camera.global_position) < 400.0 * 400.0
		)
		lamp.visible = near and on > 0.001
		var face := (-anchor.global_basis.z).dot(camera.global_basis.z)
		var facing := smoothstep(-0.2, 0.34, face) if beam else smoothstep(-0.7, 0.04, face)
		var f := on * facing
		halo.visible = near and f > 0.002
		if not halo.visible:
			continue
		var c := Color(TINT[role])
		c.a = f * (0.96 if peak else 0.68)
		halo.modulate = c
		var span := 2.25 if peak else (1.55 if beam else 1.24)
		halo.pixel_size = span / 96.0
