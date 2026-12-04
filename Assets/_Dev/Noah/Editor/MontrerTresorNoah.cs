using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Menu Outils → Noah → Trésor caché : jouer l'ouverture du coffre.
/// Lance le mode Play si besoin, place le joueur devant le coffre, attend 2 s, puis joue la vraie ouverture
/// (couvercle, étincelles, son, écran de victoire). Sans clé ni casque ; rien n'est enregistré.
/// </summary>
[InitializeOnLoad]
public static class MontrerTresorNoah
{
    const string Scene = "Assets/_Projet/Scenes/01_Bateau.unity";
    const string CleActif = "MontrerTresor.Actif";
    const float Attente = 2f;

    static double debut;

    static MontrerTresorNoah() => EditorApplication.playModeStateChanged += etat =>
    {
        if (etat == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(CleActif, false)) Lancer();
        if (etat == PlayModeStateChange.ExitingPlayMode) Arreter();
    };

    [MenuItem("Outils/Noah/Trésor caché : jouer l'ouverture du coffre")]
    public static void Jouer()
    {
        if (EditorApplication.isPlaying) { Lancer(); return; }
        if (EditorSceneManager.GetActiveScene().path != Scene)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(Scene);
        }
        SessionState.SetBool(CleActif, true);
        EditorApplication.isPlaying = true;
    }

    static void Lancer()
    {
        SessionState.SetBool(CleActif, false);
        EditorApplication.update -= Avancer;
        EditorApplication.update += Avancer;
        debut = 0;
    }

    static void Arreter() => EditorApplication.update -= Avancer;

    static void Avancer()
    {
        var tresor = Tresor.Instance;
        var cam = Camera.main;
        if (tresor == null || cam == null || Time.timeSinceLevelLoad < 1f) return;
        if (tresor.Ouvert)
        {
            if (debut == 0) Debug.LogWarning("[Trésor] Le coffre est déjà ouvert : relance le mode Play.");
            Arreter();
            return;
        }
        if (debut == 0)
        {
            debut = EditorApplication.timeSinceStartup;
            EditorApplication.ExecuteMenuItem("Window/General/Game");
            // Les mains (simulées sans casque) cachent le coffre : masquées jusqu'au prochain chargement.
            foreach (var r in cam.GetComponentInParent<XROrigin>().GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = true;
        }
        PlacerJoueur(tresor, cam);
        if (EditorApplication.timeSinceStartup - debut < Attente) return;
        Arreter();
        tresor.StartCoroutine(tresor.Ouvrir());
    }

    // Devant la serrure, les yeux vers le coffre.
    static void PlacerJoueur(Tresor tresor, Camera cam)
    {
        var joueur = cam.GetComponentInParent<XROrigin>().transform;
        Vector3 avant = Vector3.ProjectOnPlane(-tresor.transform.forward, Vector3.up).normalized;
        Vector3 regard = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
        joueur.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(regard, avant, Vector3.up), Vector3.up) * joueur.rotation;
        joueur.position += tresor.transform.position - avant * 2.3f + Vector3.up * 0.9f - cam.transform.position;
    }
}
