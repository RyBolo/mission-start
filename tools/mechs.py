"""Draws src/mechs.txt: each mech part is modelled in 3D here, then turned into the lines you would see.

Only needed to change the drawings:  python tools/mechs.py   (needs numpy)

A line in mechs.txt is a weight (0 outline, 1 edge, 2 fine detail), then x,y pairs in tenths,
with x from -1000 to 1000 and y from 0 to 2000.
"""
import math
import os
import numpy as np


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


# --- The parts, at the size they have on the whole mech, which stands on y = 0 and faces +z. ---

def head(m):
    m.tube((0, -5, 0), (0, 2, 0), 4.2, 3.4)
    m.box((0, 1, 1), (11, 4, 11), .4)['front'].slats(5, .2, .2, .8, .8)
    skull = m.box((0, 8, -1), (12, 11, 14), .45, .12, (.78, .8), (0, -1))
    skull['right'].rect(.15, .15, .8, .8, .15).vents(3, .3, .3, .65, .55).bolts(.08, .35)
    skull['left'].rect(.15, .15, .8, .8, .15)
    m.box((0, 7.6, 6.2), (9.4, 2.6, 2.6), .3, .1)['front'].path((.05, .5), (.95, .5)).ring(.3, .5, .8).ring(.7, .5, .8)
    m.box((0, 11, 5), (11, 3, 6), .4, .15, (.8, .7), (0, -1.6))['front'].path((.5, 0), (.5, 1)).path((.2, 0), (.3, 1)).path((.8, 0), (.7, 1))
    m.box((0, 3.4, 6.4), (6.4, 5, 4), .5, .15, (1.2, 1), (0, .8))['front'].vents(4, .2, .2, .8, .8)
    m.box((0, 15, -1.5), (2.6, 4.5, 11), .3, .2, (.7, .6), (0, -2))['right'].path((.1, .4), (.9, .4))
    for s in (1, -1):
        with m.push(scale=(s, 1, 1)):
            m.box((7, 7, 0), (3.2, 8, 8), .35, .15, (.8, .8), rot=(0, 0, -6))['right'].rect(.2, .2, .8, .8).ring(.5, .5, 1.5).bolts(.1, .3)
            m.box((4.6, 3, 5), (3, 5, 5.5), .4, .15, (1, .8), rot=(0, 18, 0))['right'].vents(3, .2, .3, .8, .7)
    m.box((8.6, 15, -3), (1, 13, 2.4), .3, .1, (.5, .4), (.8, -3))['right'].path((.5, .05), (.5, .95))
    m.tube((-8, 9, -2), (-8.8, 21, -5), .45, .2, n=8)


def core(m):
    m.box((0, 2, 0), (20, 9, 15), .4, .1, (1.15, 1.1))['front'].slats(6, .15, .2, .85, .8)
    chest = m.box((0, 20, 0), (33, 27, 21), .45, .1, (.96, .9), (0, -1))
    chest['right'].rect(.12, .12, .88, .9, .12).vents(5, .25, .5, .75, .78).ring(.5, .28, 2.4).ring(.5, .28, 1.2).bolts(.06, .5)
    chest['left'].rect(.12, .12, .88, .9, .12)
    chest['top'].rect(.1, .1, .9, .9).ring(.5, .45, 5)
    hatch = m.box((0, 21, 11), (14, 19, 8), .5, .14, (1.25, .75), (0, -2.4))
    hatch['front'].rect(.14, .08, .86, .9, .16).path((.14, .5), (.36, .5), (.44, .4), (.56, .4), (.64, .5), (.86, .5)).ring(.5, .68, 1.6).ring(.5, .68, .9).vents(3, .34, .14, .66, .3)
    hatch['right'].path((.2, .1), (.8, .9)).path((.2, .4), (.8, .95))
    m.box((0, 7.5, 9), (12, 9, 9), .45, .14, (1.15, 1.1), (0, 1))['front'].rect(.15, .15, .85, .85).vents(3, .3, .3, .7, .7)
    for s in (1, -1):
        with m.push(scale=(s, 1, 1)):
            vent = m.box((11.6, 25, 9.6), (8.6, 12, 7), .3, .12, (1, .7), (0, -1.6), rot=(0, 16, 0))
            vent['front'].rect(.12, .1, .88, .9).vents(6, .2, .2, .8, .8, -.06)
            vent['right'].rect(.2, .15, .8, .85)
            m.box((11, 12, 8.4), (8, 10, 7), .35, .14, (1.1, 1.1), rot=(0, 14, 0))['front'].rect(.15, .15, .85, .85, .15).bolts(.26, .4)
            m.box((10, 34.6, -1), (9, 4, 15), .3, .15, (.8, .85))['top'].rect(.15, .1, .85, .6).vents(3, .25, .7, .75, .9)
            m.joint((18, 25, -1), 6, 5)
            thrust = m.box((8, 24, -14), (11, 20, 9), .3, .1, (.85, 1))
            thrust['right'].rect(.15, .1, .85, .6).vents(4, .25, .7, .75, .9)
            m.tube((8, 13, -16), (8, 6, -19), (0, 3), (.3, 3.4), (1, 4.6), bore=3.4)
            m.tube((13.5, 31, -12), (16, 36, -14), 1.3, 1.3, n=10, bore=.7)
    m.box((0, 34, 3), (12, 4, 9), .4, .2, (.8, .8))['front'].vents(2, .2, .35, .8, .65)


