# Docker image

The Docker daemon a session gets on Kubernetes when the runner has `Kubernetes:DockerImage`. It runs next to the agent in the session's pod, as a sidecar, so `docker build`, `docker run` and `docker compose` work in the session without touching your own computer.

The daemon runs privileged. That is only safe because the session pod runs in Kata Containers: the pod is a small VM of its own, so root in the daemon is root in that VM, not on the node. The runner refuses `DockerImage` without `RuntimeClass`, and the `tailscale-kata` deployment adds an admission policy that rejects privileged pods outside Kata in `anvil-sessions`.

| What | How |
| --- | --- |
| Socket | `/run/anvil-docker/docker.sock`, owned by the agent's group. The agent has `DOCKER_HOST` set to it. No TCP. |
| Storage | `/var/lib/docker` on a sparse ext4 image of `Kubernetes:DockerStorageBytes` (10 GiB by default) on the pod's storage volume. virtio-fs, the VM's shared file system, does not support Docker's overlay mounts. |
| Files | The daemon mounts the session's home, workspace and `/tmp` at the same paths as the agent, so bind mounts find the session's files. |
| Ports | Published ports are on the pod's `localhost`, which the agent shares. |
| Network | Containers get the pod's MTU, also on networks Compose creates. With Docker's default of 1500, HTTPS from a container hangs on the cluster network. |
| Memory | `Kubernetes:DockerMemoryBytes` (2 GiB by default), including the containers it runs. |

Images and containers last as long as the session's pod: stopping a session clears them, and the next start pulls again.
