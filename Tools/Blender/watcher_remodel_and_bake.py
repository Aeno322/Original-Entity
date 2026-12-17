"""
Watcher 3D Character Remodeling, LOD Generation & Unity URP PBR Baking Pipeline
Project: Original Entity (Unity URP Horror)
Blender Version: 5.3.1

Usage:
  /Applications/Blender.app/Contents/MacOS/Blender --background --python \
      /Users/arielcortes/Original-Entity/Tools/Blender/watcher_remodel_and_bake.py
"""

import os
import math
import bpy
import bmesh
import mathutils
import numpy as np


# ==============================================================================
# Paths & Constants
# ==============================================================================
PROJECT_ROOT = "/Users/arielcortes/Original-Entity"
SRC_DIR = os.path.join(PROJECT_ROOT, "Assets/RESOURCES/3D models/Personajes/Watcher")
SRC_OBJ = os.path.join(SRC_DIR, "Untitled.obj")
SRC_ALBEDO = os.path.join(SRC_DIR, "texture_pbr_20250901.png")
SRC_NORMAL = os.path.join(SRC_DIR, "texture_pbr_20250901_normal.png")

OUT_DIR = os.path.join(SRC_DIR, "Redesigned")
TEX_DIR = os.path.join(OUT_DIR, "Textures")
OUT_BLEND = os.path.join(OUT_DIR, "Watcher_Redesigned.blend")
OUT_FBX = os.path.join(OUT_DIR, "Watcher_BaseMesh.fbx")

OUT_ALBEDO = os.path.join(TEX_DIR, "T_Watcher_Albedo.png")
OUT_NORMAL = os.path.join(TEX_DIR, "T_Watcher_Normal.png")
OUT_MASKMAP = os.path.join(TEX_DIR, "T_Watcher_MaskMap.png")

PREVIEW_PATH = (
    "/Users/arielcortes/.gemini/antigravity/brain/"
    "113242e7-8f4c-499d-8189-7281a2998aaf/scratch/watcher_model_preview.png"
)

TARGET_HEIGHT = 2.65  # meters, exact
TEX_SIZE = 2048
MAT_NAME = "Mat_Watcher_Entity01"


# ==============================================================================
# Helper Functions
# ==============================================================================
def ensure_dirs():
    os.makedirs(OUT_DIR, exist_ok=True)
    os.makedirs(TEX_DIR, exist_ok=True)
    os.makedirs(os.path.dirname(PREVIEW_PATH), exist_ok=True)


def gauss3d(dx, dy, dz, rx, ry, rz):
    d2 = (dx / rx) ** 2 + (dy / ry) ** 2 + (dz / rz) ** 2
    return math.exp(-d2) if d2 < 9.0 else 0.0


