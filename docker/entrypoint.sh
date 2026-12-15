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
    truncate -s "${ANVIL_DOCKER_STORAGE_BYTES:-10737418240}" "$image"
    mkfs.ext4 -q "$image"
fi

mkdir -p /var/lib/docker /run/anvil-docker
# The base image declares /var/lib/docker a VOLUME, so it is already a mount
# there, on virtio-fs. Only a loop device counts as the disk image.
if ! grep -qs '^/dev/loop[0-9]* /var/lib/docker ' /proc/mounts; then
    mount -o loop "$image" /var/lib/docker
fi

# Containers get the pod's MTU, which the cluster network keeps below 1500.
# With Docker's default of 1500, large packets such as a TLS handshake are lost
# and HTTPS from a container hangs. The default network option covers networks
# Compose creates.
mtu=$(cat /sys/class/net/eth0/mtu)

# The socket belongs to the agent's group, so the agent can use it without root.
exec dockerd-entrypoint.sh dockerd \
    --host="unix:///run/anvil-docker/docker.sock" \
    --group="${ANVIL_DOCKER_GROUP:-1000}" \
    --mtu="$mtu" \
    --default-network-opt="bridge=com.docker.network.driver.mtu=$mtu"
