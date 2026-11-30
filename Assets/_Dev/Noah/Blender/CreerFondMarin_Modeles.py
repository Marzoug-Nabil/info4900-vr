# Modèles low poly du décor du fond marin (coraux, éponges, anémones, algues, rochers, étoiles de mer, coquillages).
# Lancer (sans ouvrir Blender) depuis la racine du projet :
#   blender -b --factory-startup -P Assets/_Dev/Noah/Blender/CreerFondMarin_Modeles.py -- [--apercu chemin.png]
# Résultat : Assets/_Projet/Models/FondMarin/FondMarin_Modeles.fbx (un objet par modèle, base à l'origine).
# Couleurs de sommet : RVB = ombrage (plus sombre à la base), A = ondulation (0 = fixe, 1 = bouge le plus).
# La couleur de chaque copie est choisie dans Unity (Outils > Noah > Créer le fond marin).
import math
import os
import random
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector, noise

SORTIE = os.path.join(os.getcwd(), "Assets/_Projet/Models/FondMarin/FondMarin_Modeles.fbx")


def nettoyer():
    bpy.ops.wm.read_factory_settings(use_empty=True)


# ---------- Outils de construction ----------

class Forme:
    """Accumule des sommets et des faces, avec une couleur (ombrage, ondulation) par sommet."""

    def __init__(self):
        self.bm = bmesh.new()
        self.couleurs = {}  # sommet -> (ombre, ondulation)

    def sommet(self, p, ombre=1.0, ondulation=0.0):
        v = self.bm.verts.new(p)
        self.couleurs[v] = (ombre, ondulation)
        return v

    def face(self, vs):
        try:
            return self.bm.faces.new(vs)
        except ValueError:
            return None

    def tube(self, points, rayons, cotes=5, ombres=None, ondulations=None, fermer_bout=True):
        """Tube le long d'un chemin (rayon variable). Le bout est pointu si fermer_bout."""
        n = len(points)
        anneaux = []
        ref = Vector((1, 0, 0))
        for k, p in enumerate(points):
            t = (points[min(k + 1, n - 1)] - points[max(k - 1, 0)]).normalized()
            if abs(t.dot(ref)) > 0.9:
                ref = Vector((0, 1, 0))
            a = t.cross(ref).normalized()
            b = t.cross(a).normalized()
            om = ombres[k] if ombres else 1.0
            on = ondulations[k] if ondulations else 0.0
            anneaux.append([self.sommet(p + rayons[k] * (math.cos(2 * math.pi * i / cotes) * a +
                                                           math.sin(2 * math.pi * i / cotes) * b), om, on)
                            for i in range(cotes)])
        for k in range(n - 1):
            for i in range(cotes):
                j = (i + 1) % cotes
                self.face((anneaux[k][i], anneaux[k][j], anneaux[k + 1][j], anneaux[k + 1][i]))
        if fermer_bout:
            om = ombres[-1] if ombres else 1.0
            on = ondulations[-1] if ondulations else 0.0
            bout = self.sommet(points[-1] + (points[-1] - points[-2]).normalized() * rayons[-1], om, on)
            for i in range(cotes):
                self.face((anneaux[-1][i], anneaux[-1][(i + 1) % cotes], bout))

    def ruban(self, points, largeurs, cote, ombres, ondulations):
        """Bande plate (feuille d'algue) : deux sommets par point, perpendiculaire à « cote »."""
        gauche, droite = [], []
        for k, p in enumerate(points):
            d = cote * largeurs[k] * 0.5
            gauche.append(self.sommet(p - d, ombres[k], ondulations[k]))
            droite.append(self.sommet(p + d, ombres[k], ondulations[k]))
        for k in range(len(points) - 1):
            self.face((gauche[k], droite[k], droite[k + 1], gauche[k + 1]))

    def objet(self, nom, lisse=True):
        bm = self.bm
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        me = bpy.data.meshes.new(nom)
        couleurs = {v.index: self.couleurs.get(v, (1.0, 0.0)) for v in bm.verts}
        bm.to_mesh(me)
        bm.free()
        attr = me.color_attributes.new("Col", "BYTE_COLOR", "CORNER")
        for boucle in me.loops:
            om, on = couleurs.get(boucle.vertex_index, (1.0, 0.0))
            attr.data[boucle.index].color = (om, om, om, on)
        for p in me.polygons:
            p.use_smooth = lisse
        ob = bpy.data.objects.new(nom, me)
        bpy.context.collection.objects.link(ob)
        return ob


def sphere_bruitee(forme, centre, rayons, subdiv, force, graine, ombre_bas=0.55, aplatir_bas=True):
    """Icosphère déformée par du bruit (rocher, corail cerveau). Le dessous est aplati."""
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=1.0)
    decal = Vector((graine * 7.3, graine * 3.1, graine * 5.7))
    for v in bm.verts:
        d = v.co.normalized()
        n = noise.noise(d * 1.6 + decal) * force + noise.noise(d * 4.0 + decal) * force * 0.35
        p = Vector((d.x * rayons[0], d.y * rayons[1], d.z * rayons[2])) * (1.0 + n)
        if aplatir_bas and p.z < -rayons[2] * 0.15:
            p.z = -rayons[2] * 0.15 + (p.z + rayons[2] * 0.15) * 0.2
        v.co = p
    correspondance = {}
    zmin = min(v.co.z for v in bm.verts)
    zmax = max(v.co.z for v in bm.verts)
    for v in bm.verts:
        h = (v.co.z - zmin) / max(1e-5, zmax - zmin)
        correspondance[v] = forme.sommet(centre + v.co - Vector((0, 0, zmin)), ombre_bas + (1 - ombre_bas) * h, 0.0)
    for f in bm.faces:
        forme.face([correspondance[v] for v in f.verts])
    bm.free()


