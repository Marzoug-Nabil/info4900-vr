using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Scène démo de Noah : la caisse du bateau sert de casier. À mettre sur FishDropPoint (Box Collider Is Trigger
/// qui couvre l'intérieur de la caisse), à la place de ZoneDepotPoissons.
/// Un poisson attrapé qu'on y dépose compte dans le carnet de pêche (comme avant), mais il reste visible :
/// une copie figée du poisson se range dans la caisse, couchée sur le flanc, en rangées.
/// Le vrai poisson retourne au générateur (sinon il ne referait pas apparaître de poissons).
/// Au-delà de « capacite » poissons visibles, le plus ancien disparaît de la caisse (il reste compté).
/// Un texte au-dessus de la caisse affiche le nombre de poissons et leur valeur.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class CaisseCasier : MonoBehaviour
{
    [Tooltip("Poissons visibles au maximum dans la caisse.")]
    public int capacite = 12;
    [Tooltip("Rangées côte à côte dans la largeur de la caisse.")]
    public int rangees = 2;
    [Tooltip("Temps (s) qu'un poisson encore accroché (hameçon, flèche) doit rester dans la zone avant d'être rangé.")]
    public float delaiPoissonAccroche = 0.5f;
    public float dureeRangement = 0.45f;

    public int Nombre { get; private set; }
    public float Valeur { get; private set; }

    BoxCollider zone;
    Transform contenu;
    TextMeshPro texte;
    readonly Queue<Transform> visibles = new Queue<Transform>();
    readonly float[] hauteurRangee = new float[8];
    readonly HashSet<Poisson> enCours = new HashSet<Poisson>();
    readonly Dictionary<Poisson, float> arrivees = new Dictionary<Poisson, float>();

    void Awake()
    {
        zone = GetComponent<BoxCollider>();
        zone.isTrigger = true;
        rangees = Mathf.Clamp(rangees, 1, hauteurRangee.Length);
        contenu = new GameObject("Contenu").transform;
        contenu.SetParent(transform, false);
        CreerTexte();
    }

    void OnTriggerEnter(Collider autre) => Verifier(autre);
    void OnTriggerStay(Collider autre) => Verifier(autre);

    void OnTriggerExit(Collider autre)
    {
        var poisson = autre.GetComponentInParent<Poisson>();
        if (poisson != null) arrivees.Remove(poisson);
    }

    // Mêmes règles que ZoneDepotPoissons (Nabil) : un poisson encore accroché doit rester un moment dans la zone.
    void Verifier(Collider autre)
    {
        var poisson = autre.GetComponentInParent<Poisson>();
        if (poisson == null || poisson.EtatActuel == Poisson.Etat.Nage || enCours.Contains(poisson)) return;
        if (poisson.transform.parent != null)
        {
            if (!arrivees.TryGetValue(poisson, out float arrivee)) { arrivees[poisson] = Time.time; return; }
            if (Time.time - arrivee < delaiPoissonAccroche) return;
        }
        arrivees.Remove(poisson);
        Ranger(poisson);
    }

    void Ranger(Poisson poisson)
    {
        enCours.Add(poisson);
        Transform copie = Copier(poisson);
        Nombre++;
        Valeur += poisson.Valeur;
        poisson.Livrer(); // compte dans le carnet (objectif), puis retourne au générateur
        enCours.Remove(poisson);
        Sons.Jouer("PloufPetit", transform.position, 0.5f);
        MettreAJourTexte();
        if (copie != null) StartCoroutine(Glisser(copie));
    }

    // ---------- Copie figée du poisson ----------

    Transform Copier(Poisson poisson)
    {
        var racine = new GameObject("PoissonGarde_" + poisson.NomAffiche).transform;
        racine.SetPositionAndRotation(poisson.transform.position, poisson.transform.rotation);
        bool vide = true;
        foreach (var r in poisson.GetComponentsInChildren<Renderer>())
        {
            Mesh maillage = null;
            Vector3 echelle = r.transform.lossyScale;
            if (r is SkinnedMeshRenderer s && s.sharedMesh != null)
            {
                maillage = new Mesh { name = s.sharedMesh.name + "_fige" };
                s.BakeMesh(maillage, true); // pose actuelle, échelle comprise
                echelle = Vector3.one;
            }
            else if (r is MeshRenderer && r.TryGetComponent(out MeshFilter mf) && mf.sharedMesh != null)
                maillage = mf.sharedMesh;
            if (maillage == null) continue;

            var morceau = new GameObject(r.name);
            morceau.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation);
            morceau.transform.localScale = echelle;
            // Maillage animé : selon l'import (échelle des os), le maillage figé n'a pas toujours la bonne taille.
            // On le recale sur la boîte de l'original (taille et centre), mesurée par Unity dans le monde.
            if (r is SkinnedMeshRenderer)
            {
                Bounds fige = BornesMonde(maillage, morceau.transform);
                float plusGrand = Mathf.Max(fige.size.x, fige.size.y, fige.size.z);
                float facteur = plusGrand > 1e-6f ? Mathf.Max(r.bounds.size.x, r.bounds.size.y, r.bounds.size.z) / plusGrand : 1f;
                if (facteur > 0f && !float.IsInfinity(facteur)) morceau.transform.localScale *= facteur;
                morceau.transform.position += r.bounds.center - BornesMonde(maillage, morceau.transform).center;
            }
            morceau.transform.SetParent(racine, true);
            morceau.AddComponent<MeshFilter>().sharedMesh = maillage;
            var rendu = morceau.AddComponent<MeshRenderer>();
            rendu.sharedMaterials = r.sharedMaterials;
            rendu.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            vide = false;
        }
        if (vide) { Destroy(racine.gameObject); return null; }
        racine.SetParent(contenu, true);
        return racine;
    }

    // La copie glisse jusqu'à sa place : couchée sur le flanc, la longueur dans le sens de la caisse.
    IEnumerator Glisser(Transform copie)
    {
        Bounds b = BornesLocales(copie);
        Vector3 t = b.size;
        // Axes de la copie : le plus long va dans la longueur de la caisse (Z), le plus court vers le haut (Y).
        int longAxe = t.x >= t.y && t.x >= t.z ? 0 : t.y >= t.z ? 1 : 2;
        int courtAxe = t.x <= t.y && t.x <= t.z ? 0 : t.y <= t.z ? 1 : 2;
        if (courtAxe == longAxe) courtAxe = (longAxe + 1) % 3;
        int moyenAxe = 3 - longAxe - courtAxe;
        Quaternion pose = Quaternion.Inverse(Quaternion.LookRotation(Axe(longAxe), Axe(courtAxe)));

        Vector3 interieur = zone.size;
        float largeurRangee = interieur.x / rangees;
        float echelleNaturelle = 1f / Mathf.Max(1e-4f, contenu.lossyScale.x); // garde sa taille réelle
        float echelle = Mathf.Min(echelleNaturelle,
            interieur.z * 0.9f / Mathf.Max(1e-4f, t[longAxe]),
            largeurRangee * 0.95f / Mathf.Max(1e-4f, t[moyenAxe]));

        int rangee = Nombre % rangees;
        float fond = zone.center.y - interieur.y * 0.5f;
        if (hauteurRangee[rangee] + t[courtAxe] * echelle > interieur.y * 0.9f) hauteurRangee[rangee] = 0f; // rangée pleine : on recommence en bas
        float y = fond + hauteurRangee[rangee] + t[courtAxe] * echelle * 0.5f;
        hauteurRangee[rangee] += t[courtAxe] * echelle * 0.8f; // les poissons s'emboîtent un peu
        float x = zone.center.x - interieur.x * 0.5f + largeurRangee * (rangee + 0.5f);
        Vector3 place = new Vector3(x, y, zone.center.z + Random.Range(-0.05f, 0.05f) * interieur.z);
        // Le centre des bornes (pas le pivot du modèle) va à la place visée.
        Vector3 positionCible = place - pose * (b.center * echelle);

        visibles.Enqueue(copie);
        while (visibles.Count > capacite) Effacer(visibles.Dequeue());

        Vector3 p0 = copie.localPosition, s0 = copie.localScale;
        Quaternion r0 = copie.localRotation;
        for (float k = 0f; k < 1f; k += Time.deltaTime / dureeRangement)
        {
            if (copie == null) yield break;
            float c = 1f - (1f - k) * (1f - k);
            copie.localPosition = Vector3.Lerp(p0, positionCible, c);
            copie.localRotation = Quaternion.Slerp(r0, pose, c);
            copie.localScale = Vector3.Lerp(s0, Vector3.one * echelle, c);
            yield return null;
        }
        if (copie == null) yield break;
        copie.localPosition = positionCible;
        copie.localRotation = pose;
        copie.localScale = Vector3.one * echelle;
    }

    // Enlève une copie, avec les maillages figés créés pour elle (sinon ils resteraient en mémoire).
    static void Effacer(Transform copie)
    {
        if (copie == null) return;
        foreach (var mf in copie.GetComponentsInChildren<MeshFilter>())
            if (mf.sharedMesh != null && mf.sharedMesh.name.EndsWith("_fige")) Destroy(mf.sharedMesh);
        Destroy(copie.gameObject);
    }

    static Bounds BornesMonde(Mesh m, Transform t)
    {
        Bounds mb = m.bounds;
        var b = new Bounds(t.TransformPoint(mb.center), Vector3.zero);
        for (int i = 0; i < 8; i++)
            b.Encapsulate(t.TransformPoint(mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
        return b;
    }

    static Vector3 Axe(int i) => i == 0 ? Vector3.right : i == 1 ? Vector3.up : Vector3.forward;

    // Bornes de la copie dans son propre repère (taille réelle, en mètres).
    static Bounds BornesLocales(Transform racine)
    {
        var b = new Bounds();
        bool premier = true;
        foreach (var mf in racine.GetComponentsInChildren<MeshFilter>())
        {
            Matrix4x4 m = racine.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            Bounds mb = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 coin = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 p = m.MultiplyPoint3x4(coin);
                if (premier) { b = new Bounds(p, Vector3.zero); premier = false; } else b.Encapsulate(p);
            }
        }
        return b; // en mètres : la copie a encore son échelle monde 1 à ce moment-là
    }

    // ---------- Texte au-dessus de la caisse ----------

    void CreerTexte()
    {
        var go = new GameObject("TexteCasier");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = zone.center + Vector3.up * (zone.size.y * 0.5f + 0.35f / Mathf.Max(1e-4f, transform.lossyScale.y));
        texte = go.AddComponent<TextMeshPro>();
        texte.alignment = TextAlignmentOptions.Center;
        texte.fontSize = 0.8f; // même ordre de taille que TexteFlottant (Ayoube)
        texte.fontStyle = FontStyles.Bold;
        texte.textWrappingMode = TextWrappingModes.NoWrap;
        texte.color = new Color(1f, 0.92f, 0.6f);
        texte.rectTransform.sizeDelta = new Vector2(3f, 1f);
        go.transform.localScale = Vector3.one / Mathf.Max(1e-4f, transform.lossyScale.x); // taille en mètres
        MettreAJourTexte();
    }

    void MettreAJourTexte()
    {
        if (texte != null) texte.text = Nombre == 0 ? "Casier\n<size=70%>vide</size>" : $"Casier\n<size=70%>{Nombre} poisson{(Nombre > 1 ? "s" : "")} · {Valeur:0} $</size>";
    }

    // Le texte se tourne vers le joueur (peu coûteux : une rotation par image).
    void LateUpdate()
    {
        var cam = Camera.main;
        if (texte == null || cam == null) return;
        Vector3 d = texte.transform.position - cam.transform.position;
        d.y = 0f;
        if (d.sqrMagnitude > 1e-4f) texte.transform.rotation = Quaternion.LookRotation(d, Vector3.up);
    }
}
