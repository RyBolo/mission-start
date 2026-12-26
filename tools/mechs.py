"""Draws src/mechs.txt: each mech part is modelled in 3D here, then turned into the lines you would see.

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

    def slats(self, n=4, u0=.25, v0=.2, u1=.75, v1=.8):
        for i in range(n):
            u = u0 + (u1 - u0) * i / max(1, n - 1)
            self.path((u, v0), (u, v1))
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
    n, lines = len(corners), []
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
        self.solids.append((points, faces, smooth))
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
        self.solids.append((self.place(points), [list(t) for t in shape.simplices], False))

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

    def joint(self, at, r, wide, axis=(1, 0, 0)):
        at, axis = np.array(at, float), np.array(axis, float)
        self.tube(at - axis * wide / 2, at + axis * wide / 2, (0, r * .8), (.12, r), (.88, r), (1, r * .8), bore=r * .45)


# --- The parts, at about the size they have on the whole mech, which faces +z. ---

def head(m):
    m.tube((0, -9, -3), (0, 3, -2), 3, 2.6)
    for y in (-8, -6, -4):
        m.tube((0, y, -3), (0, y + 1, -3), 3.9)
    for s in (1, -1):
        m.piston((s * 5, -9, -1), (s * 3.4, 1, -2), .9)
    m.hull((0, 6, 11), (4.6, 7, 5), (6, 8, -3), (4.4, 6, -10), (0, 13, 1), (3, 12.6, -5), (0, 11, -13), (4, 1, -7), (5, 3, 3), (0, 3, 8), both=True)
    # The brow: a long peak over the eyes.
    m.hull((0, 8.6, 16), (7.2, 11.4, 2), (5.4, 13.4, -3), (0, 13.6, 3), (0, 7.8, 13), (7, 9.6, 1), both=True, panel=.9, least=12)
    m.hull((0, 7.6, 12.6), (6, 9, 3.4), (6, 7.2, 3.6), (0, 5.6, 12), (0, 6, 4), both=True, panel=.6, least=6)
    # Jaw and cheeks.
    m.hull((0, -3.4, 14), (0, 4, 11.6), (3.2, 4, 7.6), (2.4, -2, 8.6), (4.2, 3, 0), (3, -2.4, 0), both=True, panel=.7, least=8, vents=(1, 0, 1), count=4)
    for s in (1, -1):
        with m.push(scale=(s, 1, 1)):
            m.hull((4, 5.4, 9.4), (7.8, 7.4, 0), (4.8, -2.6, 9), (7.2, -1, -3), (6, 1, -8), (5, 7, 3), (7, 8, -6), panel=.8, least=10, vents=(1, 0, .4), count=4)
            m.hull((6, 10, 1), (7.6, 9, -3), (6, 5, -4), (5.4, 9, -7), (9, 22, -14), panel=.6, least=10)
            m.joint((7.2, 4.6, -3), 2, 1.6)
    m.box((0, 14, -3), (2.6, 4.5, 13), .3, .2, (.7, .6), (0, -3))['right'].path((.1, .4), (.9, .4))


def core(m):
    m.hull((0, -4, 5), (4.4, -4, 2), (5.6, 8, 5), (0, 8, 8), (4.4, -4, -5), (6, 8, -7), both=True, vents=(0, 0, 1), count=4)
    for s in (1, -1):
        m.piston((s * 7, -4, 2), (s * 9, 11, 3), 1.2)
        m.piston((s * 6, -4, -5), (s * 10, 12, -6), 1.2)
    # The chest: wide at the top, running to a prow at the front.
    m.hull((0, 15, 17), (8, 22, 11), (18, 28, 3), (19, 31, -7), (12, 34, -9), (5, 32, 4), (0, 30, 8), (14, 13, -9), (6, 5, 4), (0, 4, 6), (6, 5, -9), both=True)
    m.hull((0, 16, 23), (5, 24, 14), (3.6, 32, 5), (0, 32.6, 6), (3, 8, 12), (0, 5, 13), both=True, panel=1, least=16, vents=(1, .2, 1), count=6)
    m.hull((0, 24, 19.5), (1.6, 27, 14), (0, 30, 11), (1.4, 21.5, 18), both=True, panel=.5, least=5)
    for s in (1, -1):
        with m.push(scale=(s, 1, 1)):
            m.hull((6.4, 24, 14.5), (19, 31, 6), (19, 24, 7), (8, 15, 13), (8, 25, 3), (18, 27, -2), vents=(.3, 0, 1), count=7, panel=1)
            m.hull((4, 12, 13.4), (15, 17, 6), (12, 8, 5), (3, 4, 9), (11, 11, -5), panel=.9, least=14, vents=(.5, -.4, 1), count=4)
            m.hull((13, 15, 4), (17, 21, 0), (13, 9, -6), (18, 14, -10), (12, 18, -8), panel=.9, least=14)
            m.hull((5, 32, 5), (14, 34, 0), (8, 33, -9), (12, 34, -9), (12, 39, -11), panel=.9, least=14)
            m.joint((19, 25, -2), 5.4, 5)
            # Boosters, and the blades above them.
            m.hull((3, 12, -8), (14, 14, -8), (15, 31, -8), (4, 34, -8), (6, 31, -21), (13, 28, -20), (10, 12, -17), vents=(1, 0, -.3), count=6)
            m.tube((9, 15, -15), (10, 4, -23), (0, 2.6), (.35, 3), (1, 5), bore=3.8)
            m.tube((12, 24, -16), (17, 17, -27), (0, 1.8), (.35, 2.2), (1, 3.8), n=16, bore=2.8)
            m.hull((8, 32, -13), (13, 26, -14), (15, 31, -17), (9, 28, -20), (18, 43, -27), (14, 44, -26), panel=1, least=18)


def arm(m):
    """The right arm. Its shoulder joint is at the origin."""
    m.joint((-1, 0, 0), 5, 8)
    # Shoulder armour: a wide wedge over a squarer plate.
    m.hull((-4, 9, 9), (-4, 9, -9), (9, 14, 7), (9, 14, -8), (18, 13, -5), (17, 9, 6), (10, 3, 14), (18, 0, 7), (18, 1, -9), (0, -3, 9), (0, -3, -10), (9, 2, -13), vents=(.5, 0, 1), count=6)
    m.hull((9, 5, 11), (18, 5, 7), (19, 4, -7), (10, -7, 9), (19, -13, 4), (18, -12, -6), (11, -7, -9), (11, 4, -10), panel=1.1, vents=(1, 0, 0), count=6)
    m.box((6, -13, 0), (7, 14, 8), .35)['front'].rect(.2, .2, .8, .8).path((.2, .5), (.8, .5))
    m.tube((9.7, -7, 2.4), (9.7, -19, 2.4), .9, n=10)
    m.joint((6, -22, 0), 4.6, 10)
    with m.push((6, -22, 0), (-22, 0, 0)):
        fore = m.box((0, -16, 1), (10, 25, 11), .4, .12, (1.25, 1.35))
        fore['right'].rect(.12, .08, .88, .7, .12).path((.12, .4), (.88, .5)).vents(3, .28, .16, .72, .3).ring(.5, .82, 1.4).bolts(.06, .4)
        fore['front'].rect(.15, .1, .85, .6, .15).vents(5, .28, .7, .72, .92).path((.5, .1), (.5, .6))
        m.hull((5, 0, 6), (8, -1, 0), (6, 0, -8), (9.5, -10, 1), (7, -26, 6), (6, -14, 8), (6, -22, -4), (6, 7, -12), panel=.9, least=14, vents=(1, 0, 0), count=6)
        m.box((0, -30, 1), (8, 4, 8), .3)['front'].slats(4, .2, .2, .8, .8)
        m.box((0, -34, 1), (7, 6, 8), .3, .15)['right'].rect(.15, .2, .85, .8)
        for i in range(4):
            m.box((3, -37.4, -1.8 + i * 1.9), (2, 4.4, 1.5), .2, .15)
            m.box((1.4, -39.6, -1.8 + i * 1.9), (3.4, 1.7, 1.5), .2, .15)
        m.box((-3, -35.4, 4), (2, 5, 2), .2, .15, rot=(-20, 0, 20))


def leg(m):
    """The right leg. Its hip joint is at the origin and its foot 95 below."""
    m.joint((0, 0, 0), 6, 9)
    with m.push(rot=(-16, 0, 4)):
        thigh = m.box((2, -18, 1), (12.5, 30, 14), .45, .12, (1.25, 1.25))
        thigh['right'].rect(.12, .1, .88, .9, .12).path((.12, .55), (.45, .55), (.55, .45), (.88, .45)).ring(.5, .74, 2.2).ring(.5, .74, 1.1).vents(4, .25, .18, .75, .34).bolts(.05, .5)
        thigh['front'].rect(.14, .08, .86, .92, .14).path((.14, .62), (.86, .62)).slats(5, .28, .7, .72, .84).path((.5, .08), (.5, .62))
        m.box((2, -15, 10), (9, 18, 4), .4, .2, (.9, .8))['front'].rect(.2, .1, .8, .9).vents(4, .3, .2, .7, .5)
        m.joint((2, -36, 0), 6.4, 15)
    with m.push((4.5, -34, 9), (17, 0, 0)):
        # A knee guard that points up, over a shin that narrows to the ankle.
        m.hull((-5, -4, 5), (5, -4, 5), (-6, 3, 4), (6, 3, 4), (-2, 11, 10), (2, 11, 10), (0, -10, 10), (0, 1, 13), panel=.9, least=12, vents=(0, 0, 1), count=3)
        shin = m.box((0, -24, 0), (11.5, 38, 12), .42, .08, (1.42, 1.6), (0, -2))
        shin['right'].rect(.1, .06, .9, .62, .1).rect(.2, .68, .8, .92, .06).path((.1, .3), (.4, .3), (.55, .42), (.9, .42)).vents(5, .25, .1, .75, .24).ring(.7, .52, 1.4).bolts(.05, .5)
        shin['front'].rect(.14, .06, .86, .6, .12).path((.14, .34), (.4, .34), (.5, .26), (.6, .34), (.86, .34)).vents(5, .26, .68, .74, .86)
        guard = m.box((0, -24, 7.4), (6.5, 28, 5), .5, .2, (1.35, .8), (0, 1.5))
        guard['front'].rect(.16, .06, .84, .94, .12).path((.5, .06), (.5, .4)).ring(.5, .74, 1.4).vents(3, .3, .48, .7, .6)
        m.hull((7, -5, 5), (9, -14, 5), (6, -36, 2), (8, -10, -8), (9.6, -16, -5), (9, 2, -14), (7, -28, -6), panel=1, least=16, vents=(1, 0, .2), count=6)
        m.tube((0, -16, -11), (0, -30, -13), (0, 2.6), (.4, 3), (1, 4), bore=2.8)
        m.tube((-4.5, -40, -5), (-4.5, -50, -3), 1.1, n=10)
        m.tube((4.5, -40, -5), (4.5, -50, -3), 1.1, n=10)
    with m.push((4.5, -83, -4.5)):
        m.joint((0, 1, 0), 4.6, 13)
        toe = m.box((0, -6.5, 8), (14, 9, 20), .5, .15, (.7, .5), (0, -5))
        toe['front'].rect(.15, .15, .85, .8).path((.38, .15), (.38, .8)).path((.62, .15), (.62, .8))
        toe['right'].rect(.12, .18, .85, .8, .1).vents(3, .3, .35, .65, .65)
        toe['top'].rect(.15, .1, .85, .9).vents(3, .25, .3, .75, .6)
        for x in (-1, 1):  # two wedge toes
            m.hull((x * .6, -11, 14), (x * 6.6, -11, 14), (x * .6, -5, 15), (x * 6, -5, 14), (x * 2, -11, 27), (x * 5, -11, 26), (x * 3.4, -8.6, 25), panel=.7, least=9)
        m.box((0, -8, -8), (11, 6, 11), .35, .15, (.8, .8), (0, 2))['right'].rect(.2, .2, .8, .8)
        m.box((8.6, -3, 3), (3, 8, 10), .3, .2, (.8, .8))['right'].rect(.2, .2, .8, .8).ring(.5, .5, 1.5)


def hips(m):
    m.tube((0, 4, 0), (0, 13, 0), 7, 6)
    for y in (6, 8, 10):
        m.tube((0, y, 0), (0, y + 1, 0), 7.6)
    m.box((0, 1, 0), (18, 10, 14), .4, .12)['front'].rect(.15, .15, .85, .85)
    front = m.box((0, -5, 8), (9, 17, 5), .45, .15, (1.5, 1.2), (0, -1))
    front['front'].rect(.16, .08, .84, .9, .15).ring(.5, .7, 1.5).vents(3, .34, .2, .66, .42)
    for s in (1, -1):
        with m.push(scale=(s, 1, 1)):
            skirt = m.box((10, -1, 8), (9, 13, 4), .3, .15, (1.1, 1), rot=(-10, 14, 0))
            skirt['front'].rect(.14, .12, .86, .88, .14).path((.14, .4), (.86, .4)).bolts(.24, .4)
            side = m.box((19.5, -1, 0), (4, 15, 13), .3, .2, (.8, .9), rot=(0, 0, 10))
            side['right'].rect(.12, .1, .88, .9, .12).vents(4, .25, .2, .75, .5).ring(.5, .72, 1.4)


def rifle(m):
    """Points along +z, with its grip at the origin."""
    side = dict(both=True, panel=.8, least=12)
    m.hull((2.6, 2, -10), (2.6, 9, -9), (3, 10.4, 6), (3, 1, 8), (2.4, 11, 24), (2, 3, 30), (0, 12.6, 4), (0, 0, 10), vents=(1, 0, 0), count=8, **side)
    m.hull((2.2, 10.4, 16), (2.6, 8, 40), (2, 3, 26), (1.4, 4, 44), (0, 11.4, 34), (0, 9, 48), vents=(1, 0, 0), count=9, **side)
    m.hull((1, 3.4, 22), (1.4, 2, 40), (0, -3, 38), (0, 1, 52), (.8, 4, 44), (0, 4, 50), **side)  # the bayonet
    m.tube((0, 7.4, 42), (0, 7.4, 78), 1.3, n=14)
    for z in (50, 54, 58):
        m.tube((0, 7.4, z), (0, 7.4, z + 1.6), 2, n=12)
    m.hull((1.6, 9.4, 68), (1.6, 5.4, 70), (2, 9.6, 80), (2, 5.2, 80), (1, 10.2, 86), (1, 4.6, 83), **side)
    m.hull((1.7, 12, -2), (1.7, 16.4, 0), (1.2, 18, 9), (1.7, 13, 19), (1.2, 16, 18), **side)
    m.tube((0, 14.6, 17), (0, 14.6, 21), 1.7, 2.1, n=14, bore=1.4)
    m.hull((1.8, 2, 11), (1.8, 2, 20), (1.6, -15, 6), (1.6, -13, 0), (1.8, -7, 15), vents=(1, 0, 0), count=6, **side)
    m.hull((1.6, 2, -3), (1.6, 2, 3), (1.4, -11, -6), (1.4, -12, -2), **side)
    m.hull((2.2, 9, -8), (2.2, 3, -8), (2, 10.6, -26), (2, -3, -32), (1.6, 8, -36), (2, 2, -18), vents=(1, 0, 0), count=6, **side)


def missiles(m):
    """A launcher that faces +z."""
    pod = m.box((0, 12, 0), (28, 26, 30), .18, .06)
    pod['right'].rect(.08, .1, .92, .9, .07).path((.08, .6), (.4, .6), (.48, .5), (.92, .5)).vents(5, .14, .2, .34, .5).ring(.7, .72, 2.4).ring(.7, .72, 1.3).rect(.55, .18, .85, .4).bolts(.04, .55)
    pod['top'].rect(.1, .08, .9, .92, .07).path((.5, .08), (.5, .92)).vents(4, .18, .55, .42, .75).vents(4, .58, .55, .82, .75)
    pod['front'].rect(.03, .03, .97, .97)
    for x in (-8, 0, 8):
        for y in (4.4, 12, 19.6):
            m.tube((x, y, 13), (x, y, 17), (0, 3.6), (.7, 3.6), (1, 3.2), n=18, bore=2.5)
            m.tube((x, y, 16.5), (x, y, 18.8), 1.7, .3, n=12)
    m.hull((13, 26, 17), (14, 25, 4), (12, 30, 5), (0, 28, 21), (0, 32, 6), (12, 28, -8), (0, 30, -10), both=True, panel=1.2, vents=(0, 1, 0), count=7)
    for s in (1, -1):
        with m.push(scale=(s, 1, 1)):
            m.hull((14, 20, 12), (18, 14, 13), (14, 3, 11), (19, 15, -8), (15, 5, -11), (18, 21, -19), (15, 21, -17), panel=1.1, vents=(1, 0, .2), count=6)
    m.joint((0, -4, -3), 5, 16)
    m.box((0, -9, -4), (13, 7, 15), .3, .15, (.85, .85))['right'].rect(.12, .2, .88, .8).bolts(.2, .5)
    m.tube((0, 12, -14), (0, 12, -20), (0, 7), (.3, 6), (1, 4))


def cannon(m):
    """A long back gun that points along +z."""
    m.hull((4, 4, 12), (5, 0, 8), (3, -5, 10), (5, 5, -10), (3, -4, -12), (0, 8, -18), (0, 6, 16), both=True, vents=(1, 0, 0), count=6)
    m.hull((2, 3.4, 8), (2.4, -2, 10), (1, 1.6, 40), (1, -1, 38), (0, 4.4, 30), both=True, vents=(1, 0, 0), count=8, panel=.7, least=12)
    m.tube((0, .6, 32), (0, .6, 66), 1.2, n=12)
    m.hull((1.8, 2.4, 58), (1.8, -1.4, 58), (2.4, 3, 68), (2.4, -2, 68), (1, 4, 75), (1, -2.6, 73), both=True, panel=.6, least=9)


def stand(m):
    with m.push((0, 93, 0), scale=(1.2, 1, 1.2)):
        hips(m)
    for s, stride in ((1, 5), (-1, -6)):
        with m.push((s * 13, 91, 0), (stride, s * 13, s * 10), (s * 1.28, .96, 1.24)):
            leg(m)


def frame(m):
    stand(m)
    with m.push((0, 107, 0), (4, 0, 0), (1.34, 1.04, 1.24)):
        core(m)
    with m.push((0, 143, 7), (5, 6, 0), (1.18,) * 3):
        head(m)
    for s in (1, -1):
        with m.push((s * 28, 133, 0), (0, s * 5, s * 10), (s * 1.24, 1.02, 1.2)):
            arm(m)
    with m.push((51, 77, 26), (12, 0, 0), (1.2,) * 3):
        rifle(m)
    for s in (1, -1):  # what holds the back weapons
        m.tube((s * 14, 130, -20), (s * 40, 146, -26), 3, n=12)
    with m.push((-46, 152, -26), (-8, 0, 0), (.72,) * 3):
        missiles(m)
    with m.push((46, 152, -26), (-22, 0, 0), (1.3, 1.3, .85)):
        cannon(m)


def legs(m):
    stand(m)


# --- From solids to the lines that can be seen. ---

DOTS = 8  # depth picture resolution, in dots a unit


def draw(build, yaw, pitch, finest):
    m = Model()
    build(m)
    view = turn(rx=pitch) @ turn(ry=yaw)
    solids = [(points @ view.T, faces, smooth) for points, faces, smooth in m.solids]
    everything = np.concatenate([p for p, _, _ in solids])
    low, high = everything[:, :2].min(0), everything[:, :2].max(0)
    size = min(196 / (high[0] - low[0]), 200 / (high[1] - low[1]))
    middle = (low + high) / 2

    def fit(p):
        p = np.asarray(p, float)
        return np.stack([(p[..., 0] - middle[0]) * size + 104, 104 - (p[..., 1] - middle[1]) * size, p[..., 2] * size], -1)

    side = 208 * DOTS
    depth = np.full((side, side), -1e9)
    edges = []
    for points, faces, smooth in solids:
        points = fit(points)
        center = points.mean(0)
        normals, shared = [], {}
        for index, face in enumerate(faces):
            corners = points[face]
            normal = sum(np.cross(corners[i] - corners[0], corners[i + 1] - corners[0]) for i in range(1, len(face) - 1))
            normal = normal / (np.linalg.norm(normal) or 1)
            if normal @ (corners.mean(0) - center) < 0:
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

    # The deepest of each dot's neighbours, so an outline is not hidden by its own solid.
    pad = np.pad(depth, 1, constant_values=-1e9)
    near = np.min([pad[1 + i:side + 1 + i, 1 + j:side + 1 + j] for i in (-1, 0, 1) for j in (-1, 0, 1)], 0)

    seen = []
    for weight, a, b in edges:
        count = max(2, int(np.linalg.norm((b - a)[:2]) * 5))
        t = np.linspace(0, 1, count)
        p = a + (b - a) * t[:, None]
        x, y = (np.clip((p[:, i] * DOTS).astype(int), 0, side - 1) for i in (0, 1))
        if weight == 2:  # on a surface: not behind one, and not hanging in the air past its edge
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
    return chain(seen, finest)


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
    ('FRAME', frame, -30, 6, 1.6),
    ('HEAD', head, -42, 8, 1.2),
    ('CORE', core, -34, 10, 1.2),
    ('LEGS', legs, -34, 8, 1.4),
    ('RIFLE', rifle, -64, 14, 1.0),
    ('MISSILES', missiles, -40, 14, 1.2),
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
