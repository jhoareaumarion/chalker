# Turn a feature on or off

Some features sit behind a switch: an environment variable read once at startup. This page shows how to flip one in the cluster, and how to put a new feature behind a switch.

The switches today:

| Variable | Default | Feature | Decision |
| --- | --- | --- | --- |
| `Chalker__Features__Warmup` | `true` | Mark a Strength or Renfo part, or one of its sets, as warm-up; marked work counts nothing in the muscle map | [0028](../explanation/adr/0028-warm-up-for-strength-and-renfo.md) |

The full list of variables is in [configuration](../reference/configuration.md).

## Flip a switch in the cluster

The settings live in the `cm` ConfigMap of `apps/chalker/cm.yaml` in `homelab-kubernetes-apps`. Argo CD syncs that repository.

1. On a branch of `homelab-kubernetes-apps`, add or change the variable under `data`. Quote the value:

   ```yaml
   data:
     # Warm-up flag on Strength and Renfo parts and sets (ADR 0028).
     Chalker__Features__Warmup: "false"
   ```

2. Open a pull request and merge it. Argo CD applies the ConfigMap.
3. Restart the pods: the ConfigMap is read through `envFrom`, so running pods keep the old value until they restart.

   ```sh
   kubectl -n chalker rollout restart deployment/chalker
   kubectl -n chalker rollout status deployment/chalker
   ```

4. Check: a value other than `true` or `false` stops the pod at startup, with a log line naming the variable. If the rollout hangs, read `kubectl -n chalker logs deployment/chalker`.

To go back to the default, delete the line, then restart the pods the same way.

Locally, set the variable before `dotnet run`: `Chalker__Features__Warmup=false dotnet run --project src/Chalker.Web`.

## Put a new feature behind a switch

Follow what was done for the warm-up flag (#148). A new feature starts off; the warm-up flag was turned on by default later (#220).

1. **Read the switch.** In `src/Chalker.Web/Operations/Settings.cs`, add a `bool` to `ChalkerSettings`, defaulting to `false`, and read it in `Load` with `reader.Bool("Chalker:Features:<Name>", false)`. Name it `Chalker:Features:<Name>`; the environment variable is `Chalker__Features__<Name>`.
2. **Use it where the feature shows or acts.** `ChalkerSettings` is a singleton:
   - inject it into page models and services through their constructors;
   - inject it into a view with `@inject Chalker.Web.Operations.ChalkerSettings Settings`.

   Keep the domain free of settings: pass a plain `bool` to the domain function that needs it, with the current behaviour as its default.
3. **Keep the data when off.** Hide the controls, but carry values already saved as hidden fields, so that editing a record while the feature is off does not erase them. Turning the feature back on then shows them as they were. Do not drop columns for a feature that may come back.
4. **Test both positions.** Web tests start the app lazily, so a test can turn the switch on before its first request:

   ```csharp
   _app.Settings["Chalker:Features:<Name>"] = "true";
   var browser = await _app.SignedInBrowser(StubUser.Member());
   ```

   Cover the feature on, and off: nothing offered, nothing shown, and saved values kept. In `SettingsTests`, check the default and that a value like `yes` is refused.
5. **Document it:**
   - a row in [configuration](../reference/configuration.md) and in the table at the top of this page;
   - the feature's line in [features](../reference/features.md);
   - an ADR when hiding the feature changes a rule (as ADR 0022 amends ADR 0020).
