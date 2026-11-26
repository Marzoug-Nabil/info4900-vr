using System.Collections;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Vérification en ligne de commande : -executeMethod VerifierAyoube.LancerCLI
/// Crée le décor et la vente, les place dans une scène vide et écrit un rapport dans Logs/VerificationAyoube.txt.
/// </summary>
[InitializeOnLoad]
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

    // ---------- Test en mode Play : -executeMethod VerifierAyoube.LancerPlayCLI ----------
    // Unity recharge les scripts en entrant en mode Play : l'état passe par SessionState et la scène par un fichier.
    const string CleActif = "VerifierAyoube.Play";
    const string ScenePlay = "Assets/_Dev/Ayoube/_TestPlay.unity";
    const string FichierRapport = "Logs/VerificationAyoubePlay.txt";
    static IEnumerator routine;
    static StringBuilder rapportPlay = new StringBuilder();
    static bool okPlay = true;
    static int erreurs;

    static void TestPlay(string nom, bool bon) { rapportPlay.AppendLine((bon ? "OK   " : "ECHEC ") + nom); okPlay &= bon; }

    static VerifierAyoube()
    {
        if (!SessionState.GetBool(CleActif, false)) return;
        EditorApplication.playModeStateChanged += etat =>
        {
            if (etat == PlayModeStateChange.EnteredPlayMode) DemarrerPlay();
        };
        if (EditorApplication.isPlaying) DemarrerPlay();
    }

    public static void LancerPlayCLI()
    {
        EditorApplication.ExecuteMenuItem("Outils/Ayoube/Créer le décor (ciel, horizon, nuages)");
        EditorApplication.ExecuteMenuItem("Outils/Ayoube/Créer la vente (table des prix, seau, tableau)");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        EditorApplication.ExecuteMenuItem("Outils/Ayoube/Placer le décor dans la scène ouverte");
        EditorApplication.ExecuteMenuItem("Outils/Ayoube/Placer le seau et le tableau dans la scène ouverte");
        EditorSceneManager.SaveScene(scene, ScenePlay);
        System.IO.Directory.CreateDirectory("Logs");
        System.IO.File.WriteAllText(FichierRapport, "");
        SessionState.SetBool(CleActif, true);
        EditorApplication.isPlaying = true;
    }

    static void DemarrerPlay()
    {
        if (routine != null) return;
        Application.logMessageReceived += (msg, trace, type) =>
        {
            if (type == LogType.Error || type == LogType.Exception) { erreurs++; rapportPlay.AppendLine("  console : " + msg); }
        };
        routine = PlayRoutine();
        EditorApplication.update += AvancerPlay;
    }

    static void AvancerPlay()
    {
        if (!EditorApplication.isPlaying) return;
        bool encore;
        try { encore = routine.MoveNext(); }
        catch (System.Exception e) { rapportPlay.AppendLine("EXCEPTION " + e); okPlay = false; encore = false; }
        if (encore) return;

        EditorApplication.update -= AvancerPlay;
        SessionState.SetBool(CleActif, false);
        TestPlay("Aucune erreur dans la console", erreurs == 0);
        System.IO.File.WriteAllText(FichierRapport, rapportPlay.ToString());
        AssetDatabase.DeleteAsset(ScenePlay);
        EditorApplication.Exit(okPlay ? 0 : 1);
    }

    static IEnumerator PlayRoutine()
    {
        for (int i = 0; i < 5; i++) yield return null;

        var seau = Object.FindAnyObjectByType<SeauVente>();
        TestPlay("Seau présent en Play", seau != null);
        var affichage = Object.FindAnyObjectByType<AffichageArgent>();
        TestPlay("Affichage de l'argent présent", affichage != null);
        TestPlay("Argent à 0 au départ", Argent.Solde == 0);

        var carnet = new GameObject("CarnetTest").AddComponent<CarnetPeche>();

        // Un poisson Fish1 attrapé (sans porteur) puis déposé dans le seau.
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Projet/Prefabs/Poissons/Poisson_Fish1.prefab");
        var espece = AssetDatabase.LoadAssetAtPath<EspecePoisson>("Assets/_Projet/Prefabs/Poissons/Especes/Espece_Fish1.asset");
        var go = Object.Instantiate(prefab);
        var poisson = go.GetComponent<Poisson>();
        var zoneNage = new GameObject("ZoneNageTest").AddComponent<ZoneNage>();
        zoneNage.transform.position = new Vector3(0f, -10f, 0f);
        poisson.Initialiser(espece, zoneNage);
        var zone = seau.GetComponent<Collider>().bounds.center;
        go.transform.position = zone;

        bool attrape = false;
        System.Action<Poisson> ecoute = p => attrape = true;
        Poisson.PoissonAttrape += ecoute;
        TestPlay("Poisson attrapé", poisson.Attraper(null));
        Poisson.PoissonAttrape -= ecoute;
        TestPlay("Évènement PoissonAttrape reçu", attrape);
        TestPlay("Texte flottant de prise créé", Object.FindObjectsByType<TexteFlottant>(FindObjectsSortMode.None).Length >= 1);
        int attendu = TablePrix.ValeurDe(poisson);
        rapportPlay.AppendLine($"  poids {poisson.Poids:F2} kg, valeur attendue {attendu} $");

        float fin = Time.realtimeSinceStartup + 4f;
        while (seau.NombreVendus == 0 && Time.realtimeSinceStartup < fin) yield return null;
        TestPlay("Poisson vendu par le seau", seau.NombreVendus == 1);
        TestPlay("Argent = valeur du poisson (" + attendu + " $)", Argent.Solde == attendu && attendu > 0);

        TestPlay("La vente compte dans le carnet (quota) : " + carnet.ValeurTotale + " $", carnet.NombreTotal == 1 && Mathf.RoundToInt(carnet.ValeurTotale) == attendu);

        // Canne : SonsCanne s'ajoute et tourne sans erreur.
        var canne = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Projet/Prefabs/Objets/CanneAPeche.prefab"));
        var sons = canne.AddComponent<SonsCanne>();
        for (int i = 0; i < 30; i++) yield return null;
        TestPlay("SonsCanne actif sur la canne", sons != null && sons.enabled);

        // Nuages : tournent.
        var nuages = Object.FindAnyObjectByType<NuagesDerivants>().transform;
        float avant = nuages.eulerAngles.y;
        for (int i = 0; i < 30; i++) yield return null;
        TestPlay("Les nuages tournent", Mathf.Abs(Mathf.DeltaAngle(avant, nuages.eulerAngles.y)) > 0f);
        TestPlay("Son de vente dans la banque", Resources.Load<BanqueSons>("BanqueSons").Trouver("Vente") != null);
    }
}
