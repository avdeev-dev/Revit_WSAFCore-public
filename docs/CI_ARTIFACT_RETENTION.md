## Retention of CI artifacts

Intermediate GitHub Actions artifacts expire after 7 days. Save accepted CMD Initial Install and LOCAL_UPDATE packages, release descriptors, hashes and acceptance evidence separately before expiry. This is not a change to on-disk rollback or release retention. Existing artifacts retain their original expiry unless deleted. Historical branches may still have old workflow settings; repository-level default should also be set to 7 days by the owner. Developer Center is deferred.
