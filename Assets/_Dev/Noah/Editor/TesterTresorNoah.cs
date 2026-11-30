using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using Object = UnityEngine.Object;

/// <summary>
/// Teste le trésor caché dans 01_Bateau, en mode Play, sans rien enregistrer.
/// - Menu Outils → Noah → Tester le trésor caché
/// - Ligne de commande (Unity fermé) : -executeMethod TesterTresorNoah.LancerCLI (rapport et captures dans Logs/TestTresor)
/// Scénario : clé trop chère puis achetée (2000 $), sur la hanche droite, montre avec flèche vers le trésor,
/// effets près du coffre, clé dans la serrure, écran blanc de victoire, bouton Recommencer.
/// </summary>
[InitializeOnLoad]
public static class TesterTresorNoah
{
    const string Scene = "Assets/_Projet/Scenes/01_Bateau.unity";
    const string CleActif = "TestTresor.Actif";
    const string CleCLI = "TestTresor.CLI";
    const string Dossier = "Logs/TestTresor";

    static IEnumerator routine;
    static float attenteJusqua;
    static int echecs;
    static string Rapport => Path.GetFullPath(Dossier + "/rapport.txt");

    [MenuItem("Outils/Noah/Tester le trésor caché")]
    static void Menu() => Demarrer(false);

    public static void LancerCLI() => Demarrer(true);

    static void Demarrer(bool cli)
    {
        Directory.CreateDirectory(Dossier);
        File.WriteAllText(Rapport, $"Test du trésor caché — {DateTime.Now}\n");
        SessionState.SetBool(CleCLI, cli);
        EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
        SessionState.SetBool(CleActif, true);
        EditorApplication.isPlaying = true;
    }

