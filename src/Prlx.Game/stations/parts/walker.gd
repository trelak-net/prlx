# SPDX-License-Identifier: MIT
extends Node3D
## Intrinsic rotations from base to tip, in radians. Command externally.
const AXES := [Vector3.BACK, Vector3.UP, Vector3.RIGHT, Vector3.UP, Vector3.RIGHT, Vector3.UP, Vector3.BACK]
var joints: Array[Node3D] = []

func _ready() -> void:
	for i in range(1, 8):
		joints.append($Arm.find_child("Axis%d" % i, true, false))
	set_reach(0.0)

func set_joints(angles: PackedFloat32Array) -> void:
	assert(angles.size() == 7)
	for i in 7:
		joints[i].basis = Basis(AXES[i], angles[i])

func set_reach(value: float) -> void:
	var t := clampf(value, 0.0, 1.0)
	set_joints(PackedFloat32Array([0.0, 0.0, 0.0, 1.27*t, 0.0, 0.30*t, 0.65*t]))
