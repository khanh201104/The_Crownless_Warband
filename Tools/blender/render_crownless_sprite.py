"""
Headless Blender render script for The Crownless Warband.
Invoked automatically by Tools/blender/blender_forge.py:
  blender --background [scene.blend | --factory-startup] --python render_crownless_sprite.py -- [args]
"""

import argparse
import math
import os
import sys

import bpy
from mathutils import Vector


def parse_args():
    argv = sys.argv
    if "--" in argv:
        argv = argv[argv.index("--") + 1 :]
    else:
        argv = []

    parser = argparse.ArgumentParser(description="Render Crownless Warband sprites/props in Blender")
    parser.add_argument("--output-dir", required=True)
    parser.add_argument("--mode", choices=["unit_strip", "prop"], default="unit_strip")
    parser.add_argument("--width", type=int, default=224)
    parser.add_argument("--height", type=int, default=214)
    parser.add_argument("--frames", type=int, default=4)
    parser.add_argument("--frame-start", type=int, default=None)
    parser.add_argument("--frame-end", type=int, default=None)
    parser.add_argument("--facing", choices=["right", "left", "front", "isometric"], default="right")
    parser.add_argument("--auto-camera", action="store_true")
    parser.add_argument("--auto-light", action="store_true")
    parser.add_argument("--freestyle", action="store_true")
    parser.add_argument("--samples", type=int, default=16)
    parser.add_argument("--import-mesh", default=None)
    parser.add_argument("--demo", choices=["none", "unit", "prop"], default="none")
    return parser.parse_args(argv)


def clear_default_scene():
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)


def set_principled_color(mat, rgba, roughness=0.75, metallic=0.0, emission=None, emission_strength=0.0):
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf is None:
        return
    bsdf.inputs["Base Color"].default_value = rgba
    if "Roughness" in bsdf.inputs:
        bsdf.inputs["Roughness"].default_value = roughness
    if "Metallic" in bsdf.inputs:
        bsdf.inputs["Metallic"].default_value = metallic
    if emission is not None and "Emission Color" in bsdf.inputs:
        bsdf.inputs["Emission Color"].default_value = emission
        bsdf.inputs["Emission Strength"].default_value = emission_strength


def make_material(name, rgba, roughness=0.72, metallic=0.0, emission=None, emission_strength=0.0):
    mat = bpy.data.materials.new(name=name)
    set_principled_color(mat, rgba, roughness, metallic, emission, emission_strength)
    return mat