# ---------- Modèles ----------

def corail_branchu(nom, graine, taille=0.7, niveaux=3, cotes=5):
    """Corail corne de cerf : branches qui se divisent en montant."""
    random.seed(graine)
    f = Forme()

    def branche(depart, direction, longueur, rayon, niveau):
        pts, rs, oms = [depart], [rayon], []
        p = depart
        for k in range(3):
            direction = (direction + Vector((random.uniform(-0.25, 0.25), random.uniform(-0.25, 0.25), 0.18))).normalized()
            p = p + direction * longueur / 3
            pts.append(p)
            rs.append(rayon * (1 - 0.22 * (k + 1)))
        oms = [0.5 + 0.5 * min(1, q.z / taille) for q in pts]
        f.tube(pts, rs, cotes=cotes, ombres=oms, fermer_bout=niveau >= niveaux)
        if niveau < niveaux:
            for _ in range(2 if niveau < 2 else random.choice((1, 2))):
                d = (direction + Vector((random.uniform(-0.8, 0.8), random.uniform(-0.8, 0.8), 0.3))).normalized()
                branche(p, d, longueur * 0.72, max(0.012, rs[-1] * 0.95), niveau + 1)

    for i in range(4):
        a = 2 * math.pi * i / 4 + random.uniform(-0.3, 0.3)
        branche(Vector((math.cos(a) * 0.05, math.sin(a) * 0.05, 0)), Vector((math.cos(a) * 0.6, math.sin(a) * 0.6, 1)).normalized(),
                taille * 0.38, 0.06 * taille / 0.7, 0)
    return f.objet(nom)


def corail_cerveau(nom, graine, subdiv=4):
    """Corail cerveau : dôme bosselé à sillons."""
    f = Forme()
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=1.0)
    for v in bm.verts:
        d = v.co.normalized()
        sillons = 0.08 * math.sin(14 * d.x + 6 * math.sin(9 * d.y)) * math.sin(13 * d.y + 5 * math.sin(8 * d.x + graine))
        p = d * (1 + sillons)
        p.z = max(p.z, -0.05) * 0.75
        v.co = Vector((p.x * 0.5, p.y * 0.5, p.z * 0.5))
    corr = {}
    for v in bm.verts:
        h = max(0.0, v.co.z) / 0.37
        corr[v] = f.sommet(v.co + Vector((0, 0, 0.025)), 0.55 + 0.45 * h + 0.5 * (v.co.length - 0.45), 0.0)
    for fa in bm.faces:
        if all(v.co.z < -0.02 for v in fa.verts):
            continue  # dessous invisible
        f.face([corr[v] for v in fa.verts])
    bm.free()
    return f.objet(nom)


def corail_table(nom, graine):
    """Corail table : pied court et plateau ondulé."""
    random.seed(graine)
    f = Forme()
    f.tube([Vector((0, 0, 0)), Vector((0, 0, 0.15)), Vector((0, 0, 0.3))], [0.07, 0.05, 0.06], cotes=6, ombres=[0.5, 0.7, 0.8], fermer_bout=False)
    segs, anneaux = 16, [0.06, 0.25, 0.45, 0.6]
    grille = []
    for r_i, r in enumerate(anneaux):
        ligne = []
        for i in range(segs):
            a = 2 * math.pi * i / segs
            ond = 0.04 * math.sin(a * 3 + graine) * (r / 0.6)
            z = 0.3 + 0.05 * r + ond
            ligne.append(f.sommet(Vector((math.cos(a) * r, math.sin(a) * r, z)), 0.7 + 0.3 * (r / 0.6), 0.0))
        grille.append(ligne)
    for k in range(len(anneaux) - 1):
        for i in range(segs):
            j = (i + 1) % segs
            f.face((grille[k][i], grille[k][j], grille[k + 1][j], grille[k + 1][i]))
    # dessous du plateau (plus sombre), décalé pour l'épaisseur
    dessous = [[f.sommet(Vector((v.co.x, v.co.y, v.co.z - 0.03)), 0.45, 0.0) for v in ligne] for ligne in grille]
    for k in range(len(anneaux) - 1):
        for i in range(segs):
            j = (i + 1) % segs
            f.face((dessous[k][i], dessous[k + 1][i], dessous[k + 1][j], dessous[k][j]))
    for i in range(segs):
        j = (i + 1) % segs
        f.face((grille[-1][i], dessous[-1][i], dessous[-1][j], grille[-1][j]))
    return f.objet(nom)


def corail_eventail(nom, graine, niveaux=4):
    """Gorgone (éventail) : branches fines dans un plan, qui ondulent doucement."""
    random.seed(graine)
    f = Forme()

    def branche(p, angle, longueur, rayon, niveau):
        pts = [p]
        for k in range(3):
            angle += random.uniform(-0.25, 0.25)
            p = p + Vector((math.sin(angle), 0, math.cos(angle))) * longueur / 3
            pts.append(p)
        h = [q.z / 1.0 for q in pts]
        f.tube(pts, [rayon, rayon * 0.85, rayon * 0.7, rayon * 0.55], cotes=3,
               ombres=[0.6 + 0.4 * min(1, x) for x in h], ondulations=[min(1, x) * 0.5 for x in h], fermer_bout=niveau >= niveaux)
        if niveau < niveaux:
            for s in (-1, 1):
                branche(p, angle + s * random.uniform(0.3, 0.55), longueur * 0.75, max(0.006, rayon * 0.72) * (1.3 if niveaux < 4 else 1), niveau + 1)

    for depart in (-0.35, 0.0, 0.35):
        branche(Vector((0, 0, 0)), depart, 0.3, 0.022, 0)
    return f.objet(nom)


