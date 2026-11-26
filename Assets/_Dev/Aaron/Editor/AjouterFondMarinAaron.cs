using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

internal static class AjouterFondMarinAaron
{
    private const string SceneTest = "Assets/_Dev/Aaron/Aaron_Test.unity";
    private const string CheminSable = IntegrerBateauOfficielAaron.DossierAmenagement + "SableFondMarin.mat";

    [MenuItem("Outils/Aaron/Ajouter le fond marin de test")]
    public static void Ajouter()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != SceneTest || EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Ouvrir Aaron_Test en mode édition.");

        Ajouter(scene);
    }

    internal static void Ajouter(Scene scene)
    {
        GameObject[] racines = scene.GetRootGameObjects();
        if (racines.Any(objet => objet.name == "FondMarin"))
            return;

        GameObject bateau = racines.Single(objet => objet.name == "Bateau");
        Vector3 centre = ConfigurerBateauAaron.Trouver(bateau, "StylShip_Body").GetComponent<Renderer>().bounds.center;
        Transform eau = racines.Single(objet => objet.name == "EauJour").transform;

        Material sable = AssetDatabase.LoadAssetAtPath<Material>(CheminSable);
        if (sable == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                throw new InvalidOperationException("Le shader URP Lit est introuvable.");

            sable = new Material(shader) { name = "SableFondMarin", color = new Color(0.64f, 0.58f, 0.47f) };
            sable.SetFloat("_Smoothness", 0.15f);
            AssetDatabase.CreateAsset(sable, CheminSable);
        }

        GameObject fond = GameObject.CreatePrimitive(PrimitiveType.Plane);
        UnityEngine.Object.DestroyImmediate(fond.GetComponent<Collider>());
        fond.name = "FondMarin";
        fond.transform.position = new Vector3(centre.x, eau.position.y - 6f, centre.z);
        // Le plan Unity mesure 10 m de côté avant mise à l'échelle.
        fond.transform.localScale = new Vector3(6f, 1f, 6f);
        var rendu = fond.GetComponent<MeshRenderer>();
        rendu.sharedMaterial = sable;
        rendu.shadowCastingMode = ShadowCastingMode.Off;
        Undo.RegisterCreatedObjectUndo(fond, "Ajouter le fond marin");
        EditorSceneManager.MarkSceneDirty(scene);
    }
}
