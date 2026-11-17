using System;
using System.Linq;
using NaughtyWaterBuoyancy;
using NaughtyWaterBuoyancy.Editor;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class IntegrerEauBateauAaron
{
    private const string DossierEau = "Assets/_Projet/Prefabs/Eau/";
    private const string DossierBateau = "Assets/_Projet/Prefabs/Bateau/";

    [MenuItem("Outils/Aaron/Intégrer l'eau au bateau")]
    public static void Integrer()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != "Assets/_Projet/Scenes/01_Bateau.unity" || EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Ouvrir 01_Bateau en mode édition.");

        var racines = scene.GetRootGameObjects();
        GameObject bateau = racines.Single(objet => objet.name == "Bateau");
        Transform rig = racines.SelectMany(objet => objet.GetComponentsInChildren<XROrigin>(true)).Single().transform;
        Transform spawn = ConfigurerBateauAaron.Trouver(bateau, "PlayerSpawnPoint");
        Renderer coque = ConfigurerBateauAaron.Trouver(bateau, "StylShip_Body").GetComponent<Renderer>();
        GameObject plane = racines.Single(objet => objet.name == "Plane");

        Undo.IncrementCurrentGroup();
        int groupe = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Intégrer l'eau au bateau");
        try
        {
            GameObject eau = ObtenirEau(scene, racines, "EauJour");
            GameObject horizon = ObtenirEau(scene, racines, "EauHorizonJour");
            WaterVolume volume = eau.GetComponent<WaterVolume>();
            WaterWaves vagues = eau.GetComponent<WaterWaves>();
            Vector3 surface = volume.transform.position;
            Placer(horizon.transform, new Vector3(horizon.transform.position.x, surface.y - 0.12f, horizon.transform.position.z));
            PreparerSurface(volume, vagues);

            const float tirantEau = 1.5f;
            float correction = surface.y - tirantEau - coque.bounds.min.y;
            Placer(bateau.transform, bateau.transform.position + Vector3.up * correction);
            Placer(rig, spawn.position);

            Undo.RecordObject(plane, "Masquer le plan de test");
            plane.SetActive(false);

            var flottement = bateau.GetComponent<FlottementBateau>();
            if (flottement == null)
                flottement = Undo.AddComponent<FlottementBateau>(bateau);

            var references = new SerializedObject(flottement);
            references.FindProperty("eau").objectReferenceValue = volume;
            references.FindProperty("joueur").objectReferenceValue = rig;
            references.ApplyModifiedProperties();

            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("Eau d'Issa intégrée. Coque mise à l'eau et flottement vertical configuré.");
        }
        catch
        {
            Undo.RevertAllDownToGroup(groupe);
            throw;
        }
        finally
        {
            Undo.CollapseUndoOperations(groupe);
        }
    }

    private static void PreparerSurface(WaterVolume volume, WaterWaves vagues)
    {
        MeshFilter filtre = volume.GetComponent<MeshFilter>();
        if (filtre.sharedMesh == null)
        {
            string chemin = DossierBateau + "MaillageEauBateau.asset";
            Mesh maillage = AssetDatabase.LoadAssetAtPath<Mesh>(chemin);
            if (maillage == null)
            {
                maillage = WaterMeshGenerator.GenerateMesh(volume.Rows, volume.Columns, volume.QuadSegmentSize);
                maillage.name = "MaillageEauBateau";
                AssetDatabase.CreateAsset(maillage, chemin);
            }
            Undo.RecordObject(filtre, "Assigner le maillage de l'eau");
            filtre.sharedMesh = maillage;
            PrefabUtility.RecordPrefabInstancePropertyModifications(filtre);
        }

        if (vagues.HeightMultiplier != 0f)
            return;

        Renderer rendu = volume.GetComponent<Renderer>();
        string cheminMateriau = DossierBateau + "EauBateau.mat";
        Material materiau = AssetDatabase.LoadAssetAtPath<Material>(cheminMateriau);
        if (materiau == null)
        {
            materiau = new Material(rendu.sharedMaterial) { name = "EauBateau" };
            AssetDatabase.CreateAsset(materiau, cheminMateriau);
        }
        Undo.RecordObject(rendu, "Assigner le matériau de l'eau du bateau");
        rendu.sharedMaterial = materiau;
        PrefabUtility.RecordPrefabInstancePropertyModifications(rendu);

        var reglages = new SerializedObject(vagues);
        reglages.FindProperty("heightMultiplier").floatValue = 0.035f;
        reglages.ApplyModifiedProperties();
        vagues.SyncMaterialParameters();
        EditorUtility.SetDirty(materiau);
        AssetDatabase.SaveAssetIfDirty(materiau);
    }

    private static GameObject ObtenirEau(Scene scene, GameObject[] racines, string nom)
    {
        string chemin = DossierEau + nom + ".prefab";
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(chemin);
        if (prefab == null)
            throw new InvalidOperationException($"Prefab introuvable : {chemin}");

        GameObject objet = racines.SingleOrDefault(racine =>
            PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(racine) == chemin);
        if (objet != null)
            return objet;

        objet = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        Undo.RegisterCreatedObjectUndo(objet, "Ajouter l'eau d'Issa");
        return objet;
    }

    private static void Placer(Transform cible, Vector3 position)
    {
        Undo.RecordObject(cible, "Aligner sur la ligne de flottaison");
        cible.position = position;
        PrefabUtility.RecordPrefabInstancePropertyModifications(cible);
    }
}
