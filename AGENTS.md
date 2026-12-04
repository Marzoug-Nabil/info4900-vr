# AGENTS.md

Point de départ pour comprendre le projet, que tu sois un membre de l'équipe ou un assistant IA.
Lis ce fichier en premier. Les détails sont dans les documents listés à la section 3.

---

## 1. Le projet

- **Cours :** INFO4900 – Réalité virtuelle et technologies immersives, Université de Moncton.
- **Jeu :** *Aventure de pêche*, une application VR pour le **Meta Quest 3**.
- **Équipe :** Noah (gestion de projet et intégration), Issa, Aaron, Nabil, Ayoube.

### Déroulement du jeu

| Scène | Fichier | Contenu |
|---|---|---|
| 1. Sur le bateau | `Assets/_Projet/Scenes/01_Bateau.unity` | Tutoriel (bouger, ramasser), pêche à la canne ou à l'arc jusqu'à un objectif de poissons. Un bateau arrive, prend les poissons et donne une combinaison de plongée. |
| 2. Sous l'eau | `Assets/_Projet/Scenes/02_SousLeau.unity` | Attraper des poissons avec les mains, un filet ou un harpon. Victoire quand la quantité est atteinte. |

### Jalons

| Jalon | Date |
|---|---|
| 1. Cadrage | 2026-11-13 |
| 2. Prototype XR | 2026-11-20 |
| 3. Développement principal | 2026-11-27 |
| 4. Intégration et validation | en continu |
| 5. Version finale | 2026-12-04 |

### Qui fait quoi (Jalon 2)

| Membre | Tâche | Dossier de prefabs |
|---|---|---|
| Issa | Système d'eau | `Prefabs/Eau/` |
| Aaron | Bateau, points clés, **intégration des vraies scènes** | `Prefabs/Bateau/`, `Scenes/` |
| Noah | Objets du joueur : canne, arc, filet, harpon | `Prefabs/Objets/` |
| Nabil | Poissons : modèles, comportement, hitbox | `Prefabs/Poissons/` |
| Ayoube | Décor (ciel, arrière-plan), effets sonores | `Prefabs/Decor/`, `Audio/` |

---

## 2. Technique

| Élément | Version |
|---|---|
| Unity | **6000.3.25f1** (ne pas changer de version) |
| Rendu | URP 17.3 |
| XR | OpenXR + XR Interaction Toolkit **3.5.1**, XR Hands |
| Entrées | Input System 1.20 |
| Cible | Android (Meta Quest 3), 72 Hz |

- Les matériaux doivent utiliser **URP** (`Universal Render Pipeline/Lit` ou `Unlit`). Un matériau Standard apparaît rose.
- XRI 3 : les interactables sont dans `UnityEngine.XR.Interaction.Toolkit.Interactables` et les interactors dans `...Interactors`.
- Sous Linux, Quest Link ne fonctionne pas : pour tester, il faut faire un build Android (*Build And Run*).

---

## 3. Où trouver quoi

### Documents

| Fichier | Contenu |
|---|---|
| `AGENTS.md` | Ce fichier : vue d'ensemble (lu automatiquement par les assistants IA ; `CLAUDE.md` pointe ici) |
| `README.md` | Présentation officielle du projet (livrable du cours) |
| `docs/GUIDE_DEBUTANT.md` | Installation, travail quotidien, Asset Store, tests dans le casque, problèmes fréquents |
| `docs/STRUCTURE.md` | Arborescence des dossiers, règles Git, conventions de noms |
| `docs/ROLES.md` | Rôle de chaque membre et responsabilités détaillées |
| `docs/PRESENTATION.md` | Plan de la présentation de 15 minutes : diapos, clips à filmer, vidéo démo |
| `docs/meetings/` | Comptes rendus de réunion (`TEMPLATE.md` comme modèle) |
| `docs/architecture/` | Schémas d'architecture |
| `docs/VERIFICATION_BATEAU.md` | Vérification de 01_Bateau (2026-11-20) : résultats, changements, problèmes à corriger |
| `docs/NAGE_FLUIDE.md` | Branche `nage-fluide` : nouvelle nage par la physique des fluides et tout ce qui change par rapport à `main` |
| `docs/AI_USAGE.md` | **Registre obligatoire** de chaque utilisation importante de l'IA |
| `CREDITS.md` | **Registre obligatoire** de chaque ressource externe (modèles, sons, code…) |

