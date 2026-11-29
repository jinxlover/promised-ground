"""Test fixtures for GlbLoaderTests, written by the same exporter the real assets use.
Run: blender -b --factory-startup --python tools/blender/make_fixtures.py"""
import os
import sys

sys.path.insert(0, os.path.dirname(__file__))
import common  # noqa: E402

OUT = os.path.join(common.PROJECT, "tests", "WinterLine.Tests", "fixtures")

common.reset_scene()
b = common.MeshBuilder()
earth = common.material("earth", (0.3, 0.2, 0.1, 1.0))
ids = [b.vertex(co, (0, 0, 1), uv, (0.25, 0.5, 0.75, 1.0)) for co, uv in
       [((0, 0, 0), (0, 0)), ((1, 0, 0), (1, 0)), ((0, 1, 0), (0, 1))]]
b.face(ids, earth)
tri = b.build("LOD0")
common.export_glb([tri], os.path.join(OUT, "triangle.glb"), max_tris=1)

common.reset_scene()
earth = common.material("earth")
card = common.material("twig_card", (0.8, 0.8, 0.8, 1.0))
b0 = common.MeshBuilder()
q = [b0.vertex(co, (0, 0, 1), co[:2]) for co in [(0, 0, 0), (2, 0, 0), (2, 1, 0), (0, 1, 0)]]
b0.face(q[:3], earth)
b0.face([q[0], q[2], q[3]], card)
lod0 = b0.build("LOD0")
b1 = common.MeshBuilder()
t = [b1.vertex(co, (0, 0, 1), co[:2]) for co in [(0, 0, 0), (2, 0, 0), (0, 1, 3)]]
b1.face(t, earth)
lod1 = b1.build("LOD1")
common.export_glb([lod0, lod1], os.path.join(OUT, "lods.glb"), max_tris=2)
print("fixtures written to", OUT)
