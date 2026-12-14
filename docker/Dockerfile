FROM docker:29.10.2-dind@sha256:ff6bd2b68a433ad63bb88db1db2087d0e6d1a5a913b3ca42dfe3cb3bd6475881

RUN apk add --no-cache e2fsprogs

# The daemon only listens on its Unix socket; no TCP, so no certificates either.
ENV DOCKER_TLS_CERTDIR=""

COPY --chmod=755 entrypoint.sh /usr/local/bin/anvil-docker

ENTRYPOINT ["anvil-docker"]
