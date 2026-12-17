#!/usr/bin/env python3
"""
Watcher Rigging & 10-Clip Horror Animation Pipeline (Blender 5.3.1)
===================================================================
Inputs:
  - Assets/RESOURCES/3D models/Personajes/Watcher/Redesigned/Watcher_Redesigned.blend
Outputs:
  - Assets/RESOURCES/3D models/Personajes/Watcher/Redesigned/Watcher_Rigged.blend
  - Assets/RESOURCES/3D models/Personajes/Watcher/Redesigned/Watcher_Rigged.fbx
  - Assets/RESOURCES/Animations/WATCHER/Custom/Anim_Watcher_*.fbx (10 clips)
  - Visual verification contact sheet (optional --preview path)
"""

import math
import os
import sys
import bpy
from mathutils import Vector, Euler

# =============================================================================
# PATHS
# =============================================================================
PROJECT_ROOT = "/Users/arielcortes/Original-Entity"
REDESIGNED_DIR = os.path.join(
    PROJECT_ROOT, "Assets", "RESOURCES", "3D models", "Personajes", "Watcher", "Redesigned"
)
INPUT_BLEND = os.path.join(REDESIGNED_DIR, "Watcher_Redesigned.blend")
OUTPUT_BLEND = os.path.join(REDESIGNED_DIR, "Watcher_Rigged.blend")
OUTPUT_RIGGED_FBX = os.path.join(REDESIGNED_DIR, "Watcher_Rigged.fbx")
ANIM_OUT_DIR = os.path.join(
    PROJECT_ROOT, "Assets", "RESOURCES", "Animations", "WATCHER", "Custom"
)
PREVIEW_PATH = (
    "/Users/arielcortes/.gemini/antigravity/brain/"
    "113242e7-8f4c-499d-8189-7281a2998aaf/scratch/watcher_anim_poses_preview.png"
)

FPS = 30
LOD_NAMES = ["Watcher_LOD0", "Watcher_LOD1", "Watcher_LOD2"]

# =============================================================================
# HELPERS
# =============================================================================
def deg(a):
    return math.radians(a)


def clear_selection():
    bpy.ops.object.select_all(action='DESELECT')


def set_active(obj):
    clear_selection()
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj


def set_action_on_armature(arm_obj, action):
    """Blender 5.x Action + ActionSlot safe assignment."""
    if arm_obj.animation_data is None:
        arm_obj.animation_data_create()
    arm_obj.animation_data.action = action
    if hasattr(action, "slots") and len(action.slots) > 0:
        arm_obj.animation_data.action_slot = action.slots[0]


def reset_pose(arm_obj):
    for pb in arm_obj.pose.bones:
        pb.location = (0.0, 0.0, 0.0)
        pb.rotation_mode = 'XYZ'
        pb.rotation_euler = (0.0, 0.0, 0.0)
        pb.scale = (1.0, 1.0, 1.0)


def key_all_bones(arm_obj, frame):
    for pb in arm_obj.pose.bones:
        pb.keyframe_insert(data_path="rotation_euler", frame=frame)
        if pb.name in ("Root", "Pelvis"):
            pb.keyframe_insert(data_path="location", frame=frame)


def set_pose_rot(arm_obj, bone_name, rx_deg=0.0, ry_deg=0.0, rz_deg=0.0):
    pb = arm_obj.pose.bones.get(bone_name)
    if pb is not None:
        pb.rotation_euler = (deg(rx_deg), deg(ry_deg), deg(rz_deg))


def set_pelvis_world_offset(arm_obj, wx=0.0, wy_fwd=0.0, wz_up=0.0):
    """
    Set Pelvis bone location using intuitive world-space deltas:
      wx: +left / -right (world +X)
      wy_fwd: +forward (-Y world) / -backward (+Y world)
      wz_up: +up (+Z world) / -down (-Z world)
    """
    pb = arm_obj.pose.bones.get("Pelvis")
    if pb is None:
        return
    inv_rot = arm_obj.data.bones["Pelvis"].matrix_local.to_3x3().inverted()
    world_delta = Vector((wx, -wy_fwd, wz_up))
    pb.location = inv_rot @ world_delta


def auto_ground_pelvis(arm_obj, target_min_z=0.0):
    """
    Shift Pelvis vertically (world Z) so the lowest planted foot sole rests cleanly
    at target_min_z (~0.00m) with zero floating or floor clipping.
    """
    bpy.context.view_layer.update()
    mw = arm_obj.matrix_world
    foot_checks = [
        ("Foot_L", "tail", 0.045),
        ("Toe_L",  "tail", 0.020),
        ("Foot_R", "tail", 0.045),
        ("Toe_R",  "tail", 0.020),
    ]
    min_sole_z = 1e9
    for bname, end, sole_offset in foot_checks:
        pb = arm_obj.pose.bones[bname]
        pt = mw @ (pb.tail if end == "tail" else pb.head)
        sole_z = pt.z - sole_offset
        if sole_z < min_sole_z:
            min_sole_z = sole_z

    dz = target_min_z - min_sole_z
    pb_pelvis = arm_obj.pose.bones["Pelvis"]
    inv_rot = arm_obj.data.bones["Pelvis"].matrix_local.to_3x3().inverted()
    pb_pelvis.location = pb_pelvis.location + (inv_rot @ Vector((0.0, 0.0, dz)))


def set_fingers_curl(arm_obj, side, curl_deg, spread_deg=0.0, thumb_curl_deg=None):
    """Curl all 5 fingers on side ('L' or 'R'). Positive rx curls forward/inward."""
    if thumb_curl_deg is None:
        thumb_curl_deg = curl_deg * 0.65
    sign = 1.0 if side == "L" else -1.0
    # Thumb
    set_pose_rot(arm_obj, f"Thumb_01_{side}", thumb_curl_deg * 0.55, 0.0, -sign * (8.0 + spread_deg * 0.5))
    set_pose_rot(arm_obj, f"Thumb_02_{side}", thumb_curl_deg * 0.75, 0.0, 0.0)
    # Four long claw fingers with slight staggered offset for organic horror look
    specs = [
        ("Index", 0.92, -1.2),
        ("Middle", 1.05, -0.3),
        ("Ring", 1.12, 0.5),
        ("Pinky", 1.18, 1.3),
    ]
    for fname, mult, sp_mult in specs:
        c = curl_deg * mult
        set_pose_rot(arm_obj, f"{fname}_01_{side}", c * 0.60, 0.0, sign * spread_deg * sp_mult)
        set_pose_rot(arm_obj, f"{fname}_02_{side}", c * 0.85, 0.0, 0.0)


def smooth_action_fcurves(action):
    """Set smooth AUTO_CLAMPED Bezier handles on all fcurves (Blender 5.3 layered actions)."""
    if hasattr(action, "layers"):
        for layer in action.layers:
            for strip in layer.strips:
                for cb in strip.channelbags:
                    for fc in cb.fcurves:
                        for kp in fc.keyframe_points:
                            kp.interpolation = 'BEZIER'
                            kp.handle_left_type = 'AUTO_CLAMPED'
                            kp.handle_right_type = 'AUTO_CLAMPED'
                        fc.update()