def eponge_tubes(nom, graine):
    """Éponges tubes : groupe de tubes ouverts (intérieur sombre)."""
    random.seed(graine)
    f = Forme()
    cotes = 8
    for t in range(random.randint(3, 5)):
        a = random.uniform(0, 2 * math.pi)
        d = random.uniform(0.0, 0.12)
        base = Vector((math.cos(a) * d, math.sin(a) * d, 0))
        h = random.uniform(0.35, 0.8)
        r = random.uniform(0.05, 0.08)
        penche = Vector((random.uniform(-0.1, 0.1), random.uniform(-0.1, 0.1), 0))
        ext, inte = [], []
        for k, z in enumerate((0.0, h * 0.5, h)):
            c = base + penche * (z / h) + Vector((0, 0, z))
            rr = r * (1.0 + 0.25 * (z / h))
            ext.append([f.sommet(c + Vector((math.cos(2 * math.pi * i / cotes) * rr, math.sin(2 * math.pi * i / cotes) * rr, 0)), 0.5 + 0.5 * z / h, 0.0) for i in range(cotes)])
        c = base + penche + Vector((0, 0, h))
        inte_haut = [f.sommet(c + Vector((math.cos(2 * math.pi * i / cotes) * r * 0.8, math.sin(2 * math.pi * i / cotes) * r * 0.8, 0)), 0.35, 0.0) for i in range(cotes)]
        inte_bas = [f.sommet(c + Vector((math.cos(2 * math.pi * i / cotes) * r * 0.7, math.sin(2 * math.pi * i / cotes) * r * 0.7, -h * 0.6)), 0.1, 0.0) for i in range(cotes)]
        for k in range(2):
            for i in range(cotes):
                j = (i + 1) % cotes
                f.face((ext[k][i], ext[k][j], ext[k + 1][j], ext[k + 1][i]))
        for i in range(cotes):
            j = (i + 1) % cotes
            f.face((ext[2][i], ext[2][j], inte_haut[j], inte_haut[i]))      # rebord
            f.face((inte_haut[i], inte_haut[j], inte_bas[j], inte_bas[i]))  # intérieur
        f.face(list(reversed(inte_bas)))
    return f.objet(nom)


def corail_doigts(nom, graine):
    """Corail doigts : colonnes arrondies serrées."""
    random.seed(graine)
    f = Forme()
    for t in range(7):
        a = random.uniform(0, 2 * math.pi)
        d = random.uniform(0.0, 0.14)
        base = Vector((math.cos(a) * d, math.sin(a) * d, 0))
        h = random.uniform(0.2, 0.5)
        incl = Vector((math.cos(a), math.sin(a), 0)) * d * 0.6
        pts = [base, base + incl * 0.5 + Vector((0, 0, h * 0.5)), base + incl + Vector((0, 0, h))]
        f.tube(pts, [0.045, 0.04, 0.035], cotes=6, ombres=[0.5, 0.8, 1.0])
    return f.objet(nom)


def anemone(nom, graine, tentacules=22):
    """Anémone : pied et couronne de tentacules qui ondulent."""
    random.seed(graine)
    f = Forme()
    f.tube([Vector((0, 0, 0)), Vector((0, 0, 0.08)), Vector((0, 0, 0.13))], [0.08, 0.07, 0.09], cotes=8, ombres=[0.5, 0.65, 0.7], fermer_bout=False)
    for i in range(tentacules):
        a = 2 * math.pi * i / tentacules + random.uniform(-0.1, 0.1)
        r = 0.04 + 0.04 * (i % 2)
        p0 = Vector((math.cos(a) * r, math.sin(a) * r, 0.13))
        dirn = Vector((math.cos(a) * 0.6, math.sin(a) * 0.6, 1)).normalized()
        long = random.uniform(0.12, 0.2)
        pts = [p0, p0 + dirn * long * 0.5 + Vector((0, 0, 0.01)), p0 + dirn * long + Vector((math.cos(a), math.sin(a), 0)) * 0.03]
        f.tube(pts, [0.012, 0.009, 0.006], cotes=3, ombres=[0.8, 0.95, 1.0], ondulations=[0.1, 0.6, 1.0])
    return f.objet(nom)


def varech(nom, graine, hauteur):
    """Varech : tige haute et feuilles (rubans) le long, qui ondulent beaucoup."""
    random.seed(graine)
    f = Forme()
    n = 10
    pts = [Vector((math.sin(k * 0.6 + graine) * 0.06 * k / n, math.cos(k * 0.5) * 0.05 * k / n, hauteur * k / n)) for k in range(n + 1)]
    ond = [(k / n) ** 1.2 for k in range(n + 1)]
    f.tube(pts, [0.02 * (1 - 0.5 * k / n) for k in range(n + 1)], cotes=3, ombres=[0.5 + 0.5 * k / n for k in range(n + 1)], ondulations=ond)
    for k in range(1, n + 1):
        for cote_feuille in (0, math.pi):
            a = k * 2.4 + graine + cote_feuille
            cote = Vector((math.cos(a), math.sin(a), 0))
            base = pts[k]
            dirn = (cote * 0.7 + Vector((0, 0, 1))).normalized()
            long = hauteur * 0.2
            feuille = [base + dirn * long * s + cote * 0.03 * s * s for s in (0.0, 0.35, 0.7, 1.0)]
            perp = Vector((-cote.y, cote.x, 0))
            f.ruban(feuille, [0.03, 0.16, 0.13, 0.03], perp, [0.6 + 0.4 * k / n] * 4,
                    [min(1.0, ond[k] + 0.1 * s) for s in range(4)])
    return f.objet(nom)


