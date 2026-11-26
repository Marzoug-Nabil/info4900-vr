using System;
using System.Linq;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class PreparerSceneTestAaron
{
    private const string SceneSource = "Assets/_Projet/Scenes/01_Bateau.unity";
    private const string SceneTest = "Assets/_Dev/Aaron/Aaron_Test.unity";
    private const float EchelleBateau = 0.5f;
    private const float HauteurPont = 2.5f;

    [MenuItem("Outils/Aaron/Préparer le test des dimensions du bateau")]
    public static void Preparer()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != SceneTest || scene.isDirty || SceneManager.sceneCount != 1 ||
            EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Ouvrir Aaron_Test seule et sauvegardée en mode édition.");

        if (scene.GetRootGameObjects().Any(objet => objet.name == "Bateau"))
            throw new InvalidOperationException("Aaron_Test contient déjà un bateau. Conserver la scène de test existante.");

        Scene source = EditorSceneManager.OpenScene(SceneSource, OpenSceneMode.Single);
        // La copie conserve les surcharges des instances et les références entre objets de la scène.
        if (!EditorSceneManager.SaveScene(source, SceneTest, saveAsCopy: true))
            throw new InvalidOperationException("Impossible de créer la copie dans Aaron_Test.");

        scene = EditorSceneManager.OpenScene(SceneTest, OpenSceneMode.Single);
        AppliquerDimensions(scene);
        if (!EditorSceneManager.SaveScene(scene))
            throw new InvalidOperationException("Impossible de sauvegarder Aaron_Test.");
    }

    internal static void AppliquerDimensions(Scene scene)
    {
        GameObject[] racines = scene.GetRootGameObjects();
        GameObject bateau = racines.Single(objet => objet.name == "Bateau");
        XROrigin rig = racines.SelectMany(objet => objet.GetComponentsInChildren<XROrigin>(true)).Single();
        Transform eau = racines.Single(objet => objet.name == "EauJour").transform;
        Transform spawn = ConfigurerBateauAaron.Trouver(bateau, "PlayerSpawnPoint");
        Transform ratelier = ConfigurerBateauAaron.Trouver(bateau, "FishingToolRack");
        Renderer coque = ConfigurerBateauAaron.Trouver(bateau, "StylShip_Body").GetComponent<Renderer>();
        BoxCollider pont = ConfigurerBateauAaron.Trouver(bateau, "ClosedDeckCollision").GetComponent<BoxCollider>();

        Vector3 centreCoque = coque.bounds.center;
        float rapport = EchelleBateau / bateau.transform.localScale.x;
        bateau.transform.localScale = Vector3.one * EchelleBateau;
        // Le râtelier et ses prises restent ensemble à taille réelle.
        ratelier.localScale /= rapport;
        PrefabUtility.RecordPrefabInstancePropertyModifications(ratelier);
        Physics.SyncTransforms();

        Vector3 decalage = centreCoque - coque.bounds.center;
        decalage.y = eau.position.y + HauteurPont - pont.bounds.max.y;
        bateau.transform.position += decalage;
        PrefabUtility.RecordPrefabInstancePropertyModifications(bateau.transform);

        rig.transform.SetPositionAndRotation(spawn.position, Quaternion.Euler(0f, spawn.eulerAngles.y, 0f));
        PrefabUtility.RecordPrefabInstancePropertyModifications(rig.transform);

        Transform zones = bateau.transform.Find("ZonesTeleportationBateau");
        DimensionnerZone(zones, "PontArriere", 1.6f, 1.25f);
        DimensionnerZone(zones, "PontCentral", 0.85f, 0.85f);
        DimensionnerZone(zones, "PontAvantBabord", 0.8f, 1f);

        RecalerZoneDeNage(scene);

        EditorSceneManager.MarkSceneDirty(scene);
    }

    private static void RecalerZoneDeNage(Scene scene)
    {
        GameObject[] racines = scene.GetRootGameObjects();
        GameObject bateau = racines.Single(objet => objet.name == "Bateau");
        Bounds coque = ConfigurerBateauAaron.Trouver(bateau, "StylShip_Body").GetComponent<Renderer>().bounds;
        ZoneNage zone = racines.Single(objet => objet.name == "PecheBateau").GetComponent<ZoneNage>();

        // Un lancer court à bâbord doit tomber dans la zone après la réduction de la coque.
        const float margeCoque = 1f;
        Vector3 position = zone.transform.position;
        position.x = coque.min.x - margeCoque - zone.taille.x / 2f;
        zone.transform.position = position;
    }

    private static void DimensionnerZone(Transform zones, string nom, float largeur, float longueur)
    {
        BoxCollider collider = zones.Find(nom).GetComponent<BoxCollider>();
        Vector3 echelle = collider.transform.lossyScale;
        Vector3 taille = collider.size;
        taille.x = largeur / echelle.x;
        taille.z = longueur / echelle.z;
        collider.size = taille;
        PrefabUtility.RecordPrefabInstancePropertyModifications(collider);
    }
}
