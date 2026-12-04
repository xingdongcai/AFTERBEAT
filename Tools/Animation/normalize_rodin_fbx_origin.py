"""Translate an FBX 7.4 Y-up scene rigidly to a measured ground origin.

Only scene-root translations, their keyed Y values, and global bind matrices
change. Bone-local animation, geometry, weights and curve tangents stay intact.
The original input is never overwritten. This is coordinate conversion, not
motion authoring. Uses only Python's standard library.
"""
from __future__ import annotations
import argparse
import hashlib
import json
import struct
import zlib
from dataclasses import dataclass, field
from pathlib import Path


@dataclass
class Property:
    tag: str
    raw: bytes

    def value(self):
        if self.tag in "SR":
            return self.raw[5:].decode("utf-8") if self.tag == "S" else self.raw[5:]
        return struct.unpack("<" + {"Y": "h", "C": "?", "I": "i", "L": "q", "F": "f", "D": "d"}[self.tag], self.raw[1:])[0]

    def number(self, value):
        self.raw = self.tag.encode() + struct.pack("<" + {"I": "i", "L": "q", "F": "f", "D": "d"}[self.tag], value)

    def array(self):
        count, encoded, length = struct.unpack_from("<III", self.raw, 1)
        payload = self.raw[13:13 + length]
        if encoded:
            payload = zlib.decompress(payload)
        return list(struct.unpack("<" + str(count) + self.tag, payload))

    def set_array(self, values):
        _, encoded, _ = struct.unpack_from("<III", self.raw, 1)
        payload = struct.pack("<" + str(len(values)) + self.tag, *values)
        if encoded:
            payload = zlib.compress(payload)
        self.raw = self.tag.encode() + struct.pack("<III", len(values), encoded, len(payload)) + payload


@dataclass
class Node:
    name: bytes
    props: list[Property] = field(default_factory=list)
    children: list["Node"] = field(default_factory=list)
    terminated: bool = False

    def named(self, name):
        return next(c for c in self.children if c.name.decode() == name)

    def encode(self, offset):
        props = b"".join(p.raw for p in self.props)
        position = offset + 13 + len(self.name) + len(props)
        encoded = []
        for child in self.children:
            block = child.encode(position)
            encoded.append(block)
            position += len(block)
        if self.terminated:
            encoded.append(bytes(13))
            position += 13
        return struct.pack("<IIIB", position, len(self.props), len(props), len(self.name)) + self.name + props + b"".join(encoded)


def parse(data, offset):
    end, count, _, name_size = struct.unpack_from("<IIIB", data, offset)
    if end == 0:
        return None, offset + 13
    name = data[offset + 13:offset + 13 + name_size]
    cursor = offset + 13 + name_size
    result = Node(name)
    for _ in range(count):
        start = cursor
        tag = chr(data[cursor]); cursor += 1
        if tag in "YCLFDI":
            cursor += {"Y": 2, "C": 1, "L": 8, "F": 4, "D": 8, "I": 4}[tag]
        elif tag in "SR":
            length = struct.unpack_from("<I", data, cursor)[0]
            cursor += 4 + length
        else:
            _, _, length = struct.unpack_from("<III", data, cursor)
            cursor += 12 + length
        result.props.append(Property(tag, data[start:cursor]))
    while cursor < end:
        child, cursor = parse(data, cursor)
        if child is None:
            result.terminated = True
            break
        result.children.append(child)
    assert cursor == end, (name, cursor, end)
    return result, end


def string(value):
    encoded = value.encode()
    return Property("S", b"S" + struct.pack("<I", len(encoded)) + encoded)


def double(value):
    return Property("D", b"D" + struct.pack("<d", value))


