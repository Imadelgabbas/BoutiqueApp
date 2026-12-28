#!/usr/bin/env bash
set -euo pipefail
bin="$RUNNER_TEMP/boutique-tools"
mkdir -p "$bin"
cd "$bin"
install_tool() {
  local repo=$1 name=$2 version=$3 platform=$4 checksum=$5
  local file="${name}_${version}_${platform}.tar.gz"
  curl -fsSL --retry 3 "https://github.com/$repo/releases/download/v$version/$file" -o "$file"
  echo "$checksum  $file" | sha256sum -c -
  tar -xzf "$file" "$name"
}
install_tool gitleaks/gitleaks gitleaks 8.30.1 linux_x64 551f6fc83ea457d62a0d98237cbad105af8d557003051f41f3e7ca7b3f2470eb
install_tool aquasecurity/trivy trivy 0.77.0 Linux-64bit c9504e6ff8184b91e8e7266c84ad8538f76347f1e5488e07cb083855883cd9a6
dotnet tool install dotnet-coverage --tool-path "$bin" --version 18.12.0
echo "$bin" >> "$GITHUB_PATH"
