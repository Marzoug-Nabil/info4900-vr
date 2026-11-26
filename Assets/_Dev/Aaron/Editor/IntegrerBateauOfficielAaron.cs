using System;
using System.IO;
using System.Linq;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

internal static class IntegrerBateauOfficielAaron
{
    internal const string DossierAmenagement = "Assets/_Projet/Prefabs/Bateau/Amenagement/";
    private const string SceneBateau = "Assets/_Projet/Scenes/01_Bateau.unity";
    private const string DossierTest = "Assets/_Dev/Aaron/";
    private const string DossierScripts = "Assets/_Projet/Scripts/Bateau/";

    private const string Seau = "Assets/_Projet/Prefabs/Decor/Vente/Seau.prefab";
    private const string Prix = "Assets/_Projet/Prefabs/Decor/Vente/TableauPrix.prefab";
    private const string Tutoriel = "Assets/_Projet/Prefabs/Interface/PanneauTutoriel.prefab";
    private const string Crochet = "Assets/_Projet/Prefabs/Objets/CrochetMain.prefab";

    [MenuItem("Outils/Aaron/Intégrer dans 01_Bateau")]
    public static void Integrer()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != SceneBateau || scene.isDirty || SceneManager.sceneCount != 1 ||
            EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Ouvrir 01_Bateau seule et sauvegardée en mode édition.");

        foreach (string chemin in new[] { Seau, Prix, Tutoriel, Crochet })
            if (AssetDatabase.LoadAssetAtPath<GameObject>(chemin) == null)
                throw new InvalidOperationException($"Prefab d’équipe introuvable : {chemin}");

