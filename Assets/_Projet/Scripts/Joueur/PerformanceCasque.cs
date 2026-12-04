using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.OpenXR.Features.Meta;

/// <summary>
/// Réglages de performance du casque. S'installe tout seul au démarrage.
/// - Affichage à 80 Hz (72 Hz par défaut : le jeu ne pourrait jamais dépasser 72 fps).
/// - Résolution adaptative : un peu moins nette seulement quand la carte graphique n'arrive plus à suivre,
///   de retour à la normale dès qu'elle a de la marge.
/// </summary>
public class PerformanceCasque : MonoBehaviour
{
    const float Hz = 80f;
    const float ResolutionMin = 0.75f;

    XRDisplaySubsystem ecran;
    float tempsGpu; // moyenne (s)
    float prochainReglage;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Installer()
    {
        if (Application.isEditor) return;
        var go = new GameObject("PerformanceCasque");
        DontDestroyOnLoad(go);
        go.AddComponent<PerformanceCasque>();
    }

    IEnumerator Start()
    {
        var ecrans = new List<XRDisplaySubsystem>();
        while (ecran == null)
        {
            SubsystemManager.GetSubsystems(ecrans);
            if (ecrans.Count > 0 && ecrans[0].running) ecran = ecrans[0];
            else yield return new WaitForSecondsRealtime(0.5f);
        }
        for (int essai = 0; essai < 30 && !ecran.TryRequestDisplayRefreshRate(Hz); essai++)
            yield return new WaitForSecondsRealtime(0.5f);
    }

    void Update()
    {
        if (ecran == null || !ecran.running || !ecran.TryGetAppGPUTimeLastFrame(out float t) || t <= 0f) return;
        tempsGpu = Mathf.Lerp(tempsGpu, t * 0.001f, 0.1f); // donné en ms
        if (Time.unscaledTime < prochainReglage) return;
        prochainReglage = Time.unscaledTime + 0.4f;

        float charge = tempsGpu * Hz; // 1 = tout le temps d'une image
        float echelle = XRSettings.renderViewportScale;
        if (charge > 0.88f) echelle -= charge > 1.05f ? 0.1f : 0.05f;
        else if (charge < 0.72f) echelle += 0.05f;
        echelle = Mathf.Clamp(echelle, ResolutionMin, 1f);
        if (!Mathf.Approximately(echelle, XRSettings.renderViewportScale)) XRSettings.renderViewportScale = echelle;
    }
}
