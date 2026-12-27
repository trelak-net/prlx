# SPDX-License-Identifier: MIT
extends Node3D
## Bores are concentric. A stage is translated, never scaled.
const STROKE_M := 48.0
const RETRACTED_M := 20.0
var deployment := 0.0
var slides: Array[Node3D] = []
var reserved := false


func _ready() -> void:
	for i in range(1, 5):
		slides.append($Mechanism.find_child("Slide%d" % i, true, false))
	set_extension(0.0)


func set_extension(fraction: float) -> bool:
	if reserved or not $Dock.can_depart():
		return false
	deployment = clampf(fraction, 0.0, 1.0)
	for section in slides:
		section.position.z = 1.0 + STROKE_M * deployment / 4.0
	$Dock.position.z = RETRACTED_M + STROKE_M * deployment
	$Dock.refresh_lights()
	return true


func reserve() -> bool:
	if deployment < 1.0 or reserved or $Dock.inhibited:
		return false
	reserved = true
	$Dock.refresh_lights()
	return true


func release_reservation() -> bool:
	if not $Dock.can_depart():
		return false
	reserved = false
	$Dock.refresh_lights()
	return true
