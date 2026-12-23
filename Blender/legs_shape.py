"""Balloon thigh / shin shapes (model cm, left side; mirror for right). Rest and fully inflated ellipsoids whose inner walls
face each other: a clear gap at rest, just kissing when inflated."""
import numpy as np
P = 2.3
THIGH = dict(c=np.array([37.0, 101.0, 11.0]), r=np.array([31.5, 34.0, 41.0]))      # rest: inner wall 5.5 cm from the middle
THIGHI = dict(c=np.array([48.5, 106.0, 17.0]), r=np.array([47.8, 43.0, 65.0]))     # inflated: 0.7 cm
SHIN = dict(c=np.array([37.0, 54.0, 0.0]), r=np.array([32.6, 24.0, 34.0]))
SHINI = dict(c=np.array([44.0, 52.0, 3.0]), r=np.array([43.3, 32.0, 53.0]))
def inner(E, y, z, cap):
    """x of the ellipsoid's inner wall at (y, z); cap where it isn't there"""
    q = np.abs((y - E['c'][1]) / E['r'][1]) ** P + np.abs((z - E['c'][2]) / E['r'][2]) ** P
    x = E['c'][0] - E['r'][0] * np.clip(1 - q, 0, 1) ** (1 / P)
    return np.minimum(x, cap)
def smin(a, b, k):
    h = np.clip(0.5 + 0.5 * (b - a) / k, 0, 1); return b * (1 - h) + a * h - k * h * (1 - h)
def smax(a, b, k): return -smin(-a, -b, k)
def crotch(z):
    """height of the crotch arch / tail root underside along the middle"""
    return np.interp(z, [-60, -40, -32, -24, -16, -8, 2, 14, 30, 45], [66, 70.5, 75, 83, 92, 99.5, 104.5, 107.5, 110, 111.5])
