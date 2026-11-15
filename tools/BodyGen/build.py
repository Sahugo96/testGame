"""Builds the game's human body model from the CC0 MakeHuman base mesh.

Input (tools/BodyGen/source, all CC0 — see SOURCE.md): the base mesh, the default skeleton and its vertex weights,
shape targets (male, young, some muscle).
Output: My project/Assets/_Project/Resources/Models/human.bytes — the body simplified to a few thousand triangles and
bound to the game's 16 joints, its paint regions, and "parts" worn over it (hair, hood, armour shells, helmets, a
skirt). Optional: --preview <file.json> dumps everything for a look in a browser.

Run:  python3 tools/BodyGen/build.py          (needs numpy and fast-simplification:  pip install numpy fast-simplification)

The file format is read by Assets/_Project/Scripts/Client/World/Human/HumanModel.cs — keep the two in step
(FORMAT_VERSION, the order of BONES and REGIONS).
"""
import gzip
import json
import os
import struct
import sys

import numpy as np
import fast_simplification

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(HERE, "source")
OUT = os.path.join(HERE, "..", "..", "My project", "Assets", "_Project", "Resources", "Models", "human.bytes")

FORMAT_VERSION = 1
METRES_PER_UNIT = 0.1            # MakeHuman works in decimetres
BODY_TRIANGLES = 7000            # after simplification (the source has about 27 thousand); region cuts add about a third

# Shape: equal parts of the three "male, young" targets plus some of "maximum muscle".
TARGETS = [("caucasian-male-young", 1 / 3), ("african-male-young", 1 / 3), ("asian-male-young", 1 / 3),
           ("universal-male-young-maxmuscle-averageweight", 0.55)]

# The game's joints, parents first (HumanBone in HumanRig.cs) and the MakeHuman joint each one sits at.
BONES = ["Hips", "Waist", "Chest", "Head",
         "UpperArmL", "ForearmL", "HandL", "UpperArmR", "ForearmR", "HandR",
         "UpperLegL", "LowerLegL", "FootL", "UpperLegR", "LowerLegR", "FootR"]
PARENT = [-1, 0, 1, 2, 2, 4, 5, 2, 7, 8, 0, 10, 11, 0, 13, 14]
JOINT_AT = {"Waist": "spine04", "Chest": "spine02", "Head": "neck01",
            "UpperArmL": "upperarm01.L", "ForearmL": "lowerarm01.L", "HandL": "wrist.L",
            "UpperArmR": "upperarm01.R", "ForearmR": "lowerarm01.R", "HandR": "wrist.R",
            "UpperLegL": "upperleg01.L", "LowerLegL": "lowerleg01.L", "FootL": "foot.L",
            "UpperLegR": "upperleg01.R", "LowerLegR": "lowerleg01.R", "FootR": "foot.R"}

# Paint regions (HumanRegion in HumanPaint.cs): one palette texel each.
REGIONS = ["Head", "Neck", "Chest", "Belly", "Hips", "Shoulder", "UpperArm", "Forearm", "Hand",
           "Thigh", "Shin", "Calf", "Foot", "Eyes"]
R = {name: i for i, name in enumerate(REGIONS)}
PALETTE_SIZE = 16

TRUNKS_PART_OF_THIGH = 0.3       # underwear reaches this far down the thigh
SLEEVE_PART_OF_ARM = 0.5         # a short sleeve / shoulder plate covers this much of the upper arm
BOOT_PART_OF_SHIN = 0.45         # a boot shaft starts this far down the shin
BELT_ABOVE_HIPS = 0.055          # the belt line (top of the underwear), metres above the hip joints
RIBS_ABOVE_CHEST_JOINT = 0.03    # the line between the belly and the chest
SHOULDER_CAP_RADIUS = 0.105      # the part of the torso around a shoulder joint that belongs to the sleeve
ANKLE_PART_OF_SHIN = 0.93        # the foot begins a little above the ankle joint
COLLAR_HALF_WIDTH = 0.11         # the collar line exists only this close to the middle of the body
COLLAR_ABOVE_NECK_JOINT = 0.0    # its height at the neck joint...
COLLAR_SLOPE = 0.3               # ...and how much lower it gets towards the front (metres per metre)


