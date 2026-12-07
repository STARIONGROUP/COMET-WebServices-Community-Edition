#!/bin/bash

# Builds the COMET-Webservices image locally, with Docker or with Podman.
#
# The container engine is docker when it is installed, otherwise podman. Set CONTAINER_ENGINE to choose one:
#   CONTAINER_ENGINE=podman ./docker-build-local.sh x.y.z

# Exit on error
set -e

# Ensure version is passed
if [[ -z "$1" ]]; then
  echo "Usage: $0 <version>"
  echo "Example: $0 x.y.z"
  exit 1
fi

VERSION="$1"

ENGINE="${CONTAINER_ENGINE:-}"

if [[ -z "$ENGINE" ]]; then
  if command -v docker >/dev/null 2>&1; then
    ENGINE=docker
  elif command -v podman >/dev/null 2>&1; then
    ENGINE=podman
  else
    echo "Neither docker nor podman is installed"
    exit 1
  fi
fi

# the registry is part of the name: Podman does not assume docker.io, and Docker shows the same name without it
IMAGE=docker.io/stariongroup/comet-webservices-community-edition

echo "Container engine: $ENGINE"
echo "Pull latest version of mcr.microsoft.com/dotnet/sdk:10.0"

"$ENGINE" pull mcr.microsoft.com/dotnet/sdk:10.0

echo "Building local COMET-Webservices image for version: $VERSION"

"$ENGINE" build \
  -f Dockerfile \
  -t "$IMAGE:latest" \
  -t "$IMAGE:$VERSION" \
  .

echo "COMET-Webservices image build complete."
echo "Tags: latest, $VERSION"
