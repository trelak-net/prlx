# SPDX-License-Identifier: MIT
extends Node3D
## Passive end. +Z points away from the ship, toward the station.
## M17 REF_Dock uses -Z. Derive a local transform, keeping the ship unscaled.
const LENGTH_M := 2.281

static func on_m17_socket(socket_in_ship: Transform3D) -> Transform3D:
	return socket_in_ship * Transform3D(Basis(Vector3.UP, PI), Vector3.FORWARD * LENGTH_M)

func mount_on(ship: Node3D) -> bool:
	var ref: Node3D = ship.find_child("*REF_Dock", true, false)
	if ref == null or not ship.is_inside_tree() or get_parent() != ship:
		return false
	transform = on_m17_socket(ship.global_transform.affine_inverse() * ref.global_transform)
	return true
