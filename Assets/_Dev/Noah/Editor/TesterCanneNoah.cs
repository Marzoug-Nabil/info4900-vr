using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using Object = UnityEngine.Object;

/// <summary>
/// Teste la canne et le bouton de réinitialisation dans 01_Bateau, en mode Play, sans rien enregistrer.
/// - Menu Outils → Noah → Tester la canne et le bouton de réinitialisation
/// - Ligne de commande (Unity fermé) : -executeMethod TesterCanneNoah.LancerCLI (rapport dans Logs/TestCanne)
/// Tests : canne au neutre au début (ligne rentrée, pas de lancer tout seul dans le support), premier coup vers
/// l'avant qui lance, bouton qui remet tout en place, canne ramassée avec la ligne restée sur le pont.
/// </summary>
[InitializeOnLoad]
public static class TesterCanneNoah
{
    const string Scene = "Assets/_Projet/Scenes/01_Bateau.unity";
    const string CleActif = "TestCanne.Actif";
    const string CleCLI = "TestCanne.CLI";
    const BindingFlags Prive = BindingFlags.NonPublic | BindingFlags.Instance;

    static IEnumerator routine;
    static float attenteJusqua;
    static int echecs;
    static string Rapport => Path.GetFullPath("Logs/TestCanne/rapport.txt");

    [MenuItem("Outils/Noah/Tester la canne et le bouton de réinitialisation")]
    static void Menu() => Demarrer(false);

    public static void LancerCLI() => Demarrer(true);

