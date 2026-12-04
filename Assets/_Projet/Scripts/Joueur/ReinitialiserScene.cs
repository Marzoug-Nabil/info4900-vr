using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Recommence le jeu : recharge la scène et remet à zéro l'argent et les achats.
/// Utilisé par le menu pause (MenuPause) et l'écran de victoire (EcranVictoire).
/// </summary>
public static class ReinitialiserScene
{
    public static void Recharger()
    {
        Time.timeScale = 1f;
        Argent.Reinitialiser(); // l'argent repart à zéro avec la scène
        BouteilleOxygene.Retirer(); // la bouteille d'oxygène achetée aussi
        CleTresor.Retirer(); // et la clé du trésor
        ObjetAVendre.ToutRetirer(); // et l'arc, le crochet achetés
        Sons.Jouer2D("UIConfirmer");
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }
}