def arm(m):
    """The right arm. Its shoulder joint is at the origin."""
    m.joint((-1, 0, 0), 5, 8)
    pad = m.box((7, 3, 0), (16, 17, 21), .3, .12, (.72, .8), (-1, 0), rot=(0, 0, -8))
    pad['right'].rect(.1, .1, .9, .88, .12).path((.1, .42), (.4, .42), (.5, .3), (.9, .3)).ring(.68, .64, 2).vents(3, .2, .56, .45, .76).bolts(.05, .5)
    pad['front'].rect(.12, .1, .88, .88, .12).vents(4, .25, .2, .75, .45).path((.12, .56), (.88, .56)).ring(.5, .72, 1.3)
    pad['top'].rect(.15, .15, .85, .85).path((.5, .15), (.5, .85))
    m.box((9, -5.6, 0), (12, 3, 16), .3, .2)['right'].slats(6, .1, .2, .9, .8)
    m.box((6, -13, 0), (7, 14, 8), .35)['front'].rect(.2, .2, .8, .8).path((.2, .5), (.8, .5))
    m.tube((9.7, -7, 2.4), (9.7, -19, 2.4), .9, n=10)
    m.joint((6, -22, 0), 4.6, 10)
    with m.push((6, -22, 0), (-16, 0, 0)):
        fore = m.box((0, -16, 1), (12, 25, 14), .35, .1, (.8, .85))
        fore['right'].rect(.12, .08, .88, .7, .12).path((.12, .4), (.88, .5)).vents(3, .28, .16, .72, .3).ring(.5, .82, 1.4).bolts(.06, .4)
        fore['front'].rect(.15, .1, .85, .6, .15).vents(5, .28, .7, .72, .92).path((.5, .1), (.5, .6))
        m.box((6.6, -15, 1), (3, 19, 9), .3, .2, (.8, .7))['right'].rect(.18, .1, .82, .9).vents(4, .3, .2, .7, .45).ring(.5, .7, 1.3)
        m.box((0, -30, 1), (8, 4, 8), .3)['front'].slats(4, .2, .2, .8, .8)
        m.box((0, -34, 1), (7, 6, 8), .3, .15)['right'].rect(.15, .2, .85, .8)
        for i in range(4):
            m.box((3, -37.4, -1.8 + i * 1.9), (2, 4.4, 1.5), .2, .15)
            m.box((1.4, -39.6, -1.8 + i * 1.9), (3.4, 1.7, 1.5), .2, .15)
        m.box((-3, -35.4, 4), (2, 5, 2), .2, .15, rot=(-20, 0, 20))