def bone_of(mh):
    """The game joint a MakeHuman bone's weights go to."""
    side = "L" if mh.endswith(".L") else "R" if mh.endswith(".R") else ""
    stem = mh.split(".")[0]
    if stem in ("root", "pelvis"):
        return "Hips"
    if stem in ("spine05", "spine04"):
        return "Waist"
    if stem in ("spine03", "spine02", "spine01", "breast", "clavicle", "shoulder01"):
        return "Chest"
    if stem.startswith("upperarm"):
        return "UpperArm" + side
    if stem.startswith("lowerarm"):
        return "Forearm" + side
    if stem == "wrist" or stem.startswith("finger") or stem.startswith("metacarpal"):
        return "Hand" + side
    if stem.startswith("upperleg"):
        return "UpperLeg" + side
    if stem.startswith("lowerleg"):
        return "LowerLeg" + side
    if stem == "foot" or stem.startswith("toe"):
        return "Foot" + side
    return "Head"                # neck, head, jaw and all the face bones


# ---------------------------------------------------------------- source

def load_source():
    vertices, quads, groups, group = [], [], [], None
    with open(os.path.join(SRC, "base.obj"), encoding="utf-8") as f:
        for line in f:
            if line.startswith("v "):
                vertices.append([float(x) for x in line.split()[1:4]])
            elif line.startswith("g "):
                group = line.split()[1]
            elif line.startswith("f "):
                quads.append([int(t.split("/")[0]) - 1 for t in line.split()[1:5]])
                groups.append(group)
    vertices = np.array(vertices, dtype=np.float64)
    for name, weight in TARGETS:
        with gzip.open(os.path.join(SRC, name + ".target.gz"), "rt", encoding="utf-8") as f:
            for line in f:
                if line.startswith("#") or not line.strip():
                    continue
                index, dx, dy, dz = line.split()
                vertices[int(index)] += weight * np.array([float(dx), float(dy), float(dz)])
    skeleton = json.load(open(os.path.join(SRC, "default.mhskel"), encoding="utf-8"))
    weights = json.load(open(os.path.join(SRC, "default_weights.mhw"), encoding="utf-8"))["weights"]
    return vertices, np.array(quads), groups, skeleton, weights


def to_game_space(points, ground):
    """Decimetres, +X to the character's left -> metres, feet on the ground, +X to the right (Unity)."""
    out = (points - np.array([0.0, ground, 0.0])) * METRES_PER_UNIT
    out[..., 0] = -out[..., 0]
    return out


# ---------------------------------------------------------------- geometry helpers

def vertex_normals(points, triangles):
    normals = np.zeros_like(points)
    a, b, c = points[triangles[:, 0]], points[triangles[:, 1]], points[triangles[:, 2]]
    face = np.cross(b - a, c - a)            # length = twice the area: larger faces weigh more
    for k in range(3):
        np.add.at(normals, triangles[:, k], face)
    length = np.linalg.norm(normals, axis=1, keepdims=True)
    return normals / np.maximum(length, 1e-12)


def carry_over(points, cloud, values, neighbours=4):
    """
    Values of a cloud's points carried over to other points: the average of the few nearest cloud points, the nearer
    the heavier. Smoother than taking the single nearest one, so the borders cut along these values are not ragged.
    """
    result = np.empty((len(points), values.shape[1]))
    for start in range(0, len(points), 256):
        chunk = points[start:start + 256]
        distance = ((chunk[:, None, :] - cloud[None, :, :]) ** 2).sum(axis=2)
        index = np.argpartition(distance, neighbours, axis=1)[:, :neighbours]
        weight = 1.0 / (np.take_along_axis(distance, index, axis=1) + 1e-10)
        weight /= weight.sum(axis=1, keepdims=True)
        result[start:start + 256] = (values[index] * weight[:, :, None]).sum(axis=1)
    return result


def top_weights(weights):
    """Four strongest joints per vertex: indices (n x 4) and weights (n x 4) that sum to one."""
    order = np.argsort(-weights, axis=1)[:, :4]
    picked = np.take_along_axis(weights, order, axis=1)
    picked = picked / np.maximum(picked.sum(axis=1, keepdims=True), 1e-12)
    return order.astype(np.uint8), picked.astype(np.float32)


