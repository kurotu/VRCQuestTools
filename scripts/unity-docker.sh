#!/bin/bash
set -euo pipefail

# Runs the Unity Editor of the game-ci Docker image against this project. For x64 Linux machines without a
# local Unity installation, such as Claude Code cloud environments. Run as root (it can start the Docker daemon).
#
# Usage:
#   scripts/unity-docker.sh setup                                  # prepare everything below (idempotent)
#   scripts/unity-docker.sh test [--target <target>] [Unity args]  # EditMode tests, e.g. -testFilter <regex>
#   scripts/unity-docker.sh run [--target <target>] <Unity args>   # any batch mode command, e.g. -executeMethod
#
# Targets: windows (default), android, ios
#
# Requires UNITY_EMAIL and UNITY_PASSWORD (Unity account without two-factor authentication). A Personal license
# is activated for each run and returned when the run ends.
# Test results are written to Artifacts/editmode-results.xml, and the Editor log to Logs/unity-docker.log.

VRC_GET_VERSION="1.9.1"
VRC_GET_SHA256="a34aecf8ccf304dfc62d8073e7a6fc166472ec6f7bf40f22f7c44745ac0394a1"

run_in_container() {
  # Not local because the EXIT trap uses it.
  client="/opt/unity/Editor/Data/Resources/Licensing/Client/Unity.Licensing.Client"
  local log=/tmp/activation.log
  local attempt activated=0 code=0

  if [ -f /tmp/host-ca.crt ]; then
    cp /tmp/host-ca.crt /usr/local/share/ca-certificates/host-ca.crt
    update-ca-certificates >/dev/null 2>&1
  fi
  # The project is owned by a user of the host.
  git config --global --add safe.directory '*'

  for attempt in 1 2 3 4 5; do
    # The client can exit with 0 without having got a license.
    if "$client" --activate-all --include-personal --username "$UNITY_EMAIL" --password "$UNITY_PASSWORD" >"$log" 2>&1 &&
      ! grep -qiE 'No seat available|No license activation found' "$log"; then
      activated=1
      break
    fi
    cat "$log" >&2
    echo "Unity license activation failed (attempt ${attempt})." >&2
    [ "$attempt" -eq 5 ] || sleep $((attempt * 20))
  done
  [ "$activated" -eq 1 ] || return 1
  trap '"$client" --deactivate-all --username "$UNITY_EMAIL" --password "$UNITY_PASSWORD" >/tmp/return.log 2>&1 ||
    { cat /tmp/return.log; echo "Failed to return the Unity license."; } >&2' EXIT

  mkdir -p /project/Logs
  # No -nographics: tests render with the software renderer on a virtual display. The display number is random
  # because containers of parallel runs share the network of the host, which includes the sockets of X servers.
  xvfb-run -a -n $((100 + RANDOM % 10000)) /opt/unity/Editor/Unity -batchmode -projectPath /project -logFile /project/Logs/unity-docker.log "$@" || code=$?
  return "$code"
}

if [ "${1:-}" = "--in-container" ]; then
  shift
  run_in_container "$@"
  exit
fi

usage() {
  sed -n '4,17p' "$0" >&2
  exit 2
}

cd "$(dirname "$0")/.."

UNITY_VERSION="$(sed -n 's/^m_EditorVersion: //p' ProjectSettings/ProjectVersion.txt | tr -d '\r')"
UNITY_CHANGESET="$(sed -n 's/^m_EditorVersionWithRevision: .*(\(.*\)).*/\1/p' ProjectSettings/ProjectVersion.txt)"
UNITY_IMAGE="unityci/editor:ubuntu-${UNITY_VERSION}-windows-mono-3"
MODULES_DIR="/opt/unity-modules/${UNITY_VERSION}"

DOCKERD_PID=""
start_docker() {
  docker info >/dev/null 2>&1 && return
  echo "Starting the Docker daemon..."
  nohup dockerd >/tmp/dockerd.log 2>&1 &
  DOCKERD_PID=$!
  for _ in $(seq 30); do
    docker info >/dev/null 2>&1 && return
    sleep 1
  done
  echo "The Docker daemon did not start. See /tmp/dockerd.log." >&2
  return 1
}

# The Docker image has only Windows Build Support, so the other modules are downloaded from Unity and mounted.
# install_module <section of Unity's ini> <directory name in PlaybackEngines>
install_module() {
  local section="$1" dest="${MODULES_DIR}/$2"
  [ -d "$dest" ] && return
  echo "Installing ${section} Build Support..."

  local base="https://download.unity3d.com/download_unity/${UNITY_CHANGESET}"
  local work entry url md5
  work="$(mktemp -d)"
  entry="$(curl -fsSL "${base}/unity-${UNITY_VERSION}-linux.ini" | tr -d '\r' | sed -n "/^\[${section}\]/,/^\[/p")"
  url="$(sed -n 's/^url=//p' <<<"$entry")"
  md5="$(sed -n 's/^md5=//p' <<<"$entry")"
  curl -fsSL -o "$work/archive" "${base}/${url}"
  echo "${md5}  $work/archive" | md5sum -c --quiet

  mkdir "$work/out"
  case "$url" in
    # The root of the payload is the module directory.
    *.pkg) bsdtar -xOf "$work/archive" '*/Payload' | bsdtar -xf - -C "$work/out" ;;
    *.tar.xz) tar -xJf "$work/archive" -C "$work/out" --strip-components=5 "./Editor/Data/PlaybackEngines/$2" ;;
    *) echo "Unknown archive type: $url" >&2; return 1 ;;
  esac
  chmod 755 "$work/out"
  mkdir -p "$MODULES_DIR"
  mv "$work/out" "$dest"
  rm -rf "$work"
}

