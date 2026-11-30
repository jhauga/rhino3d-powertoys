# -*- coding: utf-8 -*-
"""
Builders for a generic model in the test document: a small layer tree and a
few objects on it. Every name starts with "Rpt" so a case can find and remove
what it made without touching the template's own layers.
"""

import System
import System.Drawing
import Rhino

PREFIX = "Rpt"

# name -> parent name (None for a top-level layer), in creation order.
TREE = [
    ("RptSite", None),
    ("RptSite::RptTrees", "RptSite"),
    ("RptSite::RptPaths", "RptSite"),
    ("RptBuilding", None),
    ("RptBuilding::RptWalls", "RptBuilding"),
    ("RptBuilding::RptWalls::RptInterior", "RptBuilding::RptWalls"),
]


def add_layer(doc, name, parent_path=None, color=None):
    """Adds a layer under the layer at parent_path; returns the new layer's index."""
    layer = Rhino.DocObjects.Layer()
    layer.Name = name
    layer.Color = color if color is not None else System.Drawing.Color.Black
    if parent_path:
        parent_index = doc.Layers.FindByFullPath(parent_path, -1)
        if parent_index < 0:
            raise RuntimeError("no parent layer " + parent_path)
        layer.ParentLayerId = doc.Layers[parent_index].Id
    return doc.Layers.Add(layer)


def build_tree(doc, colors=None):
    """Adds the TREE layers; returns full path -> layer id."""
    colors = colors or {}
    ids = {}
    for full_path, parent in TREE:
        name = full_path.split("::")[-1]
        index = add_layer(doc, name, parent, colors.get(full_path))
        if index < 0:
            raise RuntimeError("could not add layer " + full_path)
        ids[full_path] = doc.Layers[index].Id
    return ids


def remove_test_layers(doc):
    """Deletes every layer whose name starts with the prefix, deepest first, and its objects."""
    paths = []
    for layer in doc.Layers:
        if layer.IsDeleted:
            continue
        if str(layer.Name).startswith(PREFIX):
            paths.append((str(layer.FullPath).count("::"), layer.Index))
    for depth, index in sorted(paths, reverse=True):
        layer = doc.Layers[index]
        for obj in doc.Objects.FindByLayer(layer) or []:
            doc.Objects.Delete(obj, True)
        if doc.Layers.CurrentLayerIndex == index:
            doc.Layers.SetCurrentLayerIndex(0, True)
        doc.Layers.Delete(index, True)


def add_points(doc, layer_path, count):
    """Adds count points on a layer; returns their ids."""
    index = doc.Layers.FindByFullPath(layer_path, -1)
    attributes = Rhino.DocObjects.ObjectAttributes()
    attributes.LayerIndex = index
    return [doc.Objects.AddPoint(Rhino.Geometry.Point3d(i, 0, 0), attributes) for i in range(count)]