### Dossiers Unity

```
Assets/
├── _Projet/            ← le jeu final
│   ├── Scenes/         ← 01_Bateau, 02_SousLeau (Aaron seulement)
│   ├── Prefabs/<Catégorie>/
│   ├── Scripts/        ← scripts du jeu (Objets/ = canne, arc, flèche)
│   ├── Materials/  Models/  Audio/
├── _Dev/<Nom>/         ← scène de test perso de chaque membre (<Nom>_Test.unity)
├── ThirdParty/         ← assets externes (à privilégier pour les nouveaux packs)
├── Free medieval weapons/  ← pack Asset Store (modèles de l'arc et des flèches)
└── Samples/, VRTemplateAssets/, XR/, XRI/, Settings/, TextMesh Pro/  ← template VR, ne pas modifier
```

### Code existant

| Fichier | Rôle |
|---|---|
| `_Projet/Scripts/Objets/CanneAPeche.cs` | Canne : tige qui plie (aussi sous la tension de la ligne), lancer par le geste (élan arrière puis avant, ou coup franc vers l'avant, sans bouton, relance possible sans mouliner), ligne en corde simulée (Verlet), moulinet à tourner avec l'autre main, flotte si elle tombe à l'eau. Position neutre (début du jeu, ligne ramenée sans poisson, canne ramassée avec la ligne hors de l'eau) : flotteur remonté au bout, le premier coup vers l'avant lance. Seule une main compte : le support du râtelier ne lance pas la canne et ne peut pas attraper la manivelle |
| `_Projet/Scripts/Objets/BoutonReinitialiser.cs` | Bouton rouge à côté du râtelier (01_Bateau) : remet canne, arc, flèches et crochet à leur place de départ (objet tenu lâché, retour dans son support, ligne rentrée). Placé par **Outils → Noah → Bouton de réinitialisation des objets (01_Bateau)** (`_Dev/Noah/Editor/BoutonReinitialiserNoah.cs`, captures dans `Logs/Bouton`) |
| `_Dev/Noah/Editor/TesterCanneNoah.cs` | Menu **Outils → Noah → Tester la canne et le bouton de réinitialisation** (ou `-executeMethod TesterCanneNoah.LancerCLI`) : canne au neutre au début, premier coup vers l'avant qui lance, bouton, ligne restée sur le pont ; rapport dans `Logs/TestCanne` |
| `_Dev/Noah/Editor/TesterPoissonsNoah.cs` | Menu **Outils → Noah → Tester la quantité de poissons** (ou `-executeMethod TesterPoissonsNoah.LancerCLI`) : poissons par zone, répartition en profondeur, au moins 8 poissons attrapables à portée au point de pêche ; rapport dans `Logs/TestPoissons` |
| `_Dev/Noah/Editor/PoissonsProfondsNoah.cs` + `_Projet/Shaders/Lueur.shader` | Menu **Outils → Noah → Poissons des grands fonds (crabe doré, baudroie lumineuse)** : espèce `Espece_CrabeDore` (100 $, prefab `Poisson_CrabeDore` aux matériaux dorés), lueur qui pulse au bout de l'antenne de la baudroie (accrochée à l'os de l'antenne). À lancer avant *Intégrer les poissons* ; captures dans `Logs/PoissonsProfonds` |
| `_Dev/Noah/Editor/ArgentCaisseNoah.cs` | Menu **Outils → Noah → Argent au-dessus de la caisse (01_Bateau)** : montant du portefeuille (`AffichageArgent`) au-dessus de la caisse de dépôt. L'argent est aussi affiché en haut du menu pause (`MenuPause`) |
| `_Projet/Scripts/Tresor/` | Trésor caché : `CleTresor` (clé à 2000 $ sur sa caisse comme la bouteille ; achetée, elle va sur la hanche droite comme le filet), `Tresor` (coffre au fond du trou bleu, ~84 m : lumière, halo, étincelles et son généré qui augmentent quand on approche ; la clé dans la serrure l'ouvre), `EcranVictoire` (tout blanc, « Félicitations, vous avez trouvé le trésor ! », bouton Recommencer), `BoussoleTresor` (montre : temps plus petit en haut, flèche et distance vers le trésor) |
| `_Dev/Noah/Editor/CreerTresorNoah.cs` | Menus **Outils → Noah → Trésor caché : importer les modèles** (Blender `Modeles_Blender/` → `_Projet/Models/Tresor/`, matériaux URP) et **… : installer dans 01_Bateau**, **… : placer le coffre dans le trou bleu**, **… : affiche du coffre et flèche de la montre**, **… : jouer l'ouverture du coffre** (`MontrerTresorNoah`, sans clé ni casque) (prefabs `_Projet/Prefabs/Tresor/`, nouveau modèle de la montre dans `MontrePlongee.prefab`, ancien visuel désactivé). Test : **Outils → Noah → Tester le trésor caché** (`TesterTresorNoah`, rapport et captures dans `Logs/TestTresor`) |
| `Modeles_Blender/` (hors de Assets) | Source Blender du coffre, de la clé et de la montre (`Coffre_Cle_Montre.blend`) et leurs FBX |
| `_Projet/Scripts/Objets/Arc.cs` | Arc : encoche, tension de la corde, tir |
| `_Projet/Scripts/Objets/Fleche.cs` | Flèche à corde : vol, se plante dans les surfaces (et suit ce qu'elle a touché), continue 5-7 m sous l'eau puis coule (~2,4 m/s) ; harponne les poissons (règles de `PriseCrochet`, poisson qui pend à la pointe, raté = elle le traverse) ; reliée par une corde à la main qui a tiré. Grip fermé + coup sec vers soi : elle revient (queue en premier) et on la rattrape en gardant le grip fermé, sinon elle pend sous la main |
| `_Projet/Scripts/Poissons/PriseCrochet.cs` | Règles communes du crochet à main (`CrochetMain`) et de la flèche : chance selon la rareté, poisson épuisé au bout de la ligne, poisson qui pend par la bouche |
| `_Dev/Noah/Editor/AmenagerBateauNoah.cs` | Menu **Outils → Noah → Affiches et téléportation du dépôt (01_Bateau)** : tableau des prix et tutoriel deux fois plus grands, affiche de la bouteille d'oxygène (vraies valeurs lues dans la scène), `DestinationDepot` 20 % plus près de la caisse. Relançable ; captures dans `Logs/AmenagerBateau` |
| `_Dev/Noah/Editor/CreerFondMarinNoah.cs` | Menu **Outils → Noah → Créer le fond marin (01_Bateau)** : remplace le fond d'Aaron (désactivé : `FondMarin_Aaron`) par des niveaux à la Subnautica : centre ~9 m, anneau ~20 m, grands plateaux ~42 m, gouffre ~110 m (canyons, trou bleu, au large) ; tunnels, arches, piliers en champignon ; ~6 400 éléments de décor posés par lancer de rayons et vérifiés ; îles prolongées, rochers du large, brume, murs de nage jusqu'au fond ; assombrissement de la plongée au plus fort à 45 m. Relance ensuite *Intégrer les poissons*. Rapport et captures dans `Logs/FondMarin` |
| `_Dev/Noah/Blender/CreerFondMarin_Modeles.py` | Script Blender des 25 modèles du décor marin (+ versions simplifiées `_Loin`), des tunnels, arches et rochers du large : `_Projet/Models/FondMarin/FondMarin_Modeles.fbx`. Couleurs de sommet : ombrage (RVB) et ondulation (A) |
| `_Projet/Scripts/Decor/DecorInstancie.cs` + `_Projet/Shaders/FondMarin*.shader` | Rendu du décor marin : seulement ce qui est proche et devant la caméra, version simplifiée au-delà de 9 m ; `facteurDistance` pour alléger. Shaders légers avec caustiques, brouillard et stéréo |
| `_Dev/Noah/Editor/TesterMainsNoah.cs` | Menu **Outils → Noah → Tester l'option droitier - gaucher** : propulseur et montre sur des poignets opposés, qui changent avec l'option |
| `_Dev/Noah/Editor/TesterFlecheNoah.cs` | Menu **Outils → Noah → Tester la flèche sur les poissons** (ou `-executeMethod TesterFlecheNoah.LancerCLI`) : profondeur atteinte, poisson harponné qui pend, poisson raté traversé ; rapport dans `Logs/TestFleche` |
| `_Projet/Scripts/Objets/ViseurArc.cs` | Viseur de l'arc (ajouté tout seul par `Arc`) : trajectoire prédite pendant la tension, cercle au point d'impact (surface de l'eau ou objet), suite du trajet sous l'eau |
| `_Projet/Scripts/Objets/CordeSimulee.cs` | Corde simulée réutilisable (Verlet) : utilisée par la flèche, même méthode que la ligne de la canne |
| `_Projet/Scripts/Objets/PropulseurPoignet.cs` | Propulseur de poignet (gauche avec le bouton X pour un droitier, droit avec le bouton A pour un gaucher : `Lateralite`) : dans l'eau, bouton gardé = jet à 2,7 m/s (4,05 m/s une fois la bouteille d'oxygène achetée) vers où pointe la main, bulles, son généré par le code. Prefab généré par *Outils → Noah → Créer propulseur de poignet* |
| `_Projet/Scripts/Eau/NageFluide.cs` | Nage avec élan (01_Bateau et scène démo) : flottaison en surface et quasi neutre en profondeur, on avance à l'opposé du geste (aussi avec un objet dans la main), vitesse des manettes donnée par le casque. Voir `docs/NAGE_FLUIDE.md` |
| `_Projet/Scripts/Haptique.cs` | Vibration des manettes |
| `_Projet/Scripts/Joueur/Lateralite.cs` | Option « Main » du menu pause (Droitier, Gaucher) : droitier = propulseur au poignet gauche et montre au poignet droit, gaucher = inversé. Ajoutée toute seule au XR Origin |
| `_Projet/Scripts/Joueur/LampePoche.cs` | Lampe de plongée au poignet de la montre, donnée avec la bouteille : s'allume seule sous 5 m, bouton B/Y. Vraie lumière URP (poissons, bateau) + variables globales `_Lampe*` pour les shaders du fond. Installée par `MontrePlongee` |
| `_Projet/Scripts/Poissons/OptimiseurPoissons.cs` | S'installe tout seul : met en pause (rendu, animation, comportement) les poissons à plus de 40 m de la caméra, pour en avoir ~500 sur le Quest |
| `_Projet/Scripts/Joueur/VignetteConfort.cs` | Option « Vignette » du menu pause (Aucune, Faible, Forte) : assombrit les bords de la vue quand le joueur est déplacé (nage, propulseur, joystick), avec le maillage TunnelingVignette du sample XRI |
| `_Dev/Noah/Editor/IntegrerNageBateauNoah.cs` | Menu **Outils → Noah → Installer nage fluide, propulseur et menu pause dans 01_Bateau** : NageFluide (NageJoueur/BrasseJoueur désactivés), fond solide, propulseur, menu pause (Téléportation par défaut), vignette, poissons de Nabil. Menu à part **Intégrer les poissons de Nabil dans 01_Bateau** : toutes les espèces, ~2 580 poissons, ~25 % près du bateau (100 autour de la coque, 140 devant le point de pêche `PechePointDePeche`, 14 à moins de 4 m pour la canne et l'arc `PecheSurface`, jamais moins de 8) et ~75 % étalés : 8 × 8 cases sur toute la zone de nage (`PecheCarte_i_j`, jusqu'à 70 m) et ~910 dans les grands fonds (`PecheProfond_i_j` : eau de plus de 25 m, jusqu'à 130 m). Espèces à 100 $ et plus, baudroie, crabe doré et versions dorées / albinos : grands fonds seulement ; retire `AppatTest`, zone autour de la coque à profondeur automatique, `PoissonsHorsCoque`. Relançables sans doublons |
| `_Projet/Scripts/Objets/PhysiqueObjetLong.cs` | Physique d'un objet long tenu (crochet), la même que la canne : seule la poignée cogne quand il est tenu, chute réaliste quand on le lâche |
| `_Dev/Noah/Editor/AmeliorerCrochetNoah.cs` | Le crochet court (`CrochetCourt`, 55 cm) est le crochet du jeu. Menu **Outils → Noah → Améliorer le crochet (CrochetCourt)** : modèle Blender, prise dans la paume, aura, `PhysiqueObjetLong`. À relancer si le menu d'Issa regénère le crochet court. Menu **Crochet court seul dans 01_Bateau** : retire le grand crochet de Nabil de la scène |
| `_Dev/Noah/Blender/CreerCrochet_Modele.py` | Script Blender du modèle du crochet (`_Projet/Models/Objets/Crochet_Modele.fbx`, 1 854 triangles, avec repères ; couleurs reprises par le menu Améliorer le crochet). Lancer : `blender -b --factory-startup -P Assets/_Dev/Noah/Blender/CreerCrochet_Modele.py` |
| `_Projet/Scripts/Objets/RestePose.cs` | L'objet reste où il est placé (ex. appuyé contre le mur) jusqu'à ce qu'on le prenne, puis retombe normalement |
| `_Projet/Scripts/Joueur/MainVirtuelle.cs` | Main 3D qui remplace la manette : doigts pliés selon grip, gâchette et pouce ; les objets attrapés viennent dans la paume (repère `PriseMain`) et prennent leur pose |
| `_Projet/Scripts/Joueur/PoseMain.cs` | Pose des doigts pour un objet tenu. À mettre sur le même GameObject que l'interactable. Le point de prise de l'objet : Z = axe de la poignée, Y = dos de la main |
| `_Projet/Scripts/Joueur/Surbrillance.cs` + `_Projet/Shaders/Aura.shader` | Aura lumineuse sur l'objet visé par une main (matériau `_Projet/Materials/Aura.mat`) |
| `_Dev/Noah/Editor/CreerMains.cs` | Menus **Outils → Noah** : *Ajouter les mains virtuelles* (installe les mains dans le XR Origin et crée le prefab `_Projet/Prefabs/Joueur/XR Origin Mains`) et *Afficher les mains sur l'objet sélectionné* (aperçu des poses) |
| `_Dev/Noah/Editor/CreerObjetsNoah.cs` | Menu **Outils → Noah** : regénère les prefabs `CanneAPeche`, `Arc` et `Fleche`, et les place debout contre le mur de la scène (objet `Mur` ou `Cube`) avec 10 flèches. *Brancher la canne aux poissons (prefab existant)* ajoute `LiaisonCannePoissons` sans regénérer |
| `_Dev/Noah/Editor/VerifierSceneBateau.cs` | Menus **Outils → Noah → Vérifier la scène…** (ou ligne de commande `-executeMethod VerifierSceneBateau.LancerCLI`) : teste téléportation, eau, poissons, canne, mains et sons en mode Play, rapport et captures dans `Logs/` |
| `_Dev/Noah/Editor/CreerSceneDemoNoah.cs` | Menu **Outils → Noah → Créer la scène démo** : copie `01_Bateau` dans `Noah_Test` et y applique les correctifs (eau, canne, mains), la marche au joystick, la caméra à la vraie hauteur du joueur, un bateau réduit qui flotte (`_Dev/Noah/FlottementDemo.cs`), l'eau lointaine trouée et les poissons autour de la coque (`_Dev/Noah/PoissonsHorsCoque.cs`) |
| `_Projet/Scripts/Joueur/ReinitialiserScene.cs` | Bouton Menu (☰) de la manette gauche gardé 0,6 s (ou R au clavier) : recharge la scène. Ajouté tout seul dans `Noah_Test` |
| `_Projet/Scripts/Joueur/HauteurCamera.cs` | Sur le XR Origin : monte la caméra de `hauteurEnPlus` mètres (réappliqué même en mode Floor) |
| `_Projet/Models/Objets/` | Modèles Blender de la canne (`Canne_Modele.fbx` : manche, moulinet, manivelle, anneaux, repères) et du flotteur, textures bois |

> Les prefabs `CanneAPeche`, `Arc`, `Fleche` et `PropulseurPoignet` sont **générés** par le menu *Outils → Noah*. Pour les modifier, change `CreerObjetsNoah.cs`, pas le prefab : sinon le prochain lancement du menu écrase tes changements.

---

## 4. Façon de travailler

1. Chacun travaille dans **sa scène de test** : `Assets/_Dev/<Nom>/<Nom>_Test.unity`.
2. Ce qui marche devient un **prefab** dans `Assets/_Projet/Prefabs/<Catégorie>/`.
3. **Seul Aaron modifie les vraies scènes**, en y plaçant les prefabs.
4. Si tu modifies `ProjectSettings/` (tags, layers, physique) ou `Packages/` (ajout d'un package), **préviens le groupe**.

### Conventions
- Noms en **français**, en PascalCase : `CanneAPeche.cs`, `PoissonComportement.cs`, `Fleche.prefab`.
- Un script par fichier, et le nom de la classe = le nom du fichier.
- Commentaires courts en français.

---

## 5. Sauvegarder son travail (Git)

Tout le monde travaille sur la branche `main`.

**Avant de commencer :**
```bash
git pull
```

**Pour envoyer son travail :**
1. Dans Unity : **Ctrl+S**, puis **File → Save Project**. Vérifier qu'il n'y a **aucune erreur rouge** dans la Console.
2. Dans le terminal :
   ```bash
   git status
   ```
3. Si `ProjectSettings/ProjectSettings.asset` ou `ProjectSettings/UnityConnectSettings.asset` apparaissent alors que tu n'as changé **aucun réglage** (Unity les modifie tout seul après un build), annule-les :
   ```bash
   git restore ProjectSettings/ProjectSettings.asset ProjectSettings/UnityConnectSettings.asset
   ```
4. Envoyer :
   ```bash
   git add -A
   git commit -m "ce que j'ai fait"
   git pull
   git push
   ```

**À savoir :**
- Chaque fichier de `Assets/` a un **`.meta`**, qui contient son identifiant. Il faut **toujours l'envoyer avec le fichier**, sinon les références cassent chez les autres. `git add -A` s'en occupe.
- Les gros fichiers (`.fbx`, `.png`, `.wav`…) passent par **Git LFS**. Il faut avoir fait `git lfs install` une fois.
- Ne jamais envoyer `Library/`, `Temp/`, `Logs/`, `Builds/` ni les `.apk`. Le `.gitignore` les bloque déjà.
- Si `git pull` affiche **CONFLICT** : faire `git merge --abort`, puis demander à Noah.

### Ajouter un asset externe (Asset Store, etc.)
1. Importer seulement ce qui sert. Mettre de préférence le pack dans `Assets/ThirdParty/<NomDuPack>/`, en le déplaçant **dans Unity**.
2. Si c'est rose : *Window → Rendering → Render Pipeline Converter → Material Upgrade*.
3. Ajouter une ligne dans `CREDITS.md`.
4. Envoyer le pack **avec tous ses `.meta`**.

---

## 6. Règles pour les assistants IA

- **Lire ce fichier et `docs/STRUCTURE.md`** avant de modifier le projet.
- **Ne pas écrire à la main les fichiers `.unity`, `.prefab` ou `.asset`**, sauf pour un changement trivial. Pour créer ou modifier des objets, écrire un **script d'éditeur** (dans un dossier `Editor/`) que l'utilisateur lance depuis un menu Unity. Exemple : `_Dev/Noah/Editor/CreerObjetsNoah.cs`.
- **Ne pas déplacer, renommer ou supprimer un fichier de `Assets/` sans son `.meta`.**
- Rester dans le dossier du membre qui demande. Ne pas toucher aux dossiers des autres ni aux vraies scènes, sauf si c'est demandé explicitement.
- Ne pas modifier le template VR (`Samples/`, `VRTemplateAssets/`, `XR/`, `XRI/`), ni la version de Unity ou des packages, sans accord du groupe.
- Le code doit compiler pour **Android / Quest 3**. Penser à la performance : peu de polygones, pas de traitement lourd dans `Update`.
- **Ne pas faire de commit ni de push sans que l'utilisateur le demande.**
- Après une contribution importante, rappeler à l'utilisateur de l'ajouter dans `docs/AI_USAGE.md` (exigence du cours).
- Répondre en **français**.
