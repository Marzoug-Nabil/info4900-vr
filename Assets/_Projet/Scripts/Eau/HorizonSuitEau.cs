using NaughtyWaterBuoyancy;
using UnityEngine;

// À mettre sur EauHorizonJour. Au lancement, l'horizon prend exactement le matériau de l'eau proche
// (couleurs, clapotis, vagues réglées par WaterWaves), pour que la jonction ne se voie pas,
// quelle que soit la scène et même si le matériau de l'eau proche a été changé.
[DisallowMultipleComponent]
[RequireComponent(typeof(Renderer))]
public sealed class HorizonSuitEau : MonoBehaviour
{
    [SerializeField, Tooltip("Vide = première eau avec WaterWaves trouvée dans la scène.")]
    private WaterWaves eau;

    private void Start()
    {
        if (eau == null)
            eau = FindFirstObjectByType<WaterWaves>();
        if (eau == null)
            return;

        // WaterWaves a déjà écrit ses vagues dans l'instance du matériau de l'eau (Awake).
        Material source = eau.GetComponent<Renderer>().material;
        Material horizon = GetComponent<Renderer>().material;
        horizon.shader = source.shader;
        horizon.CopyPropertiesFromMaterial(source);
        horizon.shaderKeywords = source.shaderKeywords;
    }
}
