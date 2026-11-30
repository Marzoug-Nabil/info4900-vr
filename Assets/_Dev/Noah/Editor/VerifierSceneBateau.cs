using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using NaughtyWaterBuoyancy;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using Object = UnityEngine.Object;

/// <summary>
/// Vérifie la scène 01_Bateau sans la modifier (rien n'est enregistré).
/// - Menu Outils → Noah → Vérifier la scène 01_Bateau
/// - Ligne de commande (Unity fermé, ou sur une copie du projet) :
///   Unity -batchmode -projectPath . -executeMethod VerifierSceneBateau.LancerCLI -verifSortie /chemin/dossier
/// Étapes : contrôles en mode édition, puis mode Play (téléportation, poissons, canne dans l'eau, prises, sons),
/// captures d'écran et rapport texte dans le dossier de sortie.
/// </summary>
[InitializeOnLoad]
public static class VerifierSceneBateau
{
    const string SceneBateau = "Assets/_Projet/Scenes/01_Bateau.unity";
    const string SceneDemo = "Assets/_Dev/Noah/Noah_Test.unity";
    static string CheminScene = SceneBateau;
    const string CleActif = "VerifBateau.Actif";
    const string CleCLI = "VerifBateau.CLI";
    const string CleSortie = "VerifBateau.Sortie";
    const int CoucheTeleport = 31; // couche d'interaction « Teleport » de XRI

    static string sortie;
    static IEnumerator routine;
    static float attenteJusqua;
    static int attenteFrame;
    static int erreurs, avertissements;
    static readonly List<string> messagesConsole = new List<string>();

    // ---------- Lancement ----------

    [MenuItem("Outils/Noah/Vérifier la scène 01_Bateau")]
    static void Menu() { CheminScene = SceneBateau; Demarrer(false, Path.GetFullPath("Logs/VerificationBateau")); }

    [MenuItem("Outils/Noah/Vérifier la scène démo (Noah_Test)")]
    static void MenuDemo() { CheminScene = SceneDemo; Demarrer(false, Path.GetFullPath("Logs/VerificationDemo")); }

