using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Vérification en ligne de commande : -executeMethod VerifierAyoube.LancerCLI
/// Crée le décor et la vente, les place dans une scène vide et écrit un rapport dans Logs/VerificationAyoube.txt.
/// </summary>
public static class VerifierAyoube
{
    public static void LancerCLI()
    {
        var rapport = new StringBuilder();
        bool ok = true;
        void Test(string nom, bool bon) { rapport.AppendLine((bon ? "OK   " : "ECHEC ") + nom); ok &= bon; }

        EditorApplication.ExecuteMenuItem("Outils/Ayoube/Créer le décor (ciel, horizon, nuages)");
        EditorApplication.ExecuteMenuItem("Outils/Ayoube/Créer la vente (table des prix, seau, tableau)");

        var decor = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Projet/Prefabs/Decor/CielEtHorizon.prefab");
        Test("Prefab CielEtHorizon créé", decor != null);
        if (decor != null)
        {
            Test("6 îles", decor.transform.Find("Iles") != null && decor.transform.Find("Iles").childCount == 6);
            Test("12 nuages + script", decor.transform.Find("Nuages") != null && decor.transform.Find("Nuages").childCount == 12
                 && decor.transform.Find("Nuages").GetComponent<NuagesDerivants>() != null);
            Test("Aucun collider", decor.GetComponentsInChildren<Collider>().Length == 0);
        }
        Test("Matériau de ciel", AssetDatabase.LoadAssetAtPath<Material>("Assets/_Projet/Materials/Decor/Ciel.mat") != null);

        var seau = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Projet/Prefabs/Decor/Vente/Seau.prefab");
        var tableau = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Projet/Prefabs/Decor/Vente/TableauPrix.prefab");
        Test("Prefab Seau avec SeauVente", seau != null && seau.GetComponentInChildren<SeauVente>(true) != null);
        Test("Prefab TableauPrix avec TableauPrix", tableau != null && tableau.GetComponentInChildren<TableauPrix>(true) != null);

        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        EditorApplication.ExecuteMenuItem("Outils/Ayoube/Placer le décor dans la scène ouverte");
        Test("Décor placé dans la scène", Object.FindAnyObjectByType<NuagesDerivants>() != null);
        Test("Ciel réglé dans la scène", RenderSettings.skybox != null && RenderSettings.skybox.name == "Ciel");
        Test("Brume activée", RenderSettings.fog);
        EditorApplication.ExecuteMenuItem("Outils/Ayoube/Placer le seau et le tableau dans la scène ouverte");
        Test("Seau placé dans la scène", Object.FindAnyObjectByType<SeauVente>() != null);
        Test("Tableau placé dans la scène", Object.FindAnyObjectByType<TableauPrix>() != null);

        System.IO.Directory.CreateDirectory("Logs");
        System.IO.File.WriteAllText("Logs/VerificationAyoube.txt", rapport.ToString());
        Debug.Log("VerifierAyoube :\n" + rapport);
        EditorApplication.Exit(ok ? 0 : 1);
    }
}
