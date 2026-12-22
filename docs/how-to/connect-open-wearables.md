# Connect Chalker to Open Wearables

Chalker receives weigh-ins from Withings, and will receive workouts from Polar, through [Open Wearables](https://github.com/the-momentum/open-wearables) ([ADR 0058](../explanation/adr/0058-withings-through-open-wearables.md)). This page gives Chalker its API key, replaces that key, links an athlete to a user who already exists in the portal, and checks with a real scale what the decision relies on. Athletes connect Withings from Profil, « Applis et appareils » (#832): Chalker creates their user in Open Wearables, and they never see its portal.

This is an operator task. You need `kubectl` and `kubeseal` on the cluster, a checkout of `homelab-kubernetes-apps`, and the account of the [portal](https://open-wearables.hoareau-marion.eu). How Open Wearables itself is set up is in `apps/open-wearables/README.md` of that repository.

Chalker reads these settings since #832, at start. Without them, no page mentions Withings. Connecting from Profil also needs the redirect of the gateway (`apps/open-wearables/route.yaml` in `homelab-kubernetes-apps`): the provider returns to the address of Open Wearables, and the gateway sends that `GET` on to Chalker's `/profile/withings/return` or `/profile/polar/return`, with its query. The Polar redirect is merged once the page that serves it is deployed (#862), or a return from Polar lands on a 404.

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

Chalker creates a user in Open Wearables when an athlete connects Withings for the first time. To keep the data of a user created in the portal before, write its identifier in the athlete's row **before** that first connection. Rarely needed: an athlete who connects from Profil gets a user of their own.

Since the redirect of the gateway, Withings is connected from Profil only, for such a user too: a connection made in the portal would come back to Chalker without the cookie of a consent asked there, and connect nothing. A user attached here that is already connected in Open Wearables shows as connected in Profil.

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

To do once, before #833 is built, now that the connection is made from Profil. Write the answers in #831 as yes or no: no weight and no identifier.

### Prepare

1. The settings `PULL_SYNC_LOOKBACK` and `WITHINGS_DEFAULT_SCOPE` must be in the running pods. This must print both:

   ```bash
   kubectl -n open-wearables exec deploy/worker -- printenv PULL_SYNC_LOOKBACK WITHINGS_DEFAULT_SCOPE
   ```

   If it does not, restart the pods, then run it again:

   ```bash
   kubectl -n open-wearables rollout restart deployment api worker scheduler
   ```

2. In Chalker, connect Withings from Profil, « Applis et appareils ». If it was connected before with a wider access, choose « Déconnecter Withings » first, then connect again. Then find the identifier of your user in Open Wearables, which the commands below need:

   ```bash
   kubectl -n chalker exec deploy/postgres -- sh -c 'psql -U "$POSTGRES_USER" -d "$POSTGRES_DB" -Atc "select wearables_user_id from athletes where wearables_user_id is not null"'
   ```

   With several athletes connected, find yours in the portal: the user created last when you connected.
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
         -d types=skeletal_muscle_mass \
         -d start_time="$(date -u -d '10 days ago' +%FT%TZ)" -d end_time="$(date -u -d tomorrow +%FT%TZ)" |
       jq -c '.data | group_by(.timestamp)[] | {at: .[0].timestamp} + (map({(.type): .value}) | add)'
   }
   ```

### Check

After each change, choose **Sync now** on the Withings connection of your user in the portal, wait a minute, and run `weighins`.

| # | Do | Expect |
| --- | --- | --- |
| 1 | Connect Withings from Profil | The consent page asks for the body measurements, not for the activity or the sleep, and Profil then says « Withings est connecté » |
| 2 | Weigh yourself, and wait until the Withings application shows it | The weigh-in arrives, although only the body measurements were accepted |
| 3 | Look at its line | `weight`, `body_fat_mass` and `skeletal_muscle_mass` are on the same line, so at the same instant, with the values of the Withings application |
| 4 | Correct the weight of a weigh-in of the last 7 days in the Withings application | The same instant shows the new weight, and there is no second line |
| 5 | Delete a weigh-in in the Withings application | Its line is still there |

Open Wearables may mark these syncs as partial or failed: it still asks for the workouts, the activity and the sleep, which were refused. Only the lines of `weighins` count.

One more answer is useful to #832 and #833:

| # | Do | Look at |
| --- | --- | --- |
| 6 | Last: withdraw the access of the application in your Withings account, and look at the connection in the portal and at Profil 4 hours later | Does it say that the access is lost (« Connexion perdue » in Profil), or does it still look connected? |

Then close the way to the API with Ctrl+C in the second terminal, and forget the key in the first one:

```bash
unset key user
```

After check 6, connect Withings again from Profil if you want to keep collecting your data.

## Polar

Polar goes the same way as Withings: the athlete connects from Profil, « Applis et appareils » (#862), Chalker creates their user in Open Wearables, and the gateway sends the return of Polar to Chalker. The facts below come from the source of Open Wearables 0.11.0 and from Polar's AccessLink documentation; the checks that need a watch are in the next section.

### What is asked and collected

- Polar's AccessLink has no fine-grained scopes. Open Wearables asks for `accesslink.read_all` (`POLAR_DEFAULT_SCOPE`, not set here): everything the account gives to a partner. It cannot be narrowed, as `WITHINGS_DEFAULT_SCOPE` narrows Withings.
- At each hourly sync Open Wearables reads the workouts uploaded to Polar Flow after the connection, within the last 30 days (AccessLink only returns those), and the sleep, the daily activity (steps, calories, active time), the continuous heart rate, the nightly recharge, the cardio load and Polar's other recovery measures (SleepWise, skin temperature, SpO2, ECG) that the account has. A Polar workout only carries type, start, duration, average and maximum heart rate, calories and distance.
- Open Wearables registers the athlete at AccessLink when they connect (`POST /v3/users`), which AccessLink requires before any data is given.
- On the first connection Open Wearables asks for the last 90 days; Polar gives less. AccessLink's `/v3/exercises` returns only the exercises uploaded to Flow after the user's registration with the client, within 30 days, so no workout history arrives on the first connection. Sleep and nightly recharge have 28 days. `PULL_SYNC_LOOKBACK` (7 days, for every provider) only widens the window of the following syncs.
- Polar's webhooks are not set up here, so a workout arrives with the next hourly sync after the watch has uploaded it to Polar Flow, not at once.

### Connect, and what the gateway does

1. The redirect must be merged (`apps/open-wearables/route.yaml`): `GET /api/v1/oauth/polar/callback` goes to `https://chalker.hoareau-marion.eu/profile/polar/return` with its query. `HEAD` and the other methods still reach Open Wearables.
2. The return address registered at Polar stays `https://open-wearables.hoareau-marion.eu/api/v1/oauth/polar/callback`.
3. A Polar connection started from the portal now ends on Chalker's Profil with « échec » and connects nothing.

### Check with a real watch

To do once, after #862 is deployed and the redirect merged. Write the answers in #861 as yes or no: no identifier, no heart rate.

1. In Chalker, connect Polar from Profil. Polar's consent page asks for the access to your data, and Profil then says that Polar is connected.
2. Find your user in Open Wearables and open a way to the API as in "Prepare" of the Withings check (the steps 2 to 4, without the `weighins` function). Then list the workouts of the last 40 days:

   ```bash
   workouts() {
     printf 'X-Open-Wearables-API-Key: %s' "$key" |
       curl -sS --fail-with-body -G -H @- "http://localhost:8000/api/v1/users/$user/events/workouts" \
         -d provider=polar -d limit=100 \
         -d start_date="$(date -u -d '40 days ago' +%FT%TZ)" -d end_date="$(date -u -d tomorrow +%FT%TZ)" |
       jq -c '.data[] | {start: .start_datetime, type, duration: .duration_seconds}'
   }
   ```

3. Right after the connection, run `workouts` (choose **Sync now** on the Polar connection of your user in the portal first, and wait a minute): no past workout is expected, only the sleep, which arrives at once. The owner's trial on 2026-12-21 confirmed it: 21 nights of sleep, no workout. A workout only appears once it is uploaded to Polar Flow after the connection.
4. Record a workout with the watch, synchronise the watch with Polar Flow, and note the time. Run `workouts` every 15 minutes: write the delay between the synchronisation and the line. The hourly sync is the expected upper bound.
5. Last, withdraw the access (below) and look at Profil.

Then close the way to the API and forget the key: `unset key user`.

### Disconnect and withdraw

- Chalker's « Déconnecter Polar » (#862) calls `DELETE /api/v1/users/<user>/connections/polar` on Open Wearables. Open Wearables first calls AccessLink's `DELETE /v3/users/<polar user>`, which revokes the access token and deregisters the athlete from the application, then revokes the connection and clears its tokens. The data already collected stays in Open Wearables.
- Deleting the data (`DELETE /api/v1/users/<user>/connections/polar/data`) does the same and removes the workouts, sleep and other data of Polar. Deleting the Open Wearables user (`DELETE /api/v1/users/<user>`) deregisters every provider the same way, then deletes everything.
- The deregistration is best-effort: if AccessLink does not answer, Open Wearables logs the failure and still revokes the connection on its side, and the access stays granted at Polar.
- From the Polar side, the athlete can also withdraw their consents from the Settings page of Polar Flow, or at <https://account.polar.com>. Polar's documentation does not name a « connected applications » page, so the exact wording is not verified: read it on the screen, and write it here.

## Garmin

Garmin is connected from Profil like Polar (#948, [ADR 0062](../explanation/adr/0062-garmin-through-open-wearables.md)), but it pushes its data to a public webhook, so it stays off until everything is ready. Turn `Chalker__Wearables__GarminEnabled` on for every athlete at once, in this order:

1. Open Wearables runs a release that checks the secret token of Garmin's webhook address, and the webhook and the redirect of `GET /api/v1/oauth/garmin/callback` to `/profile/garmin/return` are open (#947).
2. Chalker uses the workouts and nights Garmin sends (#950).
3. « Confidentialité » (`/privacy`) says what Garmin sends.
4. Set the variable to `true` in the Deployment of Chalker, connect a Garmin account from Profil in a real browser, and check that Garmin's consent page opens: a blocked redirect shows as a `form-action` error in the console, and names the origin to add to `WearableApp.Garmin`.

To turn it off again, disconnect the athletes from Profil first: off, « Déconnecter » is hidden too.