# =============================================================================
# 1. BUILD CUSTOM GENERIC ARMATURE
# =============================================================================
def build_armature():
    arm_data = bpy.data.armatures.new("Armature_Watcher")
    arm_data.display_type = 'OCTAHEDRAL'
    arm_obj = bpy.data.objects.new("Armature_Watcher", arm_data)
    bpy.context.collection.objects.link(arm_obj)
    set_active(arm_obj)
    bpy.ops.object.mode_set(mode='EDIT')

    eb = arm_data.edit_bones

    def add_bone(name, head, tail, parent_name=None, connect=False,
                 roll_vec=(0.0, -1.0, 0.0), deform=True):
        b = eb.new(name)
        b.head = Vector(head)
        b.tail = Vector(tail)
        b.use_deform = deform
        if parent_name:
            b.parent = eb[parent_name]
            b.use_connect = connect
        b.align_roll(Vector(roll_vec))
        return b

    # Root (non-deform; Pelvis moves relative to Root)
    add_bone("Root", (0.0, 0.0, 0.0), (0.0, 0.0, 0.28),
             parent_name=None, roll_vec=(0.0, -1.0, 0.0), deform=False)

    # Torso & Spine Chain (exact landmarks from watcher-modeler)
    add_bone("Pelvis",   (-0.009, -0.019, 1.251), (0.000, -0.015, 1.404), "Root", False)
    add_bone("Spine_01", (0.000, -0.015, 1.404),  (0.008, -0.011, 1.557), "Pelvis", True)
    add_bone("Spine_02", (0.008, -0.011, 1.557),  (0.020, -0.018, 1.710), "Spine_01", True)
    add_bone("Chest",    (0.020, -0.018, 1.710),  (0.001,  0.035, 2.007), "Spine_02", True)

    # Elongated 3-Bone Neck + Head (for watcher-integrator procedural look-at!)
    add_bone("Neck_01",  (0.001,  0.035, 2.007),  (0.001,  0.040, 2.141), "Chest", True)
    add_bone("Neck_02",  (0.001,  0.040, 2.141),  (0.000,  0.010, 2.272), "Neck_01", True)
    add_bone("Neck_03",  (0.000,  0.010, 2.272),  (0.001, -0.026, 2.461), "Neck_02", True)
    add_bone("Head",     (0.001, -0.026, 2.461),  (0.001, -0.026, 2.650), "Neck_03", True)

    # Secondary Motion: A.R.C.H. ID Badge / Lanyard (child of Chest)
    # Disabled for ARMATURE_AUTO first, then bound cleanly from VG_BadgeLanyard
    add_bone("Badge_Lanyard", (0.098, -0.112, 1.835), (0.098, -0.118, 1.735),
             "Chest", False, roll_vec=(0.0, -1.0, 0.0), deform=False)

    # Arms & Fingers (L = +X, R = -X)
    arm_specs = [
        ("L",  1.0, (0.300, 0.093, 1.943), (0.496, 0.076, 1.417), (0.683, -0.054, 0.958)),
        ("R", -1.0, (-0.304, 0.100, 1.938), (-0.500, 0.079, 1.417), (-0.684, -0.050, 0.961)),
    ]
    for side, s, shoulder, elbow, wrist in arm_specs:
        clav_head = (s * 0.060, 0.020, 1.930)
        hand_tail = (s * 0.715, -0.075, 0.780)
        add_bone(f"Clavicle_{side}", clav_head, shoulder, "Chest", False, roll_vec=(0.0, -1.0, 0.0))
        add_bone(f"UpperArm_{side}", shoulder, elbow, f"Clavicle_{side}", True, roll_vec=(0.0, -1.0, 0.0))
        add_bone(f"LowerArm_{side}", elbow, wrist, f"UpperArm_{side}", True, roll_vec=(0.0, -1.0, 0.0))
        add_bone(f"Hand_{side}", wrist, hand_tail, f"LowerArm_{side}", True, roll_vec=(0.0, -1.0, 0.0))

        # 5 Finger chains matched to measured Watcher_LOD0 finger clusters
        # Thumb (medial + forward)
        add_bone(f"Thumb_01_{side}",  (s * 0.650, -0.105, 0.900), (s * 0.625, -0.145, 0.805), f"Hand_{side}", False)
        add_bone(f"Thumb_02_{side}",  (s * 0.625, -0.145, 0.805), (s * 0.610, -0.165, 0.720), f"Thumb_01_{side}", True)
        # Index (Y ~ -0.155, tip Z ~ 0.528)
        add_bone(f"Index_01_{side}",  (s * 0.700, -0.145, 0.780), (s * 0.704, -0.155, 0.655), f"Hand_{side}", False)
        add_bone(f"Index_02_{side}",  (s * 0.704, -0.155, 0.655), (s * 0.705, -0.160, 0.528), f"Index_01_{side}", True)
        # Middle (Y ~ -0.070, tip Z ~ 0.504)
        add_bone(f"Middle_01_{side}", (s * 0.730, -0.070, 0.780), (s * 0.738, -0.072, 0.640), f"Hand_{side}", False)
        add_bone(f"Middle_02_{side}", (s * 0.738, -0.072, 0.640), (s * 0.737, -0.070, 0.504), f"Middle_01_{side}", True)
        # Ring (Y ~ -0.010, tip Z ~ 0.566)
        add_bone(f"Ring_01_{side}",   (s * 0.720, -0.012, 0.780), (s * 0.720, -0.012, 0.670), f"Hand_{side}", False)
        add_bone(f"Ring_02_{side}",   (s * 0.720, -0.012, 0.670), (s * 0.715, -0.010, 0.566), f"Ring_01_{side}", True)
        # Pinky (Y ~ +0.035, tip Z ~ 0.637)
        add_bone(f"Pinky_01_{side}",  (s * 0.710,  0.030, 0.785), (s * 0.710,  0.034, 0.705), f"Hand_{side}", False)
        add_bone(f"Pinky_02_{side}",  (s * 0.710,  0.034, 0.705), (s * 0.709,  0.038, 0.637), f"Pinky_01_{side}", True)

    # Legs & Feet (exact landmarks from watcher-modeler)
    leg_specs = [
        ("L",  1.0, (0.165, -0.020, 1.240), (0.267, -0.114, 0.740), (0.211, 0.053, 0.179)),
        ("R", -1.0, (-0.165, -0.020, 1.240), (-0.262, -0.109, 0.740), (-0.210, 0.060, 0.180)),
    ]
    for side, s, hip, knee, ankle in leg_specs:
        ball = (s * 0.245, -0.135, 0.045)
        toe = (s * 0.255, -0.235, 0.020)
        add_bone(f"Thigh_{side}", hip, knee, "Pelvis", False, roll_vec=(0.0, -1.0, 0.0))
        add_bone(f"Calf_{side}", knee, ankle, f"Thigh_{side}", True, roll_vec=(0.0, -1.0, 0.0))
        add_bone(f"Foot_{side}", ankle, ball, f"Calf_{side}", True, roll_vec=(0.0, 0.0, 1.0))
        add_bone(f"Toe_{side}", ball, toe, f"Foot_{side}", True, roll_vec=(0.0, 0.0, 1.0))

    bpy.ops.object.mode_set(mode='OBJECT')
    for pb in arm_obj.pose.bones:
        pb.rotation_mode = 'XYZ'

    return arm_obj


# =============================================================================
# 2. SKIN ALL 3 LODs + CLEAN BADGE LANYARD TRANSFER + LIMIT 4 WEIGHTS
# =============================================================================
def skin_lods(arm_obj):
    deform_bones = [b.name for b in arm_obj.data.bones if b.use_deform]

    for lod_name in LOD_NAMES:
        mesh_obj = bpy.data.objects.get(lod_name)
        if mesh_obj is None:
            raise RuntimeError(f"Missing expected mesh object: {lod_name}")

        # Preserve VG_BadgeLanyard vertex indices before auto-weighting
        badge_verts = []
        if "VG_BadgeLanyard" in mesh_obj.vertex_groups:
            gi = mesh_obj.vertex_groups["VG_BadgeLanyard"].index
            for v in mesh_obj.data.vertices:
                for g in v.groups:
                    if g.group == gi and g.weight > 0.1:
                        badge_verts.append((v.index, v.co.z))
                        break

        # Remove any existing Armature modifiers
        for mod in list(mesh_obj.modifiers):
            if mod.type == 'ARMATURE':
                mesh_obj.modifiers.remove(mod)

        # Parent with Automatic Weights
        clear_selection()
        mesh_obj.select_set(True)
        arm_obj.select_set(True)
        bpy.context.view_layer.objects.active = arm_obj
        bpy.ops.object.parent_set(type='ARMATURE_AUTO')

        # Fallback check: assign any unweighted vertices to nearest deform bone
        arm_bones = arm_obj.data.bones
        bone_mids = {
            bn: (arm_bones[bn].head_local + arm_bones[bn].tail_local) * 0.5
            for bn in deform_bones
        }
        unweighted = 0
        for v in mesh_obj.data.vertices:
            total = sum(
                g.weight for g in v.groups
                if mesh_obj.vertex_groups[g.group].name in bone_mids
            )
            if total < 1e-4:
                unweighted += 1
                nearest = min(bone_mids.keys(), key=lambda bn: (v.co - bone_mids[bn]).length)
                vg = mesh_obj.vertex_groups.get(nearest) or mesh_obj.vertex_groups.new(name=nearest)
                vg.add([v.index], 1.0, 'REPLACE')
        if unweighted > 0:
            print(f"[{lod_name}] Assigned {unweighted} unweighted verts to nearest deform bone.")

        # Smooth weights gently across body
        set_active(mesh_obj)
        bpy.ops.object.mode_set(mode='WEIGHT_PAINT')
        bpy.ops.object.vertex_group_smooth(group_select_mode='ALL', factor=0.35, repeat=2)
        bpy.ops.object.mode_set(mode='OBJECT')

        # Transfer VG_BadgeLanyard cleanly to Badge_Lanyard (with Chest anchor on upper strap)
        vg_badge = mesh_obj.vertex_groups.get("Badge_Lanyard") or mesh_obj.vertex_groups.new(name="Badge_Lanyard")
        vg_chest = mesh_obj.vertex_groups.get("Chest") or mesh_obj.vertex_groups.new(name="Chest")
        other_vgs = [
            vg for vg in mesh_obj.vertex_groups
            if vg.name not in ("Badge_Lanyard", "Chest", "VG_BadgeLanyard")
        ]
        for vi, vz in badge_verts:
            for vg in other_vgs:
                vg.remove([vi])
            if vz <= 1.88:
                vg_badge.add([vi], 1.0, 'REPLACE')
                vg_chest.remove([vi])
            elif vz <= 1.98:
                t = (1.98 - vz) / 0.10
                vg_badge.add([vi], t, 'REPLACE')
                vg_chest.add([vi], 1.0 - t, 'REPLACE')
            else:
                vg_badge.remove([vi])
                vg_chest.add([vi], 1.0, 'REPLACE')

        # Remove source VG_BadgeLanyard so it doesn't interfere with limit_total/normalize
        if "VG_BadgeLanyard" in mesh_obj.vertex_groups:
            mesh_obj.vertex_groups.remove(mesh_obj.vertex_groups["VG_BadgeLanyard"])

        # Limit to 4 bones per vertex (Unity GPU skinning requirement) & normalize
        set_active(mesh_obj)
        bpy.ops.object.mode_set(mode='WEIGHT_PAINT')
        bpy.ops.object.vertex_group_limit_total(group_select_mode='ALL', limit=4)
        bpy.ops.object.vertex_group_normalize_all(group_select_mode='ALL', lock_active=False)
        bpy.ops.object.mode_set(mode='OBJECT')
        print(f"[{lod_name}] Skinned cleanly ({len(badge_verts)} badge/lanyard verts bound).")

    # Enable deform on Badge_Lanyard bone now that weights are cleanly assigned
    set_active(arm_obj)
    bpy.ops.object.mode_set(mode='EDIT')
    arm_obj.data.edit_bones["Badge_Lanyard"].use_deform = True
    bpy.ops.object.mode_set(mode='OBJECT')


