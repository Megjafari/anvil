# Kubernetes

Runs Anvil in a cluster with Kustomize, which is built into `kubectl`. PostgreSQL, the runner, the API and the web app run in the namespace `anvil`. Sessions run as pods in `anvil-sessions`, the only namespace where the runner can create anything.

| Directory | Use |
| --- | --- |
| `base` | Everything except a way in |
| `tailscale` | `base`, published in your tailnet by the Tailscale operator |
| `kind` | `base` with locally built images and smaller sessions, for testing |

## Requirements

- A default storage class.
- A network plugin that enforces NetworkPolicy, such as the one in k3s, Calico or Cilium. **With one that ignores policies, sessions can reach the API, the runner and the database.**
- For `tailscale`: the [Tailscale Kubernetes operator](https://tailscale.com/kb/1236/kubernetes-operator) in the namespace `tailscale`, with MagicDNS and HTTPS enabled for the tailnet.

## Install

Create the two files with settings and fill them in. They are not committed.

```bash
cp deploy/kubernetes/.env.anvil.example deploy/kubernetes/.env.anvil && cp deploy/kubernetes/.env.sessions.example deploy/kubernetes/.env.sessions
```

The variables in `.env.anvil` mean the same as [for Compose](../compose/README.md#start). `.env.sessions` holds what sessions may see: `CLAUDE_CODE_OAUTH_TOKEN`, and `GITHUB_TOKEN` with the same value as `ANVIL_GITHUB_TOKEN`.

Set `ANVIL_ALLOWED_USERS` to your Tailscale login, `ANVIL_WEB_URL` to `https://anvil.<tailnet>.ts.net` and `ANVIL_PREVIEW_URL` to `https://anvil-preview.<tailnet>.ts.net`, where the second ingress publishes previews.

```bash
kubectl apply -f deploy/kubernetes/base/namespaces.yaml
```

```bash
kubectl -n anvil create secret generic anvil --from-env-file=deploy/kubernetes/.env.anvil
```

```bash
kubectl -n anvil-sessions create secret generic session-credentials --from-env-file=deploy/kubernetes/.env.sessions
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