def smoothstep(edge0, edge1, x):
    t = np.clip((x - edge0) / (edge1 - edge0 + 1e-8), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def normalize_to_target_height(obj, target_h=TARGET_HEIGHT):
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    verts = obj.data.vertices
    xs = [v.co.x for v in verts]
    ys = [v.co.y for v in verts]
    zs = [v.co.z for v in verts]

    zmin, zmax = min(zs), max(zs)
    cx = 0.5 * (min(xs) + max(xs))
    cy = 0.5 * (min(ys) + max(ys))
    scale = target_h / (zmax - zmin)

    for v in verts:
        v.co.x = (v.co.x - cx) * scale
        v.co.y = (v.co.y - cy) * scale
        v.co.z = (v.co.z - zmin) * scale
    obj.data.update()


def reclamp_height(obj, target_h=TARGET_HEIGHT):
    verts = obj.data.vertices
    zs = [v.co.z for v in verts]
    zmin, zmax = min(zs), max(zs)
    scale = target_h / (zmax - zmin)
    for v in verts:
        v.co.z = (v.co.z - zmin) * scale
    obj.data.update()


def set_smooth_shading(obj):
    me = obj.data
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    me.update()


def tri_count(obj):
    obj.data.calc_loop_triangles()
    return len(obj.data.loop_triangles)


# ==============================================================================
# Stage 2: High-Res Anatomical & Horror Sculpting
# ==============================================================================
def sculpt_highres(obj):
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bm.verts.ensure_lookup_table()
    bm.normal_update()

    # 1. Head: Deeply sunken hollow eyeless sockets, brow ridge, gaunt cheeks,
    #    mouthless recessed lower face
    for v in bm.verts:
        x, y, z = v.co.x, v.co.y, v.co.z

        # Only front half of head
        if z > 2.24 and y < -0.05:
            # Left & Right Eye Sockets (character facing -Y)
            # Socket centers around X=±0.050, Y=-0.145, Z=2.472
            for sx in (-0.050, 0.050):
                w_eye = gauss3d(x - sx, y + 0.145, z - 2.472, 0.030, 0.058, 0.027)
                if w_eye > 0.001:
                    # Push deeply inward (+Y) to create hollow eyeless sockets
                    v.co.y += 0.048 * w_eye
                    v.co.z -= 0.003 * w_eye

                # Subtle overhanging brow ridge above each socket
                w_brow = gauss3d(x - sx * 0.90, y + 0.148, z - 2.515, 0.038, 0.042, 0.016)
                if w_brow > 0.001:
                    v.co.y -= 0.008 * w_brow

                # Prominent skeletal cheekbones (zygomatic arch) below sockets
                w_zyg = gauss3d(x - sx * 1.38, y + 0.135, z - 2.422, 0.028, 0.042, 0.019)
                if w_zyg > 0.001:
                    v.co.y -= 0.008 * w_zyg
                    v.co.x += math.copysign(0.004 * w_zyg, sx)

                # Deeply hollowed gaunt cheeks below cheekbones
                w_cheek = gauss3d(x - sx * 0.92, y + 0.135, z - 2.362, 0.028, 0.048, 0.030)
                if w_cheek > 0.001:
                    v.co.y += 0.017 * w_cheek
                    v.co.x -= math.copysign(0.006 * w_cheek, sx)

            # Sunken mouthless lower face / philtrum vertical trough
            w_mouth = gauss3d(x, y + 0.155, z - 2.338, 0.028, 0.048, 0.032)
            if w_mouth > 0.001:
                v.co.y += 0.013 * w_mouth

            # Subtle pinched nasal bridge hollow between sockets
            w_nose = gauss3d(x, y + 0.168, z - 2.425, 0.018, 0.036, 0.024)
            if w_nose > 0.001:
                v.co.y += 0.009 * w_nose

        # 2. Elongated Sinewy Neck & Exposed Clavicle/Sternum Hollow
        if 1.84 < z < 2.27 and y < -0.02:
            # Central suprasternal & tracheal hollow
            w_throat = gauss3d(x, y + 0.085, z - 2.08, 0.020, 0.060, 0.125)
            if w_throat > 0.001:
                v.co.y += 0.012 * w_throat

            # Vertical sternocleidomastoid tendons on left & right of neck
            for sx in (-0.030, 0.030):
                w_tendon = gauss3d(x - sx, y + 0.075, z - 2.13, 0.012, 0.050, 0.115)
                if w_tendon > 0.001:
                    v.co.y -= 0.006 * w_tendon

            # Exposed hollow chest/sternum cavity
            w_chest = gauss3d(x, y + 0.105, z - 1.93, 0.042, 0.055, 0.065)
            if w_chest > 0.001:
                v.co.y += 0.009 * w_chest

        # 3. ID Badge crisp relief on left chest (+X when facing -Y)
        if 1.74 < z < 1.91 and 0.045 < x < 0.155 and y < -0.105:
            # Soft rectangular mask
            wx = max(0.0, 1.0 - max(0.0, abs(x - 0.100) - 0.038) / 0.018)
            wz = max(0.0, 1.0 - max(0.0, abs(z - 1.825) - 0.055) / 0.022)
            w_badge = wx * wz
            if w_badge > 0.0:
                v.co.y -= 0.0045 * w_badge

    # 4. Sharpen & taper the 10 fingertips into pointed claws
    # Find local Z-minima in the hand zones (|X| > 0.50, Z in [0.46, 0.86])
    hand_verts = [v for v in bm.verts if abs(v.co.x) > 0.50 and 0.45 < v.co.z < 0.86]
    tip_seeds = []
    for v in hand_verts:
        # Check if v is lower in Z than all its 2-ring neighbors
        is_min = True
        ring1 = [e.other_vert(v) for e in v.link_edges]
        for n1 in ring1:
            if n1.co.z < v.co.z - 0.0005:
                is_min = False
                break
            for e2 in n1.link_edges:
                n2 = e2.other_vert(n1)
                if n2.co.z < v.co.z - 0.001:
                    is_min = False
                    break
            if not is_min:
                break
        if is_min:
            tip_seeds.append(v.co.copy())

    # Deduplicate tip seeds closer than 2.8 cm (keep lowest Z)
    tip_seeds.sort(key=lambda p: p.z)
    claws = []
    for p in tip_seeds:
        if all((p - c).length > 0.028 for c in claws):
            claws.append(p)

    print(f"[Sculpt] Detected {len(claws)} fingertip claw seeds")
    for c in claws:
        for v in hand_verts:
            d = (v.co - c).length
            if d < 0.042:
                w = (1.0 - d / 0.042) ** 1.8
                # Pinch radially toward claw axis and extend downward into sharp tip
                v.co.x += (c.x - v.co.x) * 0.42 * w
                v.co.y += (c.y - v.co.y) * 0.42 * w
                v.co.z -= 0.016 * w

    # Light organic smoothing on head vertices to eliminate any low-poly faceting
    head_bm_verts = [v for v in bm.verts if v.co.z > 2.24]
    bmesh.ops.smooth_vert(
        bm, verts=head_bm_verts, factor=0.35, use_axis_x=True, use_axis_y=True, use_axis_z=True
    )

    bm.normal_update()
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()


# ==============================================================================
# Vertex Groups: Badge/Lanyard & Joint Density Protection
# ==============================================================================
def assign_vertex_groups(obj, include_joint_density=True):
    # 1. VG_BadgeLanyard (kept on all final LODs for watcher-animator)
    vg_badge = obj.vertex_groups.get("VG_BadgeLanyard")
    if vg_badge is None:
        vg_badge = obj.vertex_groups.new(name="VG_BadgeLanyard")

    # 2. Temporary VG_JointDensity for smart decimation
    vg_dense = None
    if include_joint_density:
        vg_dense = obj.vertex_groups.new(name="VG_JointDensity")

    for v in obj.data.vertices:
        x, y, z = v.co.x, v.co.y, v.co.z

        # Badge plate + lanyard strap on front of chest & neck collar
        in_badge = (0.032 < x < 0.168) and (1.725 < z < 1.935) and (y < -0.095)
        in_strap = (-0.115 < x < 0.135) and (1.895 < z < 2.095) and (y < -0.065)
        if in_badge:
            vg_badge.add([v.index], 1.0, "REPLACE")
        elif in_strap:
            # Smooth weight along lanyard strap
            w_s = 0.75 if x > -0.02 else 0.55
            vg_badge.add([v.index], w_s, "REPLACE")

        if vg_dense is not None:
            # High priority zones: head/face, neck, shoulders, elbows, wrists/hands,
            # knees, ankles/boots, badge
            w = 0.10
            if z > 2.24:  # Head & eye sockets
                w = max(w, 1.0)
            if 1.94 < z < 2.26:  # Elongated neck & collar
                w = max(w, 0.90)
            if 1.80 < z < 2.02 and abs(x) > 0.22:  # Shoulders
                w = max(w, 0.85)
            if 1.24 < z < 1.54 and abs(x) > 0.42:  # Elbows
                w = max(w, 0.80)
            if 0.45 < z < 1.04 and abs(x) > 0.48:  # Wrists & 5-clawed hands
                w = max(w, 1.0)
            if 0.62 < z < 0.88 and abs(x) < 0.42:  # Knees
                w = max(w, 0.82)
            if z < 0.24:  # Ankles & boots
                w = max(w, 0.65)
            if in_badge:
                w = max(w, 0.95)
            vg_dense.add([v.index], w, "REPLACE")


# ==============================================================================
# Stage 3: Multi-LOD Generation
# ==============================================================================
def make_lod_from(src_obj, name, target_tris, use_density_vg=True):
    dup = src_obj.copy()
    dup.data = src_obj.data.copy()
    dup.name = name
    dup.data.name = name + "_Mesh"
    bpy.context.collection.objects.link(dup)

    bpy.ops.object.select_all(action="DESELECT")
    dup.select_set(True)
    bpy.context.view_layer.objects.active = dup

    cur_tris = tri_count(dup)
    ratio = min(1.0, target_tris / max(1, cur_tris))

    mod = dup.modifiers.new(name="Decimate", type="DECIMATE")
    mod.decimate_type = "COLLAPSE"
    mod.ratio = ratio
    mod.delimit = set()
    if use_density_vg and "VG_JointDensity" in dup.vertex_groups:
        mod.vertex_group = "VG_JointDensity"
        mod.invert_vertex_group = True
        mod.vertex_group_factor = 0.85

    bpy.ops.object.modifier_apply(modifier=mod.name)

    # Remove temporary density vertex group if present
    if "VG_JointDensity" in dup.vertex_groups:
        dup.vertex_groups.remove(dup.vertex_groups["VG_JointDensity"])

    # Mesh cleanup: remove loose geometry, fix normals
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.delete_loose()
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.object.mode_set(mode="OBJECT")

    set_smooth_shading(dup)
    return dup


# ==============================================================================
# Stage 4: Cycles Baking (Normal, AO, Albedo, 3D Position) & URP PBR Synthesis
# ==============================================================================
def bake_maps_from_highres(high_obj, low_obj):
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.use_denoising = False

    # Prepare source material on high_obj with original 4K Albedo + Normal
    img_src_col = bpy.data.images.load(SRC_ALBEDO)
    img_src_nrm = bpy.data.images.load(SRC_NORMAL)
    img_src_nrm.colorspace_settings.name = "Non-Color"

    hi_mat = bpy.data.materials.new("HighRes_BakeSource")
    hi_mat.use_nodes = True
    nt = hi_mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    t_col = nt.nodes.new("ShaderNodeTexImage")
    t_col.image = img_src_col
    t_nrm = nt.nodes.new("ShaderNodeTexImage")
    t_nrm.image = img_src_nrm
    nrm_map = nt.nodes.new("ShaderNodeNormalMap")

    nt.links.new(t_col.outputs["Color"], bsdf.inputs["Base Color"])
    nt.links.new(t_nrm.outputs["Color"], nrm_map.inputs["Color"])
    nt.links.new(nrm_map.outputs["Normal"], bsdf.inputs["Normal"])

    high_obj.data.materials.clear()
    high_obj.data.materials.append(hi_mat)

    # Prepare target material on low_obj for baking
    lo_mat = bpy.data.materials.new("LowRes_BakeTarget")
    lo_mat.use_nodes = True
    lnt = lo_mat.node_tree
    lnt.nodes.clear()
    lout = lnt.nodes.new("ShaderNodeOutputMaterial")
    lbsdf = lnt.nodes.new("ShaderNodeBsdfPrincipled")
    lnt.links.new(lbsdf.outputs["BSDF"], lout.inputs["Surface"])
    bake_node = lnt.nodes.new("ShaderNodeTexImage")
    lnt.nodes.active = bake_node

    low_obj.data.materials.clear()
    low_obj.data.materials.append(lo_mat)

    def select_for_bake(selected_to_active=True):
        bpy.ops.object.select_all(action="DESELECT")
        if selected_to_active:
            high_obj.select_set(True)
        low_obj.select_set(True)
        bpy.context.view_layer.objects.active = low_obj

    # 1. Bake Tangent-Space Normal Map (OpenGL +Y)
    print("[Bake] 1/4 Baking Tangent-Space Normal Map (2048x2048)...")
    img_normal = bpy.data.images.new(
        "Bake_Normal", width=TEX_SIZE, height=TEX_SIZE, alpha=False, float_buffer=False
    )
    img_normal.colorspace_settings.name = "Non-Color"
    bake_node.image = img_normal
    select_for_bake(True)
    sc.cycles.samples = 8
    sc.render.bake.use_selected_to_active = True
    sc.render.bake.cage_extrusion = 0.04
    sc.render.bake.max_ray_distance = 0.08
    sc.render.bake.margin = 16
    sc.render.bake.normal_space = "TANGENT"
    sc.render.bake.normal_r = "POS_X"
    sc.render.bake.normal_g = "POS_Y"  # OpenGL for Unity URP
    sc.render.bake.normal_b = "POS_Z"
    bpy.ops.object.bake(type="NORMAL")
    img_normal.filepath_raw = OUT_NORMAL
    img_normal.file_format = "PNG"
    img_normal.save()

    # 2. Bake Ambient Occlusion (High -> Low)
    print("[Bake] 2/4 Baking Ambient Occlusion (2048x2048)...")
    img_ao = bpy.data.images.new(
        "Bake_AO", width=TEX_SIZE, height=TEX_SIZE, alpha=False, float_buffer=True
    )
    img_ao.colorspace_settings.name = "Non-Color"
    bake_node.image = img_ao
    select_for_bake(True)
    sc.cycles.samples = 24
    bpy.ops.object.bake(type="AO")

    # 3. Bake Diffuse Base Color (High -> Low)
    print("[Bake] 3/4 Baking Albedo Color (2048x2048)...")
    img_alb = bpy.data.images.new(
        "Bake_Albedo", width=TEX_SIZE, height=TEX_SIZE, alpha=False, float_buffer=True
    )
    bake_node.image = img_alb
    select_for_bake(True)
    sc.cycles.samples = 4
    sc.render.bake.use_pass_direct = False
    sc.render.bake.use_pass_indirect = False
    sc.render.bake.use_pass_color = True
    bpy.ops.object.bake(type="DIFFUSE")

    # 4. Bake 3D World Position Map via Emission shader on high_obj (encoded into [0,1])
    #    X in [-1, 1] -> (x+1)/2; Y in [-0.5, 0.5] -> (y+0.5); Z in [0, 3.0] -> z/3.0
    print("[Bake] 4/4 Baking 3D Position Map for surgical PBR grading...")
    pos_mat = bpy.data.materials.new("HighRes_PosEmit")
    pos_mat.use_nodes = True
    pnt = pos_mat.node_tree
    pnt.nodes.clear()
    pout = pnt.nodes.new("ShaderNodeOutputMaterial")
    pemit = pnt.nodes.new("ShaderNodeEmission")
    pgeom = pnt.nodes.new("ShaderNodeNewGeometry")
    psep = pnt.nodes.new("ShaderNodeSeparateXYZ")
    pcomb = pnt.nodes.new("ShaderNodeCombineColor")

    # X -> (x + 1.0) * 0.5
    mx_add = pnt.nodes.new("ShaderNodeMath"); mx_add.operation = "ADD"; mx_add.inputs[1].default_value = 1.0
    mx_mul = pnt.nodes.new("ShaderNodeMath"); mx_mul.operation = "MULTIPLY"; mx_mul.inputs[1].default_value = 0.5
    # Y -> y + 0.5
    my_add = pnt.nodes.new("ShaderNodeMath"); my_add.operation = "ADD"; my_add.inputs[1].default_value = 0.5
    # Z -> z / 3.0
    mz_div = pnt.nodes.new("ShaderNodeMath"); mz_div.operation = "DIVIDE"; mz_div.inputs[1].default_value = 3.0

    pnt.links.new(pgeom.outputs["Position"], psep.inputs["Vector"])
    pnt.links.new(psep.outputs["X"], mx_add.inputs[0])
    pnt.links.new(mx_add.outputs[0], mx_mul.inputs[0])
    pnt.links.new(mx_mul.outputs[0], pcomb.inputs["Red"])
    pnt.links.new(psep.outputs["Y"], my_add.inputs[0])
    pnt.links.new(my_add.outputs[0], pcomb.inputs["Green"])
    pnt.links.new(psep.outputs["Z"], mz_div.inputs[0])
    pnt.links.new(mz_div.outputs[0], pcomb.inputs["Blue"])
    pnt.links.new(pcomb.outputs["Color"], pemit.inputs["Color"])
    pnt.links.new(pemit.outputs["Emission"], pout.inputs["Surface"])

    high_obj.data.materials[0] = pos_mat

    img_pos = bpy.data.images.new(
        "Bake_Pos", width=TEX_SIZE, height=TEX_SIZE, alpha=False, float_buffer=True
    )
    img_pos.colorspace_settings.name = "Non-Color"
    bake_node.image = img_pos
    select_for_bake(True)
    sc.cycles.samples = 1
    bpy.ops.object.bake(type="EMIT")

    # Convert baked images to NumPy arrays (H, W, 4)
    def img_to_np(img):
        arr = np.empty(TEX_SIZE * TEX_SIZE * 4, dtype=np.float32)
        img.pixels.foreach_get(arr)
        return arr.reshape(TEX_SIZE, TEX_SIZE, 4)

    alb_lin = img_to_np(img_alb)[:, :, :3]
    ao_raw = img_to_np(img_ao)[:, :, 0]
    pos_enc = img_to_np(img_pos)[:, :, :3]

    # Decode world coordinates
    px = pos_enc[:, :, 0] * 2.0 - 1.0
    py = pos_enc[:, :, 1] - 0.5
    pz = pos_enc[:, :, 2] * 3.0

    # ==========================================================================
    # Art-Directed 3D-Aware Albedo & Unity URP MaskMap Synthesis
    # ==========================================================================
    print("[PBR] Synthesizing art-directed Albedo & URP MaskMap...")

    # Procedural multi-frequency deterministic grime/blood noise in 3D space
    n1 = np.sin(px * 31.7 + pz * 23.1) * np.cos(py * 29.3 - pz * 17.9)
    n2 = np.sin(px * 73.1 - py * 61.7 + pz * 53.3) * np.cos(pz * 89.1 + px * 41.3)
    n3 = np.sin(px * 157.0 + pz * 131.0) * np.sin(py * 149.0 - px * 113.0)
    noise = 0.5 + 0.25 * n1 + 0.16 * n2 + 0.09 * n3
    noise = np.clip(noise, 0.0, 1.0)

    # Convert linear albedo to sRGB for intuitive color grading, then write PNG
    # Note: Blender's float buffer for DIFFUSE bake is linear; PNG save converts
    # linear -> sRGB automatically when colorspace is sRGB!
    alb = np.clip(alb_lin.copy(), 0.0, 1.0)
    ao = np.clip(ao_raw, 0.0, 1.0)

    # Subtle horror AO cavity darkening (keeps detail rich under dim horror lighting)
    ao_cav = 0.42 + 0.58 * (ao ** 0.85)
    alb *= ao_cav[:, :, None]

    # --- Region Masks ---
    # 1. Hollow Eye Sockets (L & R)
    d2_eye_l = ((px + 0.050) / 0.032) ** 2 + ((py + 0.125) / 0.065) ** 2 + ((pz - 2.472) / 0.029) ** 2
    d2_eye_r = ((px - 0.050) / 0.032) ** 2 + ((py + 0.125) / 0.065) ** 2 + ((pz - 2.472) / 0.029) ** 2
    d2_eye = np.minimum(d2_eye_l, d2_eye_r)
    front_head = (pz > 2.24) & (py < -0.04)
    mask_eye_core = np.where(front_head, np.exp(-d2_eye * 1.15), 0.0)
    mask_eye_rim = np.where(front_head, np.exp(-d2_eye * 0.40) * (1.0 - mask_eye_core), 0.0)

    # Pale greyish-flesh cranium / forehead highlight (matches reference contrast)
    mask_skull_top = smoothstep(2.46, 2.58, pz) * (1.0 - mask_eye_core) * (1.0 - mask_eye_rim)

    # 2. Sunken cheeks & mouthless lower face shadow
    d2_chk_l = ((px + 0.046) / 0.030) ** 2 + ((py + 0.130) / 0.055) ** 2 + ((pz - 2.362) / 0.032) ** 2
    d2_chk_r = ((px - 0.046) / 0.030) ** 2 + ((py + 0.130) / 0.055) ** 2 + ((pz - 2.362) / 0.032) ** 2
    d2_mouth = (px / 0.030) ** 2 + ((py + 0.145) / 0.055) ** 2 + ((pz - 2.338) / 0.034) ** 2
    mask_face_hollow = np.where(
        front_head,
        np.clip(np.exp(-np.minimum(d2_chk_l, d2_chk_r)) * 0.7 + np.exp(-d2_mouth) * 0.85, 0.0, 1.0),
        0.0,
    )

    # 3. Neck & Exposed Chest Sinew
    mask_neck = smoothstep(1.88, 2.02, pz) * (1.0 - smoothstep(2.24, 2.32, pz))
    mask_chest_open = (
        np.exp(-((px / 0.065) ** 2 + ((pz - 1.94) / 0.095) ** 2))
        * smoothstep(-0.04, -0.10, py)
    )

    # 4. Dark Charcoal-Grey Pants (Z in [0.22, 1.24], |X| < 0.44)
    # Exclude skin showing through knee tears (skin is warmer/pinker: R > G > B and brighter)
    luma = 0.2126 * alb[:, :, 0] + 0.7152 * alb[:, :, 1] + 0.0722 * alb[:, :, 2]
    is_skin_tone = smoothstep(0.015, 0.055, alb[:, :, 0] - alb[:, :, 2]) * smoothstep(0.08, 0.16, luma)
    mask_pants_zone = (
        smoothstep(0.20, 0.28, pz)
        * (1.0 - smoothstep(1.20, 1.32, pz))
        * (1.0 - smoothstep(0.38, 0.46, np.abs(px)))
    )
    mask_pants = mask_pants_zone * (1.0 - 0.85 * is_skin_tone)

    # 5. Worn Dark Leather Boots (Z < 0.23)
    mask_boots = 1.0 - smoothstep(0.18, 0.24, pz)

    # 6. ID Badge & Lanyard
    mask_badge = (
        smoothstep(0.038, 0.052, px) * (1.0 - smoothstep(0.148, 0.162, px))
        * smoothstep(1.74, 1.76, pz) * (1.0 - smoothstep(1.90, 1.92, pz))
        * smoothstep(-0.09, -0.115, py)
    )
    mask_badge_clip = (
        smoothstep(0.075, 0.088, px) * (1.0 - smoothstep(0.115, 0.128, px))
        * smoothstep(1.895, 1.908, pz) * (1.0 - smoothstep(1.930, 1.942, pz))
        * smoothstep(-0.09, -0.115, py)
    )

    # 7. Shirt Zone (for khaki grime & dried bloodstains #591F20)
    mask_shirt = (
        smoothstep(1.22, 1.36, pz)
        * (1.0 - smoothstep(1.98, 2.08, pz))
        * (1.0 - smoothstep(0.30, 0.38, np.abs(px)))
        * (1.0 - mask_badge)
    )

    # 8. Dried Bloodstains (#591F20 in sRGB -> linear ≈ [0.099, 0.014, 0.015])
    blood_col = np.array([0.099, 0.014, 0.015], dtype=np.float32)
    # Blood clusters matching reference: right chest tear, mid placket, left shoulder tear,
    # lower jagged hem, neck crevices, and clawed fingertips
    b_rchest = np.exp(-(((px + 0.075) / 0.075) ** 2 + ((pz - 1.72) / 0.095) ** 2)) * smoothstep(-0.04, -0.11, py)
    b_placket = np.exp(-(((px + 0.01) / 0.065) ** 2 + ((pz - 1.50) / 0.14) ** 2)) * smoothstep(-0.04, -0.11, py)
    b_lshld = np.exp(-(((px - 0.18) / 0.095) ** 2 + ((pz - 1.88) / 0.095) ** 2)) * smoothstep(-0.02, -0.09, py)
    b_hem = np.exp(-(((pz - 1.32) / 0.075) ** 2)) * (1.0 - smoothstep(0.22, 0.30, np.abs(px))) * smoothstep(0.45, 0.75, noise)
    b_neck_crev = (mask_neck + mask_chest_open) * smoothstep(0.58, 0.25, ao) * 0.55
    b_claws = smoothstep(0.55, 0.65, np.abs(px)) * (1.0 - smoothstep(0.52, 0.68, pz)) * 0.65

    blood_raw = np.clip(
        (b_rchest * 0.85 + b_placket * 0.55 + b_lshld * 0.70 + b_hem * 0.55) * smoothstep(0.32, 0.70, noise)
        + b_neck_crev
        + b_claws,
        0.0,
        0.88,
    )

    # --- Apply Albedo Grading ---
    # Deepen pants to dark charcoal-grey
    pants_gray = luma[:, :, None] * np.array([0.42, 0.44, 0.46], dtype=np.float32)
    alb = alb * (1.0 - 0.72 * mask_pants[:, :, None]) + pants_gray * (0.72 * mask_pants[:, :, None])

    # Deepen boots to worn dark charcoal-brown leather
    boot_col = luma[:, :, None] * np.array([0.36, 0.32, 0.28], dtype=np.float32)
    alb = alb * (1.0 - 0.78 * mask_boots[:, :, None]) + boot_col * (0.78 * mask_boots[:, :, None])

    # Warm, grimy khaki dirt on shirt (slightly richer contrast than washed-out scan)
    shirt_grime = alb * np.array([0.92, 0.85, 0.72], dtype=np.float32) * (0.78 + 0.28 * noise[:, :, None])
    alb = alb * (1.0 - 0.55 * mask_shirt[:, :, None]) + shirt_grime * (0.55 * mask_shirt[:, :, None])

    # Apply dried bloodstains (#591F20)
    alb = alb * (1.0 - blood_raw[:, :, None]) + blood_col * blood_raw[:, :, None]

    # Pale bone-flesh cranium contrast matching reference skull
    skull_pale = np.clip(alb * np.array([1.22, 1.16, 1.12], dtype=np.float32) + 0.02, 0.0, 1.0)
    alb = alb * (1.0 - 0.65 * mask_skull_top[:, :, None]) + skull_pale * (0.65 * mask_skull_top[:, :, None])

    # Sunken cheeks & mouthless jaw shadow
    hollow_tint = np.array([0.055, 0.036, 0.035], dtype=np.float32)
    alb = alb * (1.0 - 0.55 * mask_face_hollow[:, :, None]) + hollow_tint * (0.55 * mask_face_hollow[:, :, None])

    # Bruised reddish-brown orbital rim
    rim_tint = np.array([0.070, 0.022, 0.022], dtype=np.float32)
    alb = alb * (1.0 - 0.78 * mask_eye_rim[:, :, None]) + rim_tint * (0.78 * mask_eye_rim[:, :, None])

    # Pitch-black hollow eyeless sockets
    eye_void = np.array([0.002, 0.001, 0.001], dtype=np.float32)
    alb = alb * (1.0 - np.clip(mask_eye_core * 1.25, 0.0, 1.0)[:, :, None]) + eye_void * np.clip(mask_eye_core * 1.25, 0.0, 1.0)[:, :, None]

    alb = np.clip(alb, 0.0, 1.0)

    # Save T_Watcher_Albedo.png (sRGB PNG)
    out_alb_img = bpy.data.images.new("Out_Albedo", width=TEX_SIZE, height=TEX_SIZE, alpha=False)
    rgba_alb = np.ones((TEX_SIZE, TEX_SIZE, 4), dtype=np.float32)
    rgba_alb[:, :, :3] = alb
    out_alb_img.pixels.foreach_set(rgba_alb.ravel())
    out_alb_img.filepath_raw = OUT_ALBEDO
    out_alb_img.file_format = "PNG"
    out_alb_img.save()

    # --- Synthesize Unity URP MaskMap (R=Metallic, G=AO, B=0, A=Smoothness) ---
    # R: Metallic = 0.0 everywhere, except 0.70 on metal badge clip
    met = np.clip(mask_badge_clip * 0.70, 0.0, 0.80)

    # G: Ambient Occlusion (force 0.0 deep inside eye sockets)
    ao_out = np.clip(ao * (1.0 - 0.95 * mask_eye_core), 0.0, 1.0)

    # B: Detail Mask = 0.0
    detail = np.zeros_like(met)

    # A: Smoothness (= 1.0 - Roughness)
    # Ultra-matte skin & cloth: Roughness 0.86-0.95 -> Smoothness 0.05-0.14
    smooth = 0.06 + 0.07 * ao * (0.65 + 0.35 * noise)
    # Dried bloodstains: subtle clotted sheen ~0.18
    smooth = np.maximum(smooth, blood_raw * 0.18)
    # Worn dark leather boots: subtle sheen ~0.25 (modulated by AO & wear)
    boot_smooth = (0.18 + 0.11 * ao) * mask_boots
    smooth = smooth * (1.0 - mask_boots) + boot_smooth
    # Laminated ID badge: subtle worn plastic ~0.24
    smooth = smooth * (1.0 - mask_badge) + (0.24 * mask_badge)
    # Metal clip: ~0.55
    smooth = smooth * (1.0 - mask_badge_clip) + (0.55 * mask_badge_clip)
    # Hollow eye sockets: ZERO specular shine (Smoothness = 0.0)
    smooth = smooth * (1.0 - np.clip(mask_eye_core * 1.2, 0.0, 1.0))
    smooth = np.clip(smooth, 0.0, 1.0)

    out_mask_img = bpy.data.images.new("Out_MaskMap", width=TEX_SIZE, height=TEX_SIZE, alpha=True)
    out_mask_img.colorspace_settings.name = "Non-Color"
    rgba_mask = np.stack([met, ao_out, detail, smooth], axis=-1).astype(np.float32)
    out_mask_img.pixels.foreach_set(rgba_mask.ravel())
    out_mask_img.filepath_raw = OUT_MASKMAP
    out_mask_img.file_format = "PNG"
    out_mask_img.save()

    print(
        f"[PBR] MaskMap stats | Metallic mean={met.mean():.4f} max={met.max():.3f} | "
        f"AO mean={ao_out.mean():.3f} | Smoothness mean={smooth.mean():.3f} "
        f"(boots max={smooth[mask_boots > 0.5].max() if np.any(mask_boots > 0.5) else 0:.3f}, "
        f"eyes min={smooth[mask_eye_core > 0.5].min() if np.any(mask_eye_core > 0.5) else 0:.3f})"
    )


# ==============================================================================
# Stage 5: Final Material, .blend, FBX Export & Verification Render
# ==============================================================================
def build_final_material():
    mat = bpy.data.materials.new(MAT_NAME)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    img_col = bpy.data.images.load(OUT_ALBEDO)
    img_nrm = bpy.data.images.load(OUT_NORMAL)
    img_nrm.colorspace_settings.name = "Non-Color"
    img_msk = bpy.data.images.load(OUT_MASKMAP)
    img_msk.colorspace_settings.name = "Non-Color"

    t_col = nt.nodes.new("ShaderNodeTexImage"); t_col.image = img_col
    t_nrm = nt.nodes.new("ShaderNodeTexImage"); t_nrm.image = img_nrm
    t_msk = nt.nodes.new("ShaderNodeTexImage"); t_msk.image = img_msk

    nrm_node = nt.nodes.new("ShaderNodeNormalMap")
    sep_msk = nt.nodes.new("ShaderNodeSeparateColor")
    inv_rgh = nt.nodes.new("ShaderNodeMath")
    inv_rgh.operation = "SUBTRACT"
    inv_rgh.inputs[0].default_value = 1.0  # Roughness = 1.0 - Smoothness(Alpha)

    # Connect Base Color (Albedo), Metallic (MaskMap.R), Roughness (1 - MaskMap.A), Normal
    nt.links.new(t_col.outputs["Color"], bsdf.inputs["Base Color"])
    nt.links.new(t_msk.outputs["Color"], sep_msk.inputs["Color"])
    nt.links.new(sep_msk.outputs["Red"], bsdf.inputs["Metallic"])
    nt.links.new(t_msk.outputs["Alpha"], inv_rgh.inputs[1])
    nt.links.new(inv_rgh.outputs[0], bsdf.inputs["Roughness"])
    nt.links.new(t_nrm.outputs["Color"], nrm_node.inputs["Color"])
    nt.links.new(nrm_node.outputs["Normal"], bsdf.inputs["Normal"])

    return mat


def render_verification_preview(lod0):
    print("[Preview] Rendering front + 3/4 + head/chest closeup...")
    # Temporary preview duplicates (not saved to .blend)
    d_34 = lod0.copy(); d_34.data = lod0.data
    bpy.context.collection.objects.link(d_34)
    d_34.location = (1.60, 0.0, 0.0)
    d_34.rotation_euler = (0.0, 0.0, math.radians(-35.0))

    d_head = lod0.copy(); d_head.data = lod0.data
    bpy.context.collection.objects.link(d_head)
    d_head.scale = (2.15, 2.15, 2.15)
    d_head.location = (3.35, 0.0, -3.25)
    d_head.rotation_euler = (0.0, 0.0, math.radians(14.0))

    # Camera framing full height (0.0m boots -> 2.65m crown) + closeup
    cam_data = bpy.data.cameras.new("PreviewCam")
    cam_data.lens = 48
    cam = bpy.data.objects.new("PreviewCam", cam_data)
    bpy.context.collection.objects.link(cam)
    cam.location = (1.65, -7.8, 1.32)
    cam.rotation_euler = (math.radians(90.0), 0.0, 0.0)
    bpy.context.scene.camera = cam

    # Moody horror lighting matching reference image
    world = bpy.data.worlds.new("PreviewWorld")
    bpy.context.scene.world = world
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.015, 0.015, 0.018, 1.0)
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.35

    def add_light(name, loc, rot_deg, energy, size, color=(1.0, 1.0, 1.0)):
        ld = bpy.data.lights.new(name, "AREA")
        ld.energy = energy
        ld.size = size
        ld.color = color
        lo = bpy.data.objects.new(name, ld)
        bpy.context.collection.objects.link(lo)
        lo.location = loc
        lo.rotation_euler = tuple(math.radians(a) for a in rot_deg)
        return lo

    # Top-front soft key light (sculpts hollow sockets & sinew)
    add_light("KeyLight", (1.2, -3.8, 3.8), (52, 0, -6), 480, 2.4, (1.0, 0.96, 0.92))
    # Subtle cool fill from left
    add_light("FillLight", (-2.2, -3.4, 1.6), (78, 0, -35), 120, 2.5, (0.78, 0.86, 1.0))
    # Crisp rim light behind
    add_light("RimLight", (2.2, 3.0, 3.0), (118, 0, 175), 340, 2.5, (0.88, 0.92, 1.0))

    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.samples = 32
    sc.cycles.use_denoising = True
    sc.render.resolution_x = 1600
    sc.render.resolution_y = 900
    sc.render.filepath = PREVIEW_PATH
    bpy.ops.render.render(write_still=True)