# =============================================================================
# 3. PROCEDURAL HORROR ANIMATION GENERATORS (10 CUSTOM CLIPS)
# =============================================================================
def generate_clip(arm_obj, clip_name, n_frames, is_loop, pose_fn, sample_step=2):
    """
    Create a Blender Action for clip_name spanning frames [1 .. n_frames+1] for loops
    (so frame 1 == frame n_frames+1 for seamless Unity looping) or [1 .. n_frames]
    for one-shots.
    """
    action = bpy.data.actions.new(name=clip_name)
    action.use_fake_user = True
    set_action_on_armature(arm_obj, action)

    end_frame = n_frames + 1 if is_loop else n_frames
    frames = list(range(1, end_frame, sample_step))
    if frames[-1] != end_frame:
        frames.append(end_frame)

    for f in frames:
        if is_loop:
            phase = ((f - 1) % n_frames) / float(n_frames)
        else:
            phase = (f - 1) / float(max(1, n_frames - 1))
        reset_pose(arm_obj)
        pose_fn(arm_obj, phase)
        auto_ground_pelvis(arm_obj, target_min_z=0.0)
        key_all_bones(arm_obj, f)

    smooth_action_fcurves(action)
    return action, 1, end_frame


# --- 1. Anim_Watcher_Dormant (96f = 3.20s, Loop) ---
def pose_dormant(arm, p):
    w = 2.0 * math.pi * p
    breath = math.sin(w)
    slow2 = math.sin(2.0 * w)

    set_pelvis_world_offset(arm, 0.0, 0.0, 0.005 * breath)
    set_pose_rot(arm, "Pelvis", 1.5 + 0.6 * breath, 0.0, 0.8 * math.sin(w + 0.4))
    set_pose_rot(arm, "Spine_01", 2.0 + 1.2 * breath, 0.0, -0.6 * math.sin(w + 0.4))
    set_pose_rot(arm, "Spine_02", 2.0 + 1.4 * breath, 0.0, 0.0)
    set_pose_rot(arm, "Chest", 1.5 + 1.5 * breath, 0.0, 0.5 * math.cos(w))

    # Elongated neck & head: subtle eerie drift, towering ~2.63 m
    set_pose_rot(arm, "Neck_01", 1.5 - 0.8 * breath, 1.5 * math.sin(w), 1.5 * math.cos(w))
    set_pose_rot(arm, "Neck_02", 1.0 - 0.6 * breath, 2.0 * math.sin(w + 0.3), 1.2 * math.cos(w))
    set_pose_rot(arm, "Neck_03", -1.5, 1.5 * math.sin(w + 0.5), 1.5 * math.sin(w))
    set_pose_rot(arm, "Head", -2.0 - 1.0 * breath, 1.5 * math.cos(w), 2.5 * math.sin(w))

    # Long arms hanging naturally with faint twitching claws
    set_pose_rot(arm, "Clavicle_L", 0.0, 0.0, -1.5 * breath)
    set_pose_rot(arm, "Clavicle_R", 0.0, 0.0,  1.5 * breath)
    set_pose_rot(arm, "UpperArm_L", 2.0 + 1.5 * math.sin(w), 0.0, 4.0 - 1.2 * breath)
    set_pose_rot(arm, "UpperArm_R", 2.0 - 1.5 * math.sin(w), 0.0, -4.0 + 1.2 * breath)
    set_pose_rot(arm, "LowerArm_L", 10.0 + 2.5 * math.sin(w + 0.8), 0.0, 0.0)
    set_pose_rot(arm, "LowerArm_R", 11.0 + 2.5 * math.cos(w + 0.3), 0.0, 0.0)
    set_pose_rot(arm, "Hand_L", 4.0 + 3.0 * slow2, 0.0, 2.0)
    set_pose_rot(arm, "Hand_R", 5.0 - 3.0 * slow2, 0.0, -2.0)
    set_fingers_curl(arm, "L", 24.0 + 10.0 * math.sin(2.0 * w + 0.5), 2.0)
    set_fingers_curl(arm, "R", 26.0 + 10.0 * math.cos(3.0 * w), 2.0)

    # Legs planted solid
    set_pose_rot(arm, "Thigh_L", 2.0, 0.0, 0.0)
    set_pose_rot(arm, "Calf_L", -4.0, 0.0, 0.0)
    set_pose_rot(arm, "Foot_L", 2.0, 0.0, 0.0)
    set_pose_rot(arm, "Thigh_R", 2.0, 0.0, 0.0)
    set_pose_rot(arm, "Calf_R", -4.0, 0.0, 0.0)
    set_pose_rot(arm, "Foot_R", 2.0, 0.0, 0.0)

    # Badge lanyard subtle pendulum
    set_pose_rot(arm, "Badge_Lanyard", -3.0 - 1.5 * breath, 0.0, 2.5 * math.sin(w + 0.6))


# --- 2. Anim_Watcher_Idle_Observing (108f = 3.60s, Loop) ---
def pose_idle_observing(arm, p):
    w = 2.0 * math.pi * p
    breath = math.sin(w)
    # Periodic sharp twitch bump near p = 0.66
    twitch = math.exp(-((p - 0.66) / 0.035) ** 2) * math.sin(18.0 * w)

    # Unnaturally still towering torso (~2.62 m)
    set_pelvis_world_offset(arm, 0.0, 0.0, 0.004 * breath)
    set_pose_rot(arm, "Pelvis", 1.0, 0.0, 0.5 * math.sin(w))
    set_pose_rot(arm, "Spine_01", 2.5 + 0.6 * breath, 0.0, 0.0)
    set_pose_rot(arm, "Spine_02", 2.0 + 0.8 * breath, 0.0, 0.0)
    set_pose_rot(arm, "Chest", 1.5 + 0.8 * breath, 1.5 * math.sin(w), 0.0)

    # Predatory 22-deg cocked head tilt across 3-bone neck + sudden micro-twitch
    tilt = math.sin(w)
    set_pose_rot(arm, "Neck_01", 3.0,  2.5 * tilt,  5.0 * tilt + 3.0 * twitch)
    set_pose_rot(arm, "Neck_02", 2.0,  3.0 * tilt,  7.0 * tilt - 4.0 * twitch)
    set_pose_rot(arm, "Neck_03", -2.0, 3.0 * tilt,  8.0 * tilt + 5.0 * twitch)
    set_pose_rot(arm, "Head",    -4.0, 2.0 * tilt, 10.0 * tilt - 6.0 * twitch)

    # Tense poised arms, fingers slowly flexing/unflexing
    set_pose_rot(arm, "UpperArm_L", 6.0 + 2.0 * breath, 0.0,  2.0)
    set_pose_rot(arm, "UpperArm_R", 8.0 - 2.0 * breath, 0.0, -3.0)
    set_pose_rot(arm, "LowerArm_L", 16.0 + 3.0 * math.sin(w + 0.4), 0.0, 0.0)
    set_pose_rot(arm, "LowerArm_R", 18.0 + 3.0 * math.cos(w), 0.0, 0.0)
    set_pose_rot(arm, "Hand_L", 6.0, 0.0, 4.0 * math.sin(2.0 * w))
    set_pose_rot(arm, "Hand_R", 8.0, 0.0, -4.0 * math.cos(2.0 * w))
    set_fingers_curl(arm, "L", 32.0 + 14.0 * math.sin(w + 0.2), 4.0 + 2.0 * breath)
    set_fingers_curl(arm, "R", 35.0 + 14.0 * math.cos(w), 4.0 - 2.0 * breath)

    set_pose_rot(arm, "Thigh_L", 3.0, 0.0, 0.0)
    set_pose_rot(arm, "Calf_L", -6.0, 0.0, 0.0)
    set_pose_rot(arm, "Foot_L", 3.0, 0.0, 0.0)
    set_pose_rot(arm, "Thigh_R", 3.0, 0.0, 0.0)
    set_pose_rot(arm, "Calf_R", -6.0, 0.0, 0.0)
    set_pose_rot(arm, "Foot_R", 3.0, 0.0, 0.0)

    set_pose_rot(arm, "Badge_Lanyard", -3.0, 0.0, 3.0 * math.sin(w + 0.5) + 4.0 * twitch)


