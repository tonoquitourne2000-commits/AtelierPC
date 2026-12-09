# AtelierPC

Outil du technicien **FH Informatique 54** : préparation de poste, maintenance, diagnostic complet et note du PC,
capteurs et tests de performances, récupération de données et personnalisation de Windows 10 / 11, depuis une clé USB.

**Version 2** : Office Microsoft 365 sans clé, mise à niveau de Windows (ex. 23H2 → 26H2), diagnostic complet façon UserDiag,
note du PC sur 100, Matériel et capteurs, Tests et benchmarks (processeur, mémoire, disque, carte graphique),
santé SMART et analyses de surface en lecture seule, sauvetage de données, programmes au démarrage.

AtelierPC remplace et fusionne quatre anciens outils : le kit USB PowerShell, le script
« Maintenance V10 », `FH_Maintenance_Windows.exe` et `Menu_Clic_Droit_FH_Informatique_54.exe`.

---

## Installation sur une clé USB

1. Ouvrez l'onglet **Releases** du dépôt GitHub et téléchargez `AtelierPC_cle_USB.zip`
   (version « AtelierPC - dernière version » ou une version numérotée).
2. **Avant de décompresser** : clic droit sur le zip › Propriétés › cocher **Débloquer** › OK.
3. Décompressez le contenu à la racine de la clé (ou dans un dossier de la clé).
4. Pour Office : copiez `setup.exe` (Office Deployment Tool, Centre de téléchargement Microsoft)
   dans le dossier `OfficeODT` de la clé. Celui de votre ancien kit convient.
5. Mise à jour depuis la version 1 : remplacez `AtelierPC.exe` et ajoutez le dossier `Outils` ;
   gardez vos dossiers `config`, `Journaux`, `Rapports` et `Etat` (le fichier `settings.json` est complété automatiquement).

La clé contient alors :

```
AtelierPC.exe          l'application (un seul fichier, rien à installer)
config\settings.json   catalogue de logiciels, éditions Office, version de Windows visée
OfficeODT\setup.exe    à ajouter vous-même (Office)
Outils\smartmontools\  smartctl.exe (santé SMART des disques, fourni)
Outils\PawnIO\         facultatif : PawnIO_setup.exe (températures du processeur)
Journaux\  Rapports\  Etat\
```

## Lancement

Double-clic sur **AtelierPC.exe**, puis acceptez l'invite Windows (droits administrateur).
Au premier lancement, saisissez votre nom de technicien.

Au premier lancement sur un PC, Windows peut afficher « Windows a protégé votre ordinateur » :
cliquez sur **Informations complémentaires › Exécuter quand même** (l'exécutable n'est pas signé).

**Pour tester sans rien modifier** : Paramètres › Mode simulation.

## Configuration minimale

- Windows 10 (version 1809 ou plus récente) ou Windows 11, 64 bits.
- Connexion Internet pour winget, Windows Update, Defender et Office.
- Rien à installer : le moteur .NET est inclus dans l'exécutable.

## Compilation

La compilation est automatique : chaque modification envoyée sur la branche `main` déclenche
le workflow GitHub **Compilation AtelierPC**, qui :

1. exécute les tests de la logique ;
2. vérifie la syntaxe des scripts PowerShell sous Windows PowerShell 5.1 ;
3. compile `AtelierPC.exe` (fichier unique autonome, Windows x64) ;
4. publie `AtelierPC_cle_USB.zip` dans **Releases › AtelierPC - dernière version**.

Pour une version numérotée : créez un tag `v1.0.0` (Releases › Draft a new release).

Compilation manuelle sur un PC Windows (facultatif) : installer le SDK .NET 10, puis

```
dotnet run --project tests/AtelierPC.Core.Tests -c Release
dotnet publish src/AtelierPC/AtelierPC.csproj -c Release -o publish
```

## Documentation

| Document | Contenu |
|---|---|
| [docs/FONCTIONNALITES.md](docs/FONCTIONNALITES.md) | Toutes les fonctionnalités, page par page |
| [docs/DOCUMENTATION_TECHNIQUE.md](docs/DOCUMENTATION_TECHNIQUE.md) | Architecture, sécurité, ajouter une action |
| [docs/TESTS.md](docs/TESTS.md) | Tests effectués, résultats, et liste de tests à dérouler sur machine virtuelle |
| [docs/LIMITATIONS.md](docs/LIMITATIONS.md) | Limites connues |
