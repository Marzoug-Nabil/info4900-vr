# Fishing for Treasure

> INFO4900 – Réalité virtuelle et technologies immersives · Université de Moncton
> Application VR pour **Meta Quest 3** (Unity 6 + OpenXR + XR Interaction Toolkit)

![Le bateau de Fishing for Treasure](docs/images/jeu_bateau.png)

Un jeu de pêche en réalité virtuelle : on pêche depuis un bateau, on vend ses prises pour s'équiper, puis on plonge de plus en plus profond pour attraper des poissons rares et trouver un trésor caché au fond d'un gouffre.

## Membres et rôles

| Membre | GitHub | Rôle principal |
|---|---|---|
| Noah Léger-Andrade | [@nono5822](https://github.com/nono5822) | Gestion de projet et intégration |
| Issa TOBINORD | [@issatobinord-ux](https://github.com/issatobinord-ux) | Interactions VR |
| Aaron Rakotoarimanana | [@hendrybe21](https://github.com/hendrybe21) | Locomotion, ergonomie, interface et scènes |
| Nabil Marzoug | [@Marzoug-Nabil](https://github.com/Marzoug-Nabil) | Systèmes et logique du jeu (secondaire : tests, build et performance) |
| Ayoube | [@Ayoube2005](https://github.com/Ayoube2005) | Environnement visuel et sonore |

Noah a le casque Quest 3 et a fait les tests dans le casque ; chaque vendredi, toute l'équipe testait le jeu ensemble. Détail des rôles : [docs/ROLES.md](docs/ROLES.md) · Vue d'ensemble technique : [AGENTS.md](AGENTS.md)

### Contributions de chaque membre

D'après l'historique des commits du dépôt.

**Noah**
- Structure du projet : dossiers, 7 scènes (2 principales et 5 de test), documentation (`AGENTS.md`, `docs/STRUCTURE.md`, guide débutant).
- Canne à pêche : modèle Blender, lancer par le geste, ligne en corde simulée, moulinet, poissons accrochés à l'hameçon.
- Arc et flèches : flèches à corde, viseur, flèche qui harponne les poissons.
- Mains virtuelles avec poses par objet, aura sur l'objet visé, hauteur du joueur.
- Nage fluide, propulseur de poignet, lampe de plongée, menu pause (choix du déplacement, main dominante, vignette).
- Crochet court (modèle Blender), physique des objets longs, bouton de réinitialisation des objets.
- Fond marin en niveaux, poissons répartis sur toute la carte, trésor caché (coffre, clé, boussole, écran de victoire).
- Intégration de tout le travail dans `01_Bateau`, outils de vérification, tests dans le casque Quest 3.

**Issa**
- Mer qui paraît infinie (`EauJour`, `EauHorizonJour`), amélioration de l'eau et flottaison du corps.
- Première nage, au joystick ou avec les bras ; la tête suit le niveau des vagues.
- Apnée et manque d'oxygène sous l'eau.
- Bouteille d'oxygène et montre de plongée.
- Crochet court pour pêcher sous l'eau et filet à la taille.
- Murs invisibles qui limitent la zone de nage.
- Achat du crochet, de l'arc et des flèches avec l'argent gagné.

**Aaron**
- Intégration du bateau et de la pêche dans `01_Bateau` : bateau, caisse à poissons, râtelier, rampe de saut.
- Points de téléportation, échelle et retour à bord par l'échelle.
- Horizon côtier et embellissement de l'environnement.
- Premier fond marin, puis fond plus profond, et téléportation simplifiée.

**Nabil**
- Création du projet Unity et passage au template VR (OpenXR, XR Interaction Toolkit), première répartition des rôles.
- Poissons : apparition, nage, bancs, sauts, hitbox, morsure, liaison avec la canne de Noah (ferrage, moulinet, vibrations, flotteur).
- 50 espèces (poissons du marché, crustacés, packs Pixit3D et KOFT), prix par poisson, versions rares (géant, albinos, doré), carnet de pêche et objectif.
- Règles du crochet à main, casier, panneau de tutoriel.
- Nage naturelle (animations en boucle, bancs séparés, pauses, virages), profondeur automatique selon le fond, gros poissons de décor.
- Crédits des modèles de poissons, README.

**Ayoube**
- Système de sons et sons du jeu : arc, grincement de la canne, apnée (cœur, inspiration).
- Vente des poissons : argent, seau de vente (compté dans le quota), tableau des prix groupé par taille avec images.
- Décor : ciel, horizon et nuages.
- Panneaux du tutoriel avec images (dont la page sur la clé et le trésor), placés devant la porte du pont.
- Tests en mode Play de la vente et du décor, crédits des sons, registre de l'IA.

## Objectif

Offrir une expérience de pêche **naturelle et physique** en VR : on lance la canne avec un vrai geste, on mouline avec l'autre main, on nage avec les bras et on attrape les poissons à la main. Le jeu combine détente (pêche en surface) et exploration (plongée vers des fonds de plus en plus profonds), avec une petite économie qui donne une progression : pêcher → vendre → s'équiper → plonger plus loin.

## Scénario d'utilisation

1. **Bienvenue à bord.** Le joueur arrive sur le pont du bateau. Un panneau de tutoriel lui apprend à se déplacer (marche ou téléportation), à tourner et à prendre un objet.
2. **Pêche à la canne.** Il prend la canne sur le râtelier, la lance d'un geste vers l'avant et attend qu'un poisson morde. Il ferre d'un coup de canne vers le haut, puis ramène le poisson en tournant le moulinet avec l'autre main.
3. **Vente.** Il dépose le poisson dans le seau ou la caisse : le poisson est vendu selon son espèce (5 à 300 $). Les versions rares (géant, albinos, doré) valent plus cher. L'argent s'affiche au-dessus de la caisse.
4. **Équipement.** Avec cet argent, il achète son équipement :
   - l'**arc et les flèches**, et le **crochet** ;
   - la **bouteille d'oxygène** et la **lampe de plongée**, pour rester plus longtemps sous l'eau et voir dans les grands fonds. La montre (temps d'apnée restant) vient avec la bouteille.
5. **Plongée.** Il saute à l'eau, nage avec les bras ou avec le propulseur de poignet, et attrape les poissons au crochet ou à la flèche. Il les range dans le filet à sa taille. Plus il descend, plus les poissons sont rares et chers. Les gros poissons (requins, baleine…) sont du décor : on les croise sans pouvoir les attraper.
6. **Apnée.** Sans bouteille, il peut rester sous l'eau peu de temps : son cœur bat plus fort, sa vue se rétrécit, puis il se réveille sur le bateau.
7. **Le trésor.** Une fois assez riche, il achète la **clé** (2 000 $). La montre pointe alors vers le trésor caché à environ 111 m. S'il ouvre le coffre, un écran de victoire s'affiche, avec un bouton **Recommencer**.

| Sur le pont | Le tutoriel | Sous l'eau |
|---|---|---|
| ![Le pont du bateau, avec le râtelier (canne, arc, crochet)](docs/images/jeu_pont.png) | ![Le panneau du tutoriel](docs/images/jeu_tutoriel.png) | ![Des poissons sous la coque du bateau](docs/images/jeu_sous_leau.png) |

À tout moment, le **menu pause** permet de choisir le déplacement (marche ou téléportation), la main dominante et la vignette de confort. Un bouton rouge près du râtelier remet les objets à leur place.

## Fonctionnalités

| # | Exigence | Implémentation | État |
|---|---|---|---|
| 1 | Environnement immersif | Bateau, mer avec vagues et flottaison, îles, ciel et nuages, fond marin en niveaux (~9 m, ~20 m, ~42 m, gouffre ~110 m) avec ~6 400 coraux, algues et rochers, brume et effet sous-marin, ambiance sonore en surface et sous l'eau | Fait |
| 2 | Locomotion | Téléportation ou marche au joystick (au choix), rotation par paliers ; dans l'eau, nage avec les bras et propulseur de poignet ; retour à bord par l'échelle | Fait |
| 3 | Interactions VR (≥ 3) | Lancer et mouliner la canne ; tirer à l'arc (corde tendue, viseur, flèche qui harponne et revient) ; crochet à main ; filet ; acheter un objet en le prenant ; ouvrir le coffre avec la clé ; boutons des panneaux | Fait |
| 4 | Retour utilisateur | Vibrations des manettes (morsure, ferrage, prise, battement de cœur), sons (moulinet, touche du poisson, plouf, arc, flèche, vente, propulseur), éclaboussures, « +12 $ » flottants, aura sur l'objet visé, mains virtuelles qui épousent l'objet | Fait |
| 5 | Interface immersive | Panneaux dans le monde 3D : tutoriel avec images, tableau des prix, argent au-dessus de la caisse, prix au-dessus des objets à vendre, montre au poignet (temps d'apnée, boussole du trésor), menu pause | Fait |
| 6 | Gestion des états | Tutoriel → pêche → vente → achats → plongée → trésor → écran de victoire → recommencer ; carnet de pêche avec objectif (argent et nombre de poissons) ; apnée et réveil sur le bateau ; réinitialisation des objets | Fait |
| 7 | Fonctionnalité avancée | Poissons à comportement réaliste (bancs, profondeur selon l'eau locale, morsure, fuite, sauts, nage par le code pour les modèles sans animation) ; ligne de canne et corde de flèche simulées (Verlet) ; nage par la physique des fluides ; économie complète | Fait |
| 8 | Stabilité sur Quest 3 | Projet configuré pour Android (OpenXR, Meta Quest) ; testé dans le casque Quest 3 par Noah, et par toute l'équipe ensemble chaque vendredi | Fait |
| 9 | Performance (72 Hz) | Poissons réutilisés (pool) et mis en pause au-delà de 40 m (`OptimiseurPoissons`) ; décor dessiné par instanciation GPU, seulement près et devant la caméra, avec versions simplifiées au-delà de 9 m ; shaders légers | Fait |

## Environnement technique

| Élément | Version |
|---|---|
| Unity | **6000.3.25f1** (Unity 6.3 LTS) |
| Rendu | Universal Render Pipeline 17.3 |
| XR | OpenXR 1.17.1 + Meta OpenXR 2.5.1, XR Interaction Toolkit **3.5.1**, XR Hands 1.8.1 |
| Entrées | Input System |
| Cible | Meta Quest 3 (Android), 72 Hz |

## Ouvrir et construire le projet

> **Première fois avec Unity ou Git ?** Suivre le [guide débutant](docs/GUIDE_DEBUTANT.md).

1. Installer Git LFS (une seule fois) : `git lfs install`
2. Cloner : `git clone https://github.com/Marzoug-Nabil/info4900-vr.git`
3. Ouvrir le dossier avec Unity Hub, version **6000.3.25f1**, avec le module **Android Build Support**.
4. Ouvrir la scène `Assets/_Projet/Scenes/01_Bateau.unity`.
5. **File → Build Profiles → Android → Switch Platform**.
6. Brancher le Quest 3 (mode développeur activé) → **Build And Run**.

> Sous Linux, Quest Link ne fonctionne pas : il faut faire un build Android pour tester dans le casque.

## Architecture

Tout le jeu se déroule dans **`01_Bateau`**, de la surface jusqu'au fond du gouffre.

```
Assets/
├── _Projet/                 ← le jeu final
│   ├── Scenes/              ← 01_Bateau (le jeu), 02_SousLeau (non utilisée)
│   ├── Scripts/
│   │   ├── Poissons/        ← espèces, comportement, morsure, générateur, zone de nage, crochet, casier, carnet
│   │   ├── Objets/          ← canne, arc, flèche, corde simulée, propulseur, bouton de réinitialisation
│   │   ├── Eau/             ← vagues, flottaison, nage, apnée, bouteille d'oxygène, montre, limites de nage
│   │   ├── Joueur/          ← mains virtuelles, menu pause, déplacement, latéralité, vignette, lampe
│   │   ├── Economie/        ← argent, prix, seau de vente, objets à vendre, filet
│   │   ├── Interface/       ← tutoriel
│   │   ├── Tresor/          ← clé, coffre, boussole, écran de victoire
│   │   ├── Audio/  Decor/  Bateau/
│   ├── Prefabs/  Materials/  Models/  Shaders/  Textures/  Audio/
├── _Dev/<Nom>/              ← scène de test et scripts d'éditeur de chaque membre
└── ThirdParty/              ← ressources externes (voir CREDITS.md)
```

**Systèmes principaux**
- **Poissons** : chaque espèce est un `EspecePoisson` (ScriptableObject : prix, rareté, vitesse, profondeur, taille des groupes). Le `GenerateurPoissons` les fait apparaître dans une `ZoneNage`, qui mesure toute seule la profondeur de l'eau. `PoissonComportement` gère la nage, `PoissonMordeur` la morsure à l'appât, et `PriseCrochet` les règles du crochet et de la flèche.
- **Objets du joueur** : basés sur `XRGrabInteractable` (XRI 3), avec une physique propre à chaque objet (tige qui plie, corde Verlet, objet long).
- **Économie** : un portefeuille unique (`Argent`), alimenté par les ventes (`SeauVente`, `ZoneDepotPoissons`) et dépensé avec `ObjetAVendre` (arc, crochet), `BouteilleOxygene` et `CleTresor`.
- **Joueur** : XR Origin avec mains virtuelles (`MainVirtuelle`, `PoseMain`) ; dans l'eau, la nage remplace le joystick.

## Choix techniques importants

- **Scènes générées par des scripts d'éditeur** : les prefabs et l'installation dans la scène sont créés par des menus `Outils → <Nom>`. On peut tout regénérer sans conflit Git sur les fichiers `.unity` et `.prefab`, et une seule personne modifie la vraie scène.
- **Une seule scène** (`01_Bateau`) pour la surface et la plongée : on passe du bateau au fond de l'eau sans chargement.
- **Profondeur relative** : la profondeur de chaque poisson dépend de la hauteur d'eau à l'endroit où il nage. Le monde a pu devenir beaucoup plus profond sans rien régler à la main.
- **Performance sur le Quest** : poissons réutilisés (pool) et mis en pause loin du joueur, décor instancié avec versions simplifiées au loin.
- **Animation** : les modèles sans animation nagent par le code (ondulation de la colonne). Les animations importées tournent en boucle et sont décalées d'un poisson à l'autre.
- **Interaction par le geste** : pas de bouton pour lancer la canne ou ramener la flèche, pour une expérience plus physique.
- **Git LFS** pour les fichiers lourds (`.fbx`, `.png`, `.wav`…) ; travail sur `main` avec des scènes de test personnelles.