# --- 3. Anim_Watcher_Stalking_Walk (48f = 1.60s, Loop, Head <= 2.18m!) ---
def pose_stalking_walk(arm, p):
    w = 2.0 * math.pi * p
    # Slight asymmetric timing for unsettling limp
    s = math.sin(w)
    c = math.cos(w)
    bob = abs(math.sin(w))  # 2 bounces per cycle; low at p=0,0.5, high at p=0.25,0.75

    # Doorway clearance stoop: spine pitched forward, auto-grounded feet, head ~2.12-2.16m
    set_pelvis_world_offset(arm, 0.025 * s, 0.0, 0.0)
    set_pose_rot(arm, "Pelvis", 9.0, 6.0 * s, 4.0 * s)
    set_pose_rot(arm, "Spine_01", 16.5, -3.0 * s, -3.0 * s)
    set_pose_rot(arm, "Spine_02", 16.5, -4.0 * s, -2.0 * s)
    set_pose_rot(arm, "Chest",    14.5, -5.0 * s,  1.5 * c)

    # Neck stooped forward to stay under 2.18m, Head counter-tilted to stare at Daniel
    set_pose_rot(arm, "Neck_01", 16.5,  2.0 * s,  3.5 * s)
    set_pose_rot(arm, "Neck_02", 11.0,  2.0 * c,  4.0 * c)
    set_pose_rot(arm, "Neck_03", -18.0, 0.0,      3.0 * s)
    set_pose_rot(arm, "Head",    -37.0, -3.0 * s, 5.0 * math.sin(w + 0.6))

    # Long creepy dangling arms swinging opposite to legs
    set_pose_rot(arm, "Clavicle_L", 4.0, 0.0, -4.0 * s)
    set_pose_rot(arm, "Clavicle_R", 4.0, 0.0, -4.0 * s)
    set_pose_rot(arm, "UpperArm_L", -14.0 * s + 8.0,  0.0,  6.0)
    set_pose_rot(arm, "UpperArm_R",  14.0 * s + 10.0, 0.0, -6.0)
    set_pose_rot(arm, "LowerArm_L",  22.0 + 10.0 * max(0.0, -s), 0.0, 0.0)
    set_pose_rot(arm, "LowerArm_R",  24.0 + 10.0 * max(0.0,  s), 0.0, 0.0)
    set_pose_rot(arm, "Hand_L", 10.0 - 6.0 * s, 0.0, 3.0)
    set_pose_rot(arm, "Hand_R", 10.0 + 6.0 * s, 0.0, -3.0)
    set_fingers_curl(arm, "L", 34.0 + 8.0 * c, 3.0)
    set_fingers_curl(arm, "R", 38.0 - 8.0 * c, 3.0)

    # Legs: Left plants at p=0.25 (s=+1), Right plants at p=0.75 (s=-1)
    # Thigh flexion (+) swings forward; Calf (-) bends knee backward
    l_hip = 22.0 * s + 14.0
    l_knee = -26.0 - 24.0 * max(0.0, c)
    l_foot = -(l_hip + l_knee) * 0.55 - 6.0 * s

    r_hip = -22.0 * s + 14.0
    r_knee = -26.0 - 24.0 * max(0.0, -c)
    r_foot = -(r_hip + r_knee) * 0.55 + 6.0 * s

    set_pose_rot(arm, "Thigh_L", l_hip, 0.0, 0.0)
    set_pose_rot(arm, "Calf_L",  l_knee, 0.0, 0.0)
    set_pose_rot(arm, "Foot_L",  l_foot, 0.0, 0.0)
    set_pose_rot(arm, "Toe_L",   10.0 * max(0.0, -s), 0.0, 0.0)

    set_pose_rot(arm, "Thigh_R", r_hip, 0.0, 0.0)
    set_pose_rot(arm, "Calf_R",  r_knee, 0.0, 0.0)
    set_pose_rot(arm, "Foot_R",  r_foot, 0.0, 0.0)
    set_pose_rot(arm, "Toe_R",   10.0 * max(0.0,  s), 0.0, 0.0)

    # Badge swings forward under stooped chest
    set_pose_rot(arm, "Badge_Lanyard", -38.0 + 6.0 * bob, 0.0, 9.0 * s)


# --- 4. Anim_Watcher_Approaching_Creep (42f = 1.40s, Loop, Head <= 2.15m!) ---
def pose_approaching_creep(arm, p):
    w = 2.0 * math.pi * p
    s = math.sin(w)
    c = math.cos(w)
    bob = abs(s)

    # Deeper predatory hunch, arms reaching low/forward
    set_pelvis_world_offset(arm, 0.03 * s, 0.0, 0.0)
    set_pose_rot(arm, "Pelvis", 14.0, 8.0 * s, 5.0 * s)
    set_pose_rot(arm, "Spine_01", 18.0, -4.0 * s, -3.0 * s)
    set_pose_rot(arm, "Spine_02", 18.0, -5.0 * s, -2.0 * s)
    set_pose_rot(arm, "Chest",    16.0, -6.0 * s,  0.0)

    set_pose_rot(arm, "Neck_01", 16.0, 2.0 * s, 2.0 * c)
    set_pose_rot(arm, "Neck_02", 10.0, 0.0, 3.0 * s)
    set_pose_rot(arm, "Neck_03", -22.0, 0.0, 2.0 * c)
    set_pose_rot(arm, "Head",    -42.0, -2.0 * s, 4.0 * s)

    # Predatory forward-reaching claws
    set_pose_rot(arm, "Clavicle_L", 10.0, 0.0, -5.0)
    set_pose_rot(arm, "Clavicle_R", 10.0, 0.0,  5.0)
    set_pose_rot(arm, "UpperArm_L", 22.0 - 16.0 * s, 0.0,  4.0)
    set_pose_rot(arm, "UpperArm_R", 24.0 + 16.0 * s, 0.0, -4.0)
    set_pose_rot(arm, "LowerArm_L", 34.0 + 12.0 * max(0.0, -s), 0.0, 0.0)
    set_pose_rot(arm, "LowerArm_R", 36.0 + 12.0 * max(0.0,  s), 0.0, 0.0)
    set_pose_rot(arm, "Hand_L", -12.0, 0.0, 5.0)
    set_pose_rot(arm, "Hand_R", -12.0, 0.0, -5.0)
    set_fingers_curl(arm, "L", 48.0 + 8.0 * s, 6.0)
    set_fingers_curl(arm, "R", 48.0 - 8.0 * s, 6.0)

    # Deep stalking stride
    l_hip = 26.0 * s + 22.0
    l_knee = -36.0 - 26.0 * max(0.0, c)
    l_foot = -(l_hip + l_knee) * 0.55 - 5.0 * s

    r_hip = -26.0 * s + 22.0
    r_knee = -36.0 - 26.0 * max(0.0, -c)
    r_foot = -(r_hip + r_knee) * 0.55 + 5.0 * s

    set_pose_rot(arm, "Thigh_L", l_hip, 0.0, 0.0)
    set_pose_rot(arm, "Calf_L",  l_knee, 0.0, 0.0)
    set_pose_rot(arm, "Foot_L",  l_foot, 0.0, 0.0)
    set_pose_rot(arm, "Thigh_R", r_hip, 0.0, 0.0)
    set_pose_rot(arm, "Calf_R",  r_knee, 0.0, 0.0)
    set_pose_rot(arm, "Foot_R",  r_foot, 0.0, 0.0)

    set_pose_rot(arm, "Badge_Lanyard", -46.0 + 7.0 * bob, 0.0, 11.0 * s)