def herbier(nom, graine, brins=12, hauteur=0.45, largeur=0.03):
    """Touffe d'herbes marines : brins plats qui se courbent et ondulent."""
    random.seed(graine)
    f = Forme()
    for b in range(brins):
        a = random.uniform(0, 2 * math.pi)
        d = random.uniform(0, 0.1)
        base = Vector((math.cos(a) * d, math.sin(a) * d, 0))
        h = hauteur * random.uniform(0.6, 1.1)
        courbe = Vector((math.cos(a), math.sin(a), 0)) * random.uniform(0.05, 0.15)
        pts = [base + courbe * (s * s) + Vector((0, 0, h * s)) for s in (0.0, 0.33, 0.66, 1.0)]
        perp = Vector((-math.sin(a), math.cos(a), 0))
        f.ruban(pts, [largeur, largeur, largeur * 0.8, largeur * 0.2], perp, [0.45, 0.7, 0.9, 1.0], [0.0, 0.3, 0.7, 1.0])
    return f.objet(nom)


def rocher(nom, graine, rayons, subdiv=3):
    f = Forme()
    sphere_bruitee(f, Vector((0, 0, 0)), rayons, subdiv, 0.3, graine)
    return f.objet(nom, lisse=False)


def etoile_de_mer(nom):
    f = Forme()
    centre = f.sommet(Vector((0, 0, 0.03)), 1.0, 0.0)
    bord = []
    for i in range(10):
        a = 2 * math.pi * i / 10
        r = 0.12 if i % 2 == 0 else 0.045
        bord.append(f.sommet(Vector((math.cos(a) * r, math.sin(a) * r, 0.005 if i % 2 == 0 else 0.015)), 0.7, 0.0))
    for i in range(10):
        f.face((centre, bord[i], bord[(i + 1) % 10]))
    dessous = f.sommet(Vector((0, 0, 0.0)), 0.4, 0.0)
    for i in range(10):
        f.face((dessous, bord[(i + 1) % 10], bord[i]))
    return f.objet(nom, lisse=False)


def coquillage(nom):
    """Coquille Saint-Jacques : éventail bombé à côtes."""
    f = Forme()
    charniere = f.sommet(Vector((0, -0.05, 0.004)), 0.6, 0.0)
    segs = 12
    bord = []
    milieu = []
    for i in range(segs + 1):
        a = math.radians(-60 + 120 * i / segs)
        cote = 0.006 if i % 2 == 0 else 0.0
        milieu.append(f.sommet(Vector((math.sin(a) * 0.045, -0.05 + math.cos(a) * 0.045, 0.022 + cote)), 0.85, 0.0))
        bord.append(f.sommet(Vector((math.sin(a) * 0.09, -0.05 + math.cos(a) * 0.09, 0.004 + cote)), 1.0, 0.0))
    for i in range(segs):
        f.face((charniere, milieu[i + 1], milieu[i]))
        f.face((milieu[i], milieu[i + 1], bord[i + 1], bord[i]))
    return f.objet(nom, lisse=False)




# ---------- Nouveaux coraux ----------

def corail_champignon(nom, graine):
    """Corail champignon : disque bombé à côtes rayonnantes."""
    f = Forme()
    centre = f.sommet(Vector((0, 0, 0.09)), 1.0, 0.0)
    segs, anneaux = 20, (0.08, 0.18, 0.26)
    grille = []
    for k, r in enumerate(anneaux):
        ligne = []
        for i in range(segs):
            a = 2 * math.pi * i / segs
            cote = 0.012 * math.cos(a * 10) * (k + 1) / 3
            z = 0.09 - 0.05 * (r / 0.26) ** 2 + cote
            ligne.append(f.sommet(Vector((math.cos(a) * r, math.sin(a) * r, z)), 0.75 + 0.25 * (1 - r / 0.26), 0.0))
        grille.append(ligne)
    for i in range(segs):
        f.face((centre, grille[0][i], grille[0][(i + 1) % segs]))
    for k in range(len(anneaux) - 1):
        for i in range(segs):
            j = (i + 1) % segs
            f.face((grille[k][i], grille[k + 1][i], grille[k + 1][j], grille[k][j]))
    bas = f.sommet(Vector((0, 0, 0)), 0.4, 0.0)
    for i in range(segs):
        f.face((bas, grille[-1][(i + 1) % segs], grille[-1][i]))
    return f.objet(nom)