def cut(points, attrs, triangles, field, domain=None):
    """
    Splits every triangle that the line `field == 0` crosses, so that afterwards each triangle lies on one side of it:
    region borders then run along triangle edges and look clean. `field(points, attrs)` gives a value per vertex;
    new vertices get all attributes by linear interpolation. `domain(points, attrs, triangles)` may limit the cut to
    some triangles (a mask).
    """
    eps = 1e-6
    values = field(points, attrs)
    mask = np.ones(len(triangles), dtype=bool) if domain is None else domain(points, attrs, triangles)
    new_points, new_attrs, new_values = [], [], []
    made = {}

    def split(i, j):
        key = (i, j) if i < j else (j, i)
        if key not in made:
            t = values[i] / (values[i] - values[j])
            made[key] = len(points) + len(new_points)
            new_points.append(points[i] + (points[j] - points[i]) * t)
            new_attrs.append(attrs[i] + (attrs[j] - attrs[i]) * t)
        return made[key]

    out = []
    for index, tri in enumerate(triangles):
        v = values[tri]
        side = np.where(v > eps, 1, np.where(v < -eps, -1, 0))
        if not mask[index] or not (side.max() > 0 and side.min() < 0):
            out.append(tri)
            continue
        tri = [int(x) for x in tri]
        side = [int(x) for x in side]
        # Rotate so that corner 0 is alone on its side (or is the corner opposite an on-line corner).
        for r in range(3):
            a0, b0, c0 = side[r], side[(r + 1) % 3], side[(r + 2) % 3]
            if a0 != 0 and b0 != a0 and c0 != a0:
                a, b, c = tri[r], tri[(r + 1) % 3], tri[(r + 2) % 3]
                sb, sc = b0, c0
                break
        if sb == 0:                                  # the line passes through b: one new vertex on a-c
            m = split(a, c)
            out += [[a, b, m], [m, b, c]]
        elif sc == 0:                                # through c: one new vertex on a-b
            m = split(a, b)
            out += [[a, m, c], [m, b, c]]
        else:
            m, n = split(a, b), split(a, c)
            out += [[a, m, n], [m, b, n], [n, b, c]]
    if new_points:
        points = np.vstack([points, np.array(new_points)])
        attrs = np.vstack([attrs, np.array(new_attrs)])
    return points, attrs, np.array(out, dtype=np.int64)


def smooth(points, triangles, iterations, strength=0.5):
    """Laplacian smoothing: every point moves towards the average of its neighbours."""
    points = points.copy()
    edges = np.vstack([triangles[:, [0, 1]], triangles[:, [1, 2]], triangles[:, [2, 0]]])
    edges = np.vstack([edges, edges[:, ::-1]])
    for _ in range(iterations):
        total = np.zeros_like(points)
        count = np.zeros(len(points))
        np.add.at(total, edges[:, 0], points[edges[:, 1]])
        np.add.at(count, edges[:, 0], 1)
        average = total / np.maximum(count, 1)[:, None]
        points += (average - points) * strength
    return points


class Mesh:
    """One renderable piece: points, normals, joint weights (n x 16), triangles and, for the body, a region per vertex."""

    def __init__(self, name, points, weights, triangles, regions=None, normals=None):
        self.name = name
        self.points = np.asarray(points, dtype=np.float64)
        self.weights = np.asarray(weights, dtype=np.float64)
        self.triangles = np.asarray(triangles, dtype=np.int64)
        self.regions = None if regions is None else np.asarray(regions, dtype=np.uint8)
        self.normals = vertex_normals(self.points, self.triangles) if normals is None else normals


def shell(body_points, body_normals, body_weights, triangles, thickness, name, smoothing=0):
    """
    The chosen triangles of the body pushed out along the normals, with a rim down to the skin along the open edge.
    `smoothing` softens what shows through (muscles under a plate): the surface is smoothed, then pushed out again.
    """
    used = np.unique(triangles)
    remap = -np.ones(len(body_points), dtype=np.int64)
    remap[used] = np.arange(len(used))
    surface = body_points[used]
    if smoothing:
        surface = smooth(surface, remap[triangles], smoothing)
    outer = surface + body_normals[used] * thickness
    inner = body_points[used] + body_normals[used] * 0.001
    count = len(used)
    points = np.vstack([outer, inner])
    weights = np.vstack([body_weights[used], body_weights[used]])
    faces = [remap[triangles]]
    # Edges that belong to one triangle only are the border: close it with a strip.
    edges = {}
    for tri in remap[triangles]:
        for k in range(3):
            a, b = int(tri[k]), int(tri[(k + 1) % 3])
            edges[(a, b)] = edges.get((a, b), 0) + 1
    rim = [(a, b) for (a, b) in edges if (b, a) not in edges]
    if rim:
        strip = []
        for a, b in rim:
            strip.append([a, a + count, b])
            strip.append([b, a + count, b + count])
        faces.append(np.array(strip))
    faces = np.vstack(faces)
    # Smooth normals of the outer layer follow the body; the rim gets its own from the faces.
    normals = vertex_normals(points, faces)
    normals[:count] = body_normals[used] * 0.6 + normals[:count] * 0.4
    normals /= np.maximum(np.linalg.norm(normals, axis=1, keepdims=True), 1e-12)
    return Mesh(name, points, weights, faces, normals=normals)


