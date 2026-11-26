using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Menu Outils → Ayoube. Règle l'import des sons (compression pour le Quest), crée la banque de sons
/// (Audio/Resources/BanqueSons.asset) et le prefab Prefabs/Decor/AmbianceSonore.
/// Relancer le menu regénère la banque et le prefab : faire les réglages ici, pas dans l'asset.
/// </summary>
public static class CreerSonsAyoube
{
    const string DossierAudio = "Assets/_Projet/Audio";
    const string CheminBanque = DossierAudio + "/Resources/BanqueSons.asset";
    const string CheminPrefab = "Assets/_Projet/Prefabs/Decor/AmbianceSonore.prefab";

    // Réglages par nom de son : volume, variation de hauteur, 3D ?, distance min, distance max.
    static readonly Dictionary<string, (float vol, float varia, bool spatial, float dMin, float dMax)> Reglages =
        new Dictionary<string, (float, float, bool, float, float)>
    {
        { "Mouette",          (0.45f, 0.08f, true,  6f, 80f) },
        { "Vague",            (0.55f, 0.10f, true,  3f, 40f) },
        { "BateauGrincement", (0.35f, 0.10f, true,  1f, 10f) },
        { "PasBois",          (0.45f, 0.10f, true,  1f, 10f) },
        { "PloufPetit",       (0.80f, 0.10f, true,  1f, 30f) },
        { "PloufGrand",       (1.00f, 0.08f, true,  2f, 40f) },
        { "Bulle",            (0.50f, 0.15f, true,  0.5f, 8f) },
        { "ArcEncoche",       (0.70f, 0.05f, true,  0.5f, 8f) },
        { "ArcTension",       (0.60f, 0.00f, true,  0.5f, 8f) },
        { "ArcCraque",        (0.55f, 0.10f, true,  0.5f, 8f) },
        { "ArcTir",           (0.90f, 0.06f, true,  1f, 20f) },
        { "FlecheVol",        (0.50f, 0.08f, true,  1f, 15f) },
        { "FlecheImpact",     (0.90f, 0.08f, true,  1f, 25f) },
        { "CanneLancer",      (0.80f, 0.10f, true,  0.5f, 10f) },
        { "Moulinet",         (0.45f, 0.05f, true,  0.3f, 5f) },
        { "MoulinetFin",      (0.70f, 0.05f, true,  0.3f, 5f) },
        { "CanneEffort",      (0.55f, 0.08f, true,  0.3f, 8f) },
        { "TouchePoisson",    (0.90f, 0.05f, true,  1f, 30f) },
        { "ObjetPrise",       (0.35f, 0.10f, true,  0.3f, 5f) },
        { "ObjetLache",       (0.35f, 0.10f, true,  0.3f, 5f) },
        { "UISurvol",         (0.40f, 0.00f, false, 1f, 10f) },
        { "UIClic",           (0.60f, 0.00f, false, 1f, 10f) },
        { "UIConfirmer",      (0.60f, 0.00f, false, 1f, 10f) },
        { "UIRetour",         (0.60f, 0.00f, false, 1f, 10f) },
        { "UIErreur",         (0.60f, 0.00f, false, 1f, 10f) },
        { "PoissonAttrape",   (0.80f, 0.00f, false, 1f, 10f) },
        { "Vente",            (0.70f, 0.03f, true,  1f, 15f) },
        { "ObjectifAtteint",  (0.80f, 0.00f, false, 1f, 10f) },
        { "Victoire",         (0.90f, 0.00f, false, 1f, 10f) },
    };

    [MenuItem("Outils/Ayoube/Installer les sons (import + banque + prefab)")]
    static void Installer()
    {
        AssetDatabase.Refresh(); // importe d'abord les nouveaux .wav (Vente, Arc_Craque…)
        int clips = AssetDatabase.FindAssets("t:AudioClip", new[] { DossierAudio }).Length;
        if (clips == 0)
        {
            Debug.LogError("Aucun AudioClip trouvé dans " + DossierAudio + " : Unity n'a pas encore importé les sons. " +
                           "Attends la fin de l'import (barre en bas à droite), ou faire Assets → Reimport All, puis relance ce menu.");
            return; // ne pas écraser la banque avec une liste vide
        }
        ReglerImports();
        var banque = CreerBanque();
        CreerPrefab();
        Debug.Log($"Sons installés : {banque.sons.Length} sons dans {CheminBanque}, prefab {CheminPrefab}.");
    }

