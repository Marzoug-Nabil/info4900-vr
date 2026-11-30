using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NaughtyWaterBuoyancy;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using Random = System.Random;

/// <summary>
/// Menu Outils → Noah → Créer le fond marin (01_Bateau). Remplace le fond d'Aaron (désactivé, pas supprimé : « FondMarin_Aaron »).
/// - Relief en niveaux (comme les grands fonds de Subnautica, en petit) : centre peu profond (~9 m) autour du bateau,
///   anneau à ~20 m, grands plateaux à ~42 m, gouffre (~110 m) seulement dans des canyons, un trou bleu et au large.
///   Falaises courtes entre les niveaux, plateaux larges et praticables, mesas rocheuses.
/// - Sol : sable, gravier et roche (shader Projet/FondMarinSol, textures Poly Haven CC0).
/// - Décor : 25 sortes de coraux, éponges, anémones, algues, rochers… (modèles _Dev/Noah/Blender/CreerFondMarin_Modeles.py),
///   dessinés en GPU instancing (DecorInstancie). Chaque élément est posé par lancer de rayons sur le vrai sol, penché
///   selon la pente et enfoncé jusqu'à ce que toute sa base touche le sol ; une vérification le confirme.
/// - Tunnels, arches et piliers en champignon sur les plateaux (avec collision).
/// - Au loin : îles prolongées jusqu'au fond, rochers du large, brume de mer au-dessus de l'eau.
/// - Murs de la zone de nage prolongés jusqu'au fond.
/// Relançable : reconstruit tout. Ligne de commande : -executeMethod CreerFondMarinNoah.LancerCLI (captures dans Logs/FondMarin).
/// </summary>
public static class CreerFondMarinNoah
{
    const string Scene = "Assets/_Projet/Scenes/01_Bateau.unity";
    const string Modeles = "Assets/_Projet/Models/FondMarin/FondMarin_Modeles.fbx";
    const string DossierModeles = "Assets/_Projet/Models/FondMarin";
    const string DossierMateriaux = "Assets/_Projet/Materials/FondMarin";
    const string CheminDonnees = "Assets/_Projet/Prefabs/Decor/FondMarin/DecorFondMarin.asset";
    const string PolyHaven = "Assets/ThirdParty/PolyHaven";
    const string Sortie = "Logs/FondMarin";
    const int Graine = 2026;
    const float FondLarge = -170f;
    const float ProfondeurNoire = 45f; // UnderwaterEffect : profondeur où l'eau est la plus sombre (25 m chez Issa)   // fond loin de la zone de nage
    const float BasDesIles = -185f;  // les îles et rochers du large descendent jusque-là

    static readonly StringBuilder rapport = new StringBuilder();
    static float surface;
    static Vector3 centre;
    static Bounds zoneNage;          // zone de nage (eau), en monde

    // Profondeur des niveaux (m sous la surface) et rayon (m depuis le milieu de la zone de nage) où chacun s'arrête.
    const float Niveau0 = 9f, Niveau1 = 20f, Niveau2 = 42f, Gouffre = 110f;
    const float Rayon0 = 40f, Rayon1 = 66f, Rayon2 = 98f;
    static readonly Vector2 TrouBleu = new Vector2(-48f, 30f); // monde : un puits qui descend au gouffre, dans l'anneau à 20 m

