using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Bouton de réinitialisation : garder le bouton Menu (☰) de la manette gauche enfoncé pendant
/// « dureeAppui » secondes recharge la scène (touche R au clavier dans l'éditeur).
/// Ajouté tout seul dans les scènes de test listées dans « scenesAuto » ; pour une autre scène,
/// mettre ce composant sur n'importe quel objet.
/// Si la scène a un MenuPause, le bouton Menu ouvre ce menu à la place (Recommencer y est un bouton).
/// </summary>
public class ReinitialiserScene : MonoBehaviour
{
    [Tooltip("Temps (s) à garder le bouton enfoncé : évite une réinitialisation par erreur.")]
    public float dureeAppui = 0.6f;

    static readonly string[] scenesAuto = { "Noah_Test" };

    InputAction action;
    float debutAppui = -1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Installer()
    {
        SceneManager.sceneLoaded -= SceneChargee;
        SceneManager.sceneLoaded += SceneChargee;
        SceneChargee(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    static void SceneChargee(Scene scene, LoadSceneMode mode)
    {
        if (System.Array.IndexOf(scenesAuto, scene.name) < 0) return;
        if (FindAnyObjectByType<ReinitialiserScene>() != null) return;
        var go = new GameObject("ReinitialiserScene");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.AddComponent<ReinitialiserScene>();
    }

    void OnEnable()
    {
        action = new InputAction("Reinitialiser", InputActionType.Button);
        action.AddBinding("<XRController>{LeftHand}/{MenuButton}");
        action.AddBinding("<XRController>{LeftHand}/menu");
        action.AddBinding("<Keyboard>/r");
        action.Enable();
    }

    void OnDisable()
    {
        action?.Disable();
        action?.Dispose();
        action = null;
    }

    void Update()
    {
        if (action == null || MenuPause.Instance != null) return;

        if (!action.IsPressed())
        {
            debutAppui = -1f;
            return;
        }

        if (debutAppui < 0f) debutAppui = Time.unscaledTime;
        if (Time.unscaledTime - debutAppui < dureeAppui) return;

        debutAppui = float.MaxValue; // une seule fois par appui
        Recharger();
    }

    /// Recharge la scène active (argent remis à zéro). Utilisé aussi par MenuPause.
    public static void Recharger()
    {
        Debug.Log("[Réinitialiser] Rechargement de la scène.");
        Time.timeScale = 1f;
        Argent.Reinitialiser(); // l'argent repart à zéro avec la scène
        BouteilleOxygene.Retirer(); // la bouteille d'oxygène achetée aussi
        CleTresor.Retirer(); // et la clé du trésor
        ObjetAVendre.ToutRetirer(); // et l'arc, le crochet achetés
        Sons.Jouer2D("UIConfirmer");
        Scene active = SceneManager.GetActiveScene();
        if (active.buildIndex >= 0) SceneManager.LoadScene(active.buildIndex);
        else SceneManager.LoadScene(active.name);
    }
}
