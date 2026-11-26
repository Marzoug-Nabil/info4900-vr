using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// TEST SEULEMENT : simule la canne au clavier, pour tester la pêche sans casque.
// À mettre sur un objet avec le composant Appat (menu Outils > Nabil > 5).
//   K           = ferrer (pendant la morsure)
//   L (tenir)   = mouliner : l'appât remonte vers la surface
//   O           = remettre l'appât à sa place de départ
[RequireComponent(typeof(Appat))]
public class TestAppatClavier : MonoBehaviour
{
    [SerializeField] float vitesseRemontee = 0.3f;

    Appat appat;
    Vector3 depart;
    string dernierEvenement = "—";

    void Awake()
    {
        appat = GetComponent<Appat>();
        depart = transform.position;
        appat.quandTouche.AddListener(() => Noter("Touche (le bouchon bouge)"));
        appat.quandMord.AddListener(() => Noter("MORSURE ! Appuie sur K"));
        appat.quandFerre.AddListener(() => Noter("Ferré ! Combat : tiens L sans trop forcer"));
        appat.quandRate.AddListener(() => Noter("Raté (trop tôt ou trop tard)"));
        appat.quandRupture.AddListener(() => Noter("Le fil a cassé !"));
        appat.quandEpuise.AddListener(() => Noter("Poisson épuisé : remonte-le avec L"));
        appat.quandRamene.AddListener(PoissonRamene);
    }

    void Update()
    {
        bool ferrer, mouliner, remettre;
#if ENABLE_INPUT_SYSTEM
        Keyboard k = Keyboard.current;
        if (k == null) return;
        ferrer = k.kKey.wasPressedThisFrame;
        mouliner = k.lKey.isPressed;
        remettre = k.oKey.wasPressedThisFrame;
#else
        ferrer = Input.GetKeyDown(KeyCode.K);
        mouliner = Input.GetKey(KeyCode.L);
        remettre = Input.GetKeyDown(KeyCode.O);
#endif
        if (ferrer) appat.Ferrer();

        if (mouliner)
        {
            appat.Mouliner(1f);
            transform.position += Vector3.up * (vitesseRemontee * Time.deltaTime);
        }

        if (remettre)
        {
            // Lâche le poisson attrapé (s'il pend à l'appât) puis remet l'appât en place.
            foreach (Poisson p in GetComponentsInChildren<Poisson>()) p.Livrer();
            transform.position = depart;
        }
    }

    void PoissonRamene()
    {
        Poisson p = GetComponentInChildren<Poisson>();
        if (p == null || p.Espece == null) { Noter("Poisson attrapé !"); return; }
        Noter($"Attrapé : {p.NomAffiche} ({p.Espece.rarete}), {p.Poids:0.0} kg = {p.Valeur:0.00} $" + (p.EstRare ? "  ★ RARE !" : ""));
    }

    void Noter(string texte)
    {
        dernierEvenement = texte;
        Debug.Log("[Pêche] " + texte);
    }

    void OnGUI()
    {
        PoissonMordeur p = appat.PoissonInteresse;
        GUILayout.BeginArea(new Rect(10, 10, 420, 190), GUI.skin.box);
        GUILayout.Label("TEST PÊCHE  —  K ferrer · L mouliner · O livrer/reset");
        GUILayout.Label("Poisson : " + (p != null ? p.EtatActuel.ToString() : "aucun") +
                        (appat.NombreCandidats > 0 ? $"   (course : {appat.NombreCandidats} poissons)" : ""));
        GUILayout.Label("Tension : " + Barre(appat.Tension));
        GUILayout.Label("Endurance : " + (p != null ? Barre(p.Endurance01) : "—"));
        GUILayout.Label(dernierEvenement);
        CarnetPeche carnet = CarnetPeche.Instance;
        if (carnet != null)
            GUILayout.Label($"Carnet : {carnet.NombreTotal} poisson(s), {carnet.PoidsTotal:0.0} kg, {carnet.ValeurTotale:0.00} $ — objectif {carnet.Progression * 100f:0}%");
        GUILayout.EndArea();
    }

    static string Barre(float v)
    {
        int n = Mathf.RoundToInt(Mathf.Clamp01(v) * 20f);
        return new string('█', n) + new string('·', 20 - n) + $" {v * 100f:0}%";
    }
}
