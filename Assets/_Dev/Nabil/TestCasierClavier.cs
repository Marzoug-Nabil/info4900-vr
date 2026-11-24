using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// TEST SEULEMENT : simule le casier au clavier (menu Outils > Nabil > 9).
//   C = descendre le casier au fond / le remonter hors de l'eau
//   V = vider le casier (les prises sont comptées dans le carnet)
[RequireComponent(typeof(Casier))]
public class TestCasierClavier : MonoBehaviour
{
    [SerializeField] float vitesse = 1.5f;

    Casier casier;
    ZoneNage zone;
    Vector3 enHaut, auFond;
    bool descendu;
    string dernierEvenement = "Appuie sur C pour descendre le casier";

    void Awake()
    {
        casier = GetComponent<Casier>();
        zone = FindFirstObjectByType<ZoneNage>();
        enHaut = transform.position;
        auFond = enHaut;
        if (zone != null)
        {
            enHaut.y = zone.SurfaceY + 0.6f;
            auFond.y = zone.Boite.min.y + 0.1f;
        }
        casier.quandCapture.AddListener(p => Noter($"Capturé : {p.NomAffiche}, {p.Poids:0.00} kg = {p.Valeur:0.00} $" + (p.EstRare ? "  ★ RARE !" : "")));
        casier.quandPlein.AddListener(() => Noter("Casier plein ! Remonte-le avec C"));
    }

    void Update()
    {
        bool basculer, vider;
#if ENABLE_INPUT_SYSTEM
        Keyboard k = Keyboard.current;
        if (k == null) return;
        basculer = k.cKey.wasPressedThisFrame;
        vider = k.vKey.wasPressedThisFrame;
#else
        basculer = Input.GetKeyDown(KeyCode.C);
        vider = Input.GetKeyDown(KeyCode.V);
#endif
        if (basculer)
        {
            descendu = !descendu;
            Noter(descendu ? "Le casier descend… attends les crabes" : "Le casier remonte");
        }
        if (vider)
        {
            float valeur = casier.ValeurContenu;
            int n = casier.Nombre;
            casier.Vider();
            Noter($"Casier vidé : {n} prise(s), {valeur:0.00} $");
        }

        Vector3 cible = descendu ? auFond : enHaut;
        transform.position = Vector3.MoveTowards(transform.position, cible, vitesse * Time.deltaTime);
    }

    void Noter(string texte)
    {
        dernierEvenement = texte;
        Debug.Log("[Casier] " + texte);
    }

    void OnGUI()
    {
        GUILayout.BeginArea(new Rect(10, 210, 420, 110), GUI.skin.box);
        GUILayout.Label("TEST CASIER  —  C descendre/remonter · V vider");
        GUILayout.Label($"Dans le casier : {casier.Nombre}/{casier.Capacite}   valeur {casier.ValeurContenu:0.00} $   " +
                        (casier.EstDansLEau ? "(dans l'eau)" : "(hors de l'eau)"));
        GUILayout.Label(dernierEvenement);
        GUILayout.EndArea();
    }
}
