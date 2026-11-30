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


def write_fixture(path, parents, children_per_parent, parent_color=None, child_color=None, prefix="RptSrc"):
    """
    Writes a .3dm with parent layers and sublayers and one point on each sublayer,
    for Import, Insert and worksession cases. Children get child_color, or Rhino's
    default new-layer color when it is None, so a case can tell whether anything
    recolored them. Returns the full paths of the children.
    """
    f = Rhino.FileIO.File3dm()
    defaults = Rhino.DocObjects.Layer.GetDefaultLayerProperties()
    parent_color = parent_color if parent_color is not None else System.Drawing.Color.Red
    child_color = child_color if child_color is not None else defaults.Color
    paths = []
    for p in range(parents):
        parent_name = prefix if parents == 1 else "%s%02d" % (prefix, p)
        parent_index = f.AllLayers.AddLayer(parent_name, parent_color)
        parent_id = f.AllLayers.FindIndex(parent_index).Id
        for c in range(children_per_parent):
            child_name = "%sChild" % prefix if children_per_parent == 1 else "%sChild%02d" % (prefix, c)
            child_index = f.AllLayers.AddLayer(child_name, child_color, parent_id)
            attributes = Rhino.DocObjects.ObjectAttributes()
            attributes.LayerIndex = child_index
            f.Objects.AddPoint(Rhino.Geometry.Point3d(p, c, 0), attributes)
            paths.append(parent_name + "::" + child_name)
    if not f.Write(path, 8):
        raise RuntimeError("could not write " + path)
    return paths


def color_of(doc, path):
    """The layer's color as #RRGGBB, or None when there is no such layer."""
    index = doc.Layers.FindByFullPath(path, -1)
    if index < 0:
        return None
    c = doc.Layers[index].Color
    return "#%02X%02X%02X" % (c.R, c.G, c.B)


def print_color_of(doc, path):
    index = doc.Layers.FindByFullPath(path, -1)
    if index < 0:
        return None
    c = doc.Layers[index].PlotColor
    return "#%02X%02X%02X" % (c.R, c.G, c.B)


def remove_layers_starting(doc, text):
    """Deletes every layer whose full path starts with text, deepest first, and its objects."""
    victims = []
    for layer in doc.Layers:
        if not layer.IsDeleted and str(layer.FullPath).startswith(text):
            victims.append((str(layer.FullPath).count("::"), layer.Index))
    for depth, index in sorted(victims, reverse=True):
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
