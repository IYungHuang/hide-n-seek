"""Makes the smoke flipbook (8 x 8 frames of 128 px) the smoke particles play: Assets/Resources/Smoke/SmokeSheet.png.

Each frame is a puff rendered from a small 3D volume, so it is lit as a cloud is: a 4D field of noise (time and three axes of space,
1/f^slope spectrum, smooth in all four) bends the outline of a ball and gives it billows; the puff grows, loosens and thins over the
frames. It is ray-marched front to back with single scattering: light from above (shadowed by the smoke above each point), a weaker
light from the viewer's side, and an ambient term dimmed by the smoke around. RGB is the light leaving the puff (not premultiplied), A its
opacity. Run from the repo root: python3 tools/smoke_sheet.py
"""
import numpy as np
from PIL import Image
from scipy import ndimage

FRAMES_X, FRAMES_Y, SIZE = 8, 8, 128
N = FRAMES_X * FRAMES_Y
COARSE = (N, 40, 40, 28)      # time, y, x, z of the noise
FINE = (96, 96, 64)           # y, x, z of a frame's volume (rendered at SIZE)
rng = np.random.default_rng(0x5E0C)


def fractal(shape, slope, time_stretch):
    """Noise with an f^-slope amplitude spectrum, 0..1; time changes time_stretch times slower than space."""
    white = rng.standard_normal(shape).astype(np.float32)
    spectrum = np.fft.fftn(white)
    axes = [np.fft.fftfreq(n).astype(np.float32) * n for n in shape]
    axes[0] = axes[0] * time_stretch
    grids = np.meshgrid(*axes, indexing="ij", sparse=True)
    f = np.sqrt(sum(g * g for g in grids))
    f[(0,) * len(shape)] = 1.0
    spectrum /= f ** slope
    spectrum[(0,) * len(shape)] = 0.0
    field = np.real(np.fft.ifftn(spectrum)).astype(np.float32)
    field -= field.min()
    return field / field.max()


lumps = fractal(COARSE, 2.4, 2.0)
billow = fractal(COARSE, 1.7, 2.0)

zy, zx, zz = (FINE[0] / COARSE[1], FINE[1] / COARSE[2], FINE[2] / COARSE[3])
gy, gx, gz = np.meshgrid(np.linspace(-1, 1, FINE[0]), np.linspace(-1, 1, FINE[1]), np.linspace(-1, 1, FINE[2]), indexing="ij")
r = np.sqrt(gx * gx + gy * gy + gz * gz).astype(np.float32)
step = 2.0 / FINE[2]                       # one voxel along the view, the volume being 2 across

SUN, FRONT, AMBIENT = 1.0, 0.35, 0.30
SIGMA = 9.0                                # extinction per unit density per unit length

sheet = np.zeros((FRAMES_Y * SIZE, FRAMES_X * SIZE, 4), dtype=np.float32)
for i in range(N):
    t = i / (N - 1)
    lump = ndimage.zoom(lumps[i], (zy, zx, zz), order=1)
    fine = ndimage.zoom(billow[i], (zy, zx, zz), order=1)
    edge = 0.50 + 0.30 * t
    bend = (lump - lump.mean()) * (0.9 + 0.3 * t)
    mask = np.clip((edge + bend - r) / (0.45 + 0.25 * t), 0.0, 1.0)
    mask = mask * mask * (3 - 2 * mask)
    density = mask * np.clip(0.2 + 1.2 * fine, 0.0, 1.0) ** 1.6 * (1.0 - 0.55 * t)

    tau = density * SIGMA * step
    # Light from above (row 0 is the top): what the smoke above a voxel lets through.
    sun = np.exp(-(np.cumsum(tau, axis=0) - tau))
    # Light from the viewer's side (z = 0 is nearest the viewer).
    front = np.exp(-(np.cumsum(tau, axis=2) - tau))
    # Ambient light is dimmed by the smoke all around a point.
    around = np.exp(-ndimage.gaussian_filter(density, 6) * SIGMA * 0.35)
    lit = SUN * sun + FRONT * front + AMBIENT * around
    # Front to back: each voxel adds its scattered light through what lies in front of it.
    seen = front
    absorbed = 1.0 - np.exp(-tau)
    colour = np.sum(seen * absorbed * lit, axis=2)
    alpha = 1.0 - np.exp(-np.sum(tau, axis=2))
    shade = np.where(alpha > 1e-4, colour / np.maximum(alpha, 1e-4), 0.0)
    shade = np.clip(shade / (SUN + FRONT + AMBIENT) * 1.25, 0.0, 1.0)
    # Thin smoke takes the cloud's middle grey: a thin edge lit full on drew a bright rim round every puff, and a cloud of them read as
    # a heap of separate balls.
    shade = 0.62 + (shade - 0.62) * np.sqrt(np.clip(alpha, 0.0, 1.0))
    # Only a little light and shadow inside a puff: the cloud's own light and shadow are the shader's (SmokeParticle, by where a puff lies
    # in its cloud). Every puff with its own dark core made a cloud of them a heap of lumps.
    shade = 0.78 + (shade - 0.78) * 0.45
    # Feathered toward the frame's edge and less opaque, so puffs melt into each other instead of standing out against each other.
    r2 = np.sqrt(gx[..., 0] ** 2 + gy[..., 0] ** 2)
    alpha = (1.0 - np.exp(-np.sum(tau, axis=2) * 0.6)) * np.clip((1.0 - r2) / 0.45, 0.0, 1.0) ** 1.5

    tile_rgb = ndimage.zoom(shade, (SIZE / FINE[0], SIZE / FINE[1]), order=1)
    tile_a = ndimage.zoom(alpha, (SIZE / FINE[0], SIZE / FINE[1]), order=1)
    fx, fy = i % FRAMES_X, i // FRAMES_X
    tile = sheet[fy * SIZE:(fy + 1) * SIZE, fx * SIZE:(fx + 1) * SIZE]
    tile[..., 0] = tile[..., 1] = tile[..., 2] = tile_rgb
    tile[..., 3] = np.clip(tile_a, 0.0, 1.0)

# Unity reads frame 0 at the top left: the rows go top down as written.
Image.fromarray((sheet * 255).astype(np.uint8), "RGBA").save("Assets/Resources/Smoke/SmokeSheet.png")
print("wrote Assets/Resources/Smoke/SmokeSheet.png")
