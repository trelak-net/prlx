# SPDX-License-Identifier: MIT
extends SceneTree
## Runs the normal flight scene with isolated user data. See tasks/M17.md.

const CHECKPOINT := "user://earth-checkpoint.json"
# Ordered by the hangar selector. Each row gives the paint preset and the decal.
const FINISHES := [
    ["helios", "eu"],
    ["meridian", "us"],
    ["kopernik", "pl"],
    ["asterion", "asterion"],
    ["tethys", "tethys"],
    ["prlx", "prlx"],
]
var worst := 10000
var scene: Node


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


func measure(label: String, seconds := 2.0) -> void:
    var start := Time.get_ticks_usec()
    while Time.get_ticks_usec() - start < 600000:
        await RenderingServer.frame_post_draw
    var times: Array[int] = [Time.get_ticks_usec()]
    var minimum := 10000
    var left := 0
    while times.back() - times[0] < seconds * 1000000:
        await RenderingServer.frame_post_draw
        var now := Time.get_ticks_usec()
        times.append(now)
        if now - times[0] >= 1000000:
            while times[left] <= now - 1000000:
                left += 1
            minimum = mini(minimum, times.size() - left)
    # Check windows starting just after a completed frame as well.
    var right := 0
    for i in times.size():
        if times[i] + 1000000 > times.back():
            break
        right = maxi(right, i)
        while right + 1 < times.size() and times[right + 1] <= times[i] + 1000000:
            right += 1
        minimum = mini(minimum, right - i)
    var mean: float = (times.size() - 1) * 1000000.0 / (times.back() - times[0])
    print("M17 %s mean=%.1f min1s=%d" % [label, mean, minimum])
    worst = mini(worst, minimum)


func check(condition: bool, message: String) -> bool:
    if not condition:
        push_error(message)
        quit(1)
    return condition


func check_markings(ship: Node3D, expected: Texture2D) -> bool:
    var count := 0
    for mesh in ship.find_children("*", "MeshInstance3D", true, false):
        for i in mesh.mesh.get_surface_count():
            var original = mesh.mesh.surface_get_material(i)
            if original and original.resource_name.begins_with("Badge_"):
                var active = mesh.get_active_material(i)
                if not check(active.albedo_texture == expected, "Wrong decal on " + mesh.name):
                    return false
                count += 1
    return check(count > 0, "No affiliation markings on " + ship.name)


func run() -> void:
    var path := OS.get_environment("PRLX_BENCH_DATA")
    if not check(
        (
            path != ""
            and OS.get_user_data_dir().begins_with(path + "/")
            and not FileAccess.file_exists(CHECKPOINT)
        ),
        "Use a fresh benchmark directory."
    ):
        return
    print("M17 ", RenderingServer.get_video_adapter_name(), " ", root.size)
    scene = load("res://Session.tscn").instantiate()
    root.add_child(scene)
    for i in 5:
        await process_frame
    await press([KEY_ENTER])
    var fixtures := 0
    var names := ["kepler", "polaris", "manta", "gemini"]
    for key in [KEY_1, KEY_2, KEY_3, KEY_4]:
        await press([key])
        await measure("hangar-" + OS.get_keycode_string(key))
        var ship = scene.find_child(names[key - KEY_1], true, false)
        var finish = ship.get_node("Exterior")
        if not check(
            (
                finish.mode == "approach"
                and finish.coats.Badge.albedo_texture != null
                and finish.coats.Hull.albedo_texture != null
                and finish.coats.Hull.normal_enabled
            ),
            "Missing hangar lights, markings or surface maps."
        ):
            return
        fixtures += finish.lamps.size()
        for pair in FINISHES:
            if not check(
                ship.visible and finish.preset == pair[0] and finish.badge == pair[1],
                "Expected %s with %s on %s." % [pair[0], pair[1], ship.name]
            ):
                return
            if not check_markings(ship, load("res://marks/%s.png" % pair[1])):
                return
            await press([KEY_E])
            await RenderingServer.frame_post_draw
    if not check(fixtures == 40, "Expected 40 lamps."):
        return
    print("M17 verified all 24 ship finishes and 40 lamps")
    await press([KEY_1, KEY_E, KEY_E, KEY_ENTER])
    if not check(FileAccess.file_exists(CHECKPOINT), "No game checkpoint."):
        return
    await measure("cockpit")
    await press([KEY_3])
    await measure("Atlas")
    await press([KEY_4])
    await measure("Kepler")
    var origin = scene.find_child("Hestia", true, false).get_dock("D01")
    var target = scene.find_child("Vulcan", true, false).get_dock("D01")
    var adapter = scene.find_child("kepler", true, false).get_node("ShipAdapter")
    var exterior = adapter.get_parent().get_node("Exterior")
    if not check(
        (
            exterior.preset == "kopernik"
            and exterior.badge == "pl"
            and origin.lights.state == "LOCK"
            and target.lights.state == "IDLE"
        ),
        "Unexpected paint or initial berth signal."
    ):
        return
    await transfer(origin, target, adapter)


