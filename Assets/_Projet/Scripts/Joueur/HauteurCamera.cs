using Unity.XR.CoreUtils;
using UnityEngine;

/// <summary>
/// Monte la caméra du joueur de « hauteurEnPlus » mètres. À mettre sur le XR Origin.
/// En mode Floor, XROrigin remet « Camera Offset » à 0 (au démarrage et quand le suivi change) :
/// ce script réapplique le décalage. Le CharacterController du rig suit la nouvelle hauteur.
/// </summary>
[RequireComponent(typeof(XROrigin))]
public class HauteurCamera : MonoBehaviour
{
    [Tooltip("Hauteur ajoutée à la caméra (m).")]
    public float hauteurEnPlus = 0.5f;

    XROrigin origine;

    void Awake() => origine = GetComponent<XROrigin>();

    void LateUpdate()
    {
        var decalage = origine.CameraFloorOffsetObject;
        if (decalage == null) return;

        // Hauteur de base choisie par XROrigin : 0 au sol (Floor), sinon Camera Y Offset.
        float base_ = origine.CurrentTrackingOriginMode == UnityEngine.XR.TrackingOriginModeFlags.Floor ? 0f : origine.CameraYOffset;
        float cible = base_ + hauteurEnPlus;
        Vector3 p = decalage.transform.localPosition;
        if (Mathf.Abs(p.y - cible) > 0.0001f)
            decalage.transform.localPosition = new Vector3(p.x, cible, p.z);
    }
}
