# Cafard Bizarre : avant la sortie Steam

## Vérifier dans Unity (6000.2.6f2)

Le code a été compilé et ses règles testées hors de l'éditeur. **Rien n'a encore été joué.** À la première ouverture :

1. Laisser Unity importer, puis vérifier que la console n'affiche aucune erreur.
2. Ouvrir `Scenes/LobbySample`, lancer, cliquer « Jouer en solo » et finir une nuit.
3. Refaire l'essai à deux comptes Steam : salon, relever un copain, voiture, marché noir, départ de l'hôte.
4. Vérifier l'emplacement des conduits, cachettes et interrupteurs dans MainMap. Les positions sont dans `Script/CDA/World/MapData.cs`.

## Où régler quoi

| Quoi | Fichier (dans `Assets/Script`) |
|---|---|
| Dettes, durée, nombre d'objets, d'humains et de pièges | `CDA/Rules/Campaign.cs` |
| Prix, butin selon la profondeur, objets dorés | `CDA/Rules/Loot.cs` |
| Améliorations, gadgets, contrats | `CDA/Rules/Market.cs` |
| Tous les textes, français et anglais | `CDA/Rules/Strings.cs` |
| Images, sons et prefabs utilisés par le code | `Assets/Resources/CafardArt.asset` |

## Steamworks

- Remplacer `480` par le vrai App ID dans `steam_appid.txt`, et ne pas livrer ce fichier dans le build.
- Créer les succès avec ces identifiants :

| Identifiant | Condition |
|---|---|
| `ACH_FIRST_SALE` | Première vente |
| `ACH_FIRST_NIGHT` | Première nuit payée |
| `ACH_DEBT_PAID` | Dette remboursée (cinq nuits) |
| `ACH_SHARK` | Vendre un requin |
| `ACH_GOLDEN` | Vendre un objet doré |
| `ACH_MAX_COMBO` | Atteindre la série de ventes maximale |
| `ACH_NURSE` | Retourner un copain |
| `ACH_SELF_FLIP` | Se retourner tout seul |
| `ACH_GHOST_NIGHT` | Payer une nuit sans jamais être repéré |
| `ACH_SOLO_WIN` | Rembourser la dette en solo |
| `ACH_ENDLESS_10` | Payer la dixième nuit |
| `ACH_ALL_UPGRADES` | Acheter toutes les améliorations |

## À décider ou à fournir

- **Droits commerciaux** : vérifier la licence de la police January Snack, des musiques et des packs de décors.
- **Backend** : l'adresse est `http://localhost:3000` dans `LobbySample` et `MolePlayer.prefab`. Sans serveur, les chapeaux sont gardés sur la machine du joueur.
- **Nom du studio** : `companyName` vaut encore `DefaultCompany`. Le changer avant la sortie : le dossier des sauvegardes en dépend.
- **Icône, visuels de la page Steam et bande-annonce.**