# --- 5. Anim_Watcher_Exposed_Freeze (36f = 1.20s, Loop) ---
def pose_exposed_freeze(arm, p):
    w = 2.0 * math.pi * p
    # Erratic high-frequency horror vibration
    vib1 = math.sin(6.0 * w) + 0.5 * math.cos(10.0 * w)
    vib2 = math.cos(8.0 * w) - 0.4 * math.sin(12.0 * w)

    # Rigid upright towering freeze (~2.60 m)
    set_pelvis_world_offset(arm, 0.004 * vib1, 0.0, 0.0)
    set_pose_rot(arm, "Pelvis", -1.0, 0.0, 0.5 * vib2)
    set_pose_rot(arm, "Spine_01", 0.0, 0.0, 0.8 * vib1)
    set_pose_rot(arm, "Spine_02", -1.0, 0.0, -0.8 * vib1)
    set_pose_rot(arm, "Chest", -2.0, 1.2 * vib2, 1.0 * vib1)

    # Violent unnatural head/neck jitter while staring dead ahead
    set_pose_rot(arm, "Neck_01", 2.0 + 2.0 * vib1, 3.0 * vib2, 4.0 * vib1)
    set_pose_rot(arm, "Neck_02", 1.0 - 2.5 * vib2, -4.0 * vib1, 6.0 * vib2)
    set_pose_rot(arm, "Neck_03", -2.0 + 3.0 * vib1, 5.0 * vib2, -7.0 * vib1)
    set_pose_rot(arm, "Head",    -3.0 - 2.0 * vib2, -5.0 * vib1, 14.0 + 8.0 * vib2)

    # Shoulders hiked up stiff, arms frozen half-raised with trembling claws
    set_pose_rot(arm, "Clavicle_L", -6.0, 0.0, -8.0 + 2.5 * vib1)
    set_pose_rot(arm, "Clavicle_R", -6.0, 0.0,  8.0 - 2.5 * vib2)
    set_pose_rot(arm, "UpperArm_L", 16.0 + 2.0 * vib1, 0.0, -10.0 + 2.0 * vib2)
    set_pose_rot(arm, "UpperArm_R", 18.0 - 2.0 * vib2, 0.0,  10.0 - 2.0 * vib1)
    set_pose_rot(arm, "LowerArm_L", 32.0 + 3.0 * vib2, 0.0, 0.0)
    set_pose_rot(arm, "LowerArm_R", 28.0 - 3.0 * vib1, 0.0, 0.0)
    set_pose_rot(arm, "Hand_L", -14.0 + 4.0 * vib1, 0.0, 6.0 * vib2)
    set_pose_rot(arm, "Hand_R", -14.0 - 4.0 * vib2, 0.0, -6.0 * vib1)
    set_fingers_curl(arm, "L", 58.0 + 8.0 * vib1, 8.0)
    set_fingers_curl(arm, "R", 60.0 + 8.0 * vib2, 8.0)

    set_pose_rot(arm, "Thigh_L", 4.0, 0.0, 0.0)
    set_pose_rot(arm, "Calf_L", -8.0, 0.0, 0.0)
    set_pose_rot(arm, "Foot_L", 4.0, 0.0, 0.0)
    set_pose_rot(arm, "Thigh_R", 4.0, 0.0, 0.0)
    set_pose_rot(arm, "Calf_R", -8.0, 0.0, 0.0)
    set_pose_rot(arm, "Foot_R", 4.0, 0.0, 0.0)

    set_pose_rot(arm, "Badge_Lanyard", -2.0 + 4.0 * vib1, 0.0, 7.0 * vib2)


# --- 6. Anim_Watcher_Aggressive_Telegraph (54f = 1.80s, Loop) ---
def pose_aggressive_telegraph(arm, p):
    w = 2.0 * math.pi * p
    pulse = math.sin(w)
    snap = math.sin(2.0 * w)

    # Rears up to FULL terrifying 2.65 m height!
    set_pelvis_world_offset(arm, 0.0, 0.0, 0.0)
    set_pose_rot(arm, "Pelvis", -3.0 + 1.5 * pulse, 0.0, 2.0 * math.sin(w))
    set_pose_rot(arm, "Spine_01", -3.0 + 2.0 * pulse, 0.0, 0.0)
    set_pose_rot(arm, "Spine_02", -4.0 + 2.5 * pulse, 0.0, 0.0)
    set_pose_rot(arm, "Chest",    -5.0 + 3.0 * pulse, 4.0 * math.sin(w), 0.0)

    # Neck arches then snaps head fiercely toward player
    set_pose_rot(arm, "Neck_01", 6.0 + 4.0 * pulse,  3.0 * snap, 3.0 * pulse)
    set_pose_rot(arm, "Neck_02", 6.0 + 3.0 * pulse, -4.0 * snap, -4.0 * pulse)
    set_pose_rot(arm, "Neck_03", -4.0,               5.0 * snap, 6.0 * pulse)
    set_pose_rot(arm, "Head",    -10.0 - 4.0 * pulse, -4.0 * snap, -8.0 * pulse)

    # Elongated arms splayed WIDE open in monstrous threat display
    set_pose_rot(arm, "Clavicle_L", -4.0, 0.0, -10.0 - 3.0 * pulse)
    set_pose_rot(arm, "Clavicle_R", -4.0, 0.0,  10.0 + 3.0 * pulse)
    set_pose_rot(arm, "UpperArm_L", 22.0 + 8.0 * pulse, 0.0, -38.0 - 8.0 * pulse)
    set_pose_rot(arm, "UpperArm_R", 22.0 + 8.0 * pulse, 0.0,  38.0 + 8.0 * pulse)
    set_pose_rot(arm, "LowerArm_L", 36.0 + 10.0 * snap, 0.0, 0.0)
    set_pose_rot(arm, "LowerArm_R", 36.0 - 10.0 * snap, 0.0, 0.0)
    set_pose_rot(arm, "Hand_L", -18.0 + 6.0 * pulse, 0.0, 10.0)
    set_pose_rot(arm, "Hand_R", -18.0 + 6.0 * pulse, 0.0, -10.0)
    set_fingers_curl(arm, "L", 42.0 + 16.0 * pulse, 12.0)
    set_fingers_curl(arm, "R", 42.0 + 16.0 * pulse, 12.0)

    # Wide rooted stance
    set_pose_rot(arm, "Thigh_L", 5.0, 0.0, -4.0)
    set_pose_rot(arm, "Calf_L", -8.0, 0.0, 0.0)
    set_pose_rot(arm, "Foot_L",  3.0, 0.0, 4.0)
    set_pose_rot(arm, "Thigh_R", 5.0, 0.0,  4.0)
    set_pose_rot(arm, "Calf_R", -8.0, 0.0, 0.0)
    set_pose_rot(arm, "Foot_R",  3.0, 0.0, -4.0)

    set_pose_rot(arm, "Badge_Lanyard", -8.0 - 6.0 * pulse, 0.0, 10.0 * snap)


# --- 7. Anim_Watcher_Chasing_Sprint (24f = 0.80s, Loop, Head <= 2.16m!) ---
def pose_chasing_sprint(arm, p):
    w = 2.0 * math.pi * p
    s = math.sin(w)
    c = math.cos(w)
    bob = abs(s)

    # Terrifying loping forward-pitched sprint clearing 2.22m doors (head ~2.12m)
    set_pelvis_world_offset(arm, 0.035 * s, 0.0, 0.0)
    set_pose_rot(arm, "Pelvis", 16.0, 12.0 * s, 6.0 * s)
    set_pose_rot(arm, "Spine_01", 18.0, -6.0 * s, -4.0 * s)
    set_pose_rot(arm, "Spine_02", 16.0, -8.0 * s, -3.0 * s)
    set_pose_rot(arm, "Chest",    16.0, -10.0 * s, 2.0 * c)

    # Neck craned forward, head locked onto prey
    set_pose_rot(arm, "Neck_01", 16.0,  4.0 * s, 3.0 * s)
    set_pose_rot(arm, "Neck_02", 10.0,  2.0 * s, -3.0 * s)
    set_pose_rot(arm, "Neck_03", -22.0, 0.0, 2.0 * c)
    set_pose_rot(arm, "Head",    -44.0, -4.0 * s, 4.0 * s)

    # Long arms pumping & clawing aggressively forward
    set_pose_rot(arm, "Clavicle_L", 12.0 - 6.0 * s, 0.0, -6.0)
    set_pose_rot(arm, "Clavicle_R", 12.0 + 6.0 * s, 0.0,  6.0)
    set_pose_rot(arm, "UpperArm_L", 28.0 - 42.0 * s, 0.0, -8.0)
    set_pose_rot(arm, "UpperArm_R", 28.0 + 42.0 * s, 0.0,  8.0)
    set_pose_rot(arm, "LowerArm_L", 44.0 + 22.0 * max(0.0, -s), 0.0, 0.0)
    set_pose_rot(arm, "LowerArm_R", 44.0 + 22.0 * max(0.0,  s), 0.0, 0.0)
    set_pose_rot(arm, "Hand_L", -15.0, 0.0, 6.0)
    set_pose_rot(arm, "Hand_R", -15.0, 0.0, -6.0)
    set_fingers_curl(arm, "L", 52.0, 10.0)
    set_fingers_curl(arm, "R", 52.0, 10.0)

    # Powerful loping legs; foot plants at p=0.25 (s=+1) and p=0.75 (s=-1)
    l_hip = 42.0 * s + 18.0
    l_knee = -28.0 - 46.0 * max(0.0, c)
    l_foot = -(l_hip + l_knee) * 0.45 - 10.0 * s

    r_hip = -42.0 * s + 18.0
    r_knee = -28.0 - 46.0 * max(0.0, -c)
    r_foot = -(r_hip + r_knee) * 0.45 + 10.0 * s

    set_pose_rot(arm, "Thigh_L", l_hip, 0.0, 0.0)
    set_pose_rot(arm, "Calf_L",  l_knee, 0.0, 0.0)
    set_pose_rot(arm, "Foot_L",  l_foot, 0.0, 0.0)
    set_pose_rot(arm, "Thigh_R", r_hip, 0.0, 0.0)
    set_pose_rot(arm, "Calf_R",  r_knee, 0.0, 0.0)
    set_pose_rot(arm, "Foot_R",  r_foot, 0.0, 0.0)

    # Lanyard whips back & sideways during sprint
    set_pose_rot(arm, "Badge_Lanyard", -52.0 + 10.0 * bob, 0.0, 18.0 * s)


