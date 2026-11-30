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
}