def ellipsoid(name, centre, radii, bone, bottom, rings=10, sectors=20, top=1.0):
    """A helmet shell: an ellipsoid cut below `bottom` (and above `top`), in units of the vertical radius from the centre."""
    points, faces = [], []
    for i in range(rings + 1):
        level = top - (top - bottom) * i / rings          # 1 = the top pole, -1 = the bottom pole
        ring = np.sqrt(max(0.0, 1.0 - level * level))
        for j in range(sectors):
            angle = 2 * np.pi * j / sectors
            points.append(centre + radii * np.array([ring * np.cos(angle), level, ring * np.sin(angle)]))
    for i in range(rings):
        for j in range(sectors):
            a, b = i * sectors + j, i * sectors + (j + 1) % sectors
            c, d = a + sectors, b + sectors
            faces.append([a, b, c])
            faces.append([b, d, c])
    points = np.array(points)
    weights = np.zeros((len(points), len(BONES)))
    weights[:, BONES.index(bone)] = 1.0
    mesh = Mesh(name, points, weights, faces)
    outward = (points - centre) / radii
    if (mesh.normals * outward).sum() < 0:               # make the faces look outwards
        mesh.triangles = mesh.triangles[:, ::-1]
        mesh.normals = vertex_normals(points, mesh.triangles)
    return mesh


def shoes(name, body_points, foot_mask, margin, sectors=12, slices=8):
    """
    A pair of shoes: instead of following every toe, each shoe is a smooth hull — rings around the foot taken slice by
    slice from heel to toe, flat on the sole. Rigid: each one belongs to its foot joint.
    """
    all_points, all_weights, all_faces = [], [], []
    for side, bone in ((-1, "FootL"), (1, "FootR")):
        foot = body_points[foot_mask & (np.sign(body_points[:, 0]) == side)]
        z0, z1 = foot[:, 2].min() - margin, foot[:, 2].max() + margin
        base = len(all_points)
        rings = []
        for i in range(slices + 1):
            z = z0 + (z1 - z0) * i / slices
            near = foot[np.abs(foot[:, 2] - z) < (z1 - z0) / slices * 1.2]
            if len(near) == 0:
                near = foot[np.argsort(np.abs(foot[:, 2] - z))[:6]]
            x0, x1, top = near[:, 0].min() - margin, near[:, 0].max() + margin, near[:, 1].max() + margin
            taper = 1.0 if 0 < i < slices else 0.45          # the heel and the toe end are rounded off
            cx, rx, ry = (x0 + x1) / 2, (x1 - x0) / 2 * taper, top * (0.8 if taper < 1 else 1.0)
            rings.append((z, cx, rx, ry))
        for z, cx, rx, ry in rings:
            for j in range(sectors):
                angle = 2 * np.pi * j / sectors
                # A flat sole: the lower half of the ring is pressed to the ground.
                y = max(0.0, ry * 0.5 + ry * 0.5 * np.sin(angle) * (1.0 if np.sin(angle) > 0 else 1.6))
                all_points.append([cx + rx * np.cos(angle), min(y, ry), z])
        for i in range(slices):
            for j in range(sectors):
                a, b = base + i * sectors + j, base + i * sectors + (j + 1) % sectors
                c, d = a + sectors, b + sectors
                all_faces += [[a, b, c], [b, d, c]]
        for end, ring in ((0, 0), (1, slices)):               # caps at the heel and at the toe
            centre = len(all_points)
            z, cx, rx, ry = rings[ring]
            all_points.append([cx, ry * 0.5, z])
            for j in range(sectors):
                a, b = base + ring * sectors + j, base + ring * sectors + (j + 1) % sectors
                all_faces.append([centre, b, a] if end == 0 else [centre, a, b])
        w = np.zeros(len(BONES))
        w[BONES.index(bone)] = 1.0
        all_weights += [w] * (len(all_points) - base)
    mesh = Mesh(name, all_points, all_weights, all_faces)
    centre_of = np.array([[np.sign(p[0]) * 0.15, 0.04, 0.08] for p in mesh.points])
    if (mesh.normals * (mesh.points - centre_of)).sum() < 0:
        mesh.triangles = mesh.triangles[:, ::-1]
        mesh.normals = vertex_normals(mesh.points, mesh.triangles)
    return mesh


def merge(name, *meshes):
    points, weights, faces, normals, offset = [], [], [], [], 0
    for m in meshes:
        points.append(m.points)
        weights.append(m.weights)
        normals.append(m.normals)
        faces.append(m.triangles + offset)
        offset += len(m.points)
    return Mesh(name, np.vstack(points), np.vstack(weights), np.vstack(faces), normals=np.vstack(normals))


