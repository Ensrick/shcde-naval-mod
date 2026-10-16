"""R6 deck approach: walk into the rail with a heading matched to the route.

The Quaternius Walk_Loop is a 32-frame in-place cycle. Its planted feet travel
toward local +Y, so the body's forward travel is local -Y. The previous R5
path covered 1.32 m in only 24 clip frames, then moved backward while turning
because the staging lane was outside the rail. Keep the donor gait intact and
sample a complete cycle plus eight frames along a constant-speed curved route.
"""

import math

import bpy
from mathutils import Vector

import render_tartane_cast_r3 as r3
import render_tartane_deck_walk_r4 as r4


WALK_END = 40
SETTLE_END = 52
CAST_BEGIN = 53
CAST_END = CAST_BEGIN + 38
WALK_DISTANCE = 1.32
INBOARD_OFFSET = 0.10
GAIT_CYCLE = 32


def control_points(destination):
    x, y = destination
    side = 1 if y > 0 else -1
    return (Vector((x - WALK_DISTANCE, y - side * INBOARD_OFFSET)),
            Vector((x - 0.87, y - side * INBOARD_OFFSET)),
            Vector((x - 0.045, y - side * 0.095)),
            Vector((x, y)))


def bezier(points, t):
    a, b, c, d = points
    u = 1 - t
    return a * u**3 + b * (3 * u * u * t) + c * (3 * u * t * t) + d * t**3


def tangent(points, t):
    a, b, c, d = points
    u = 1 - t
    return (b-a) * (3*u*u) + (c-b) * (6*u*t) + (d-c) * (3*t*t)


def route(destination, progress):
    """Return constant-distance position and body yaw along the Bezier route."""
    pts = control_points(destination)
    samples = [bezier(pts, i / 160) for i in range(161)]
    lengths = [0.0]
    for i in range(1, len(samples)):
        lengths.append(lengths[-1] + (samples[i] - samples[i-1]).length)
    target = max(0.0, min(1.0, progress)) * lengths[-1]
    lo, hi = 0, 160
    while lo < hi:
        mid = (lo + hi) // 2
        if lengths[mid] < target:
            lo = mid + 1
        else:
            hi = mid
    i = max(1, lo)
    portion = (target - lengths[i-1]) / max(1e-8, lengths[i] - lengths[i-1])
    t = ((i-1) + portion) / 160
    xy, direction = bezier(pts, t), tangent(pts, t)
    # The source rig's visual forward and walk-forward axis is local -Y.
    yaw = math.atan2(direction.x, -direction.y)
    return xy, yaw


def set_waiting_pose(rig, destination, actions):
    xy, yaw = route(destination, 0)
    rig.rotation_mode = "XYZ"
    rig.location = (xy.x, xy.y, r3.base.deck_height(xy.x, xy.y))
    rig.rotation_euler.z = yaw
    idle = r4.pose_from_action(rig, actions["Idle_Loop"], 0)
    r4.apply_pose(rig, idle)


def set_actor_pose(rig, frame, actions, destination):
    rig.rotation_mode = "XYZ"
    if frame <= WALK_END:
        xy, yaw = route(destination, frame / WALK_END)
        rig.location = (xy.x, xy.y, r3.base.deck_height(xy.x, xy.y))
        rig.rotation_euler.z = yaw
        walk = r4.pose_from_action(rig, actions["Walk_Loop"], frame % GAIT_CYCLE)
        if frame <= 4:
            idle = r4.pose_from_action(rig, actions["Idle_Loop"], 0)
            alpha = (frame / 4) ** 2 * (3 - 2 * frame / 4)
            walk = {name: idle[name].lerp(walk[name], alpha) for name in walk}
        r4.apply_pose(rig, walk)
    elif frame <= SETTLE_END:
        walk = r4.pose_from_action(rig, actions["Walk_Loop"], WALK_END % GAIT_CYCLE)
        idle = r4.pose_from_action(rig, actions["Idle_Loop"], 0)
        t = (frame - WALK_END) / (SETTLE_END - WALK_END)
        t = t*t*(3-2*t)
        xy, heading = route(destination, 1)
        final = math.pi if destination[1] > 0 else 0.0
        rig.location = (xy.x, xy.y, r3.base.deck_height(xy.x, xy.y))
        rig.rotation_euler.z = heading + (final - heading)*t
        r4.apply_pose(rig, {name: walk[name].lerp(idle[name], t) for name in walk})
    else:
        x, y = destination
        rig.location = (x, y, r3.base.deck_height(x, y))
        rig.rotation_euler.z = math.pi if y > 0 else 0.0
        r3.blend_cast_with_standing(rig, frame - CAST_BEGIN, actions)
    bpy.context.view_layer.update()


def bone_world(rig, name):
    return rig.matrix_world @ rig.pose.bones[name].matrix.translation