def print_rigging_landmarks(obj):
    vs = [v.co for v in obj.data.vertices]
    print("\n=== RIGGING LANDMARKS (Watcher_LOD0, meters, Blender Z-up, facing -Y) ===")
    print(f"Bounds X: [{min(v.x for v in vs):.4f}, {max(v.x for v in vs):.4f}]")
    print(f"Bounds Y: [{min(v.y for v in vs):.4f}, {max(v.y for v in vs):.4f}]")
    print(f"Bounds Z: [{min(v.z for v in vs):.4f}, {max(v.z for v in vs):.4f}]")

    def center_in(x0, x1, z0, z1):
        pts = [v for v in vs if x0 <= v.x <= x1 and z0 <= v.z <= z1]
        if not pts:
            return (0.0, 0.0, 0.5 * (z0 + z1))
        return (
            sum(p.x for p in pts) / len(pts),
            sum(p.y for p in pts) / len(pts),
            sum(p.z for p in pts) / len(pts),
        )

    landmarks = {
        "Pelvis": center_in(-0.22, 0.22, 1.18, 1.32),
        "Spine_Mid": center_in(-0.22, 0.22, 1.48, 1.62),
        "Chest": center_in(-0.25, 0.25, 1.76, 1.92),
        "Neck_Base": center_in(-0.10, 0.10, 1.97, 2.04),
        "Neck_Mid": center_in(-0.08, 0.08, 2.11, 2.17),
        "Neck_Top": center_in(-0.08, 0.08, 2.24, 2.30),
        "Head_Center": center_in(-0.12, 0.12, 2.40, 2.52),
        "Shoulder_L (+X)": center_in(0.24, 0.36, 1.88, 2.00),
        "Shoulder_R (-X)": center_in(-0.36, -0.24, 1.88, 2.00),
        "Elbow_L (+X)": center_in(0.42, 0.58, 1.34, 1.48),
        "Elbow_R (-X)": center_in(-0.58, -0.42, 1.34, 1.48),
        "Wrist_L (+X)": center_in(0.62, 0.78, 0.90, 1.02),
        "Wrist_R (-X)": center_in(-0.78, -0.62, 0.90, 1.02),
        "Knee_L (+X)": center_in(0.14, 0.36, 0.68, 0.80),
        "Knee_R (-X)": center_in(-0.36, -0.14, 0.68, 0.80),
        "Ankle_L (+X)": center_in(0.14, 0.32, 0.14, 0.22),
        "Ankle_R (-X)": center_in(-0.32, -0.14, 0.14, 0.22),
        "Badge_Center": center_in(0.04, 0.16, 1.74, 1.91),
    }
    for k, (x, y, z) in landmarks.items():
        print(f"  {k:16s}: ({x:+.3f}, {y:+.3f}, {z:+.3f})")