    [MenuItem("Outils/Ayoube/Placer l'ambiance + testeur dans la scène ouverte")]
    static void Placer()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path.Contains("_Projet/Scenes") &&
            !EditorUtility.DisplayDialog("Vraie scène", "Cette scène appartient à Aaron. Continuer quand même ?", "Oui", "Annuler"))
            return;

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CheminPrefab);
        if (prefab == null) { Installer(); prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CheminPrefab); }

        foreach (var vieux in Object.FindObjectsByType<AmbianceSonore>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Undo.DestroyObjectImmediate(vieux.gameObject);

        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        Undo.RegisterCreatedObjectUndo(go, "Ambiance sonore");

        // Testeur clavier : seulement dans les scènes de test.
        if (!scene.path.Contains("_Projet/Scenes") && Object.FindAnyObjectByType<TesteurSons>() == null)
        {
            var t = new GameObject("TesteurSons", typeof(TesteurSons));
            Undo.RegisterCreatedObjectUndo(t, "Testeur sons");
        }
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = go;
    }

    /// Ambiances en boucle : stéréo, Vorbis en mémoire. Sons courts : mono, ADPCM décompressé au chargement.
    static void ReglerImports()
    {
        foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { DossierAudio }))
        {
            var chemin = AssetDatabase.GUIDToAssetPath(guid);
            if (AssetImporter.GetAtPath(chemin) is not AudioImporter imp) continue;

            bool boucle = Path.GetFileNameWithoutExtension(chemin).EndsWith("_Boucle");
            var r = imp.defaultSampleSettings;
            r.sampleRateSetting = AudioSampleRateSetting.OptimizeSampleRate;
            if (boucle)
            {
                r.loadType = AudioClipLoadType.CompressedInMemory;
                r.compressionFormat = AudioCompressionFormat.Vorbis;
                r.quality = 0.6f;
            }
            else
            {
                r.loadType = AudioClipLoadType.DecompressOnLoad;
                r.compressionFormat = AudioCompressionFormat.ADPCM;
            }
            imp.defaultSampleSettings = r;
            imp.forceToMono = !boucle && !chemin.Contains("/Jeu/");
            imp.loadInBackground = boucle;
            imp.SaveAndReimport();
        }
    }

    /// Un son par nom de fichier sans le numéro : « Plouf_Petit_02.wav » → « PloufPetit ».
    static BanqueSons CreerBanque()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(CheminBanque));
        var banque = AssetDatabase.LoadAssetAtPath<BanqueSons>(CheminBanque);
        if (banque == null)
        {
            banque = ScriptableObject.CreateInstance<BanqueSons>();
            AssetDatabase.CreateAsset(banque, CheminBanque);
        }

        var groupes = AssetDatabase.FindAssets("t:AudioClip", new[] { DossierAudio })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(c => !Path.GetFileNameWithoutExtension(c).EndsWith("_Boucle"))
            .OrderBy(c => c)
            .GroupBy(c => Regex.Replace(Path.GetFileNameWithoutExtension(c), @"_\d+$", "").Replace("_", ""));

        var sons = new List<BanqueSons.Son>();
        foreach (var g in groupes)
        {
            var son = new BanqueSons.Son
            {
                nom = g.Key,
                clips = g.Select(AssetDatabase.LoadAssetAtPath<AudioClip>).ToArray(),
            };
            if (Reglages.TryGetValue(g.Key, out var r))
            {
                son.volume = r.vol; son.variation = r.varia; son.spatial = r.spatial;
                son.distanceMin = r.dMin; son.distanceMax = r.dMax;
            }
            else Debug.LogWarning($"Pas de réglage pour « {g.Key} » : valeurs par défaut.");
            sons.Add(son);
        }
        banque.sons = sons.ToArray();
        EditorUtility.SetDirty(banque);
        AssetDatabase.SaveAssets();
        return banque;
    }

    static void CreerPrefab()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(CheminPrefab));
        var go = new GameObject("AmbianceSonore");
        var a = go.AddComponent<AmbianceSonore>();
        a.mer = Clip("Ambiance/Mer_Boucle");
        a.vent = Clip("Ambiance/Vent_Boucle");
        a.sousLeau = Clip("Ambiance/SousLeau_Boucle");
        a.bulles = Clip("Ambiance/Bulles_Boucle");
        go.AddComponent<SonsInteractions>();
        PrefabUtility.SaveAsPrefabAsset(go, CheminPrefab);
        Object.DestroyImmediate(go);
    }

    static AudioClip Clip(string nom) => AssetDatabase.LoadAssetAtPath<AudioClip>($"{DossierAudio}/{nom}.wav");
}
