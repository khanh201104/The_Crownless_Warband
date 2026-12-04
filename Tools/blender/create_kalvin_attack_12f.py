"""
Builds a sleek stylized, armature-rigged 3D model of Kalvin (The Crownless Warband - Mage),
with continuous weighted cloth cloak, bridged joint caps, horizontal crescent-staff thrust,
and saturated cyan Arcane Bolt VFX over 12 keyframes (12 fps).

Outputs:
- Kalvin_Attack_12f.blend (full editable rigged & keyed Blender scene)
- raw_frames/frame_01..12.png (446x402 transparent RGBA)
"""

import argparse
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector


def parse_args():
    argv = sys.argv
    if "--" in argv:
        argv = argv[argv.index("--") + 1 :]
    else:
        argv = []
    parser = argparse.ArgumentParser()
    parser.add_argument("--out-dir", required=True)
    parser.add_argument("--width", type=int, default=446)
    parser.add_argument("--height", type=int, default=402)
    parser.add_argument("--samples", type=int, default=24)
    return parser.parse_args(argv)


def clear_scene():
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)
    for block in (bpy.data.meshes, bpy.data.curves, bpy.data.materials, bpy.data.armatures):
        for item in list(block):
            if item.users == 0:
                block.remove(item)


def make_mat(name, base_rgba, roughness=0.78, metallic=0.0, emission_rgba=None, emission_strength=0.0):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = base_rgba
        if "Roughness" in bsdf.inputs:
            bsdf.inputs["Roughness"].default_value = roughness
        if "Metallic" in bsdf.inputs:
            bsdf.inputs["Metallic"].default_value = metallic
        if "Specular IOR Level" in bsdf.inputs:
            bsdf.inputs["Specular IOR Level"].default_value = 0.22 if metallic == 0.0 else 0.55
        if emission_rgba is not None and "Emission Color" in bsdf.inputs:
            bsdf.inputs["Emission Color"].default_value = emission_rgba
            bsdf.inputs["Emission Strength"].default_value = emission_strength
    return mat


def set_smooth_and_subsurf(obj, levels=1):
    if obj.type == "MESH":
        for poly in obj.data.polygons:
            poly.use_smooth = True
    if levels > 0:
        mod = obj.modifiers.new(name="Subsurf", type="SUBSURF")
        mod.levels = levels
        mod.render_levels = levels


def create_tapered_limb(name, p_bot, p_top, r_bot, r_top, mat, segments=12, subsurf=1, add_caps=False):
    vec = Vector(p_top) - Vector(p_bot)
    length = vec.length
    mid = (Vector(p_bot) + Vector(p_top)) * 0.5
    bpy.ops.mesh.primitive_cone_add(
        vertices=segments,
        radius1=r_bot,
        radius2=r_top,
        depth=max(length, 1e-4),
        end_fill_type="NGON",
        location=mid,
    )
    obj = bpy.context.active_object
    obj.name = name
    if length > 1e-5:
        obj.rotation_euler = vec.to_track_quat("Z", "Y").to_euler()
    obj.data.materials.append(mat)
    set_smooth_and_subsurf(obj, levels=subsurf)

    caps = []
    if add_caps:
        for idx, (pt, rad) in enumerate(((p_bot, r_bot * 0.96), (p_top, r_top * 0.96))):
            bpy.ops.mesh.primitive_uv_sphere_add(segments=10, ring_count=8, radius=rad, location=pt)
            cap = bpy.context.active_object
            cap.name = f"{name}_Cap{idx}"
            cap.data.materials.append(mat)
            for poly in cap.data.polygons:
                poly.use_smooth = True
            caps.append(cap)
    return obj, caps


def create_curve_tube(name, points_radii, mat, resolution=12, bevel_res=3, cyclic=False):
    curve_data = bpy.data.curves.new(name=name, type="CURVE")
    curve_data.dimensions = "3D"
    curve_data.resolution_u = resolution
    curve_data.bevel_depth = 1.0
    curve_data.bevel_resolution = bevel_res
    curve_data.use_fill_caps = True

    spline = curve_data.splines.new("NURBS")
    spline.points.add(len(points_radii) - 1)
    for i, (pt, rad) in enumerate(points_radii):
        spline.points[i].co = (pt[0], pt[1], pt[2], 1.0)
        spline.points[i].radius = rad
    spline.use_endpoint_u = not cyclic
    spline.use_cyclic_u = cyclic

    obj = bpy.data.objects.new(name, curve_data)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(mat)
    return obj


def bind_to_bone_preserve_world(obj, arm_obj, bone_name):
    world_mat = obj.matrix_world.copy()
    obj.parent = arm_obj
    obj.parent_type = "BONE"
    obj.parent_bone = bone_name
    bpy.context.view_layer.update()
    pose_bone = arm_obj.pose.bones[bone_name]
    bone_tail_matrix = arm_obj.matrix_world @ pose_bone.matrix @ Matrix.Translation((0.0, arm_obj.data.bones[bone_name].length, 0.0))
    obj.matrix_parent_inverse = bone_tail_matrix.inverted()
    obj.matrix_world = world_mat