# ==============================================================================
# Main Pipeline
# ==============================================================================
def main():
    ensure_dirs()
    bpy.ops.wm.read_factory_settings(use_empty=True)

    # 1. Import & Normalize
    print("[1/5] Importing Untitled.obj and normalizing to 2.65m...")
    bpy.ops.wm.obj_import(filepath=SRC_OBJ)
    base_obj = [o for o in bpy.data.objects if o.type == "MESH"][0]
    base_obj.name = "Watcher_HighRes"
    normalize_to_target_height(base_obj, TARGET_HEIGHT)

    # 2. Subdivide + Sculpt High-Res
    print("[2/5] Subdividing & sculpting high-res horror anatomy...")
    bpy.context.view_layer.objects.active = base_obj
    base_obj.select_set(True)
    sub = base_obj.modifiers.new(name="Subsurf", type="SUBSURF")
    sub.levels = 1
    sub.render_levels = 1
    bpy.ops.object.modifier_apply(modifier=sub.name)

    sculpt_highres(base_obj)
    reclamp_height(base_obj, TARGET_HEIGHT)
    set_smooth_shading(base_obj)
    assign_vertex_groups(base_obj, include_joint_density=True)
    print(f"  Watcher_HighRes tris: {tri_count(base_obj)}")

    # 3. Create Multi-LOD Game Meshes
    print("[3/5] Generating LOD0 (~21k), LOD1 (~9.5k), LOD2 (~4k)...")
    lod0 = make_lod_from(base_obj, "Watcher_LOD0", 21000, use_density_vg=True)
    lod1 = make_lod_from(base_obj, "Watcher_LOD1", 9500, use_density_vg=False)
    lod2 = make_lod_from(base_obj, "Watcher_LOD2", 4000, use_density_vg=False)

    # Ensure exact 2.65m height & Z=0 floor on all LODs
    for lod in (lod0, lod1, lod2):
        reclamp_height(lod, TARGET_HEIGHT)
        print(
            f"  {lod.name}: verts={len(lod.data.vertices)}, "
            f"polys={len(lod.data.polygons)}, tris={tri_count(lod)}, "
            f"VG_BadgeLanyard={'VG_BadgeLanyard' in lod.vertex_groups}"
        )

    # 4. Bake 2048x2048 PBR Maps (High -> LOD0)
    # Hide LOD1/LOD2 from Cycles raytracing during bake so AO rays only see HighRes
    print("[4/5] Baking & synthesizing 2048x2048 Unity URP PBR textures...")
    lod1.hide_render = True
    lod2.hide_render = True
    bake_maps_from_highres(base_obj, lod0)
    lod1.hide_render = False
    lod2.hide_render = False

    # 5. Assign Final Material, Clean Scene, Save .blend, Export FBX, Render Preview
    print("[5/5] Finalizing material, saving .blend & exporting FBX...")
    final_mat = build_final_material()
    for lod in (lod0, lod1, lod2):
        lod.data.materials.clear()
        lod.data.materials.append(final_mat)

    # Remove Watcher_HighRes & unused datablocks before saving master .blend
    bpy.data.objects.remove(base_obj, do_unlink=True)
    for datablock_col in (bpy.data.meshes, bpy.data.materials, bpy.data.images):
        for db in list(datablock_col):
            if db.users == 0:
                datablock_col.remove(db)

    # Ensure clean selection & active object
    bpy.ops.object.select_all(action="DESELECT")
    for lod in (lod0, lod1, lod2):
        lod.select_set(True)
    bpy.context.view_layer.objects.active = lod0

    # Save master .blend (clean, no cameras/lights)
    bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND)
    print(f"  Saved master .blend: {OUT_BLEND}")

    # Export Unity-ready BaseMesh FBX (LOD0 + LOD1 + LOD2)
    bpy.ops.export_scene.fbx(
        filepath=OUT_FBX,
        use_selection=True,
        object_types={"MESH"},
        apply_unit_scale=True,
        use_space_transform=True,
        axis_forward="-Z",
        axis_up="Y",
        mesh_smooth_type="FACE",
        use_tspace=True,
        path_mode="RELATIVE",
        embed_textures=False,
    )
    print(f"  Exported FBX: {OUT_FBX}")

    print_rigging_landmarks(lod0)

    # Render verification preview (only lod0 visible for clean comparison)
    lod1.hide_render = True
    lod2.hide_render = True
    render_verification_preview(lod0)
    print(f"  Saved preview render: {PREVIEW_PATH}")


if __name__ == "__main__":
    main()
