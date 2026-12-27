# SPDX-License-Identifier: MIT
extends RefCounted
## Each berth owns its signal material and an optional close-range work light.
const STATES := {
	"IDLE": Color("4cb5fb"),
	"GUIDE": Color("34fff7"),
	"GRIP": Color("ff891e"),
	"LOCK": Color("2dff88"),
	"HOLD": Color("ff3728")
}
const LENGTHS := {"IDLE": .52, "GUIDE": .88, "GRIP": 1.06, "LOCK": 1.44, "HOLD": .32}
var surface: StandardMaterial3D
var status_bar: MeshInstance3D
var wash: OmniLight3D
var state := ""
var enabled := true
var now := .0
var reduced := false


func bind(dock: Node3D) -> void:
	status_bar = dock.get_node("LockLight")
	var strip := BoxMesh.new()
	strip.size = Vector3(1, .057, .073)
	surface = StandardMaterial3D.new()
	surface.resource_name = "BerthState"
	surface.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	surface.emission_enabled = true
	strip.material = surface
	status_bar.mesh = strip
	for child: MeshInstance3D in dock.get_node("Hardware").find_children(
		"*", "MeshInstance3D", true, false
	):
		for i in child.mesh.get_surface_count():
			if child.mesh.surface_get_material(i).resource_name == "BerthState":
				child.set_surface_override_material(i, surface)
	wash = OmniLight3D.new()
	wash.name = "BerthWorkLight"
	wash.position = Vector3(.0, 1.1, .7)
	wash.omni_range = 5.2
	wash.shadow_enabled = false
	wash.visible = false
	wash.light_specular = .45
	wash.distance_fade_enabled = true
	wash.distance_fade_begin = 20.0
	wash.distance_fade_length = 12.0
	dock.add_child(wash)


func switch_to(next: String, lit: bool) -> void:
	wash.visible = lit and enabled
	if state == next:
		return
	state = next
	status_bar.scale.x = LENGTHS[state]
	surface.emission = STATES[state]
	wash.light_color = STATES[state]
	sample(now, reduced)


func sample(seconds: float, steady: bool) -> void:
	now = seconds
	reduced = steady
	if state.is_empty():
		return
	var energy := 1.0
	match state:
		"GUIDE":
			energy = 1.0 if steady else .7 + .3 * cos(TAU * seconds / 1.8)
		"GRIP":
			energy = 1.0 if steady else .72 + .28 * cos(TAU * seconds / 1.2)
		"IDLE":
			energy = .47
		"HOLD":
			energy = .69
	surface.albedo_color = (STATES[state] as Color) * Color(energy, energy, energy, 1.0)
	surface.emission_energy_multiplier = 1.9 * energy
	wash.light_energy = .84 * energy
