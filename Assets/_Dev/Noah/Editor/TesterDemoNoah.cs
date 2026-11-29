using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NaughtyWaterBuoyancy;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;
using Object = UnityEngine.Object;

/// <summary>
/// Teste en mode Play les ajouts de la scène démo (Noah_Test), sans rien enregistrer :
/// menu pause, choix du déplacement, presets vagues et ciel, caisse-casier, canne (ramassage et lancer raté).
/// - Menu Outils → Noah → Tester la scène démo
/// - Ligne de commande : Unity -batchmode -projectPath . -executeMethod TesterDemoNoah.LancerCLI -verifSortie dossier
/// </summary>
[InitializeOnLoad]
public static class TesterDemoNoah
{
    const string SceneDemo = "Assets/_Dev/Noah/Noah_Test.unity";
    const string CleActif = "TestDemo.Actif", CleCLI = "TestDemo.CLI", CleSortie = "TestDemo.Sortie";
    static string sortie;
    static IEnumerator routine;
    static readonly System.Collections.Generic.Stack<IEnumerator> pile = new System.Collections.Generic.Stack<IEnumerator>();
    static float attenteJusqua;
    static int erreurs;
    static readonly System.Collections.Generic.List<string> console = new System.Collections.Generic.List<string>();

    [MenuItem("Outils/Noah/Tester la scène démo (menu, options, casier, canne)")]
    static void Menu() => Demarrer(false, Path.GetFullPath("Logs/TestDemo"));

