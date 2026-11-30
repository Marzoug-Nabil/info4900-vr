# Modèle low poly du crochet de pêche (gaffe), ~57 cm, pour le Meta Quest 3.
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
R_POIGNEE = 0.0195     # un peu plus épais : meilleure prise dans la main en VR
R_TIGE = 0.006
R_COURBE = 0.045       # rayon de la courbe du crochet
L_TIGE = 0.07          # tige droite en acier entre la bague et la courbe


def nettoyer():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def materiau(nom, couleur, metal=0.0, rugosite=0.6):
    m = bpy.data.materials.new(nom)
    m.use_nodes = True
    bsdf = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Base Color"].default_value = (*couleur, 1.0)
    bsdf.inputs["Metallic"].default_value = metal
    bsdf.inputs["Roughness"].default_value = rugosite
    m.diffuse_color = (*couleur, 1.0)  # couleur dans la vue (et l'aperçu)
    m.metallic, m.roughness = metal, rugosite
    return m


def fusion(bms):
    """Réunit plusieurs pièces (bmesh) en une seule (un seul objet = moins d'appels de rendu)."""
    total = bmesh.new()
    for bm in bms:
        me = bpy.data.meshes.new("tmp")
        bm.to_mesh(me)
        bm.free()
        total.from_mesh(me)
        bpy.data.meshes.remove(me)
    return total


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
    """Tige droite qui sort de la bague, courbe en J vers le bas, puis pointe longue et effilée qui remonte vers le manche."""
    pts = [Vector((0, Y_BOUT - 0.01, 0))] + [Vector((0, Y_BOUT + L_TIGE * k / 3, 0)) for k in range(1, 4)]
    centre = Vector((0, Y_BOUT + L_TIGE, -R_COURBE))
    debut, fin, n_arc = math.radians(90), math.radians(-130), 16   # du haut, par l'avant, jusque sous le centre
    for k in range(1, n_arc + 1):
        a = debut + (fin - debut) * k / n_arc
        pts.append(centre + R_COURBE * Vector((0, math.cos(a), math.sin(a))))
    # Pointe : prolonge la courbe en ligne droite (vers le manche et vers le haut).
    dernier = pts[-1]
    direction = Vector((0, math.sin(fin), -math.cos(fin))).normalized()
    for k in range(1, 4):
        pts.append(dernier + direction * 0.011 * k)
    n = len(pts)
    effile = 6  # nombre de points sur lesquels la tige s'amincit jusqu'à la pointe
    rayons = [R_TIGE if k < n - effile else R_TIGE * (1 - (k - (n - effile)) / (effile + 0.6)) for k in range(n)]
    rayons = [max(r, 0.0012) for r in rayons]  # pas trop fine : reste visible dans le casque
    return pts, rayons


def cylindre_x(x0, x1, y, z, r, cotes=8):
    """Petit cylindre fermé le long de l'axe X (rivet qui traverse la bague)."""
    bm = bmesh.new()
    a = [bm.verts.new((x0, y + r * math.cos(2 * math.pi * i / cotes), z + r * math.sin(2 * math.pi * i / cotes))) for i in range(cotes)]
    b = [bm.verts.new((x1, y + r * math.cos(2 * math.pi * i / cotes), z + r * math.sin(2 * math.pi * i / cotes))) for i in range(cotes)]
    for i in range(cotes):
        j = (i + 1) % cotes
        bm.faces.new((a[i], a[j], b[j], b[i])).smooth = True
    bm.faces.new(list(reversed(a)))
    bm.faces.new(b)
    bm.normal_update()
    return bm


def bande(y0, y1, r):
    """Ligature : bande de fil enroulé (légèrement bombée)."""
    return tour([(y0, r * 0.94), (y0 + 0.0015, r), (y1 - 0.0015, r), (y1, r * 0.94)])


def repere(nom, position):
    e = bpy.data.objects.new(nom, None)
    e.empty_display_size = 0.02
    e.location = position
    bpy.context.collection.objects.link(e)
    return e


def construire():
    # Les noms des objets choisissent le matériau dans Unity (AmeliorerCrochetNoah.cs).
    bois = materiau("Bois", (0.36, 0.2, 0.1), rugosite=0.55)
    acier = materiau("Acier", (0.72, 0.74, 0.77), metal=0.95, rugosite=0.22)
    laiton = materiau("Laiton", (0.8, 0.58, 0.24), metal=1.0, rugosite=0.32)
    corde = materiau("Corde", (0.07, 0.13, 0.27), rugosite=0.9)       # corde bleu marine
    ligature = materiau("Ligature", (0.62, 0.08, 0.06), rugosite=0.8)  # fil rouge

    # Pommeau arrondi (laiton).
    objet("Pommeau", tour([(0.0, 0.010), (0.004, 0.019), (0.010, 0.0222), (Y_POMMEAU, 0.0205)]), laiton)

    # Poignée : corde enroulée (bourrelets serrés).
    profil = []
    n = 22
    for k in range(n + 1):
        y = Y_POMMEAU + (Y_POIGNEE - Y_POMMEAU) * k / n
        profil.append((y, R_POIGNEE if k % 2 == 0 else R_POIGNEE - 0.0018))
    objet("Poignee", tour(profil), corde)

    # Ligatures en fil rouge : aux deux bouts de la poignée et sous la bague.
    objet("Ligature", fusion([bande(Y_POMMEAU, Y_POMMEAU + 0.011, R_POIGNEE + 0.0012),
                              bande(Y_POIGNEE - 0.011, Y_POIGNEE, R_POIGNEE + 0.0012),
                              bande(Y_BAGUE - 0.016, Y_BAGUE - 0.006, R_MANCHE * 0.92 + 0.0012)]), ligature)

    # Manche en bois, légèrement aminci vers le haut.
    objet("Manche", tour([(Y_POIGNEE - 0.002, R_MANCHE), (0.28, R_MANCHE * 0.97), (Y_BAGUE + 0.002, R_MANCHE * 0.92)],
                         fermer_bas=False, fermer_haut=False), bois)

    # Bague en laiton : deux bourrelets, puis cône vers la tige.
    objet("Bague", tour([(Y_BAGUE - 0.002, 0.0163), (Y_BAGUE + 0.001, 0.0176), (Y_BAGUE + 0.005, 0.0176),
                         (Y_BAGUE + 0.007, 0.0166), (Y_BAGUE + 0.019, 0.0166), (Y_BAGUE + 0.021, 0.0176),
                         (Y_BAGUE + 0.025, 0.0176), (Y_BAGUE + 0.028, 0.0150), (Y_BOUT, R_TIGE * 1.5)]), laiton)
    # Rivet qui traverse la bague (tient le crochet).
    objet("Rivet", cylindre_x(-0.0195, 0.0195, Y_BAGUE + 0.013, 0.0, 0.003), acier)

    # Crochet en acier.
    pts, rayons = chemin_crochet()
    objet("Crochet", tube(pts, rayons, cotes=10), acier)

    # Dragonne (boucle de corde au pommeau).
    bpy.ops.mesh.primitive_torus_add(major_radius=0.024, minor_radius=0.003, major_segments=16, minor_segments=6,
                                     location=(0, -0.019, 0), rotation=(0, math.radians(90), 0))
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
    cam.data.ortho_scale = 0.95
    centre = Vector((0, 0.29, -0.03))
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
