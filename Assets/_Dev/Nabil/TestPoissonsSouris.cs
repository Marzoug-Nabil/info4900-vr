using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// TEST SEULEMENT (sans casque) : en mode Play, cliquer sur un poisson dans la vue Game.
// Clic gauche = attrapé puis lâché (objet physique).
// Clic droit = attrapé puis livré (vérifie les événements).
// Touche J = un poisson au hasard saute hors de l'eau.
public class TestPoissonsSouris : MonoBehaviour
{
    [SerializeField] Camera cam;
    [SerializeField] float distanceMax = 100f;

    void OnEnable()
    {
        Poisson.PoissonAttrape += AfficherAttrape;
        Poisson.PoissonLivre += AfficherLivre;
    }

    void OnDisable()
    {
        Poisson.PoissonAttrape -= AfficherAttrape;
        Poisson.PoissonLivre -= AfficherLivre;
    }

    void Update()
    {
        // Touche J : un poisson au hasard saute (pour tester les sauts).
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.jKey.wasPressedThisFrame) FaireSauterUnPoisson();
#else
        if (Input.GetKeyDown(KeyCode.J)) FaireSauterUnPoisson();
#endif

#if ENABLE_INPUT_SYSTEM
        Mouse souris = Mouse.current;
        if (souris == null) return;
        bool gauche = souris.leftButton.wasPressedThisFrame;
        bool droit = souris.rightButton.wasPressedThisFrame;
        Vector2 positionEcran = souris.position.ReadValue();
#else
        bool gauche = Input.GetMouseButtonDown(0);
        bool droit = Input.GetMouseButtonDown(1);
        Vector2 positionEcran = Input.mousePosition;
#endif
        if (!gauche && !droit) return;

        Camera c = cam != null ? cam : Camera.main;
        if (c == null) return;

        Ray rayon = c.ScreenPointToRay(positionEcran);
        if (!Physics.Raycast(rayon, out RaycastHit touche, distanceMax, ~0, QueryTriggerInteraction.Collide)) return;

        Poisson poisson = touche.collider.GetComponentInParent<Poisson>();
        if (poisson == null || !poisson.Attraper()) return;

        if (gauche) poisson.LibererPhysique();
        else poisson.Livrer();
    }

    void FaireSauterUnPoisson()
    {
        PoissonComportement[] tous = FindObjectsByType<PoissonComportement>(FindObjectsSortMode.None);
        if (tous.Length == 0) return;
        tous[Random.Range(0, tous.Length)].Sauter();
    }

    void AfficherAttrape(Poisson p) =>
        Debug.Log($"[Poissons] Attrapé : {(p.Espece ? p.Espece.nomAffiche : p.name)} ({p.Poids:0.00} kg)");

    void AfficherLivre(Poisson p) =>
        Debug.Log($"[Poissons] Livré : {(p.Espece ? p.Espece.nomAffiche : p.name)} ({p.Poids:0.00} kg)");
}
