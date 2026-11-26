using UnityEngine;

/// <summary>
/// Fait tourner lentement les nuages autour du joueur. Un seul transform bouge par image : très léger pour le Quest.
/// </summary>
public class NuagesDerivants : MonoBehaviour
{
    [Tooltip("Degrés par seconde autour de l'axe vertical.")]
    public float vitesse = 0.4f;

    void Update()
    {
        transform.Rotate(0f, vitesse * Time.deltaTime, 0f, Space.World);
    }
}