def build_demo_unit():
    """Creates a simple rigged/animated 2D-facing knight dummy (+Z up, facing -Y) for pipeline smoke tests."""
    clear_default_scene()

    mat_armor = make_material("DemoArmor", (0.28, 0.36, 0.48, 1.0), roughness=0.45, metallic=0.6)
    mat_cape = make_material("DemoCape", (0.14, 0.24, 0.46, 1.0), roughness=0.85)
    mat_gold = make_material("DemoGold", (0.92, 0.68, 0.14, 1.0), roughness=0.35, metallic=0.8)
    mat_blade = make_material("DemoBlade", (0.76, 0.82, 0.90, 1.0), roughness=0.25, metallic=0.9)
    mat_crystal = make_material(
        "DemoVisor",
        (0.20, 0.86, 0.96, 1.0),
        roughness=0.2,
        emission=(0.20, 0.86, 0.96, 1.0),
        emission_strength=1.8,
    )

    bpy.ops.object.empty_add(type="PLAIN_AXES", location=(0, 0, 0))
    root = bpy.context.active_object
    root.name = "DemoUnitRoot"

    def add_empty(name, loc, parent=root):
        bpy.ops.object.empty_add(type="PLAIN_AXES", location=loc)
        obj = bpy.context.active_object
        obj.name = name
        obj.parent = parent
        return obj

    def add_box(name, loc, scale, mat, parent=root):
        bpy.ops.mesh.primitive_cube_add(size=1.0, location=loc)
        obj = bpy.context.active_object
        obj.name = name
        obj.scale = scale
        obj.data.materials.append(mat)
        obj.parent = parent
        return obj

    # Legs / boots
    add_box("BootL", (0.16, 0.0, 0.22), (0.22, 0.26, 0.44), mat_armor)
    add_box("BootR", (-0.16, 0.0, 0.22), (0.22, 0.26, 0.44), mat_armor)

    # Unit-scale upper body pivot so child armor/weapon/head don't inherit torso scaling
    torso_pivot = add_empty("TorsoPivot", (0.0, 0.0, 0.78))
    add_box("Torso", (0.0, 0.0, 0.0), (0.52, 0.34, 0.68), mat_armor, parent=torso_pivot)
    add_box("ChestCrest", (0.0, -0.19, 0.06), (0.24, 0.06, 0.24), mat_gold, parent=torso_pivot)
    add_box("Cape", (0.0, 0.22, -0.05), (0.48, 0.08, 0.76), mat_cape, parent=torso_pivot)

    # Head + visor (facing -Y)
    head_pivot = add_empty("HeadPivot", (0.0, -0.02, 0.56), parent=torso_pivot)
    add_box("Helmet", (0.0, 0.0, 0.0), (0.38, 0.38, 0.40), mat_armor, parent=head_pivot)
    add_box("VisorGlow", (0.0, -0.20, 0.02), (0.26, 0.04, 0.08), mat_crystal, parent=head_pivot)
    add_box("HelmCrest", (0.0, 0.02, 0.26), (0.10, 0.32, 0.14), mat_gold, parent=head_pivot)

    # Shield arm (near side) & Sword arm (weapon extended forward toward -Y)
    shield_arm = add_empty("ShieldPivot", (-0.36, -0.10, 0.04), parent=torso_pivot)
    add_box("HeaterShield", (-0.06, -0.10, -0.06), (0.10, 0.46, 0.64), mat_cape, parent=shield_arm)
    add_box("ShieldRim", (-0.10, -0.10, -0.06), (0.06, 0.24, 0.24), mat_gold, parent=shield_arm)

    sword_arm = add_empty("SwordPivot", (0.34, -0.06, 0.08), parent=torso_pivot)
    add_box("Blade", (0.04, -0.48, 0.22), (0.06, 0.86, 0.10), mat_blade, parent=sword_arm)
    add_box("Crossguard", (0.04, -0.12, 0.08), (0.24, 0.08, 0.06), mat_gold, parent=sword_arm)

    scene = bpy.context.scene
    scene.frame_start = 1
    scene.frame_end = 4

    # 4-frame idle/ready breathing & weapon bob loop
    for f, dz, rot_sword, rot_shield in [
        (1, 0.00, 0.05, 0.00),
        (2, 0.04, 0.22, -0.06),
        (3, 0.06, 0.32, -0.08),
        (4, 0.02, 0.14, -0.03),
    ]:
        scene.frame_set(f)
        torso_pivot.location.z = 0.78 + dz
        torso_pivot.keyframe_insert(data_path="location", frame=f)
        sword_arm.rotation_euler.x = rot_sword
        sword_arm.keyframe_insert(data_path="rotation_euler", frame=f)
        shield_arm.rotation_euler.z = rot_shield
        shield_arm.keyframe_insert(data_path="rotation_euler", frame=f)


def build_demo_prop():
    """Creates a sunlit medieval treasure/supply crate prop (+Z up) for Campaign Map tests."""
    clear_default_scene()

    mat_wood = make_material("CrateWood", (0.55, 0.34, 0.17, 1.0), roughness=0.80)
    mat_iron = make_material("CrateIron", (0.24, 0.27, 0.33, 1.0), roughness=0.45, metallic=0.85)
    mat_gold = make_material("CrateGold", (0.94, 0.70, 0.14, 1.0), roughness=0.35, metallic=0.85)
    mat_gem = make_material(
        "CrateGem",
        (0.18, 0.86, 0.94, 1.0),
        roughness=0.15,
        emission=(0.18, 0.86, 0.94, 1.0),
        emission_strength=1.5,
    )

    def box(name, loc, scale, mat):
        bpy.ops.mesh.primitive_cube_add(size=1.0, location=loc)
        o = bpy.context.active_object
        o.name = name
        o.scale = scale
        o.data.materials.append(mat)
        return o

    box("ChestBody", (0.0, 0.0, 0.38), (1.10, 0.76, 0.68), mat_wood)
    box("ChestLid", (0.0, 0.0, 0.80), (1.14, 0.80, 0.22), mat_wood)
    box("BandLeft", (-0.42, 0.0, 0.50), (0.12, 0.84, 0.92), mat_iron)
    box("BandRight", (0.42, 0.0, 0.50), (0.12, 0.84, 0.92), mat_iron)
    box("LockPlate", (0.0, -0.41, 0.66), (0.24, 0.06, 0.28), mat_gold)
    box("LockGem", (0.0, -0.44, 0.66), (0.10, 0.05, 0.10), mat_gem)

    scene = bpy.context.scene
    scene.frame_start = 1
    scene.frame_end = 1


