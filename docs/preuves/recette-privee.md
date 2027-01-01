# Livraison d'une image privée en recette

[Exécution GitHub Actions 53073550139](https://github.com/Imadelgabbas/BoutiqueApp/actions/runs/53073550139) · commit `5464647` · version `recette-cache-v2`

La branche temporaire `test/recette-cache` a reçu une identité fédérée limitée au test. Le workflow a utilisé cette branche à la place de master et activé la recette pour cette exécution. Le Dockerfile portait un numéro de version distinct. La production est restée inchangée.

## Observations du 1er janvier 2027, heures UTC

| Heure | Résultat observé |
|---|---|
| 02 h 11 min 06 s | L’agent confirme l’import dans containerd. |
| 02 h 11 min 07 s | Le serveur confirme le même digest. |
| 02 h 11 min 08 s | GitHub envoie la demande de mise à jour à K3s. |
| 02 h 11 min 51 s | GitHub vérifie la signature et confirme la disponibilité de la recette. |

Image vérifiée sur chaque VM et dans les deux pods prêts après déploiement

`ghcr.io/imadelgabbas/boutiqueapp@sha256:2125b245ec20bf02d9a980dd2b8cdcf9cb7a4cf54cb61819a86442105562a544`

Les contrôles HTTPS de `/health/ready`, `/`, `/Produits` et `/Users/Login` ont tous rendu HTTP 200 depuis le serveur. Les deux pods étaient sur l’agent. Le développement a conservé `boutiqueapp:a4951c1`.

## Reproduire le test

Les services doivent être installés sur les deux VM en marche. Voir [le guide CI/CD](../ci-cd.md). Le transfert se fait de GHCR vers le runner GitHub, puis via Azure Blob privé vers les deux VM. Aucun transfert de l’image ni ordre de déploiement depuis le PC n’a été nécessaire après le push. Le premier essai a nécessité une correction du nom enregistré par containerd. Le second a réussi sans modification pendant la livraison.

Le test ne modifie pas la branche master. Pour lancer ensuite la livraison habituelle, intégrer le workflow sur master et activer RECETTE_ENABLED dans GitHub. La désallocation des VM interrompt le site et les services de transfert.