    public static void LancerCLI()
    {
        string[] args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, "-verifSortie");
        Demarrer(true, i >= 0 && i + 1 < args.Length ? args[i + 1] : Path.GetFullPath("Logs/TestDemo"));
    }

    static void Demarrer(bool cli, string dossier)
    {
        Directory.CreateDirectory(dossier);
        sortie = dossier;
        File.WriteAllText(Rapport, $"Test de {SceneDemo} — {DateTime.Now}\n");
        SessionState.SetBool(CleCLI, cli);
        SessionState.SetString(CleSortie, dossier);
        EditorSceneManager.OpenScene(SceneDemo, OpenSceneMode.Single);
        Statique();
        // Choix par défaut pour le test (les PlayerPrefs d'une partie précédente ne doivent pas compter).
        PlayerPrefs.DeleteKey("Options.Deplacement"); PlayerPrefs.DeleteKey("Options.Vagues"); PlayerPrefs.DeleteKey("Options.Ciel2");
        SessionState.SetBool(CleActif, true);
        EditorApplication.isPlaying = true;
    }

    static TesterDemoNoah()
    {
        if (!SessionState.GetBool(CleActif, false)) return;
        sortie = SessionState.GetString(CleSortie, Path.GetFullPath("Logs/TestDemo"));
        EditorApplication.playModeStateChanged += e => { if (e == PlayModeStateChange.EnteredPlayMode) Lancer(); };
        if (EditorApplication.isPlaying) Lancer();
    }

    static void Lancer()
    {
        if (routine != null) return;
        Application.logMessageReceived += Console;
        routine = Dynamique();
        EditorApplication.update += Avancer;
    }

    static void Avancer()
    {
        if (!EditorApplication.isPlaying || Time.realtimeSinceStartup < attenteJusqua) return;
        bool encore;
        try
        {
            // Pile de routines : « yield return UneAutreRoutine() » l'exécute jusqu'au bout avant de continuer.
            if (pile.Count == 0) pile.Push(routine);
            while (true)
            {
                var haut = pile.Peek();
                if (haut.MoveNext())
                {
                    if (haut.Current is IEnumerator imbriquee) { pile.Push(imbriquee); continue; }
                    attenteJusqua = Time.realtimeSinceStartup + (haut.Current is float s ? s : 0.02f);
                    encore = true;
                    break;
                }
                pile.Pop();
                if (pile.Count == 0) { encore = false; break; }
            }
        }
        catch (Exception e) { Echec("Test interrompu : " + e); encore = false; }
        if (!encore) Terminer();
    }

    static void Terminer()
    {
        EditorApplication.update -= Avancer;
        Application.logMessageReceived -= Console;
        routine = null;
        pile.Clear();
        SessionState.SetBool(CleActif, false);
        Titre("Console");
        Ligne($"{console.Count} erreur(s) distincte(s)");
        foreach (var m in console.Take(20)) Ligne("  " + m);
        Ligne($"\nBILAN : {erreurs} échec(s).");
        if (SessionState.GetBool(CleCLI, false)) EditorApplication.Exit(erreurs > 0 ? 2 : 0);
        else EditorApplication.isPlaying = false;
    }

    static void Console(string m, string pile, LogType t)
    {
        if (t != LogType.Error && t != LogType.Exception && t != LogType.Assert) return;
        string l = m.Split('\n')[0];
        if (!console.Contains(l)) console.Add(l);
    }

    static string Rapport => Path.Combine(sortie, "test_demo.txt");
    static void Ligne(string t) => File.AppendAllText(Rapport, t + "\n");
    static void Titre(string t) => Ligne($"\n=== {t} ===");
    static void Ok(string t) => Ligne("  [OK]    " + t);
    static void Info(string t) => Ligne("  [INFO]  " + t);
    static void Echec(string t) { erreurs++; Ligne("  [ÉCHEC] " + t); }
    static void Verifier(bool ok, string t) { if (ok) Ok(t); else Echec(t); }
    static T Champ<T>(object o, string nom) => (T)o.GetType().GetField(nom, BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(o);

    // ---------- Mode édition ----------

    static void Statique()
    {
        Titre("Scène démo (mode édition)");
        var racines = EditorSceneManager.GetActiveScene().GetRootGameObjects();
        Verifier(racines.All(r => r.name != "AppatTest" && r.name != "Plane"), "AppatTest et Plane enlevés");
        Verifier(Object.FindAnyObjectByType<MenuPause>() != null, "MenuPause présent");
        Verifier(Object.FindAnyObjectByType<ChoixDeplacement>() != null, "ChoixDeplacement sur le XR Origin");
        Verifier(Object.FindAnyObjectByType<PresetVagues>() != null && Object.FindAnyObjectByType<PresetCiel>() != null, "PresetVagues et PresetCiel présents");
        var depot = Object.FindAnyObjectByType<ZoneDepotPoissons>(FindObjectsInactive.Include);
        Verifier(depot != null && !depot.enabled && depot.GetComponent<CaisseCasier>() != null, "Caisse : ZoneDepotPoissons désactivée, CaisseCasier ajouté");
        int dossier = AssetDatabase.FindAssets("t:EspecePoisson", new[] { "Assets/_Projet/Prefabs/Poissons/Especes" }).Length;
        var gen = Object.FindAnyObjectByType<GenerateurPoissons>(FindObjectsInactive.Include);
        int dansGen = new SerializedObject(gen).FindProperty("especes").arraySize;
        Verifier(dansGen == dossier, $"Générateur : {dansGen} espèces sur {dossier} dans le dossier de Nabil");
        var mains = Object.FindObjectsByType<MainVirtuelle>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        Verifier(mains.Length == 2 && mains.All(m => m.modele.GetComponentsInChildren<SkinnedMeshRenderer>(true).All(r => r.sharedMaterial != null && r.sharedMaterial.name == "MainJoueur")), "Mains : peau opaque (MainJoueur)");
        var eau = Object.FindAnyObjectByType<WaterWaves>(FindObjectsInactive.Include);
        var autres = PrefabUtility.GetObjectOverrides(eau.gameObject).Where(o => !(o.instanceObject is Transform) && !(o.instanceObject is NageJoueur) && !(o.instanceObject is BrasseJoueur)).ToList();
        Verifier(autres.Count == 0 && !eau.GetComponent<NageJoueur>().enabled && !eau.GetComponent<BrasseJoueur>().enabled,
            $"EauJour : réglages d'Issa gardés, seuls NageJoueur et BrasseJoueur sont désactivés (remplacés par NageFluide) ; autres changements : {autres.Count}");
        Verifier(Object.FindAnyObjectByType<FlottementDemo>() != null, "FlottementDemo sur le bateau");
        var propulseur = Object.FindAnyObjectByType<PropulseurPoignet>(FindObjectsInactive.Include);
        Verifier(propulseur != null && propulseur.GetComponentInParent<XROrigin>(true) != null && propulseur.bulles != null && propulseur.son != null,
            "PropulseurPoignet dans le XR Origin (bulles et son branchés)");
        Verifier(Object.FindObjectsByType<NuagesDerivants>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length > 0, "Décor d'Ayoube (CielEtHorizon) placé");
    }

    // ---------- Mode Play ----------

    static IEnumerator Dynamique()
    {
        yield return 3f;
        var rig = Object.FindAnyObjectByType<XROrigin>();
        var marche = rig.GetComponentInChildren<ContinuousMoveProvider>(true);
        var tp = rig.GetComponentInChildren<TeleportationProvider>(true);
        var gauche = rig.GetComponentsInChildren<ControllerInputActionManager>(true).First(m => m.name.Contains("Left"));
        var choix = rig.GetComponent<ChoixDeplacement>();

        Titre("Déplacement");
        Verifier(choix.ChoixActuel == 0 && marche.enabled && !tp.enabled && gauche.smoothMotionEnabled, $"Par défaut : marche au joystick (marche {marche.enabled}, téléportation {tp.enabled}, joystick gauche {gauche.smoothMotionEnabled})");

        Titre("Menu pause");
        var menu = MenuPause.Instance;
        menu.Ouvrir();
        yield return 0.2f;
        var panneau = rig.GetComponentsInChildren<Canvas>(true).FirstOrDefault(c => c.name == "PanneauMenuPause");
        Verifier(MenuPause.EstOuvert && Time.timeScale == 0f && panneau != null && panneau.gameObject.activeInHierarchy, $"Ouvert : jeu en pause (timeScale {Time.timeScale}), panneau affiché");
        Verifier(!marche.enabled && !tp.enabled, "Pendant la pause : aucun déplacement");
        var lignes = Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).OfType<IOptionMenu>().OrderBy(o => o.Ordre).ToArray();
        Info("Lignes : " + string.Join(", ", lignes.Select(o => $"{o.Titre} [{string.Join("/", o.Choix)}] = {o.Choix[o.ChoixActuel]}")));
        int boutons = panneau != null ? panneau.GetComponentsInChildren<UnityEngine.UI.Button>(true).Length : 0;
        Verifier(boutons == lignes.Sum(o => o.Choix.Length) + 2, $"Boutons : {boutons} (choix + Reprendre + Recommencer)");
        var cam = rig.Camera;
        Capture(cam, "menu_pause.png", cam.transform.position, cam.transform.rotation);

        choix.Choisir(1);
        menu.Fermer();
        yield return 0.2f;
        Verifier(Time.timeScale == 1f && !marche.enabled && tp.enabled && !gauche.smoothMotionEnabled, $"Téléportation choisie puis menu fermé : téléportation {tp.enabled}, marche {marche.enabled}, temps {Time.timeScale}");
        choix.Choisir(0);
        yield return 0.2f;
        Verifier(marche.enabled && !tp.enabled, "Retour à la marche");

        // ---------- Nage fluide ----------
        var fluide = rig.GetComponent<NageFluide>();
        var volume = Object.FindAnyObjectByType<WaterVolume>();
        if (fluide != null && volume != null)
        {
            Titre("Nage fluide");
            var tourner = rig.GetComponentInChildren<UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning.SnapTurnProvider>(true);
            var cc = rig.GetComponent<CharacterController>();
            var coque = GameObject.Find("StylShip_Body").GetComponent<Renderer>().bounds;
            Vector3 depart = rig.transform.position;
            float Hauteur() => cam.transform.position.y - volume.GetWaterLevel(cam.transform.position); // > 0 : yeux hors de l'eau
            IEnumerator Attendre(float s) { for (float t0 = Time.time; Time.time - t0 < s;) yield return 0f; }
            var champVitesse = typeof(NageFluide).GetField("vitesse", BindingFlags.NonPublic | BindingFlags.Instance);

            choix.Choisir(1);
            PlacerDansLEau(rig, cam, volume, coque);
            yield return Attendre(0.5f);
            Verifier(fluide.EnTrainDeNager && !marche.enabled && !tp.enabled && (tourner == null || !tourner.enabled),
                $"Dans l'eau : NageFluide a les joysticks (marche {marche.enabled}, téléportation {tp.enabled}, crans XR {tourner?.enabled})");
            // Le corps ne touche pas les poissons.
            var unPoisson = Object.FindAnyObjectByType<GenerateurPoissons>().PoissonsActifs.FirstOrDefault(p => p != null && p.GetComponentInChildren<Collider>() != null);
            if (unPoisson != null && cc != null)
                Verifier(Physics.GetIgnoreCollision(cc, unPoisson.GetComponentInChildren<Collider>()), "Le corps du joueur ne heurte pas les poissons");

            // Saut depuis 2,5 m : plongeon avec l'élan, puis remontée par la flottaison.
            rig.transform.position += Vector3.up * 2.6f;
            yield return 0f;
            float plusBas = float.PositiveInfinity;
            for (float t0 = Time.time; Time.time - t0 < 3f;) { plusBas = Mathf.Min(plusBas, Hauteur()); yield return 0f; }
            for (float t0 = Time.time; Time.time - t0 < 12f && Hauteur() < 0f;) yield return 0f;
            Verifier(plusBas < -1f && Hauteur() > -0.05f, $"Saut : la tête plonge à {-plusBas:F1} m, puis remonte (yeux à {Hauteur():F2} m)");

            // Immobile : on flotte, presque sans bouger.
            yield return Attendre(4f);
            Vector3 posRef = rig.transform.position;
            float yMin = float.PositiveInfinity, yMax = float.NegativeInfinity;
            for (float t0 = Time.time; Time.time - t0 < 3f;) { yMin = Mathf.Min(yMin, Hauteur()); yMax = Mathf.Max(yMax, Hauteur()); yield return 0f; }
            Vector3 derive = rig.transform.position - posRef; derive.y = 0f;
            Verifier(yMin > -0.02f && derive.magnitude < 0.3f, $"Immobile : yeux entre {yMin:F2} et {yMax:F2} m au-dessus de l'eau, dérive {derive.magnitude * 100f:F0} cm en 3 s");

            // Mains : un geste lent ne fait presque rien (l'eau n'est pas solide).
            var mainsV = rig.GetComponentsInChildren<MainVirtuelle>(true);
            // Sans casque, XRI désactive les manettes : on les rallume pour tester la prise d'objets et le propulseur.
            foreach (var m in mainsV)
                for (var t = m.transform; t != null && t != rig.transform; t = t.parent)
                    if (!t.gameObject.activeSelf) { Info($"Manette rallumée pour le test : {t.name}"); t.gameObject.SetActive(true); }
            Vector3 cap = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
            Vector3 droite = Vector3.Cross(Vector3.up, cap);
            void PlacerMains(float avance, float bas, float ecart, Vector3 paume)
            {
                foreach (var m in mainsV)
                {
                    float cote = m.cote == MainVirtuelle.Cote.Gauche ? -1f : 1f;
                    m.transform.position = cam.transform.position + cap * avance + droite * (ecart * cote) + Vector3.down * bas;
                    OrienterPaume(m, paume);
                }
            }
            posRef = rig.transform.position;
            for (float t0 = Time.time, t = 0f; t < 2f; t = Time.time - t0) { PlacerMains(Mathf.Lerp(0.55f, 0.15f, t / 2f), 0.35f, 0.2f, -cap); yield return 0f; }
            PlacerMains(0.1f, 0.5f, 0.25f, Vector3.down); // bras au repos le long du corps
            float lent = Vector3.Dot(rig.transform.position - posRef, cap);
            Verifier(Mathf.Abs(lent) < 0.15f, $"Geste lent (20 cm/s) : {lent * 100f:F0} cm seulement");

            // Brasses rapides : on avance, et on continue sur l'élan après le geste.
            yield return Attendre(2f);
            posRef = rig.transform.position;
            var jetBrasse = rig.GetComponentInChildren<PropulseurPoignet>(true);
            float jetPendantBrasses = 0f;
            for (int b = 0; b < 3; b++)
                for (float t0 = Time.time, t = 0f; t < 1.3f; t = Time.time - t0)
                {
                    bool tirer = t < 0.3f;
                    float avance = tirer ? Mathf.Lerp(0.6f, 0.05f, t / 0.3f) : Mathf.Lerp(0.05f, 0.6f, (t - 0.3f) / 1f);
                    PlacerMains(avance, 0.3f, 0.2f, tirer ? -cap : Vector3.down); // retour : main de profil
                    if (jetBrasse != null) jetPendantBrasses = Mathf.Max(jetPendantBrasses, jetBrasse.Puissance);
                    yield return 0f;
                }
            Verifier(jetPendantBrasses < 0.01f, $"Les brasses ne déclenchent pas le propulseur (puissance max {jetPendantBrasses:F2})");
            PlacerMains(0.1f, 0.5f, 0.25f, Vector3.down);
            float brasse = Vector3.Dot(rig.transform.position - posRef, cap);
            Vector3 finBrasse = rig.transform.position;
            float vitesseFin = Vector3.Dot(fluide.Vitesse, cap);
            yield return Attendre(1.5f);
            float glisse = Vector3.Dot(rig.transform.position - finBrasse, cap);
            Verifier(brasse > 2f && glisse > 0.3f, $"3 brasses : {brasse:F2} m, puis glisse encore {glisse:F2} m en 1,5 s sur l'élan (vitesse {vitesseFin:F2} m/s)");
            Verifier(Hauteur() > -0.3f, $"Pendant la nage, on reste en surface (yeux à {Hauteur():F2} m)");

            // Même brasses avec le crochet dans la main droite : on nage presque aussi bien.
            var crochet = Object.FindAnyObjectByType<CrochetMain>();
            var mainDroite = mainsV.FirstOrDefault(m => m.cote == MainVirtuelle.Cote.Droite);
            var prise = crochet != null ? crochet.GetComponent<XRGrabInteractable>() : null;
            if (prise != null && mainDroite != null && mainDroite.Interacteur != null)
            {
                // Le crochet est apporté près de la main avant la prise (sinon il traverse la scène).
                crochet.transform.position = mainDroite.transform.position;
                prise.interactionManager.SelectEnter(mainDroite.Interacteur, (IXRSelectInteractable)prise);
                yield return Attendre(2f);
                bool tenu = mainDroite.Interacteur.hasSelection;
                posRef = rig.transform.position;
                for (int b = 0; b < 3; b++)
                    for (float t0 = Time.time, t = 0f; t < 1.3f; t = Time.time - t0)
                    {
                        bool tirer = t < 0.3f;
                        float avance = tirer ? Mathf.Lerp(0.6f, 0.05f, t / 0.3f) : Mathf.Lerp(0.05f, 0.6f, (t - 0.3f) / 1f);
                        PlacerMains(avance, 0.3f, 0.2f, tirer ? -cap : Vector3.down);
                        yield return 0f;
                    }
                PlacerMains(0.1f, 0.5f, 0.25f, Vector3.down);
                float avecCrochet = Vector3.Dot(rig.transform.position - posRef, cap);
                Verifier(tenu && avecCrochet > 1.5f, $"3 brasses avec le crochet en main droite (tenu : {tenu}) : {avecCrochet:F2} m (sans : {brasse:F2} m)");
                if (mainDroite.Interacteur.hasSelection)
                    prise.interactionManager.SelectExit(mainDroite.Interacteur, (IXRSelectInteractable)prise);
            }
            else Info("Crochet (CrochetMain) introuvable : brasses avec un objet non testées");

            // Propulseur de poignet : bouton X gardé = jet dans la direction pointée par la main gauche (3,85 m/s).
            var jet = rig.GetComponentInChildren<PropulseurPoignet>(true);
            if (jet != null)
            {
                yield return Attendre(2f);
                // Regarder vers le large (loin de la coque) pour avoir de la place.
                float angleLarge = Vector3.SignedAngle(Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up), Vector3.left, Vector3.up);
                rig.transform.RotateAround(cam.transform.position, Vector3.up, angleLarge);
                Vector3 large = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
                Vector3 avantJet = rig.transform.position;
                float vitesseJet = 0f;
                jet.directionSimulee = large;
                for (float t0 = Time.time; Time.time - t0 < 2f;) { vitesseJet = Mathf.Max(vitesseJet, Vector3.Dot(fluide.Vitesse, large)); yield return 0f; }
                jet.directionSimulee = Vector3.zero;
                float distanceJet = Vector3.Dot(rig.transform.position - avantJet, large);
                var bullesJet = jet.bulles;
                int nbBulles = bullesJet != null ? bullesJet.particleCount : 0;
                Verifier(vitesseJet >= 0.9f * jet.vitesseMax && vitesseJet > marche.moveSpeed && jet.Puissance > 0.9f,
                    $"Propulseur : {vitesseJet:F1} m/s (marche {marche.moveSpeed:F1} m/s), {distanceJet:F1} m en 2 s, puissance {jet.Puissance:F2}");
                Verifier(nbBulles > 0 && jet.son != null && jet.son.isPlaying && jet.son.clip != null,
                    $"Propulseur : {nbBulles} bulles, son {(jet.son != null && jet.son.isPlaying ? "joué" : "absent")}");
                Verifier(jet.visuel != null && jet.visuel.parent != null && jet.visuel.parent.name.EndsWith("Wrist"),
                    $"Propulseur fixé sur « {jet.visuel?.parent?.name} »");
                yield return Attendre(1f);
                Verifier(jet.Puissance < 0.01f && Vector3.Dot(fluide.Vitesse, large) < vitesseJet * 0.6f,
                    $"Bouton relâché : jet coupé, on glisse sur l'élan ({Vector3.Dot(fluide.Vitesse, large):F1} m/s après 1 s)");
            }
            else Echec("PropulseurPoignet absent du XR Origin");

            // En profondeur, le corps est presque neutre : il ne remonte pas tout seul à la surface.
            {
                // Jusqu'à 8 m, en gardant 2 m au-dessus du fond.
                float descente = 8f;
                if (Physics.Raycast(cam.transform.position, Vector3.down, out RaycastHit fond, 50f, ~(1 << 2), QueryTriggerInteraction.Ignore))
                    descente = Mathf.Min(descente, fond.distance - 2f);
                rig.transform.position += Vector3.down * Mathf.Max(0f, descente);
                yield return 0f;
                champVitesse.SetValue(fluide, Vector3.zero);
                float hauteurDepart = Hauteur();
                yield return Attendre(3f);
                float monte = Hauteur() - hauteurDepart;
                Verifier(monte < 0.8f, $"À {-hauteurDepart:F1} m sous la surface : remonte de {monte * 100f:F0} cm en 3 s (presque neutre)");
            }

            // Joystick droit vers le bas pendant 1 s : le corps s'incline vers le fond.
            fluide.joystickDroitSimule = new Vector2(0f, -1f);
            yield return Attendre(1f);
            fluide.joystickDroitSimule = Vector2.zero;
            yield return 0.1f;
            float inclinaison = fluide.Inclinaison;
            float regard = Vector3.Angle(cam.transform.forward, Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up));
            Verifier(inclinaison > 30f && regard > 30f, $"Joystick droit vers le bas : corps incliné de {inclinaison:F0}°, le regard pointe {regard:F0}° vers le fond sans bouger la tête");

            // Le fond est solide : élan vers le bas jusqu'au sable.
            float teteMin = float.PositiveInfinity;
            for (float t0 = Time.time; Time.time - t0 < 15f;)
            {
                champVitesse.SetValue(fluide, Vector3.down * 4f);
                teteMin = Mathf.Min(teteMin, cam.transform.position.y);
                yield return 0f;
            }
            bool solTrouve = Physics.Raycast(cam.transform.position + Vector3.up * 0.1f, Vector3.down, out RaycastHit sol, 50f, ~(1 << 2), QueryTriggerInteraction.Ignore);
            Verifier(solTrouve && teteMin > sol.point.y && cam.transform.position.y - sol.point.y < 1.5f,
                $"Fond solide : arrêté à {(solTrouve ? cam.transform.position.y - sol.point.y : -1f):F2} m au-dessus de « {(solTrouve ? sol.collider.name : "rien")} », à {-Hauteur():F1} m sous la surface");

            // Échelle : aura, puis la prendre redresse le corps et remonte sur le pont.
            var echelle = Object.FindAnyObjectByType<RetourParEchelle>();
            var aura = echelle != null ? echelle.GetComponent<Surbrillance>() : null;
            Verifier(aura != null && aura.materiauAura != null && aura.cibles.Length > 0, $"Échelle : aura bleue sur {aura?.cibles.Length ?? 0} pièces");
            if (echelle != null)
            {
                choix.Choisir(0);
                fluide.SortirDeLEau();
                typeof(RetourParEchelle).GetMethod("PlacerSurLePont", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(echelle, null);
                yield return Attendre(1f);
                Verifier(!fluide.EnTrainDeNager && fluide.Inclinaison < 1f && Hauteur() > 1f && marche.enabled,
                    $"Échelle : sur le pont, debout (inclinaison {fluide.Inclinaison:F1}°, tête à {Hauteur():F1} m), marche {marche.enabled}");
            }
            if (cc != null) cc.enabled = false;
            rig.transform.position = depart;
            if (cc != null) cc.enabled = true;
            yield return 0.5f;
        }
        else Echec("NageFluide absente du XR Origin");

        Titre("Poissons");
        var bancsP = Object.FindAnyObjectByType<BancsDePoissons>();
        var genP = Object.FindAnyObjectByType<GenerateurPoissons>();
        if (bancsP != null && genP != null)
        {
            var b = genP.Zone.Boite;
            int especesDiff = genP.PoissonsActifs.Where(p => p != null).Select(p => p.Espece).Distinct().Count();
            Verifier(bancsP.NombreBancs == bancsP.nombreBancs && bancsP.PoissonsDansLesBancs >= bancsP.nombreBancs * bancsP.poissonsParBanc - 2,
                $"Bancs : {bancsP.NombreBancs} bancs, {bancsP.PoissonsDansLesBancs} poissons dedans");
            Verifier(genP.PoissonsActifs.Count > especesDiff, $"Poissons : {genP.PoissonsActifs.Count} dans l'eau pour {especesDiff} espèces (plusieurs copies), zone {b.size.x:F0} × {b.size.z:F0} m");
            // Gros poissons : pas d'hameçon.
            var mordeurs = genP.PoissonsActifs.Where(p => p != null).Select(p => p.GetComponent<PoissonMordeur>()).Where(m => m != null).ToList();
            var gros = mordeurs.Where(m => m.TropGrosPourHamecon).Select(m => m.GetComponent<Poisson>()).ToList();
            bool grosOk = gros.All(p => p.Poids > PoissonMordeur.PoidsMaxHamecon || p.GetComponent<PoissonMordeur>().LongueurHitbox() > PoissonMordeur.LongueurMaxHamecon);
            Verifier(grosOk && gros.Count < mordeurs.Count, $"Hameçon : {gros.Count} gros poissons sur {mordeurs.Count} l'ignorent ({string.Join(", ", gros.Select(p => $"{p.Espece.nomAffiche} {p.Poids:F0} kg {p.GetComponent<PoissonMordeur>().LongueurHitbox():F1} m").Distinct().Take(6))})");
            Verifier(gros.All(p => p.GetComponent<PoissonMordeur>().AppatCible == null), "Aucun gros poisson ne vise l'appât");

            // Pêcher un poisson d'un banc : un autre apparaît ailleurs.
            var pris = genP.PoissonsActifs.FirstOrDefault(p => p != null && p.Espece.enBanc);
            int avantPeche = bancsP.PoissonsDansLesBancs;
            if (pris != null) pris.Retirer();
            for (float t0 = Time.time; Time.time - t0 < 4f;) yield return 0f;
            Verifier(bancsP.PoissonsDansLesBancs >= avantPeche, $"Poisson de banc pêché : remplacé ({avantPeche} → {bancsP.PoissonsDansLesBancs})");
        }
        else Echec("BancsDePoissons ou GenerateurPoissons introuvable");

        Titre("Vagues");
        var vagues = Object.FindAnyObjectByType<PresetVagues>();
        var eau = Object.FindAnyObjectByType<WaterWaves>();
        var rendu = eau.GetComponent<Renderer>();
        var horizon = GameObject.Find("EauHorizonJour")?.GetComponent<Renderer>();
        Verifier(vagues.ChoixActuel == 0 && Mathf.Abs(eau.HeightMultiplier - 0.5f) < 0.01f && !rendu.sharedMaterial.name.Contains("EauMaritimeTest"), $"Par défaut Issa : vagues {eau.HeightMultiplier}, matériau {rendu.sharedMaterial.name}");
        Capture(cam, "vagues_issa.png", cam.transform.position + Vector3.up * 2f, Quaternion.Euler(25f, cam.transform.eulerAngles.y - 90f, 0f));
        vagues.Choisir(1);
        yield return 0.2f;
        Verifier(Mathf.Abs(eau.HeightMultiplier - 0.035f) < 0.001f && rendu.sharedMaterial.name.Contains("EauMaritimeTest"), $"Aaron : vagues {eau.HeightMultiplier}, matériau {rendu.sharedMaterial.name}");
        if (horizon != null) Verifier(Mathf.Abs(horizon.material.GetFloat("_WaveHeightMultiplier") - 0.035f) < 0.001f, "Aaron : l'horizon suit l'eau proche");
        Capture(cam, "vagues_aaron.png", cam.transform.position + Vector3.up * 2f, Quaternion.Euler(25f, cam.transform.eulerAngles.y - 90f, 0f));
        vagues.Choisir(0);
        yield return 0.2f;
        Verifier(Mathf.Abs(eau.HeightMultiplier - 0.5f) < 0.01f && Mathf.Abs(rendu.material.GetFloat("_WaveHeightMultiplier") - 0.5f) < 0.01f, "Retour à Issa");

        Titre("Ciel");
        var ciel = Object.FindAnyObjectByType<PresetCiel>();
        Verifier(ciel.ChoixActuel == 1 && RenderSettings.skybox == ciel.cielAaron && !ciel.decorAyoube.activeSelf && ciel.decorAaron.All(g => g.activeSelf), $"Par défaut Aaron : ciel {RenderSettings.skybox?.name}, îles d'Aaron visibles, décor d'Ayoube caché");
        Capture(cam, "ciel_aaron.png", cam.transform.position, Quaternion.Euler(-5f, cam.transform.eulerAngles.y - 90f, 0f));
        ciel.Choisir(0);
        yield return 0.2f;
        Verifier(RenderSettings.skybox == ciel.cielAyoube && ciel.decorAyoube.activeSelf && ciel.decorAaron.All(g => !g.activeSelf), $"Ayoube : ciel {RenderSettings.skybox?.name}, décor d'Ayoube visible");
        Capture(cam, "ciel_ayoube.png", cam.transform.position, Quaternion.Euler(-5f, cam.transform.eulerAngles.y - 90f, 0f));
        ciel.Choisir(1);

        Titre("Caisse-casier");
        var caisse = Object.FindAnyObjectByType<CaisseCasier>();
        var zone = caisse.GetComponent<BoxCollider>();
        var gen = Object.FindAnyObjectByType<GenerateurPoissons>();
        int avant = CarnetPeche.Instance != null ? CarnetPeche.Instance.NombreTotal : -1;
        for (int i = 0; i < 4; i++)
        {
            var p = gen.FaireApparaitre();
            if (p == null) { Echec("Le générateur n'a pas fait apparaître de poisson"); break; }
            var tailleOriginale = p.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((a, b2) => { a.Encapsulate(b2); return a; }).size;
            Info($"Poisson déposé : {p.NomAffiche} ({p.Valeur} $), taille réelle {tailleOriginale}");
            p.Attraper(null);
            p.transform.position = zone.bounds.center;
            yield return 0.8f;
        }
        Transform contenu = caisse.transform.Find("Contenu");
        int copies = contenu != null ? contenu.childCount : 0;
        Verifier(caisse.Nombre == 4 && copies == 4, $"4 poissons rangés : {caisse.Nombre} comptés, {copies} visibles dans la caisse, valeur {caisse.Valeur} $");
        if (CarnetPeche.Instance != null) Verifier(CarnetPeche.Instance.NombreTotal == avant + 4, $"Carnet de pêche : {avant} → {CarnetPeche.Instance.NombreTotal}");
        bool dedans = contenu != null && contenu.Cast<Transform>().All(c =>
        {
            var r = c.GetComponentInChildren<Renderer>();
            Vector3 local = zone.transform.InverseTransformPoint(r.bounds.center);
            return new Bounds(zone.center, zone.size * 1.1f).Contains(local);
        });
        Verifier(dedans, "Les copies sont à l'intérieur de la caisse");
        Info($"Intérieur de la caisse (monde) : {zone.bounds.size}");
        if (contenu != null)
            foreach (Transform c in contenu)
            {
                var bc = c.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((a, b2) => { a.Encapsulate(b2); return a; });
                Info($"Copie « {c.name} » : taille {bc.size}, bas {bc.min.y - zone.bounds.min.y:F2} m au-dessus du fond, échelle {c.localScale.x:F2}");
            }
        Vector3 vue = zone.bounds.center + Vector3.up * 1.4f - rig.transform.right * 0.8f;
        Capture(cam, "caisse_casier.png", vue, Quaternion.LookRotation(zone.bounds.center - vue));
        Vector3 dessus = zone.bounds.center + Vector3.up * 0.9f;
        Capture(cam, "caisse_casier_dessus.png", dessus, Quaternion.LookRotation(Vector3.down, zone.transform.forward));

        Titre("Canne");
        var canne = Object.FindAnyObjectByType<CanneAPeche>();
        var grab = canne.GetComponent<XRGrabInteractable>();
        var manager = Object.FindAnyObjectByType<XRInteractionManager>();
        foreach (var modalite in Object.FindObjectsByType<UnityEngine.XR.Interaction.Toolkit.Inputs.XRInputModalityManager>(FindObjectsSortMode.None))
        {
            modalite.enabled = false;
            if (modalite.leftController != null) modalite.leftController.SetActive(true);
            if (modalite.rightController != null) modalite.rightController.SetActive(true);
        }
        yield return 0.2f;
        var main = Object.FindObjectsByType<MainVirtuelle>(FindObjectsSortMode.None).First(m => m.cote == MainVirtuelle.Cote.Droite);
        IXRSelectInteractor interactor = main.transform.parent.GetComponentInChildren<NearFarInteractor>();
        float distance = Vector3.Distance(canne.transform.position, main.transform.position);
        manager.SelectEnter(interactor, grab); // la canne saute du râtelier à la main
        yield return 1.5f;
        Verifier(grab.isSelected && !canne.LigneALEau, $"Ramassage (saut de {distance:F1} m jusqu'à la main) : pas de lancer déclenché, ligne prête");

        // Lancer retombé sur le pont : la canne ne doit pas rester bloquée « lancée ».
        var champEtat = typeof(CanneAPeche).GetField("etat", BindingFlags.NonPublic | BindingFlags.Instance);
        champEtat.SetValue(canne, Enum.Parse(champEtat.FieldType, "Lance"));
        canne.flotteur.position = canne.bout.position + Vector3.down * 0.3f;
        canne.flotteur.linearVelocity = Vector3.zero;
        yield return 1.5f;
        string etat = champEtat.GetValue(canne).ToString();
        Verifier(etat != "Lance", $"Lancer retombé hors de l'eau : la canne passe à « {etat} » (on peut relancer ou mouliner)");
        manager.SelectExit(interactor, grab);
        yield return 0.5f;
    }

    // Tourne la main pour que sa paume (−Y du repère PriseMain) regarde « normale ».
    static void OrienterPaume(MainVirtuelle m, Vector3 normale)
    {
        var prise = m.modele != null ? m.modele.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "PriseMain") : null;
        if (prise == null) return;
        m.transform.rotation = Quaternion.FromToRotation(-prise.up, normale) * m.transform.rotation;
    }

    static void PlacerDansLEau(XROrigin rig, Camera cam, WaterVolume volume, Bounds coque)
    {
        var cc = rig.GetComponent<CharacterController>();
        float tete = cam.transform.position.y - rig.transform.position.y;
        float surface = volume.GetWaterLevel(new Vector3(coque.min.x - 3f, 0f, coque.center.z));
        if (cc != null) cc.enabled = false;
        rig.transform.position = new Vector3(coque.min.x - 3f, surface - tete - 0.05f, coque.center.z);
        if (cc != null) cc.enabled = true;
    }

    static void Capture(Camera modele, string fichier, Vector3 position, Quaternion rotation)
    {
        var go = new GameObject("__CaptureTest");
        try
        {
            var cam = go.AddComponent<Camera>();
            cam.CopyFrom(modele);
            cam.stereoTargetEye = StereoTargetEyeMask.None;
            var source = modele.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            var copie = UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam);
            if (source != null)
            {
                copie.requiresDepthOption = source.requiresDepthOption;
                copie.requiresColorOption = source.requiresColorOption;
            }
            cam.fieldOfView = 80f;
            go.transform.SetPositionAndRotation(position, rotation);
            var rt = RenderTexture.GetTemporary(1280, 720, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();
            var avant = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = avant;
            File.WriteAllBytes(Path.Combine(sortie, fichier), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            cam.targetTexture = null;
            RenderTexture.ReleaseTemporary(rt);
            Info("Capture : " + fichier);
        }
        catch (Exception e) { Info($"Capture {fichier} impossible : {e.Message}"); }
        finally { Object.DestroyImmediate(go); }
    }
}
