# Connect the Android app to Polar and Withings

The app signs in to Polar and Withings through Chalker, which adds the secret of our application and keeps nothing ([ADR 0069](../explanation/adr/0069-relay-for-polar-and-withings.md), [addresses](../reference/configuration.md#the-relay-for-polar-and-withings)). This page creates the two applications and gives Chalker their secrets. Until then these addresses answer 404 and nothing else changes.

This is done once by the operator, after [Let the Android app sign in](let-the-app-sign-in.md). The two brands are independent: one can be done without the other.

Once done, every member could use these addresses. Nobody but the owner connects before the privacy page describes the relay (ADR 0069, decision 5).

**Never paste an identifier or a secret in a conversation, an issue, a commit or a command.** The script of step 2 is the only place to type them.

## 1. Create the applications

They are new ones, for the app alone. Those of [Open Wearables](connect-open-wearables.md) stay as they are, with their keys and return addresses: at Polar, disconnecting one side of a shared application would cut the other.

| | Polar | Withings |
| --- | --- | --- |
| Where | <https://admin.polaraccesslink.com> | <https://developer.withings.com/dashboard/> |
| Name | Chalker | Chalker |
| Return address | `https://chalker.hoareau-marion.eu/api/v1/apps/polar/return` | `https://chalker.hoareau-marion.eu/api/v1/apps/withings/return` |

Enter the return address exactly so, without a final `/`: the brands compare it character by character. At Polar, remove any other address from the new application. No webhook is needed.

A form may check that the address answers. Before step 2 it answers 404; if a form refuses it for that reason, create the application with another address of the site, do step 2, then correct the address.

## 2. Seal the identifiers and the secrets

In `homelab-kubernetes-apps`, on a new branch from `main`, with `kubectl` and `kubeseal` on the cluster:

```bash
bash apps/chalker/seal-app-keys.sh polar withings
```

The script asks for each value, hides the secrets, and adds four encrypted lines to `apps/chalker/secrets.sealed.yaml`. Name one brand only to seal that one, or to replace its values later.

1. Check that `git diff` shows only `Chalker__Apps__Polar__ClientId`, `Chalker__Apps__Polar__ClientSecret`, `Chalker__Apps__Withings__ClientId` and `Chalker__Apps__Withings__ClientSecret`.
2. Open a pull request and merge it. Once Argo CD has applied it, restart Chalker, which reads its settings only when it starts:

   ```bash
   kubectl -n chalker rollout restart deployment/chalker
   kubectl -n chalker rollout status deployment/chalker
   ```

   If the new pod does not start and its log says that two settings « must both be set, or neither », one of the two is missing. The former pod keeps serving.
3. From outside the homelab, check that both return addresses answer. 200 is right; 404 means that the brand has no application in the running pod:

   ```bash
   curl -I https://chalker.hoareau-marion.eu/api/v1/apps/polar/return
   curl -I https://chalker.hoareau-marion.eu/api/v1/apps/withings/return
   ```

## 3. Keep the codes out of the gateway

Do this before the first real sign-in. The brand puts its code in the address of the return. Chalker logs the route without the query, but the request passes the gateway first. A member of Chalker who read a code there before it is used or expires (30 seconds at Withings, 10 minutes at Polar) could attach it to a sign-in of their own and receive the athlete's token.

The gateway is that of Cilium. Its flows, shown by Hubble, hold the whole address of an HTTP request unless told otherwise. With a made-up value, look at what it keeps:

```bash
curl -s -o /dev/null 'https://chalker.hoareau-marion.eu/api/v1/apps/polar/return?code=made-up-code&state=made-up-state'
hubble observe --since 5m --protocol http -o json | grep -c made-up-code
kubectl -n kube-system logs -l k8s-app=cilium-envoy --since=5m --tail=-1 | grep -c made-up-code
```

Both counts must be 0, and the first command only proves something if `hubble observe` shows other requests to Chalker. If a count is not 0, turn the queries off in the values of Cilium, then check again:

```yaml
hubble:
  redact:
    enabled: true
    http:
      urlQuery: true
```

Look also at anything placed in front of the gateway, such as a proxy or a tunnel. What a gateway may keep of this address: the time, the client, the path and the status. Never the query, nor the bodies or the header `Authorization` of the other addresses.

## If a sign-in fails

The log of Chalker names the brand, the step, a reason and a number:

| Log | Meaning |
| --- | --- |
| `Polar exchange failed: our application refused` | The identifier or the secret of Polar is wrong: seal them again. |
| `Withings exchange failed: error of Withings (status 342)` | Withings' « OAuth credentials are absent or incorrect »: probably the identifier or the secret. |
| `... failed: code refused` | The code was too old or already used. At Withings it lasts 30 seconds. |
| `Withings exchange failed: error of Withings (status 293)` | Withings' « The callback URL is either absent or incorrect »: compare it with step 1. |
| `Withings renewal failed: error of Withings (status <number>)` | If it comes back for an athlete whose access was withdrawn, this is the number of a dead renewal token, which Withings does not document: add it to `RelayClient.Renew`, so that the app can say « Connexion perdue ». |
| `... failed: no answer in time` or `no answer` | The brand was not reached within 10 seconds. |

The page « Cette connexion est terminée » after the consent means that the sign-in was already used, is older than 15 minutes, or that Chalker restarted meanwhile: start again from the app.

## Replace a secret

Make a new one at the brand and run the script of step 2 for that brand. The athletes stay connected as far as our side goes; whether a brand keeps the tokens given under the former secret is not documented.

## Try it on a workstation

`Chalker__Apps__ReturnScheme=eu.hoareaumarion.chalker.test` returns to « Chalker test » instead of the app. Leave it out in the cluster: anybody can build an application with that name.
