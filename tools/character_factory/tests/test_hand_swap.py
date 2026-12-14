"""Unit tests for canonical 5-finger pure-quad hand geometry."""

from collections import Counter, defaultdict, deque

from tools.character_factory.pipeline_a.hand_swap import (
    build_canonical_hand_geometry,
    build_canonical_hand_geometry_with_uvs,
)


def _check_watertight_single_component_quads(verts, faces) -> None:
    assert len(verts) > 100
    assert len(faces) > 100
    edge_counts = Counter()
    adj = defaultdict(set)
    for q in faces:
        assert len(q) == 4
        for i in range(4):
            a, b = q[i], q[(i + 1) % 4]
            assert a != b
            edge = (min(a, b), max(a, b))
            edge_counts[edge] += 1
            adj[a].add(b)
            adj[b].add(a)
    non_manifold = [e for e, c in edge_counts.items() if c != 2]
    assert not non_manifold, f"Found {len(non_manifold)} non-manifold edges"

    # Verify single connected component
    seen = set()
    dq = deque([0])
    seen.add(0)
    while dq:
        cur = dq.popleft()
        for nb in adj[cur]:
            if nb not in seen:
                seen.add(nb)
                dq.append(nb)
    assert len(seen) == len(verts), f"Expected 1 connected component, reached {len(seen)}/{len(verts)}"


def test_canonical_hand_watertight_and_mirrored() -> None:
    vl, fl, uvl = build_canonical_hand_geometry_with_uvs(side="L", palm_width=0.088, hand_length=0.180)
    vr, fr = build_canonical_hand_geometry(side="R", palm_width=0.088, hand_length=0.180)

    _check_watertight_single_component_quads(vl, fl)
    _check_watertight_single_component_quads(vr, fr)

    assert len(vl) == len(vr)
    assert len(fl) == len(fr)
    assert len(uvl) == len(vl)

    # Dorsal (vz >= 0) in v > 0.50, Palmar (vz < 0) in v < 0.50
    for (_, _, vz), (u, v) in zip(vl, uvl):
        assert 0.0 <= u <= 1.0 and 0.0 <= v <= 1.0
        if vz >= 0.0:
            assert v > 0.50
        else:
            assert v < 0.50

    # Left hand extends along +X, Right hand extends along -X
    assert max(v[0] for v in vl) > 0.14
    assert min(v[0] for v in vr) < -0.14
    # Mirror symmetry
    for (lx, ly, lz), (rx, ry, rz) in zip(vl, vr):
        assert abs(lx + rx) < 1e-6
        assert abs(ly - ry) < 1e-6
        assert abs(lz - rz) < 1e-6
