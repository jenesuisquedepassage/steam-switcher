# Steam Switcher

Petite appli Windows pour changer de compte Steam en un clic.
Tes comptes principaux restent toujours là ; les comptes « jetables » (un par jeu) s'affichent
comme une bibliothèque de jeux, avec leur jaquette.

- **Un seul fichier** `SteamSwitcher.exe`, rien à installer (Windows 10 / 11, .NET Framework 4.8 déjà présent).
- **Coffre chiffré** (AES-256-GCM) : tes mots de passe ne quittent jamais ton PC, il n'y a aucun serveur.
- Code ouvert, licence MIT.

## Installation

1. **Télécharge [SteamSwitcher.exe](https://github.com/jenesuisquedepassage/steam-switcher/releases/latest/download/SteamSwitcher.exe)**
   (ou va dans [Releases](https://github.com/jenesuisquedepassage/steam-switcher/releases/latest), section *Assets* en bas de la page).
2. Range-le où tu veux (par exemple `Documents\SteamSwitcher\`) et double-clique dessus. Rien d'autre à installer.
3. Si le navigateur dit que le fichier est « rarement téléchargé » : ouvre les téléchargements (**Ctrl+J**) et choisis **Conserver**.
4. Si Windows affiche l'écran bleu « Windows a protégé votre ordinateur » : clique sur **Informations complémentaires**
   puis **Exécuter quand même**. C'est normal : l'exe n'est pas encore signé numériquement.

L'exe des Releases est compilé tel quel à partir de ce code (`build.ps1`). Tu peux aussi le compiler toi-même (voir « Compiler » plus bas).

## Ce qu'elle fait

- **Clic sur un jeu** : Steam est fermé, le compte du jeu est préparé, Steam est relancé et l'identifiant
  et le mot de passe sont remplis pour toi. Une petite fenêtre en haut à droite suit la connexion
  (déplaçable, elle se ferme toute seule une fois connecté).
- **Sans toucher à la souris** : les champs de Steam sont remplis et « Se connecter » est cliqué par l'accessibilité
  de Windows, sans prendre ni la souris ni le clavier : tu peux aller sur Discord ou le web pendant la connexion.
  Si Steam refuse, l'appli tape au clavier, et s'arrête net dès que tu changes de fenêtre.
- **Hors ligne par compte** : une case dans la fiche du compte te met en invisible pour tes amis juste après la connexion.
- **Steam Guard** : pour chaque compte tu peux noter le site où récupérer le code (lien, e-mail, mot de passe) ;
  quand Steam demande le code, les boutons SITE / EMAIL / MDP apparaissent pour tout copier.
- **Comptes jetables** : retirés de Steam quand tu changes de compte, mais gardés dans l'appli.
  **Les comptes principaux ne sont jamais retirés.**
- **Bibliothèque** : onglets Jeux, Par compte, Favoris (cœur au survol), Ajoutés récemment ; recherche ;
  statut de chaque jeu (pas de barre = pas commencé, orange = en cours, vert = terminé, clic droit pour changer).
- **Ajouter un compte** : cherche le jeu sur le Steam Store, choisis le visuel, puis identifiant, mot de passe,
  e-mail facultatif et la partie Steam Guard.
- **Sauvegarde** : export / import d'un seul fichier chiffré, avec un rappel une fois par mois.
- **7 thèmes** (Options → Thème) : Steam, Weeb (pétales de sakura), Minuit, Hiver (neige), Océan (bulles),
  Forêt (lucioles), Lave (braises).

## Où sont les fichiers

| Fichier | C'est quoi |
| --- | --- |
| `Documents\SteamSwitcher\Ne pas supprimer\coffre-steamswitcher.ssv` | tes comptes, chiffrés |
| `%LOCALAPPDATA%\SteamSwitcher\cle-auto.dpapi` | clé du déverrouillage auto (seulement si la case est cochée) |
| `%LOCALAPPDATA%\SteamSwitcher\coffre-steamswitcher.ssv.bak` | version d'avant du coffre |
| `%LOCALAPPDATA%\SteamSwitcher\sauvegardes-steam\` | copie des fichiers de Steam avant chaque modification |
| `%LOCALAPPDATA%\SteamSwitcher\journal.txt` | ce que fait l'appli (jamais de mot de passe dedans) |

## Premier lancement

1. Choisis un **mot de passe maître** (8 caractères minimum). **Si tu l'oublies, tout est perdu** : personne ne peut le récupérer.
2. Les comptes déjà mémorisés dans Steam deviennent les comptes principaux.
3. « Déverrouiller tout seul sur ce PC » : l'appli s'ouvre sans redemander le mot de passe
   (clé protégée par ta session Windows, valable seulement sur ce PC).

## Chiffrement

- **AES-256-GCM** (chiffre et détecte toute modification), via l'API de chiffrement de Windows (CNG).
- Clé tirée du mot de passe maître avec **PBKDF2-HMAC-SHA256, 600 000 tours**, sel aléatoire de 16 octets.
- Nonce aléatoire de 12 octets neuf à chaque sauvegarde ; l'en-tête (version, tours, sel) est authentifié.
- Format : `SSV1` | tours | sel | nonce | tag | données chiffrées (JSON UTF-8).
- `Tests.exe` compare avec les **vecteurs de test officiels** d'AES-GCM et de PBKDF2, et vérifie qu'un mauvais
  mot de passe ou un fichier modifié est refusé.
- Presse-papiers : un mot de passe copié n'entre pas dans l'historique Win+V ni le cloud, et il est effacé après 30 s.
- À savoir : avec le déverrouillage auto, un programme lancé sous ta session Windows pourrait ouvrir le coffre.
  Décoche-le pour taper le mot de passe maître à chaque fois.

## Compiler

Rien à installer : le compilateur C# de .NET Framework 4.8 est fourni avec Windows.

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1          # -> bin\SteamSwitcher.exe
powershell -ExecutionPolicy Bypass -File .\build.ps1 tests    # + bin\Tests.exe
```

Si un dossier `..\SteamSwitcher\` existe à côté de celui du code, `build.ps1` (sans `tests`) y remplace l'exe.

## À savoir

Acheter ou revendre des comptes Steam est interdit par les conditions de Steam : le vendeur d'origine peut
récupérer le compte, et Steam peut le bannir.

## Licence

MIT, voir [LICENSE](LICENSE).