def leg(m):
    """The right leg. Its hip joint is at the origin and its foot 95 below."""
    m.joint((0, 0, 0), 6, 9)
    with m.push(rot=(-9, 0, 4)):
        thigh = m.box((2, -18, 1), (15, 30, 17), .4, .1, (1.05, 1.05))
        thigh['right'].rect(.12, .1, .88, .9, .12).path((.12, .55), (.45, .55), (.55, .45), (.88, .45)).ring(.5, .74, 2.2).ring(.5, .74, 1.1).vents(4, .25, .18, .75, .34).bolts(.05, .5)
        thigh['front'].rect(.14, .08, .86, .92, .14).path((.14, .62), (.86, .62)).slats(5, .28, .7, .72, .84).path((.5, .08), (.5, .62))
        m.box((2, -15, 10), (9, 18, 4), .4, .2, (.9, .8))['front'].rect(.2, .1, .8, .9).vents(4, .3, .2, .7, .5)
        m.joint((2, -36, 0), 6.4, 15)
    with m.push((4.5, -36, 5), (13, 0, 0)):
        knee = m.box((0, 0, 7), (12, 13, 6), .45, .2, (.8, .8))
        knee['front'].rect(.18, .15, .82, .85, .15).ring(.5, .5, 1.8).vents(2, .3, .2, .7, .28)
        shin = m.box((0, -24, 0), (17, 38, 19), .4, .08, (.82, .82), (0, 1))
        shin['right'].rect(.1, .06, .9, .62, .1).rect(.2, .68, .8, .92, .06).path((.1, .3), (.4, .3), (.55, .42), (.9, .42)).vents(5, .25, .1, .75, .24).ring(.7, .52, 1.4).bolts(.05, .5)
        shin['front'].rect(.14, .06, .86, .6, .12).path((.14, .34), (.4, .34), (.5, .26), (.6, .34), (.86, .34)).vents(5, .26, .68, .74, .86)
        guard = m.box((0, -22, 10), (9.5, 28, 5), .5, .2, (1, .7), (0, -1))
        guard['front'].rect(.16, .06, .84, .94, .12).path((.5, .06), (.5, .4)).ring(.5, .74, 1.4).vents(3, .3, .48, .7, .6)
        fin = m.box((9, -23, -4), (4, 26, 11), .3, .2, (.8, .7), (0, -2))
        fin['right'].rect(.15, .08, .85, .92, .1).vents(5, .28, .6, .72, .84).path((.15, .35), (.85, .45))
        m.tube((0, -16, -11), (0, -30, -13), (0, 2.6), (.4, 3), (1, 4), bore=2.8)
        m.tube((-4.5, -40, -5), (-4.5, -50, -3), 1.1, n=10)
        m.tube((4.5, -40, -5), (4.5, -50, -3), 1.1, n=10)
    with m.push((4.5, -84, -4)):
        m.joint((0, 1, 0), 4.6, 13)
        toe = m.box((0, -6.5, 9), (16, 9, 22), .35, .15, (.75, .55), (0, -5))
        toe['front'].rect(.15, .15, .85, .8).path((.38, .15), (.38, .8)).path((.62, .15), (.62, .8))
        toe['right'].rect(.12, .18, .85, .8, .1).vents(3, .3, .35, .65, .65)
        toe['top'].rect(.15, .1, .85, .9).vents(3, .25, .3, .75, .6)
        for x in (-5, 0, 5):
            m.box((x, -9, 21), (4, 4, 6), .3, .2, (.8, .5), (0, -1.5))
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
    body = m.box((0, 6, 8), (6, 9, 34), .3, .1, (.8, .96))
    body['right'].rect(.05, .12, .42, .85, .06).rect(.48, .4, .72, .82, .04).path((.48, .25), (.95, .25)).vents(5, .77, .4, .93, .8).ring(.24, .5, 1.6).bolts(.03, .4)
    body['top'].vents(9, .3, .1, .7, .9)
    m.box((0, 5.4, 31), (5, 6.4, 16), .35, .12, (.8, .95))['right'].rect(.08, .2, .92, .8).slats(7, .16, .32, .84, .68)
    m.tube((0, 6.4, 38), (0, 6.4, 64), (0, 1.5), (.7, 1.5), (.7, 1.5), (1, 1.5), n=14)
    for z in (42, 46, 50):
        m.tube((0, 6.4, z), (0, 6.4, z + 1.4), 2.1, n=14)
    m.tube((0, 6.4, 57), (0, 6.4, 67), (0, 2.2), (.15, 2.7), (.85, 2.7), (1, 2.2), n=14, bore=1.2)
    m.tube((0, 2.8, 30), (0, 2.8, 48), 1.1, n=10, bore=.6)
    m.box((0, 13.4, 9), (3.6, 4.6, 15), .3, .15, (.8, .85))['right'].rect(.1, .2, .9, .8).ring(.75, .5, 1.1).path((.1, .5), (.55, .5))
    m.tube((0, 13.6, 16), (0, 13.6, 20), 1.8, 2.3, n=14, bore=1.6)
    m.box((0, 10.8, 5), (2, 2, 2.4), .2)
    m.box((0, 10.8, 13), (2, 2, 2.4), .2)
    mag = m.box((0, -5.6, 14), (4, 16, 8), .25, .1, (1, 1), (0, -2.4))
    mag['right'].rect(.12, .06, .88, .8).vents(5, .24, .16, .76, .7)
    m.box((0, -3.4, 0), (3.4, 12, 5), .35, .12, (1, 1), (0, 1.6))['right'].vents(5, .2, .15, .8, .75)
    m.box((0, 1.4, 6), (1.2, 1, 9), .2)
    stock = m.box((0, 4.4, -17), (5, 9, 17), .3, .12, (.85, 1))
    stock['right'].rect(.1, .14, .7, .86, .08).vents(3, .2, .35, .6, .65).path((.8, .1), (.8, .9))
    m.box((0, 3, -26.5), (5.6, 13, 3), .3, .15)['right'].vents(4, .2, .15, .8, .85)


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
    lid = m.box((0, 27.5, 12), (27, 2.2, 14), .2, .2, rot=(-38, 0, 0))
    lid['top'].rect(.08, .12, .92, .88).slats(3, .28, .12, .72, .88)
    for x in (-9, 9):
        m.tube((x, 24.6, 9), (x, 30, 14), .8, n=8)
    for s in (1, -1):
        m.box((s * 15.6, 11, -2), (4, 13, 17), .3, .2, (.8, .85))['right' if s > 0 else 'left'].rect(.12, .15, .88, .85, .1).vents(3, .25, .3, .6, .7).ring(.78, .5, 1.2)
    m.joint((0, -4, -3), 5, 16)
    m.box((0, -9, -4), (13, 7, 15), .3, .15, (.85, .85))['right'].rect(.12, .2, .88, .8).bolts(.2, .5)
    m.tube((0, 12, -14), (0, 12, -20), (0, 7), (.3, 6), (1, 4))


