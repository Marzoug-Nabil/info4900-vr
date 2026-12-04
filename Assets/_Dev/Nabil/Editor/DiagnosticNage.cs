using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

// TEST SEULEMENT : mesure comment nagent les poissons pendant 3 secondes (en Play) et écrit un rapport dans la Console.
// Pour chaque espèce : animation qui tourne (en boucle) ou nage par le code, vitesse, et à quel point le poisson
// tourne (s'il tourne trop vite/souvent, il « tremble »).
public static class DiagnosticNage
{
    class Mesure
    {
        public Poisson poisson;
        public Vector3 pos;
        public Vector3 avant;
        public float distance, rotation, changementsSens;
        public float dernierVirage;
        public float tempsAnimDebut;
    }

    static List<Mesure> mesures;
    static double fin;

    [MenuItem("Outils/Nabil/18. Diagnostiquer la nage (en Play, 3 secondes)")]
    static void Lancer()
    {
        if (!EditorApplication.isPlaying) { Debug.LogWarning("[Diagnostic] Lance d'abord le jeu (Play)."); return; }
        mesures = Object.FindObjectsByType<Poisson>(FindObjectsSortMode.None)
            .Where(p => p.isActiveAndEnabled && p.EtatActuel == Poisson.Etat.Nage)
            .Select(p => new Mesure { poisson = p, pos = p.transform.position, avant = p.transform.forward, tempsAnimDebut = TempsAnim(p) })
            .ToList();
        fin = EditorApplication.timeSinceStartup + 3.0;
        EditorApplication.update -= Echantillonner;
        EditorApplication.update += Echantillonner;
        Debug.Log($"[Diagnostic] Mesure de {mesures.Count} poissons pendant 3 secondes…");
    }

    static float TempsAnim(Poisson p)
    {
        Animator a = p.GetComponentInChildren<Animator>();
        if (a == null || a.runtimeAnimatorController == null || !a.isActiveAndEnabled) return -1f;
        return a.GetCurrentAnimatorStateInfo(0).normalizedTime;
    }

    static void Echantillonner()
    {
        if (!EditorApplication.isPlaying) { EditorApplication.update -= Echantillonner; return; }
        foreach (Mesure m in mesures)
        {
            if (m.poisson == null || !m.poisson.isActiveAndEnabled) continue;
            Transform t = m.poisson.transform;
            m.distance += Vector3.Distance(t.position, m.pos);
            m.pos = t.position;
            float virage = Vector3.SignedAngle(m.avant, t.forward, Vector3.up);
            m.rotation += Mathf.Abs(virage);
            if (Mathf.Abs(virage) > 0.5f && Mathf.Sign(virage) != Mathf.Sign(m.dernierVirage) && m.dernierVirage != 0f) m.changementsSens++;
            if (Mathf.Abs(virage) > 0.5f) m.dernierVirage = virage;
            m.avant = t.forward;
        }
        if (EditorApplication.timeSinceStartup < fin) return;
        EditorApplication.update -= Echantillonner;
        Rapport();
    }

    static void Rapport()
    {
        var lignes = new List<string>();
        foreach (var g in mesures.Where(m => m.poisson != null && m.poisson.Espece != null).GroupBy(m => m.poisson.Espece.nomAffiche).OrderBy(g => g.Key))
        {
            Mesure m = g.First();
            Poisson p = m.poisson;
            string anim;
            Animator a = p.GetComponentInChildren<Animator>();
            NageProcedurale np = p.GetComponent<NageProcedurale>();
            if (a != null && a.runtimeAnimatorController != null && a.isActiveAndEnabled)
            {
                AnimatorStateInfo s = a.GetCurrentAnimatorStateInfo(0);
                bool avance = s.normalizedTime - m.tempsAnimDebut > 0.1f;
                anim = $"animation {(s.loop ? "en boucle" : "SANS boucle")}, {(avance ? "tourne" : "FIGÉE")} (x{a.speed:0.0})";
            }
            else if (np != null && np.enabled) anim = $"nage par le code ({np.NombreOs} os)";
            else if (p.GetComponent<CrustaceComportement>() != null) anim = "marche au fond";
            else anim = "AUCUNE animation";

            float vitesse = g.Average(x => x.distance) / 3f;
            float rotation = g.Average(x => x.rotation) / 3f;
            float zigzags = g.Average(x => x.changementsSens) / 3f;
            string alerte = rotation > 120f || zigzags > 4f ? "  ⚠ tourne trop (tremble ?)" : "";
            lignes.Add($"{g.Key} ×{g.Count()} : {anim} · {vitesse:0.00} m/s · virage {rotation:0}°/s · {zigzags:0.0} changements de sens/s{alerte}");
        }
        Debug.Log("[Diagnostic nage]\n" + string.Join("\n", lignes));
    }

    [MenuItem("Outils/Nabil/20. Vérifier les crabes au sol (en Play)")]
    static void VerifierCrabes()
    {
        if (!EditorApplication.isPlaying) { Debug.LogWarning("[Crabes] Lance d'abord le jeu (Play)."); return; }
        var lignes = new List<string>();
        int enfonces = 0, total = 0;
        // Même ceux mis en pause au loin (OptimiseurPoissons coupe leur comportement).
        foreach (CrustaceComportement c in Object.FindObjectsByType<CrustaceComportement>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (!c.gameObject.activeInHierarchy) continue;
            // Bas du modèle, et premier sol réellement touché en descendant depuis 3 m au-dessus du crabe.
            // Si ce sol est plus haut que les pattes, le crabe est dans la roche.
            Bounds b = default; bool trouve = false;
            foreach (Renderer r in c.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                if (!trouve) { b = r.bounds; trouve = true; } else b.Encapsulate(r.bounds);
            }
            if (!trouve) continue;
            Vector3 origine = new Vector3(c.transform.position.x, b.max.y + 3f, c.transform.position.z);
            float reste = 10f, sol = float.NaN;
            for (int essai = 0; essai < 8 && reste > 0f; essai++)
            {
                if (!Physics.Raycast(origine, Vector3.down, out RaycastHit h, reste, ~0, QueryTriggerInteraction.Ignore)) break;
                if (h.collider.transform.IsChildOf(c.transform) || h.collider.attachedRigidbody != null || h.collider.GetComponentInParent<Poisson>() != null)
                { reste -= h.distance + 0.01f; origine = h.point + Vector3.down * 0.01f; continue; }
                sol = h.point.y; break;
            }
            if (float.IsNaN(sol)) continue;
            float ecart = b.min.y - sol, profondeur = -b.min.y;
            total++;
            if (ecart < -0.05f) enfonces++;
            Poisson p = c.GetComponent<Poisson>();
            lignes.Add($"{(p != null && p.Espece != null ? p.Espece.nomAffiche : c.name)} : {(ecart < -0.05f ? "ENFONCÉ" : "ok")} ({ecart * 100f:0} cm du sol, à {profondeur:0.0} m de profondeur)");
        }
        Debug.Log($"[Crabes] {enfonces} enfoncés sur {total} crustacés mesurés\n" + string.Join("\n", lignes.OrderBy(l => l)));
    }
}
