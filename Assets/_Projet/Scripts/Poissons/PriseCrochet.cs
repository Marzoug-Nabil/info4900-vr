using UnityEngine;

// Règles communes pour attraper un poisson avec une pointe (crochet à main, flèche) :
// chance selon la rareté, poisson épuisé au bout de la ligne, poisson qui pend par la bouche.
// Utilisé par CrochetMain et Fleche.
public static class PriseCrochet
{
    // Chance de réussir sur un poisson libre, selon sa rareté.
    [System.Serializable]
    public struct Chances
    {
        [Range(0f, 1f)] public float commun;
        [Range(0f, 1f)] public float peuCommun;
        [Range(0f, 1f)] public float rare;
        [Tooltip("Très rares et légendaires : seulement épuisés au bout de la ligne")]
        public bool grosSeulementEpuises;

        public Chances(float commun, float peuCommun, float rare, bool grosSeulementEpuises)
        {
            this.commun = commun;
            this.peuCommun = peuCommun;
            this.rare = rare;
            this.grosSeulementEpuises = grosSeulementEpuises;
        }
    }

    // Essaie d'attraper le poisson avec cette pointe. Réussi : il pend à la pointe.
    // Raté : « raison » dit pourquoi (pour l'interface). « outil » : ex. « le crochet », « la flèche ».
    public static bool Essayer(Poisson poisson, Transform pointe, Collider[] collidersOutil, Chances chances,
                               string outil, out string raison)
    {
        raison = null;
        if (poisson == null || !poisson.PeutEtreAttrape) return false;

        PoissonMordeur mordeur = poisson.GetComponent<PoissonMordeur>();
        if (mordeur != null && mordeur.EtatActuel == PoissonMordeur.Etat.Epuise)
        {
            // Poisson épuisé au bout de la ligne : on le sort de l'eau avec la pointe.
            mordeur.EtreRamene(pointe);
            Accrocher(poisson, pointe, collidersOutil);
            return true;
        }
        if (mordeur != null && mordeur.EtatActuel == PoissonMordeur.Etat.Accroche)
        {
            raison = "Il se bat encore : fatigue-le avec la canne d'abord !";
            return false;
        }

        // Poisson libre : la chance dépend de sa rareté.
        EspecePoisson e = poisson.Espece;
        int niveau = e != null ? Niveau(e.rarete) : 0;
        // Un crustacé ne mord pas à l'hameçon : impossible de l'épuiser, il se prend comme un poisson rare.
        if (niveau >= 3 && chances.grosSeulementEpuises && mordeur != null)
        {
            mordeur.Fuir(true);
            raison = $"Trop gros pour {outil} ! Prends-le à la canne.";
            return false;
        }
        float chance = niveau == 0 ? chances.commun : niveau == 1 ? chances.peuCommun : chances.rare;
        if (Random.value > chance)
        {
            if (mordeur != null) mordeur.Fuir(true);
            raison = "Raté, il s'est échappé !";
            return false;
        }

        if (mordeur != null && mordeur.EtatActuel != PoissonMordeur.Etat.Libre) mordeur.Fuir(false); // le libère d'un appât
        if (!poisson.Attraper(pointe)) return false;
        Accrocher(poisson, pointe, collidersOutil);
        return true;
    }

    // Le poisson devient enfant de la pointe et pend, tête vers le haut (accroché par la bouche).
    public static void Accrocher(Poisson poisson, Transform pointe, Collider[] collidersOutil)
    {
        Transform t = poisson.transform;
        if (!t.IsChildOf(pointe)) t.SetParent(pointe, true);
        Pendre(poisson, pointe, 1f);

        if (collidersOutil == null) return;
        foreach (Collider cp in poisson.GetComponentsInChildren<Collider>())
            foreach (Collider cc in collidersOutil)
                if (cc != null) Physics.IgnoreCollision(cp, cc);
    }

    // Place le poisson sous la pointe, bouche sur la pointe, la longueur vers le haut.
    // lissage < 1 : il se redresse peu à peu (balancement quand l'outil bouge).
    public static void Pendre(Poisson poisson, Transform pointe, float lissage)
    {
        Transform t = poisson.transform;
        CapsuleCollider cap = poisson.GetComponent<CapsuleCollider>();
        if (cap != null)
        {
            // Axe de la longueur du poisson (celui de sa hitbox).
            Vector3 axe = cap.direction == 0 ? Vector3.right : cap.direction == 1 ? Vector3.up : Vector3.forward;
            Quaternion cible = Quaternion.FromToRotation(t.TransformDirection(axe), Vector3.up) * t.rotation;
            t.rotation = Quaternion.Slerp(t.rotation, cible, lissage);
            Vector3 bouche = cap.center + axe * (cap.height * 0.5f - cap.radius * 0.5f);
            t.position += pointe.position - t.TransformPoint(bouche);
        }
        else
        {
            t.rotation = Quaternion.Slerp(t.rotation, Quaternion.LookRotation(Vector3.up, -pointe.forward), lissage);
            t.position = pointe.position - Vector3.up * DemiLongueur(poisson);
        }
    }

    static float DemiLongueur(Poisson poisson)
    {
        Bounds b = new Bounds(poisson.transform.position, Vector3.zero);
        bool trouve = false;
        foreach (Renderer r in poisson.GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer) continue;
            if (!trouve) { b = r.bounds; trouve = true; } else b.Encapsulate(r.bounds);
        }
        return trouve ? Mathf.Max(b.extents.x, b.extents.y, b.extents.z) : 0.1f;
    }

    // Ordre de rareté : 0 commun … 4 légendaire.
    public static int Niveau(EspecePoisson.Rarete r) => r switch
    {
        EspecePoisson.Rarete.Commun => 0,
        EspecePoisson.Rarete.PeuCommun => 1,
        EspecePoisson.Rarete.Rare => 2,
        EspecePoisson.Rarete.TresRare => 3,
        EspecePoisson.Rarete.Legendaire => 4,
        _ => 0
    };
}
