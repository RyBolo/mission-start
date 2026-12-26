"""Draws src/mechs.txt: parts of a mech, pulled apart and numbered as in a service manual.

Each is modelled in 3D here, then turned into the lines you would see.

Only needed to change the drawings:  python tools/mechs.py   (needs numpy and scipy)

A line in mechs.txt is a weight (0 outline, 1 edge, 2 fine detail), then x,y pairs in tenths,
with x from -1000 to 1000 and y from 0 to 2000.
"""
import math
import os
import numpy as np
from scipy.spatial import ConvexHull


def turn(rx=0, ry=0, rz=0):
    a, b, c = (math.radians(v) for v in (rx, ry, rz))
    x = np.array([[1, 0, 0], [0, math.cos(a), -math.sin(a)], [0, math.sin(a), math.cos(a)]])
    y = np.array([[math.cos(b), 0, math.sin(b)], [0, 1, 0], [-math.sin(b), 0, math.cos(b)]])
    z = np.array([[math.cos(c), -math.sin(c), 0], [math.sin(c), math.cos(c), 0], [0, 0, 1]])
    return z @ y @ x


class Face:
    """A flat four-sided face to put details on. u runs across and v up, both from 0 to 1."""

    def __init__(self, model, bl, br, tl, tr):
        self.model, self.c = model, (bl, br, tl, tr)

    def at(self, u, v):
        bl, br, tl, tr = self.c
        return (bl * (1 - u) + br * u) * (1 - v) + (tl * (1 - u) + tr * u) * v

    def path(self, *points, close=False):
        points = [self.at(*p) for p in points]
        if close:
            points.append(points[0])
        for a, b in zip(points, points[1:]):
            self.model.lines.append((a, b))
        return self

    def rect(self, u0=.18, v0=.12, u1=.82, v1=.88, cut=0):
        if not cut:
            return self.path((u0, v0), (u1, v0), (u1, v1), (u0, v1), close=True)
        return self.path((u0 + cut, v0), (u1, v0), (u1, v1 - cut), (u1 - cut, v1), (u0, v1), (u0, v0 + cut), close=True)

    def vents(self, n=4, u0=.25, v0=.3, u1=.75, v1=.7, lean=0):
        for i in range(n):
            v = v0 + (v1 - v0) * i / max(1, n - 1)
            self.path((u0, v), (u1, v + lean))
        return self

    def ring(self, u=.5, v=.5, r=1.5, n=14):
        bl, br, tl, tr = self.c
        across, up = br - bl, tl - bl
        across, up = across / np.linalg.norm(across), up / np.linalg.norm(up)
        middle = self.at(u, v)
        points = [middle + across * r * math.cos(2 * math.pi * i / n) + up * r * math.sin(2 * math.pi * i / n) for i in range(n + 1)]
        self.model.lines += list(zip(points, points[1:]))
        return self

    def bolts(self, inset=.12, r=.5):
        for u in (inset, 1 - inset):
            for v in (inset, 1 - inset):
                self.ring(u, v, r, 6)
        return self


def shrink(corners, normal, by):
    """The polygon with every side moved in, or None if nothing is left."""
    lines = []
    middle = corners.mean(0)
    for p, q in zip(corners, np.roll(corners, -1, 0)):
        inward = np.cross(normal, q - p)
        inward /= np.linalg.norm(inward)
        if inward @ (middle - p) < 0:
            inward = -inward
        if inward @ (middle - p) < by * 1.25:
            return None
        lines.append((p + inward * by, q - p))
    result = []
    for (p, d), (q, e) in zip([lines[-1]] + lines[:-1], lines):
        cross = np.cross(d, e)
        if cross @ cross < 1e-9:
            result.append(q)
            continue
        result.append(p + d * (np.cross(q - p, e) @ cross) / (cross @ cross))
    result = np.array(result)
    reach = max(np.linalg.norm(c - middle) for c in corners)
    return result if max(np.linalg.norm(r - middle) for r in result) < reach else None