    /// Arguments : -verifSortie dossier, -verifScene chemin de la scène (défaut : 01_Bateau),
    /// -verifTeleportation : choisit la téléportation dans le menu pause (scène démo) pour tester les zones.
    public static void LancerCLI()
    {
        string dossier = Path.GetFullPath("Logs/VerificationBateau");
        string[] args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, "-verifSortie");
        if (i >= 0 && i + 1 < args.Length) dossier = args[i + 1];
        int j = Array.IndexOf(args, "-verifScene");
        CheminScene = j >= 0 && j + 1 < args.Length ? args[j + 1] : SceneBateau;
        if (Array.IndexOf(args, "-verifTeleportation") >= 0) PlayerPrefs.SetInt("Options.Deplacement", 1);
        else PlayerPrefs.DeleteKey("Options.Deplacement");
        Demarrer(true, dossier);
    }

    static void Demarrer(bool cli, string dossier)
    {
        Directory.CreateDirectory(dossier);
        sortie = dossier;
        File.WriteAllText(Rapport, $"Vérification de {CheminScene} — {DateTime.Now}\n");
        SessionState.SetBool(CleCLI, cli);
        SessionState.SetString(CleSortie, dossier);

        try
        {
            EditorSceneManager.OpenScene(CheminScene, OpenSceneMode.Single);
            ControlesStatiques();
        }
        catch (Exception e)
        {
            Echec("Contrôles statiques interrompus : " + e);
            Terminer();
            return;
        }

        SessionState.SetBool(CleActif, true);
        EditorApplication.isPlaying = true; // la suite reprend après le rechargement des scripts
    }

    // Reprise après le rechargement du domaine à l'entrée en mode Play.
    static VerifierSceneBateau()
    {
        if (!SessionState.GetBool(CleActif, false)) return;
        sortie = SessionState.GetString(CleSortie, Path.GetFullPath("Logs/VerificationBateau"));
        EditorApplication.playModeStateChanged += etat =>
        {
            if (etat == PlayModeStateChange.EnteredPlayMode) DemarrerRoutine();
        };
        if (EditorApplication.isPlaying) DemarrerRoutine();
    }

    static void DemarrerRoutine()
    {
        if (routine != null) return;
        Application.logMessageReceived += Console;
        routine = ControlesDynamiques();
        EditorApplication.update += Avancer;
    }

    static void Avancer()
    {
        if (!EditorApplication.isPlaying) return;
        if (Time.realtimeSinceStartup < attenteJusqua || Time.frameCount < attenteFrame) return;
        bool encore;
        try
        {
            encore = routine.MoveNext();
            if (encore)
            {
                if (routine.Current is float s) attenteJusqua = Time.realtimeSinceStartup + s;
                else attenteFrame = Time.frameCount + (routine.Current is int n ? n : 1);
            }
        }
        catch (Exception e)
        {
            Echec("Contrôles en mode Play interrompus : " + e);
            encore = false;
        }
        if (!encore) Terminer();
    }

    static void Terminer()
    {
        EditorApplication.update -= Avancer;
        Application.logMessageReceived -= Console;
        routine = null;
        SessionState.SetBool(CleActif, false);

        Titre("Console pendant le mode Play");
        Ligne($"{messagesConsole.Count} erreur(s)/exception(s) distincte(s)");
        foreach (var m in messagesConsole.Take(30)) Ligne("  " + m);
        Ligne($"\nBILAN : {erreurs} échec(s), {avertissements} avertissement(s).");
        Debug.Log($"[Vérif bateau] Rapport : {Rapport}");

        if (SessionState.GetBool(CleCLI, false)) EditorApplication.Exit(erreurs > 0 ? 2 : 0);
        else EditorApplication.isPlaying = false;
    }

    static void Console(string message, string pile, LogType type)
    {
        if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
        string m = message.Split('\n')[0];
        if (!messagesConsole.Contains(m)) messagesConsole.Add(m);
    }

    // ---------- Rapport ----------

    static string Rapport => Path.Combine(sortie, "rapport.txt");
    static void Ligne(string t) { File.AppendAllText(Rapport, t + "\n"); }
    static void Titre(string t) => Ligne($"\n=== {t} ===");
    static void Ok(string t) => Ligne("  [OK]    " + t);
    static void Info(string t) => Ligne("  [INFO]  " + t);
    static void Avert(string t) { avertissements++; Ligne("  [AVERT] " + t); }
    static void Echec(string t) { erreurs++; Ligne("  [ÉCHEC] " + t); }
    static void Verifier(bool ok, string t) { if (ok) Ok(t); else Echec(t); }
    static string V(Vector3 v) => $"({v.x:F2}, {v.y:F2}, {v.z:F2})";

    // =====================================================================
    // Contrôles en mode édition
    // =====================================================================

    static void ControlesStatiques()
    {
        Titre("Scène");
        var racines = EditorSceneManager.GetActiveScene().GetRootGameObjects();
        Info("Objets racines : " + string.Join(", ", racines.Select(r => r.name + (r.activeSelf ? "" : " (inactif)"))));
        foreach (var go in racines.SelectMany(r => r.GetComponentsInChildren<Transform>(true)))
        {
            foreach (var c in go.GetComponents<Component>())
                if (c == null) Echec($"Script manquant sur « {Chemin(go)} »");
            if (PrefabUtility.IsPrefabAssetMissing(go)) Echec($"Prefab manquant : « {Chemin(go)} »");
        }
        Info("Pipeline de rendu : " + (GraphicsSettings.currentRenderPipeline != null ? GraphicsSettings.currentRenderPipeline.name : "aucun (Built-in !)"));

        StatiqueBateau();
        StatiqueEau();
        StatiquePoissons();
        StatiqueAudio();
        StatiqueNoah();
    }

    static void StatiqueBateau()
    {
        Titre("1. Bateau et téléportation (statique)");
        var origine = Object.FindObjectsByType<XROrigin>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        Verifier(origine.Length == 1, $"Un seul XR Origin ({origine.Length})");
        var flottement = Object.FindAnyObjectByType<FlottementBateau>();
        Verifier(flottement != null, "FlottementBateau présent");
        if (flottement != null)
        {
            var so = new SerializedObject(flottement);
            Verifier(so.FindProperty("eau").objectReferenceValue != null, "FlottementBateau → eau assignée");
            Verifier(so.FindProperty("joueur").objectReferenceValue != null, "FlottementBateau → joueur assigné");
        }

        var provider = Object.FindAnyObjectByType<TeleportationProvider>(FindObjectsInactive.Include);
        Verifier(provider != null && provider.enabled && provider.gameObject.activeInHierarchy, "TeleportationProvider actif");
        var rayon = RayonTeleport();
        Verifier(rayon != null, "Interactor de téléportation trouvé" + (rayon != null ? $" : « {Chemin(rayon.transform)} »" : ""));
        if (rayon != null)
            Info($"Rayon : type {rayon.lineType}, vitesse {rayon.velocity}, gravité {rayon.acceleration}, masque {rayon.raycastMask.value}, couches d'interaction {rayon.interactionLayers.value}");

        foreach (var zone in Object.FindObjectsByType<TeleportationArea>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            bool active = zone.enabled && zone.gameObject.activeInHierarchy;
            if (!active) { Info($"Zone « {zone.name} » désactivée"); continue; }
            Verifier(zone.colliders.Count > 0 && zone.colliders.All(c => c != null && c.enabled), $"Zone « {zone.name} » : colliders ({zone.colliders.Count})");
            Verifier(zone.teleportationProvider == provider || zone.teleportationProvider == null, $"Zone « {zone.name} » : provider");
            if (rayon != null)
            {
                Verifier((zone.interactionLayers.value & rayon.interactionLayers.value) != 0, $"Zone « {zone.name} » : couche d'interaction compatible avec le rayon");
                foreach (var c in zone.colliders.Where(c => c != null))
                    Verifier((rayon.raycastMask.value & (1 << c.gameObject.layer)) != 0, $"Zone « {zone.name} » : couche physique « {LayerMask.LayerToName(c.gameObject.layer)} » visée par le rayon");
            }
            float angle = Vector3.Angle(zone.transform.up, Vector3.up);
            Verifier(!zone.filterSelectionByHitNormal || angle < zone.upNormalToleranceDegrees, $"Zone « {zone.name} » : inclinaison {angle:F1}° (tolérance {zone.upNormalToleranceDegrees}°)");
            foreach (var c in zone.colliders.OfType<BoxCollider>())
                Info($"Zone « {zone.name} » : centre {V(c.bounds.center)}, taille {V(Vector3.Scale(c.size, c.transform.lossyScale))}");
        }
    }

    static void StatiqueEau()
    {
        Titre("2. Eau (statique)");
        var volumes = Object.FindObjectsByType<WaterVolume>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        Verifier(volumes.Length >= 1, $"WaterVolume présent ({volumes.Length})");
        foreach (var r in volumes.Select(v => v.gameObject).Concat(Racine("EauHorizonJour") is GameObject h ? new[] { h } : new GameObject[0]))
        {
            var mf = r.GetComponent<MeshFilter>();
            var rendu = r.GetComponent<MeshRenderer>();
            Verifier(r.activeInHierarchy, $"« {r.name} » actif");
            Verifier(mf != null && mf.sharedMesh != null, $"« {r.name} » : maillage ({(mf != null && mf.sharedMesh != null ? mf.sharedMesh.vertexCount + " sommets" : "aucun")})");
            Verifier(rendu != null && rendu.enabled, $"« {r.name} » : MeshRenderer actif");
            if (rendu == null) continue;
            foreach (var m in rendu.sharedMaterials) VerifierMateriau(m, r.name);
            Info($"« {r.name} » : position {V(r.transform.position)}, étendue {V(rendu.bounds.size)}, couche « {LayerMask.LayerToName(r.layer)} »");
        }
        // Le shader d'eau lit la profondeur et l'image opaque de la caméra : il faut les deux textures URP.
        var origineXR = Object.FindAnyObjectByType<XROrigin>(FindObjectsInactive.Include);
        if (origineXR != null && GraphicsSettings.currentRenderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset urp)
        {
            var donnees = origineXR.Camera.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            bool profondeur = donnees != null ? donnees.requiresDepthTexture : urp.supportsCameraDepthTexture;
            bool opaque = donnees != null ? donnees.requiresColorTexture : urp.supportsCameraOpaqueTexture;
            Verifier(profondeur && opaque, $"Caméra du joueur : Depth Texture {(profondeur ? "oui" : "NON")}, Opaque Texture {(opaque ? "oui" : "NON")} (nécessaires au shader d'eau, sinon la mer est blanche)");
        }
        bool tagDefini =UnityEditorInternal.InternalEditorUtility.tags.Contains(WaterVolume.TAG);
        if (!tagDefini) Avert($"Le tag « {WaterVolume.TAG} » n'existe pas dans Tags and Layers : FloatingObject (CompareTag) ne détectera pas l'eau et écrira une erreur");
        int flottants = Object.FindObjectsByType<FloatingObject>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
        Info($"FloatingObject dans la scène : {flottants}");
    }

    static void StatiquePoissons()
    {
        Titre("3. Poissons (statique)");
        var gen = Object.FindAnyObjectByType<GenerateurPoissons>(FindObjectsInactive.Include);
        Verifier(gen != null, "GenerateurPoissons présent");
        if (gen == null) return;
        var so = new SerializedObject(gen);
        var zone = so.FindProperty("zone").objectReferenceValue as ZoneNage;
        Verifier(zone != null, "Zone de nage assignée");
        var especes = so.FindProperty("especes");
        Verifier(especes.arraySize > 0, $"Espèces : {especes.arraySize}");
        for (int i = 0; i < especes.arraySize; i++)
        {
            var e = especes.GetArrayElementAtIndex(i).objectReferenceValue as EspecePoisson;
            if (e == null) { Echec($"Espèce {i} vide"); continue; }
            var p = e.prefab;
            if (p == null) { Echec($"« {e.name} » sans prefab"); continue; }
            var spo = new SerializedObject(p);
            bool auto = spo.FindProperty("ajusterHitboxAuto").boolValue;
            bool collider = p.GetComponentsInChildren<Collider>(true).Length > 0;
            Verifier(auto || collider, $"« {e.name} » : hitbox ({(collider ? "collider" : "")}{(auto ? " auto" : "")}), mordeur {(p.GetComponent<PoissonMordeur>() != null ? "oui" : "NON")}, appétit {e.appetit}, profondeur {e.profondeur}");
        }
        if (zone != null)
        {
            Info($"Zone de nage : centre {V(zone.Boite.center)}, taille {V(zone.taille)}, surface Y {zone.SurfaceY:F2}");
            Verifier(zone.Boite.min.y < zone.SurfaceY, "La zone est sous la surface");
        }
        int liaisons = Object.FindObjectsByType<LiaisonCannePoissons>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
        Verifier(liaisons > 0, $"LiaisonCannePoissons sur la canne ({liaisons})");
    }

    static void StatiqueAudio()
    {
        Titre("4. Audio (statique)");
        var amb = Object.FindAnyObjectByType<AmbianceSonore>(FindObjectsInactive.Include);
        Verifier(amb != null, "AmbianceSonore présent");
        if (amb != null)
            Verifier(amb.mer && amb.vent && amb.sousLeau && amb.bulles, $"Boucles assignées (mer {amb.mer?.name}, vent {amb.vent?.name}, sous l'eau {amb.sousLeau?.name}, bulles {amb.bulles?.name})");
        Verifier(Object.FindAnyObjectByType<SonsInteractions>(FindObjectsInactive.Include) != null, "SonsInteractions présent (sons prendre/lâcher)");
        var banque = Resources.Load<BanqueSons>("BanqueSons");
        Verifier(banque != null, "BanqueSons chargée depuis Resources");
        if (banque != null)
        {
            var vides = banque.sons.Where(s => s.clips == null || s.clips.Length == 0 || s.clips.Any(c => c == null)).Select(s => s.nom).ToArray();
            Verifier(vides.Length == 0, $"{banque.sons.Length} sons dans la banque" + (vides.Length > 0 ? ", clips manquants : " + string.Join(", ", vides) : ""));
        }
        var ecouteurs = Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        Verifier(ecouteurs.Length == 1, $"Un seul AudioListener actif ({ecouteurs.Length})");
    }

    static void StatiqueNoah()
    {
        Titre("5. Objets et mains de Noah (statique)");
        var cannes = Object.FindObjectsByType<CanneAPeche>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        var arcs = Object.FindObjectsByType<Arc>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        var fleches = Object.FindObjectsByType<Fleche>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        Verifier(cannes.Length >= 1, $"Canne(s) : {cannes.Length}");
        Verifier(arcs.Length >= 1, $"Arc(s) : {arcs.Length}");
        Verifier(fleches.Length >= 1, $"Flèche(s) : {fleches.Length}");
        foreach (var c in cannes)
            Verifier(c.baseTige && c.bout && c.flotteur && c.ligne && c.tige && c.zoneManivelle && c.axeManivelle, $"Canne « {Chemin(c.transform)} » : références");
        foreach (var g in cannes.Cast<Component>().Concat(arcs).Concat(fleches))
        {
            var grab = g.GetComponent<XRGrabInteractable>();
            Verifier(g.GetComponent<PoseMain>() != null, $"« {g.name} » : PoseMain");
            Verifier(grab.attachTransform != null, $"« {g.name} » : point de prise ({(grab.attachTransform ? grab.attachTransform.name : "aucun")}), mouvement {grab.movementType}");
        }

        var mains = Object.FindObjectsByType<MainVirtuelle>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        Verifier(mains.Length == 2 && mains.Any(m => m.cote == MainVirtuelle.Cote.Gauche) && mains.Any(m => m.cote == MainVirtuelle.Cote.Droite), $"Deux mains virtuelles ({mains.Length})");
        foreach (var m in mains)
        {
            Verifier(m.modele != null, $"{m.name} : modèle");
            if (m.modele == null) continue;
            int os = 0;
            foreach (var d in new[] { "ThumbMetacarpal", "ThumbProximal", "ThumbDistal", "IndexProximal", "IndexIntermediate", "IndexDistal", "MiddleProximal", "RingProximal", "LittleProximal", "Wrist", "Palm" })
                if (MainVirtuelle.TrouverOs(m.modele, m.cote, d) != null) os++;
            Verifier(os == 11, $"{m.name} : os trouvés {os}/11");
            foreach (var r in m.modele.GetComponentsInChildren<Renderer>(true))
                foreach (var mat in r.sharedMaterials) VerifierMateriau(mat, m.name);
            Info($"{m.name} : décalage poignet {V(m.decalagePosition)} m, rotation {V(m.decalageRotation)}°, parent « {m.transform.parent?.name} »");
            foreach (Transform frere in m.transform.parent)
                if (frere.name.Contains("Controller Visual") && frere.gameObject.activeSelf)
                    Avert($"{m.name} : le modèle de manette « {frere.name} » est encore visible");
        }
    }

    static void VerifierMateriau(Material m, string objet)
    {
        if (m == null) { Echec($"« {objet} » : matériau manquant (rose)"); return; }
        var s = m.shader;
        bool ok = s != null && s.isSupported && !ShaderUtil.ShaderHasError(s) && s.name != "Hidden/InternalErrorShader";
        bool urp = s != null && (s.name.StartsWith("Universal Render Pipeline") || s.name.StartsWith("Shader Graphs") || s.name.StartsWith("Custom") || !s.name.StartsWith("Standard"));
        Verifier(ok && urp, $"« {objet} » : matériau « {m.name} », shader « {s?.name} »");
    }

    // =====================================================================
    // Contrôles en mode Play
    // =====================================================================

    static IEnumerator ControlesDynamiques()
    {
        yield return 3f; // laisser démarrer la scène (poissons, sons, flottement)

        var origine = Object.FindAnyObjectByType<XROrigin>();
        var cam = origine != null ? origine.Camera : Camera.main;
        Titre("Joueur au démarrage");
        Info($"XR Origin {V(origine.transform.position)}, caméra {V(cam.transform.position)}");
        float decalageCamera = origine.CameraFloorOffsetObject.transform.localPosition.y;
        var hauteur = origine.GetComponent<HauteurCamera>();
        Info($"Camera Offset à {decalageCamera:F2} m (mode {origine.CurrentTrackingOriginMode}, sans casque)" + (hauteur != null ? $", HauteurCamera +{hauteur.hauteurEnPlus:F2} m" : ""));
        if (hauteur != null)
        {
            float attendu = (origine.CurrentTrackingOriginMode == UnityEngine.XR.TrackingOriginModeFlags.Floor ? 0f : origine.CameraYOffset) + hauteur.hauteurEnPlus;
            Verifier(Mathf.Abs(decalageCamera - attendu) < 0.01f, $"Caméra montée de {hauteur.hauteurEnPlus:F2} m (offset {decalageCamera:F2}, attendu {attendu:F2})");
        }
        var marche = origine.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement.ContinuousMoveProvider>().FirstOrDefault(m => m.isActiveAndEnabled);
        Info("Marche au joystick : " + (marche != null ? "activée" : "désactivée"));
        var gravite = origine.GetComponentInChildren<UnityEngine.XR.Interaction.Toolkit.Locomotion.Gravity.GravityProvider>();
        if (marche != null && gravite != null)
            Verifier(gravite.isActiveAndEnabled && gravite.isGrounded, $"Le joueur est posé sur le pont (gravité {(gravite.isActiveAndEnabled ? "active" : "inactive")}, au sol {gravite.isGrounded})");
        var cc = origine.GetComponent<CharacterController>();
        if (marche != null && cc != null)
        {
            // Petite marche simulée avec le CharacterController : le pont doit retenir le joueur.
            Vector3 avant = origine.transform.position;
            for (int i = 0; i < 20; i++) { cc.Move(Vector3.forward * 0.05f + Vector3.down * 0.05f); yield return 1; }
            Vector3 apres = origine.transform.position;
            Verifier(apres.z - avant.z > 0.5f && Mathf.Abs(apres.y - avant.y) < 0.2f, $"Marche simulée : {apres.z - avant.z:F2} m vers l'avant, hauteur {apres.y - avant.y:+0.00;-0.00} m");
            cc.enabled = false; origine.transform.position = avant; cc.enabled = true;
            yield return 2;
        }

        // ---------- Captures ----------
        Capture(cam, "01_vue_joueur_avant.png", cam.transform.position, Quaternion.Euler(10f, cam.transform.eulerAngles.y, 0f));

        // ---------- 1. Bateau ----------
        Titre("1. Bateau et téléportation (mode Play)");
        var bateau = Object.FindAnyObjectByType<FlottementBateau>().transform;
        var eauBateau = Object.FindAnyObjectByType<WaterVolume>();
        var coqueBateau = bateau.GetComponentsInChildren<Renderer>().First(r => r.name == "StylShip_Body");
        Info($"Pont à {origine.transform.position.y - eauBateau.transform.position.y:F2} m au-dessus de l'eau, quille à {eauBateau.transform.position.y - coqueBateau.bounds.min.y:F2} m sous l'eau, " +
             $"coque {coqueBateau.bounds.size.z:F1} × {coqueBateau.bounds.size.x:F1} m, échelle {bateau.lossyScale.x:F2}");
        Verifier(coqueBateau.bounds.min.y < eauBateau.transform.position.y && origine.transform.position.y > eauBateau.transform.position.y + 0.5f,
            "Le bateau flotte : quille sous l'eau, pont hors de l'eau");
        // Le joueur doit rester sur le point du pont sous ses pieds, même quand le bateau roule et tangue.
        Vector3 piedsLocal = bateau.InverseTransformPoint(origine.transform.position);
        float yMin = float.MaxValue, yMax = float.MinValue, angleMax = 0f, ecartJoueur = 0f;
        for (int i = 0; i < 60; i++)
        {
            float y = bateau.position.y;
            yMin = Mathf.Min(yMin, y); yMax = Mathf.Max(yMax, y);
            angleMax = Mathf.Max(angleMax, Vector3.Angle(bateau.up, Vector3.up));
            ecartJoueur = Mathf.Max(ecartJoueur, Mathf.Abs(bateau.TransformPoint(piedsLocal).y - origine.transform.position.y));
            yield return 0.1f;
        }
        Info($"En 6 s, le bateau monte et descend de {(yMax - yMin) * 100f:F1} cm et penche jusqu'à {angleMax:F1}°");
        Verifier(ecartJoueur < 0.05f, $"Le joueur suit le pont sous ses pieds (écart max {ecartJoueur * 100f:F1} cm)");
        Verifier(Vector3.Angle(cam.transform.up, Vector3.up) < 0.5f, "La caméra du joueur ne penche pas avec le bateau");

        var zones = Object.FindObjectsByType<TeleportationArea>(FindObjectsSortMode.None).Where(z => z.isActiveAndEnabled).ToList();
        var provider = Object.FindAnyObjectByType<TeleportationProvider>();
        var rayon = RayonTeleport();
        var departs = new List<(string nom, Vector3 pos)> { ("départ", origine.transform.position) };
        foreach (var z in zones) departs.Add((z.name, z.colliders[0].bounds.center));

        foreach (var (nomDepart, posDepart) in departs)
        {
            // Téléporter le joueur au point de départ.
            if (nomDepart != "départ" && !provider.isActiveAndEnabled)
            {
                // Scène démo en mode Marche (menu pause) : la téléportation est coupée exprès.
                Info($"Téléportation vers « {nomDepart} » non testée : désactivée (mode Marche). Relancer avec -verifTeleportation.");
            }
            else if (nomDepart != "départ")
            {
                provider.QueueTeleportRequest(new TeleportRequest { destinationPosition = posDepart, destinationRotation = Quaternion.identity, matchOrientation = MatchOrientation.None });
                yield return 5;
                var camXZ = new Vector2(cam.transform.position.x, cam.transform.position.z);
                float dist = Vector2.Distance(camXZ, new Vector2(posDepart.x, posDepart.z));
                Verifier(dist < 0.05f, $"Téléportation vers « {nomDepart} » : le joueur arrive à {dist * 100f:F1} cm du point visé");
                Obstacles(cam.transform.position, posDepart.y, nomDepart);
            }
            // Peut-on viser chaque autre zone avec le rayon de téléportation ?
            foreach (var cible in zones)
            {
                if (cible.name == nomDepart) continue;
                Vector3 main = cam.transform.position + Vector3.down * 0.4f;
                string resultat = Viser(rayon, cible, main, out string detail);
                if (resultat == null) Ok($"Depuis « {nomDepart} » → « {cible.name} » : atteignable ({detail})");
                else Echec($"Depuis « {nomDepart} » → « {cible.name} » : NON atteignable ({resultat})");
            }
        }
        // Retour au départ.
        provider.QueueTeleportRequest(new TeleportRequest { destinationPosition = departs[0].pos, destinationRotation = Quaternion.identity, matchOrientation = MatchOrientation.None });
        yield return 5;

        // ---------- 2. Eau ----------
        Titre("2. Eau (mode Play)");
        var eau = Object.FindAnyObjectByType<WaterVolume>();
        var rendus = eau.GetComponentsInChildren<Renderer>();
        var plans = GeometryUtility.CalculateFrustumPlanes(cam);
        Verifier(rendus.Any(r => GeometryUtility.TestPlanesAABB(plans, r.bounds)), "L'eau est dans le champ de la caméra du joueur");
        Verifier((cam.cullingMask & (1 << eau.gameObject.layer)) != 0, "La caméra affiche la couche de l'eau");
        float h1 = eau.GetWaterLevel(origine.transform.position);
        yield return 1f;
        float h2 = eau.GetWaterLevel(origine.transform.position);
        Info($"Niveau de l'eau sous le joueur : {h1:F3} puis {h2:F3} (surface de base {eau.transform.position.y:F2})");
        Info($"Pont sous le joueur à {origine.transform.position.y - eau.transform.position.y:F2} m au-dessus de l'eau");
        var effet = Object.FindAnyObjectByType<UnderwaterEffect>();
        Info("UnderwaterEffect : " + (effet != null ? (effet.IsUnderwater ? "le joueur est SOUS l'eau !" : "présent, joueur hors de l'eau") : "absent dans cette scène"));
        if (effet != null && effet.IsUnderwater) Echec("Le joueur est détecté sous l'eau au départ");

        // ---------- 3. Poissons ----------
        Titre("3. Poissons (mode Play)");
        var gen = Object.FindAnyObjectByType<GenerateurPoissons>();
        var zoneNage = Object.FindAnyObjectByType<ZoneNage>();
        var poissons = gen.PoissonsActifs.Where(p => p != null && p.gameObject.activeInHierarchy).ToList();
        Verifier(poissons.Count > 0, $"Poissons actifs : {poissons.Count}");
        int sansHitbox = poissons.Count(p => !p.GetComponentsInChildren<Collider>().Any(c => c.enabled));
        Verifier(sansHitbox == 0, $"Hitbox active sur chaque poisson ({poissons.Count - sansHitbox}/{poissons.Count})");
        int horsEau = poissons.Count(p => p.transform.position.y > zoneNage.SurfaceY);
        Verifier(horsEau == 0, $"Poissons sous la surface ({poissons.Count - horsEau}/{poissons.Count})");
        if (poissons.Count > 0)
        {
            float proche = poissons.Min(p => Vector3.Distance(p.transform.position, cam.transform.position));
            float prochePlat = poissons.Min(p => Vector2.Distance(new Vector2(p.transform.position.x, p.transform.position.z), new Vector2(cam.transform.position.x, cam.transform.position.z)));
            Info($"Poisson le plus proche du joueur : {proche:F1} m (horizontalement {prochePlat:F1} m)");
            var c0 = poissons[0].GetComponentsInChildren<Collider>().First();
            Info($"Exemple de hitbox : {c0.GetType().Name} {V(c0.bounds.size)} sur « {poissons[0].name} », trigger {c0.isTrigger}");
        }
        var b = zoneNage.Boite;
        Vector3 versZone = b.ClosestPoint(new Vector3(cam.transform.position.x, b.center.y, cam.transform.position.z));
        float distZone = Vector2.Distance(new Vector2(versZone.x, versZone.z), new Vector2(cam.transform.position.x, cam.transform.position.z));
        Info($"Bord de la zone de nage le plus proche du joueur : {distZone:F1} m à l'horizontale");
        // Vue depuis le bastingage bâbord (bord de la coque le plus proche des poissons), et vue extérieure.
        var coque = Object.FindAnyObjectByType<FlottementBateau>().GetComponentsInChildren<Renderer>().First(r => r.name == "StylShip_Body").bounds;
        Info($"Coque : x de {coque.min.x:F2} à {coque.max.x:F2}, z de {coque.min.z:F2} à {coque.max.z:F2}, haut {coque.max.y:F2}");
        bool autour = b.min.x < coque.min.x && b.max.x > coque.max.x && b.min.z < coque.min.z && b.max.z > coque.max.z;
        Info("Zone de nage " + (autour ? "tout autour du bateau" : "d'un seul côté du bateau"));
        if (autour)
        {
            float rayonX = coque.extents.x + 0.9f, rayonZ = coque.extents.z + 0.9f;
            int dansCoque = poissons.Count(p => p.EtatActuel == Poisson.Etat.Nage && p.transform.position.y > coque.min.y &&
                Mathf.Pow((p.transform.position.x - coque.center.x) / rayonX, 2) + Mathf.Pow((p.transform.position.z - coque.center.z) / rayonZ, 2) < 1f);
            Verifier(dansCoque == 0, $"Aucun poisson dans la coque ({dansCoque})");
        }
        // L'eau lointaine ne doit pas recouvrir l'eau d'Issa (sinon les deux se mélangent).
        var horizon = GameObject.Find("EauHorizonJour");
        if (horizon != null)
        {
            var bj = eau.GetComponent<Renderer>().bounds;
            bool recouvre = MaillageCouvre(horizon.GetComponent<MeshFilter>(), new Vector3(bj.center.x, 0f, bj.center.z));
            Verifier(!recouvre, recouvre ? "L'eau lointaine passe sous l'eau d'Issa (elles se mélangent)" : "L'eau lointaine est trouée sous l'eau d'Issa");
        }
        var bastingage = new Vector3(coque.min.x + 0.6f, cam.transform.position.y, cam.transform.position.z);
        Info($"Du bastingage bâbord, le bord de la zone de nage est à {Mathf.Max(0f, bastingage.x - b.max.x):F1} m à l'horizontale et l'eau {bastingage.y - zoneNage.SurfaceY:F1} m plus bas");
        Capture(cam, "02_vue_bastingage_vers_poissons.png", bastingage, Quaternion.LookRotation(new Vector3(b.max.x - 1f, zoneNage.SurfaceY, bastingage.z) - bastingage));
        var vueHaute = new Vector3(coque.center.x - 22f, 14f, coque.center.z - 22f);
        Capture(cam, "03_vue_exterieure_bateau_eau.png", vueHaute, Quaternion.LookRotation(new Vector3(b.max.x, 0f, b.center.z) - vueHaute));

        // Test (ligne de commande seulement, sur une copie) : l'eau s'affiche-t-elle avec Depth/Opaque Texture activés ?
        if (Environment.GetCommandLineArgs().Contains("-verifEauTextures") &&
            GraphicsSettings.currentRenderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset urp)
        {
            bool profondeur = urp.supportsCameraDepthTexture, opaque = urp.supportsCameraOpaqueTexture;
            urp.supportsCameraDepthTexture = true;
            urp.supportsCameraOpaqueTexture = true;
            yield return 3;
            Capture(cam, "03b_vue_exterieure_avec_textures_URP.png", vueHaute, Quaternion.LookRotation(new Vector3(b.max.x, 0f, b.center.z) - vueHaute));
            urp.supportsCameraDepthTexture = profondeur;
            urp.supportsCameraOpaqueTexture = opaque;
        }

        // ---------- Canne dans l'eau ----------
        Titre("Canne : flotteur dans l'eau et poissons attirés");
        var canne = Object.FindAnyObjectByType<CanneAPeche>();
        var liaison = canne.GetComponent<LiaisonCannePoissons>();
        Verifier(liaison != null && liaison.Appat != null, "La liaison a créé l'appât sur le flotteur");
        if (liaison == null || liaison.Appat == null) goto Mains;
        float boutAuDessus = canne.bout.position.y - zoneNage.SurfaceY;
        Info($"Bout de la canne (au râtelier) à {boutAuDessus:F2} m au-dessus de l'eau");
        // Le joueur tient la canne au bastingage bâbord (main droite), la canne pointée vers l'eau.
        foreach (var modalite in Object.FindObjectsByType<UnityEngine.XR.Interaction.Toolkit.Inputs.XRInputModalityManager>(FindObjectsSortMode.None))
        {
            modalite.enabled = false;
            if (modalite.leftController != null) modalite.leftController.SetActive(true);
            if (modalite.rightController != null) modalite.rightController.SetActive(true);
        }
        yield return 5;
        var gestionnaire = Object.FindAnyObjectByType<XRInteractionManager>();
        var mainDroite = Object.FindObjectsByType<MainVirtuelle>(FindObjectsSortMode.None).First(m => m.cote == MainVirtuelle.Cote.Droite);
        var manette = mainDroite.transform.parent;
        IXRSelectInteractor mainCanne = manette.GetComponentInChildren<NearFarInteractor>();
        var priseCanne = canne.GetComponent<XRGrabInteractable>();
        if (priseCanne.isSelected) gestionnaire.SelectCancel(priseCanne.firstInteractorSelecting, priseCanne);
        yield return 2;
        gestionnaire.SelectEnter(mainCanne, priseCanne);
        Vector3 directionCanne = (Vector3.left + Vector3.up * 0.5f).normalized; // vers bâbord, un peu relevée
        for (int i = 0; i < 3; i++)
        {
            manette.position = new Vector3(coque.min.x + 0.5f, origine.transform.position.y + 1.2f, cam.transform.position.z);
            manette.rotation = Quaternion.FromToRotation(canne.transform.forward, directionCanne) * manette.rotation;
            yield return 3;
        }
        Info($"Canne tenue au bastingage : bout à {canne.bout.position.y - zoneNage.SurfaceY:F2} m au-dessus de l'eau, à {coque.min.x - canne.bout.position.x:F2} m de la coque");

        // Lancer, puis le flotteur tombe à 1,2 m de la coque (là où il tombe quand on lance doucement depuis le pont).
        LancerSansGeste(canne);
        Vector3 chute = new Vector3(coque.min.x - 1.2f, zoneNage.SurfaceY + 0.4f, cam.transform.position.z);
        canne.flotteur.position = chute;
        canne.flotteur.linearVelocity = Vector3.zero;
        Info($"Flotteur lâché en {V(chute)}");
        yield return 1.5f;
        // Le joueur reprend le mou : la ligne est tendue, le bateau continue de flotter.
        RegleLigne(canne, "Recuperation", Vector3.Distance(canne.bout.position, canne.flotteur.position) + 0.02f);

        var appat = liaison.Appat;
        bool rupture = false, ramene = false, rate = false;
        appat.quandRupture.AddListener(() => rupture = true);
        appat.quandRamene.AddListener(() => ramene = true);
        appat.quandRate.AddListener(() => rate = true);
        var profondeurs = new List<float>();
        int imagesHorsEau = 0, images = 0;
        float distMin = float.MaxValue, debut = Time.time, debutMorsure = -1f, tempsApproche = -1f;
        var etats = new HashSet<PoissonMordeur.Etat>();
        while (Time.time - debut < 40f && !appat.PoissonAccroche)
        {
            float surface = eau.GetWaterLevel(canne.flotteur.position);
            images++;
            if (canne.flotteur.position.y > surface + 0.05f) imagesHorsEau++;
            profondeurs.Add(surface - canne.flotteur.position.y);
            // Tous les générateurs (bateau, point de pêche, zones de la carte), pas seulement le premier trouvé.
            foreach (var p in Object.FindObjectsByType<GenerateurPoissons>(FindObjectsSortMode.None).SelectMany(g => g.PoissonsActifs))
            {
                if (p == null || !p.gameObject.activeInHierarchy) continue;
                distMin = Mathf.Min(distMin, Vector3.Distance(p.transform.position, canne.flotteur.position));
                var m = p.GetComponent<PoissonMordeur>();
                if (m == null || m.AppatCible != appat) continue;
                etats.Add(m.EtatActuel);
                if (tempsApproche < 0f) tempsApproche = Time.time - debut;
            }
            // Le joueur voit le flotteur plonger et ferre 0,4 s plus tard (temps de réaction).
            if (appat.PeutFerrer)
            {
                if (debutMorsure < 0f) debutMorsure = Time.time;
                if (Time.time - debutMorsure >= 0.4f) appat.Ferrer();
            }
            else debutMorsure = -1f;
            yield return null;
        }
        profondeurs.Sort();
        Info($"Distance minimale poisson ↔ flotteur : {distMin:F2} m");
        Verifier(imagesHorsEau <= images * 0.02f, $"Ligne tendue + bateau qui flotte : le flotteur reste dans l'eau ({imagesHorsEau}/{images} images hors de l'eau, enfoncement médian {(profondeurs.Count > 0 ? profondeurs[profondeurs.Count / 2] * 100f : 0f):F1} cm)");
        Verifier(tempsApproche >= 0f, tempsApproche >= 0f
            ? $"Un poisson vient vers le flotteur près de la coque après {tempsApproche:F1} s (états vus : {string.Join(", ", etats)})"
            : "Aucun poisson n'est venu vers le flotteur en 40 s");
        Verifier(appat.PoissonAccroche, appat.PoissonAccroche
            ? $"Ferrage réussi après {Time.time - debut:F1} s : le poisson est accroché"
            : $"Aucun poisson accroché en 40 s (ferrage raté : {rate})");
        Capture(cam, "05_poisson_au_flotteur.png", canne.flotteur.position + new Vector3(-1.5f, 1.2f, -1.5f), Quaternion.LookRotation(canne.flotteur.position - (canne.flotteur.position + new Vector3(-1.5f, 1.2f, -1.5f))));

        // Combat : le joueur mouline (environ 0,6 tour par seconde) jusqu'à sortir le poisson de l'eau.
        if (appat.PoissonAccroche)
        {
            float debutCombat = Time.time, tensionMax = 0f;
            var accroche = appat.PoissonInteresse.GetComponent<Poisson>(); // (il peut venir de n'importe quel générateur) // les crustacés n'ont pas de PoissonMordeur
            while (Time.time - debutCombat < 40f && !ramene && !rupture)
            {
                appat.Mouliner(0.4f);
                float longueur = (float)typeof(CanneAPeche).GetField("longueur", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(canne);
                RegleLigne(canne, "Recuperation", Mathf.Max(canne.longueurRepos, longueur - 0.45f * Time.deltaTime));
                tensionMax = Mathf.Max(tensionMax, appat.Tension);
                yield return null;
            }
            Verifier(ramene, ramene
                ? $"Poisson sorti de l'eau après {Time.time - debutCombat:F1} s de combat (tension max {tensionMax:F2})"
                : rupture ? $"Le fil a cassé pendant le combat (tension max {tensionMax:F2})" : "Poisson pas sorti de l'eau en 40 s");
            Info($"Poisson accroché : « {accroche.name} », {accroche.Poids:F2} kg");
            Capture(cam, "05b_poisson_ramene.png", canne.flotteur.position + new Vector3(-1.5f, 0.5f, -1.5f), Quaternion.LookRotation(canne.flotteur.position - (canne.flotteur.position + new Vector3(-1.5f, 0.5f, -1.5f))));
        }
        gestionnaire.SelectExit(mainCanne, priseCanne);
        yield return 2;

        // ---------- 5. Prises dans les mains ----------
        Mains:
        Titre("5. Objets dans les mains (mode Play)");
        // Sans casque, XRInputModalityManager désactive les manettes : on les réactive pour le test.
        foreach (var modalite in Object.FindObjectsByType<UnityEngine.XR.Interaction.Toolkit.Inputs.XRInputModalityManager>(FindObjectsSortMode.None))
        {
            modalite.enabled = false;
            if (modalite.leftController != null) modalite.leftController.SetActive(true);
            if (modalite.rightController != null) modalite.rightController.SetActive(true);
        }
        yield return 5;
        var manager = Object.FindAnyObjectByType<XRInteractionManager>();
        foreach (var main in Object.FindObjectsByType<MainVirtuelle>(FindObjectsSortMode.None).OrderBy(m => m.cote))
        {
            var interactor = main.transform.parent.GetComponentInChildren<NearFarInteractor>() as IXRSelectInteractor
                             ?? main.transform.parent.GetComponentInChildren<XRDirectInteractor>();
            var prise = Champ<Transform>(main, "priseMain");
            Verifier(interactor != null && prise != null, $"{main.name} : interactor « {(interactor as Component)?.name} » et repère PriseMain");
            if (interactor == null || prise == null) continue;
            if (interactor is NearFarInteractor nf)
                Verifier(nf.interactionAttachController?.transformToFollow == prise, $"{main.name} : l'interactor suit la paume");

            foreach (var objet in new Component[] { Object.FindAnyObjectByType<CanneAPeche>(), Object.FindAnyObjectByType<Arc>(), Object.FindAnyObjectByType<Fleche>() })
            {
                var grab = objet.GetComponent<XRGrabInteractable>();
                if (grab.isSelected) manager.SelectCancel(grab.firstInteractorSelecting, grab);
                yield return 2;
                manager.SelectEnter(interactor, grab);
                yield return 0.6f;
                bool tenu = grab.isSelected && grab.firstInteractorSelecting == interactor;
                Transform point = grab.GetAttachTransform(interactor);
                float ecart = Vector3.Distance(point.position, prise.position) * 1000f;
                // Rotation attendue : celle de PriseMain (déjà retournée de 180° pour la main gauche si besoin).
                float angle = Quaternion.Angle(point.rotation, prise.rotation);
                bool ok = tenu && ecart < 10f && angle < 5f;
                Verifier(ok, $"{main.name} tient « {objet.name} » : écart {ecart:F1} mm, {angle:F1}° (tenu : {tenu})");
                Capture(cam, $"06_{main.name}_{objet.name}.png", prise.position + prise.rotation * new Vector3(0f, 0.25f, -0.35f) + Vector3.up * 0.1f,
                    Quaternion.LookRotation(prise.position - (prise.position + prise.rotation * new Vector3(0f, 0.25f, -0.35f) + Vector3.up * 0.1f)));
                manager.SelectExit(interactor, grab);
                yield return 2;
            }
        }

        // ---------- 4. Audio ----------
        Titre("4. Audio (mode Play)");
        var amb = Object.FindAnyObjectByType<AmbianceSonore>();
        if (amb != null)
            foreach (var s in amb.GetComponentsInChildren<AudioSource>())
                Info($"Boucle « {s.name} » : clip {(s.clip ? s.clip.name : "AUCUN")}, joue {s.isPlaying}, volume {s.volume:F2}");
        if (amb != null)
        {
            var mer = amb.GetComponentsInChildren<AudioSource>().FirstOrDefault(s => s.name == "Mer");
            Verifier(mer != null && mer.isPlaying && mer.volume > 0f, "La boucle de la mer joue");
        }
        var pool = GameObject.Find("Sons (pool)");
        int joues = pool != null ? pool.GetComponentsInChildren<AudioSource>().Count(s => s.clip != null) : 0;
        Verifier(joues > 0, $"Sons ponctuels joués pendant le test : {joues} source(s) utilisées");
        if (pool != null)
            Info("Derniers clips : " + string.Join(", ", pool.GetComponentsInChildren<AudioSource>().Where(s => s.clip).Select(s => s.clip.name).Distinct()));
        Info($"Audio désactivé par Unity (mode batch) : {AudioSettings.GetConfiguration().dspBufferSize == 0}");
    }

    // ---------- Outils du mode Play ----------

    /// Simule le rayon courbe de téléportation (mêmes réglages que l'interactor) vers une zone, en balayant l'angle vertical.
    static string Viser(XRRayInteractor rayon, TeleportationArea cible, Vector3 depart, out string detail)
    {
        detail = "";
        if (rayon == null) return "pas d'interactor de téléportation";
        Vector3 c = cible.colliders[0].bounds.center;
        Vector3 plat = c - depart; plat.y = 0f;
        var rencontres = new Dictionary<string, int>();
        foreach (float decalage in new[] { 0f, -0.6f, 0.6f })
        {
            Vector3 visee = c + Vector3.Cross(Vector3.up, plat.normalized) * decalage;
            Vector3 pl = visee - depart; pl.y = 0f;
            for (float tangage = -75f; tangage <= 60f; tangage += 2.5f)
            {
                Vector3 dir = Quaternion.AngleAxis(-tangage, Vector3.Cross(Vector3.up, pl.normalized)) * pl.normalized;
                if (!Trajectoire(rayon, depart, dir, out RaycastHit hit)) continue;
                if (cible.colliders.Contains(hit.collider))
                {
                    float angle = Vector3.Angle(hit.normal, Vector3.up);
                    if (cible.filterSelectionByHitNormal && angle > cible.upNormalToleranceDegrees) { Compter(rencontres, "normale refusée"); continue; }
                    detail = $"angle du bras {tangage:F0}°, point {V(hit.point)}";
                    return null;
                }
                Compter(rencontres, hit.collider.name);
            }
        }
        return "le rayon touche d'abord : " + string.Join(", ", rencontres.OrderByDescending(k => k.Value).Take(4).Select(k => $"{k.Key} ×{k.Value}"));
    }

    static void Compter(Dictionary<string, int> d, string k) => d[k] = d.TryGetValue(k, out int n) ? n + 1 : 1;

    static bool Trajectoire(XRRayInteractor rayon, Vector3 p, Vector3 dir, out RaycastHit hit)
    {
        bool courbe = rayon.lineType == XRRayInteractor.LineType.ProjectileCurve;
        Vector3 v = dir * (courbe ? rayon.velocity : 30f);
        Vector3 g = courbe ? Vector3.down * rayon.acceleration : Vector3.zero;
        const float pas = 0.02f;
        for (float t = 0f; t < 4f; t += pas)
        {
            Vector3 suivant = p + v * pas + 0.5f * pas * pas * g;
            v += g * pas;
            if (Physics.Linecast(p, suivant, out hit, rayon.raycastMask, rayon.raycastTriggerInteraction == QueryTriggerInteraction.UseGlobal ? QueryTriggerInteraction.Ignore : rayon.raycastTriggerInteraction))
                return true;
            p = suivant;
        }
        hit = default;
        return false;
    }

    /// Le joueur est-il dans un mur après la téléportation ?
    static void Obstacles(Vector3 tete, float sol, string nom)
    {
        var bas = new Vector3(tete.x, sol + 0.35f, tete.z);
        var haut = new Vector3(tete.x, sol + 1.7f, tete.z);
        var touches = Physics.OverlapCapsule(bas, haut, 0.2f, ~0, QueryTriggerInteraction.Ignore)
            .Where(c => c.GetComponentInParent<XROrigin>() == null && c.attachedRigidbody == null).Select(c => c.name).Distinct().ToArray();
        if (touches.Length == 0) Ok($"« {nom} » : aucun obstacle autour du joueur");
        else Avert($"« {nom} » : le corps du joueur traverse {string.Join(", ", touches)}");
    }

    static void RegleLigne(CanneAPeche canne, string etat, float longueur)
    {
        var t = typeof(CanneAPeche);
        var champEtat = t.GetField("etat", BindingFlags.NonPublic | BindingFlags.Instance);
        champEtat.SetValue(canne, Enum.Parse(champEtat.FieldType, etat));
        t.GetField("longueur", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(canne, longueur);
    }

    static void LancerSansGeste(CanneAPeche canne)
    {
        var t = typeof(CanneAPeche);
        var champEtat = t.GetField("etat", BindingFlags.NonPublic | BindingFlags.Instance);
        champEtat.SetValue(canne, Enum.Parse(champEtat.FieldType, "Lance"));
        t.GetField("longueur", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(canne, canne.longueurMax);
    }

    static void Capture(Camera modele, string fichier, Vector3 position, Quaternion rotation)
    {
        var go = new GameObject("__CaptureVerif");
        try
        {
            var cam = go.AddComponent<Camera>();
            cam.CopyFrom(modele);
            cam.stereoTargetEye = StereoTargetEyeMask.None;
            // CopyFrom ne copie pas les réglages URP de la caméra (Depth/Opaque Texture) : on les reprend.
            var source = modele.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            if (source != null)
            {
                var copie = UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam);
                copie.requiresDepthOption = source.requiresDepthOption;
                copie.requiresColorOption = source.requiresColorOption;
                copie.renderPostProcessing = source.renderPostProcessing;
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
        catch (Exception e) { Avert($"Capture {fichier} impossible : {e.Message}"); }
        finally { Object.DestroyImmediate(go); }
    }

    // ---------- Outils ----------

    /// Le maillage (vu de dessus) contient-il ce point ?
    static bool MaillageCouvre(MeshFilter filtre, Vector3 p)
    {
        var m = filtre.sharedMesh;
        if (m == null) return false;
        var v = m.vertices.Select(filtre.transform.TransformPoint).ToArray();
        var tri = m.triangles;
        for (int i = 0; i < tri.Length; i += 3)
        {
            Vector2 a = new Vector2(v[tri[i]].x, v[tri[i]].z), b = new Vector2(v[tri[i + 1]].x, v[tri[i + 1]].z), c = new Vector2(v[tri[i + 2]].x, v[tri[i + 2]].z);
            Vector2 q = new Vector2(p.x, p.z);
            float d1 = (q.x - b.x) * (a.y - b.y) - (a.x - b.x) * (q.y - b.y);
            float d2 = (q.x - c.x) * (b.y - c.y) - (b.x - c.x) * (q.y - c.y);
            float d3 = (q.x - a.x) * (c.y - a.y) - (c.x - a.x) * (q.y - a.y);
            bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
            if (!(neg && pos)) return true;
        }
        return false;
    }

    static XRRayInteractor RayonTeleport() =>
        Object.FindObjectsByType<XRRayInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(r => (r.interactionLayers.value & (1 << CoucheTeleport)) != 0);

    static GameObject Racine(string nom) =>
        EditorSceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(r => r.name == nom);

    static T Champ<T>(object o, string nom) where T : class =>
        o.GetType().GetField(nom, BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(o) as T;

    static string Chemin(Transform t) => t.parent == null ? t.name : Chemin(t.parent) + "/" + t.name;
}
