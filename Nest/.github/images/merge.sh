#!/usr/bin/env bash
# Joins the images of each processor under one name, so that docker pull picks the right one: merge.sh
# It needs a login to ghcr.io that may push.
set -euo pipefail
package=stewartscottrogers/scowl-nest
token=$(curl -fsSL "https://ghcr.io/token?scope=repository:$package:pull" | jq -r .token)
tags=$(curl -fsSL -H "Authorization: Bearer $token" "https://ghcr.io/v2/$package/tags/list?n=1000" | jq -r '.tags[]')
for tag in $(printf '%s\n' "$tags" | grep -E -- '-amd64$'); do
  name=${tag%-amd64}
  sources=("ghcr.io/$package:$tag")
  if printf '%s\n' "$tags" | grep -qx -- "$name-arm64"; then sources+=("ghcr.io/$package:$name-arm64"); fi
  docker buildx imagetools create --tag "ghcr.io/$package:$name" "${sources[@]}"
done