def corail_laitue(nom, graine):
    """Corail laitue : feuilles verticales ondulées, serrées."""
    random.seed(graine)
    f = Forme()
    for k in range(6):
        a = random.uniform(0, math.pi)
        cote = Vector((math.cos(a), math.sin(a), 0))
        decal = Vector((random.uniform(-0.12, 0.12), random.uniform(-0.12, 0.12), 0))
        larg = random.uniform(0.25, 0.4)
        haut = random.uniform(0.2, 0.35)
        n = 8
        bas, haut_l = [], []
        for i in range(n + 1):
            u = i / n - 0.5
            p = decal + cote * u * larg
            normal = Vector((-cote.y, cote.x, 0))
            ond = 0.05 * math.sin(i * 1.7 + k)
            bas.append(f.sommet(p, 0.45, 0.0))
            haut_l.append(f.sommet(p + normal * ond + Vector((0, 0, haut * (1 - 1.6 * u * u))), 1.0, 0.0))
        for i in range(n):
            f.face((bas[i], bas[i + 1], haut_l[i + 1], haut_l[i]))
    return f.objet(nom)


def corail_fouet(nom, graine):
    """Corail fouet : longues tiges fines qui ondulent."""
    random.seed(graine)
    f = Forme()
    for k in range(7):
        a = random.uniform(0, 2 * math.pi)
        base = Vector((math.cos(a) * 0.04, math.sin(a) * 0.04, 0))
        h = random.uniform(0.8, 1.5)
        incl = Vector((math.cos(a), math.sin(a), 0)) * random.uniform(0.1, 0.35)
        pts = [base + incl * (s * s) + Vector((0, 0, h * s)) for s in (0.0, 0.25, 0.5, 0.75, 1.0)]
        f.tube(pts, [0.014, 0.012, 0.01, 0.008, 0.005], cotes=3, ombres=[0.5, 0.7, 0.85, 0.95, 1.0],
               ondulations=[0.0, 0.2, 0.5, 0.8, 1.0])
    return f.objet(nom)


def corail_bulles(nom, graine):
    """Corail bulles : grappe de petites boules."""
    random.seed(graine)
    f = Forme()
    for k in range(14):
        a = random.uniform(0, 2 * math.pi)
        d = random.uniform(0, 0.13)
        r = random.uniform(0.04, 0.065)
        c = Vector((math.cos(a) * d, math.sin(a) * d, r * 0.7 + random.uniform(0, 0.12) * (1 - d / 0.13)))
        sphere_bruitee(f, c - Vector((0, 0, r * 0.3)), (r, r, r), 1, 0.05, graine + k, ombre_bas=0.7, aplatir_bas=False)
    return f.objet(nom)


def corail_cornes(nom, graine):
    """Corail corne d'élan : grosses branches plates qui s'étalent."""
    random.seed(graine)
    f = Forme()

    def branche(p, direction, longueur, largeur, niveau):
        bout = p + direction * longueur
        cote = direction.cross(Vector((0, 0, 1)))
        if cote.length < 0.1:
            cote = Vector((1, 0, 0))
        cote.normalize()
        haut = Vector((0, 0, 0.025))
        quad_bas = [p - cote * largeur, p + cote * largeur, bout + cote * largeur * 0.7, bout - cote * largeur * 0.7]
        dessus = [f.sommet(q + haut, 0.9 + 0.1 * niveau / 2, 0.0) for q in quad_bas]
        dessous = [f.sommet(q - haut, 0.5, 0.0) for q in quad_bas]
        f.face(dessus)
        f.face(list(reversed(dessous)))
        for i in range(4):
            j = (i + 1) % 4
            f.face((dessus[i], dessous[i], dessous[j], dessus[j]))
        if niveau < 2:
            for s in (-1, 1):
                d = (direction + cote * s * random.uniform(0.4, 0.8) + Vector((0, 0, random.uniform(0.1, 0.3)))).normalized()
                branche(bout, d, longueur * 0.75, largeur * 0.7, niveau + 1)

    f.tube([Vector((0, 0, 0)), Vector((0, 0, 0.18))], [0.06, 0.05], cotes=6, ombres=[0.5, 0.7], fermer_bout=False)
    for i in range(3):
        a = 2 * math.pi * i / 3 + 0.4
        branche(Vector((0, 0, 0.18)), Vector((math.cos(a), math.sin(a), 0.35)).normalized(), 0.3, 0.07, 0)
    return f.objet(nom, lisse=False)


def oursin(nom, graine):
    """Oursin : boule sombre hérissée de piquants."""
    random.seed(graine)
    f = Forme()
    sphere_bruitee(f, Vector((0, 0, 0)), (0.07, 0.07, 0.055), 2, 0.05, graine, ombre_bas=0.6)
    for k in range(30):
        z = random.uniform(-0.2, 1.0)
        a = random.uniform(0, 2 * math.pi)
        d = Vector((math.cos(a) * math.sqrt(1 - z * z), math.sin(a) * math.sqrt(1 - z * z), z)).normalized()
        base = Vector((0, 0, 0.05)) + d * 0.06
        f.tube([base, base + d * random.uniform(0.1, 0.16)], [0.006, 0.001], cotes=3, ombres=[0.8, 1.0], fermer_bout=False)
    return f.objet(nom, lisse=False)


def plume_de_mer(nom, graine):
    """Plume de mer : tige et petites feuilles en plume, qui ondule."""
    random.seed(graine)
    f = Forme()
    h = 0.6
    n = 8
    pts = [Vector((0, 0, h * k / n)) for k in range(n + 1)]
    f.tube(pts, [0.015] * (n + 1), cotes=4, ombres=[0.5 + 0.5 * k / n for k in range(n + 1)], ondulations=[(k / n) ** 1.5 for k in range(n + 1)])
    for k in range(3, n + 1):
        for s in (-1, 1):
            base = pts[k]
            dirn = Vector((s * 0.9, 0, 0.5)).normalized()
            long = 0.12 * (1 - 0.5 * abs(k - 5.5) / 5)
            feuille = [base + dirn * long * t for t in (0.0, 0.5, 1.0)]
            f.ruban(feuille, [0.02, 0.05, 0.01], Vector((0, 1, 0)), [0.8, 0.9, 1.0], [(k / n) ** 1.5] * 3)
    return f.objet(nom)