def import_external_mesh(mesh_path):
    clear_default_scene()
    ext = os.path.splitext(mesh_path)[1].lower()
    if ext in (".glb", ".gltf"):
        bpy.ops.import_scene.gltf(filepath=mesh_path)
    elif ext == ".fbx":
        bpy.ops.import_scene.fbx(filepath=mesh_path)
    elif ext == ".obj":
        bpy.ops.wm.obj_import(filepath=mesh_path)
    else:
        raise ValueError(f"Unsupported mesh extension: {ext}")


def compute_scene_bounds():
    depsgraph = bpy.context.evaluated_depsgraph_get()
    min_v = Vector((float("inf"), float("inf"), float("inf")))
    max_v = Vector((float("-inf"), float("-inf"), float("-inf")))
    found = False

    for obj in bpy.context.scene.objects:
        if obj.type != "MESH" or obj.hide_render:
            continue
        eval_obj = obj.evaluated_get(depsgraph)
        for corner in eval_obj.bound_box:
            world_pt = eval_obj.matrix_world @ Vector(corner)
            min_v.x = min(min_v.x, world_pt.x)
            min_v.y = min(min_v.y, world_pt.y)
            min_v.z = min(min_v.z, world_pt.z)
            max_v.x = max(max_v.x, world_pt.x)
            max_v.y = max(max_v.y, world_pt.y)
            max_v.z = max(max_v.z, world_pt.z)
            found = True

    if not found:
        return Vector((-0.5, -0.5, 0.0)), Vector((0.5, 0.5, 1.0))
    return min_v, max_v


def ensure_lighting(force_auto):
    lights = [o for o in bpy.context.scene.objects if o.type == "LIGHT"]
    if lights and not force_auto:
        return

    # Warm tactical sunlight from upper-left + cool fill/rim to match The Crownless Warband palette
    key_data = bpy.data.lights.new(name="CrownlessKeySun", type="SUN")
    key_data.energy = 3.2
    key_data.color = (1.0, 0.94, 0.82)
    key_obj = bpy.data.objects.new(name="CrownlessKeySun", object_data=key_data)
    bpy.context.collection.objects.link(key_obj)
    key_obj.rotation_euler = (math.radians(48.0), math.radians(-18.0), math.radians(-35.0))

    rim_data = bpy.data.lights.new(name="CrownlessCoolFill", type="SUN")
    rim_data.energy = 1.3
    rim_data.color = (0.68, 0.84, 1.0)
    rim_obj = bpy.data.objects.new(name="CrownlessCoolFill", object_data=rim_data)
    bpy.context.collection.objects.link(rim_obj)
    rim_obj.rotation_euler = (math.radians(55.0), math.radians(25.0), math.radians(145.0))

    world = bpy.context.scene.world
    if world is None:
        world = bpy.data.worlds.new("CrownlessWorld")
        bpy.context.scene.world = world
    if world.use_nodes and world.node_tree:
        bg = world.node_tree.nodes.get("Background")
        if bg:
            bg.inputs[0].default_value = (0.36, 0.42, 0.52, 1.0)
            bg.inputs[1].default_value = 0.75