def cannon(m):
    """A long back gun that points along +z."""
    m.box((0, 0, 0), (8, 10, 22), .3, .1, (.8, .9))['right'].rect(.1, .15, .9, .85, .1).vents(4, .2, .3, .5, .7).ring(.72, .5, 1.6)
    m.tube((0, 1, 10), (0, 1, 50), (0, 2.6), (.4, 2), (1, 1.8), n=14)
    m.tube((0, 1, 48), (0, 1, 56), (0, 2.4), (.2, 3), (.8, 3), (1, 2.4), n=14, bore=1.4)
    m.box((0, -2.6, 18), (4, 3, 18), .3)['right'].slats(5, .1, .2, .9, .8)


WIDE = (1.32, 1, 1.28)  # the whole mech is stockier than its parts are drawn


def frame(m):
    with m.push(scale=WIDE):
        with m.push((0, 90, 0)):
            hips(m)
        with m.push((0, 102, 0)):
            core(m)
        with m.push((0, 139, 2), (0, 8, 0), (.95, 1.15, .98)):
            head(m)
        for s in (1, -1):
            with m.push((s * 11, 89, 0), (0, s * 8, s * 7), (s, .94, 1)):
                leg(m)
            with m.push((s * 21, 128, -1), (0, 0, s * 9), (s, 1, 1)):
                arm(m)
    for s in (1, -1):  # what holds the back weapons
        m.tube((s * 14, 126, -20), (s * 38, 143, -22), 3.4, n=12)
        m.joint((s * 39, 143, -22), 5.5, 9)
    with m.push((48, 74, 20), (10, 0, 0), (1.15,) * 3):
        rifle(m)
    with m.push((-42, 146, -18), (-6, 0, 0), (.9,) * 3):
        missiles(m)
    with m.push((44, 151, -20), (-24, 0, 0), (1.3, 1.3, 1.05)):
        cannon(m)


def legs(m):
    with m.push(scale=WIDE):
        with m.push((0, 96, 0)):
            hips(m)
        for s in (1, -1):
            with m.push((s * 11, 95, 0), (0, s * 9, s * 7), (s, .94, 1)):
                leg(m)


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
            elif n0 @ n1 < (math.cos(math.radians(24))):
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
        shown = p[:, 2] + .5 >= (depth if weight == 2 else near)[y, x]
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
    ('FRAME', frame, -32, 10, 1.6),
    ('HEAD', head, -34, 12, 1.2),
    ('CORE', core, -34, 14, 1.2),
    ('LEGS', legs, -34, 10, 1.4),
    ('RIFLE', rifle, -68, 16, 1.0),
    ('MISSILES', missiles, -36, 18, 1.2),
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
