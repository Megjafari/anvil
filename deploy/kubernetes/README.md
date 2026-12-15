# Kubernetes

Runs Anvil in a cluster with Kustomize, which is built into `kubectl`. PostgreSQL, the runner, the API and the web app run in the namespace `anvil`. Sessions run as pods in `anvil-sessions`, the only namespace where the runner can create anything.

| Directory | Use |
| --- | --- |
| `base` | Everything except a way in |
| `tailscale` | `base`, published in your tailnet by the Tailscale operator |
| `tailscale-kata` | `tailscale`, with Docker in every session, each session in a Kata VM of its own |
| `kind` | `base` with locally built images and smaller sessions, for testing |

## Requirements

- A default storage class.
- A network plugin that enforces NetworkPolicy, such as the one in k3s, Calico or Cilium. **With one that ignores policies, sessions can reach the API, the runner and the database.**
- For `tailscale`: the [Tailscale Kubernetes operator](https://tailscale.com/kb/1236/kubernetes-operator) in the namespace `tailscale`, with MagicDNS and HTTPS enabled for the tailnet.

## Install

Create the file with settings and fill it in. It is not committed.

```bash
cp deploy/kubernetes/.env.anvil.example deploy/kubernetes/.env.anvil
```

The variables in `.env.anvil` mean the same as [for Compose](../compose/README.md#start). The Claude Code and GitHub tokens are not in it: set them on the Settings page once Anvil runs. The runner keeps them in the Secret `anvil-credentials` in `anvil-sessions`, and new sessions get them.

To show your own logo in the menu, put it in the ConfigMap `anvil-brand`; the web pod serves it at `/brand/logo.png`:

```sh
kubectl -n anvil create configmap anvil-brand --from-file=logo.png=<your logo>.png
kubectl -n anvil rollout restart deployment/web
```

Set `ANVIL_ALLOWED_USERS` to your Tailscale login, `ANVIL_WEB_URL` to `https://anvil.<tailnet>.ts.net` and `ANVIL_PREVIEW_URL` to `https://anvil-preview.<tailnet>.ts.net`, where the second ingress publishes previews.

```bash
kubectl apply -f deploy/kubernetes/base/namespaces.yaml
```

```bash
kubectl -n anvil create secret generic anvil --from-env-file=deploy/kubernetes/.env.anvil
```

```bash
kubectl apply -k deploy/kubernetes/tailscale
```

Without Tailscale, apply `deploy/kubernetes/base`, leave `ANVIL_ALLOWED_USERS` empty and open http://127.0.0.1:8080 through a port forward:

```bash
kubectl -n anvil port-forward svc/web 8080
```

## Update

```bash
kubectl apply -k deploy/kubernetes/tailscale && kubectl -n anvil rollout restart deployment
```

Nodes keep the agent image they already have for a tag. To update it, set `SessionContainers__Image` in `base/kustomization.yaml` to a `sha-` tag.

After changing a secret, recreate it and restart the deployments. Changing `POSTGRES_PASSWORD` does not change the password of an existing database.

## Network

| From | May reach |
| --- | --- |
| Sessions and checkouts | DNS and public addresses. Not Anvil, the cluster, your local network or your tailnet |
| Web | API |
| API | Runner, PostgreSQL, and port 443 for Telegram |
| Runner | Ports 443 and 6443, for GitHub and the Kubernetes API |
| PostgreSQL | DNS only |

Only Anvil's own Tailscale proxy can reach the web app, since anything else could forge the `Tailscale-User-Login` header. If your nodes have public addresses, add them to `except` in `base/session-network-policies.yaml`.

## Docker in sessions

`tailscale-kata` gives every session a Docker daemon of its own, so `docker build`, `docker run` and `docker compose` run on the cluster instead of your computer. The daemon runs privileged next to the agent, which is only safe because each session pod is a small VM: it needs [Kata Containers](https://katacontainers.io) with a RuntimeClass named `kata`. Checkout pods keep the normal runtime.

The component `components/docker-in-kata` sets `Kubernetes__RuntimeClass` and `Kubernetes__DockerImage` for the runner, lowers Pod Security in `anvil-sessions` from `restricted` to `privileged`, and adds an admission policy in its place: privileged or root containers only in Kata, and no node namespaces or host paths at all. How the daemon is set up is in [docker/README.md](../../docker/README.md).

Each session then also reserves 512 MiB for the daemon, may use up to `Kubernetes__DockerMemoryBytes` (2 GiB) for it and the containers it runs, and keeps images on a sparse disk image of `Kubernetes__DockerStorageBytes` (10 GiB) on the node's disk. Images are pulled again after a session is stopped and started.

## Several nodes

The mirror claim is `ReadWriteOnce`. With node-local storage, such as the default in k3s and kind, every session therefore runs on the node that holds it. To spread sessions out, use a storage class with `ReadWriteMany` for `anvil-mirrors`, and for the session claims one that can be attached to any node.

Each session reserves half a CPU and 4 GiB by default, and may use up to 2 CPUs when the node has room. It stays `Pending` when no node has room for the reservation. Change `Kubernetes__CpuRequest`, `SessionContainers__Cpus` and `SessionContainers__MemoryBytes` to fit more.

## Test with kind

```bash
docker build -t anvil-api:dev -f src/Anvil.Api/Dockerfile . && docker build -t anvil-runner:dev -f src/Anvil.Runner/Dockerfile . && docker build -t anvil-web:dev web && docker build -t anvil-agent:dev agent
```

```bash
kind create cluster --name anvil && kind load docker-image --name anvil anvil-api:dev anvil-runner:dev anvil-web:dev anvil-agent:dev
```

Then create the namespaces and secrets as above, apply `deploy/kubernetes/kind` and use the port forward.

## Remove

This deletes the database and every session's work:

```bash
kubectl delete -k deploy/kubernetes/tailscale
```

## Known gaps

Kubernetes has no process limit per pod, so `SessionContainers:PidsLimit` does not apply. Set `podPidsLimit` on the kubelet instead.
