# SPDX-License-Identifier: MIT
extends Node3D
## Shared station-side coupler. All distances in metres. +Z points into free space.
## The host owns the clock. Assign absolute samples, including after seek/load.

const DRAW_M := 0.12
const SWING_END := 0.76
const SPLAY := 52.0
const WIDTH := 0.93
var closure := 0.0
var aperture := 0.0
var dogs: Array[Node3D] = []
var lights := preload("res://stations/logic/berth_signals.gd").new()
var guidance := false
var inhibited := false
var left_leaf: Node3D
var right_leaf: Node3D


func _ready() -> void:
	left_leaf = $Hardware.find_child("HatchLeft", true, false)
	right_leaf = $Hardware.find_child("HatchRight", true, false)
	for i in 6:
		dogs.append(get_node("Mount%d/Latch" % i))
	$ID.text = str(get_parent().name) if name == &"Dock" else str(name)
	lights.bind(self)
	apply_pose(0.0)


## 0 open, 0.76 hooks behind flange, 1 metal-to-metal seat.
## Door movement is permitted only at full closure.
func apply_pose(fraction: float, hatch: float = 0.0) -> void:
	closure = clampf(fraction, 0.0, 1.0)
	aperture = clampf(hatch, 0.0, 1.0) if closure >= 1.0 else 0.0
	var angle := deg_to_rad(SPLAY) * (1.0 - smoothstep(0.0, SWING_END, closure))
	var offset := draw_gap(closure)
	for dog in dogs:
		dog.position.z = -0.31 + offset
		dog.rotation.y = angle
	left_leaf.position.x = -WIDTH * aperture
	right_leaf.position.x = WIDTH * aperture
	refresh_lights()


func show_guidance(on: bool) -> void:
	guidance = on
	refresh_lights()


func set_inhibited(on: bool) -> void:
	inhibited = on
	refresh_lights()


func refresh_lights() -> void:
	var arm := get_parent()
	var extended := arm.has_method("set_extension")
	var state := "IDLE"
	if inhibited or (extended and arm.deployment < 1.0):
		state = "HOLD"
	elif closure >= 1.0:
		state = "LOCK"
	elif closure > 0.0:
		state = "GRIP"
	elif guidance or (extended and arm.reserved):
		state = "GUIDE"
	lights.switch_to(state, guidance and state != "HOLD")


func draw_gap(fraction: float) -> float:
	return DRAW_M * (1.0 - smoothstep(SWING_END, 1.0, fraction))


## World transform of the passive adapter. At first contact feed gap=0.12.
func receiver_transform(gap: float) -> Transform3D:
	return $Mate.global_transform * Transform3D(Basis(Vector3.UP, PI), Vector3(0, 0, gap))


func can_depart() -> bool:
	return closure <= 0.0 and aperture <= 0.0


## Optional start guard for an in-game visual capture. Authoritative speed,
## trajectory, permissions and pressure checks remain with the host.
func can_engage(adapter: Node3D, position_m := 0.01, tilt_deg := 0.35) -> bool:
	if inhibited or not can_depart() or not is_instance_valid(adapter):
		return false
	var carrier := get_parent()
	if carrier.has_method("set_extension") and (not carrier.reserved or carrier.deployment < 1.0):
		return false
	var local_pose: Transform3D = $Mate.global_transform.affine_inverse() * adapter.global_transform
	return (
		local_pose.origin.distance_to(Vector3.BACK * DRAW_M) <= position_m
		and local_pose.basis.z.normalized().dot(Vector3.FORWARD) >= cos(deg_to_rad(tilt_deg))
	)


## Mate a presentation model after acknowledgement by the simulation. The return
## value is for the ship root, with the original roll about the port preserved.
## Retain initial_roll across frame reconstruction, replay and release.
func roll_at_contact(adapter: Node3D) -> float:
	var rel: Basis = $Mate.global_basis.inverse() * adapter.global_basis
	return atan2(-rel.x.y, -rel.x.x)


func sample_lock(
	adapter_local: Transform3D, grip: float, hatch: float, initial_roll := 0.0
) -> Transform3D:
	apply_pose(grip, hatch)
	var axis := Basis(Vector3.BACK, initial_roll) * Basis(Vector3.UP, PI)
	var offset := Transform3D(axis, Vector3.BACK * draw_gap(closure))
	return $Mate.global_transform * offset * adapter_local.affine_inverse()
