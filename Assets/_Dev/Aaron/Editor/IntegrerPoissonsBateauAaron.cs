using System;
using System.Linq;
using NaughtyWaterBuoyancy;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class IntegrerPoissonsBateauAaron
{
    private const string DossierPoissons = "Assets/_Projet/Prefabs/Poissons/";

    [MenuItem("Outils/Aaron/Intégrer les poissons au bateau")]
    public static void Integrer()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != "Assets/_Projet/Scenes/01_Bateau.unity" || EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Ouvrir 01_Bateau en mode édition.");

        GameObject[] racines = scene.GetRootGameObjects();
        GameObject bateau = racines.Single(objet => objet.name == "Bateau");
        WaterVolume eau = racines.SelectMany(objet => objet.GetComponentsInChildren<WaterVolume>()).Single();
        Bounds coque = ConfigurerBateauAaron.Trouver(bateau, "StylShip_Body").GetComponent<Renderer>().bounds;
        string[] noms = { "Fish1", "Fish2", "Fish3", "Fish2Dore" };
        EspecePoisson[] especes = noms.Select(nom => AssetDatabase.LoadAssetAtPath<EspecePoisson>(
            DossierPoissons + "Especes/Espece_" + nom + ".asset")).ToArray();
        if (especes.Any(espece => espece == null || espece.prefab == null))
            throw new InvalidOperationException("Un poisson de Nabil ou son prefab est introuvable.");

        GameObject effets = AssetDatabase.LoadAssetAtPath<GameObject>(
            DossierPoissons + "Effets/Eclaboussure.prefab");
        ParticleSystem eclaboussure = effets != null ? effets.GetComponent<ParticleSystem>() : null;

        Undo.IncrementCurrentGroup();
        int groupe = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Intégrer les poissons au bateau");
        try
        {
            GameObject peche = racines.SingleOrDefault(objet => objet.name == "PecheBateau");
            if (peche == null)
            {
                peche = new GameObject("PecheBateau");
                Undo.RegisterCreatedObjectUndo(peche, "Créer les objets de pêche du bateau");
            }

            // Un banc à bâbord laisse libre la zone d'arrivée du second bateau.
            Undo.RecordObject(peche.transform, "Positionner la zone de nage");
            peche.transform.position = new Vector3(coque.min.x - 5.5f, eau.transform.position.y - 1.5f, coque.center.z);
            ZoneNage zone = ObtenirComposant<ZoneNage>(peche);
            Undo.RecordObject(zone, "Relier la zone à la surface de l'eau");
            zone.surfaceEau = eau.transform;
            zone.taille = new Vector3(8f, 3f, 22f);

            GenerateurPoissons generateur = ObtenirComposant<GenerateurPoissons>(peche);
            var reglages = new SerializedObject(generateur);
            reglages.FindProperty("zone").objectReferenceValue = zone;
            reglages.FindProperty("effetEclaboussure").objectReferenceValue = eclaboussure;
            SerializedProperty liste = reglages.FindProperty("especes");
            liste.arraySize = especes.Length;
            for (int i = 0; i < especes.Length; i++)
                liste.GetArrayElementAtIndex(i).objectReferenceValue = especes[i];
            reglages.ApplyModifiedProperties();

            if (!racines.Any(objet => objet.GetComponentInChildren<CarnetPeche>(true) != null))
                ObtenirComposant<CarnetPeche>(peche);

            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("Les poissons de Nabil sont configurés à bâbord.");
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

    private static T ObtenirComposant<T>(GameObject objet) where T : Component
    {
        T composant = objet.GetComponent<T>();
        return composant != null ? composant : Undo.AddComponent<T>(objet);
    }
}