def build_continuous_cloak_mesh(arm_obj, m_cloak, m_trim):
    """
    Creates a smooth continuous weighted fabric cape driven by Chest + Cape.01/02/03 bones
    so it drapes and billows naturally instead of breaking into separate pillows.
    """
    rows = [
        # (y_back, z_height, half_width, bow_back, bone_weights)
        (0.11, 1.22, 0.17, 0.03, [("Chest", 1.0)]),
        (0.18, 1.04, 0.22, 0.05, [("Chest", 0.35), ("Cape.01", 0.65)]),
        (0.24, 0.85, 0.27, 0.07, [("Cape.01", 0.55), ("Cape.02", 0.45)]),
        (0.30, 0.62, 0.32, 0.08, [("Cape.02", 0.70), ("Cape.03", 0.30)]),
        (0.37, 0.38, 0.37, 0.09, [("Cape.02", 0.20), ("Cape.03", 0.80)]),
        (0.45, 0.18, 0.42, 0.11, [("Cape.03", 1.0)]),
    ]
    cols = 7

    mesh = bpy.data.meshes.new("KalvinCloakMesh")
    verts = []
    faces = []
    trim_faces = []

    for r_idx, (yb, zh, hw, bow, _) in enumerate(rows):
        for c_idx in range(cols):
            u = (c_idx / float(cols - 1)) * 2.0 - 1.0  # -1..+1
            x = u * hw
            # Wrap shoulder curvature forward on outer edges, deeper bow in middle
            y = yb + bow * (1.0 - u * u) - 0.07 * (u * u)
            z = zh + 0.02 * (u * u)
            verts.append((x, y, z))

    for r_idx in range(len(rows) - 1):
        for c_idx in range(cols - 1):
            v0 = r_idx * cols + c_idx
            v1 = v0 + 1
            v2 = v1 + cols
            v3 = v0 + cols
            faces.append((v0, v1, v2, v3))
            if r_idx == len(rows) - 2:
                trim_faces.append(len(faces) - 1)

    mesh.from_pydata(verts, [], faces)
    mesh.update()

    cape_obj = bpy.data.objects.new("KalvinCloak", mesh)
    bpy.context.collection.objects.link(cape_obj)
    cape_obj.data.materials.append(m_cloak)
    cape_obj.data.materials.append(m_trim)

    for poly_idx in trim_faces:
        cape_obj.data.polygons[poly_idx].material_index = 1
    for poly in cape_obj.data.polygons:
        poly.use_smooth = True

    # Vertex groups matching armature bones
    groups = {}
    for bname in ("Chest", "Cape.01", "Cape.02", "Cape.03"):
        groups[bname] = cape_obj.vertex_groups.new(name=bname)
    for r_idx, (_, _, _, _, weights) in enumerate(rows):
        for c_idx in range(cols):
            vid = r_idx * cols + c_idx
            for bname, w in weights:
                groups[bname].add([vid], w, "REPLACE")

    cape_obj.parent = arm_obj
    arm_mod = cape_obj.modifiers.new("Armature", "ARMATURE")
    arm_mod.object = arm_obj

    solid_mod = cape_obj.modifiers.new("Solidify", "SOLIDIFY")
    solid_mod.thickness = 0.028
    solid_mod.offset = 0.0

    sub_mod = cape_obj.modifiers.new("Subsurf", "SUBSURF")
    sub_mod.levels = 1
    sub_mod.render_levels = 1

    return cape_obj


def build_kalvin_armature():
    arm_data = bpy.data.armatures.new("KalvinArmature")
    arm_obj = bpy.data.objects.new("KalvinRig", arm_data)
    bpy.context.collection.objects.link(arm_obj)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="EDIT")

    eb = arm_data.edit_bones

    def add_bone(name, head, tail, parent=None, connect=False):
        b = eb.new(name)
        b.head = Vector(head)
        b.tail = Vector(tail)
        if parent:
            b.parent = parent
            b.use_connect = connect
        return b

    # Standing height Z=0..1.66, facing -Y (Screen +X)
    root = add_bone("Root", (0.0, 0.0, 0.0), (0.0, -0.25, 0.0))
    pelvis = add_bone("Pelvis", (0.0, 0.0, 0.74), (0.0, 0.0, 0.88), parent=root)
    spine = add_bone("Spine", (0.0, 0.0, 0.88), (0.0, 0.0, 1.06), parent=pelvis, connect=True)
    chest = add_bone("Chest", (0.0, 0.0, 1.06), (0.0, 0.0, 1.24), parent=spine, connect=True)
    head = add_bone("Head", (0.0, 0.0, 1.24), (0.0, 0.0, 1.56), parent=chest, connect=True)

    # Staff arm (+X left arm holds and thrusts staff)
    shoulder_l = add_bone("Shoulder.L", (0.08, 0.0, 1.18), (0.19, 0.0, 1.18), parent=chest)
    upper_arm_l = add_bone("UpperArm.L", (0.19, 0.0, 1.18), (0.28, -0.10, 0.98), parent=shoulder_l, connect=True)
    forearm_l = add_bone("Forearm.L", (0.28, -0.10, 0.98), (0.31, -0.28, 0.90), parent=upper_arm_l, connect=True)
    hand_l = add_bone("Hand.L", (0.31, -0.28, 0.90), (0.32, -0.38, 0.90), parent=forearm_l, connect=True)
    # StaffBone tail aims straight up initially along +Z so local rotations are predictable
    add_bone("StaffBone", (0.31, -0.30, 0.90), (0.31, -0.30, 1.70), parent=hand_l)

    # Channeling arm (-X right arm gathers arcane energy at chest / braces cast)
    shoulder_r = add_bone("Shoulder.R", (-0.08, 0.0, 1.18), (-0.19, 0.0, 1.18), parent=chest)
    upper_arm_r = add_bone("UpperArm.R", (-0.19, 0.0, 1.18), (-0.24, -0.10, 0.99), parent=shoulder_r, connect=True)
    forearm_r = add_bone("Forearm.R", (-0.24, -0.10, 0.99), (-0.11, -0.23, 1.02), parent=upper_arm_r, connect=True)
    add_bone("Hand.R", (-0.11, -0.23, 1.02), (-0.03, -0.27, 1.03), parent=forearm_r, connect=True)

    # Legs (athletic wide stance)
    thigh_l = add_bone("Thigh.L", (0.10, -0.02, 0.74), (0.13, -0.10, 0.40), parent=pelvis)
    shin_l = add_bone("Shin.L", (0.13, -0.10, 0.40), (0.14, -0.14, 0.08), parent=thigh_l, connect=True)
    add_bone("Foot.L", (0.14, -0.14, 0.08), (0.15, -0.28, 0.02), parent=shin_l, connect=True)

    thigh_r = add_bone("Thigh.R", (-0.10, 0.02, 0.74), (-0.13, 0.08, 0.40), parent=pelvis)
    shin_r = add_bone("Shin.R", (-0.13, 0.08, 0.40), (-0.14, 0.14, 0.08), parent=thigh_r, connect=True)
    add_bone("Foot.R", (-0.14, 0.14, 0.08), (-0.15, -0.02, 0.02), parent=shin_r, connect=True)

    # Cloak bone chain matching build_continuous_cloak_mesh
    cape1 = add_bone("Cape.01", (0.0, 0.15, 1.15), (0.0, 0.24, 0.85), parent=chest)
    cape2 = add_bone("Cape.02", (0.0, 0.24, 0.85), (0.0, 0.34, 0.50), parent=cape1, connect=True)
    add_bone("Cape.03", (0.0, 0.34, 0.50), (0.0, 0.45, 0.18), parent=cape2, connect=True)

    # Coat tails
    add_bone("Coat.L", (0.11, 0.0, 0.76), (0.15, 0.04, 0.48), parent=pelvis)
    add_bone("Coat.R", (-0.11, 0.0, 0.76), (-0.15, 0.04, 0.48), parent=pelvis)

    bpy.ops.object.mode_set(mode="OBJECT")
    for pb in arm_obj.pose.bones:
        pb.rotation_mode = "XYZ"

    return arm_obj