setup() {
  if ! command -v vrc-get >/dev/null; then
    echo "Installing vrc-get..."
    local tmp
    tmp="$(mktemp)"
    curl -fsSL -o "$tmp" "https://github.com/vrc-get/vrc-get/releases/download/v${VRC_GET_VERSION}/x86_64-unknown-linux-musl-vrc-get"
    echo "${VRC_GET_SHA256}  $tmp" | sha256sum -c --quiet
    install -m 755 "$tmp" /usr/local/bin/vrc-get
    rm "$tmp"
  fi
  if ! command -v bsdtar >/dev/null; then
    apt-get update -qq
    DEBIAN_FRONTEND=noninteractive apt-get install -y -qq libarchive-tools >/dev/null
  fi

  scripts/download-astcenc.sh --platform linux
  [ -d Packages/com.vrchat.base ] || vrc-get resolve

  start_docker
  local pids=() pid
  if ! docker image inspect "$UNITY_IMAGE" >/dev/null 2>&1; then
    echo "Pulling ${UNITY_IMAGE}..."
    docker pull -q "$UNITY_IMAGE" & pids+=($!)
  fi
  install_module Android AndroidPlayer & pids+=($!)
  install_module iOS iOSSupport & pids+=($!)
  for pid in "${pids[@]}"; do
    wait "$pid"
  done
}

MODE="${1:-}"
[ $# -eq 0 ] || shift
case "$MODE" in
  setup)
    setup
    # Stop the daemon cleanly so that the pulled image survives a snapshot of the disk.
    if [ -n "$DOCKERD_PID" ]; then
      kill "$DOCKERD_PID"
      wait "$DOCKERD_PID" || true
    fi
    echo "Setup completed."
    exit
    ;;
  test | run) ;;
  *) usage ;;
esac

TARGET=windows
if [ "${1:-}" = "--target" ]; then
  TARGET="${2:-}"
  shift 2 || usage
fi
case "$TARGET" in
  windows) BUILD_TARGET=StandaloneWindows64 ;;
  android) BUILD_TARGET=Android ;;
  ios) BUILD_TARGET=iOS ;;
  *) usage ;;
esac

: "${UNITY_EMAIL:?is not set}" "${UNITY_PASSWORD:?is not set}"

setup

if [ "$MODE" = "test" ]; then
  mkdir -p Artifacts
  rm -f Artifacts/editmode-results.xml
  set -- -runTests -testPlatform EditMode -testResults /project/Artifacts/editmode-results.xml \
    -vqtCharacterizationOutput Artifacts/characterization "$@"
fi

ENGINES=/opt/unity/Editor/Data/PlaybackEngines
DOCKER_ARGS=(--rm --network host -e UNITY_EMAIL -e UNITY_PASSWORD -v "$PWD:/project"
  -v "$MODULES_DIR/AndroidPlayer:$ENGINES/AndroidPlayer:ro" -v "$MODULES_DIR/iOSSupport:$ENGINES/iOSSupport:ro")
if [ -n "${HTTPS_PROXY:-}" ]; then
  DOCKER_ARGS+=(-e HTTPS_PROXY -e "https_proxy=$HTTPS_PROXY" -e NO_PROXY=localhost,127.0.0.1 -e no_proxy=localhost,127.0.0.1)
fi
if [ -n "${SSL_CERT_FILE:-}" ]; then
  # A TLS-terminating proxy needs its CA certificate in the container. UPM (Node.js) does not read the system store.
  DOCKER_ARGS+=(-v "$SSL_CERT_FILE:/tmp/host-ca.crt:ro" -e NODE_EXTRA_CA_CERTS=/tmp/host-ca.crt)
fi

CODE=0
docker run "${DOCKER_ARGS[@]}" "$UNITY_IMAGE" \
  bash /project/scripts/unity-docker.sh --in-container -buildTarget "$BUILD_TARGET" "$@" || CODE=$?

if [ "$MODE" = "test" ] && [ -f Artifacts/editmode-results.xml ]; then
  grep -m1 -oE '(total|passed|failed|skipped)="[0-9]+"' Artifacts/editmode-results.xml | head -4 | tr '\n' ' '
  echo
  python3 scripts/report-test-results.py Artifacts/editmode-results.xml
elif [ "$CODE" -ne 0 ]; then
  echo "Unity exited with ${CODE}. See Logs/unity-docker.log." >&2
  grep -E 'error CS|\[Package Manager\].*rror|Aborting batchmode' Logs/unity-docker.log 2>/dev/null | sort -u | head -30 >&2 || true
fi
exit "$CODE"
