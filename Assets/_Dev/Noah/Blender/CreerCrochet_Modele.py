# Modèle low poly du crochet de pêche (gaffe), 55 cm, pour le Meta Quest 3.
# Lancer (sans ouvrir Blender) depuis la racine du projet :
#   blender -b --factory-startup -P Assets/_Dev/Noah/Blender/CreerCrochet_Modele.py
# Résultat : Assets/_Projet/Models/Objets/Crochet_Modele.fbx (+ un aperçu Crochet_Apercu.png si "--apercu chemin.png").
# Repère Blender : +Y = le long du manche (vers le crochet), -Z = côté du crochet.
# Les repères (empties) Repere_Base, Repere_Bout, Repere_Pointe et Repere_Prise servent à Unity pour orienter
# le modèle et placer la pointe et la prise (Outils > Noah > Améliorer le crochet).
import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

SORTIE = os.path.join(os.getcwd(), "Assets/_Projet/Models/Objets/Crochet_Modele.fbx")
COTES = 12  # côtés des pièces tournées (peu de polygones)

# ---------- Dimensions (m) ----------
Y_POMMEAU = 0.018      # pommeau : 0 → 1,8 cm
Y_POIGNEE = 0.175      # poignée en corde : jusqu'à 17,5 cm
Y_BAGUE = 0.395        # le bois s'arrête ici, la bague métallique commence
Y_BOUT = 0.435         # bout de la bague : départ de la tige du crochet
R_MANCHE = 0.0155
R_POIGNEE = 0.0185
R_TIGE = 0.0055


def nettoyer():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def materiau(nom, couleur, metal=0.0, rugosite=0.6):
    m = bpy.data.materials.new(nom)
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*couleur, 1.0)
    bsdf.inputs["Metallic"].default_value = metal
    bsdf.inputs["Roughness"].default_value = rugosite
    m.diffuse_color = (*couleur, 1.0)  # couleur dans la vue (et l'aperçu)
    m.metallic, m.roughness = metal, rugosite
    return m


def objet(nom, bm, mat):
    me = bpy.data.meshes.new(nom)
    bm.to_mesh(me)
    bm.free()
    me.materials.append(mat)
    ob = bpy.data.objects.new(nom, me)
    bpy.context.collection.objects.link(ob)
    return ob


def tour(profil, cotes=COTES, fermer_bas=True, fermer_haut=True):
    """Pièce tournée autour de l'axe Y. profil = [(y, rayon), ...] du bas vers le haut. UV : u = angle, v = y."""
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    anneaux = []
    for y, r in profil:
        anneaux.append([bm.verts.new((r * math.cos(2 * math.pi * i / cotes), y, r * math.sin(2 * math.pi * i / cotes)))
                        for i in range(cotes)])
    longueur = max(1e-6, profil[-1][0] - profil[0][0])
    for a in range(len(anneaux) - 1):
        for i in range(cotes):
            j = (i + 1) % cotes
            f = bm.faces.new((anneaux[a][i], anneaux[a][j], anneaux[a + 1][j], anneaux[a + 1][i]))
            f.smooth = True
            for boucle, (u, v) in zip(f.loops, ((i, a), (i + 1, a), (i + 1, a + 1), (i, a + 1))):
                boucle[uv].uv = (u / cotes, (profil[v][0] - profil[0][0]) / longueur * 4.0)
    if fermer_bas:
        bm.faces.new(list(reversed(anneaux[0])))
    if fermer_haut:
        bm.faces.new(anneaux[-1])
    bm.normal_update()
    return bm


def tube(chemin, rayons, cotes=8):
    """Tube le long d'un chemin dans le plan YZ (x = 0), rayon variable (pointe effilée)."""
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    anneaux = []
    n = len(chemin)
    for k, p in enumerate(chemin):
        t = (chemin[min(k + 1, n - 1)] - chemin[max(k - 1, 0)]).normalized()
        cote = Vector((1, 0, 0))            # le chemin est plat : X est toujours perpendiculaire
        haut = t.cross(cote).normalized()
        anneaux.append([bm.verts.new(p + rayons[k] * (math.cos(2 * math.pi * i / cotes) * cote +
                                                      math.sin(2 * math.pi * i / cotes) * haut))
                        for i in range(cotes)])
    for a in range(n - 1):
        for i in range(cotes):
            j = (i + 1) % cotes
            f = bm.faces.new((anneaux[a][i], anneaux[a + 1][i], anneaux[a + 1][j], anneaux[a][j]))
            f.smooth = True
            for boucle, (u, v) in zip(f.loops, ((i, a), (i, a + 1), (i + 1, a + 1), (i + 1, a))):
                boucle[uv].uv = (u / cotes, v / (n - 1))
    bm.faces.new(list(reversed(anneaux[0])))
    pointe = bm.verts.new(chemin[-1] + (chemin[-1] - chemin[-2]).normalized() * rayons[-1] * 2)
    for i in range(cotes):  # bout pointu
        f = bm.faces.new((anneaux[-1][i], pointe, anneaux[-1][(i + 1) % cotes]))
        f.smooth = True
    bm.normal_update()
    return bm