    static TesterTresorNoah()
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
        Debug.Log($"[Test trésor] {echecs} échec(s). Rapport : {Rapport}");
        if (SessionState.GetBool(CleCLI, false)) EditorApplication.Exit(echecs > 0 ? 2 : 0);
        else EditorApplication.isPlaying = false;
    }

    static void Ligne(string t) => File.AppendAllText(Rapport, t + "\n");
    static void Verifier(bool ok, string t) { if (!ok) echecs++; Ligne((ok ? "  [OK]    " : "  [ÉCHEC] ") + t); }
    static void Echec(string t) { echecs++; Ligne("  [ÉCHEC] " + t); }

    static void Capture(string nom, Vector3 oeil, Vector3 cible, bool depuisCamera = false, Vector3? haut = null)
    {
        var modele = Camera.main;
        var go = new GameObject("__CaptureTresor");
        var cam = go.AddComponent<Camera>();
        if (modele != null) cam.CopyFrom(modele);
        cam.stereoTargetEye = StereoTargetEyeMask.None;
        cam.nearClipPlane = 0.005f;
        cam.fieldOfView = 70f;
        if (depuisCamera && modele != null) go.transform.SetPositionAndRotation(modele.transform.position, modele.transform.rotation);
        else go.transform.SetPositionAndRotation(oeil, Quaternion.LookRotation(cible - oeil, haut ?? Vector3.up));
        var rt = new RenderTexture(900, 650, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(900, 650, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 900, 650), 0, 0);
        File.WriteAllBytes(Path.Combine(Dossier, nom), tex.EncodeToPNG());
        RenderTexture.active = null;
        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(go);
    }

    static IEnumerator Tests()
    {
        yield return 3f;
        var tresor = Tresor.Instance;
        var cle = CleTresor.Instance;
        var eau = Object.FindAnyObjectByType<NaughtyWaterBuoyancy.WaterVolume>();
        if (tresor == null || cle == null) { Echec($"Trésor {(tresor ? "ok" : "absent")}, clé {(cle ? "ok" : "absente")}"); yield break; }
        var grabCle = cle.GetComponent<XRGrabInteractable>();
        var origine = Object.FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();
        var cam = Camera.main;

        // ---------- 1. Le trésor ----------
        Ligne("\n1. Trésor caché");
        float prof = eau.GetWaterLevel(tresor.transform.position) - tresor.transform.position.y;
        Verifier(prof > 80f, $"Au fond, très profond : {prof:F0} m sous la surface");

        // ---------- 2. Achat de la clé ----------
        Ligne("\n2. Clé du trésor à vendre (2000 $)");
        Verifier(!grabCle.enabled, $"Trop chère au début ({Argent.Solde} $) : on ne peut pas la prendre");
        Capture("01_caisse_cle.png", cle.transform.position + new Vector3(0f, 0.6f, -1.3f), cle.transform.position + Vector3.up * 0.15f);
        Argent.Ajouter(2100);
        yield return null;
        Verifier(grabCle.enabled, "Avec 2100 $, la clé peut être prise");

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
        var manetteMontre = mains.First(m => m.cote == Lateralite.CoteMontre).transform.parent;
        IXRSelectInteractor main = manette.GetComponentInChildren<NearFarInteractor>();
        manette.position = cle.transform.position;
        yield return null;
        gestionnaire.SelectEnter(main, grabCle);
        yield return 0.3f;
        Verifier(CleTresor.Achetee && Argent.Solde == 100, $"Achetée : {Argent.Solde} $ restants, tenue par la main : {grabCle.isSelected}");
        gestionnaire.SelectExit(main, grabCle);
        yield return 0.5f;
        Vector3 rel = Quaternion.Inverse(Quaternion.Euler(0f, cam.transform.eulerAngles.y, 0f)) * (cle.transform.position - cam.transform.position);
        Verifier(rel.x > 0.15f && rel.y < -0.4f, $"Lâchée, elle va sur la hanche droite (par rapport aux yeux : {rel.x:F2} à droite, {rel.y:F2} en hauteur)");
        Capture("02_cle_hanche.png", cam.transform.position + cam.transform.forward * 0.9f + Vector3.down * 0.3f, cle.transform.position);

        // ---------- 3. Montre ----------
        Ligne("\n3. Montre : temps plus petit en haut, flèche vers le trésor");
        var montre = Object.FindAnyObjectByType<MontrePlongee>();
        var boussole = montre != null ? montre.GetComponent<BoussoleTresor>() : null;
        yield return 0.3f;
        if (montre == null || boussole == null) { Echec("Montre ou BoussoleTresor introuvable"); }
        else
        {
            var visuel = montre.transform.Find("Visuel");
            var fleche = visuel.Find("Fleche");
            var temps = visuel.Find("Temps").GetComponent<TMPro.TextMeshPro>();
            var distance = visuel.Find("Distance").GetComponent<TMPro.TextMeshPro>();
            Verifier(visuel.gameObject.activeInHierarchy, "La montre est visible avec la clé (même sans bouteille)");
            Verifier(fleche.gameObject.activeSelf && distance.gameObject.activeSelf && temps.fontSize < 0.08f && temps.transform.localPosition.y > 0.005f,
                     $"Flèche et distance affichées, temps plus petit ({temps.fontSize}) et en haut ({temps.transform.localPosition.y:F4}) : « {temps.text} », « {distance.text} »");
            Vector3 versTresor = Vector3.ProjectOnPlane(tresor.transform.position - fleche.position, montre.transform.forward).normalized;
            float alignement = Vector3.Dot(fleche.up, versTresor);
            Verifier(alignement > 0.98f, $"La flèche pointe vers le trésor (alignement {alignement:F3})");
            // Le bracelet entoure le poignet : la boucle passe sous l'os du poignet.
            var modele = visuel.Find("ModeleMontre");
            var bracelet = modele.GetComponentsInChildren<Renderer>().First(r => r.name == "Montre_Bracelet");
            var poignet = MainVirtuelle.TrouverOs(mains.First(m => m.cote == Lateralite.CoteMontre).modele, Lateralite.CoteMontre, "Wrist");
            Verifier(bracelet.bounds.Contains(poignet.position), $"Le bracelet fait le tour du poignet (os du poignet dans la boucle : {bracelet.bounds.Contains(poignet.position)})");
            // Vue de la montre : bras replié devant soi.
            Vector3 face = montre.transform.position - montre.transform.forward * 0.12f;
            Capture("03_montre.png", face, montre.transform.position, haut: montre.transform.up); // midi en haut de l'image
            Capture("04_montre_cote.png", montre.transform.position + montre.transform.up * 0.1f - montre.transform.forward * 0.05f, montre.transform.position);
            Capture("05_main_montre.png", poignet.position + new Vector3(0.18f, 0.12f, -0.18f), poignet.position);
        }

        // ---------- 4. Près du trésor ----------
        Ligne("\n4. Près du trésor : effets visuels et sonores");
        var lumiere = tresor.GetComponentInChildren<Light>();
        var son = tresor.GetComponent<AudioSource>();
        var particules = tresor.GetComponentInChildren<ParticleSystem>();
        Verifier(!lumiere.enabled, $"Loin : pas de lumière (à {Vector3.Distance(cam.transform.position, tresor.transform.position):F0} m)");
        Vector3 devant = tresor.transform.position + tresor.transform.forward * 2.2f + Vector3.up * 0.6f;
        origine.transform.position += devant - cam.transform.position;
        yield return 1.5f;
        Verifier(lumiere.enabled && lumiere.intensity > 1f, $"Proche : lumière dorée ({lumiere.intensity:F1})");
        Verifier(particules.particleCount > 5, $"Étincelles ({particules.particleCount})");
        Verifier(son != null && son.isPlaying && son.clip != null, $"Son du trésor ({(son != null && son.clip != null ? son.clip.name : "aucun")}, en boucle, 3D)");
        Capture("06_tresor_proche.png", Vector3.zero, Vector3.zero, depuisCamera: false);
        Capture("06_tresor_proche.png", cam.transform.position, tresor.transform.position + Vector3.up * 0.3f);
        Capture("07_tresor_loin.png", tresor.transform.position + tresor.transform.forward * 12f + Vector3.up * 4f, tresor.transform.position);

        // ---------- 5. Clé dans la serrure ----------
        Ligne("\n5. La clé dans la serrure");
        manette.position = cle.transform.position;
        yield return null;
        gestionnaire.SelectEnter(main, grabCle);
        yield return 0.2f;
        for (int i = 0; i < 20 && !tresor.Ouvert; i++)
        {
            manette.position += tresor.serrure.position - cle.Bout; // la main amène le bout de la clé sur la serrure
            yield return 0.05f;
        }
        Verifier(tresor.Ouvert, $"Le coffre s'ouvre (bout de la clé à {Vector3.Distance(cle.Bout, tresor.serrure.position):F2} m de la serrure)");
        yield return 1.4f;
        Capture("08_coffre_ouvert.png", tresor.transform.position + tresor.transform.forward * 1.6f + Vector3.up * 1.1f, tresor.transform.position + Vector3.up * 0.3f);
        yield return 2.5f;
        Verifier(EcranVictoire.Affiche && Time.timeScale == 0f, $"Écran de victoire affiché, jeu en pause (timeScale {Time.timeScale})");
        Capture("09_victoire.png", Vector3.zero, Vector3.zero, depuisCamera: true);
        var ecran = Object.FindAnyObjectByType<EcranVictoire>();
        var texte = ecran != null ? ecran.GetComponentsInChildren<TMPro.TextMeshProUGUI>().FirstOrDefault(t => t.name == "Message") : null;
        Verifier(texte != null && texte.text.StartsWith("Félicitations"), $"Message : « {texte?.text} »");
        var bouton = ecran != null ? ecran.GetComponentInChildren<Button>() : null;
        Verifier(bouton != null, "Bouton Recommencer sous le message");

        // ---------- 6. Recommencer ----------
        Ligne("\n6. Recommencer");
        if (bouton != null) bouton.onClick.Invoke();
        yield return 3f;
        Verifier(!CleTresor.Achetee && Argent.Solde == 0 && Time.timeScale == 1f && !EcranVictoire.Affiche && Tresor.Instance != null && !Tresor.Instance.Ouvert,
                 $"Jeu recommencé : clé {(CleTresor.Achetee ? "encore achetée" : "à vendre")}, {Argent.Solde} $, timeScale {Time.timeScale}");
    }
}
