#!/usr/bin/env bash
# Publishes Builds/WebGL (made by HomeAlone > Build WebGL (Pages)) to the gh-pages branch.
set -euo pipefail
cd "$(dirname "$0")/.."
[ -f Builds/WebGL/index.html ] || { echo "Builds/WebGL/index.html not found. Build from Unity first."; exit 1; }
remote=$(git remote get-url origin)
tmp=$(mktemp -d)
cp -R Builds/WebGL/. "$tmp"/
touch "$tmp/.nojekyll"
cd "$tmp"
git init -q -b gh-pages
git add -A
git commit -q -m "Publish WebGL build"
git push -f "$remote" gh-pages
echo "Published. Enable Pages: Settings > Pages > Deploy from branch > gh-pages / root."
