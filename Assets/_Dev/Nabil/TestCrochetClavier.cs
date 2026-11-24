using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// TEST SEULEMENT : le crochet à main au clavier (menu Outils > Nabil > 16).
//   G = coup de crochet sur le poisson libre le plus proche
//   H = vendre / livrer le poisson qui pend au crochet
[RequireComponent(typeof(CrochetMain))]
public class TestCrochetClavier : MonoBehaviour
{
    CrochetMain crochet;
    Vector3 depart;
    Quaternion rotationDepart;
    string dernier = "G = coup de crochet sur le poisson le plus proche";

    void Awake()
    {
        crochet = GetComponent<CrochetMain>();
        depart = transform.position;
        rotationDepart = transform.rotation;
        crochet.quandPrise.AddListener(p => Noter($"Attrapé au crochet : {p.NomAffiche} ({p.Valeur:0} $)" + (p.EstRare ? "  (rare !)" : "")));
        crochet.quandRate.AddListener(Noter);
    }

    void Update()
    {
        bool coup, vendre;
#if ENABLE_INPUT_SYSTEM
        Keyboard k = Keyboard.current;
        if (k == null) return;
        coup = k.gKey.wasPressedThisFrame;
        vendre = k.hKey.wasPressedThisFrame;
#else
        coup = Input.GetKeyDown(KeyCode.G);
        vendre = Input.GetKeyDown(KeyCode.H);
#endif
        if (coup) Coup();
        if (vendre)
        {
            Poisson p = crochet.PoissonPorte;
            if (p == null) Noter("Rien au crochet.");
            else { Noter($"Vendu : {p.NomAffiche} ({p.Valeur:0} $)"); p.Livrer(); }
            transform.SetPositionAndRotation(depart, rotationDepart);
        }
    }

    void Coup()
    {
        if (crochet.PoissonPorte != null) { Noter("Il y a déjà un poisson au crochet (H pour le vendre)."); return; }

        Poisson cible = null;
        float meilleure = float.MaxValue;
        foreach (Poisson p in FindObjectsByType<Poisson>(FindObjectsSortMode.None))
        {
            if (!p.PeutEtreAttrape) continue;
            float d = Vector3.Distance(p.transform.position, depart);
            if (d < meilleure) { meilleure = d; cible = p; }
        }
        if (cible == null) { Noter("Aucun poisson à attraper."); return; }

        // On amène la pointe sur le poisson, comme si le joueur avait donné un coup.
        transform.position += cible.transform.position - crochet.Pointe.position;
        crochet.EssayerAttraper(cible);
    }

    void Noter(string texte)
    {
        dernier = texte;
        Debug.Log("[Crochet] " + texte);
    }

    void OnGUI()
    {
        GUILayout.BeginArea(new Rect(10, 330, 420, 80), GUI.skin.box);
        GUILayout.Label("TEST CROCHET  —  G coup de crochet · H vendre");
        GUILayout.Label(crochet.PoissonPorte != null ? $"Au crochet : {crochet.PoissonPorte.NomAffiche}" : "Au crochet : rien");
        GUILayout.Label(dernier);
        GUILayout.EndArea();
    }
}
