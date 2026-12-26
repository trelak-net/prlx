# SPDX-License-Identifier: MIT
extends RefCounted
## Detailed near-field surfaces for EVA, overlap queries and picking.
## Instances share a shape while corresponding bodies exist. Call once after import.
static var _cache := {}

static func attach(group: Node3D, layer: int = 1) -> int:
	var count := 0
	for part: MeshInstance3D in group.find_children("*","MeshInstance3D",true,false):
		if not part.mesh is ArrayMesh or part.has_node("SurfaceBody"):
			continue
		var key := part.mesh.get_instance_id()
		var shape: ConcavePolygonShape3D = _cache[key].get_ref() if _cache.has(key) else null
		if not shape:
			shape = part.mesh.create_trimesh_shape()
			shape.backface_collision = true
			_cache[key] = weakref(shape)
		var body := AnimatableBody3D.new()
		body.name = "SurfaceBody"
		body.sync_to_physics = false
		body.collision_layer = layer
		body.collision_mask = 0
		var hit := CollisionShape3D.new()
		hit.shape = shape
		body.add_child(hit)
		part.add_child(body)
		count += 1
	return count