CREASE = 24  # degrees: a gentler bend than this gets no line


def crossing(corners, along, at):
    """Where a cut square to along, through at, meets the rim."""
    hits = []
    for p, q in zip(corners, np.roll(corners, -1, 0)):
        a, b = (p - at) @ along, (q - at) @ along
        if a * b < 0:
            hits.append(p + (q - p) * a / (a - b))
    return hits if len(hits) == 2 else None


def blunt(points):
    """Pulls far points in and cuts them off square, so a spike becomes a short fin."""
    middle = np.median(points, 0)
    away = np.linalg.norm(points - middle, axis=1)
    limit = np.median(away) * 1.55
    result = []
    for i, p in enumerate(points):
        if away[i] > limit:
            p = middle + (p - middle) * (limit + (away[i] - limit) * .3) / away[i]
            others = [q for j, q in enumerate(points) if j != i and away[j] <= limit]
            result += [p + (q - p) * .22 for q in others]
        else:
            result.append(p)
    return np.array(result)


class Model:
    def __init__(self):
        self.guides, self.tags = [], []
        self.solids, self.lines, self.stack = [], [], [(np.eye(3), np.zeros(3))]

    def push(self, at=(0, 0, 0), rot=(0, 0, 0), scale=(1, 1, 1)):
        m, o = self.stack[-1]
        self.stack.append((m @ turn(*rot) @ np.diag(scale), o + m @ np.array(at, float)))
        return self

    def __enter__(self):
        return self

    def __exit__(self, *_):
        self.stack.pop()

    def place(self, points):
        m, o = self.stack[-1]
        return np.asarray(points, float) @ m.T + o

    def loft(self, rings, smooth=False):
        rings = [self.place(r) for r in rings]
        n, points = len(rings[0]), np.concatenate(rings)
        faces = [list(range(n)), list(range(len(points) - n, len(points)))]
        for r in range(len(rings) - 1):
            for i in range(n):
                j = (i + 1) % n
                faces.append([r * n + i, r * n + j, (r + 1) * n + j, (r + 1) * n + i])
        self.solids.append((points, faces, None))
        return rings

    def box(self, at, size, cut=.25, bevel=.1, top=(1, 1), lean=(0, 0), rot=(0, 0, 0)):
        """An armour block with cut corners. top scales the upper end; lean moves it."""
        hx, hy, hz = (s / 2 for s in size)
        k, b = cut * min(hx, hz), bevel * min(hx, hy, hz) * 2

        def ring(y, inset):
            f = (y + hy) / (2 * hy)
            sx, sz = 1 + (top[0] - 1) * f, 1 + (top[1] - 1) * f
            x, z, q = hx * sx - inset, hz * sz - inset, k * min(sx, sz)
            pts = [(-x + q, z), (x - q, z), (x, z - q), (x, -z + q), (x - q, -z), (-x + q, -z), (-x, -z + q), (-x, z - q)]
            return [(px + lean[0] * f, y, pz + lean[1] * f) for px, pz in pts]

        with self.push(at, rot):
            r = self.loft([ring(-hy, b), ring(-hy + b, 0), ring(hy - b, 0), ring(hy, b)])
        lo, hi, cap = r[1], r[2], r[3]
        return {
            'front': Face(self, lo[0], lo[1], hi[0], hi[1]),
            'right': Face(self, lo[2], lo[3], hi[2], hi[3]),
            'left': Face(self, lo[6], lo[7], hi[6], hi[7]),
            'top': Face(self, cap[0], cap[1], cap[5], cap[4]),
        }

    def hull(self, *points, both=False, panel=1.3, least=26, vents=None, count=5):
        """Sharp armour: the tightest solid around the points. both adds their mirror images in x.
        Large faces get a panel line this far in; the face nearest the direction vents gets slots too."""
        points = [tuple(map(float, p)) for p in points]
        if both:
            points = sorted(set(points + [(-x, y, z) for x, y, z in points]))
        points = blunt(np.array(points))
        shape = ConvexHull(points)
        self.solids.append((self.place(points), [list(t) for t in shape.simplices], None))

        # Neighbours that hardly bend make one plate.
        count_of = len(shape.simplices)
        plate = list(range(count_of))
        areas = [np.linalg.norm(np.cross(points[b] - points[a], points[c] - points[a])) / 2 for a, b, c in shape.simplices]
        facing = {i: shape.equations[i][:3] * areas[i] for i in range(count_of)}
        unit = lambda v: v / np.linalg.norm(v)
        bends = sorted((-(shape.equations[i][:3] @ shape.equations[j][:3]), i, j) for i in range(count_of) for j in shape.neighbors[i] if i < j)
        for bend, i, j in bends:
            p, q = plate[i], plate[j]
            if p != q and unit(facing[p]) @ unit(facing[q]) > math.cos(math.radians(CREASE)):
                facing[p] = facing[p] + facing[q]
                plate = [p if k == q else k for k in plate]
        sides = []
        for p in sorted(set(plate)):
            mine = [i for i in range(count_of) if plate[i] == p]
            normal, corners = unit(facing[p]), points[sorted({c for i in mine for c in shape.simplices[i]})]
            middle = corners.mean(0)
            corners = corners - np.outer((corners - middle) @ normal, normal)  # flat, for drawing on
            across = np.cross(normal, (0, 1, 0) if abs(normal[1]) < .9 else (1, 0, 0))
            across, up = unit(across), np.cross(normal, unit(across))
            flat = np.stack([(corners - middle) @ across, (corners - middle) @ up], 1)
            try:
                rim = ConvexHull(flat)
            except Exception:
                continue
            sides.append((normal, corners[rim.vertices] + normal * .15, rim.volume))
        slotted = None
        if vents is not None:
            way = unit(np.array(vents, float))
            slotted = max(range(len(sides)), key=lambda i: sides[i][0] @ way * sides[i][2] ** .3)
        for i, (normal, corners, area) in enumerate(sides):
            inner = shrink(corners, normal, panel) if area >= least else None
            if inner is None:
                continue
            self.outline(inner)
            self.fittings(inner, normal, panel, area, count if i == slotted else 0)
        return self

    def outline(self, corners):
        placed = self.place(corners)
        self.lines += list(zip(placed, np.roll(placed, -1, 0)))

    def fittings(self, corners, normal, panel, area, slots):
        """What sits on a plate: bolts, a seam, a hatch or slots, more of it on larger plates."""
        ends = max(zip(corners, np.roll(corners, -1, 0)), key=lambda e: np.linalg.norm(e[1] - e[0]))
        along = (ends[1] - ends[0]) / np.linalg.norm(ends[1] - ends[0])
        reach = (corners - corners[0]) @ along
        low, high = reach.min(), reach.max()
        middle = corners.mean(0)
        if area > 60:
            for c in corners:
                self.ring(c + (middle - c) / np.linalg.norm(middle - c) * panel * 1.1, normal, .42, 6)
        if slots:
            self.slots(shrink(corners, normal, panel * .8), slots)
            return
        if area > 45:
            # A seam straight across, with a step in it.
            at = corners[0] + along * (low + (high - low) * .62)
            cut = crossing(corners, along, at)
            if cut is not None:
                p, q = cut
                step = along * (high - low) * .07
                m1, m2 = p + (q - p) * .42, p + (q - p) * .58
                placed = self.place([p, m1, m2 + step, q + step * .999])
                self.lines += list(zip(placed, placed[1:]))
        if area > 80:
            spot = corners[0] + along * (low + (high - low) * .36)
            cut = crossing(corners, along, spot)
            if cut is not None:
                p, q = cut
                wide = np.linalg.norm(q - p)
                side = (q - p) / wide
                w, h = min(wide * .26, 4), min((high - low) * .11, 5)
                c = (p + q) / 2
                hatch = [c - side * w - along * h, c + side * w - along * h, c + side * w + along * h * .5, c + side * w * .5 + along * h, c - side * w + along * h]
                self.outline(np.array(hatch))
                for k in (-.45, 0, .45):
                    self.lines.append(tuple(self.place([c - side * w * .6 + along * h * k, c + side * w * .5 + along * h * k])))

    def ring(self, at, normal, r, n):
        side = np.cross(normal, (0, 1, 0) if abs(normal[1]) < .9 else (1, 0, 0))
        side = side / np.linalg.norm(side)
        up = np.cross(normal, side)
        self.outline(np.array([at + side * r * math.cos(2 * math.pi * i / n) + up * r * math.sin(2 * math.pi * i / n) for i in range(n)]))

    def lathe(self, *profile, n=28, teeth=0, bite=0.0, at=(0, 0, 0), axis=(0, 0, 1)):
        """A turned part, which may be hollow. The profile is a closed outline of (distance along axis, radius).
        teeth cuts that many notches, bite deep, into the outermost surface."""
        at, axis = np.array(at, float), np.array(axis, float) / np.linalg.norm(axis)
        side = np.cross(axis, (0, 1, 0) if abs(axis[1]) < .9 else (1, 0, 0))
        side /= np.linalg.norm(side)
        up = np.cross(axis, side)
        if teeth:
            n = teeth * 4
        widest = max(r for _, r in profile)
        count = len(profile)
        points = []
        for z, r in profile:
            for i in range(n):
                cut = bite if teeth and r == widest and i % 4 in (2, 3) else 0
                a = 2 * math.pi * i / n
                points.append(at + axis * z + (side * math.cos(a) + up * math.sin(a)) * (r - cut))
        spin = sum(z0 * r1 - z1 * r0 for (z0, r0), (z1, r1) in zip(profile, profile[1:] + profile[:1]))
        faces, out = [], []
        for k in range(count):
            q = (k + 1) % count
            (z0, r0), (z1, r1) = profile[k], profile[q]
            nz, nr = (r1 - r0, z0 - z1) if spin > 0 else (r0 - r1, z1 - z0)
            for i in range(n):
                j = (i + 1) % n
                faces.append([k * n + i, k * n + j, q * n + j, q * n + i])
                a = 2 * math.pi * (i + .5) / n
                out.append(axis * nz + (side * math.cos(a) + up * math.sin(a)) * nr)
        m, _ = self.stack[-1]
        self.solids.append((self.place(points), faces, np.array(out) @ m.T))

    def washer(self, z, thick, outer, inner, **more):
        self.lathe((z, inner), (z + thick, inner), (z + thick, outer), (z, outer), **more)

    def bolt(self, at, axis=(0, 0, 1), r=1.5, long=6):
        """A hex head, with its threaded end pointing back along axis."""
        self.lathe((0, .01), (r, .01), (r, r), (0, r), n=6, at=at, axis=axis)
        back = [(-long, .01), (0, .01), (0, r * .5)] + [(-long * i / 6, r * (.5 if i % 2 else .38)) for i in range(1, 7)]
        self.lathe(*back, n=10, at=at, axis=axis)

    def spring(self, a, b, r, turns=7, wire=.45):
        a, b = np.array(a, float), np.array(b, float)
        axis = (b - a) / np.linalg.norm(b - a)
        side = np.cross(axis, (0, 1, 0) if abs(axis[1]) < .9 else (1, 0, 0))
        side /= np.linalg.norm(side)
        up = np.cross(axis, side)
        for off in (-wire, wire):
            path = [a + (b - a) * i / (turns * 14) + axis * off + side * r * math.cos(i * math.pi / 7) + up * r * math.sin(i * math.pi / 7) for i in range(turns * 14 + 1)]
            placed = self.place(path)
            self.guides += [(p, q, 1) for p, q in zip(placed, placed[1:])]

    def guide(self, *points):
        """A dashed line that shows how the pieces go back together."""
        points = [np.array(p, float) for p in points]
        for a, b in zip(points, points[1:]):
            count = max(1, int(np.linalg.norm(b - a) / 3.2))
            for i in range(count):
                p, q = self.place([a + (b - a) * i / count, a + (b - a) * (i + .55) / count])
                self.guides.append((p, q, 2))

    def tag(self, at, dx, dy):
        """The next number, in a circle this far from the piece it names."""
        self.tags.append((self.place([at])[0], dx, dy))

    def piston(self, a, b, r=1):
        """A hydraulic ram: a thick sleeve and a thin rod."""
        a, b = np.array(a, float), np.array(b, float)
        half = a + (b - a) * .55
        self.tube(a, half, (0, r), (.9, r), (.9, r * 1.25), (1, r * 1.25), n=12)
        self.tube(half, b, r * .55, n=10)

    def slots(self, corners, count):
        """Parallel cuts across a face, from its longest side to the far one."""
        if corners is None:
            return
        ends = max(zip(corners, np.roll(corners, -1, 0)), key=lambda e: np.linalg.norm(e[1] - e[0]))
        along = (ends[1] - ends[0]) / np.linalg.norm(ends[1] - ends[0])
        reach = (corners - ends[0]) @ along
        for i in range(count):
            at = reach.min() + (reach.max() - reach.min()) * (i + .5) / count
            hits = []
            for p, q in zip(corners, np.roll(corners, -1, 0)):
                a, b = (p - ends[0]) @ along - at, (q - ends[0]) @ along - at
                if a * b < 0:
                    hits.append(p + (q - p) * a / (a - b))
            if len(hits) == 2:
                self.lines.append(tuple(self.place(hits)))

    def tube(self, a, b, *radii, n=20, bore=0):
        """A round part from a to b. Give radii as r or (share of the length, r)."""
        a, b = np.array(a, float), np.array(b, float)
        radii = [r if isinstance(r, tuple) else (i / max(1, len(radii) - 1), r) for i, r in enumerate(radii)]
        if len(radii) == 1:
            radii = [(0, radii[0][1]), (1, radii[0][1])]
        axis = (b - a) / np.linalg.norm(b - a)
        side = np.cross(axis, (0, 1, 0) if abs(axis[1]) < .9 else (1, 0, 0))
        side /= np.linalg.norm(side)
        up = np.cross(axis, side)
        circle = lambda at, r: [a + (b - a) * at + side * r * math.cos(2 * math.pi * i / n) + up * r * math.sin(2 * math.pi * i / n) for i in range(n)]
        self.loft([circle(at, r) for at, r in radii], smooth=True)
        if bore:
            for end in (0, 1):
                points = self.place(circle(end, bore))
                self.lines += list(zip(points, np.roll(points, -1, 0)))

    def fit(p):
        p = np.asarray(p, float)
        return np.stack([(p[..., 0] - middle[0]) * size + 104, 104 - (p[..., 1] - middle[1]) * size, p[..., 2] * size], -1)

    side = 208 * DOTS
    depth = np.full((side, side), -1e9)
    edges = []
    for points, faces, out in solids:
        points = fit(points)
        center = points.mean(0)
        normals, shared = [], {}
        for index, face in enumerate(faces):
            corners = points[face]
            normal = sum(np.cross(corners[i] - corners[0], corners[i + 1] - corners[0]) for i in range(1, len(face) - 1))
            normal = normal / (np.linalg.norm(normal) or 1)
            if normal @ ((corners.mean(0) - center) if out is None else out[index] * (1, -1, 1)) < 0:
                normal = -normal
            normals.append(normal)
            for a, b in zip(face, face[1:] + face[:1]):
                shared.setdefault((min(a, b), max(a, b)), []).append(index)
            for i in range(1, len(face) - 1):
                shade(depth, corners[0], corners[i], corners[i + 1])
        for (a, b), sides in shared.items():
            if len(sides) != 2 or np.linalg.norm(points[a] - points[b]) < 1e-6:
                continue
            n0, n1 = normals[sides[0]], normals[sides[1]]
            if n0[2] <= 1e-6 and n1[2] <= 1e-6:
                continue
            if (n0[2] > 1e-6) != (n1[2] > 1e-6):
                edges.append((0, points[a], points[b]))
            elif n0 @ n1 < (math.cos(math.radians(CREASE))):
                edges.append((1, points[a], points[b]))
    for a, b in m.lines:
        edges.append((2, fit(view @ a), fit(view @ b)))
    for a, b, weight in m.guides:
        edges.append((weight + 3, fit(view @ a), fit(view @ b)))

    # The deepest of each dot's neighbours, so an outline is not hidden by its own solid.
    pad = np.pad(depth, 1, constant_values=-1e9)
    near = np.min([pad[1 + i:side + 1 + i, 1 + j:side + 1 + j] for i in (-1, 0, 1) for j in (-1, 0, 1)], 0)

    seen = []
    for weight, a, b in edges:
        count = max(2, int(np.linalg.norm((b - a)[:2]) * 5))
        t = np.linspace(0, 1, count)
        p = a + (b - a) * t[:, None]
        x, y = (np.clip((p[:, i] * DOTS).astype(int), 0, side - 1) for i in (0, 1))
        if weight >= 3:  # a guide or a spring: in the air, and hidden only by what is in front
            weight -= 3
            shown = p[:, 2] + .2 >= depth[y, x]
        elif weight == 2:  # on a surface: not behind one, and not hanging in the air past its edge
            shown = np.abs(p[:, 2] - depth[y, x]) < max(1.2, .9 * size)
        else:
            shown = p[:, 2] + .5 >= near[y, x]
        start = None
        for i in range(count + 1):
            if i < count and shown[i]:
                start = i if start is None else start
            elif start is not None:
                if i - 1 > start:
                    seen.append((weight, p[start, :2], p[i - 1, :2]))
                start = None
    strokes = chain(seen, finest)
    for number, (at, dx, dy) in enumerate(m.tags, 1):
        strokes += balloon(fit(view @ at)[:2], dx, dy, number)
    return strokes


