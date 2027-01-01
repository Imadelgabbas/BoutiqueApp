# Notification externe Alertmanager
Le chemin SMTP local Mailpit a déjà été testé. Pour l'envoi externe, utiliser un compte Gmail dédié avec 2FA et un mot de passe d'application spécifique (ou adapter le fournisseur et son certificat). Ne jamais copier le mot de passe dans Git, un fichier de preuve ou une commande Azure Run Command.

Le script `k8s/smtp-external.sh` demande interactivement le compte, le destinataire autorisé et le mot de passe masqué. Il crée un Secret Kubernetes et une AlertmanagerConfig qui ajoute le receiver externe avec TLS vérifié et sans supprimer le receiver Mailpit. Il attend la présence du CRD et valide via dry-run serveur ; la configuration réelle n'est pas déclarée testée sans réception dans la boîte cible. Vérifier aussi que le nom de la ressource Alertmanager correspond au cluster et que l'opérateur conserve ces selectors après réinstallation Helm.

Déclencher ensuite une alerte de test unique BoutiqueTestSMTPExternal... (pas de données personnelles, rien à envoyer aux clients) et vérifier la boîte du propriétaire. Si besoin, enlever uniquement la ressource AlertmanagerConfig externe pour désactiver l'envoi. Aucun secret externe n'a été fourni ou configuré à ce stade.

Le premier dry-run du cluster a revele que la version fixe v1beta1 n'est pas servie. Le script detecte maintenant la version CRD servie et le format de matcher regex. Ce correctif doit etre rejoue avec --dry-run sur K3s avant la configuration externe.
