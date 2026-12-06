"""Extract two existing meshes and the Arena collision layout from a local PC install."""
import argparse
import json
from pathlib import Path
import sys

import UnityPy
from UnityPy.helpers.MeshHelper import MeshHandler

UnityPy.config.FALLBACK_UNITY_VERSION = "2021.3.38f1"


def values(v):
    return [v.x, v.y, v.z] + ([v.w] if hasattr(v, "w") else [])


def add(a, b):
    return [x + y for x, y in zip(a, b)]


def subtract(a, b):
    return [x - y for x, y in zip(a, b)]


def rotate(q, v):
    x, y, z, w = values(q)
    a, b, c = v
    cross = [2 * (y*c-z*b), 2 * (z*a-x*c), 2 * (x*b-y*a)]
    d, e, f = cross
    return add(v, [w*d+y*f-z*e, w*e+z*d-x*f, w*f+x*e-y*d])


def chain(t):
    while t is not None:
        yield t
        t = t.m_Father.read() if t.m_Father.m_PathID else None


def convert(renderer, vector, point):
    for t in chain(renderer.m_StaticBatchRoot.read()):
        if point:
            vector = [x * scale for x, scale in zip(vector, values(t.m_LocalScale))]
        vector = rotate(t.m_LocalRotation, vector)
        if point:
            vector = add(vector, values(t.m_LocalPosition))
    transform = renderer.m_GameObject.read().m_Component[0].component.read()
    for t in reversed(list(chain(transform))):
        q = t.m_LocalRotation
        inverse = type(q)(-q.x, -q.y, -q.z, q.w)
        if point:
            vector = subtract(vector, values(t.m_LocalPosition))
        vector = rotate(inverse, vector)
        if point:
            vector = [x / scale for x, scale in zip(vector, values(t.m_LocalScale))]
    return vector


def component(go, kind):
    for pair in go.m_Component:
        obj = pair.component.deref()
        if obj.type.name == kind:
            return obj.parse_as_object()
    raise ValueError(f"{go.m_Name} has no {kind}")


def extract_mesh(go):
    renderer = component(go, "MeshRenderer")
    mesh = MeshHandler(component(go, "MeshFilter").m_Mesh.read())
    mesh.process()
    batch = renderer.m_StaticBatchInfo
    if batch.subMeshCount != 1:
        raise ValueError(f"Expected one material on {go.m_Name}")
    triangles = mesh.get_triangles()[batch.firstSubMesh]
    indices = sorted({index for triangle in triangles for index in triangle})
    local_indices = {index: new_index for new_index, index in enumerate(indices)}
    return {
        "vertices": [convert(renderer, mesh.m_Vertices[i], True) for i in indices],
        "normals": [convert(renderer, mesh.m_Normals[i][:3], False) for i in indices],
        "uv": [mesh.m_UV0[i][:2] for i in indices],
        "triangles": [local_indices[i] for triangle in triangles for i in triangle],
    }


def collision_nodes(transform):
    nodes = []
    def visit(t, parent):
        go = t.m_GameObject.read()
        node = dict(name=go.m_Name, parent=parent, position=values(t.m_LocalPosition),
                    rotation=values(t.m_LocalRotation), scale=values(t.m_LocalScale), components=[])
        index = len(nodes)
        nodes.append(node)
        for pair in go.m_Component:
            obj = pair.component.deref()
            if obj.type.name == "BoxCollider":
                data = obj.parse_as_object()
                node["components"].append(dict(kind="box", id=obj.path_id, center=values(data.m_Center), size=values(data.m_Size)))
            elif obj.type.name == "CapsuleCollider":
                data = obj.parse_as_object()
                node["components"].append(dict(kind="capsule", id=obj.path_id, center=values(data.m_Center),
                                               radius=data.m_Radius, height=data.m_Height, axis=data.m_Direction))
            elif obj.type.name == "MonoBehaviour":
                name = obj.parse_as_object().m_Script.read().m_Name
                if name == "ColliderGroup":
                    data = obj.parse_as_dict()
                    node["components"].append(dict(kind="group", id=obj.path_id, catalogId=data["colliderGroupId"]))
                elif name == "Damager":
                    data = obj.parse_as_dict()
                    node["components"].append(dict(kind="damager", group=data["colliderGroup"]["m_PathID"],
                                                   collider=data["colliderOnly"]["m_PathID"], catalogId=data["damagerID"],
                                                   direction=data["direction"], depth=data["penetrationDepth"],
                                                   length=data["penetrationLength"], exit=bool(data["penetrationExitOnMaxDepth"])))
        for child in t.m_Children:
            visit(child.read(), index)
    for child in transform.m_Children:
        t = child.read()
        if t.m_GameObject.read().m_Name in {"Colliders", "Damagers"}:
            visit(t, -1)
    return nodes


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("game_path", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    folder = args.game_path / "BladeAndSorcery_Data" / "StreamingAssets" / "Default"
    def level(name):
        return UnityPy.load(str(folder / f"levelshd_scenes_bas.level.{name}.bundle"))
    def objects(env, name):
        for obj in env.objects:
            if obj.type.name == "GameObject":
                go = obj.parse_as_object()
                if go.m_Name == name:
                    yield go
    menu = level("mainmenu")
    torch = extract_mesh(next(objects(menu, "Torch_Wallmounted_LOD0")))
    arena = level("arena")
    for prop in objects(arena, "MetalSpikeTrap"):
        transform = component(prop,"Transform")
        if transform.m_Children:
            children = [child.read().m_GameObject.read() for child in transform.m_Children]
            if {"Colliders", "Damagers"} <= {child.m_Name for child in children}:
                panel = extract_mesh(next(child for child in children if child.m_Name == "MetalSpikeTrap"))
                panel["collision"] = collision_nodes(transform)
                break
    else:
        raise ValueError("No complete MetalSpikeTrap found in Arena")
    damagers = sum(c["kind"] == "damager" for n in panel["collision"] for c in n["components"])
    print(f"Extracted {damagers} Arena damagers")
    if damagers < 25:
        raise ValueError("Expected a complete 5 by 5 Arena trap")
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps({"torch": torch, "panel": panel}, allow_nan=False, separators=(",", ":")), encoding="utf-8")


if __name__ == "__main__":
    main()
