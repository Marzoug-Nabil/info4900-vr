using UnityEngine;

/// <summary>
/// Corde simulée (dynamique par positions, même méthode que la ligne de la canne) : gravité, freinage de l'air,
/// noeuds qui ne s'éloignent pas plus que la longueur d'un segment. Les deux bouts sont fixés ; leur mouvement
/// est réparti sur les sous-pas, ce qui transmet les coups de poignet le long de la corde.
/// Classe simple (pas un composant) : le script qui l'utilise l'appelle chaque image et la dessine.
/// </summary>
public class CordeSimulee
{
    public readonly int nombrePoints;
    public float freinAir = 1.5f;
    public float freinEau = 6f;

    public Vector3[] Points => noeuds;

    readonly Vector3[] noeuds, vitesses, anciens;
    Vector3 debutPrecedent, finPrecedente;
    bool initialisee;

    public CordeSimulee(int points)
    {
        nombrePoints = Mathf.Max(3, points);
        noeuds = new Vector3[nombrePoints];
        vitesses = new Vector3[nombrePoints];
        anciens = new Vector3[nombrePoints];
    }

    /// Repart d'une corde droite immobile (ex. après une téléportation).
    public void Reinitialiser() => initialisee = false;

    /// Avance la simulation. « niveauEau » : sous ce niveau, la corde est freinée (NegativeInfinity = pas d'eau).
    public void Simuler(Vector3 debut, Vector3 fin, float longueur, float dt, float niveauEau = float.NegativeInfinity)
    {
        int n = nombrePoints;
        if (!initialisee || dt > 0.25f)
        {
            for (int i = 0; i < n; i++) { noeuds[i] = Vector3.Lerp(debut, fin, i / (n - 1f)); vitesses[i] = Vector3.zero; }
            debutPrecedent = debut;
            finPrecedente = fin;
            initialisee = true;
        }
        if (dt <= 0f) return;

        float d = Vector3.Distance(debut, fin);
        longueur = Mathf.Max(longueur, d);
        float segment = longueur / (n - 1);
        bool tendue = d >= longueur * 0.995f;

        int sousPas = Mathf.Clamp(Mathf.CeilToInt(dt * 120f), 1, 4);
        float h = dt / sousPas;
        Vector3 g = Physics.gravity;
        for (int s = 1; s <= sousPas; s++)
        {
            float f = s / (float)sousPas;
            for (int i = 1; i < n - 1; i++)
            {
                anciens[i] = noeuds[i];
                float frein = noeuds[i].y < niveauEau ? freinEau : freinAir;
                vitesses[i] = (vitesses[i] + g * h) * (1f - Mathf.Clamp01(frein * h));
                noeuds[i] += vitesses[i] * h;
            }
            noeuds[0] = Vector3.Lerp(debutPrecedent, debut, f);
            noeuds[n - 1] = Vector3.Lerp(finPrecedente, fin, f);

            // Une corde peut se plier, pas s'étirer. Passes dans les deux sens pour propager vite.
            for (int it = 0; it < 10; it++)
            {
                bool versAvant = (it & 1) == 0;
                for (int k = 0; k < n - 1; k++)
                {
                    int i = versAvant ? k : n - 2 - k;
                    Vector3 delta = noeuds[i + 1] - noeuds[i];
                    float l = delta.magnitude;
                    if (l <= segment || l < 1e-6f) continue;
                    Vector3 corr = delta * ((l - segment) / l);
                    bool fixeA = i == 0, fixeB = i + 1 == n - 1;
                    if (fixeA && fixeB) continue;
                    if (fixeA) noeuds[i + 1] -= corr;
                    else if (fixeB) noeuds[i] += corr;
                    else { noeuds[i] += corr * 0.5f; noeuds[i + 1] -= corr * 0.5f; }
                }
            }

            for (int i = 1; i < n - 1; i++)
            {
                if (tendue) noeuds[i] = Vector3.Lerp(noeuds[i], Vector3.Lerp(noeuds[0], noeuds[n - 1], i / (n - 1f)), 0.5f);
                vitesses[i] = (noeuds[i] - anciens[i]) / h;
            }
        }
        debutPrecedent = debut;
        finPrecedente = fin;
    }
}