def setup_ortho_camera(facing, width, height, mode):
    min_v, max_v = compute_scene_bounds()
    center = (min_v + max_v) * 0.5
    size = max_v - min_v
    radius = max(size.length * 0.5, 0.5)
    dist = radius * 3.5

    if facing == "right":
        # Character built facing -Y looks toward Screen +X
        direction = Vector((-0.85, -0.52, 0.16)).normalized()
    elif facing == "left":
        # Character built facing -Y looks toward Screen -X
        direction = Vector((0.85, -0.52, 0.16)).normalized()
    elif facing == "isometric":
        # Classic top-down 3/4 view matching Campaign Map props
        direction = Vector((0.62, -0.82, 0.74)).normalized()
    else:
        direction = Vector((0.0, -1.0, 0.15)).normalized()

    cam_pos = center + direction * dist
    cam_data = bpy.data.cameras.new("CrownlessOrthoCam")
    cam_data.type = "ORTHO"
    cam_obj = bpy.data.objects.new("CrownlessOrthoCam", cam_data)
    bpy.context.collection.objects.link(cam_obj)
    cam_obj.location = cam_pos

    look_vec = center - cam_pos
    cam_obj.rotation_euler = look_vec.to_track_quat("-Z", "Y").to_euler()
    bpy.context.view_layer.update()

    # Project all 8 world bounding box corners into camera space so subject fits cleanly with foot margin
    inv_mat = cam_obj.matrix_world.inverted()
    xs, ys = [], []
    for cx in (min_v.x, max_v.x):
        for cy in (min_v.y, max_v.y):
            for cz in (min_v.z, max_v.z):
                pt = inv_mat @ Vector((cx, cy, cz))
                xs.append(pt.x)
                ys.append(pt.y)

    span_x = max(xs) - min(xs)
    span_y = max(ys) - min(ys)
    aspect = float(width) / max(1.0, float(height))

    # Leave generous margin matching UnitSpriteAnimationSet (8.5% ground foot margin, ~12% top/side margin)
    pad_factor = 1.24 if mode == "prop" else 1.28
    req_ortho_from_y = span_y * pad_factor
    req_ortho_from_x = (span_x * pad_factor) / aspect
    cam_data.ortho_scale = max(req_ortho_from_x, req_ortho_from_y, 0.25)

    # Nudge target slightly down/up so feet sit cleanly at bottom ~9% in unit_strip mode
    if mode == "unit_strip":
        cam_up = cam_obj.matrix_world.to_3x3() @ Vector((0.0, 1.0, 0.0))
        desired_bottom_offset = -cam_data.ortho_scale * 0.5 + cam_data.ortho_scale * 0.085
        current_bottom = min(ys)
        shift_y = current_bottom - desired_bottom_offset
        cam_obj.location += cam_up * shift_y

    bpy.context.scene.camera = cam_obj


def configure_render(args):
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    if hasattr(scene, "eevee") and hasattr(scene.eevee, "taa_render_samples"):
        scene.eevee.taa_render_samples = max(1, args.samples)

    scene.render.resolution_x = args.width
    scene.render.resolution_y = args.height
    scene.render.resolution_percentage = 100
    scene.render.film_transparent = True
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    scene.render.image_settings.color_depth = "8"

    if hasattr(scene.view_settings, "view_transform"):
        try:
            scene.view_settings.view_transform = "Standard"
        except Exception:
            pass

    if args.freestyle:
        scene.render.use_freestyle = True
        view_layer = bpy.context.view_layer
        view_layer.use_freestyle = True
        if view_layer.freestyle_settings.linesets:
            ls = view_layer.freestyle_settings.linesets[0]
            ls.linestyle.color = (0.08, 0.06, 0.12)
            ls.linestyle.thickness = 1.8


def sample_frame_indices(start_f, end_f, count):
    if count <= 1 or end_f <= start_f:
        return [start_f]
    if end_f - start_f + 1 == count:
        return [start_f + i for i in range(count)]
    return [int(round(start_f + (end_f - start_f) * (i / float(count - 1)))) for i in range(count)]


def main():
    args = parse_args()
    os.makedirs(args.output_dir, exist_ok=True)

    if args.demo == "unit":
        build_demo_unit()
    elif args.demo == "prop":
        build_demo_prop()
    elif args.import_mesh:
        import_external_mesh(args.import_mesh)

    ensure_lighting(args.auto_light or args.demo != "none" or bool(args.import_mesh))
    if args.auto_camera or bpy.context.scene.camera is None or args.demo != "none" or bool(args.import_mesh):
        setup_ortho_camera(args.facing, args.width, args.height, args.mode)

    configure_render(args)

    scene = bpy.context.scene
    start_f = args.frame_start if args.frame_start is not None else scene.frame_start
    end_f = args.frame_end if args.frame_end is not None else scene.frame_end
    count = 1 if args.mode == "prop" else max(1, args.frames)
    frames = sample_frame_indices(start_f, end_f, count)

    for idx, frame_no in enumerate(frames):
        scene.frame_set(frame_no)
        out_path = os.path.join(args.output_dir, f"frame_{idx:02d}.png")
        scene.render.filepath = out_path
        bpy.ops.render.render(write_still=True)

    print(f"CROWNLESS_RENDER_OK count={len(frames)} frames={frames}")


if __name__ == "__main__":
    main()
