# SPDX-License-Identifier: MIT
extends RefCounted
## Per-station material overrides. Imported meshes and their textures stay shared.
const MARKS := {
	"eu": preload("res://stations/finish/eu.png"),
	"usa": preload("res://stations/finish/usa.png"),
	"helix": preload("res://stations/finish/helix.png"),
	"vector": preload("res://stations/finish/vector.png")
}
const PROFILES = preload("res://stations/finish/operators.json")
const NAMES := [
	"Armor", "Stripe", "Trim", "Insignia", "BeaconRed", "BeaconWhite", "ToolMarker", "BoomMarker"
]
var variants := {}
var by_name := {}
var palette := "eu"


func bind(host: Node3D) -> void:
	for obj: MeshInstance3D in host.find_children("*", "MeshInstance3D", true, false):
		if not obj.mesh is ArrayMesh:
			continue
		for i in obj.mesh.get_surface_count():
			var base: Material = obj.mesh.surface_get_material(i)
			if not base is StandardMaterial3D or not base.resource_name in NAMES:
				continue
			var key := base.resource_name
			if not variants.has(base):
				var replacement := base.duplicate(false) as StandardMaterial3D
				replacement.resource_name = key
				variants[base] = replacement
				if not by_name.has(key):
					by_name[key] = []
				by_name[key].append(replacement)
			obj.set_surface_override_material(i, variants[base])


func paint(body: Color, stripe: Color, trim: Color, badge: Texture2D) -> void:
	for m in by_name.get("Armor", []):
		m.albedo_color = body
	for m in by_name.get("Stripe", []):
		m.albedo_color = stripe
	for m in by_name.get("Trim", []):
		m.albedo_color = trim
	for m in by_name.get("Insignia", []):
		m.albedo_texture = badge
	palette = "custom"


func choose(id: String) -> bool:
	if not PROFILES.data.has(id):
		return false
	var record: Dictionary = PROFILES.data[id]
	paint(Color(record.body), Color(record.stripe), Color(record.trim), MARKS[record.badge])
	palette = id
	return true


func home_for(kind: String) -> String:
	for key in PROFILES.data:
		if PROFILES.data[key].home == kind:
			return key
	return "eu"


func signal_energy(key: String, value: float) -> void:
	for m in by_name.get(key, []):
		m.emission_energy_multiplier = value


func sample(seconds: float, steady: bool) -> void:
	# Use absolute simulation time. Give red and white different pulse phases.
	var t := fposmod(seconds, 2.4)
	var red := smoothstep(.0, .13, t) * (1.0 - smoothstep(.26, .65, t))
	var white := smoothstep(1.0, 1.14, t) * (1.0 - smoothstep(1.31, 1.62, t))
	signal_energy("BeaconRed", 3.0 if steady else .42 + red * 6.7)
	signal_energy("BeaconWhite", 2.0 if steady else .28 + white * 4.5)
	signal_energy("ToolMarker", 2.8 if steady else 1.65 + 1.25 * sin(2.0 * PI * t / 2.4))
	signal_energy("BoomMarker", 2.6 if steady else 2.0 + 1.5 * sin(2.0 * PI * t / 2.4))
