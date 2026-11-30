using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Teste l'option « Main » (Droitier / Gaucher) dans 01_Bateau, en mode Play, sans rien enregistrer :
/// le propulseur et la montre sont sur des poignets opposés, et changent de côté avec l'option.
/// Menu Outils → Noah → Tester l'option droitier / gaucher, ou -executeMethod TesterMainsNoah.LancerCLI (Logs/TestMains).
/// </summary>
[InitializeOnLoad]
public static class TesterMainsNoah
{
    const string CleActif = "TestMains.Actif";
    const string CleCLI = "TestMains.CLI";
    static IEnumerator routine;
    static float attente;
    static int echecs;
    static string Rapport => Path.GetFullPath("Logs/TestMains/rapport.txt");

    [MenuItem("Outils/Noah/Tester l'option droitier - gaucher")]
    static void Menu() => Demarrer(false);
    public static void LancerCLI() => Demarrer(true);

    static void Demarrer(bool cli)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Rapport));
        File.WriteAllText(Rapport, $"Test droitier / gaucher — {DateTime.Now}\n");
        SessionState.SetBool(CleCLI, cli);
        EditorSceneManager.OpenScene("Assets/_Projet/Scenes/01_Bateau.unity", OpenSceneMode.Single);
        PlayerPrefs.SetInt("Options.Lateralite", 0);
        SessionState.SetBool(CleActif, true);
        EditorApplication.isPlaying = true;
    }

    static TesterMainsNoah()
    {
        if (!SessionState.GetBool(CleActif, false)) return;
        EditorApplication.playModeStateChanged += e => { if (e == PlayModeStateChange.EnteredPlayMode) Lancer(); };
        if (EditorApplication.isPlaying) Lancer();
    }

    static void Lancer()
    {
        if (routine != null) return;
        routine = Tests();
        EditorApplication.update += Avancer;
    }

    static void Avancer()
    {
        if (!EditorApplication.isPlaying || Time.realtimeSinceStartup < attente) return;
        bool encore;
        try { encore = routine.MoveNext(); if (encore) attente = Time.realtimeSinceStartup + (routine.Current is float s ? s : 0f); }
        catch (Exception e) { Verifier(false, "Test interrompu : " + e); encore = false; }
        if (encore) return;
        EditorApplication.update -= Avancer;
        routine = null;
        SessionState.SetBool(CleActif, false);
        PlayerPrefs.SetInt("Options.Lateralite", 0);
        File.AppendAllText(Rapport, $"\nBILAN : {echecs} échec(s).\n");
        if (SessionState.GetBool(CleCLI, false)) EditorApplication.Exit(echecs > 0 ? 2 : 0);
        else EditorApplication.isPlaying = false;
    }

    static void Verifier(bool ok, string t) { if (!ok) echecs++; File.AppendAllText(Rapport, (ok ? "  [OK]    " : "  [ÉCHEC] ") + t + "\n"); }

    static IEnumerator Tests()
    {
        yield return 2f;
        var propulseur = Object.FindAnyObjectByType<PropulseurPoignet>();
        var montre = Object.FindAnyObjectByType<MontrePlongee>();
        var option = Object.FindAnyObjectByType<Lateralite>();
        Verifier(propulseur != null && montre != null, "Propulseur et montre présents");
        Verifier(option != null, "Option « Main » ajoutée au XR Origin (elle apparaît dans le menu pause)");
        if (propulseur == null || montre == null || option == null) yield break;

        var champMontre = typeof(MontrePlongee).GetField("main", BindingFlags.NonPublic | BindingFlags.Instance);
        var champPropulseur = typeof(PropulseurPoignet).GetField("main", BindingFlags.NonPublic | BindingFlags.Instance);
        foreach (int choix in new[] { 0, 1, 0 })
        {
            option.Choisir(choix);
            yield return 0.3f;
            var mainMontre = (MainVirtuelle)champMontre.GetValue(montre);
            var mainProp = (MainVirtuelle)champPropulseur.GetValue(propulseur);
            string nom = choix == 0 ? "Droitier" : "Gaucher";
            var attenduProp = choix == 0 ? MainVirtuelle.Cote.Gauche : MainVirtuelle.Cote.Droite;
            Verifier(mainProp != null && mainProp.cote == attenduProp, $"{nom} : propulseur à {mainProp?.cote}");
            Verifier(mainMontre != null && mainMontre.cote != attenduProp, $"{nom} : montre à {mainMontre?.cote}");
            // Le visuel du propulseur est fixé sous le poignet de sa main.
            Verifier(propulseur.visuel != null && mainProp != null && propulseur.visuel.IsChildOf(mainProp.transform),
                     $"{nom} : visuel du propulseur sur la main {mainProp?.cote}");
        }
    }
}
