# Rôles et responsabilités

Chaque membre a un rôle principal, mais **tout le monde code** et doit comprendre l'ensemble du projet.
Statut : rôles de la proposition initiale, mis à jour après la réunion 2 (rôle d'Ayoube à confirmer).
Les tâches concrètes de chaque jalon sont dans [AGENTS.md](../AGENTS.md#qui-fait-quoi-jalon-2).

| Rôle | Responsable | En une phrase | Tâche du Jalon 2 |
|---|---|---|---|
| Gestion de projet et intégration | @nono5822 (Noah) | Organise l'équipe et s'assure que `main` fonctionne toujours | Objets du joueur (canne, arc, filet, harpon) |
| Interactions VR | @issatobinord-ux (Issa) | Ce que l'utilisateur touche et utilise | Système d'eau |
| Locomotion, ergonomie, interface et scènes | @hendrybe21 (Aaron) | Comment l'utilisateur se déplace, lit les menus, et assemblage des vraies scènes | Bateau, points clés, intégration des scènes |
| Systèmes et logique du jeu | @Marzoug-Nabil (Nabil) | Les poissons et les règles du jeu | Poissons : modèles, comportement, hitbox |
| Environnement visuel et sonore | @Ayoube2005 (Ayoube) | Le monde 3D, le ciel et les sons | Décor (ciel, arrière-plan), effets sonores |
| Tests, build et performance | Toute l'équipe | L'application fonctionne bien sur le Quest 3 | — |

Les tests dans le casque Quest 3 ont été faits par toute l'équipe, chaque vendredi, et chaque membre a testé ses propres fonctionnalités.

---

## 1. Gestion de projet et intégration (Noah)
- Organise les réunions et vérifie les comptes rendus (`docs/meetings/`).
- Fixe et surveille les dates des 5 jalons.
- S'assure que `main` compile et fonctionne toujours ; aide à régler les conflits Git.
- Vérifie les livrables : README, CREDITS.md, AI_USAGE.md, APK final (Releases).

## 2. Interactions VR (Issa)
- Au moins 3 interactions (saisir, activer, manipuler, placer).
- Fonctionne avec les manettes du Quest 3 (et les mains si hand tracking).
- Retour utilisateur pour chaque interaction : visuel, sonore, haptique ou animation.
- Outils : XR Interaction Toolkit (Grab, Simple, Socket, Poke interactables).

## 3. Locomotion, ergonomie, interface et scènes (Aaron)
- Au moins une locomotion confortable : téléportation, déplacement continu, rotation par paliers.
- Confort : échelle correcte, hauteur du joueur, options anti-nausée (vignette).
- Interface immersive dans le monde 3D : menu de départ, panneaux d'information, boutons.
- **Seul à modifier les vraies scènes** (`01_Bateau`, `02_SousLeau`) : y place les prefabs des autres.
- Outils : XR Origin, Teleportation Area/Anchor, Canvas en World Space.

## 4. Systèmes et logique du jeu (Nabil)
- Comportement des poissons et façon de les attraper.
- Gestion des états : démarrage → progression (objectif de poissons) → fin / réinitialisation.
- Outils : scripts C#, prefabs, script GameManager.

## 5. Environnement visuel et sonore (Ayoube)
- Scène 3D cohérente à l'échelle VR : décor, ciel, éclairage.
- Ambiance et effets sonores.
- Scène légère pour le Quest (peu de polygones, éclairage précalculé).
- Outils : ProBuilder, prefabs, baked lighting, Audio Source.

**Tâches en cours (Ayoube) :**
- [ ] Ajouter dans le tutoriel les nouvelles fonctionnalités.
- [ ] Ajuster le tableau de prix (peut-être l'élargir).

## 6. Tests, build et performance (toute l'équipe)
- Produit l'APK et l'installe sur le Quest 3.
- Teste régulièrement sur le casque et signale chaque bogue.
- Vérifie la performance (objectif 72 Hz, pas de saccades).
- Documente les tests et les limitations connues.
- Outils : Build Profiles (Android), Meta Quest Developer Hub, OVR Metrics Tool, Unity Profiler.

---

## Contributions de chaque membre

D'après l'historique des commits du dépôt.

### Noah
- Structure du projet : dossiers, 7 scènes (2 principales et 5 de test), documentation (`AGENTS.md`, `docs/STRUCTURE.md`, guide débutant).
- Canne à pêche : modèle Blender, lancer par le geste, ligne en corde simulée, moulinet, poissons accrochés à l'hameçon.
- Arc et flèches : flèches à corde, viseur, flèche qui harponne les poissons.
- Mains virtuelles avec poses par objet, aura sur l'objet visé, hauteur du joueur.
- Nage fluide, propulseur de poignet, lampe de plongée, menu pause (choix du déplacement, main dominante, vignette).
- Crochet court (modèle Blender), physique des objets longs, bouton de réinitialisation des objets.
- Fond marin en niveaux, poissons répartis sur toute la carte, trésor caché (coffre, clé, boussole, écran de victoire).
- Intégration du travail de l'équipe dans `01_Bateau` et outils de vérification.

### Issa
- Mer qui paraît infinie (`EauJour`, `EauHorizonJour`), amélioration de l'eau et flottaison du corps.
- Première nage, au joystick ou avec les bras ; la tête suit le niveau des vagues.
- Apnée et manque d'oxygène sous l'eau.
- Bouteille d'oxygène et montre de plongée.
- Crochet court pour pêcher sous l'eau et filet à la taille.
- Murs invisibles qui limitent la zone de nage.
- Achat du crochet, de l'arc et des flèches avec l'argent gagné.

### Aaron
- Intégration du bateau et de la pêche dans `01_Bateau` : bateau, caisse à poissons, râtelier, rampe de saut.
- Points de téléportation, échelle et retour à bord par l'échelle.
- Horizon côtier et embellissement de l'environnement.
- Premier fond marin, puis fond plus profond, et téléportation simplifiée.

### Nabil
- Création du projet Unity et passage au template VR (OpenXR, XR Interaction Toolkit), première répartition des rôles.
- Poissons : apparition, nage, bancs, sauts, hitbox, morsure, liaison avec la canne de Noah (ferrage, moulinet, vibrations, flotteur).
- 50 espèces (poissons du marché, crustacés, packs Pixit3D et KOFT), prix par poisson, versions rares (géant, albinos, doré), carnet de pêche et objectif.
- Règles du crochet à main, casier, panneau de tutoriel.
- Nage naturelle (animations en boucle, bancs séparés, pauses, virages), profondeur automatique selon le fond, gros poissons de décor.
- Crédits des modèles de poissons, README.

### Ayoube
- Système de sons et sons du jeu : arc, grincement de la canne, apnée (cœur, inspiration).
- Vente des poissons : argent, seau de vente (compté dans le quota), tableau des prix groupé par taille avec images.
- Décor : ciel, horizon et nuages.
- Panneaux du tutoriel avec images (dont la page sur la clé et le trésor), placés devant la porte du pont.
- Tests en mode Play de la vente et du décor, crédits des sons, registre de l'IA.

---

## Règles de travail
Les règles complètes sont dans [STRUCTURE.md](STRUCTURE.md) et [AGENTS.md](../AGENTS.md). En résumé :
- Tout le monde travaille sur `main` : `git pull` avant de commencer, et on n'envoie que du code qui compile.
- Chacun travaille dans sa scène de test `Assets/_Dev/<Nom>/` ; seul Aaron modifie les vraies scènes.
- Commits réguliers depuis son propre compte, avec des messages clairs.
- Toute utilisation d'IA générative est notée dans `docs/AI_USAGE.md`.
