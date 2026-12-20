# Connect Chalker to Open Wearables

Chalker receives weigh-ins from Withings through [Open Wearables](https://github.com/the-momentum/open-wearables) ([ADR 0058](../explanation/adr/0058-withings-through-open-wearables.md)). This page gives Chalker its API key, replaces that key, links an athlete to a user who already exists in the portal, and checks with a real scale what the decision relies on.

This is an operator task. You need `kubectl` and `kubeseal` on the cluster, a checkout of `homelab-kubernetes-apps`, and the account of the [portal](https://open-wearables.hoareau-marion.eu). How Open Wearables itself is set up is in `apps/open-wearables/README.md` of that repository.

Chalker does not read these settings yet: #832 does it. Until then they can be in place without any effect.

| Variable | Where | Value |
| --- | --- | --- |
| `Chalker__Wearables__BaseUrl` | `cm` ConfigMap, `apps/chalker/cm.yaml` | `http://api.open-wearables.svc.cluster.local:8000` |
| `Chalker__Wearables__ApiKey` | `secrets` SealedSecret, `apps/chalker/secrets.sealed.yaml` | the key created below |

The key opens the data of every user of Open Wearables. Never paste it in an issue, a commit, a chat or a command.

## Give Chalker its key

1. In the portal, open **Settings → Credentials**. Under **API keys**, choose **New key** and name it `chalker`. The key is shown only once: keep the page open until step 3.
2. In `homelab-kubernetes-apps`, on a new branch from `main`, run this from the root, in bash. It asks for the key without showing it, and adds it to the file without touching the other values:

   ```bash
   read -rsp "API key (hidden): " key; echo " ${#key} characters"
   printf %s "$key" |
     kubectl create secret generic secrets -n chalker --dry-run=client -o yaml \
       --from-file=Chalker__Wearables__ApiKey=/dev/stdin |
     kubeseal --controller-name sealed-secrets-controller --controller-namespace kube-system \
       -o yaml --merge-into apps/chalker/secrets.sealed.yaml
   unset key
   ```

   It must say 35 characters. If not, run it again.
3. Check that `git diff` shows one line added, `Chalker__Wearables__ApiKey`, with an encrypted value. Then close the page of the portal.
4. Add the address to `apps/chalker/cm.yaml`, under `data`:

   ```yaml
   # Withings through Open Wearables (Chalker's ADR 0058). The key is in secrets.sealed.yaml.
   Chalker__Wearables__BaseUrl: "http://api.open-wearables.svc.cluster.local:8000"
   ```

5. Open a pull request and merge it. Once Argo CD has applied it, restart Chalker, which reads its settings only when it starts:

   ```bash
   kubectl -n chalker rollout restart deployment/chalker
   kubectl -n chalker rollout status deployment/chalker
   ```

6. Check that the key arrived, without showing it. The answer must be 35:

   ```bash
   kubectl -n chalker get secret secrets -o json | jq '.data["Chalker__Wearables__ApiKey"] | @base64d | length'
   ```

## Replace the key

Do it when the key may have leaked. Do not use **Rotate** in the portal: it stops the old key at once, before Chalker has the new one.

1. Create a second key in the portal and follow the steps above with it. The same command replaces the old value.
2. Once Chalker has restarted, delete the old key in the portal.

If the key has leaked, delete it first. Chalker then receives nothing until it has the new one; the weigh-ins are not lost.

## Give an athlete a user created in the portal

Chalker creates a user in Open Wearables when an athlete connects Withings for the first time. To keep the data of a user created in the portal before, write its identifier in the athlete's row **before** that first connection. The column arrives with #832.

1. In the portal, open the user and copy its **User ID**. Check that it is the right person: the athlete will see this user's weigh-ins.
2. Open the database:

   ```bash
   kubectl -n chalker exec -it deploy/postgres -- sh -c 'psql -U "$POSTGRES_USER" -d "$POSTGRES_DB"'
   ```

3. Find the athlete, then write the identifier:

   ```sql
   select id, display_name, wearables_user_id from athletes order by display_name;
   update athletes set wearables_user_id = '<User ID>' where id = '<athlete id>' and wearables_user_id is null;
   ```

   `UPDATE 1` means it is done. `UPDATE 0` means that the athlete already has a user: do not replace it, delete the one of the portal instead.

## Check with a real scale

To do once, before #832 is built, and again after an update of Open Wearables. Write the answers in #831 as yes or no: no weight and no identifier.

### Prepare

1. The settings `PULL_SYNC_LOOKBACK` and `WITHINGS_DEFAULT_SCOPE` must be in the running pods. This must print both:

   ```bash
   kubectl -n open-wearables exec deploy/worker -- printenv PULL_SYNC_LOOKBACK WITHINGS_DEFAULT_SCOPE
   ```

   If it does not, restart the pods, then run it again:

   ```bash
   kubectl -n open-wearables rollout restart deployment api worker scheduler
   ```

2. In the portal, open your user, or create one with **Add user**. If Withings is already connected, choose **Delete all data** in the menu of the connection: it was accepted with a wider access.
3. In a second terminal, open a way to the API:

   ```bash
   kubectl -n open-wearables port-forward svc/api 8000:8000
   ```

4. In the first one, in bash, define the command that shows the weigh-ins of the last 10 days, one line for each instant:

   ```bash
   read -rp "User ID: " user; read -rsp "API key (hidden): " key; echo
   weighins() {
     printf 'X-Open-Wearables-API-Key: %s' "$key" |
       curl -sS --fail-with-body -G -H @- "http://localhost:8000/api/v1/users/$user/timeseries" \
         -d provider=withings -d limit=1000 -d types=weight -d types=body_fat_mass \
         -d types=skeletal_muscle_mass -d types=height \
         -d start_time="$(date -u -d '10 days ago' +%FT%TZ)" -d end_time="$(date -u -d tomorrow +%FT%TZ)" |
       jq -c '.data | group_by(.timestamp)[] | {at: .[0].timestamp} + (map({(.type): .value}) | add)'
   }
   ```

### Check

After each change, choose **Sync now** on the Withings connection in the portal, wait a minute, and run `weighins`.

| # | Do | Expect |
| --- | --- | --- |
| 1 | Connect Withings from the portal | The consent page asks for the body measurements, not for the activity or the sleep |
| 2 | Weigh yourself, and wait until the Withings application shows it | The weigh-in arrives, although only the body measurements were accepted |
| 3 | Look at its line | `weight`, `body_fat_mass` and `skeletal_muscle_mass` are on the same line, so at the same instant, with the values of the Withings application |
| 4 | Correct the weight of a weigh-in of the last 7 days in the Withings application | The same instant shows the new weight, and there is no second line |
| 5 | Delete a weigh-in in the Withings application | Its line is still there |

Open Wearables may mark these syncs as partial or failed: it still asks for the workouts, the activity and the sleep, which were refused. Only the lines of `weighins` count.

Three more answers are useful to #832 and #833:

| # | Do | Look at |
| --- | --- | --- |
| 6 | On another user of the portal, start the connection and refuse | You must arrive on Profil in Chalker. Delete that user afterwards |
| 7 | Run `weighins` with `365 days ago` in place of `10 days ago` | Is there a `height`? Open Wearables only fetched 90 days, so a height typed before that may be missing |
| 8 | Last: withdraw the access of the application in your Withings account, and look at the connection in the portal 4 hours later | Does it say that the access is lost, or does it still look connected? |

Then close the way to the API with Ctrl+C in the second terminal, and forget the key in the first one:

```bash
unset key user
```

After check 8, connect Withings again if you want to keep collecting your data.
