# 0011. Container image, configuration, management port and logs

- Status: accepted by the owner on 2026-12-04
- Date: 2026-12-04
- Issues: #6, #16, #18, #22

## Context

Chalker ships as one image on ghcr.io for linux/amd64 and runs as a single replica on the owner's k3s cluster, deployed by Argo CD from `homelab-kubernetes-apps`.

- #16: non-root user, read-only root file system, configuration only from the environment or mounted files, clean stop on SIGTERM within 30 seconds, `/healthz` and `/readyz`.
- #18: requests from the internet to `/healthz` or `/readyz` must not get the health response.
- #22: more than 20 requests per second from one client get 429.

What the cluster offers, read from the GitOps repository on 2026-12-04: a Cilium gateway that terminates TLS, with one listener per app; Alloy, which ships every pod's standard output to Loki with namespace, pod and container labels and no parsing; Prometheus with a hand-written list of scrape jobs (no discovery by annotation); kube-state-metrics; Grafana. No trace store.

## Decision

**Image.** A multi-stage `Dockerfile`: build with the .NET 11 SDK image, run on `mcr.microsoft.com/dotnet/aspnet:11.0-resolute-chiseled-extra`, pinned by digest (.NET 11 by the owner's decision, ADR 0001; its chiseled images are built on Ubuntu 26.04, where the .NET 10 ones proposed first were on Ubuntu 24.04). This base has no shell and no package manager, runs as a non-root user by default, and its `extra` variant includes ICU and time-zone data, which ADR 0009 needs. The application is published framework-dependent, without trimming or native compilation. One image serves both modes, web and `migrate` (ADR 0003).

**File system.** The application writes nothing to its image. The only writable path is an `emptyDir` on `/tmp`. Data-protection keys and sessions are in the database (ADR 0003, 0004).

**Two ports.**

| Port | Purpose | Reachable from |
| --- | --- | --- |
| 8080 | the application | the Service and the HTTPRoute |
| 8081 | management: `/healthz`, `/readyz` | the kubelet only; not in the Service |

The health endpoints do not exist on port 8080, so a request for them from the internet is treated like any unknown path. `/healthz` checks nothing and reveals nothing. `/readyz` checks that the database is reachable and has no pending migration; it does not check Keycloak.

**Configuration.** Environment variables only, with ASP.NET Core's double-underscore convention under the `Chalker__` prefix. Secrets arrive as environment variables from Sealed Secrets, as the other apps in the homelab do. The application fails at startup, with a message naming the key, if a required setting is missing or malformed. The keys are in the [configuration reference](../../reference/configuration.md).

**Behind the gateway.** TLS ends at the gateway. The application takes its public scheme and host from `Chalker__PublicUrl` (ADR 0004) and sends `Strict-Transport-Security` itself. The client address is taken from `X-Forwarded-For` only when the request comes from a network listed in `Chalker__TrustedProxies`.

**Rate limiting in the application**, with ASP.NET Core's built-in rate limiter: 20 requests per second per client address, 429 beyond. The management port is exempt.

**Shutdown.** On SIGTERM the server stops accepting requests and lets those in flight finish, with a host shutdown timeout below the pod's 30-second grace period.

**Logs.** One JSON object per line on standard output, using the framework's JSON console formatter. Each request produces one line: method, route template, status, duration, athlete identifier (the internal UUID, never a name), trace identifier. Sign-in, sign-out, group refusal and rate-limit rejections are logged as events. Tokens, cookies, session identifiers and connection strings are never logged; the default level for framework categories is Warning.

**Metrics and traces: none in v1** (confirmed by the owner). #16 puts metrics out of scope, and pod restarts and readiness are already visible through kube-state-metrics. The path `/metrics` on port 8081 is reserved for the day metrics are wanted.

## Alternatives considered

- **Health endpoints on the main port, hidden by an HTTPRoute rule.** The protection would live in another repository; a route edit could expose them. A separate port makes it a property of the application.
- **Alpine or the full Ubuntu base image.** Both carry a shell and a package manager, which is more to patch. Alpine also uses musl, a recurring source of surprises with globalisation.
- **Self-contained or native AOT publishing.** Smaller image, but EF Core and Razor are not a comfortable fit for trimming or AOT, and the framework-dependent image gets runtime patches by a base-image bump.
- **Building the image with the SDK's container support, without a Dockerfile.** Fewer lines, but a Dockerfile is what Renovate, the registry action and the next maintainer expect.
- **Rate limiting at the gateway.** Cilium's Gateway API has no simple per-route rate-limit resource; it would mean hand-written Envoy configuration in the GitOps repository.
- **Serilog or another logging library.** The built-in JSON formatter is enough for Loki's `| json`.
- **A Prometheus endpoint now.** Nobody has asked for it, Prometheus would need a new scrape job, and the OpenTelemetry Prometheus exporter for ASP.NET Core is still a prerelease (1.21.0-beta.1 on NuGet). To be decided when a metric is actually wanted.
- **Mounted files for secrets.** Supported by .NET (key-per-file) and allowed by #16, but the homelab convention is environment variables from secrets; one way is enough.

## Consequences

- The deployment manifest must declare port 8081 for the probes and keep it out of the Service, set `readOnlyRootFilesystem: true` and `runAsNonRoot: true`, and mount an `emptyDir` on `/tmp` (#18).
- Operating Chalker means reading logs in Grafana (`{namespace="chalker"} | json`) and watching pod state. There is no request-rate or latency dashboard in v1.
- If the gateway does not pass the real client address, every user shares one rate-limit bucket: the limit still protects the pod but one heavy client could throttle the others. This must be checked on the cluster during #22.
- The .NET diagnostic socket needs `/tmp`; with the `emptyDir` it works, and it can be turned off by an environment variable if the owner prefers.
- The image has no shell: debugging in the pod means an ephemeral debug container.

## Not verified

- Whether the Cilium gateway forwards the original client address in `X-Forwarded-For` in this cluster, and from which source network the application sees gateway traffic.
- The image was not built. The tag `11.0-resolute-chiseled-extra` was confirmed to exist in Microsoft's registry on 2026-12-04. That the `extra` variant contains ICU and time-zone data, and that the image runs as a non-root user, is stated in the image documentation for the chiseled family and was read for the Ubuntu 24.04 images; it was not checked on the Ubuntu 26.04 image itself. The image check in the pipeline (ADR 0010) settles it.