def normalize(source, destination, meters):
    assert source.resolve() != destination.resolve()
    data = source.read_bytes()
    assert data[:23] == b"Kaydara FBX Binary  \x00\x1a\x00"
    assert struct.unpack_from("<I", data, 23)[0] == 7400
    nodes, cursor = [], 27
    while True:
        node, cursor = parse(data, cursor)
        if node is None:
            break
        nodes.append(node)
    footer = data[cursor:]
    settings = next(n for n in nodes if n.name == b"GlobalSettings").named("Properties70")
    values = {p.props[0].value(): p.props[-1].value() for p in settings.children}
    assert values["UpAxis"] == 1 and values["UpAxisSign"] == 1
    offset = meters * 100 / values["UnitScaleFactor"]
    objects = next(n for n in nodes if n.name == b"Objects")
    by_id = {n.props[0].value(): n for n in objects.children if n.props and n.props[0].tag == "L"}
    connections = next(n for n in nodes if n.name == b"Connections")
    links = [tuple(p.value() for p in c.props) for c in connections.children if c.name == b"C"]
    root_ids = {c[1] for c in links if c[0] == "OO" and c[2] == 0 and by_id.get(c[1], Node(b"")).name == b"Model"}
    assert root_ids, "No root model nodes"
    translated = []
    for ident in root_ids:
        model = by_id[ident]
        properties = model.named("Properties70")
        prop = next((p for p in properties.children if p.props[0].value() == "Lcl Translation"), None)
        if prop is None:
            prop = Node(b"P", [string("Lcl Translation"), string("Lcl Translation"), string(""), string("A"), double(0), double(0), double(0)])
            properties.children.append(prop)
        prop.props[-2].number(prop.props[-2].value() + offset)
        translated.append(model.props[1].value().split("\x00")[0])
    translation_nodes = {c[1] for c in links if c[0] == "OP" and c[2] in root_ids and c[3] == "Lcl Translation"}
    changed_curves = []
    for ident in translation_nodes:
        node = by_id[ident]
        for prop in node.named("Properties70").children:
            if prop.props[0].value() == "d|Y":
                prop.props[-1].number(prop.props[-1].value() + offset)
        for link in links:
            if link[0] == "OP" and link[2] == ident and link[3] == "d|Y":
                curve = by_id[link[1]]
                values_node = curve.named("KeyValueFloat")
                values_node.props[0].set_array([v + offset for v in values_node.props[0].array()])
                changed_curves.append(link[1])
    matrices = 0
    def translate_matrix(node):
        nonlocal matrices
        values = node.props[0].array()
        assert len(values) == 16
        assert abs(values[3]) + abs(values[7]) + abs(values[11]) < 1e-6 and abs(values[15] - 1) < 1e-6
        values[13] += offset
        node.props[0].set_array(values)
        matrices += 1
    for node in objects.children:
        if node.name == b"Deformer" and node.props[-1].value() == "Cluster":
            for child in node.children:
                if child.name in (b"Transform", b"TransformLink", b"TransformAssociateModel"):
                    translate_matrix(child)
        if node.name == b"Pose":
            for child in node.children:
                if child.name == b"PoseNode":
                    translate_matrix(child.named("Matrix"))
    output = bytearray(data[:27])
    for node in nodes:
        output.extend(node.encode(len(output)))
    output.extend(bytes(13)); output.extend(footer)
    # Parse the serialized result again to verify every absolute node end offset.
    verify = 27
    while True:
        node, verify = parse(output, verify)
        if node is None:
            break
    destination.write_bytes(output)
    return {"sourceSha256": hashlib.sha256(data).hexdigest(), "derivedSha256": hashlib.sha256(output).hexdigest(),
            "offsetMeters": [0, meters, 0], "offsetFbxUnits": offset, "translatedSceneRoots": translated,
            "translatedRootYCurves": len(changed_curves), "translatedGlobalBindMatrices": matrices,
            "note": "Only one rigid world-origin translation. Original file preserved; bone-local curves, geometry, weights and tangents unchanged."}


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("source", type=Path); parser.add_argument("destination", type=Path)
    parser.add_argument("--up", type=float, required=True)
    parser.add_argument("--record", type=Path, required=True)
    args = parser.parse_args()
    result = normalize(args.source, args.destination, args.up)
    args.record.write_text(json.dumps(result, ensure_ascii=False, indent=2) + "\n")
    print(json.dumps(result, ensure_ascii=False))