DIGITS = {
    '1': [(0, 1.5), (1.4, 0), (1.4, 6)], '2': [(0, 1), (1, 0), (3, 0), (4, 1), (4, 2.4), (0, 6), (4, 6)],
    '3': [(0, 0), (4, 0), (1.8, 2.4), (3, 2.4), (4, 3.6), (4, 5), (3, 6), (0, 6)], '4': [(3, 6), (3, 0), (0, 4.2), (4.2, 4.2)],
    '5': [(4, 0), (.4, 0), (0, 2.6), (3, 2.6), (4, 3.6), (4, 5), (3, 6), (0, 6)], '6': [(3.6, 0), (1.4, 0), (0, 3), (0, 5), (1, 6), (3, 6), (4, 5), (4, 3.8), (3, 2.8), (.2, 2.8)],
    '7': [(0, 0), (4, 0), (1.4, 6)], '8': [(1, 2.8), (.2, 1.8), (.2, .8), (1, 0), (3, 0), (3.8, .8), (3.8, 1.8), (3, 2.8), (1, 2.8), (0, 3.8), (0, 5), (1, 6), (3, 6), (4, 5), (4, 3.8), (3, 2.8)],
    '9': [(3.8, 3.2), (1, 3.2), (0, 2.2), (0, 1), (1, 0), (3, 0), (4, 1), (4, 3), (2.6, 6), (.4, 6)],
}


