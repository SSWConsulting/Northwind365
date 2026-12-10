#!/usr/bin/env bash
# Builds the runtime image from the repo-root Dockerfile and pushes it to ACR.
#   infra/scripts/build-image.sh <tag>
# Prints the full image reference on stdout (and sets the step output "image").
#
# The Dockerfile only copies artifacts/publish/ (from infra/scripts/publish.sh or the build
# artifact) into the image; it compiles nothing. Tags are immutable by convention
# (sha-<sha>, pr-<n>-<sha7>): if the tag is already in the registry, it is not rebuilt.
#
# Needs: ACR_NAME, ACR_LOGIN_SERVER (azure-context.sh), IMAGE_NAME (.github/.env), docker.
set -euo pipefail
# shellcheck source=lib/common.sh
source "$(dirname "${BASH_SOURCE[0]}")/lib/common.sh"

[ $# -eq 1 ] || fail "Usage: build-image.sh <tag>"
tag=$1
[[ "$tag" =~ ^[A-Za-z0-9_][A-Za-z0-9_.-]{0,127}$ ]] || fail "'$tag' is not a valid image tag."
require_env ACR_NAME ACR_LOGIN_SERVER IMAGE_NAME

image="$ACR_LOGIN_SERVER/$IMAGE_NAME:$tag"
repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"

if az acr repository show --name "$ACR_NAME" --image "$IMAGE_NAME:$tag" --output none 2>/dev/null; then
  log "$image is already in the registry; not rebuilding it."
else
  [ -d "$repo_root/artifacts/publish/web" ] || fail "$repo_root/artifacts/publish/web is missing. Run infra/scripts/publish.sh or download the build artifact first."
  [ -d "$repo_root/artifacts/publish/migrations" ] || fail "$repo_root/artifacts/publish/migrations is missing."

  log "Building $image"
  # No provenance or SBOM attestations: the image is then one plain manifest, not an index with
  # untagged children, so the PR clean-up can delete untagged manifests safely.
  docker build --platform linux/amd64 --provenance=false --sbom=false --tag "$image" "$repo_root" >&2

  log "Pushing $image"
  az acr login --name "$ACR_NAME" --only-show-errors >&2
  docker push "$image" >&2
fi

set_output image "$image"
printf '%s\n' "$image"