def vers_tubes(nom, graine):
    """Vers en sapin de Noël : petites spirales colorées sur un bloc."""
    random.seed(graine)
    f = Forme()
    sphere_bruitee(f, Vector((0, 0, 0)), (0.18, 0.15, 0.1), 2, 0.25, graine, ombre_bas=0.5)
    for k in range(6):
        a = random.uniform(0, 2 * math.pi)
        d = random.uniform(0.03, 0.12)
        base = Vector((math.cos(a) * d, math.sin(a) * d, 0.09))
        for etage in range(4):
            r = 0.045 * (1 - etage / 4.5)
            z = base.z + etage * 0.022
            anneau = [f.sommet(base + Vector((math.cos(2 * math.pi * i / 6) * r, math.sin(2 * math.pi * i / 6) * r, z - base.z)), 0.8 + 0.05 * etage, 0.3 * etage / 3) for i in range(6)]
            pointe = f.sommet(base + Vector((0, 0, z - base.z + 0.03)), 1.0, 0.3 * etage / 3)
            for i in range(6):
                f.face((anneau[i], anneau[(i + 1) % 6], pointe))
    return f.objet(nom)


# ---------- Structures (sol du shader Projet/FondMarinSol : R = gravier, G = roche, B = ombre) ----------

def structure(nom, positions_faces, couleur):
    """Crée un objet à partir de sommets/faces et d'une fonction couleur(sommet, normale) -> (r, g, b)."""
    sommets, faces = positions_faces
    me = bpy.data.meshes.new(nom)
    me.from_pydata(sommets, [], faces)
    me.validate()
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    me.update()
    attr = me.color_attributes.new("Col", "BYTE_COLOR", "CORNER")
    for boucle in me.loops:
        v = me.vertices[boucle.vertex_index]
        r, g, b = couleur(v.co, v.normal)
        attr.data[boucle.index].color = (r, g, b, 1.0)
    for p in me.polygons:
        p.use_smooth = True
    ob = bpy.data.objects.new(nom, me)
    bpy.context.collection.objects.link(ob)
    return ob


def tunnel(nom, graine, longueur=26.0, rayon=3.4, epaisseur=2.6):
    """Tunnel de roche ouvert aux deux bouts, le long de Y, centré à l'origine. Paroi épaisse et bosselée."""
    seg_l, seg_r = 24, 18
    decal = Vector((graine * 3.7, graine * 1.3, graine * 5.1))
    sommets, faces = [], []

    def anneau(y, r, sens):
        debut = len(sommets)
        for i in range(seg_r):
            a = 2 * math.pi * i / seg_r
            d = Vector((math.cos(a), 0, math.sin(a)))
            p0 = Vector((d.x * r, y, d.z * r))
            n = noise.noise(p0 * 0.25 + decal) * 0.9 + noise.noise(p0 * 0.7 + decal) * 0.35
            rr = r + sens * n
            courbe = math.sin(y / longueur * math.pi * 1.3 + graine) * 1.2   # le tunnel serpente un peu
            sommets.append((d.x * rr + courbe, y, d.z * rr * 0.85))
        return debut

    ext, inte = [], []
    for k in range(seg_l + 1):
        y = -longueur / 2 + longueur * k / seg_l
        evase = 1.0 + 0.25 * (abs(y) / (longueur / 2)) ** 4  # bouches un peu plus larges
        ext.append(anneau(y, (rayon + epaisseur) * evase, 1))
        inte.append(anneau(y, rayon * evase, -1))
    for k in range(seg_l):
        for i in range(seg_r):
            j = (i + 1) % seg_r
            faces.append((ext[k] + i, ext[k + 1] + i, ext[k + 1] + j, ext[k] + j))
            faces.append((inte[k] + i, inte[k] + j, inte[k + 1] + j, inte[k + 1] + i))
    for k in (0, seg_l):  # bords des bouches
        for i in range(seg_r):
            j = (i + 1) % seg_r
            faces.append((ext[k] + i, ext[k] + j, inte[k] + j, inte[k] + i))

    def couleur(co, n):
        d = math.hypot(co.x, co.z)
        interieur = d < rayon + epaisseur * 0.5
        profond = max(0.0, 1.0 - abs(co.y) / (longueur / 2))
        if interieur:
            sol = 1.0 if (co.z < 0 and n.z > 0.3) else 0.0
            return (sol, 1.0 - sol * 0.6, 0.25 + 0.5 * profond)
        return (0.0, 1.0, 0.0)
    return structure(nom, (sommets, faces), couleur)