        PromouvoirRessources();
        try
        {
            PreparerSceneTestAaron.AppliquerDimensions(scene);
            Physics.SyncTransforms();
            AjouterEchelleAaron.Ajouter(scene);
            AjouterDestinationsAaron.Ajouter(scene);
            AjouterFondMarinAaron.Ajouter(scene);
            EmbellirEnvironnementAaron.Embellir(scene);
            PlacerContributions(scene);
            PrefabriquerAmenagement(scene);
            EditorSceneManager.MarkSceneDirty(scene);
        }
        catch
        {
            // La scène était sauvegardée au départ. Revenir à cette version si l’intégration s’interrompt.
            EditorSceneManager.OpenScene(SceneBateau, OpenSceneMode.Single);
            throw;
        }
    }

    private static void PromouvoirRessources()
    {
        AssurerDossier(DossierAmenagement);
        AssurerDossier(DossierScripts);
        string[] ressources =
        {
            "CielCotier.shader", "CielMaritime.mat", "EauMaritimeTest.mat",
            "IleDesCretes.asset", "IleDesFalaises.asset", "IleDuLarge.asset", "NuagesCotiers.png",
            "RocheCotiere.mat", "RocheCotiere.png", "ReliefFondMarin.asset", "RidesSable.asset", "SableFondMarin.mat",
            "MetalEchelle.mat", "PriseEchelle.mat", "RepereFond.mat", "RepereTurquoise.mat", "RepereVise.mat",
            "RepereArrière.asset", "RepereCentre.asset", "RepereDépôt.asset", "RepereOutils.asset", "ReperePont.asset", "ReperePêche.asset"
        };
        foreach (string nom in ressources)
            Deplacer(nom, DossierAmenagement);
        Deplacer("RepereTeleportation.cs", DossierScripts);
        Deplacer("RetourParEchelle.cs", DossierScripts);
    }

    private static void AssurerDossier(string dossier)
    {
        string chemin = dossier.TrimEnd('/');
        if (!AssetDatabase.IsValidFolder(chemin))
            AssetDatabase.CreateFolder(Path.GetDirectoryName(chemin).Replace('\\', '/'), Path.GetFileName(chemin));
    }

    private static void Deplacer(string nom, string cible)
    {
        string origine = DossierTest + nom;
        if (AssetDatabase.LoadMainAssetAtPath(origine) == null)
            return;

        string erreur = AssetDatabase.MoveAsset(origine, cible + nom);
        if (!string.IsNullOrEmpty(erreur))
            throw new InvalidOperationException($"Impossible de déplacer {nom} : {erreur}");
    }

    private static void PlacerContributions(Scene scene)
    {
        GameObject[] racines = scene.GetRootGameObjects();
        GameObject bateau = racines.Single(objet => objet.name == "Bateau");
        XROrigin rig = racines.SelectMany(objet => objet.GetComponentsInChildren<XROrigin>(true)).Single();
        Transform spawn = ConfigurerBateauAaron.Trouver(bateau, "PlayerSpawnPoint");
        Transform ratelier = ConfigurerBateauAaron.Trouver(bateau, "FishingToolRack");
        Bounds caisse = ConfigurerBateauAaron.Trouver(bateau, "FishDropPoint").GetComponent<BoxCollider>().bounds;
        float pont = ConfigurerBateauAaron.Trouver(bateau, "ClosedDeckCollision").GetComponent<BoxCollider>().bounds.max.y;
        Vector3 sol = new Vector3(spawn.position.x, pont, spawn.position.z);

        PlacerPrefab<SeauVente>(scene, bateau.transform, Seau,
            new Vector3(caisse.min.x - 0.18f, pont, caisse.min.z - 0.05f), Quaternion.identity);
        PlacerPrefab<TableauPrix>(scene, bateau.transform, Prix, sol + new Vector3(-1.40f, 0f, -1.12f),
            Quaternion.LookRotation(new Vector3(-1.4f, 0f, -1.12f)));
        PanneauTutoriel panneau = PlacerPrefab<PanneauTutoriel>(scene, bateau.transform, Tutoriel,
            sol + new Vector3(0.98f, 0f, 1.02f), Quaternion.LookRotation(new Vector3(0.98f, 0f, 1.02f)));
        AdapterTutoriel(panneau);

        CrochetMain crochet = PlacerPrefab<CrochetMain>(scene, bateau.transform, Crochet,
            ratelier.position + new Vector3(-0.05f, 0.82f, -0.04f), Quaternion.Euler(-90f, 0f, 0f));
        if (crochet.GetComponent<RestePose>() == null)
            Undo.AddComponent<RestePose>(crochet.gameObject);
        if (rig.GetComponent<ReinitialiserScene>() == null)
            Undo.AddComponent<ReinitialiserScene>(rig.gameObject);
    }

    private static void AdapterTutoriel(PanneauTutoriel panneau)
    {
        var reglages = new SerializedObject(panneau);
        SerializedProperty etapes = reglages.FindProperty("etapes");
        for (int i = 0; i < etapes.arraySize; i++)
        {
            SerializedProperty etape = etapes.GetArrayElementAtIndex(i);
            SerializedProperty condition = etape.FindPropertyRelative("condition");
            if (condition.intValue != (int)EtapeTutoriel.Condition.Deplacement)
                continue;

            etape.FindPropertyRelative("titre").stringValue = "Déplace-toi sur le pont";
            etape.FindPropertyRelative("texte").stringValue =
                "Repère les anneaux turquoise. Pousse le joystick droit vers l’avant, vise un anneau, puis relâche pour te déplacer.";
            break;
        }
        reglages.ApplyModifiedProperties();
    }

    private static T PlacerPrefab<T>(Scene scene, Transform parent, string chemin, Vector3 position, Quaternion rotation)
        where T : Component
    {
        T present = scene.GetRootGameObjects().SelectMany(racine => racine.GetComponentsInChildren<T>(true)).SingleOrDefault();
        if (present != null)
            return present;

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(chemin), scene);
        instance.transform.SetParent(parent, true);
        instance.transform.SetPositionAndRotation(position, rotation);
        Undo.RegisterCreatedObjectUndo(instance, "Intégrer un prefab de l’équipe");
        return instance.GetComponentInChildren<T>(true);
    }

    private static void PrefabriquerAmenagement(Scene scene)
    {
        GameObject[] racines = scene.GetRootGameObjects();
        TransformerEnPrefab(racines.Single(objet => objet.name == "FondMarin"));
        TransformerEnPrefab(racines.Single(objet => objet.name == "IlesCotieres"));
        GameObject echelle = racines.Single(objet => objet.name == "Bateau").transform.Find("EchelleBabord").gameObject;
        if (PrefabUtility.IsAnyPrefabInstanceRoot(echelle))
            return;

        TransformerEnPrefab(echelle);
        XROrigin rig = racines.SelectMany(objet => objet.GetComponentsInChildren<XROrigin>(true)).Single();
        var retour = new SerializedObject(echelle.GetComponentInChildren<RetourParEchelle>());
        retour.FindProperty("joueur").objectReferenceValue = rig;
        retour.FindProperty("teleportation").objectReferenceValue = rig.GetComponentInChildren<TeleportationProvider>(true);
        retour.ApplyModifiedProperties();
    }

    private static void TransformerEnPrefab(GameObject objet)
    {
        if (PrefabUtility.IsAnyPrefabInstanceRoot(objet))
            return;

        string chemin = DossierAmenagement + objet.name + ".prefab";
        PrefabUtility.SaveAsPrefabAssetAndConnect(objet, chemin, InteractionMode.AutomatedAction, out bool succes);
        if (!succes)
            throw new InvalidOperationException($"Impossible de créer le prefab {objet.name}.");
    }
}