func transfer(origin: Node3D, target: Node3D, adapter: Node3D) -> void:
    var exterior = adapter.get_parent().get_node("Exterior")
    var hatch = adapter.get_parent().find_child("KE_DockHatch", true, false)
    var opposite = adapter.get_parent().find_child("KE_DockHatchLeft", true, false)
    var opened := [hatch.position, opposite.position]
    await press([KEY_F4, KEY_H, KEY_ENTER])
    var deadline := Time.get_ticks_msec() + 20000
    while origin.aperture == 1 and Time.get_ticks_msec() < deadline:
        await create_timer(0.25).timeout
        await press([KEY_ENTER])
    if not check(origin.aperture < 1, "Flight plan did not start."):
        return
    await measure("release", 4.5)
    await press([KEY_X])
    await measure("departure")
    await measure("transfer")
    deadline = Time.get_ticks_msec() + 35000
    while (
        adapter.global_position.distance_to(target.global_position) > 20.05
        and Time.get_ticks_msec() < deadline
    ):
        await process_frame
    await create_timer(0.8).timeout
    if not check(
        adapter.global_position.distance_to(target.get_node("Hold20").global_position) < 0.1,
        "Missed Hold20."
    ):
        return
    await press([KEY_2])
    await measure("hold")
    if not check(
        (
            target.lights.state == "GUIDE"
            and origin.lights.state == "IDLE"
            and exterior.mode == "dock"
            and hatch.position.distance_to(opened[0]) > 0.8
            and opposite.position.distance_to(opened[1]) > 0.8
        ),
        "Check guidance, lamps and both hatch leaves."
    ):
        return
    await press([KEY_ENTER, KEY_X, KEY_X])
    await measure("final-metre")
    deadline = Time.get_ticks_msec() + 15000
    while target.closure == 0 and Time.get_ticks_msec() < deadline:
        await process_frame
    if not check(target.closure > 0, "No capture."):
        return
    if not check(target.lights.state == "GRIP", "The latch signal must follow contact."):
        return
    await measure("capture", 4.8)
    await create_timer(1.0).timeout
    var checkpoint := FileAccess.get_file_as_string(CHECKPOINT)
    var data = JSON.parse_string(checkpoint)
    if not check(
        (
            data.Attached.StationId == "leo-02"
            and data.Attached.Number == 1
            and data.Affiliation == 3  # POLSA
            and target.aperture == 1
            and target.lights.state == "LOCK"
            and hatch.position.is_equal_approx(opened[0])
            and opposite.position.is_equal_approx(opened[1])
            and adapter.global_position.distance_to(target.global_position) < 0.001
        ),
        "Expected the POLSA ship and its checkpoint at Zenith D01."
    ):
        return
    await finish(origin, checkpoint)


func finish(origin: Node3D, checkpoint: String) -> void:
    await press([KEY_3])
    await measure("Zenith")
    if not check(worst >= 30, "The frame rate fell below 30 FPS."):
        return
    await press([KEY_F10, KEY_UP, KEY_ENTER, KEY_UP, KEY_ENTER])
    await process_frame
    if not check(
        (
            scene.is_processing()
            and origin.aperture == 1
            and FileAccess.get_file_as_string(CHECKPOINT) == checkpoint
        ),
        "End game must return to the main menu at Atlas and preserve the Zenith checkpoint."
    ):
        return
    print("M17 completed Zenith D01, minimum ", worst)
    await press([KEY_UP, KEY_ENTER, KEY_UP, KEY_ENTER])
    await create_timer(3.0).timeout
    push_error("The main menu did not close the game.")
    quit(1)
