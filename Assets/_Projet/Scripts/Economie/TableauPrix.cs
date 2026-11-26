using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;

/// <summary>
/// Panneau des prix : liste les espèces de la scène avec leur prix (par poisson), du plus cher au moins cher.
/// Les espèces viennent du générateur de poissons de la scène ; le prix vient de chaque espèce.
/// </summary>
public class TableauPrix : MonoBehaviour
{
    [SerializeField] TextMeshPro texte;
    [SerializeField] string titre = "PRIX DES POISSONS";
    [SerializeField] string pied = "Dépose ton poisson dans le seau pour le vendre";
    [Tooltip("Nombre maximum d'espèces affichées (les plus chères d'abord)")]
    [SerializeField] int maxLignes = 15;

    void Awake()
    {
        if (texte == null) texte = GetComponentInChildren<TextMeshPro>();
    }

    void Start() => Construire();

    public void Construire()
    {
        if (texte == null) return;
        var sb = new StringBuilder();
        sb.AppendLine($"<size=130%><b>{titre}</b></size>");
        sb.AppendLine("<size=70%><color=#BBBBBB>prix par poisson · rare = plus cher !</color></size>");
        sb.AppendLine();

        var generateur = FindFirstObjectByType<GenerateurPoissons>();
        var especes = generateur != null ? generateur.Especes : null;
        if (especes != null && especes.Count > 0)
        {
            foreach (var e in especes.Where(e => e != null).Distinct().OrderByDescending(e => e.prixParPoisson).Take(maxLignes))
                sb.AppendLine($"{e.nomAffiche}<pos=75%><color=#FFD633>{e.prixParPoisson:0} $</color>");
        }
        else sb.AppendLine("(aucune espèce dans la scène)");

        sb.AppendLine();
        sb.Append($"<size=60%><color=#BBBBBB>{pied}</color></size>");
        texte.text = sb.ToString();
    }
}