# --- 8. Anim_Watcher_Searching_LookAround (72f = 2.40s, Loop) ---
def pose_searching_lookaround(arm, p):
    w = 2.0 * math.pi * p
    scan = math.sin(w)
    shift = math.sin(2.0 * w)

    # Prowling cautious crouch (~2.22 m) shifting weight while scanning corridors
    set_pelvis_world_offset(arm, 0.04 * scan, 0.0, 0.0)
    set_pose_rot(arm, "Pelvis", 8.0, 8.0 * scan, 3.0 * scan)
    set_pose_rot(arm, "Spine_01", 10.0, 6.0 * scan, -2.0 * scan)
    set_pose_rot(arm, "Spine_02", 10.0, 8.0 * scan, -2.0 * scan)
    set_pose_rot(arm, "Chest",    10.0, 10.0 * scan, 2.0 * math.cos(w))

    # Wide predatory left-right sweeping scan across 3-bone neck + head
    set_pose_rot(arm, "Neck_01", 10.0, 12.0 * scan,  4.0 * scan)
    set_pose_rot(arm, "Neck_02",  8.0, 14.0 * scan,  6.0 * scan)
    set_pose_rot(arm, "Neck_03", -10.0, 14.0 * scan, 5.0 * math.cos(w))
    set_pose_rot(arm, "Head",    -22.0, 12.0 * scan, 8.0 * scan)

    # Arms poised mid-low, subtly counter-balancing scan
    set_pose_rot(arm, "UpperArm_L", 14.0 - 6.0 * scan, 0.0, -6.0)
    set_pose_rot(arm, "UpperArm_R", 14.0 + 6.0 * scan, 0.0,  6.0)
    set_pose_rot(arm, "LowerArm_L", 28.0 + 6.0 * shift, 0.0, 0.0)
    set_pose_rot(arm, "LowerArm_R", 28.0 - 6.0 * shift, 0.0, 0.0)
    set_pose_rot(arm, "Hand_L", -6.0, 0.0, 4.0)
    set_pose_rot(arm, "Hand_R", -6.0, 0.0, -4.0)
    set_fingers_curl(arm, "L", 38.0 + 10.0 * math.sin(2.0 * w), 5.0)
    set_fingers_curl(arm, "R", 38.0 + 10.0 * math.cos(2.0 * w), 5.0)

    # Weight-shifting stance legs
    set_pose_rot(arm, "Thigh_L", 16.0 + 4.0 * scan, 0.0, -3.0)
    set_pose_rot(arm, "Calf_L", -30.0 - 6.0 * scan, 0.0, 0.0)
    set_pose_rot(arm, "Foot_L",  14.0 + 2.0 * scan, 0.0,  3.0)
    set_pose_rot(arm, "Thigh_R", 16.0 - 4.0 * scan, 0.0,  3.0)
    set_pose_rot(arm, "Calf_R", -30.0 + 6.0 * scan, 0.0, 0.0)
    set_pose_rot(arm, "Foot_R",  14.0 - 2.0 * scan, 0.0, -3.0)

    set_pose_rot(arm, "Badge_Lanyard", -28.0, 0.0, 12.0 * math.cos(w))


# --- 9. Anim_Watcher_Closet_Inspect (84f = 2.80s, Loop, Hunched ~1.85m!) ---
def pose_closet_inspect(arm, p):
    w = 2.0 * math.pi * p
    peer = math.sin(w)
    # Claw scrape pulses synced to OnWatcherClosetScrape at p=0.32 (Right) & p=0.75 (Left)
    r_scrape = math.exp(-((p - 0.32) / 0.11) ** 2)
    l_scrape = math.exp(-((p - 0.75) / 0.11) ** 2)
    # Drag downward motion during scrape
    r_drag = math.sin(math.pi * max(0.0, min(1.0, (p - 0.20) / 0.24))) if 0.20 <= p <= 0.44 else 0.0
    l_drag = math.sin(math.pi * max(0.0, min(1.0, (p - 0.63) / 0.24))) if 0.63 <= p <= 0.87 else 0.0

    # Hunched to ~1.78-1.85 m so eyes peer straight into HidingCloset_Cap2 vents (~1.59 m)
    set_pelvis_world_offset(arm, 0.02 * peer, 0.05, 0.0)
    set_pose_rot(arm, "Pelvis", 14.0, 4.0 * peer, 2.0 * peer)
    set_pose_rot(arm, "Spine_01", 16.0, -3.0 * peer, 0.0)
    set_pose_rot(arm, "Spine_02", 16.0, 0.0, 0.0)
    set_pose_rot(arm, "Chest",    16.0, 6.0 * (l_scrape - r_scrape), 2.0 * peer)

    # Neck extends forward peering straight into locker louvers (head pitched level)
    set_pose_rot(arm, "Neck_01", 14.0,  8.0 * peer,  5.0 * peer)
    set_pose_rot(arm, "Neck_02",  8.0, 10.0 * peer,  7.0 * peer)
    set_pose_rot(arm, "Neck_03", -24.0, 6.0 * peer,  8.0 * peer)
    set_pose_rot(arm, "Head",    -46.0, 4.0 * peer, 12.0 * peer)

    # Arms raised forward to scrape claws down the metal locker door at chest/head height
    set_pose_rot(arm, "Clavicle_L", 18.0 + 8.0 * l_scrape, 0.0, -6.0)
    set_pose_rot(arm, "Clavicle_R", 18.0 + 8.0 * r_scrape, 0.0,  6.0)
    set_pose_rot(arm, "UpperArm_L", 68.0 + 26.0 * l_scrape - 22.0 * l_drag, 0.0,  8.0)
    set_pose_rot(arm, "UpperArm_R", 68.0 + 26.0 * r_scrape - 22.0 * r_drag, 0.0, -8.0)
    set_pose_rot(arm, "LowerArm_L", 34.0 - 16.0 * l_scrape + 22.0 * l_drag, 0.0, 0.0)
    set_pose_rot(arm, "LowerArm_R", 34.0 - 16.0 * r_scrape + 22.0 * r_drag, 0.0, 0.0)
    set_pose_rot(arm, "Hand_L", -24.0 - 14.0 * l_scrape, 0.0, 6.0)
    set_pose_rot(arm, "Hand_R", -24.0 - 14.0 * r_scrape, 0.0, -6.0)
    set_fingers_curl(arm, "L", 52.0 + 24.0 * l_scrape, 8.0)
    set_fingers_curl(arm, "R", 52.0 + 24.0 * r_scrape, 8.0)

    # Braced crouched stance planted firmly
    set_pose_rot(arm, "Thigh_L", 32.0, 0.0, -4.0)
    set_pose_rot(arm, "Calf_L", -58.0, 0.0, 0.0)
    set_pose_rot(arm, "Foot_L",  26.0, 0.0,  4.0)
    set_pose_rot(arm, "Thigh_R", 32.0, 0.0,  4.0)
    set_pose_rot(arm, "Calf_R", -58.0, 0.0, 0.0)
    set_pose_rot(arm, "Foot_R",  26.0, 0.0, -4.0)

    set_pose_rot(arm, "Badge_Lanyard", -52.0 + 6.0 * math.sin(2.0 * w), 0.0, 8.0 * peer)