def skirt(name, joints, top_y, bottom_y, top_radii, bottom_radii, rings=6, sectors=18):
    """A robe's skirt: a cone from the waist to the shins; it hangs from the hips and gives a little to each leg."""
    points, weights, faces = [], [], []
    hips, waist = BONES.index("Hips"), BONES.index("Waist")
    left, right = BONES.index("UpperLegL"), BONES.index("UpperLegR")
    centre = joints[hips]
    for i in range(rings + 1):
        t = i / rings
        y = top_y + (bottom_y - top_y) * t
        rx = top_radii[0] + (bottom_radii[0] - top_radii[0]) * t
        rz = top_radii[1] + (bottom_radii[1] - top_radii[1]) * t
        for j in range(sectors):
            angle = 2 * np.pi * j / sectors
            x, z = rx * np.cos(angle), rz * np.sin(angle)
            points.append([centre[0] + x, y, centre[2] + z * 1.0 + 0.01])
            w = np.zeros(len(BONES))
            leg = 0.45 * t
            if i == 0:
                w[waist] = 1.0
            else:
                w[hips] = 1.0 - leg
                w[left if x < 0 else right] = leg
            weights.append(w)
    for i in range(rings):
        for j in range(sectors):
            a, b = i * sectors + j, i * sectors + (j + 1) % sectors
            c, d = a + sectors, b + sectors
            faces.append([a, c, b])
            faces.append([b, c, d])
    mesh = Mesh(name, points, weights, faces)
    outward = mesh.points - np.array([centre[0], 0, centre[2]])
    outward[:, 1] = 0
    if (mesh.normals * outward).sum() < 0:
        mesh.triangles = mesh.triangles[:, ::-1]
        mesh.normals = vertex_normals(mesh.points, mesh.triangles)
    return mesh


# ---------------------------------------------------------------- build