def chemin_crochet():
    """Tige droite qui sort de la bague, courbe en J vers le bas puis remonte vers le manche (pointe vers l'arrière)."""
    pts = [Vector((0, Y_BOUT - 0.01, 0)), Vector((0, Y_BOUT + 0.03, 0)), Vector((0, Y_BOUT + 0.055, -0.004))]
    centre = Vector((0, Y_BOUT + 0.06, -0.062))
    rayon = 0.058
    debut, fin = math.radians(95), math.radians(-120)   # du haut, par l'avant, jusque sous le centre
    for k in range(1, 15):
        a = debut + (fin - debut) * k / 14
        pts.append(centre + rayon * Vector((0, math.cos(a), math.sin(a))))
    # La pointe remonte un peu vers l'arrière (vers le manche).
    dernier = pts[-1]
    direction = (pts[-1] - pts[-2]).normalized()
    for k in range(1, 4):
        pts.append(dernier + direction * 0.012 * k + Vector((0, 0, 0.004 * k)))
    n = len(pts)
    rayons = [R_TIGE if k < n - 6 else R_TIGE * (1 - (k - (n - 6)) / 6.5) for k in range(n)]
    rayons = [max(r, 0.0007) for r in rayons]
    return pts, rayons


def repere(nom, position):
    e = bpy.data.objects.new(nom, None)
    e.empty_display_size = 0.02
    e.location = position
    bpy.context.collection.objects.link(e)
    return e


def construire():
    bois = materiau("Bois", (0.45, 0.28, 0.15), rugosite=0.7)
    metal = materiau("Metal", (0.62, 0.64, 0.67), metal=0.9, rugosite=0.3)
    corde = materiau("Poignee", (0.12, 0.1, 0.08), rugosite=0.9)

    # Pommeau arrondi (métal).
    objet("Pommeau", tour([(0.0, 0.010), (0.004, 0.018), (0.010, 0.021), (Y_POMMEAU, 0.019)]), metal)

    # Poignée : corde enroulée (bourrelets).
    profil = []
    n = 14
    for k in range(n + 1):
        y = Y_POMMEAU + (Y_POIGNEE - Y_POMMEAU) * k / n
        profil.append((y, R_POIGNEE if k % 2 == 0 else R_POIGNEE - 0.0022))
    objet("Poignee", tour(profil), corde)

    # Manche en bois, légèrement aminci vers le haut.
    objet("Manche", tour([(Y_POIGNEE - 0.002, R_MANCHE), (0.28, R_MANCHE * 0.97), (Y_BAGUE + 0.002, R_MANCHE * 0.92)],
                         fermer_bas=False, fermer_haut=False), bois)

    # Bague métallique : collier puis cône vers la tige.
    objet("Bague", tour([(Y_BAGUE - 0.002, 0.0165), (Y_BAGUE + 0.004, 0.0172), (Y_BAGUE + 0.022, 0.0168),
                         (Y_BAGUE + 0.026, 0.0150), (Y_BOUT, R_TIGE * 1.4)]), metal)

    # Crochet en acier.
    pts, rayons = chemin_crochet()
    objet("Crochet", tube(pts, rayons), metal)

    # Dragonne (boucle de corde au pommeau).
    bpy.ops.mesh.primitive_torus_add(major_radius=0.026, minor_radius=0.0028, major_segments=16, minor_segments=6,
                                     location=(0, -0.020, 0), rotation=(0, math.radians(90), 0))
    dragonne = bpy.context.active_object
    dragonne.name = "Dragonne"
    dragonne.data.materials.append(corde)
    bpy.ops.object.shade_smooth()

    repere("Repere_Base", (0, 0, 0))
    repere("Repere_Bout", (0, Y_BOUT, 0))
    repere("Repere_Pointe", pts[-1])
    repere("Repere_Prise", (0, (Y_POMMEAU + Y_POIGNEE) * 0.5, 0))


def exporter():
    os.makedirs(os.path.dirname(SORTIE), exist_ok=True)
    bpy.ops.export_scene.fbx(filepath=SORTIE, object_types={"MESH", "EMPTY"}, apply_scale_options="FBX_SCALE_ALL",
                             axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="FACE",
                             use_mesh_modifiers=True, add_leaf_bones=False, path_mode="AUTO")
    tris = sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in bpy.data.objects if o.type == "MESH")
    print(f"[Crochet] Exporté : {SORTIE} ({tris} triangles)")


def apercu(chemin):
    """Rendu rapide (Workbench) pour vérifier la forme."""
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light = "STUDIO"
    scene.display.shading.color_type = "MATERIAL"
    scene.render.resolution_x, scene.render.resolution_y = 1200, 700
    scene.render.film_transparent = False
    cam = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    scene.collection.objects.link(cam)
    scene.camera = cam
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = 0.85
    centre = Vector((0, 0.24, -0.03))
    cam.location = centre + Vector((0.75, -0.25, 0.35))
    cam.rotation_euler = (centre - cam.location).to_track_quat("-Z", "Z").to_euler()
    scene.render.filepath = chemin
    bpy.ops.render.render(write_still=True)
    print(f"[Crochet] Aperçu : {chemin}")


if __name__ == "__main__":
    nettoyer()
    construire()
    exporter()
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if "--apercu" in args:
        apercu(args[args.index("--apercu") + 1])
