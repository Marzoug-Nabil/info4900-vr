# Rôles et responsabilités

Chaque membre a un rôle principal, mais **tout le monde code** et doit comprendre l'ensemble du projet.
Statut : proposition, à confirmer en réunion.

| Rôle | Responsable | En une phrase |
|---|---|---|
| Gestion de projet et intégration | @nono5822 | Organise l'équipe et assemble le travail de tous |
| Interactions VR | @issatobinord-ux | Ce que l'utilisateur touche et utilise |
| Locomotion, ergonomie et interface | @hendrybe21 | Comment l'utilisateur se déplace et lit les menus |
| Environnement et systèmes | @Marzoug-Nabil | Le monde 3D et la logique de l'application |
| Tests, build et performance | @Marzoug-Nabil (secondaire) | L'application fonctionne bien sur le Quest 3 |

Équipe de 4 pour 5 rôles : le rôle « Tests, build et performance » est porté en secondaire,
et chaque membre teste aussi ses propres fonctionnalités sur le casque.

---

## 1. Gestion de projet et intégration
- Crée et assigne les issues, suit le tableau GitHub Projects.
- Fixe et surveille les dates des 5 jalons.
- Anime les réunions et vérifie les comptes rendus (`docs/meetings/`).
- Responsable de la scène principale (`Main.unity`) : intègre les prefabs des autres.
- Révise et fusionne les Pull Requests ; s'assure que `main` fonctionne toujours.
- Vérifie les livrables : README, CREDITS.md, AI_USAGE.md, APK final (Releases).

## 2. Interactions VR
- Au moins 3 interactions (saisir, activer, manipuler, placer).
- Fonctionne avec les manettes du Quest 3 (et les mains si hand tracking).
- Retour utilisateur pour chaque interaction : visuel, sonore, haptique ou animation.
- Outils : XR Interaction Toolkit (Grab, Simple, Socket, Poke interactables).
- Livre des prefabs prêts à intégrer et une scène de test `Interactions_Test.unity`.

## 3. Locomotion, ergonomie et interface
- Au moins une locomotion confortable : téléportation, déplacement continu, rotation par paliers.
- Confort : échelle correcte, hauteur du joueur, options anti-nausée (vignette).
- Interface immersive dans le monde 3D : menu de départ, panneaux d'information, boutons.
- Outils : XR Origin, Teleportation Area/Anchor, Canvas en World Space.

## 4. Environnement et systèmes
- Scène 3D cohérente à l'échelle VR : objets, éclairage, ambiance sonore.
- Gestion des états : démarrage → progression → réinitialisation.
- Scène légère pour le Quest (peu de polygones, éclairage précalculé).
- Outils : ProBuilder, prefabs, baked lighting, script GameManager.

## 5. Tests, build et performance
- Produit l'APK et l'installe sur le Quest 3.
- Teste régulièrement sur le casque et ouvre des issues pour chaque bogue.
- Vérifie la performance (objectif 72 Hz, pas de saccades).
- Documente les tests et les limitations connues.
- Outils : Build Settings (Android), Meta Quest Developer Hub, OVR Metrics Tool, Unity Profiler.

---

## Règles de travail
- Une branche par tâche (`feature/nom-de-la-tache`), fusion dans `main` par Pull Request.
- Chacun travaille dans sa propre scène de test ; seule l'intégration modifie `Main.unity`.
- Commits réguliers depuis son propre compte, avec des messages clairs.
- Toute utilisation d'IA générative est notée dans `docs/AI_USAGE.md`.