# --- 10. Anim_Watcher_Attack_Lunge (29f = 0.97s, One-Shot, Impact @ p=0.40) ---
def pose_attack_lunge(arm, p):
    # Piecewise smooth horror lunge:
    # 0.00 - 0.22: violent coiled wind-up (pull back, arms wide)
    # 0.22 - 0.42: explosive double-claw lunge forward (peak impact at p=0.40)
    # 0.42 - 0.78: ripping inward grab + head snap into camera
    # 0.78 - 1.00: tense predatory hold
    if p < 0.22:
        t = p / 0.22
        t = t * t * (3.0 - 2.0 * t)
        recoil = t
        lunge = 0.0
        grab = 0.0
    elif p < 0.42:
        t = (p - 0.22) / 0.20
        t = t * t * (3.0 - 2.0 * t)
        recoil = 1.0 - t
        lunge = t
        grab = 0.0
    elif p < 0.78:
        t = (p - 0.42) / 0.36
        t = t * t * (3.0 - 2.0 * t)
        recoil = 0.0
        lunge = 1.0 - 0.2 * t
        grab = t
    else:
        recoil = 0.0
        lunge = 0.8
        grab = 1.0

    # Pelvis pulls back then lunges forward (Root stays at 0; visual lunge is local)
    pelvis_fwd = -0.14 * recoil + 0.24 * lunge
    set_pelvis_world_offset(arm, 0.0, pelvis_fwd, 0.0)
    set_pose_rot(arm, "Pelvis", -8.0 * recoil + 18.0 * lunge, 0.0, 0.0)
    set_pose_rot(arm, "Spine_01", -10.0 * recoil + 16.0 * lunge, 0.0, 0.0)
    set_pose_rot(arm, "Spine_02", -10.0 * recoil + 18.0 * lunge, 0.0, 0.0)
    set_pose_rot(arm, "Chest",    -12.0 * recoil + 18.0 * lunge, 0.0, 0.0)

    # Head snaps forward right into Daniel's face
    set_pose_rot(arm, "Neck_01", -10.0 * recoil + 16.0 * lunge, 0.0, 0.0)
    set_pose_rot(arm, "Neck_02", -8.0 * recoil + 12.0 * lunge,  0.0, 5.0 * grab)
    set_pose_rot(arm, "Neck_03",  8.0 * recoil - 18.0 * lunge,  0.0, -5.0 * grab)
    set_pose_rot(arm, "Head",    12.0 * recoil - 36.0 * lunge,  0.0, 8.0 * grab)

    # Double-claw slash & inward rip
    set_pose_rot(arm, "Clavicle_L", -12.0 * recoil + 24.0 * lunge, 0.0, -14.0 * recoil + 10.0 * grab)
    set_pose_rot(arm, "Clavicle_R", -12.0 * recoil + 24.0 * lunge, 0.0,  14.0 * recoil - 10.0 * grab)
    set_pose_rot(arm, "UpperArm_L", -28.0 * recoil + 105.0 * lunge - 20.0 * grab, 0.0, -48.0 * recoil + 24.0 * grab)
    set_pose_rot(arm, "UpperArm_R", -28.0 * recoil + 105.0 * lunge - 20.0 * grab, 0.0,  48.0 * recoil - 24.0 * grab)
    set_pose_rot(arm, "LowerArm_L", 45.0 * recoil + 20.0 * lunge + 42.0 * grab, 0.0, 0.0)
    set_pose_rot(arm, "LowerArm_R", 45.0 * recoil + 20.0 * lunge + 42.0 * grab, 0.0, 0.0)
    set_pose_rot(arm, "Hand_L", -20.0 * lunge + 28.0 * grab, 0.0, 12.0 * grab)
    set_pose_rot(arm, "Hand_R", -20.0 * lunge + 28.0 * grab, 0.0, -12.0 * grab)
    set_fingers_curl(arm, "L", 18.0 * recoil + 38.0 * lunge + 45.0 * grab, 14.0 * (1.0 - 0.5 * grab))
    set_fingers_curl(arm, "R", 18.0 * recoil + 38.0 * lunge + 45.0 * grab, 14.0 * (1.0 - 0.5 * grab))

    # Braced lunge stance
    set_pose_rot(arm, "Thigh_L", 22.0 * recoil + 42.0 * lunge, 0.0, -5.0)
    set_pose_rot(arm, "Calf_L", -44.0 * recoil - 52.0 * lunge, 0.0, 0.0)
    set_pose_rot(arm, "Foot_L",  22.0 * recoil + 12.0 * lunge, 0.0,  5.0)
    set_pose_rot(arm, "Thigh_R", 26.0 * recoil - 12.0 * lunge, 0.0,  5.0)
    set_pose_rot(arm, "Calf_R", -48.0 * recoil - 28.0 * lunge, 0.0, 0.0)
    set_pose_rot(arm, "Foot_R",  22.0 * recoil + 36.0 * lunge, 0.0, -5.0)

    set_pose_rot(arm, "Badge_Lanyard", 15.0 * recoil - 55.0 * lunge, 0.0, 12.0 * grab)


CLIPS = [
    ("Anim_Watcher_Dormant",               96, True,  pose_dormant,              4),
    ("Anim_Watcher_Idle_Observing",       108, True,  pose_idle_observing,       3),
    ("Anim_Watcher_Stalking_Walk",         48, True,  pose_stalking_walk,        2),
    ("Anim_Watcher_Approaching_Creep",     42, True,  pose_approaching_creep,    2),
    ("Anim_Watcher_Exposed_Freeze",        36, True,  pose_exposed_freeze,       1),
    ("Anim_Watcher_Aggressive_Telegraph",  54, True,  pose_aggressive_telegraph, 2),
    ("Anim_Watcher_Chasing_Sprint",        24, True,  pose_chasing_sprint,       1),
    ("Anim_Watcher_Searching_LookAround",  72, True,  pose_searching_lookaround, 3),
    ("Anim_Watcher_Closet_Inspect",        84, True,  pose_closet_inspect,       2),
    ("Anim_Watcher_Attack_Lunge",          29, False, pose_attack_lunge,         1),
]


