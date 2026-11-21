# Vérification de la scène 01_Bateau et scène démo (2026-11-20)

Vérification faite par Noah avec Claude Code. Unity a été lancé **en ligne de commande** (`-batchmode`) sur une copie
du projet, avec un script qui ouvre la scène, entre en mode Play, teste chaque système et prend des captures.
Seuls les fichiers de Noah ont été modifiés. Les problèmes des autres systèmes sont listés à la section 3, à corriger
par leur responsable.

---

## 1. Résultats

| # | Système | Responsable | Résultat |
|---|---|---|---|
| 1 | Bateau et téléportation | Aaron | **OK.** Les 3 zones (`PontArriere`, `PontCentral`, `PontAvantBabord`) sont atteignables avec le rayon courbe depuis le départ et depuis chaque zone. Arrivée à moins de 1 cm du point visé, aucun obstacle. Le bateau flotte (environ 4 cm) et le joueur le suit exactement. |
| 2 | Eau | Issa | **Fonctionne, mais s'affiche blanche** dans 01_Bateau : les textures URP nécessaires au shader sont désactivées (voir 3.1). Corrigé dans la scène démo. |
| 3 | Poissons | Nabil | **OK après correctif.** 15 poissons, tous sous la surface, chacun avec une hitbox (CapsuleCollider). La canne n'était pas reliée aux poissons (voir 2.1). Après correctif : le flotteur flotte (5 cm d'enfoncement) et un poisson arrive sur lui (18 cm). |
| 4 | Audio | Ayoube | **Fonctionne localement** : boucles mer et vent, mouettes, vagues, grincements, sons prendre/lâcher. Mais les `.meta` ne sont pas dans Git (voir 3.2). |
| 5 | Canne, arc, flèche, mains | Noah | **OK.** Les 3 objets sont sur le râtelier. Pris par chaque main, ils arrivent exactement sur le repère `PriseMain` (0 mm, 0°). Les 2 mains chargent, 11 os trouvés. L'alignement avec les vraies mains reste à tester au casque. |

Captures et rapport complet : `Logs/VerificationBateau/` (01_Bateau) et `Logs/VerificationDemo/` (scène démo).
Ce dossier n'est pas envoyé sur Git.

---

## 2. Changements faits (fichiers de Noah seulement)

### 2.1 Canne reliée aux poissons de Nabil
- **Problème :** `LiaisonCannePoissons` (script de Nabil) n'était sur aucune canne. Le menu de Nabil *6. Brancher la canne*
  ne l'ajoute qu'en mode Play. Sans elle, le flotteur coule et aucun poisson ne vient.
- `Assets/_Projet/Prefabs/Objets/CanneAPeche.prefab` : composant `LiaisonCannePoissons` ajouté (seul changement du fichier).
  Il apparaît donc aussi sur la canne du râtelier dans le prefab `Bateau`.
- `Assets/_Dev/Noah/Editor/CreerObjetsNoah.cs` :
  - *Créer canne à pêche* ajoute maintenant `LiaisonCannePoissons`.
  - Nouveau menu **Outils → Noah → Brancher la canne aux poissons (prefab existant)** : ajoute la liaison sans regénérer la canne.

> ⚠️ Ne pas relancer *Outils → Noah → Tout recréer* ou *Créer canne à pêche* sans prévenir Aaron : regénérer
> la canne change ses identifiants internes, et le support du râtelier (`RodStorage`) dans le prefab `Bateau`
> perd sa référence vers la canne.

### 2.2 Outil de vérification
- Nouveau `Assets/_Dev/Noah/Editor/VerifierSceneBateau.cs`. Il ne modifie et n'enregistre rien.
  - Menus **Outils → Noah → Vérifier la scène 01_Bateau** et **Vérifier la scène démo (Noah_Test)**.
  - Ligne de commande (Unity fermé, ou sur une copie du projet) :
    ```bash
    Unity -batchmode -projectPath . -executeMethod VerifierSceneBateau.LancerCLI \
          -verifScene Assets/_Projet/Scenes/01_Bateau.unity -verifSortie /chemin/sortie
    ```
    Code de sortie 0 = tout est OK, 2 = au moins un échec.
  - Ce qui est contrôlé :
    - Mode édition : scripts ou prefabs manquants, zones de téléportation (couches, colliders, inclinaison), eau (maillage, matériaux, textures URP), espèces de poissons, banque de sons, objets et mains de Noah.
    - Mode Play : flottement du bateau, rayon de téléportation simulé entre toutes les zones, téléportation réelle, poissons actifs et hitbox, flotteur posé dans la zone de nage, objets mis dans chaque main, sons joués, erreurs de la console.
    - Captures d'écran.

### 2.3 Scène démo : `Assets/_Dev/Noah/Noah_Test.unity`
- Nouveau `Assets/_Dev/Noah/Editor/CreerSceneDemoNoah.cs`, menu **Outils → Noah → Créer la scène démo (01_Bateau + correctifs)**.
- L'ancien contenu de `Noah_Test` (plan, cube, rig de test) est **remplacé** par une copie de `01_Bateau`. Les liens vers les
  prefabs sont gardés, donc la démo suit les mises à jour des prefabs de l'équipe.