def build_kalvin_meshes(arm_obj):
    # Authentic Kalvin palette (toned emission so cyan never blows out to white)
    m_skin = make_mat("Kalvin_Skin", (0.95, 0.74, 0.58, 1.0), roughness=0.76)
    m_hair = make_mat("Kalvin_Hair", (0.035, 0.04, 0.065, 1.0), roughness=0.52)
    m_eye_w = make_mat("Kalvin_EyeWhite", (0.96, 0.98, 1.00, 1.0), roughness=0.30)
    m_eye_c = make_mat(
        "Kalvin_Iris",
        (0.18, 0.66, 0.90, 1.0),
        roughness=0.20,
        emission_rgba=(0.14, 0.64, 0.92, 1.0),
        emission_strength=0.55,
    )
    m_pupil = make_mat("Kalvin_Pupil", (0.03, 0.05, 0.09, 1.0), roughness=0.25)
    m_cloak = make_mat("Kalvin_Cloak", (0.065, 0.08, 0.125, 1.0), roughness=0.90)
    m_cloak_trim = make_mat("Kalvin_Trim", (0.36, 0.50, 0.68, 1.0), roughness=0.60)
    m_tunic = make_mat("Kalvin_Tunic", (0.15, 0.20, 0.28, 1.0), roughness=0.82)
    m_pants = make_mat("Kalvin_Pants", (0.06, 0.08, 0.13, 1.0), roughness=0.88)
    m_boot = make_mat("Kalvin_Boots", (0.24, 0.14, 0.09, 1.0), roughness=0.70)
    m_belt = make_mat("Kalvin_Belt", (0.13, 0.10, 0.09, 1.0), roughness=0.55)
    m_wood = make_mat("Kalvin_StaffWood", (0.26, 0.16, 0.10, 1.0), roughness=0.68)
    m_silver = make_mat("Kalvin_Silver", (0.64, 0.72, 0.82, 1.0), roughness=0.28, metallic=0.85)

    m_orb = make_mat(
        "Kalvin_ArcaneOrb",
        (0.45, 0.94, 1.00, 1.0),
        roughness=0.10,
        emission_rgba=(0.24, 0.86, 1.00, 1.0),
        emission_strength=2.2,
    )
    m_vfx_cyan = make_mat(
        "Kalvin_SpellCyan",
        (0.14, 0.74, 0.98, 1.0),
        roughness=0.15,
        emission_rgba=(0.12, 0.76, 1.00, 1.0),
        emission_strength=1.45,
    )
    m_vfx_core = make_mat(
        "Kalvin_SpellCore",
        (0.75, 0.98, 1.00, 1.0),
        roughness=0.10,
        emission_rgba=(0.55, 0.95, 1.00, 1.0),
        emission_strength=2.1,
    )

    # --- HEAD & FACE ---
    bpy.ops.mesh.primitive_uv_sphere_add(segments=20, ring_count=14, radius=0.152, location=(0.0, -0.01, 1.39))
    head_mesh = bpy.context.active_object
    head_mesh.name = "HeadMesh"
    head_mesh.scale = (0.94, 0.96, 1.06)
    head_mesh.data.materials.append(m_skin)
    set_smooth_and_subsurf(head_mesh, 1)
    bind_to_bone_preserve_world(head_mesh, arm_obj, "Head")

    neck, _ = create_tapered_limb("Neck", (0.0, 0.0, 1.20), (0.0, -0.01, 1.31), 0.058, 0.050, m_skin, 10, 1)
    bind_to_bone_preserve_world(neck, arm_obj, "Head")

    for side, sx in (("L", 0.052), ("R", -0.052)):
        bpy.ops.mesh.primitive_uv_sphere_add(segments=10, ring_count=8, radius=0.025, location=(sx, -0.143, 1.385))
        ew = bpy.context.active_object
        ew.name = f"EyeWhite.{side}"
        ew.scale = (1.15, 0.42, 0.88)
        ew.data.materials.append(m_eye_w)
        bind_to_bone_preserve_world(ew, arm_obj, "Head")

        bpy.ops.mesh.primitive_uv_sphere_add(segments=10, ring_count=8, radius=0.017, location=(sx * 1.02, -0.153, 1.385))
        ei = bpy.context.active_object
        ei.name = f"EyeIris.{side}"
        ei.scale = (1.0, 0.42, 1.05)
        ei.data.materials.append(m_eye_c)
        bind_to_bone_preserve_world(ei, arm_obj, "Head")

        bpy.ops.mesh.primitive_uv_sphere_add(segments=8, ring_count=6, radius=0.009, location=(sx * 1.02, -0.159, 1.385))
        ep = bpy.context.active_object
        ep.name = f"EyePupil.{side}"
        ep.scale = (1.0, 0.40, 1.0)
        ep.data.materials.append(m_pupil)
        bind_to_bone_preserve_world(ep, arm_obj, "Head")

        brow, _ = create_tapered_limb(
            f"Brow.{side}",
            (sx * 0.56, -0.156, 1.414),
            (sx * 1.42, -0.145, 1.428),
            0.010,
            0.006,
            m_hair,
            6,
            0,
        )
        bind_to_bone_preserve_world(brow, arm_obj, "Head")

    # Fuller spiky anime black hair silhouette
    bpy.ops.mesh.primitive_uv_sphere_add(segments=18, ring_count=12, radius=0.168, location=(0.0, 0.015, 1.425))
    hair_cap = bpy.context.active_object
    hair_cap.name = "HairCap"
    hair_cap.scale = (1.04, 1.08, 1.03)
    hair_cap.data.materials.append(m_hair)
    set_smooth_and_subsurf(hair_cap, 1)
    bind_to_bone_preserve_world(hair_cap, arm_obj, "Head")

    hair_spikes = [
        # Textured front bangs
        [((0.00, -0.02, 1.56), 0.056), ((0.01, -0.13, 1.51), 0.044), ((0.02, -0.185, 1.41), 0.010)],
        [((0.07, -0.01, 1.55), 0.054), ((0.10, -0.12, 1.49), 0.038), ((0.11, -0.175, 1.39), 0.009)],
        [((-0.07, -0.01, 1.55), 0.054), ((-0.10, -0.12, 1.49), 0.038), ((-0.11, -0.175, 1.39), 0.009)],
        # Side temple locks
        [((0.11, 0.02, 1.48), 0.050), ((0.16, -0.05, 1.40), 0.034), ((0.15, -0.11, 1.29), 0.010)],
        [((-0.11, 0.02, 1.48), 0.050), ((-0.16, -0.05, 1.40), 0.034), ((-0.15, -0.11, 1.29), 0.010)],
        # Swept back crown spikes (chunkier silhouettes)
        [((0.00, 0.06, 1.54), 0.065), ((0.02, 0.16, 1.58), 0.045), ((0.03, 0.25, 1.59), 0.010)],
        [((0.08, 0.07, 1.50), 0.058), ((0.15, 0.17, 1.51), 0.038), ((0.22, 0.25, 1.48), 0.010)],
        [((-0.08, 0.07, 1.50), 0.058), ((-0.15, 0.17, 1.51), 0.038), ((-0.22, 0.25, 1.48), 0.010)],
        [((0.00, 0.11, 1.42), 0.072), ((0.00, 0.22, 1.38), 0.046), ((0.00, 0.29, 1.28), 0.012)],
    ]
    for idx, pts in enumerate(hair_spikes):
        lock = create_curve_tube(f"HairSpike_{idx}", pts, m_hair, resolution=10, bevel_res=2)
        bind_to_bone_preserve_world(lock, arm_obj, "Head")

    # --- TORSO, TUNIC, PELVIS, BELT (overlap cleanly so zero waist gap!) ---
    chest_mesh, _ = create_tapered_limb("ChestTunic", (0.0, 0.0, 0.98), (0.0, 0.0, 1.25), 0.130, 0.156, m_tunic, 12, 1)
    chest_mesh.scale = (1.18, 0.82, 1.0)
    bind_to_bone_preserve_world(chest_mesh, arm_obj, "Chest")

    waist_mesh, _ = create_tapered_limb("WaistTunic", (0.0, 0.0, 0.72), (0.0, 0.0, 1.06), 0.145, 0.130, m_tunic, 12, 1)
    waist_mesh.scale = (1.16, 0.84, 1.0)
    bind_to_bone_preserve_world(waist_mesh, arm_obj, "Spine")

    pelvis_mesh, _ = create_tapered_limb("PelvisMesh", (0.0, 0.0, 0.68), (0.0, 0.0, 0.88), 0.150, 0.140, m_pants, 12, 1)
    pelvis_mesh.scale = (1.15, 0.86, 1.0)
    bind_to_bone_preserve_world(pelvis_mesh, arm_obj, "Pelvis")

    belt, _ = create_tapered_limb("WaistBelt", (0.0, 0.0, 0.79), (0.0, 0.0, 0.87), 0.155, 0.153, m_belt, 12, 0)
    belt.scale = (1.17, 0.88, 1.0)
    bind_to_bone_preserve_world(belt, arm_obj, "Spine")

    clasp = create_curve_tube(
        "CloakClasp",
        [((-0.11, -0.10, 1.19), 0.015), ((0.0, -0.145, 1.17), 0.022), ((0.11, -0.10, 1.19), 0.015)],
        m_silver,
    )
    bind_to_bone_preserve_world(clasp, arm_obj, "Chest")

    hood_ring = create_curve_tube(
        "HoodCollar",
        [
            ((-0.12, -0.11, 1.18), 0.044),
            ((-0.19, 0.02, 1.24), 0.060),
            ((0.0, 0.18, 1.30), 0.078),
            ((0.19, 0.02, 1.24), 0.060),
            ((0.12, -0.11, 1.18), 0.044),
        ],
        m_cloak,
        resolution=14,
        bevel_res=4,
    )
    bind_to_bone_preserve_world(hood_ring, arm_obj, "Chest")

    # Coat split tails (bridged seamlessly up into waist)
    for side, sx in (("L", 0.115), ("R", -0.115)):
        flap, _ = create_tapered_limb(f"CoatFlap_{side}", (sx * 1.15, 0.02, 0.48), (sx * 0.85, 0.0, 0.82), 0.115, 0.092, m_tunic, 8, 1)
        flap.scale = (1.0, 0.56, 1.0)
        bind_to_bone_preserve_world(flap, arm_obj, f"Coat.{side}")

        trim, _ = create_tapered_limb(f"CoatTrim_{side}", (sx * 1.17, -0.02, 0.475), (sx * 0.88, -0.03, 0.81), 0.016, 0.014, m_cloak_trim, 6, 0)
        bind_to_bone_preserve_world(trim, arm_obj, f"Coat.{side}")

    # --- CONTINUOUS ARMATURE-SKINNED FLOWING CLOAK ---
    build_continuous_cloak_mesh(arm_obj, m_cloak, m_cloak_trim)

    # --- ARMS & HANDS (with smooth sphere joint caps so limbs never detach) ---
    ua_l, ua_l_caps = create_tapered_limb("UpperArmMesh.L", (0.19, 0.0, 1.18), (0.28, -0.10, 0.98), 0.056, 0.048, m_tunic, 10, 1, add_caps=True)
    for o in [ua_l] + ua_l_caps:
        bind_to_bone_preserve_world(o, arm_obj, "UpperArm.L")

    fa_l, fa_l_caps = create_tapered_limb("ForearmMesh.L", (0.28, -0.10, 0.98), (0.31, -0.28, 0.90), 0.054, 0.045, m_tunic, 10, 1, add_caps=True)
    for o in [fa_l] + fa_l_caps:
        bind_to_bone_preserve_world(o, arm_obj, "Forearm.L")

    cuff_l, _ = create_tapered_limb("Cuff.L", (0.30, -0.22, 0.93), (0.31, -0.28, 0.90), 0.058, 0.056, m_cloak_trim, 10, 0)
    bind_to_bone_preserve_world(cuff_l, arm_obj, "Forearm.L")

    bpy.ops.mesh.primitive_uv_sphere_add(segments=10, ring_count=8, radius=0.046, location=(0.31, -0.31, 0.90))
    hl = bpy.context.active_object
    hl.name = "HandMesh.L"
    hl.data.materials.append(m_skin)
    bind_to_bone_preserve_world(hl, arm_obj, "Hand.L")

    ua_r, ua_r_caps = create_tapered_limb("UpperArmMesh.R", (-0.19, 0.0, 1.18), (-0.24, -0.10, 0.99), 0.056, 0.048, m_tunic, 10, 1, add_caps=True)
    for o in [ua_r] + ua_r_caps:
        bind_to_bone_preserve_world(o, arm_obj, "UpperArm.R")

    fa_r, fa_r_caps = create_tapered_limb("ForearmMesh.R", (-0.24, -0.10, 0.99), (-0.11, -0.23, 1.02), 0.054, 0.045, m_tunic, 10, 1, add_caps=True)
    for o in [fa_r] + fa_r_caps:
        bind_to_bone_preserve_world(o, arm_obj, "Forearm.R")

    cuff_r, _ = create_tapered_limb("Cuff.R", (-0.15, -0.19, 1.01), (-0.11, -0.23, 1.02), 0.058, 0.056, m_cloak_trim, 10, 0)
    bind_to_bone_preserve_world(cuff_r, arm_obj, "Forearm.R")

    bpy.ops.mesh.primitive_uv_sphere_add(segments=10, ring_count=8, radius=0.046, location=(-0.08, -0.25, 1.02))
    hr = bpy.context.active_object
    hr.name = "HandMesh.R"
    hr.data.materials.append(m_skin)
    bind_to_bone_preserve_world(hr, arm_obj, "Hand.R")

    # --- LEGS & BOOTS (continuous overlapping knee + ankle spheres!) ---
    for side, hip, knee, ankle, toe in (
        ("L", (0.10, -0.02, 0.74), (0.13, -0.10, 0.40), (0.14, -0.14, 0.08), (0.15, -0.28, 0.04)),
        ("R", (-0.10, 0.02, 0.74), (-0.13, 0.08, 0.40), (-0.14, 0.14, 0.08), (-0.15, -0.02, 0.04)),
    ):
        th, th_caps = create_tapered_limb(f"ThighMesh.{side}", knee, hip, 0.072, 0.086, m_pants, 10, 1, add_caps=True)
        for o in [th] + th_caps:
            bind_to_bone_preserve_world(o, arm_obj, f"Thigh.{side}")

        # Extended slightly upward over knee & ankle into boot sole so no gap appears!
        boot_shaft, boot_caps = create_tapered_limb(f"BootShaft.{side}", ankle, knee, 0.062, 0.076, m_boot, 10, 1, add_caps=True)
        for o in [boot_shaft] + boot_caps:
            bind_to_bone_preserve_world(o, arm_obj, f"Shin.{side}")

        boot_cuff, _ = create_tapered_limb(
            f"BootCuff.{side}",
            Vector(knee) - Vector((0, 0, 0.06)),
            Vector(knee) + Vector((0, 0, 0.025)),
            0.082,
            0.086,
            m_boot,
            10,
            0,
        )
        bind_to_bone_preserve_world(boot_cuff, arm_obj, f"Shin.{side}")

        foot_mesh, foot_caps = create_tapered_limb(f"BootFoot.{side}", ankle, toe, 0.064, 0.046, m_boot, 10, 1, add_caps=True)
        foot_mesh.scale = (1.0, 1.0, 0.85)
        for o in [foot_mesh] + foot_caps:
            bind_to_bone_preserve_world(o, arm_obj, f"Foot.{side}")

    # --- CRESCENT ARCANE STAFF (StaffBone) ---
    staff_base = (0.31, -0.30, 0.12)
    staff_neck = (0.31, -0.30, 1.48)
    shaft, _ = create_tapered_limb("StaffShaft", staff_base, staff_neck, 0.022, 0.026, m_wood, 10, 0)
    bind_to_bone_preserve_world(shaft, arm_obj, "StaffBone")

    ferrule, _ = create_tapered_limb("StaffCollar", (0.31, -0.30, 1.40), (0.31, -0.30, 1.50), 0.034, 0.044, m_silver, 10, 0)
    bind_to_bone_preserve_world(ferrule, arm_obj, "StaffBone")

    prong_l = create_curve_tube(
        "StaffProng.L",
        [
            ((0.31, -0.30, 1.48), 0.022),
            ((0.31, -0.41, 1.57), 0.020),
            ((0.31, -0.40, 1.69), 0.015),
            ((0.31, -0.34, 1.75), 0.005),
        ],
        m_silver,
    )
    bind_to_bone_preserve_world(prong_l, arm_obj, "StaffBone")

    prong_r = create_curve_tube(
        "StaffProng.R",
        [
            ((0.31, -0.30, 1.48), 0.022),
            ((0.31, -0.19, 1.57), 0.020),
            ((0.31, -0.20, 1.69), 0.015),
            ((0.31, -0.26, 1.75), 0.005),
        ],
        m_silver,
    )
    bind_to_bone_preserve_world(prong_r, arm_obj, "StaffBone")

    bpy.ops.mesh.primitive_uv_sphere_add(segments=14, ring_count=10, radius=0.060, location=(0.31, -0.30, 1.62))
    orb_obj = bpy.context.active_object
    orb_obj.name = "StaffArcaneOrb"
    orb_obj.data.materials.append(m_orb)
    set_smooth_and_subsurf(orb_obj, 1)
    bind_to_bone_preserve_world(orb_obj, arm_obj, "StaffBone")

    # --- SATURATED CYAN 3D SPELL VFX PROPS ---
    # 1. Chest Charge Magic Seal (frames 2..5)
    bpy.ops.mesh.primitive_torus_add(
        major_radius=0.17,
        minor_radius=0.018,
        major_segments=22,
        minor_segments=8,
        location=(-0.02, -0.32, 1.03),
        rotation=(math.radians(90.0), 0.0, 0.0),
    )
    charge_ring = bpy.context.active_object
    charge_ring.name = "VfxChargeRing"
    charge_ring.data.materials.append(m_vfx_cyan)

    # 2. Crescent Staff Tip Arcane Seal Ring (frames 5..9)
    bpy.ops.mesh.primitive_torus_add(
        major_radius=0.25,
        minor_radius=0.022,
        major_segments=24,
        minor_segments=8,
        location=(0.24, -1.04, 1.00),
        rotation=(math.radians(90.0), 0.0, 0.0),
    )
    cast_seal = bpy.context.active_object
    cast_seal.name = "VfxCastSeal"
    cast_seal.data.materials.append(m_vfx_cyan)

    # 3. Outer cyan bolt aura + bright inner lance core + 3 orbiting arcane shards
    bolt_outer, _ = create_tapered_limb("VfxArcaneBoltOuter", (0.24, -1.02, 1.00), (0.24, -1.58, 1.00), 0.11, 0.018, m_vfx_cyan, 10, 1)
    bolt_inner, _ = create_tapered_limb("VfxArcaneBoltCore", (0.24, -1.04, 1.00), (0.24, -1.52, 1.00), 0.055, 0.010, m_vfx_core, 8, 1)
    bolt_inner.parent = bolt_outer
    bolt_inner.matrix_parent_inverse = bolt_outer.matrix_world.inverted()

    shards = []
    for k in range(3):
        ang = k * (2.0 * math.pi / 3.0)
        sx = 0.24 + math.cos(ang) * 0.16
        sz = 1.00 + math.sin(ang) * 0.16
        sh, _ = create_tapered_limb(f"VfxShard_{k}", (sx, -1.00, sz), (sx, -1.24, sz), 0.032, 0.006, m_vfx_cyan, 6, 0)
        shards.append((sh, math.cos(ang) * 0.16, math.sin(ang) * 0.16))

    return {
        "orb": orb_obj,
        "charge_ring": charge_ring,
        "cast_seal": cast_seal,
        "bolt": bolt_outer,
        "shards": shards,
    }


