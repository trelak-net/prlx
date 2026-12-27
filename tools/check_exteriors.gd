# SPDX-License-Identifier: MIT
extends SceneTree
## Exercise the same external resources in the source checkout or a Linux PCK.


func _initialize() -> void:
    run.call_deferred()


func vessel(id: String) -> Node:
    var model = load("res://ships/%s.glb" % id).instantiate()
    root.add_child(model)
    var exterior = load("res://ships/appearance.gd").new()
    model.add_child(exterior)
    var metadata = load("res://ships/%s.json" % id).data
    var bound: bool = exterior.bind_model(model, metadata)
    assert(bound)
    return exterior


func run() -> void:
    # FIX-026. The depth prepass causes one-frame flashes on normal-mapped exteriors.
    if ProjectSettings.get_setting("rendering/driver/depth_prepass/enable", true):
        push_error("Disable the depth prepass. See docs/hull-flicker.md.")
        quit(1)
        return
    var camera := Camera3D.new()
    root.add_child(camera)
    var fixtures := 0
    var combinations := 0
    for id in ["kepler", "polaris", "manta", "gemini"]:
        var first = vessel(id)
        var second = vessel(id)
        fixtures += first.lamps.size()
        first.set_finish("helios", "eu")
        assert(first.coats.Hull != second.coats.Hull)
        assert(first.coats.Hull.albedo_texture == second.coats.Hull.albedo_texture)
        assert(first.coats.Hull.albedo_texture.get_width() > 0 and first.coats.Hull.normal_enabled)
        for option in second.CATALOG.data.options:
            for mark in second.CATALOG.data.badges:
                second.set_finish(option.id, mark.id)
                assert(second.coats.Band.albedo_color.is_equal_approx(Color(option.band)))
                assert(second.coats.Badge.albedo_texture == second.BADGES[mark.id])
                assert(first.coats.Badge.albedo_texture == first.BADGES.eu)
                combinations += 1
        for mode in ["flight", "approach", "dock", "eva", "observe"]:
            first.update_lights(0.1, camera, mode, false)
            for lamp in first.lamps:
                var active: bool = lamp[1].visible and lamp[1].light_energy > 0
                match lamp[0]:
                    "WarningBeacon":
                        assert(active == (mode == "approach"))
                    "ApproachLamp":
                        assert(active == (mode == "dock"))
                    "FloodLamp":
                        assert(active == (mode == "eva"))
                    _:
                        assert(active == (mode != "observe"))
        first.update_lights(0.1, camera, "approach", true)
        assert(first.levels(0.1) == first.levels(1.0))
        camera.position.z = 500
        first.update_lights(0.1, camera, "approach", false)
        for lamp in first.lamps:
            assert(not lamp[1].visible and not lamp[2].visible)
        camera.position.z = 0
        first.get_parent().free()
        second.get_parent().free()
    assert(combinations == 144 and fixtures == 40)
    for id in ["Hestia", "Vulcan", "Nereus", "Argus"]:
        var station = load("res://stations/%s.tscn" % id)
        var first = station.instantiate()
        var second = station.instantiate()
        root.add_child(first)
        root.add_child(second)
        first.set_operator("eu")
        for operator_id in ["eu", "usa", "helix", "vector"]:
            second.set_operator(operator_id)
            assert(
                second.finish.by_name.Insignia[0].albedo_texture == second.finish.MARKS[operator_id]
            )
            assert(first.finish.by_name.Insignia[0].albedo_texture == first.finish.MARKS.eu)
        var dock = first.get_dock("D01")
        dock.show_guidance(true)
        assert(dock.lights.state == "GUIDE")
        dock.set_inhibited(true)
        assert(dock.lights.state == "HOLD" and not dock.lights.wash.visible)
        assert(second.get_dock("D01").lights.state == "IDLE")
        first.free()
        second.free()
    print("Verified fleet finishes, lights and berth signals.")
    quit()