def arche(nom, graine, portee=9.0, hauteur=7.0, epaisseur=2.2):
    """Arche de roche : demi-anneau épais, pieds élargis enfouis dans le sol."""
    seg_a, seg_r = 20, 10
    decal = Vector((graine * 2.3, graine * 4.1, graine * 1.7))
    sommets, faces, anneaux = [], [], []
    for k in range(seg_a + 1):
        t = math.pi * k / seg_a
        centre = Vector((math.cos(t) * portee / 2, 0, math.sin(t) * hauteur - 1.5))
        tangente = Vector((-math.sin(t) * portee / 2, 0, math.cos(t) * hauteur)).normalized()
        a_ = Vector((0, 1, 0))
        b_ = tangente.cross(a_).normalized()
        pied = 1.0 + 0.8 * (1 - math.sin(t)) ** 3
        debut = len(sommets)
        for i in range(seg_r):
            u = 2 * math.pi * i / seg_r
            d = a_ * math.cos(u) + b_ * math.sin(u)
            p = centre + d * epaisseur * 0.5 * pied
            p += d * (noise.noise(p * 0.35 + decal) * 0.6)
            sommets.append(tuple(p))
        anneaux.append(debut)
    for k in range(seg_a):
        for i in range(seg_r):
            j = (i + 1) % seg_r
            faces.append((anneaux[k] + i, anneaux[k] + j, anneaux[k + 1] + j, anneaux[k + 1] + i))
    return structure(nom, (sommets, faces), lambda co, n: (0.0, 1.0, 0.15 if n.z < -0.3 else 0.0))


def rocher_du_large(nom, graine, hauteur=40.0, rayon=9.0):
    """Rocher du large (aiguille) : colonne bosselée, plus large en bas, qui descend loin sous l'eau."""
    seg_h, seg_r = 22, 16
    decal = Vector((graine * 5.3, graine * 2.9, graine * 7.1))
    sommets, faces, anneaux = [], [], []
    bas = -180.0
    for k in range(seg_h + 1):
        t = k / seg_h
        z = bas + (hauteur - bas) * t
        sous = max(0.0, -z) / -bas
        r = rayon * (1.0 + 1.6 * sous ** 0.8) * (1.0 - 0.55 * max(0.0, (z / hauteur)) ** 2)
        debut = len(sommets)
        for i in range(seg_r):
            a = 2 * math.pi * i / seg_r
            d = Vector((math.cos(a), math.sin(a), 0))
            p = d * r + Vector((0, 0, z))
            n = noise.noise(p * 0.06 + decal) * 0.35 + noise.noise(p * 0.2 + decal) * 0.12
            sommets.append(tuple(d * r * (1 + n) + Vector((0, 0, z))))
        anneaux.append(debut)
    for k in range(seg_h):
        for i in range(seg_r):
            j = (i + 1) % seg_r
            faces.append((anneaux[k] + i, anneaux[k] + j, anneaux[k + 1] + j, anneaux[k + 1] + i))
    sommet = len(sommets)
    sommets.append((0, 0, hauteur + 2.0))
    for i in range(seg_r):
        faces.append((anneaux[-1] + i, anneaux[-1] + (i + 1) % seg_r, sommet))
    return structure(nom, (sommets, faces), lambda co, n: (0.25 if n.z > 0.6 else 0.0, 1.0, 0.0))

def pilier_champignon(nom, graine, hauteur=7.0, rayon=1.6, chapeau=4.5):
    """Pilier en champignon : colonne de roche et large chapeau en surplomb (on nage dessous)."""
    seg_h, seg_r = 12, 14
    decal = Vector((graine * 4.3, graine * 1.9, graine * 6.1))
    sommets, faces, anneaux = [], [], []
    profil = []
    for k in range(seg_h + 1):  # colonne (de -2 m, enfouie, jusqu'au chapeau)
        t = k / seg_h
        profil.append((-2.0 + (hauteur + 2.0) * t, rayon * (1.25 - 0.35 * math.sin(t * math.pi))))
    profil += [(hauteur + 0.3, chapeau * 0.7), (hauteur + 0.9, chapeau), (hauteur + 1.7, chapeau * 0.95), (hauteur + 2.3, chapeau * 0.6), (hauteur + 2.6, 0.3)]
    for z, r in profil:
        debut = len(sommets)
        for i in range(seg_r):
            a = 2 * math.pi * i / seg_r
            d = Vector((math.cos(a), math.sin(a), 0))
            p = d * r + Vector((0, 0, z))
            n = noise.noise(p * 0.3 + decal) * 0.3 + noise.noise(p * 0.9 + decal) * 0.1
            sommets.append(tuple(d * r * (1 + n) + Vector((0, 0, z))))
        anneaux.append(debut)
    for k in range(len(anneaux) - 1):
        for i in range(seg_r):
            j = (i + 1) % seg_r
            faces.append((anneaux[k] + i, anneaux[k] + j, anneaux[k + 1] + j, anneaux[k + 1] + i))
    haut = len(sommets)
    sommets.append((0, 0, hauteur + 2.7))
    for i in range(seg_r):
        faces.append((anneaux[-1] + i, anneaux[-1] + (i + 1) % seg_r, haut))
    return structure(nom, (sommets, faces), lambda co, n: (0.4 if n.z > 0.7 else 0.0, 1.0, 0.25 if n.z < -0.5 else 0.0))