def deg3(rx, ry, rz):
    return (math.radians(rx), math.radians(ry), math.radians(rz))


def animate_kalvin_attack_12f(arm_obj, vfx):
    scene = bpy.context.scene
    scene.frame_start = 1
    scene.frame_end = 12
    scene.render.fps = 12

    pb = arm_obj.pose.bones

    # Notice bone local X tilts forward (-Y) when NEGATIVE or POSITIVE depending on bone roll!
    # Let's check StaffBone: tail at +Z means world vector of local +Y is +Z, and +X points +X (Screen right-ish)
    # Wait: For UpperArm.L -> Forearm.L -> StaffBone, we carefully tested F3 vs F7 earlier:
    # - In F3 (windup/pull back): uaL=(14,24,28), faL=(-42,0,26), stf=(-20,0,0) rotated staff nearly HORIZONTAL pointing toward +Y/right!
    # - In F7 (earlier): uaL=(-72,-16,2), stf=(84,0,0) had NET angle ~ -10..+45 upward!
    # Wait: setting stf X to ~+128° at F6..F8 (combined with uaL=-48° + faL=-8°) gives a clean HORIZONTAL forward thrust straight at the enemy!
    keyframes = [
        # f, pel_loc, pel_rot, chest, head, shL, uaL, faL, stf, uaR, faR, thL, snL, ftL, thR, snR, ftR, c1, c2, c3, chg_s, seal_s, bolt_y, bolt_s, orb_s
        (1,  (0.0,  0.00,  0.00), (0, 0,  -6), (  4, 0,  -4), ( -4, 0, 10), (0,0, 0), (-12, 6, 10), (-16, 0,  8), (  14, 0, 0), (-10,-6,-10), (-26, 0,-18), ( -6, 0, 0), (10, 0, 0), ( 0,0,0), (  8, 0, 0), ( 6, 0, 0), ( 0,0,0), (10,0,0), (  8,0,0), (  8,0,0), 0.00, 0.00, -1.04, 0.00, 1.00),
        (2,  (0.0,  0.04, -0.02), (4, 0, -12), ( -5, 0,  -8), (  3, 0, 14), (0,0,-4), ( -2,12, 16), (-26, 0, 16), (  24, 0, 0), (-26,-12,  8), (-52, 0,-30), (-12, 0, 0), (18, 0, 0), (-4,0,0), ( 14, 0, 0), (10, 0, 0), ( 0,0,0), ( 6,0,0), (  4,0,0), (  6,0,0), 0.65, 0.00, -1.04, 0.00, 1.15),
        (3,  (0.0,  0.08, -0.09), (7, 0, -18), (-10, 0, -12), (  5, 0,  22), (0,0,-8), (  8,18, 22), (-36, 0, 22), (  38, 0, 0), (-38,-16, 14), (-66, 0,-40), (-20, 0, 0), (28, 0, 0), (-6,0,0), ( 20, 0, 0), (14, 0, 0), (-4,0,0), ( 2,0,0), ( -4,0,0), ( -4,0,0), 1.05, 0.00, -1.04, 0.00, 1.35),
        (4,  (0.0,  0.10, -0.12), (9, 0, -22), (-13, 0, -15), (  7, 0,  26), (0,0,-10),( 14,22, 26), (-40, 0, 24), (  46, 0, 0), (-42,-18, 16), (-72, 0,-44), (-24, 0, 0), (34, 0, 0), (-8,0,0), ( 24, 0, 0), (16, 0, 0), (-6,0,0), ( 0,0,0), ( -8,0,0), ( -8,0,0), 1.22, 0.00, -1.04, 0.00, 1.50),
        (5,  (0.0, -0.10, -0.07), (4, 0,   6), ( 10, 0,   8), ( -8, 0,  -6), (0,0, 8), (-28,-10, 0), (-18, 0, -6), (  96, 0, 0), (-12, 10,-14), (-32, 0,-12), (-36, 0, 0), (42, 0, 0), (-6,0,0), ( 30, 0, 0), (12, 0, 0), (-6,0,0), (26,0,0), ( 18,0,0), ( 12,0,0), 0.40, 0.60, -1.04, 0.35, 1.60),
        (6,  (0.0, -0.20, -0.10), (7, 0,  14), ( 18, 0,  12), (-14, 0, -18), (0,0,12), (-46,-14,-4), ( -8, 0,-10), ( 124, 0, 0), (  4, 14,-22), (-18, 0, -6), (-48, 0, 0), (54, 0, 0), (-6,0,0), ( 38, 0, 0), (10, 0, 0), (-8,0,0), (36,0,0), ( 26,0,0), ( 20,0,0), 0.00, 1.15, -1.06, 0.90, 1.75),
        (7,  (0.0, -0.22, -0.11), (8, 0,  16), ( 20, 0,  14), (-16, 0, -20), (0,0,14), (-52,-16,-6), ( -6, 0,-12), ( 132, 0, 0), (  8, 16,-24), (-14, 0, -4), (-52, 0, 0), (58, 0, 0), (-6,0,0), ( 42, 0, 0), (10, 0, 0), (-8,0,0), (40,0,0), ( 34,0,0), ( 28,0,0), 0.00, 1.35, -1.24, 1.20, 1.85),
        (8,  (0.0, -0.21, -0.10), (7, 0,  14), ( 18, 0,  12), (-14, 0, -18), (0,0,12), (-50,-14,-4), ( -8, 0,-10), ( 128, 0, 0), (  6, 14,-22), (-16, 0, -6), (-50, 0, 0), (56, 0, 0), (-6,0,0), ( 40, 0, 0), (10, 0, 0), (-8,0,0), (38,0,0), ( 38,0,0), ( 34,0,0), 0.00, 1.05, -1.50, 1.10, 1.50),
        (9,  (0.0, -0.15, -0.07), (5, 0,   8), ( 14, 0,   8), (-10, 0, -10), (0,0, 8), (-38,-10, 2), (-12, 0, -4), ( 104, 0, 0), (  0,  8,-16), (-20, 0,-10), (-38, 0, 0), (42, 0, 0), (-4,0,0), ( 32, 0, 0), (10, 0, 0), (-4,0,0), (30,0,0), ( 32,0,0), ( 30,0,0), 0.00, 0.50, -1.72, 0.55, 1.25),
        (10, (0.0, -0.08, -0.03), (3, 0,   2), (  9, 0,   2), ( -7, 0, -2), (0,0, 4), (-26, 0,  8), (-14, 0,  4), (  68, 0, 0), ( -4,  2,-14), (-24, 0,-14), (-24, 0, 0), (28, 0, 0), (-2,0,0), ( 22, 0, 0), ( 8, 0, 0), (-2,0,0), (22,0,0), ( 24,0,0), ( 26,0,0), 0.00, 0.00, -2.05, 0.00, 1.10),
        (11, (0.0, -0.03, -0.01), (1, 0,  -3), (  5, 0,  -2), ( -5, 0,  6), (0,0, 2), (-16, 4, 10), (-16, 0,  6), (  36, 0, 0), ( -8,-4,-12), (-25, 0,-16), (-12, 0, 0), (16, 0, 0), ( 0,0,0), ( 14, 0, 0), ( 7, 0, 0), ( 0,0,0), (14,0,0), ( 14,0,0), ( 16,0,0), 0.00, 0.00, -2.05, 0.00, 1.04),
        (12, (0.0,  0.00,  0.00), (0, 0,  -6), (  4, 0,  -4), ( -4, 0, 10), (0,0, 0), (-12, 6, 10), (-16, 0,  8), (  14, 0, 0), (-10,-6,-10), (-26, 0,-18), ( -6, 0, 0), (10, 0, 0), ( 0,0,0), (  8, 0, 0), ( 6, 0, 0), ( 0,0,0), (10,0,0), (  8,0,0), (  8,0,0), 0.00, 0.00, -2.05, 0.00, 1.00),
    ]

    for row in keyframes:
        (
            f,
            pel_loc, pel_rot, che_rot, hea_rot,
            sh_l, ua_l, fa_l, stf,
            ua_r, fa_r,
            th_l, sn_l, ft_l,
            th_r, sn_r, ft_r,
            c1, c2, c3,
            chg_s, seal_s, bolt_y, bolt_s, orb_s,
        ) = row

        scene.frame_set(f)

        pb["Pelvis"].location = pel_loc
        pb["Pelvis"].rotation_euler = deg3(*pel_rot)
        pb["Chest"].rotation_euler = deg3(*che_rot)
        pb["Head"].rotation_euler = deg3(*hea_rot)

        pb["Shoulder.L"].rotation_euler = deg3(*sh_l)
        pb["UpperArm.L"].rotation_euler = deg3(*ua_l)
        pb["Forearm.L"].rotation_euler = deg3(*fa_l)
        pb["StaffBone"].rotation_euler = deg3(*stf)

        pb["UpperArm.R"].rotation_euler = deg3(*ua_r)
        pb["Forearm.R"].rotation_euler = deg3(*fa_r)

        pb["Thigh.L"].rotation_euler = deg3(*th_l)
        pb["Shin.L"].rotation_euler = deg3(*sn_l)
        pb["Foot.L"].rotation_euler = deg3(*ft_l)
        pb["Thigh.R"].rotation_euler = deg3(*th_r)
        pb["Shin.R"].rotation_euler = deg3(*sn_r)
        pb["Foot.R"].rotation_euler = deg3(*ft_r)

        pb["Cape.01"].rotation_euler = deg3(*c1)
        pb["Cape.02"].rotation_euler = deg3(*c2)
        pb["Cape.03"].rotation_euler = deg3(*c3)

        pb["Coat.L"].rotation_euler = deg3(th_l[0] * 0.40, 0, 8)
        pb["Coat.R"].rotation_euler = deg3(th_r[0] * 0.40, 0, -8)

        for bname in (
            "Pelvis", "Chest", "Head",
            "Shoulder.L", "UpperArm.L", "Forearm.L", "StaffBone",
            "UpperArm.R", "Forearm.R",
            "Thigh.L", "Shin.L", "Foot.L", "Thigh.R", "Shin.R", "Foot.R",
            "Cape.01", "Cape.02", "Cape.03", "Coat.L", "Coat.R",
        ):
            if bname == "Pelvis":
                pb[bname].keyframe_insert(data_path="location", frame=f)
            pb[bname].keyframe_insert(data_path="rotation_euler", frame=f)

        vfx["orb"].scale = (orb_s, orb_s, orb_s)
        vfx["orb"].keyframe_insert(data_path="scale", frame=f)

        cr = vfx["charge_ring"]
        cr.scale = (chg_s, chg_s, chg_s)
        cr.rotation_euler = (math.radians(90.0), math.radians(f * 32.0), 0.0)
        cr.keyframe_insert(data_path="scale", frame=f)
        cr.keyframe_insert(data_path="rotation_euler", frame=f)

        cs = vfx["cast_seal"]
        cs.scale = (seal_s, seal_s, seal_s)
        cs.rotation_euler = (math.radians(90.0), math.radians(-f * 28.0), 0.0)
        cs.keyframe_insert(data_path="scale", frame=f)
        cs.keyframe_insert(data_path="rotation_euler", frame=f)

        bt = vfx["bolt"]
        bt.location = (0.24, bolt_y, 1.00)
        bt.scale = (bolt_s, bolt_s, bolt_s)
        bt.keyframe_insert(data_path="location", frame=f)
        bt.keyframe_insert(data_path="scale", frame=f)

        for idx, (sh, ox, oz) in enumerate(vfx["shards"]):
            spin = f * 0.65 + idx * 2.094
            rx = ox * math.cos(spin) - oz * math.sin(spin)
            rz = ox * math.sin(spin) + oz * math.cos(spin)
            sh.location = (0.24 + rx * bolt_s, bolt_y + 0.08, 1.00 + rz * bolt_s)
            sh.scale = (bolt_s, bolt_s, bolt_s)
            sh.keyframe_insert(data_path="location", frame=f)
            sh.keyframe_insert(data_path="scale", frame=f)


