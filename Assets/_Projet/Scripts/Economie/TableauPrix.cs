using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;

/// <summary>
/// Panneau des prix : liste les espèces avec leur prix au kg, du plus cher au moins cher.
/// Le texte est construit au démarrage à partir de la TablePrix.
/// </summary>
public class TableauPrix : MonoBehaviour
{
    [SerializeField] TextMeshPro texte;
    [SerializeField] string titre = "PRIX DES POISSONS";
    [SerializeField] string pied = "Dépose ton poisson dans le seau pour le vendre";

    void Awake()
    {
        if (texte == null) texte = GetComponentInChildren<TextMeshPro>();
    }

    void Start() => Construire();

    public void Construire()
    {
        if (texte == null) return;
        var table = TablePrix.Instance;

        var sb = new StringBuilder();
        sb.AppendLine($"<size=130%><b>{titre}</b></size>");
        sb.AppendLine("<size=70%><color=#BBBBBB>prix au kg</color></size>");
        sb.AppendLine();

        if (table != null && table.lignes != null)
        {
            foreach (var l in table.lignes.Where(l => l.espece != null).OrderByDescending(l => l.prixParKg))
                sb.AppendLine($"{l.espece.nomAffiche}<pos=75%><color=#FFD633>{l.prixParKg:0.#} $</color>");
        }
        else sb.AppendLine("(table des prix absente)");

        sb.AppendLine();
        sb.Append($"<size=60%><color=#BBBBBB>{pied}</color></size>");
        texte.text = sb.ToString();
    }
}