# =============================================================================
# 4. MEASURE DEFORMED HEAD HEIGHT & GROUNDING ACROSS EVERY CLIP
# =============================================================================
def measure_clip_heights(arm_obj, action, f_start, f_end):
    lod0 = bpy.data.objects["Watcher_LOD0"]
    set_action_on_armature(arm_obj, action)
    max_z_all = -1e9
    min_z_all = 1e9
    step = max(1, (f_end - f_start) // 12)
    frames = list(range(f_start, f_end + 1, step))
    if frames[-1] != f_end:
        frames.append(f_end)

    for f in frames:
        bpy.context.scene.frame_set(f)
        depsgraph = bpy.context.evaluated_depsgraph_get()
        eval_obj = lod0.evaluated_get(depsgraph)
        mesh = eval_obj.to_mesh()
        mw = eval_obj.matrix_world
        zs = [(mw @ v.co).z for v in mesh.vertices]
        max_z_all = max(max_z_all, max(zs))
        min_z_all = min(min_z_all, min(zs))
        eval_obj.to_mesh_clear()

    return min_z_all, max_z_all


# =============================================================================
# 5. EXPORT RIGGED FBX + 10 ANIMATION FBXs
# =============================================================================
def export_rigged_fbx(arm_obj):
    # Clear active animation & reset to clean bind pose
    if arm_obj.animation_data:
        arm_obj.animation_data.action = None
    reset_pose(arm_obj)
    bpy.context.view_layer.update()

    clear_selection()
    arm_obj.select_set(True)
    for lod_name in LOD_NAMES:
        bpy.data.objects[lod_name].select_set(True)
    bpy.context.view_layer.objects.active = arm_obj

    bpy.ops.export_scene.fbx(
        filepath=OUTPUT_RIGGED_FBX,
        use_selection=True,
        object_types={'ARMATURE', 'MESH'},
        use_mesh_modifiers=True,
        mesh_smooth_type='FACE',
        add_leaf_bones=False,
        bake_anim=False,
        apply_scale_options='FBX_SCALE_ALL',
        axis_forward='-Z',
        axis_up='Y',
        path_mode='AUTO',
    )
    print(f"[EXPORT] Rigged multi-LOD FBX -> {OUTPUT_RIGGED_FBX}")


def export_animation_fbx(arm_obj, clip_name, action, f_start, f_end):
    os.makedirs(ANIM_OUT_DIR, exist_ok=True)
    out_path = os.path.join(ANIM_OUT_DIR, f"{clip_name}.fbx")

    set_action_on_armature(arm_obj, action)
    bpy.context.scene.frame_start = f_start
    bpy.context.scene.frame_end = f_end
    bpy.context.scene.frame_set(f_start)
    bpy.context.view_layer.update()

    # Keep a sibling Empty alongside Armature_Watcher so Unity's FBX importer preserves
    # Armature_Watcher as a child node ("Armature_Watcher/Root/...") matching Watcher_Rigged.fbx
    # instead of collapsing it onto root path "".
    anchor = bpy.data.objects.new("RigHierarchyAnchor", None)
    anchor.empty_display_size = 0.01
    anchor.location = (0.0, 0.0, 0.0)
    bpy.context.collection.objects.link(anchor)

    try:
        clear_selection()
        arm_obj.select_set(True)
        anchor.select_set(True)
        bpy.context.view_layer.objects.active = arm_obj

        bpy.ops.export_scene.fbx(
            filepath=out_path,
            use_selection=True,
            object_types={'ARMATURE', 'EMPTY'},
            add_leaf_bones=False,
            bake_anim=True,
            bake_anim_use_all_bones=True,
            bake_anim_use_all_actions=False,
            bake_anim_use_nla_strips=False,
            bake_anim_force_startend_keying=True,
            bake_anim_step=1.0,
            bake_anim_simplify_factor=0.0,
            apply_scale_options='FBX_SCALE_ALL',
            axis_forward='-Z',
            axis_up='Y',
        )
    finally:
        bpy.data.objects.remove(anchor, do_unlink=True)

    print(f"[EXPORT] {clip_name}.fbx ({f_start}..{f_end}) -> {out_path}")


# =============================================================================
# 6. RENDER VISUAL VERIFICATION POSE CONTACT SHEET
# =============================================================================
def render_pose_contact_sheet(arm_obj, actions_map):
    """
    Render a 5-pose horizontal contact sheet side-by-side in a single crisp frame
    using duplicated evaluated meshes of Watcher_LOD0 for:
      1. Idle_Observing (frame 28)
      2. Stalking_Walk (frame 13)
      3. Chasing_Sprint (frame 7)
      4. Closet_Inspect (frame 27)
      5. Attack_Lunge (frame 12)
    Also places a 2.22 m doorway lintel reference bar across the locomotion poses!
    """
    os.makedirs(os.path.dirname(PREVIEW_PATH), exist_ok=True)
    scene = bpy.context.scene

    poses = [
        ("Anim_Watcher_Idle_Observing", 28, -3.6),
        ("Anim_Watcher_Stalking_Walk",  13, -1.8),
        ("Anim_Watcher_Chasing_Sprint",  7,  0.0),
        ("Anim_Watcher_Closet_Inspect", 27,  1.8),
        ("Anim_Watcher_Attack_Lunge",   12,  3.6),
    ]

    lod0 = bpy.data.objects["Watcher_LOD0"]
    temp_objs = []

    # Keep lod0 visible in viewport while evaluating depsgraph so Armature deforms!
    lod0.hide_viewport = False

    # Bake static snapshots of each pose placed along X
    for clip_name, frame, x_off in poses:
        action, _, _ = actions_map[clip_name]
        set_action_on_armature(arm_obj, action)
        scene.frame_set(frame)
        bpy.context.view_layer.update()
        depsgraph = bpy.context.evaluated_depsgraph_get()
        eval_obj = lod0.evaluated_get(depsgraph)
        snap_mesh = bpy.data.meshes.new_from_object(eval_obj)
        snap_obj = bpy.data.objects.new(f"Snap_{clip_name}", snap_mesh)
        snap_obj.location = (x_off, 0.0, 0.0)
        # Turn 3/4 so silhouette, stoop, arms, and doorway clearance read unmistakably
        snap_obj.rotation_euler = (0.0, 0.0, deg(32.0))
        bpy.context.collection.objects.link(snap_obj)
        temp_objs.append(snap_obj)

    # Now hide original LODs & armature for the contact sheet render
    for name in LOD_NAMES:
        bpy.data.objects[name].hide_render = True
        bpy.data.objects[name].hide_viewport = True
    arm_obj.hide_render = True

    # Add a thin glowing red 2.22m doorway lintel reference bar
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0.0, 0.25, 2.22))
    bar = bpy.context.active_object
    bar.scale = (9.0, 0.02, 0.015)
    bar_mat = bpy.data.materials.new("Mat_DoorLintelRef")
    bar_mat.use_nodes = True
    bsdf = bar_mat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = (0.9, 0.15, 0.15, 1.0)
        bsdf.inputs["Emission Color"].default_value = (0.9, 0.15, 0.15, 1.0)
        bsdf.inputs["Emission Strength"].default_value = 2.5
    bar.data.materials.append(bar_mat)
    temp_objs.append(bar)

    # Add floor plane
    bpy.ops.mesh.primitive_plane_add(size=20.0, location=(0.0, 0.0, 0.0))
    floor = bpy.context.active_object
    f_mat = bpy.data.materials.new("Mat_PreviewFloor")
    f_mat.use_nodes = True
    fbsdf = f_mat.node_tree.nodes.get("Principled BSDF")
    if fbsdf:
        fbsdf.inputs["Base Color"].default_value = (0.16, 0.18, 0.20, 1.0)
        fbsdf.inputs["Roughness"].default_value = 0.85
    floor.data.materials.append(f_mat)
    temp_objs.append(floor)

    # Camera & 3-point studio rim lighting so ultra-matte carbon-black silhouette pops clearly
    cam_data = bpy.data.cameras.new("PreviewCam")
    cam_data.lens = 40.0
    cam_obj = bpy.data.objects.new("PreviewCam", cam_data)
    cam_obj.location = (0.0, -11.5, 1.48)
    cam_obj.rotation_euler = (deg(88.5), 0.0, 0.0)
    bpy.context.collection.objects.link(cam_obj)
    scene.camera = cam_obj
    temp_objs.append(cam_obj)

    def add_light(name, ltype, loc, rot_deg, energy, color=(1.0, 1.0, 1.0), size=4.0):
        ld = bpy.data.lights.new(name, type=ltype)
        ld.energy = energy
        ld.color = color
        if ltype == 'AREA':
            ld.size = size
        lo = bpy.data.objects.new(name, ld)
        lo.location = loc
        lo.rotation_euler = tuple(deg(a) for a in rot_deg)
        bpy.context.collection.objects.link(lo)
        temp_objs.append(lo)

    add_light("KeyLight",  'AREA', (-3.0, -7.0, 4.5), (58.0, 0.0, -20.0), 900.0, (0.95, 0.97, 1.0), 5.0)
    add_light("FillLight", 'AREA', (4.0,  -6.5, 2.5), (72.0, 0.0,  28.0), 450.0, (0.75, 0.85, 1.0), 5.0)
    add_light("RimLight",  'AREA', (0.0,   4.5, 3.8), (-60.0, 0.0, 0.0), 1200.0, (0.85, 0.92, 1.0), 8.0)

    # Neutral dark grey studio world background so carbon-black silhouette reads crisply
    if scene.world is None:
        scene.world = bpy.data.worlds.new("PreviewWorld")
    scene.world.use_nodes = True
    bg = scene.world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.18, 0.20, 0.23, 1.0)
        bg.inputs["Strength"].default_value = 1.0

    # Render with EEVEE
    scene.render.engine = 'BLENDER_EEVEE'
    scene.render.resolution_x = 1920
    scene.render.resolution_y = 640
    scene.render.resolution_percentage = 100
    scene.render.filepath = PREVIEW_PATH
    scene.render.image_settings.file_format = 'PNG'

    bpy.ops.render.render(write_still=True)
    print(f"[PREVIEW] Rendered 5-pose contact sheet -> {PREVIEW_PATH}")

    # Clean up temporary preview objects & restore LOD visibility
    for o in temp_objs:
        bpy.data.objects.remove(o, do_unlink=True)
    for name in LOD_NAMES:
        bpy.data.objects[name].hide_render = False
        bpy.data.objects[name].hide_viewport = False
    arm_obj.hide_render = False


# =============================================================================
# MAIN
# =============================================================================
def main():
    print("=== WATCHER RIGGING & ANIMATION PIPELINE (Blender 5.3.1) ===")
    bpy.ops.wm.open_mainfile(filepath=INPUT_BLEND)
    bpy.context.scene.render.fps = FPS
    bpy.context.scene.render.fps_base = 1.0

    # 1. Build custom Generic Armature
    arm_obj = build_armature()
    print(f"[RIG] Built {arm_obj.name} with {len(arm_obj.data.bones)} bones:")
    print("      " + ", ".join(b.name for b in arm_obj.data.bones))

    # 2. Skin all 3 LODs + Badge_Lanyard + Limit 4 weights
    skin_lods(arm_obj)

    # 3. Author all 10 custom horror animations
    actions_map = {}
    print("\n=== AUTHORING & MEASURING 10 HORROR CLIPS ===")
    for clip_name, n_frames, is_loop, pose_fn, step in CLIPS:
        action, f_start, f_end = generate_clip(arm_obj, clip_name, n_frames, is_loop, pose_fn, step)
        min_z, max_z = measure_clip_heights(arm_obj, action, f_start, f_end)
        dur = n_frames / float(FPS)
        actions_map[clip_name] = (action, f_start, f_end)
        print(
            f"  {clip_name:36s} | frames={n_frames:3d} ({dur:.2f}s) | "
            f"loop={str(is_loop):5s} | minZ={min_z:+.3f}m | maxZ={max_z:.3f}m"
        )

    # 4. Export Rigged multi-LOD FBX (clean bind pose)
    print("\n=== EXPORTING FBX ASSETS ===")
    export_rigged_fbx(arm_obj)

    # 5. Export 10 individual animation FBX clips
    for clip_name, _, _, _, _ in CLIPS:
        action, f_start, f_end = actions_map[clip_name]
        export_animation_fbx(arm_obj, clip_name, action, f_start, f_end)

    # 6. Render visual verification contact sheet
    print("\n=== RENDERING POSE CONTACT SHEET ===")
    render_pose_contact_sheet(arm_obj, actions_map)

    # 7. Reset armature to bind pose (or Idle_Observing) and save Watcher_Rigged.blend
    set_action_on_armature(arm_obj, actions_map["Anim_Watcher_Idle_Observing"][0])
    bpy.context.scene.frame_start = 1
    bpy.context.scene.frame_end = 108
    bpy.context.scene.frame_set(1)
    bpy.ops.wm.save_as_mainfile(filepath=OUTPUT_BLEND)
    print(f"[SAVE] Saved rigged blend -> {OUTPUT_BLEND}")
    print("=== PIPELINE COMPLETE ===")


if __name__ == "__main__":
    main()