def setup_scene_camera_and_lighting(width, height, samples):
    scene = bpy.context.scene

    key = bpy.data.lights.new("KalvinKeySun", type="SUN")
    key.energy = 3.6
    key.color = (1.0, 0.94, 0.84)
    key_obj = bpy.data.objects.new("KalvinKeySun", key)
    bpy.context.collection.objects.link(key_obj)
    key_obj.rotation_euler = (math.radians(44.0), math.radians(-22.0), math.radians(-42.0))

    fill = bpy.data.lights.new("KalvinCoolFill", type="SUN")
    fill.energy = 1.65
    fill.color = (0.64, 0.82, 1.00)
    fill_obj = bpy.data.objects.new("KalvinCoolFill", fill)
    bpy.context.collection.objects.link(fill_obj)
    fill_obj.rotation_euler = (math.radians(52.0), math.radians(28.0), math.radians(140.0))

    rim = bpy.data.lights.new("KalvinRim", type="SUN")
    rim.energy = 1.25
    rim.color = (0.50, 0.88, 1.00)
    rim_obj = bpy.data.objects.new("KalvinRim", rim)
    bpy.context.collection.objects.link(rim_obj)
    rim_obj.rotation_euler = (math.radians(32.0), math.radians(10.0), math.radians(70.0))

    world = scene.world or bpy.data.worlds.new("KalvinWorld")
    scene.world = world
    if world.use_nodes and world.node_tree:
        bg = world.node_tree.nodes.get("Background")
        if bg:
            bg.inputs[0].default_value = (0.34, 0.42, 0.56, 1.0)
            bg.inputs[1].default_value = 0.85

    cam_data = bpy.data.cameras.new("KalvinAttackOrthoCam")
    cam_data.type = "ORTHO"
    cam_data.ortho_scale = 3.28
    cam_obj = bpy.data.objects.new("KalvinAttackOrthoCam", cam_data)
    bpy.context.collection.objects.link(cam_obj)

    target = Vector((0.06, -0.34, 0.94))
    view_dir = Vector((-0.90, -0.40, 0.16)).normalized()
    cam_obj.location = target + view_dir * 7.5
    cam_obj.rotation_euler = (target - cam_obj.location).to_track_quat("-Z", "Y").to_euler()
    scene.camera = cam_obj

    scene.render.engine = "BLENDER_EEVEE"
    if hasattr(scene, "eevee") and hasattr(scene.eevee, "taa_render_samples"):
        scene.eevee.taa_render_samples = max(1, samples)
    scene.render.resolution_x = width
    scene.render.resolution_y = height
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


def main():
    args = parse_args()
    os.makedirs(args.out_dir, exist_ok=True)
    frames_dir = os.path.join(args.out_dir, "raw_frames")
    os.makedirs(frames_dir, exist_ok=True)

    clear_scene()
    arm_obj = build_kalvin_armature()
    vfx = build_kalvin_meshes(arm_obj)
    animate_kalvin_attack_12f(arm_obj, vfx)
    setup_scene_camera_and_lighting(args.width, args.height, args.samples)

    scene = bpy.context.scene
    scene.frame_set(1)
    blend_path = os.path.join(args.out_dir, "Kalvin_Attack_12f.blend")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)

    for f in range(1, 13):
        scene.frame_set(f)
        out_png = os.path.join(frames_dir, f"frame_{f:02d}.png")
        scene.render.filepath = out_png
        bpy.ops.render.render(write_still=True)

    print(f"KALVIN_BLENDER_DONE blend={blend_path} frames=12")


if __name__ == "__main__":
    main()