def construire():
    modeles = [
        corail_branchu("Corail_Branchu_A", 3, 0.7),
        corail_branchu("Corail_Branchu_B", 11, 0.5),
        corail_cerveau("Corail_Cerveau", 2),
        corail_table("Corail_Table", 5),
        corail_eventail("Corail_Eventail", 7),
        corail_doigts("Corail_Doigts", 9),
        eponge_tubes("Eponge_Tubes", 4),
        anemone("Anemone", 6),
        varech("Varech_Grand", 1, 5.0),
        varech("Varech_Petit", 8, 2.2),
        herbier("Herbier", 12),
        herbier("Algue_Touffe", 13, brins=8, hauteur=0.25, largeur=0.05),
        rocher("Rocher_A", 1, (0.6, 0.5, 0.4)),
        rocher("Rocher_B", 2, (0.8, 0.45, 0.35)),
        rocher("Rocher_Plat", 3, (0.7, 0.7, 0.2)),
        etoile_de_mer("EtoileDeMer"),
        coquillage("Coquillage"),
        corail_champignon("Corail_Champignon", 14),
        corail_laitue("Corail_Laitue", 15),
        corail_fouet("Corail_Fouet", 16),
        corail_bulles("Corail_Bulles", 17),
        corail_cornes("Corail_Cornes", 18),
        oursin("Oursin", 19),
        plume_de_mer("PlumeDeMer", 20),
        vers_tubes("VersTubes", 21),
        # Structures : tunnels, arches, rochers du large (shader du sol).
        tunnel("Tunnel_A", 1),
        tunnel("Tunnel_B", 2, longueur=20.0, rayon=3.0),
        arche("Arche_A", 1),
        arche("Arche_B", 2, portee=12.0, hauteur=8.0),
        pilier_champignon("Champignon_A", 1),
        pilier_champignon("Champignon_B", 2, hauteur=9.0, rayon=2.0, chapeau=6.0),
        pilier_champignon("Champignon_C", 3, hauteur=5.0, rayon=1.3, chapeau=3.5),
        rocher_du_large("RocherLarge_A", 1),
        rocher_du_large("RocherLarge_B", 2, hauteur=25.0, rayon=12.0),
        rocher_du_large("RocherLarge_C", 3, hauteur=55.0, rayon=7.0),
        # Versions simplifiées, dessinées de loin (même graine : même silhouette).
        corail_branchu("Corail_Branchu_A_Loin", 3, 0.7, niveaux=2, cotes=3),
        corail_branchu("Corail_Branchu_B_Loin", 11, 0.5, niveaux=2, cotes=3),
        corail_cerveau("Corail_Cerveau_Loin", 2, subdiv=3),
        corail_eventail("Corail_Eventail_Loin", 7, niveaux=2),
        anemone("Anemone_Loin", 6, tentacules=10),
        rocher("Rocher_A_Loin", 1, (0.6, 0.5, 0.4), subdiv=2),
        rocher("Rocher_B_Loin", 2, (0.8, 0.45, 0.35), subdiv=2),
        rocher("Rocher_Plat_Loin", 3, (0.7, 0.7, 0.2), subdiv=2),
    ]
    # Rangées pour l'aperçu (Unity ne garde que les maillages ; la position de l'objet est remise à zéro à l'export).
    return modeles


def exporter(modeles):
    os.makedirs(os.path.dirname(SORTIE), exist_ok=True)
    for ob in modeles:
        ob.location = (0, 0, 0)
    bpy.ops.export_scene.fbx(filepath=SORTIE, object_types={"MESH"}, apply_scale_options="FBX_SCALE_ALL",
                             axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="FACE",
                             colors_type="LINEAR", add_leaf_bones=False)
    total = 0
    for ob in modeles:
        tris = sum(len(p.vertices) - 2 for p in ob.data.polygons)
        total += tris
        print(f"[FondMarin] {ob.name} : {tris} triangles")
    print(f"[FondMarin] Exporté : {SORTIE} ({len(modeles)} modèles, {total} triangles)")


def apercu(modeles, chemin):
    for ob in bpy.data.objects:
        if ob.type == "MESH" and ob not in modeles:
            ob.hide_render = True
    for i, ob in enumerate(modeles):
        ob.location = ((i % 7) * 1.4, (i // 7) * 1.6, 0)
        mat = bpy.data.materials.new(ob.name)
        mat.use_nodes = True
        nodes = mat.node_tree.nodes
        bsdf = next(n for n in nodes if n.type == "BSDF_PRINCIPLED")
        attr = nodes.new("ShaderNodeVertexColor")
        attr.layer_name = "Col"
        mix = nodes.new("ShaderNodeMix")
        mix.data_type = "RGBA"
        mix.blend_type = "MULTIPLY"
        mix.inputs[0].default_value = 1.0
        teinte = (random.random() * 0.6 + 0.4, random.random() * 0.6 + 0.3, random.random() * 0.6 + 0.3, 1)
        mix.inputs[6].default_value = teinte
        mat.node_tree.links.new(attr.outputs["Color"], mix.inputs[7])
        mat.node_tree.links.new(mix.outputs[2], bsdf.inputs["Base Color"])
        ob.data.materials.append(mat)
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light = "STUDIO"
    scene.display.shading.color_type = "VERTEX"
    scene.render.resolution_x, scene.render.resolution_y = 1400, 800
    cam = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    scene.collection.objects.link(cam)
    scene.camera = cam
    centre = Vector((3.5, 1.6, 0.6))
    cam.location = centre + Vector((0, -9, 4.5))
    cam.rotation_euler = (centre - cam.location).to_track_quat("-Z", "Y").to_euler()
    cam.data.lens = 30
    scene.render.filepath = chemin
    bpy.ops.render.render(write_still=True)
    print(f"[FondMarin] Aperçu : {chemin}")


if __name__ == "__main__":
    nettoyer()
    modeles = construire()
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    exporter(modeles)
    if "--apercu" in args:
        apercu([m for m in modeles if not m.name.endswith("_Loin") and not m.name.startswith(("Tunnel", "Arche", "RocherLarge", "Champignon"))],
               args[args.index("--apercu") + 1])
