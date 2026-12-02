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
| Environnement visuel et sonore | Ayoube (_GitHub à compléter_) | Le monde 3D, le ciel et les sons | Décor (ciel, arrière-plan), effets sonores |
| Tests, build et performance | @Marzoug-Nabil (secondaire) | L'application fonctionne bien sur le Quest 3 | — |

Chaque membre teste aussi ses propres fonctionnalités sur le casque.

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

## 6. Tests, build et performance (Nabil, secondaire)
- Produit l'APK et l'installe sur le Quest 3.
- Teste régulièrement sur le casque et signale chaque bogue.
- Vérifie la performance (objectif 72 Hz, pas de saccades).
- Documente les tests et les limitations connues.
- Outils : Build Profiles (Android), Meta Quest Developer Hub, OVR Metrics Tool, Unity Profiler.

---

## Règles de travail
Les règles complètes sont dans [STRUCTURE.md](STRUCTURE.md) et [AGENTS.md](../AGENTS.md). En résumé :
- Tout le monde travaille sur `main` : `git pull` avant de commencer, et on n'envoie que du code qui compile.
- Chacun travaille dans sa scène de test `Assets/_Dev/<Nom>/` ; seul Aaron modifie les vraies scènes.
- Commits réguliers depuis son propre compte, avec des messages clairs.
- Toute utilisation d'IA générative est notée dans `docs/AI_USAGE.md`.
