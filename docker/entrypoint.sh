#!/bin/sh
# Docker for one Anvil session, running inside the session's own VM (Kata).
#
# /var/lib/docker cannot be on the VM's shared file system: virtio-fs does not
# support the overlay mounts Docker layers images with. So it lives on an ext4
# image on the pod's storage volume, mounted through a loop device inside the
# VM. The image is sparse and survives restarts of this container, though not
# of the pod.
set -eu

image=/var/lib/anvil-docker/docker.img

if [ ! -f "$image" ]; then
    truncate -s "${ANVIL_DOCKER_STORAGE_BYTES:-21474836480}" "$image"
    mkfs.ext4 -q "$image"
fi

mkdir -p /var/lib/docker /run/anvil-docker
if ! grep -qs ' /var/lib/docker ' /proc/mounts; then
    mount -o loop "$image" /var/lib/docker
fi

# The socket belongs to the agent's group, so the agent can use it without root.
exec dockerd-entrypoint.sh dockerd \
    --host="unix:///run/anvil-docker/docker.sock" \
    --group="${ANVIL_DOCKER_GROUP:-1000}"