def build():
    vertices, quads, groups, skeleton, mh_weights = load_source()
    body_faces = np.array([g in ("body", "helper-l-eye", "helper-r-eye") for g in groups])
    eye_faces = np.array([g in ("helper-l-eye", "helper-r-eye") for g in groups])
    body_quads = quads[body_faces]
    used = np.unique(body_quads)
    ground = vertices[np.unique(quads[np.array([g == "body" for g in groups])])][:, 1].min()

    def joint(name):
        ids = skeleton["joints"][skeleton["bones"][name]["head"]]
        return to_game_space(vertices[ids].mean(axis=0), ground)

    joints = np.zeros((len(BONES), 3))
    for i, bone in enumerate(BONES):
        if bone != "Hips":
            joints[i] = joint(JOINT_AT[bone])
    joints[0] = (joints[BONES.index("UpperLegL")] + joints[BONES.index("UpperLegR")]) / 2
    assert joints[BONES.index("UpperArmL")][0] < 0 < joints[BONES.index("UpperArmR")][0], "left must be at -X"

    # Per source vertex: weights of the 16 joints, and how much of it belongs to the neck (to tell the neck from the head).
    weights = np.zeros((len(vertices), len(BONES)))
    neck = np.zeros(len(vertices))
    for mh, pairs in mh_weights.items():
        pairs = np.array(pairs)
        ids, values = pairs[:, 0].astype(np.int64), pairs[:, 1]
        np.add.at(weights[:, BONES.index(bone_of(mh))], ids, values)
        if mh.startswith("neck"):
            np.add.at(neck, ids, values)
    total = np.maximum(weights.sum(axis=1), 1e-12)
    weights /= total[:, None]
    neck /= total

    # Simplify the body (the eyes are tiny separate balls: they are added back untouched at the end).
    source = to_game_space(vertices, ground)
    eye_vertices = np.unique(quads[eye_faces])
    skin_quads = quads[body_faces & ~eye_faces]
    skin_ids = np.unique(skin_quads)
    local = -np.ones(len(vertices), dtype=np.int64)
    local[skin_ids] = np.arange(len(skin_ids))
    tris = np.vstack([local[skin_quads[:, [0, 2, 1]]], local[skin_quads[:, [0, 3, 2]]]])   # winding flipped by the mirror
    points, tris = fast_simplification.simplify(source[skin_ids].astype(np.float32), tris.astype(np.int32),
                                                target_count=BODY_TRIANGLES)
    points = points.astype(np.float64)
    tris = tris.astype(np.int64)
    # Columns: the 16 joints, then the neck share.
    attrs = carry_over(points, source[skin_ids], np.hstack([weights[skin_ids], neck[skin_ids][:, None]]))
    NECK = len(BONES)

    def w(p, a, *names):
        return sum(a[:, BONES.index(n)] for n in names)

    def centroid_of(values, triangles):
        return values[triangles].mean(axis=1)

    # Landmarks of the head (from the uncut mesh: cuts do not move anything).
    head_like = (w(points, attrs, "Head") - attrs[:, NECK]) > 0.5
    head_points = points[head_like]
    top, chin = head_points[:, 1].max(), head_points[:, 1].min()
    front, back = head_points[:, 2].max(), head_points[:, 2].min()
    eye_y = source[eye_vertices][:, 1].mean()
    eye_z = source[eye_vertices][:, 2].max()
    centre = np.array([0.0, (top + chin) / 2, (front + back) / 2])
    radii = np.array([(head_points[:, 0].max() - head_points[:, 0].min()) / 2, (top - chin) / 2, (front - back) / 2])
    brow = eye_y + 0.42 * (top - eye_y)
    nape = chin + 0.2 * (top - chin)
    belt_y = joints[0][1] + BELT_ABOVE_HIPS
    ribs_y = joints[BONES.index("Chest")][1] + RIBS_ABOVE_CHEST_JOINT

    # Fields whose zero lines are the borders (all positive on the named side).
    f_arm = {s: (lambda p, a, s=s: w(p, a, "UpperArm" + s, "Forearm" + s, "Hand" + s) - 0.5) for s in "LR"}
    f_leg = {s: (lambda p, a, s=s: w(p, a, "UpperLeg" + s, "LowerLeg" + s, "Foot" + s) - 0.5) for s in "LR"}
    # The collar: a line around the base of the neck, lower in front; only near the middle of the body.
    neck_joint = joints[BONES.index("Head")]
    f_head = lambda p, a: np.where(np.abs(p[:, 0]) < COLLAR_HALF_WIDTH,
                                   p[:, 1] - (neck_joint[1] + COLLAR_ABOVE_NECK_JOINT - COLLAR_SLOPE * (p[:, 2] - neck_joint[2])), -1.0)
    f_chin = lambda p, a: w(p, a, "Head") - 2 * a[:, NECK]                         # head proper against the neck
    def along(first, second, s, part):
        """Positive past the given part of the way from one joint to the next: a flat cut across the limb."""
        a0, b0 = joints[BONES.index(first + s)], joints[BONES.index(second + s)]
        return lambda p, a: ((p - a0) @ (b0 - a0)) / ((b0 - a0) @ (b0 - a0)) - part

    f_elbow = {s: along("UpperArm", "Forearm", s, 1.0) for s in "LR"}
    f_wrist = {s: along("Forearm", "Hand", s, 1.0) for s in "LR"}
    f_knee = {s: along("UpperLeg", "LowerLeg", s, 1.0) for s in "LR"}
    f_ankle = {s: along("LowerLeg", "Foot", s, ANKLE_PART_OF_SHIN) for s in "LR"}

    f_trunks = {s: along("UpperLeg", "LowerLeg", s, TRUNKS_PART_OF_THIGH) for s in "LR"}
    f_sleeve = {s: along("UpperArm", "Forearm", s, SLEEVE_PART_OF_ARM) for s in "LR"}
    f_boot = {s: along("LowerLeg", "Foot", s, BOOT_PART_OF_SHIN) for s in "LR"}
    f_cap = {s: (lambda p, a, s=s: SHOULDER_CAP_RADIUS - np.linalg.norm(p - joints[BONES.index("UpperArm" + s)], axis=1)) for s in "LR"}
    f_belt = lambda p, a: p[:, 1] - belt_y
    f_ribs = lambda p, a: p[:, 1] - ribs_y
    f_hair = lambda p, a: p[:, 1] - (brow + (nape - brow) * np.clip((front - p[:, 2]) / (front - back) * 1.25 - 0.1, 0, 1))
    f_face = lambda p, a: p[:, 2] - (centre[2] + 0.05 * radii[2])

    def where(*conditions):
        """A domain: triangles whose centroid satisfies every (field, sign) condition."""
        def test(p, a, t):
            ok = np.ones(len(t), dtype=bool)
            for field, sign in conditions:
                ok &= (centroid_of(field(p, a), t) * sign) > 0
            return ok
        return test

    state = (points, attrs, tris)
    for s in "LR":
        state = cut(*state, f_arm[s])
        state = cut(*state, f_leg[s])
    state = cut(*state, f_head)
    torso = [(f_arm["L"], -1), (f_arm["R"], -1), (f_leg["L"], -1), (f_leg["R"], -1), (f_head, -1)]
    state = cut(*state, f_chin, where((f_head, 1)))
    state = cut(*state, f_hair, where((f_head, 1), (f_chin, 1)))
    state = cut(*state, f_face, where((f_head, 1), (f_chin, 1), (f_hair, -1)))
    state = cut(*state, f_belt, where(*torso))
    state = cut(*state, f_ribs, where(*torso))
    for s in "LR":
        state = cut(*state, f_cap[s], where(*torso, (f_ribs, 1)))
        state = cut(*state, f_elbow[s], where((f_arm[s], 1)))
        state = cut(*state, f_wrist[s], where((f_arm[s], 1)))
        state = cut(*state, f_sleeve[s], where((f_arm[s], 1), (f_elbow[s], -1)))
        state = cut(*state, f_knee[s], where((f_leg[s], 1)))
        state = cut(*state, f_ankle[s], where((f_leg[s], 1)))
        state = cut(*state, f_trunks[s], where((f_leg[s], 1), (f_knee[s], -1)))
        state = cut(*state, f_boot[s], where((f_leg[s], 1), (f_knee[s], 1), (f_ankle[s], -1)))
    points, attrs, tris = state

    def at(field):
        return centroid_of(field(points, attrs), tris)

    region = np.full(len(tris), R["Chest"])
    region[at(f_ribs) < 0] = R["Belly"]
    region[at(f_belt) < 0] = R["Hips"]
    in_head = at(f_head) > 0
    region[in_head] = R["Neck"]
    region[in_head & (at(f_chin) > 0)] = R["Head"]
    scalp = in_head & (at(f_chin) > 0) & (at(f_hair) > 0)
    face = in_head & (at(f_chin) > 0) & ~scalp & (at(f_face) > 0)
    for s in "LR":
        region[(region == R["Chest"]) & (at(f_cap[s]) > 0)] = R["Shoulder"]
        arm, leg = at(f_arm[s]) > 0, at(f_leg[s]) > 0
        region[arm] = R["UpperArm"]
        region[arm & (at(f_sleeve[s]) < 0)] = R["Shoulder"]
        region[arm & (at(f_elbow[s]) > 0)] = R["Forearm"]
        region[arm & (at(f_wrist[s]) > 0)] = R["Hand"]
        region[leg] = R["Thigh"]
        region[leg & (at(f_trunks[s]) < 0)] = R["Hips"]
        region[leg & (at(f_knee[s]) > 0)] = R["Shin"]
        region[leg & (at(f_knee[s]) > 0) & (at(f_boot[s]) > 0)] = R["Calf"]
        region[leg & (at(f_ankle[s]) > 0)] = R["Foot"]
    hooded = (in_head & ~face)

    weights = attrs[:, :len(BONES)]
    weights = weights / np.maximum(weights.sum(axis=1, keepdims=True), 1e-12)
    normals = vertex_normals(points, tris)

    def of(*names):
        return np.isin(region, [R[n] for n in names])

    foot_vertices = np.zeros(len(points), dtype=bool)
    foot_vertices[np.unique(tris[of("Foot")])] = True
    waist_points = points[np.unique(tris[of("Belly")])]
    parts = [
        shell(points, normals, weights, tris[scalp], 0.016, "hair", smoothing=1),
        shell(points, normals, weights, tris[hooded], 0.026, "hood", smoothing=2),
        shell(points, normals, weights, tris[of("Chest", "Belly")], 0.022, "cuirass", smoothing=2),
        shell(points, normals, weights, tris[of("Shoulder")], 0.034, "pauldrons", smoothing=3),
        shell(points, normals, weights, tris[of("Forearm")], 0.016, "bracers", smoothing=2),
        shell(points, normals, weights, tris[of("Shin", "Calf")], 0.02, "greaves", smoothing=2),
        merge("boots", shell(points, normals, weights, tris[of("Calf")], 0.012, "shaft", smoothing=1),
              shoes("shoes", points, foot_vertices, 0.012)),
        ellipsoid("dome", centre + np.array([0, 0.012, -0.004]), radii * np.array([1.2, 1.12, 1.14]), "Head",
                  bottom=(brow - centre[1]) / (radii[1] * 1.12) - 0.05),
        ellipsoid("helm", centre + np.array([0, 0.012, 0.004]), radii * np.array([1.24, 1.14, 1.2]), "Head", bottom=-0.86),
        skirt("skirt", joints, waist_points[:, 1].mean(), 0.2,
              ((waist_points[:, 0].max() - waist_points[:, 0].min()) / 2 * 1.08, (waist_points[:, 2].max() - waist_points[:, 2].min()) / 2 * 1.12),
              (0.3, 0.27)),
    ]

    # The body: corners on a region border are split, so that every vertex has one region (one palette texel).
    # The eyes come back here as their own region.
    eye_local = -np.ones(len(vertices), dtype=np.int64)
    eye_local[eye_vertices] = np.arange(len(eye_vertices)) + len(points)
    eye_quads = quads[eye_faces]
    eye_tris = np.vstack([eye_local[eye_quads[:, [0, 2, 1]]], eye_local[eye_quads[:, [0, 3, 2]]]])
    eye_weights = np.zeros((len(eye_vertices), len(BONES)))
    eye_weights[:, BONES.index("Head")] = 1.0
    all_points = np.vstack([points, source[eye_vertices]])
    all_weights = np.vstack([weights, eye_weights])
    all_tris = np.vstack([tris, eye_tris])
    all_region = np.concatenate([region, np.full(len(eye_tris), R["Eyes"])])
    all_normals = np.vstack([normals, vertex_normals(all_points, eye_tris)[len(points):]])
    key = {}
    out_points, out_normals, out_weights, out_regions, out_tris = [], [], [], [], []
    for t, tri in enumerate(all_tris):
        corner = []
        for v in tri:
            k = (int(v), int(all_region[t]))
            if k not in key:
                key[k] = len(out_points)
                out_points.append(all_points[v])
                out_normals.append(all_normals[v])
                out_weights.append(all_weights[v])
                out_regions.append(all_region[t])
            corner.append(key[k])
        out_tris.append(corner)
    body = Mesh("body", out_points, out_weights, out_tris, regions=out_regions, normals=np.array(out_normals))

    anchors = {"headCentre": centre, "headRadii": radii, "eyes": np.array([0.0, eye_y, eye_z]), "brow": np.array([0.0, brow, front])}
    return joints, body, parts, anchors


