# Limites connues

## Liées à l'environnement de développement

- **L'application n'a pas encore été exécutée sous Windows.** La logique est couverte par 97 tests automatiques et le code
  de l'interface a été vérifié statiquement, mais le comportement réel (affichage, commandes Windows) doit être validé
  avec la liste de [TESTS.md](TESTS.md), section 3, sur une machine virtuelle.
- La compilation de l'exécutable n'a lieu que sur GitHub (runner Windows). Une erreur de compilation éventuelle
  apparaîtra dans l'onglet **Actions** du dépôt.

## Fonctionnelles

- **Pas de mode hors-ligne** (choix validé) : winget, Windows Update, Defender et Office demandent Internet.
- **winget absent** sur certains Windows 10 anciens ou fraîchement installés : utiliser « Installer winget » (Microsoft Store),
  puis relancer AtelierPC.
- **Compte administrateur différent de la session** (élévation avec un autre compte) : les réglages de personnalisation
  « compte en cours » (clic droit, barre des tâches) s'appliqueraient au compte administrateur. AtelierPC le détecte et l'affiche.
- **Plan « Performances élevées »** absent sur certains portables récents (veille moderne) : l'action le signale en avertissement.
- **Mode labo** : ces réglages ne remplacent pas un bloqueur d'écriture matériel. Un disque déjà en ligne avant l'activation
  n'est pas mis hors ligne automatiquement (utiliser « Hors ligne » sur la ligne du disque).
- **Politique SAN** : lue dans `HKLM\SYSTEM\CurrentControlSet\Services\partmgr\Parameters\SanPolicy`. Absente = OnlineAll
  (valeur par défaut des Windows clients). À vérifier lors du premier test sur VM (le tableau doit afficher OfflineAll en mode labo).
- **Clés BitLocker** : seules les clés présentes sur le poste sont lisibles. Sinon : compte Microsoft du client, Entra ID / Active Directory, sauvegarde papier.
- **Office** : la clé doit correspondre au produit choisi (clé volume MAK/KMS pour les éditions « volume » du catalogue).
  Les éditions grand public (Famille, PME) demandent d'ajouter leur identifiant produit ODT dans `settings.json`.
- **Stratégie d'exécution PowerShell imposée par GPO** (AllSigned sur des postes d'entreprise) : les scripts internes peuvent être bloqués.
- **Windows 10** n'est plus pris en charge par Microsoft depuis octobre 2025 ; AtelierPC fonctionne dessus, mais Windows Update
  n'y propose plus que les mises à jour couvertes par une éventuelle extension (ESU).

## Sécurité et distribution

- **Exécutable non signé** : Windows SmartScreen affiche « éditeur inconnu » au premier lancement. Un certificat de signature
  de code supprimerait cet avertissement et limiterait les faux positifs d'antivirus.
- Une chaîne .NET ne peut pas être effacée de force de la mémoire : la clé Office y reste le temps de l'activation
  (même limite que l'ancien kit). Elle n'est jamais écrite sur disque ni journalisée.
- La taille de l'exécutable (moteur .NET inclus) est d'environ 70 à 150 Mo.

## Reportées à une version 2

- Page **Optimisations** (réglages sûrs et réversibles remplaçant EXM).
- Signature de code de l'exécutable.