def balloon(at, dx, dy, number):
    """A numbered circle and the line from it to its piece."""
    r = 6.2
    middle = np.clip(at + (dx, dy), 4 + r, 204 - r)
    reach = np.linalg.norm(middle - at)
    edge = middle + (at - middle) * r / reach
    digit = np.array(DIGITS[str(number)], float)
    digit = middle + (digit - (digit.min(0) + digit.max(0)) / 2)
    circle = [middle + r * np.array((math.cos(i * math.pi / 10), math.sin(i * math.pi / 10))) for i in range(21)]
    dot = [at + .9 * np.array((math.cos(i * math.pi / 3), math.sin(i * math.pi / 3))) for i in range(7)]
    tenths = lambda points: [tuple(int(round(v * 10)) for v in p) for p in points]
    return [(1, tenths(circle)), (1, tenths([at, edge])), (0, tenths(dot)), (0, tenths(digit))]


def shade(depth, a, b, c):
    a, b, c = (np.array([p[0] * DOTS, p[1] * DOTS, p[2]]) for p in (a, b, c))
    x0, y0 = np.floor(np.min([a, b, c], 0)[:2]).astype(int)
    x1, y1 = np.ceil(np.max([a, b, c], 0)[:2]).astype(int)
    area = (b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1])
    if abs(area) < 1e-9:
        return
    ys, xs = np.mgrid[y0:y1 + 1, x0:x1 + 1]
    px, py = xs + .5, ys + .5
    u = ((px - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (py - a[1])) / area
    v = ((b[0] - a[0]) * (py - a[1]) - (px - a[0]) * (b[1] - a[1])) / area
    inside = (u >= 0) & (v >= 0) & (u + v <= 1)
    z = a[2] + u * (b[2] - a[2]) + v * (c[2] - a[2])
    part = depth[y0:y1 + 1, x0:x1 + 1]
    part[inside] = np.maximum(part[inside], z[inside])


def chain(pieces, finest):
    """Joins pieces that meet end to end, and drops repeats and specks."""
    strokes, taken = [], set()
    for weight in (0, 1, 2):
        ends, items = {}, []
        for w, a, b in pieces:
            a, b = (tuple(int(round(v * 10)) for v in p) for p in (a, b))
            key = (min(a, b), max(a, b))
            if w != weight or a == b or key in taken:
                continue
            taken.add(key)
            ends.setdefault(a, []).append(len(items))
            ends.setdefault(b, []).append(len(items))
            items.append((a, b))
        used = [False] * len(items)
        for i, (a, b) in enumerate(items):
            if used[i]:
                continue
            used[i] = True
            line = [a, b]
            for _ in range(2):
                while True:
                    following = next((j for j in ends[line[-1]] if not used[j]), None)
                    if following is None:
                        break
                    used[following] = True
                    p, q = items[following]
                    line.append(q if p == line[-1] else p)
                line.reverse()
            line = straighten(line)
            if sum(math.dist(p, q) for p, q in zip(line, line[1:])) >= finest * 10:
                strokes.append((weight, line))
    return strokes


def straighten(line):
    kept = [line[0]]
    for i in range(1, len(line) - 1):
        (ax, ay), (bx, by), (cx, cy) = kept[-1], line[i], line[i + 1]
        far = math.hypot(cx - ax, cy - ay)
        if far == 0 or abs((cx - ax) * (by - ay) - (cy - ay) * (bx - ax)) / far > 1.2:
            kept.append(line[i])
    return kept + [line[-1]]


FIGURES = [
    ('THRUSTER', thruster, -42, 36, 1.0),
    ('KNEE MOTOR', joint, -42, 34, 1.0),
    ('RIFLE', gun, -46, 32, 1.0),
    ('HEAD UNIT', helmet, -40, 20, 1.0),
    ('LAUNCHER', launcher, -44, 22, 1.0),
]

if __name__ == '__main__':
    target = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'src', 'mechs.txt')
    with open(target, 'w', newline='\n') as file:
        for name, build, yaw, pitch, finest in FIGURES:
            strokes = draw(build, yaw, pitch, finest)
            file.write('= ' + name + '\n')
            for weight, line in strokes:
                file.write(str(weight) + ' ' + ' '.join('%d,%d' % (x - 1040, y - 40) for x, y in line) + '\n')
            print(name, len(strokes), 'strokes')