    static void Demarrer(bool cli)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Rapport));
        File.WriteAllText(Rapport, $"Test de la canne — {DateTime.Now}\n");
        SessionState.SetBool(CleCLI, cli);
        EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
        SessionState.SetBool(CleActif, true);
        EditorApplication.isPlaying = true;
    }

    static TesterCanneNoah()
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
        if (!EditorApplication.isPlaying || Time.realtimeSinceStartup < attenteJusqua) return;
        bool encore;
        try
        {
            encore = routine.MoveNext();
            if (encore) attenteJusqua = Time.realtimeSinceStartup + (routine.Current is float s ? s : 0f);
        }
        catch (Exception e) { Echec("Test interrompu : " + e); encore = false; }
        if (encore) return;

        EditorApplication.update -= Avancer;
        routine = null;
        SessionState.SetBool(CleActif, false);
        Ligne($"\nBILAN : {echecs} échec(s).");
        Debug.Log($"[Test canne] {echecs} échec(s). Rapport : {Rapport}");
        if (SessionState.GetBool(CleCLI, false)) EditorApplication.Exit(echecs > 0 ? 2 : 0);
        else EditorApplication.isPlaying = false;
    }

    static void Ligne(string t) => File.AppendAllText(Rapport, t + "\n");
    static void Verifier(bool ok, string t) { if (!ok) echecs++; Ligne((ok ? "  [OK]    " : "  [ÉCHEC] ") + t); }
    static void Echec(string t) { echecs++; Ligne("  [ÉCHEC] " + t); }

    static T Lire<T>(CanneAPeche c, string champ) => (T)typeof(CanneAPeche).GetField(champ, Prive).GetValue(c);
    static string Etat(CanneAPeche c) => typeof(CanneAPeche).GetField("etat", Prive).GetValue(c).ToString();
    static float DistanceFlotteur(CanneAPeche c) => Vector3.Distance(c.flotteur.position, c.bout.position);
    static string Support(XRGrabInteractable g) =>
        string.Join(", ", g.interactorsSelecting.Select(i => ((Component)i).name + (i is XRSocketInteractor ? " (support)" : "")));

    static IEnumerator Tests()
    {
        var canne = Object.FindAnyObjectByType<CanneAPeche>();
        var bouton = Object.FindAnyObjectByType<BoutonReinitialiser>();
        if (canne == null) { Echec("Canne introuvable"); yield break; }
        var prise = canne.GetComponent<XRGrabInteractable>();
        // Le bateau bouge : place mesurée dans le repère du râtelier (la canne dans le support n'a plus de parent).
        Transform ratelier = bouton != null ? bouton.transform.parent : canne.transform;
        Vector3 departCanne = ratelier.InverseTransformPoint(canne.transform.position);

        // ---------- 1. Début du jeu : la canne reste au neutre dans le support ----------
        Ligne("\n1. Début du jeu (4 s sans toucher à rien)");
        float vMax = 0f, distMax = 0f;
        string etats = Etat(canne);
        for (float t0 = Time.time; Time.time - t0 < 4f;)
        {
            vMax = Mathf.Max(vMax, Lire<Vector3>(canne, "vitesseBout").magnitude);
            distMax = Mathf.Max(distMax, DistanceFlotteur(canne));
            string e = Etat(canne);
            if (!etats.EndsWith(e)) etats += " → " + e;
            yield return null;
        }
        Ligne($"  Tenue par : {Support(prise)} ; vitesse max du bout mesurée dans le support : {vMax:F1} m/s " +
              $"(seuil du coup franc : {canne.vitesseLancerDirect} m/s)");
        Verifier(etats == "Repos", $"La canne ne se lance pas toute seule (états : {etats})");
        Verifier(Lire<bool>(canne, "ligneRentree") && distMax < 0.1f, $"Hameçon rentré au bout de la canne (distance max {distMax:F2} m)");

        // ---------- 1b. Téléportation pendant que la canne est dans le support ----------
        Ligne("\n1b. Joueur téléporté de 3 m (la canne reste dans le support)");
        var origine = Object.FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>().transform;
        Vector3 departOrigine = origine.position;
        origine.position += new Vector3(3f, 0f, 1f);
        yield return 0.5f;
        string apres = Etat(canne);
        origine.position = departOrigine;
        yield return 0.5f;
        Verifier(apres == "Repos" && Etat(canne) == "Repos" && DistanceFlotteur(canne) < 0.1f,
                 $"Pas de lancer tout seul quand le joueur est déplacé (état {apres} puis {Etat(canne)})");

        // ---------- 2. Prise en main puis coup franc vers l'avant ----------
        Ligne("\n2. Prise en main, puis un seul coup vers l'avant (sans élan arrière, sans moulinet)");
        foreach (var modalite in Object.FindObjectsByType<UnityEngine.XR.Interaction.Toolkit.Inputs.XRInputModalityManager>(FindObjectsSortMode.None))
        {
            modalite.enabled = false;
            if (modalite.leftController != null) modalite.leftController.SetActive(true);
            if (modalite.rightController != null) modalite.rightController.SetActive(true);
        }
        yield return 0.2f;
        var gestionnaire = Object.FindAnyObjectByType<XRInteractionManager>();
        var mains = Object.FindObjectsByType<MainVirtuelle>(FindObjectsSortMode.None);
        var manette = mains.First(m => m.cote == MainVirtuelle.Cote.Droite).transform.parent;
        var manetteGauche = mains.First(m => m.cote == MainVirtuelle.Cote.Gauche).transform.parent;
        IXRSelectInteractor main = manette.GetComponentInChildren<NearFarInteractor>();
        IXRSelectInteractor mainGauche = manetteGauche.GetComponentInChildren<NearFarInteractor>();

        foreach (var r in PrendreEtLancer(canne, prise, gestionnaire, main, manette)) yield return r;

        // ---------- 3. Bouton de réinitialisation ----------
        Ligne("\n3. Bouton de réinitialisation (canne lancée et tenue)");
        if (bouton == null) Echec("BoutonReinitialiser introuvable (lancer Outils → Noah → Bouton de réinitialisation des objets)");
        else
        {
            var b = bouton.GetComponent<XRSimpleInteractable>();
            gestionnaire.SelectEnter(mainGauche, b);
            yield return 0.15f;
            if (b.isSelected) gestionnaire.SelectExit(mainGauche, b);
            yield return 0.6f;
            float ecart = Vector3.Distance(ratelier.InverseTransformPoint(canne.transform.position), departCanne);
            Ligne($"  Canne tenue par : {Support(prise)} ; à {ecart:F2} m de sa place");
            Verifier(prise.interactorsSelecting.Count == 1 && prise.interactorsSelecting[0] is XRSocketInteractor, "La canne est revenue dans son support");
            Verifier(ecart < 0.05f, "À sa place de départ");
            Verifier(Etat(canne) == "Repos" && Lire<bool>(canne, "ligneRentree") && DistanceFlotteur(canne) < 0.1f,
                     $"Ligne rentrée (état {Etat(canne)}, flotteur à {DistanceFlotteur(canne):F2} m du bout)");
            foreach (var g in bouton.objets.Where(o => o != null && o.GetComponent<CanneAPeche>() == null))
                Ligne($"  [INFO]  {g.name} : tenu par « {Support(g)} », cinématique {g.GetComponent<Rigidbody>()?.isKinematic}");
        }

        // ---------- 4. Ligne restée sur le pont (l'ancien bug) ----------
        Ligne("\n4. Ligne déroulée, flotteur sur le pont (état de l'ancien bug), puis on ramasse la canne");
        typeof(CanneAPeche).GetMethod("LibererLigne", Prive).Invoke(canne, null);
        var champEtat = typeof(CanneAPeche).GetField("etat", Prive);
        champEtat.SetValue(canne, Enum.Parse(champEtat.FieldType, "Recuperation"));
        typeof(CanneAPeche).GetField("longueur", Prive).SetValue(canne, 3f);
        canne.flotteur.position = canne.bout.position + Vector3.down * 0.9f + (canne.transform.position - canne.bout.position).normalized * 0.2f;
        yield return 1f;
        Ligne($"  Avant la prise : état {Etat(canne)}, flotteur à {DistanceFlotteur(canne):F2} m du bout");
        foreach (var r in PrendreEtLancer(canne, prise, gestionnaire, main, manette)) yield return r;

        if (bouton != null)
        {
            gestionnaire.SelectEnter(mainGauche, bouton.GetComponent<XRSimpleInteractable>());
            yield return 0.6f;
        }
    }

    /// Prend la canne avec la main droite, la tient devant le joueur, puis donne un coup franc vers l'avant.
    static System.Collections.Generic.IEnumerable<object> PrendreEtLancer(CanneAPeche canne, XRGrabInteractable prise,
        XRInteractionManager gestionnaire, IXRSelectInteractor main, Transform manette)
    {
        Camera cam = Camera.main;
        Vector3 avant = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
        Vector3 droite = Vector3.Cross(Vector3.up, avant);

        manette.position = prise.GetAttachTransform(main).position;
        yield return null;
        if (prise.isSelected) gestionnaire.SelectCancel(prise.firstInteractorSelecting, prise);
        yield return null;
        gestionnaire.SelectEnter(main, prise);
        Vector3 tenue = cam.transform.position + avant * 0.35f + droite * 0.2f + Vector3.down * 0.45f;
        Quaternion rotation = Quaternion.LookRotation((avant + Vector3.up * 1.2f).normalized, -avant);
        for (float t0 = Time.time; Time.time - t0 < 0.8f;)
        {
            manette.SetPositionAndRotation(tenue, rotation);
            yield return null;
        }
        Ligne($"  Tenue par : {Support(prise)} ; EstTenue = {canne.EstTenue} ; état {Etat(canne)} ; flotteur à {DistanceFlotteur(canne):F2} m du bout");
        Verifier(canne.EstTenue, "Canne en main");
        Verifier(Etat(canne) == "Repos" && Lire<bool>(canne, "ligneRentree"), "Au neutre une fois en main (ligne rentrée, prête à lancer)");

        // Coup franc : la main avance de 0,6 m en 0,12 s en basculant la canne vers l'avant, puis s'arrête.
        string etatAvant = Etat(canne);
        float debut = Time.time, vFlotteur = 0f;
        bool lance = false;
        float vBoutMax = 0f;
        Vector3 boutDepart = canne.bout.position;
        int images = 0;
        while (Time.time - debut < 1f)
        {
            images++;
            vBoutMax = Mathf.Max(vBoutMax, Vector3.Dot(Lire<Vector3>(canne, "vitesseBout"), avant));
            float k = Mathf.Clamp01((Time.time - debut) / 0.12f);
            float lisse = k * k * (3f - 2f * k);
            Quaternion bascule = Quaternion.AngleAxis(55f * lisse, droite);
            manette.SetPositionAndRotation(tenue + avant * (0.6f * lisse), bascule * rotation);
            if (Etat(canne) == "Lance" && !lance) { lance = true; vFlotteur = canne.flotteur.linearVelocity.magnitude; }
            yield return null;
        }
        var app = canne.flotteur.GetComponent<Appat>();
        Ligne($"  [INFO]  ligneOccupee {canne.ligneOccupee}, retenir {canne.retenirDansLEau}, poisson intéressé {(app != null && app.PoissonInteresse != null ? app.PoissonInteresse.name : "aucun")}, " +
              $"bloque {Lire<float>(canne, "bloqueLancerJusqua") - Time.time:F2} s, tenueMain {Lire<bool>(canne, "tenueMain")}, Camera.main {Camera.main?.name}");
        Ligne($"  [INFO]  {images} images ; bout déplacé de {Vector3.Distance(boutDepart, canne.bout.position):F2} m ; vitesse max du bout vers l'avant {vBoutMax:F1} m/s ; " +
              $"main à {Vector3.Distance(manette.position, canne.transform.position):F2} m de la canne ; mouvement {prise.movementType}");
        Verifier(lance, $"Le coup vers l'avant lance la ligne ({etatAvant} → {Etat(canne)}, flotteur parti à {vFlotteur:F1} m/s)");
        for (float t0 = Time.time; Time.time - t0 < 2f;)
        {
            manette.SetPositionAndRotation(tenue + avant * 0.6f, Quaternion.AngleAxis(55f, droite) * rotation);
            yield return null;
        }
        Ligne($"  2 s après : état {Etat(canne)}, flotteur à {DistanceFlotteur(canne):F1} m du bout");
    }
}