    [MenuItem("Outils/Noah/Créer le fond marin (01_Bateau)")]
    static void Menu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Construire();
        IntegrerNageBateauNoah.IntegrerPoissons(); // zones des poissons et sol de secours suivent le nouveau fond
        Debug.Log("[Fond marin]\n" + rapport);
    }

    public static void LancerCLI()
    {
        try
        {
            Construire();
            IntegrerNageBateauNoah.IntegrerPoissons();
            EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
            Verifier();
            Captures();
        }
        catch (Exception e) { rapport.AppendLine("[ÉCHEC] " + e); }
        File.WriteAllText(Path.Combine(Sortie, "rapport.txt"), rapport.ToString());
        EditorApplication.Exit(0);
    }

    static void Construire()
    {
        rapport.Clear();
        Directory.CreateDirectory(Sortie);
        Directory.CreateDirectory(DossierMateriaux);
        Directory.CreateDirectory(Path.GetDirectoryName(CheminDonnees));
        var scene = EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);

        var eau = Object.FindAnyObjectByType<WaterVolume>(FindObjectsInactive.Include);
        surface = eau != null ? eau.transform.position.y : 0f;
        zoneNage = eau != null ? eau.GetComponent<Collider>().bounds : new Bounds(Vector3.zero, new Vector3(200f, 5f, 200f));

        // Ancien fond d'Aaron : renommé et désactivé (ses fichiers restent).
        var racines = scene.GetRootGameObjects();
        var ancien = racines.FirstOrDefault(r => r.name == "FondMarin" && r.GetComponent<DecorInstancie>() == null)
                  ?? racines.FirstOrDefault(r => r.name == "FondMarin_Aaron");
        centre = Vector3.zero;
        if (ancien != null)
        {
            centre = new Vector3(ancien.transform.position.x, 0f, ancien.transform.position.z);
            ancien.name = "FondMarin_Aaron";
            ancien.SetActive(false);
        }
        foreach (var vieux in racines.Where(r => r.GetComponent<DecorInstancie>() != null)) Object.DestroyImmediate(vieux);
        var racine = new GameObject("FondMarin");
        racine.transform.position = centre;
        racine.isStatic = true;

        // ---------- Sol ----------
        Material matSol = MateriauSol();
        Mesh relief = Sauver(CreerRelief(), $"{DossierModeles}/ReliefFondMarin.asset");
        var sol = Enfant(racine.transform, "Sol");
        sol.AddComponent<MeshFilter>().sharedMesh = relief;
        Rendu(sol, matSol);
        sol.AddComponent<MeshCollider>().sharedMesh = relief;
        // Surface de chaque niveau dans la zone de nage (échantillons tous les 2 m).
        var aires = new int[5];
        for (float x = zoneNage.min.x; x < zoneNage.max.x; x += 2f)
            for (float z = zoneNage.min.z; z < zoneNage.max.z; z += 2f)
            {
                float prof = surface - Hauteur(x - centre.x, z - centre.z);
                aires[prof < 14f ? 0 : prof < 30f ? 1 : prof < 55f ? 2 : prof < 90f ? 3 : 4]++;
            }
        rapport.AppendLine($"Relief : {relief.vertexCount} sommets. Surface de la zone de nage : {aires[0] * 4} m² à moins de 14 m, {aires[1] * 4} m² de 14 à 30 m, " +
                           $"{aires[2] * 4} m² de 30 à 55 m, {aires[3] * 4} m² de 55 à 90 m (pentes), {aires[4] * 4} m² au-delà (gouffre)");

        AssetDatabase.ImportAsset(Modeles, ImportAssetOptions.ForceUpdate);
        var meshes = AssetDatabase.LoadAllAssetsAtPath(Modeles).OfType<Mesh>().ToDictionary(m => m.name, m => m);
        if (meshes.Count == 0) throw new Exception($"{Modeles} introuvable : lancer le script Blender CreerFondMarin_Modeles.py");

        // ---------- Tunnels et arches ----------
        var supports = new HashSet<Collider> { sol.GetComponent<MeshCollider>() };
        var tunnels = PlacerStructures(racine.transform, meshes, matSol, supports);
        Physics.SyncTransforms();

        // ---------- Décor ----------
        var donnees = Disperser(racine.transform, meshes, new HashSet<Collider> { sol.GetComponent<MeshCollider>() }, supports, tunnels);
        racine.AddComponent<DecorInstancie>().donnees = donnees;

        // ---------- Au loin ----------
        ProlongerIles(racines);
        PlacerRochersDuLarge(racine.transform, meshes, matSol);
        Brume();
        ProlongerMurs(eau);
        // Assombrissement de la plongée (UnderwaterEffect d'Issa) : le plus sombre à 45 m (le niveau des grands plateaux).
        var effet = Object.FindAnyObjectByType<UnderwaterEffect>(FindObjectsInactive.Include);
        if (effet != null)
        {
            var so = new SerializedObject(effet);
            so.FindProperty("maxDepth").floatValue = ProfondeurNoire;
            so.ApplyModifiedProperties();
            PrefabUtility.RecordPrefabInstancePropertyModifications(effet);
        }

        var zone = Object.FindObjectsByType<ZoneNage>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var z in zone) { z.fondMarin = racine.transform; EditorUtility.SetDirty(z); }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
    }

    static GameObject Enfant(Transform parent, string nom)
    {
        var go = new GameObject(nom);
        go.transform.SetParent(parent, false);
        go.isStatic = true;
        return go;
    }

    static void Rendu(GameObject go, Material m)
    {
        var r = go.GetComponent<MeshRenderer>();
        if (r == null) r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
    }

    // ---------- Relief ----------

    // Distance (m) au bord de la zone de nage, positive à l'intérieur.
    static float DistanceBord(Vector3 monde) =>
        Mathf.Min(Mathf.Min(monde.x - zoneNage.min.x, zoneNage.max.x - monde.x), Mathf.Min(monde.z - zoneNage.min.z, zoneNage.max.z - monde.z));

    static float Bruit(float x, float z, float echelle, float dx = 0f, float dz = 0f) => Mathf.PerlinNoise(x / echelle + dx, z / echelle + dz);

    // Hauteur du fond (y monde) en x, z relatifs au centre.
    static float Hauteur(float x, float z)
    {
        Vector3 w = centre + new Vector3(x, 0f, z);
        float wx = w.x - zoneNage.center.x, wz = w.z - zoneNage.center.z;
        // Distance au milieu, déformée : les bords des niveaux font des baies et des avancées.
        float angle = Mathf.Atan2(wz, wx);
        float r = Mathf.Sqrt(wx * wx + wz * wz)
                + (Bruit(wx, wz, 55f, 3.1f, 7.7f) - 0.5f) * 38f
                + Mathf.Sin(angle * 3f + 1.3f) * 7f + Mathf.Sin(angle * 5f + 0.4f) * 4f;

        // Niveaux en marches : falaises de ~8 m de large, bords bruités.
        float bordBruit = (Bruit(wx, wz, 9f, 11f, 2f) - 0.5f) * 6f;
        float Marche(float rayon, float largeur) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(rayon - largeur * 0.5f, rayon + largeur * 0.5f, r + bordBruit));
        float prof = Niveau0;
        prof = Mathf.Lerp(prof, Niveau1, Marche(Rayon0, 8f));
        prof = Mathf.Lerp(prof, Niveau2, Marche(Rayon1, 10f));
        prof = Mathf.Lerp(prof, Gouffre + 60f, Marche(Rayon2 + 22f, 40f)); // au large (hors de la zone de nage), le noir

        // Canyons vers le gouffre, seulement dans les plateaux (pas au centre).
        float ligne = 1f - Mathf.Abs(2f * Bruit(wx, wz, 70f, 21.7f, 4.3f) - 1f);
        float canyon = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.9f, 0.965f, ligne)) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Rayon1 - 6f, Rayon1 + 10f, r));
        prof = Mathf.Lerp(prof, Gouffre, canyon);
        // Trou bleu dans l'anneau à 20 m.
        float dTrou = Vector2.Distance(new Vector2(w.x, w.z), TrouBleu) + (Bruit(wx, wz, 4f, 5f, 5f) - 0.5f) * 3f;
        prof = Mathf.Lerp(prof, Gouffre * 0.75f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(11f, 6f, dTrou)));

        // Relief des plateaux : ondulations douces, dunes, et mesas (blocs à sommet plat) sur les niveaux 1 et 2.
        float plat = 1f - canyon;
        prof -= (Bruit(wx, wz, 18f, 5.5f, 13.1f) - 0.5f) * 2.4f * plat;
        prof -= Mathf.Sin((wx * 0.8f + wz * 0.6f) / 2.4f + Bruit(wx, wz, 9f) * 4f) * 0.2f * plat;
        float mesa = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.66f, 0.72f, Bruit(wx, wz, 16f, 40f, 9f)));
        float hauteurMesa = prof < 14f ? 2f : prof < 30f ? 5f : 7f;
        prof -= mesa * hauteurMesa * plat;
        // Petites bosses de récif au centre.
        prof -= Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 0.75f, Bruit(wx, wz, 7f, 70f, 30f))) * 1.2f * (prof < 14f ? 1f : 0f);

        return Mathf.Min(surface - prof, surface - 3.5f);
    }

    static Mesh CreerRelief()
    {
        var axes = new List<float> { -1400f, -900f, -550f, -380f, -270f, -200f, -160f, -138f };
        for (float i = -124f; i <= 124.01f; i += 1.6f) axes.Add(i);
        axes.AddRange(new[] { 138f, 160f, 200f, 270f, 380f, 550f, 900f, 1400f });
        int n = axes.Count;
        var positions = new Vector3[n * n];
        for (int z = 0; z < n; z++)
            for (int x = 0; x < n; x++)
                positions[z * n + x] = new Vector3(axes[x], Hauteur(axes[x], axes[z]), axes[z]);
        var triangles = new int[(n - 1) * (n - 1) * 6];
        int t = 0;
        for (int z = 0; z < n - 1; z++)
            for (int x = 0; x < n - 1; x++)
            {
                int a = z * n + x;
                triangles[t++] = a; triangles[t++] = a + n; triangles[t++] = a + 1;
                triangles[t++] = a + 1; triangles[t++] = a + n; triangles[t++] = a + n + 1;
            }
        var mesh = new Mesh { name = "ReliefFondMarin", indexFormat = positions.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        mesh.vertices = positions;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        // Matières : G = roche (pentes, plateaux des pitons), R = gravier (taches, pied des pentes).
        var normales = mesh.normals;
        var couleurs = new Color[positions.Length];
        for (int i = 0; i < positions.Length; i++)
        {
            Vector3 p = positions[i];
            float pente = 1f - normales[i].y;
            float roche = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.16f, 0.38f, pente));
            Vector3 w = centre + p;
            float mesa = Mathf.InverseLerp(0.64f, 0.7f, Bruit(w.x - zoneNage.center.x, w.z - zoneNage.center.z, 16f, 40f, 9f));
            roche = Mathf.Max(roche, mesa * (0.5f + 0.4f * Mathf.PerlinNoise(p.x / 3f, p.z / 3f)));
            float taches = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.52f, 0.7f, Mathf.PerlinNoise(p.x / 14f + 40f, p.z / 14f + 9f)));
            float gravier = Mathf.Max(taches, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.08f, 0.2f, pente)) * 0.8f);
            couleurs[i] = new Color(Mathf.Clamp01(gravier), Mathf.Clamp01(roche), 0f, 1f);
        }
        mesh.colors = couleurs;
        return mesh;
    }

    // ---------- Matériaux ----------

    static Texture2D Texture(string dossier, string fichier, bool normale)
    {
        string chemin = $"{PolyHaven}/{dossier}/{fichier}";
        if (AssetImporter.GetAtPath(chemin) is TextureImporter imp)
        {
            bool change = false;
            if (normale && imp.textureType != TextureImporterType.NormalMap) { imp.textureType = TextureImporterType.NormalMap; change = true; }
            if (imp.maxTextureSize != 1024) { imp.maxTextureSize = 1024; change = true; }
            if (imp.wrapMode != TextureWrapMode.Repeat) { imp.wrapMode = TextureWrapMode.Repeat; change = true; }
            if (change) imp.SaveAndReimport();
        }
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(chemin);
        if (tex == null) rapport.AppendLine($"[ATTENTION] Texture introuvable : {chemin}");
        return tex;
    }

    static Material Materiau(string nom, string shader)
    {
        string chemin = $"{DossierMateriaux}/{nom}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(chemin);
        var s = Shader.Find(shader);
        if (s == null) throw new Exception($"Shader {shader} introuvable (erreur de compilation ?)");
        if (m == null) { m = new Material(s); AssetDatabase.CreateAsset(m, chemin); }
        m.shader = s;
        m.SetFloat("_NiveauEau", surface);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material MateriauSol()
    {
        var m = Materiau("FondMarinSol", "Projet/FondMarinSol");
        m.SetTexture("_Sable", Texture("coast_sand_01", "coast_sand_01_diff_1k.jpg", false));
        m.SetTexture("_SableNormale", Texture("coast_sand_01", "coast_sand_01_nor_gl_1k.jpg", true));
        m.SetTexture("_Gravier", Texture("gravelly_sand", "gravelly_sand_diff_1k.jpg", false));
        m.SetTexture("_Roche", Texture("rock_face_03", "rock_face_03_diff_1k.jpg", false));
        m.SetColor("_TeinteSable", new Color(1.5f, 1.4f, 1.18f));
        m.SetColor("_TeinteGravier", new Color(1.15f, 1.1f, 1.0f));
        m.SetColor("_TeinteRoche", new Color(0.72f, 0.78f, 0.8f));
        return m;
    }

    static Material MateriauDecor(string nom, float ondulation, float vitesse, bool deuxFaces, bool roche = false)
    {
        var m = Materiau(nom, "Projet/FondMarinDecor");
        m.enableInstancing = true;
        m.SetFloat("_Ondulation", ondulation);
        m.SetFloat("_VitesseOndulation", vitesse);
        m.SetFloat("_Cull", deuxFaces ? (float)CullMode.Off : (float)CullMode.Back);
        m.SetFloat("_Triplanar", roche ? 1f : 0f);
        if (roche) { m.EnableKeyword("_TRIPLANAR"); m.SetTexture("_Roche", Texture("rock_face_03", "rock_face_03_diff_1k.jpg", false)); }
        else m.DisableKeyword("_TRIPLANAR");
        return m;
    }

    // ---------- Tunnels et arches ----------

    class Tunnel { public Transform t; public Vector3 axe; public float longueur; }

    static List<Tunnel> PlacerStructures(Transform racine, Dictionary<string, Mesh> meshes, Material matSol, HashSet<Collider> supports)
    {
        var parent = Enfant(racine, "TunnelsEtArches").transform;
        var hasard = new Random(Graine + 7);
        var tunnels = new List<Tunnel>();
        var relief = new HashSet<Collider>(supports); // posées sur le relief seulement (pas les unes sur les autres)
        var posees = new List<Vector3>();
        Physics.SyncTransforms();
        // Modèle, nombre, profondeur du sol (min, max).
        var places = new (string modele, int nombre, float min, float max)[]
        {
            ("Tunnel_A", 2, 15f, 27f), ("Tunnel_B", 3, 14f, 46f), ("Arche_A", 3, 8f, 46f), ("Arche_B", 3, 12f, 46f),
            ("Champignon_A", 4, 15f, 48f), ("Champignon_B", 3, 25f, 48f), ("Champignon_C", 4, 11f, 30f),
        };
        foreach (var (modele, nombre, min, max) in places)
        {
            if (!meshes.TryGetValue(modele, out Mesh mesh)) continue;
            bool estTunnel = modele.StartsWith("Tunnel");
            Vector3 axeLocal = mesh.bounds.size.x > mesh.bounds.size.z ? Vector3.right : Vector3.forward;
            float longueur = estTunnel || modele.StartsWith("Arche") ? Mathf.Max(mesh.bounds.size.x, mesh.bounds.size.z) : mesh.bounds.size.x * 0.5f;
            for (int k = 0; k < nombre; k++)
            {
                // Essais au hasard dans la zone de nage : sol à la bonne profondeur, assez plat, loin des autres structures.
                float meilleurEcart = float.MaxValue, meilleurY = 0f;
                Vector3 c = Vector3.zero; Quaternion rot = Quaternion.identity;
                for (int essai = 0; essai < 300; essai++)
                {
                    var cc = new Vector3(Mathf.Lerp(zoneNage.min.x + 10f, zoneNage.max.x - 10f, (float)hasard.NextDouble()), 0f,
                                         Mathf.Lerp(zoneNage.min.z + 10f, zoneNage.max.z - 10f, (float)hasard.NextDouble()));
                    if (posees.Any(o => Vector3.Distance(o, cc) < 22f)) continue;
                    Quaternion r = Quaternion.Euler(0f, (float)hasard.NextDouble() * 360f, 0f);
                    Vector3 ax = r * axeLocal;
                    float mini = float.MaxValue, maxi = float.MinValue, somme = 0f; int n = 0;
                    for (int i = -3; i <= 3; i++)
                    {
                        Vector3 q = cc + ax * (longueur * 0.48f * i / 3f);
                        if (!Sol(new Vector3(q.x, surface + 50f, q.z), 400f, relief, out RaycastHit h)) { n = -99; break; }
                        mini = Mathf.Min(mini, h.point.y); maxi = Mathf.Max(maxi, h.point.y); somme += h.point.y; n++;
                    }
                    if (n <= 0 || surface - maxi < min || surface - mini > max) continue;
                    if (maxi - mini < meilleurEcart) { meilleurEcart = maxi - mini; c = cc; rot = r; meilleurY = somme / n; }
                    if (meilleurEcart < 0.6f) break;
                }
                if (meilleurEcart > (estTunnel ? 2.0f : 1.5f)) { rapport.AppendLine($"  {modele} : pas de place assez plate ({min}-{max} m)"); continue; }
                var go = Enfant(parent, modele);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                Rendu(go, matSol);
                go.transform.SetPositionAndRotation(new Vector3(c.x, meilleurY + (estTunnel ? 0.4f : -0.4f), c.z), rot);
                float sommet = go.GetComponent<MeshRenderer>().bounds.max.y;
                if (sommet > surface - 2.5f) go.transform.position += Vector3.down * (sommet - (surface - 2.5f)); // jamais hors de l'eau
                var mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = mesh;
                supports.Add(mc);
                posees.Add(c);
                if (estTunnel) tunnels.Add(new Tunnel { t = go.transform, axe = rot * axeLocal, longueur = longueur });
                rapport.AppendLine($"  {modele} : sol à {surface - meilleurY:F0} m (irrégulier de {meilleurEcart:F1} m)");
            }
        }
        rapport.AppendLine($"Tunnels, arches et piliers : {parent.childCount} (dont {tunnels.Count} tunnels)");
        return tunnels;
    }

    // ---------- Décor ----------

    class Type
    {
        public string modele;
        public Material materiau;
        public Vector2 taille;
        public float suivrePente;     // 0 = droit, 1 = perpendiculaire au sol
        public float distance = 45f;
        public Color[] palette;
        public DonneesDecor.Modele donnees;
        public Vector3[] base_;       // points de la base (repère du modèle)
        public float hauteur;
    }

    static int flottantsCorriges, rejetes;

    // « supports » = le relief (le décor n'est posé que dessus) ; « tout » = relief + tunnels + arches (rien sous une arche).
    static DonneesDecor Disperser(Transform racine, Dictionary<string, Mesh> meshes, HashSet<Collider> supports, HashSet<Collider> tout, List<Tunnel> tunnels)
    {
        Material fixe = MateriauDecor("Decor_Fixe", 0f, 1f, false);
        Material plante = MateriauDecor("Decor_Plante", 0.12f, 1.3f, true);
        Material varech = MateriauDecor("Decor_Varech", 0.55f, 0.7f, true);
        Material eventail = MateriauDecor("Decor_Eventail", 0.06f, 0.9f, true);
        Material anemone = MateriauDecor("Decor_Anemone", 0.05f, 1.6f, false);
        Material fouet = MateriauDecor("Decor_Fouet", 0.18f, 0.9f, false);
        Material rocher = MateriauDecor("Decor_Rocher", 0f, 1f, false, true);

        Color C(string hex) { ColorUtility.TryParseHtmlString(hex, out Color c); return c; }
        Type T(string m, Material mat, float a, float b, float pente, float dist, params string[] cols) =>
            new Type { modele = m, materiau = mat, taille = new Vector2(a, b), suivrePente = pente, distance = dist, palette = cols.Select(C).ToArray() };
        var types = new Dictionary<string, Type>
        {
            ["branchuA"] = T("Corail_Branchu_A", fixe, 1.2f, 2.6f, 0.9f, 26f, "#F2668B", "#FF8C42", "#B57EDC", "#F7D046", "#FF5E5B"),
            ["branchuB"] = T("Corail_Branchu_B", fixe, 1.2f, 2.4f, 0.9f, 26f, "#F2668B", "#FFA552", "#9B5DE5", "#FEE440"),
            ["cerveau"] = T("Corail_Cerveau", fixe, 0.8f, 2.6f, 1f, 32f, "#D9C27E", "#B5CC6A", "#C9A0DC", "#E8A87C", "#8FBF9F"),
            ["table"] = T("Corail_Table", fixe, 1.2f, 3.0f, 0.8f, 38f, "#5FB3A1", "#A68A64", "#7FA36B", "#C08497"),
            ["eventail"] = T("Corail_Eventail", eventail, 1.3f, 2.8f, 0.6f, 26f, "#9B5DE5", "#E63946", "#F4A261", "#F15BB5"),
            ["doigts"] = T("Corail_Doigts", fixe, 1.0f, 2.2f, 0.9f, 34f, "#FEE440", "#C9A0DC", "#FF9F68", "#9ED8DB"),
            ["eponge"] = T("Eponge_Tubes", fixe, 1.0f, 2.4f, 0.8f, 38f, "#FF7F11", "#8E44AD", "#F9C80E", "#E84855"),
            ["anemone"] = T("Anemone", anemone, 1.2f, 2.4f, 1f, 24f, "#FF4FA3", "#FF8A3D", "#FFE5B4", "#7AE7C7"),
            ["champignon"] = T("Corail_Champignon", fixe, 1.0f, 2.2f, 1f, 26f, "#E9C46A", "#F4A6C0", "#9AD1D4", "#C3B1E1"),
            ["laitue"] = T("Corail_Laitue", fixe, 1.2f, 2.6f, 0.9f, 30f, "#9BC53D", "#E9B44C", "#5FA8D3", "#C5D86D"),
            ["fouet"] = T("Corail_Fouet", fouet, 1.0f, 2.2f, 0.7f, 32f, "#F94144", "#F3722C", "#F9C74F", "#FFFFFF"),
            ["bulles"] = T("Corail_Bulles", fixe, 1.2f, 2.4f, 1f, 24f, "#E0F2E9", "#F6E7CB", "#CDE7F0", "#F2D0E0"),
            ["cornes"] = T("Corail_Cornes", fixe, 1.5f, 3.2f, 0.9f, 34f, "#C9A66B", "#D4A373", "#A3B18A"),
            ["oursin"] = T("Oursin", fixe, 0.9f, 1.6f, 1f, 16f, "#2B2D42", "#3D1E6D", "#4A1C1C"),
            ["plume"] = T("PlumeDeMer", plante, 1.2f, 2.4f, 0.4f, 26f, "#FFB4A2", "#FFD6A5", "#E5989B", "#B5838D"),
            ["vers"] = T("VersTubes", fixe, 1.2f, 2.2f, 1f, 20f, "#4D96FF", "#FF6B6B", "#FFD93D", "#6BCB77"),
            ["varechGrand"] = T("Varech_Grand", varech, 1.0f, 2.0f, 0.15f, 45f, "#6B7F2A", "#7A6A2E", "#4F7A3A"),
            ["varechPetit"] = T("Varech_Petit", varech, 0.9f, 1.6f, 0.15f, 45f, "#6B8F3A", "#8A7A3E", "#3F7A4A"),
            ["herbier"] = T("Herbier", plante, 1.3f, 2.4f, 0.5f, 24f, "#4C9A2A", "#6AAF3D", "#3E8E5E"),
            ["algue"] = T("Algue_Touffe", plante, 1.2f, 2.4f, 0.7f, 25f, "#B23A48", "#D1495B", "#5C946E", "#8C5E58"),
            ["rocherA"] = T("Rocher_A", rocher, 0.4f, 1.6f, 0.8f, 55f, "#B8B6AC", "#A9ADA6", "#BFB5A2"),
            ["rocherB"] = T("Rocher_B", rocher, 0.4f, 1.6f, 0.8f, 55f, "#B5B2AA", "#A2A6A7", "#BCB09C"),
            ["rocherPlat"] = T("Rocher_Plat", rocher, 0.5f, 2.0f, 1f, 50f, "#B8B6AC", "#ABAEA8"),
            ["etoile"] = T("EtoileDeMer", fixe, 0.8f, 1.6f, 1f, 18f, "#FF6B35", "#E63946", "#457B9D", "#F4A261"),
            ["coquillage"] = T("Coquillage", fixe, 0.8f, 1.5f, 1f, 15f, "#F1E3D3", "#F4C2C2", "#E8D5B7"),
        };

        var donnees = AssetDatabase.LoadAssetAtPath<DonneesDecor>(CheminDonnees);
        if (donnees == null) { donnees = ScriptableObject.CreateInstance<DonneesDecor>(); AssetDatabase.CreateAsset(donnees, CheminDonnees); }
        donnees.modeles.Clear();
        foreach (var t in types.Values)
        {
            if (!meshes.TryGetValue(t.modele, out Mesh mesh)) { rapport.AppendLine($"[ATTENTION] Modèle {t.modele} absent du FBX"); continue; }
            t.donnees = new DonneesDecor.Modele
            {
                nom = t.modele, mesh = mesh, materiau = t.materiau, distanceMax = t.distance,
                meshLoin = meshes.TryGetValue(t.modele + "_Loin", out Mesh loin) ? loin : null, distanceLoin = 9f
            };
            donnees.modeles.Add(t.donnees);
            PreparerBase(t, mesh);
        }

        var hasard = new Random(Graine);
        float Alea() => (float)hasard.NextDouble();
        string Choisir(params (string type, float poids)[] choix)
        {
            float total = choix.Sum(c => c.poids), r = Alea() * total;
            foreach (var c in choix) { r -= c.poids; if (r <= 0f) return c.type; }
            return choix[choix.Length - 1].type;
        }
        Matrix4x4 versLocal = racine.worldToLocalMatrix; // DecorInstancie dessine dans le repère de la racine

        var coque = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).FirstOrDefault(r => r.name == "StylShip_Body");
        Bounds sousBateau = coque != null ? coque.bounds : new Bounds(Vector3.one * 9999f, Vector3.zero);
        sousBateau.Expand(new Vector3(-1f, 400f, -1f));
        flottantsCorriges = rejetes = 0;

        // Pose un élément : rayon vers le bas sur le vrai sol, penché selon la pente, base entièrement au contact.
        bool Poser(string cle, Vector3 depart, float tailleEnPlus = 1f, Transform collisions = null)
        {
            var t = types[cle];
            if (t.donnees == null) return false;
            if (sousBateau.Contains(new Vector3(depart.x, sousBateau.center.y, depart.z))) return false;
            if (!Sol(depart, 400f, supports, out RaycastHit hit)) return false;
            float echelle = Mathf.Lerp(t.taille.x, t.taille.y, Alea() * Alea()) * tailleEnPlus;
            Vector3 haut = Vector3.Slerp(Vector3.up, hit.normal, t.suivrePente).normalized;
            Quaternion rot = Quaternion.FromToRotation(Vector3.up, haut) * Quaternion.Euler(0f, Alea() * 360f, 0f);
            Vector3 pivot = hit.point;
            // Chaque point de la base doit être sur le sol ou dessous : on enfonce de l'écart le plus grand.
            float ecartMax = 0f;
            foreach (var b in t.base_)
            {
                if (!Ecart(pivot + rot * (b * echelle), supports, out float e)) return Rejeter();
                ecartMax = Mathf.Max(ecartMax, e);
            }
            if (ecartMax > 0.45f * t.hauteur * echelle + 0.05f) return Rejeter(); // sol trop accidenté : l'élément serait enterré
            if (ecartMax > 0.01f) flottantsCorriges++;
            pivot.y -= Mathf.Max(0f, ecartMax) + 0.02f * echelle;
            Matrix4x4 monde = Matrix4x4.TRS(pivot, rot, Vector3.one * echelle);
            t.donnees.copies.Add(versLocal * monde);
            Color c = t.palette[hasard.Next(t.palette.Length)];
            float v = 0.85f + Alea() * 0.3f;
            t.donnees.couleurs.Add(new Color(c.r * v, c.g * v, c.b * v, 1f).linear);
            if (collisions != null)
            {
                var col = new GameObject("Rocher");
                col.transform.SetParent(collisions, true);
                col.transform.SetPositionAndRotation(pivot, rot);
                col.transform.localScale = Vector3.one * echelle;
                col.isStatic = true;
                var mc = col.AddComponent<MeshCollider>();
                mc.sharedMesh = t.donnees.mesh;
                mc.convex = true;
            }
            return true;
        }
        bool Rejeter() { rejetes++; return false; }

        // Grille irrégulière (1,2 m) sur toute la zone de nage et son rebord.
        const float pas = 1.2f;
        float etendue = Mathf.Max(zoneNage.extents.x, zoneNage.extents.z) + 4f;
        Vector3 milieu = new Vector3(zoneNage.center.x, 0f, zoneNage.center.z);
        for (float gz = -etendue; gz <= etendue; gz += pas)
            for (float gx = -etendue; gx <= etendue; gx += pas)
            {
                Vector3 w = milieu + new Vector3(gx + (Alea() - 0.5f) * pas, surface + 50f, gz + (Alea() - 0.5f) * pas);
                if (!Sol(w, 400f, tout, out RaycastHit hit) || !supports.Contains(hit.collider)) continue; // sous une arche ou un tunnel : rien
                float prof = surface - hit.point.y;
                float pente = 1f - hit.normal.y;
                float x = w.x, z = w.z;
                if (pente > 0.5f)
                {
                    // Falaises entre les niveaux : éponges, gorgones, anémones, vers (de moins en moins en descendant).
                    if (prof < 55f && Alea() < (prof < 30f ? 0.3f : 0.15f))
                        Poser(Choisir(("eventail", 2f), ("eponge", 2f), ("anemone", 1.5f), ("fouet", 1.2f), ("vers", 1f), ("laitue", 0.8f), ("champignon", 0.6f)), w);
                    continue;
                }
                if (prof < 14f)
                {
                    // Centre : sable clair, massifs de corail, herbiers.
                    bool massif = Bruit(x, z, 13f, 90f, 12f) > 0.5f;
                    bool prairie = Bruit(x, z, 11f, 15f, 55f) > 0.57f;
                    if (massif && Alea() < 0.75f)
                        Poser(Choisir(("branchuA", 2.5f), ("branchuB", 2.5f), ("cerveau", 3f), ("table", 2f), ("doigts", 2f), ("eponge", 1.2f),
                                      ("anemone", 2f), ("champignon", 1.5f), ("laitue", 1.5f), ("bulles", 1.5f), ("cornes", 1.2f), ("vers", 0.8f),
                                      ("oursin", 0.8f), ("algue", 1f), ("etoile", 0.4f)), w);
                    else if (prairie && Alea() < 0.7f) Poser(Alea() < 0.9f ? "herbier" : "algue", w);
                    else if (Alea() < 0.13f) Poser(Choisir(("etoile", 2f), ("coquillage", 2.5f), ("algue", 2f), ("cerveau", 0.6f), ("oursin", 0.6f), ("rocherPlat", 0.8f)), w);
                }
                else if (prof < 30f)
                {
                    // Anneau à 20 m : forêts de varech, massifs de corail, rochers.
                    bool foret = Bruit(x, z, 24f, 70f, 30f) > 0.53f;
                    bool massif = Bruit(x, z, 12f, 33f, 81f) > 0.54f;
                    if (foret && Alea() < 0.42f) Poser(Alea() < 0.65f ? "varechGrand" : "varechPetit", w);
                    else if (massif && Alea() < 0.62f)
                        Poser(Choisir(("table", 2f), ("cerveau", 2f), ("branchuA", 1.5f), ("eventail", 1.5f), ("eponge", 2f), ("fouet", 1.5f),
                                      ("anemone", 1.5f), ("laitue", 1f), ("cornes", 1.5f), ("plume", 1f), ("rocherA", 1f)), w);
                    else if (Alea() < 0.1f) Poser(Choisir(("rocherA", 2f), ("rocherB", 2f), ("rocherPlat", 1f), ("algue", 1.5f), ("etoile", 1f), ("coquillage", 1f), ("oursin", 1f)), w);
                }
                else if (prof < 55f)
                {
                    // Grands plateaux à 42 m : peu de lumière ; éponges, gorgones, fouets, plumes de mer.
                    bool jardin = Bruit(x, z, 15f, 12f, 44f) > 0.52f;
                    if (jardin && Alea() < 0.45f)
                        Poser(Choisir(("eponge", 2.5f), ("eventail", 2f), ("fouet", 2.5f), ("plume", 2f), ("anemone", 1.2f), ("vers", 1f), ("oursin", 0.8f)), w);
                    else if (Alea() < 0.08f) Poser(Choisir(("rocherA", 2f), ("rocherB", 2f), ("rocherPlat", 1f), ("plume", 1f), ("eponge", 1f)), w);
                }
                else if (Alea() < 0.03f)
                    Poser(Choisir(("rocherA", 2f), ("rocherB", 2f), ("eponge", 1f), ("plume", 1f)), w);
            }

        // Dans les tunnels : rayons depuis l'axe, vers le bas (le sol sous la voûte).
        int dansTunnels = 0;
        foreach (var tu in tunnels)
            for (float s = -0.45f; s <= 0.45f; s += 0.03f)
            {
                Vector3 p = tu.t.position + tu.axe * (tu.longueur * s) + new Vector3((Alea() - 0.5f) * 2f, 1.5f, (Alea() - 0.5f) * 2f);
                if (Alea() < 0.7f && Poser(Choisir(("anemone", 2f), ("eponge", 2f), ("vers", 1.5f), ("oursin", 1f), ("champignon", 1f), ("etoile", 1f), ("coquillage", 1f), ("bulles", 1f)), p))
                    dansTunnels++;
            }

        // Gros rochers (2 à 5 m) avec collision, sur les flancs des pitons et le rebord.
        var collisions = Enfant(racine, "CollisionsRochers").transform;
        int gros = 0;
        for (int essai = 0; essai < 4000 && gros < 90; essai++)
        {
            Vector3 w = new Vector3(Mathf.Lerp(zoneNage.min.x, zoneNage.max.x, Alea()), surface + 50f, Mathf.Lerp(zoneNage.min.z, zoneNage.max.z, Alea()));
            if (!Sol(w, 400f, supports, out RaycastHit sol) || surface - sol.point.y > 55f) continue;
            if (Poser(Choisir(("rocherA", 1f), ("rocherB", 1f), ("rocherPlat", 0.5f)), w, 2.5f + Alea() * 2.5f, collisions)) gros++;
        }

        EditorUtility.SetDirty(donnees);
        rapport.AppendLine($"Décor : {donnees.NombreCopies} copies ({dansTunnels} dans les tunnels), {gros} gros rochers avec collision ; " +
                           $"{flottantsCorriges} enfoncés pour toucher le sol, {rejetes} refusés (sol trop accidenté)");
        foreach (var m in donnees.modeles) rapport.AppendLine($"  {m.nom} : {m.copies.Count}");
        return donnees;
    }

    // Points de la base d'un modèle (repère du modèle) : le centre et un anneau sur le bord du pied.
    static void PreparerBase(Type t, Mesh mesh)
    {
        var v = mesh.vertices;
        float minY = v.Min(p => p.y), maxY = v.Max(p => p.y);
        t.hauteur = Mathf.Max(0.01f, maxY - minY);
        var pied = v.Where(p => p.y < minY + Mathf.Max(0.02f, 0.08f * t.hauteur)).ToArray();
        float r = pied.Length > 0 ? pied.Max(p => new Vector2(p.x, p.z).magnitude) : 0.05f;
        var points = new List<Vector3> { new Vector3(0f, minY, 0f) };
        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.PI / 4f;
            points.Add(new Vector3(Mathf.Cos(a) * r * 0.9f, minY, Mathf.Sin(a) * r * 0.9f));
        }
        t.base_ = points.ToArray();
    }

    // Hauteur d'un point au-dessus du sol (négative s'il est enfoui). Faux si aucun sol sous lui.
    // Enfoui = un sol tourné vers le haut juste au-dessus de lui (rayon vers le haut, faces arrière comprises) ;
    // un plafond (voûte d'un tunnel) est tourné vers le bas et ne compte pas.
    static bool Ecart(Vector3 p, HashSet<Collider> supports, out float ecart)
    {
        bool avant = Physics.queriesHitBackfaces;
        Physics.queriesHitBackfaces = true;
        try
        {
            float dessus = float.MaxValue;
            foreach (var h in Physics.RaycastAll(p, Vector3.up, 3f, ~0, QueryTriggerInteraction.Ignore))
                if (supports.Contains(h.collider) && h.normal.y > 0.2f) dessus = Mathf.Min(dessus, h.distance);
            if (dessus < float.MaxValue) { ecart = -dessus; return true; }
        }
        finally { Physics.queriesHitBackfaces = avant; }
        if (Sol(p + Vector3.up * 0.02f, 12f, supports, out RaycastHit bas)) { ecart = bas.distance - 0.02f; return true; }
        ecart = 0f;
        return false;
    }

    // Premier point du sol (relief, tunnels, arches) sous « depart ».
    static bool Sol(Vector3 depart, float distance, HashSet<Collider> supports, out RaycastHit meilleur)
    {
        meilleur = default;
        float d = float.MaxValue;
        foreach (var h in Physics.RaycastAll(depart, Vector3.down, distance, ~0, QueryTriggerInteraction.Ignore))
            if (supports.Contains(h.collider) && h.distance < d) { d = h.distance; meilleur = h; }
        return d < float.MaxValue;
    }

    // ---------- Au loin ----------

    // Les îles d'Aaron s'arrêtaient à 6 m sous l'eau : leur base est prolongée (et élargie) jusqu'au fond.
    static void ProlongerIles(GameObject[] racines)
    {
        var iles = racines.FirstOrDefault(r => r.name == "IlesCotieres");
        if (iles == null) return;
        foreach (var mf in iles.GetComponentsInChildren<MeshFilter>(true))
        {
            Mesh courant = mf.sharedMesh;
            if (courant == null) continue;
            string nomOrigine = courant.name.Replace("_Socle", "");
            Mesh origine = courant;
            if (courant.name.EndsWith("_Socle"))
                origine = AssetDatabase.FindAssets($"{nomOrigine} t:Mesh").Select(AssetDatabase.GUIDToAssetPath)
                    .Select(AssetDatabase.LoadAssetAtPath<Mesh>).FirstOrDefault(m => m != null && m.name == nomOrigine) ?? courant;
            var v = origine.vertices;
            float minY = v.Min(p => p.y);
            Vector3 c = origine.bounds.center;
            float fond = (BasDesIles - mf.transform.position.y) / mf.transform.lossyScale.y;
            for (int i = 0; i < v.Length; i++)
            {
                if (v[i].y >= -2f) continue;
                float t = Mathf.InverseLerp(-2f, minY, v[i].y);
                float y = Mathf.Lerp(-2f, fond, t);
                float evase = 1f + 0.7f * Mathf.SmoothStep(0f, 1f, t);
                v[i] = new Vector3(c.x + (v[i].x - c.x) * evase, y, c.z + (v[i].z - c.z) * evase);
            }
            var m2 = Object.Instantiate(origine);
            m2.name = nomOrigine + "_Socle";
            m2.vertices = v;
            m2.RecalculateNormals();
            m2.RecalculateBounds();
            mf.sharedMesh = Sauver(m2, $"{DossierModeles}/{nomOrigine}_Socle.asset");
            rapport.AppendLine($"Île {mf.name} : base prolongée de {minY:F0} m à {BasDesIles:F0} m");
        }
    }

    static void PlacerRochersDuLarge(Transform racine, Dictionary<string, Mesh> meshes, Material matSol)
    {
        var parent = Enfant(racine, "RochersDuLarge").transform;
        var hasard = new Random(Graine + 3);
        var iles = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(r => r.transform.root.name == "IlesCotieres").Select(r => r.bounds).ToList();
        string[] modeles = { "RocherLarge_A", "RocherLarge_B", "RocherLarge_C" };
        int n = 0;
        for (int essai = 0; essai < 400 && n < 22; essai++)
        {
            float a = (float)hasard.NextDouble() * Mathf.PI * 2f;
            float d = Mathf.Lerp(150f, 290f, (float)hasard.NextDouble());
            Vector3 p = new Vector3(centre.x + Mathf.Cos(a) * d, surface, centre.z + Mathf.Sin(a) * d);
            if (zoneNage.Contains(new Vector3(p.x, zoneNage.center.y, p.z))) continue;
            if (iles.Any(b => { var e = b; e.Expand(60f); return e.Contains(new Vector3(p.x, b.center.y, p.z)); })) continue;
            if (parent.Cast<Transform>().Any(o => Vector3.Distance(o.position, p) < 45f)) continue;
            if (!meshes.TryGetValue(modeles[hasard.Next(modeles.Length)], out Mesh mesh)) continue;
            var go = Enfant(parent, mesh.name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            Rendu(go, matSol);
            float s = Mathf.Lerp(0.6f, 1.8f, (float)hasard.NextDouble());
            go.transform.SetPositionAndRotation(p, Quaternion.Euler(0f, (float)hasard.NextDouble() * 360f, 0f));
            go.transform.localScale = new Vector3(s, 1f, s); // largeur variable, la base reste au fond
            n++;
        }
        rapport.AppendLine($"Rochers du large : {n}");
    }

    // Brume de mer au-dessus de l'eau : le large se fond dans le ciel (les îles et rochers en silhouette).
    static void Brume()
    {
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = 0.0042f;
        RenderSettings.fogColor = new Color(0.66f, 0.8f, 0.85f);
        rapport.AppendLine("Brume : exponentielle² 0,0042 (≈ 30 % à 140 m, 80 % à 300 m)");
    }

    // Les murs invisibles de la zone de nage (LimitesNage d'Issa) s'arrêtaient à 45 m : prolongés jusqu'au fond.
    static void ProlongerMurs(WaterVolume eau)
    {
        if (eau == null) return;
        int n = 0;
        foreach (var b in eau.GetComponentsInChildren<BoxCollider>(true).Where(c => c.name == "LimitesNage"))
        {
            float haut = b.bounds.max.y, bas = BasDesIles;
            var t = b.transform;
            float sy = Mathf.Max(1e-4f, t.lossyScale.y);
            Vector3 centreMonde = b.bounds.center;
            centreMonde.y = (haut + bas) * 0.5f;
            Vector3 c = b.center;
            c.y = t.InverseTransformPoint(centreMonde).y;
            b.center = c;
            Vector3 taille = b.size;
            taille.y = (haut - bas) / sy;
            b.size = taille;
            PrefabUtility.RecordPrefabInstancePropertyModifications(b);
            n++;
        }
        rapport.AppendLine($"Murs de la zone de nage : {n} prolongés jusqu'à {BasDesIles:F0} m");
    }

    static Mesh Sauver(Mesh mesh, string chemin)
    {
        var existant = AssetDatabase.LoadAssetAtPath<Mesh>(chemin);
        if (existant == null) { AssetDatabase.CreateAsset(mesh, chemin); return mesh; }
        EditorUtility.CopySerialized(mesh, existant);
        EditorUtility.SetDirty(existant);
        return existant;
    }

    // ---------- Vérification (dans le repère utilisé par le jeu) ----------

    // Recalcule la place de chaque copie comme DecorInstancie (racine × copie) et vérifie que toute sa base touche le sol.
    static void Verifier()
    {
        var decor = Object.FindAnyObjectByType<DecorInstancie>();
        if (decor == null) { rapport.AppendLine("[ÉCHEC] Pas de DecorInstancie"); return; }
        var supports = new HashSet<Collider> { decor.transform.Find("Sol").GetComponent<MeshCollider>() };
        Physics.SyncTransforms();
        Matrix4x4 racine = decor.transform.localToWorldMatrix;
        int total = 0, flottants = 0;
        float pire = 0f;
        foreach (var m in decor.donnees.modeles)
        {
            var t = new Type();
            PreparerBase(t, m.mesh);
            for (int i = 0; i < m.copies.Count; i++)
            {
                Matrix4x4 monde = racine * m.copies[i];
                total++;
                float ecart = 0f;
                foreach (var b in t.base_)
                    if (Ecart(monde.MultiplyPoint3x4(b), supports, out float e)) ecart = Mathf.Max(ecart, e);
                if (ecart > 0.03f)
                {
                    flottants++; pire = Mathf.Max(pire, ecart);
                    if (flottants <= 12)
                    {
                        Vector3 pos = monde.GetColumn(3);
                        Sol(pos + Vector3.up * 0.5f, 20f, supports, out RaycastHit h);
                        rapport.AppendLine($"    flotte : {m.nom} en {pos} (échelle {monde.lossyScale.x:F1}), écart {ecart:F2} m, sol sous le pivot : {(h.collider != null ? h.collider.name : "aucun")}");
                    }
                }
            }
        }
        rapport.AppendLine(flottants == 0
            ? $"[OK] Vérification : les {total} copies touchent toutes le sol (aucun point de leur base à plus de 3 cm au-dessus)"
            : $"[ÉCHEC] Vérification : {flottants} copies sur {total} flottent (jusqu'à {pire:F2} m)");
    }

    // ---------- Captures ----------

    static void Captures()
    {
        var decor = Object.FindAnyObjectByType<DecorInstancie>();
        if (decor == null) return;
        var supports = new HashSet<Collider>(decor.GetComponentsInChildren<MeshCollider>().Where(c => !c.convex));
        Physics.SyncTransforms();
        rapport.AppendLine("Rendu (le casque voit aussi les côtés : compter environ ×1,3) :");
        var hasard = new Random(5);
        var relief = new HashSet<Collider> { decor.transform.Find("Sol").GetComponent<MeshCollider>() };
        float Y(Vector3 w) => Sol(new Vector3(w.x, surface + 50f, w.z), 400f, relief, out RaycastHit h) ? h.point.y : surface - 20f;
        // Un endroit plat de la zone de nage dont le sol est entre min et max m de profondeur.
        Vector3 Lieu(float min, float max)
        {
            for (int i = 0; i < 2000; i++)
            {
                var p = new Vector3(Mathf.Lerp(zoneNage.min.x + 15f, zoneNage.max.x - 15f, (float)hasard.NextDouble()), 0f,
                                    Mathf.Lerp(zoneNage.min.z + 15f, zoneNage.max.z - 15f, (float)hasard.NextDouble()));
                float prof = surface - Y(p);
                if (prof >= min && prof <= max) return new Vector3(p.x, surface - prof, p.z);
            }
            return zoneNage.center;
        }
        void Vue(string nom, Vector3 sol, float hauteur, float recul, float plongee, bool lampe = false)
        {
            Vector3 dir = Quaternion.Euler(0f, (float)hasard.NextDouble() * 360f, 0f) * Vector3.forward;
            var o = sol - dir * recul + Vector3.up * hauteur;
            o.y = Mathf.Min(Mathf.Max(o.y, Y(o) + 1.5f), surface - 1f);
            Brouillard(o.y);
            Vector3 cible = sol + dir * 6f + Vector3.down * plongee;
            // Lampe de plongée simulée (mêmes variables globales que LampePoche) : depuis l'œil, vers la cible.
            Shader.SetGlobalVector("_LampePosition", new Vector4(o.x, o.y - 0.3f, o.z, lampe ? 1f : 0f));
            Shader.SetGlobalVector("_LampeDirection", (cible - o).normalized);
            float cosExt = Mathf.Cos(27.5f * Mathf.Deg2Rad), cosInt = Mathf.Cos(16.5f * Mathf.Deg2Rad);
            Shader.SetGlobalVector("_LampeParams", new Vector4(1f / (18f * 18f), cosExt, 1f / (cosInt - cosExt), 4f * 1.6f));
            Shader.SetGlobalColor("_LampeCouleur", new Color(1f, 0.95f, 0.85f).linear);
            Capture(nom, o, cible, decor);
            Shader.SetGlobalVector("_LampePosition", Vector4.zero);
        }
        Vue("centre_9m.png", Lieu(7f, 11f), 3f, 6f, 1f);
        Vue("centre_9m_b.png", Lieu(7f, 11f), 4f, 8f, 1f);
        Vue("anneau_20m.png", Lieu(17f, 23f), 4f, 8f, 1f);
        Vue("anneau_20m_b.png", Lieu(17f, 23f), 5f, 10f, 1f);
        var plateau = Lieu(38f, 46f);
        int graine = hasard.Next();
        hasard = new Random(graine); Vue("plateau_42m.png", plateau, 3f, 7f, 1f);
        hasard = new Random(graine); Vue("plateau_42m_lampe.png", plateau, 3f, 7f, 1f, true);
        // Bord d'une marche : depuis le centre, on regarde l'anneau plus bas.
        Vue("marche_9_20m.png", Lieu(8f, 10f), 2f, 2f, 10f);
        Vue("marche_20_42m.png", Lieu(18f, 21f), 2f, 2f, 18f);
        var tunnel = decor.transform.Find("TunnelsEtArches")?.Cast<Transform>().FirstOrDefault(t => t.name.StartsWith("Tunnel"));
        if (tunnel != null)
        {
            var mf = tunnel.GetComponent<MeshFilter>().sharedMesh;
            Vector3 axe = tunnel.rotation * (mf.bounds.size.x > mf.bounds.size.z ? Vector3.right : Vector3.forward);
            float l = Mathf.Max(mf.bounds.size.x, mf.bounds.size.z);
            var o2 = tunnel.position - axe * l * 0.9f + Vector3.Cross(axe, Vector3.up) * 8f + Vector3.up * 3f;
            Brouillard(o2.y);
            Capture("tunnel_dehors.png", o2, tunnel.position, decor);
        }
        var champignon = decor.transform.Find("TunnelsEtArches")?.Cast<Transform>().FirstOrDefault(t => t.name.StartsWith("Champignon"));
        if (champignon != null)
        {
            var o3 = champignon.position + new Vector3(10f, 4f, 6f);
            Brouillard(o3.y);
            Capture("champignon.png", o3, champignon.position + Vector3.up * 4f, decor);
        }
        // Au-dessus de l'eau : depuis le pont, vers le large (brume, îles, rochers).
        var bateau = GameObject.Find("Bateau").transform.position;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = 0.0042f;
        RenderSettings.fogColor = new Color(0.66f, 0.8f, 0.85f);
        var pont = bateau + Vector3.up * 4f;
        Capture("horizon_ouest.png", pont, pont + new Vector3(-100f, 3f, 20f), decor, 75f, true);
    }

    // Brouillard de la plongée (comme UnderwaterEffect d'Issa : plus dense et plus sombre en profondeur, au plus sombre à 45 m).
    static void Brouillard(float y)
    {
        float f = Mathf.Pow(Mathf.Clamp01((surface - y) / ProfondeurNoire), 0.8f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = Color.Lerp(new Color(0.08f, 0.48f, 0.58f), new Color(0.008f, 0.035f, 0.08f), f);
        RenderSettings.fogDensity = Mathf.Lerp(0.035f, 0.22f, f);
    }

    static void Capture(string nom, Vector3 oeil, Vector3 cible, DecorInstancie decor, float fov = 75f, bool ciel = false)
    {
        var go = new GameObject("CamCapture");
        var cam = go.AddComponent<Camera>();
        cam.fieldOfView = fov;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 1000f;
        if (!ciel) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = RenderSettings.fogColor; }
        go.transform.SetPositionAndRotation(oeil, Quaternion.LookRotation(cible - oeil));
        DessinerPour(decor, cam);
        var rt = new RenderTexture(1280, 760, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(1280, 760, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1280, 760), 0, 0);
        File.WriteAllBytes(Path.Combine(Sortie, nom), tex.EncodeToPNG());
        RenderTexture.active = null;
        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(go);
    }

    // Dessine le décor pour la caméra de capture exactement comme DecorInstancie en jeu (racine × copie, distances, versions de loin).
    static void DessinerPour(DecorInstancie decor, Camera cam)
    {
        long triangles = 0; int copies = 0;
        Matrix4x4 racine = decor.transform.localToWorldMatrix;
        Vector3 oeil = cam.transform.position, avant = cam.transform.forward;
        var mpb = new MaterialPropertyBlock();
        var lot = new Matrix4x4[1023];
        var couleurs = new Vector4[1023];
        foreach (var m in decor.donnees.modeles)
        {
            foreach (bool loin in new[] { false, true })
            {
                Mesh mesh = loin ? m.meshLoin : m.mesh;
                if (mesh == null) continue;
                int n = 0;
                for (int i = 0; i < m.copies.Count; i++)
                {
                    Matrix4x4 monde = racine * m.copies[i];
                    Vector3 d = (Vector3)monde.GetColumn(3) - oeil;
                    float d2 = d.sqrMagnitude, r = m.mesh.bounds.extents.magnitude * monde.lossyScale.x;
                    if (d2 > m.distanceMax * m.distanceMax) continue;
                    if (d2 > r * r * 4f && Vector3.Dot(d, avant) < -r - 0.35f * Mathf.Sqrt(d2)) continue;
                    bool estLoin = m.meshLoin != null && d2 > m.distanceLoin * m.distanceLoin;
                    if (estLoin != loin) continue;
                    triangles += mesh.triangles.Length / 3; copies++;
                    lot[n] = monde;
                    couleurs[n] = m.couleurs[i];
                    if (++n == 1023) { Envoyer(mesh, n); n = 0; }
                }
                if (n > 0) Envoyer(mesh, n);
            }

            void Envoyer(Mesh mesh, int n)
            {
                mpb.SetVectorArray("_Couleur", couleurs);
                Graphics.DrawMeshInstanced(mesh, 0, m.materiau, lot, n, mpb, ShadowCastingMode.Off, false, 0, cam);
            }
        }
        rapport.AppendLine($"  vue {oeil} : {copies} copies, {triangles / 1000} k triangles de décor dessinés");
    }
}