# ---------------------------------------------------------------- output

def write_model(path, joints, body, parts, anchors):
    def text(s):
        raw = s.encode("utf-8")
        return struct.pack("<B", len(raw)) + raw

    def mesh(m):
        indices, values = top_weights(m.weights)
        out = [text(m.name), struct.pack("<IIB", len(m.points), len(m.triangles), 0 if m.regions is None else 1),
               m.points.astype("<f4").tobytes(), m.normals.astype("<f4").tobytes(),
               indices.tobytes(), values.astype("<f4").tobytes()]
        if m.regions is not None:
            out.append(m.regions.astype(np.uint8).tobytes())
        assert len(m.points) < 65536
        out.append(m.triangles.astype("<u2").tobytes())
        return b"".join(out)

    data = [b"HMDL", struct.pack("<HBBB", FORMAT_VERSION, len(BONES), len(REGIONS), PALETTE_SIZE)]
    for i in range(len(BONES)):
        data.append(struct.pack("<b3f", PARENT[i], *joints[i]))
    for name in ("headCentre", "headRadii", "eyes", "brow"):
        data.append(struct.pack("<3f", *anchors[name]))
    data.append(struct.pack("<B", 1 + len(parts)))
    data.append(mesh(body))
    for part in parts:
        data.append(mesh(part))
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "wb") as f:
        f.write(b"".join(data))
    return sum(len(d) for d in data)


