using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Test des sons en mode Play, au clavier (scène de test d'Ayoube seulement).
/// Chaque touche joue un son à 2 m devant la caméra. Touche U : bascule surface / sous l'eau.
/// </summary>
public class TesteurSons : MonoBehaviour
{
    [System.Serializable]
    public struct Raccourci
    {
        public Key touche;
        public string son;
    }

    public Raccourci[] raccourcis =
    {
        new Raccourci { touche = Key.Digit1, son = "ArcEncoche" },
        new Raccourci { touche = Key.Digit2, son = "ArcTension" },
        new Raccourci { touche = Key.Digit3, son = "ArcTir" },
        new Raccourci { touche = Key.Digit4, son = "FlecheImpact" },
        new Raccourci { touche = Key.Digit5, son = "CanneLancer" },
        new Raccourci { touche = Key.Digit6, son = "Moulinet" },
        new Raccourci { touche = Key.Digit7, son = "PloufPetit" },
        new Raccourci { touche = Key.Digit8, son = "TouchePoisson" },
        new Raccourci { touche = Key.Digit9, son = "PoissonAttrape" },
        new Raccourci { touche = Key.Digit0, son = "Victoire" },
        new Raccourci { touche = Key.M, son = "Mouette" },
        new Raccourci { touche = Key.V, son = "Vague" },
        new Raccourci { touche = Key.G, son = "BateauGrincement" },
        new Raccourci { touche = Key.C, son = "UIClic" },
    };

    [Tooltip("Pour la touche U (sans UnderwaterEffect dans la scène).")]
    public AmbianceSonore ambiance;
    float niveauOriginal;
    bool dessous;

    void Start()
    {
        if (ambiance == null) ambiance = FindAnyObjectByType<AmbianceSonore>();
        if (ambiance != null) niveauOriginal = ambiance.niveauEau;
    }

    void Update()
    {
        var clavier = Keyboard.current;
        var cam = Camera.main;
        if (clavier == null || cam == null) return;

        Vector3 devant = cam.transform.position + cam.transform.forward * 2f;
        foreach (var r in raccourcis)
            if (clavier[r.touche].wasPressedThisFrame) Sons.Jouer(r.son, devant);

        // Simule la plongée en montant le niveau de l'eau au-dessus de la tête.
        if (clavier.uKey.wasPressedThisFrame && ambiance != null)
        {
            dessous = !dessous;
            ambiance.niveauEau = dessous ? cam.transform.position.y + 100f : niveauOriginal;
        }
    }
}