- Correctifs appliqués **seulement dans la démo** (01_Bateau n'est pas touchée) :
  1. **Eau visible** : la caméra du joueur (`UniversalAdditionalCameraData`) demande *Depth Texture* et *Opaque Texture*.
  2. **Canne branchée aux poissons** (déjà fait par le prefab, ajouté au besoin).
  3. **Mains opaques** : matériau de peau `Assets/_Projet/Materials/MainJoueur.mat` (URP Lit) à la place du matériau
     bleu translucide du sample XR Hands (le sample *Hands Interaction Demo* n'est pas importé sur tous les postes).
  4. **Marche au joystick gauche** : `ContinuousMoveProvider` et `GravityProvider` actifs, `smoothMotionEnabled` coché sur la
     manette gauche. La manette droite garde la téléportation et la rotation par crans. (Dans 01_Bateau, Aaron a
     désactivé la marche pour ne garder que la téléportation.)
  5. **Caméra 0,5 m plus haute** : nouveau script `Assets/_Projet/Scripts/Joueur/HauteurCamera.cs` sur le XR Origin
     (champ `hauteurEnPlus`, modifiable dans l'Inspector). En mode Floor, XROrigin remet *Camera Offset* à 0 :
     le script réapplique le décalage à chaque image s'il a changé.
  6. **Bateau réduit** : le script mesure la hauteur du bastingage (rayons vers le bas le long des bords) et choisit
     l'échelle pour qu'il arrive à environ 1 m au-dessus du pont (limitée entre 0,5 et 1). Il place ensuite le bateau
     pour que le pont soit à environ 2,5 m de l'eau, avec une coque enfoncée entre 30 % et 60 % de sa hauteur (elle ne coule pas).
     La canne, l'arc et la flèche gardent leur taille réelle. Le joueur est replacé sur `PlayerSpawnPoint`.
  7. **Eau lointaine trouée** : avant, `EauHorizonJour` (un plan de 20 km, 12 cm sous l'eau d'Issa) passait sous `EauJour`
     et les deux shaders transparents se mélangeaient. Elle utilise maintenant le maillage `Assets/_Dev/Noah/EauHorizonTrouee.asset`,
     un grand plan avec un trou exactement à la place de l'eau d'Issa (200 × 200 m).
  8. **Poissons tout autour du bateau** : la zone de nage de Nabil entoure la coque avec 8 m de marge de chaque côté,
     et compte 20 poissons au lieu de 15. Nouveau script `Assets/_Dev/Noah/PoissonsHorsCoque.cs` : comme les poissons
     n'évitent pas les obstacles, il repousse hors de la coque ceux qui y entrent.
  9. **Le bateau flotte** : nouveau script `Assets/_Dev/Noah/FlottementDemo.cs`, à la place de `FlottementBateau`
     (Aaron, désactivé dans la démo seulement). Le bateau suit la hauteur de l'eau sous 4 points de la coque, plus une
     houle lente (20 cm sur 7 s, roulis 1,5°, tangage 0,8°), réglable dans l'Inspector. Le joueur suit le point du pont
     sous ses pieds, mais la caméra ne penche pas (moins de mal des transports).
- Profil de build `Assets/Settings/Build Profiles/Noah_Test.asset` : seule la scène démo est cochée.
  *Build And Run* avec ce profil installe la démo sur le casque.

- **Mesures dans la démo** : bastingage mesuré 2,3 m dans le modèle d'origine → échelle 0,5 (limite basse). Bateau de
  21,6 × 5,7 m, pont à 2,5 m de l'eau, quille à 1,35 m sous l'eau. Zone de nage 30 × 46 m autour du bateau (12 m de marge).
  Houle : 26 cm, inclinaison jusqu'à 1,4°. Le joueur reste sur le pont (0 cm d'écart), la caméra ne penche pas.
  La canne, l'arc et la flèche gardent leur taille réelle : ils dépassent un peu du râtelier, qui est réduit.
- **Résultat de la vérification de la démo : 0 échec.** La mer s'affiche (bleue, avec écume), les poissons
  entourent le flotteur (16 cm), le flotteur flotte (enfoncement médian 5 cm), les 3 zones de téléportation
  sont atteignables, les objets sont bien placés dans les deux mains.

### 2.4 Liste des fichiers touchés

| Fichier | Changement |
|---|---|
| `Assets/_Projet/Prefabs/Objets/CanneAPeche.prefab` | + composant `LiaisonCannePoissons` |
| `Assets/_Dev/Noah/Editor/CreerObjetsNoah.cs` | Canne générée avec la liaison + menu *Brancher la canne aux poissons* |
| `Assets/_Dev/Noah/Editor/VerifierSceneBateau.cs` (nouveau) | Outil de vérification (menus et ligne de commande) |
| `Assets/_Dev/Noah/Editor/CreerSceneDemoNoah.cs` (nouveau) | Création de la scène démo |
| `Assets/_Dev/Noah/Noah_Test.unity` | Remplacée par la démo (copie de 01_Bateau + correctifs, marche, caméra +0,5 m, bateau réduit et flottant, eau lointaine trouée, poissons autour) |
| `Assets/_Projet/Scripts/Joueur/HauteurCamera.cs` (nouveau) | Monte la caméra du joueur (utilisé dans la démo) |
| `Assets/_Dev/Noah/FlottementDemo.cs` (nouveau) | Flottement du bateau de la démo |
| `Assets/_Dev/Noah/PoissonsHorsCoque.cs` (nouveau) | Les poissons ne traversent pas la coque |
| `Assets/_Dev/Noah/EauHorizonTrouee.asset` (nouveau) | Maillage de l'eau lointaine avec un trou pour l'eau d'Issa |
| `Assets/_Projet/Materials/MainJoueur.mat` (nouveau) | Peau opaque des mains (URP Lit), utilisée seulement dans la démo |
| `Assets/Settings/Build Profiles/Noah_Test.asset` | Seule la scène démo est cochée |
| `AGENTS.md`, `docs/AI_USAGE.md`, `docs/VERIFICATION_BATEAU.md` | Documentation |

Les autres fichiers modifiés dans `git status` (01_Bateau, XR Origin Mains, CreerMains.cs, IntegrerSceneBateauAaron.cs,
ProjectSettings, OpenXR…) existaient **avant** cette séance et ne viennent pas de ces changements.

---

### 2.5 Poissons qui s'accrochent mal à la canne (correctifs, pas encore testés au casque)
- `Assets/_Projet/Scripts/Objets/CanneAPeche.cs` : quand le flotteur est dans l'eau, une ligne tendue le fait glisser
  sur l'eau vers la canne au lieu de le soulever. Avant, un tour de moulinet ou le bateau qui monte sortait le
  flotteur de l'eau, et les poissons qui arrivaient s'enfuyaient. Il ne sort de l'eau qu'en fin de moulinage.
  Ce changement s'applique aussi dans 01_Bateau (script de la canne).
- `Assets/_Dev/Noah/PoissonsHorsCoque.cs` : ne repousse plus un poisson qui va vers l'appât ou le mord (un flotteur
  tombé près de la coque était inaccessible).
- Scène démo : zone de nage élargie à 12 m autour de la coque (30 × 46 m) pour qu'un lancer normal tombe dedans.

## 3. Problèmes à corriger par les autres membres

### 3.1 Eau blanche : textures URP désactivées (Issa / groupe)
Le shader `Custom/URP_OceanWater` lit la profondeur (`SampleSceneDepth`) et l'image opaque (`SampleSceneColor`).
Les deux assets URP (`Assets/Settings/Project Configuration/Performance URP Config.asset` et `Quality URP Config.asset`)
ont *Depth Texture* et *Opaque Texture* décochés. Résultat : la mer est un plan blanc uniforme.
Avec les deux options activées, la mer s'affiche correctement (captures `03` et `03b`).
**À décider en groupe** (réglage partagé, coût en performance sur le Quest) :
- soit cocher les deux options dans `Performance URP Config` ;
- soit les activer seulement sur la caméra du joueur dans les vraies scènes (comme dans la démo).

### 3.2 Audio : fichiers `.meta` absents de Git (Ayoube)
Le commit `5b1806c` contient les `.wav` et les scripts audio, mais **aucun `.meta`**, ni `Audio/Resources/BanqueSons.asset`
ni `Prefabs/Decor/AmbianceSonore.prefab`. Chaque poste crée donc ses propres identifiants, et les références
(banque de sons, prefab) cassent chez les autres. **Ayoube doit envoyer ses `.meta`** (avec `git add -A`)
avant que quelqu'un d'autre n'envoie les siens.

Aussi : la banque contient `ArcTir`, `CanneLancer`, `Moulinet`, `TouchePoisson`, `PoissonAttrape`…, mais aucun script
du jeu ne les joue encore (seuls l'ambiance et prendre/lâcher sont branchés).

### 3.3 Hauteur du pont (Aaron / Nabil)
Le pont est à environ 6,1 m au-dessus de l'eau (le bout de la canne à environ 8,5 m). Quelques tours de moulinet sortent le flotteur
de l'eau, et si le poisson n'est pas encore épuisé, la tension passe au maximum et le fil casse après 0,7 s.
Le bord de la zone de nage est à environ 2 m du bastingage bâbord : il faut aller au bord bâbord pour pêcher.

### 3.4 Petits points
- Le tag `Water Volume` (utilisé par `FloatingObject` d'Issa) n'existe pas dans *Tags and Layers*. Sans effet pour
  l'instant (aucun `FloatingObject` dans la scène). L'ajouter = changement de `ProjectSettings`, prévenir le groupe.
- Unity modifie tout seul `OpenXRPackageSettings.asset`, `ProjectSettings.asset` et `UnityConnectSettings.asset` :
  ne pas les envoyer sans raison (voir `AGENTS.md`).
- Lancer Unity en ligne de commande pendant que l'éditeur est ouvert arrête le processus *IL Post Processing* de
  l'éditeur ; il se relance tout seul à la compilation suivante.