def write_preview(path, joints, body, parts):
    meshes = []
    for m in [body] + parts:
        meshes.append({"name": m.name, "p": np.round(m.points, 4).ravel().tolist(), "n": np.round(m.normals, 3).ravel().tolist(),
                       "t": m.triangles.ravel().tolist(), "r": None if m.regions is None else m.regions.tolist()})
    json.dump({"joints": joints.tolist(), "meshes": meshes}, open(path, "w"))


def main():
    joints, body, parts, anchors = build()
    size = write_model(OUT, joints, body, parts, anchors)
    print(f"body: {len(body.points)} vertices, {len(body.triangles)} triangles")
    for part in parts:
        print(f"  {part.name}: {len(part.points)} vertices, {len(part.triangles)} triangles")
    print("joints (m):")
    for name, position in zip(BONES, joints):
        print(f"  {name:10} {position[0]:+.3f} {position[1]:+.3f} {position[2]:+.3f}")
    print({k: np.round(v, 3).tolist() for k, v in anchors.items()})
    print(f"{size / 1024:.0f} KiB -> {os.path.normpath(OUT)}")
    if "--preview" in sys.argv:
        write_preview(sys.argv[sys.argv.index("--preview") + 1], joints, body, parts)


if __name__ == "__main__":
    main()
