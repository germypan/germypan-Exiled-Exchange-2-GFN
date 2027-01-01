#!/usr/bin/env bash
# Exercise publication with a local fixture and a stand-in CLI. No network or credentials.
set -euo pipefail
script=$(realpath "$(dirname "$0")/../scripts/publish-windows.sh")
dir=$(mktemp -d)
trap 'rm -rf "$dir"' EXIT
cd "$dir"
mkdir -p fixture
echo mock >fixture/OrbScope.exe
echo mock >fixture/Installa.ps1
(cd fixture; sha256sum OrbScope.exe >SHA256SUMS.txt; zip -q ../fixture.zip *)
export PATH="$dir:$PATH" GH_REPO=owner/test GITHUB_SHA=0123456789abcdef0123456789abcdef01234567
export VERSION=0.2.3 ARTIFACT_ID=1 GITHUB_RUN_ID=1 DIGEST=$(sha256sum fixture.zip|cut -d' ' -f1)
cat >gh <<'MOCK'
#!/usr/bin/env bash
set -eu
case "$1 $2" in
  'api repos/owner/test/releases') printf '%s\n' "$TAGS";;
  'api repos/owner/test/actions/artifacts/1/zip') cat fixture.zip;;
  'api repos/owner/test/releases/latest') if [[ -n ${ROLLING:-} ]]; then echo "v$VERSION"; else cat created; fi;;
  'release view') test "$3" = rolling; echo "false,true";;
  'release upload') test "$3" = rolling; test "$4" = "OrbScope-$VERSION.$ROLLING-win-x64.zip"; sha256sum -c "$4.sha256"; touch uploaded;;
  'release create')
    if [[ -n ${ROLLING:-} ]]; then test "$3" = rolling; touch channel; exit 0; fi
    test "$3" = "v$VERSION"
    test "$4" = "OrbScope-$VERSION-win-x64.zip"
    test "$5" = "$4.sha256"
    sha256sum -c "$5"
    printf '%s\n' "$3" >created;;
  *) exit 1;;
esac
MOCK
chmod +x gh
TAGS=v0.2.2 bash "$script"
test "$(cat created)" = v0.2.3
rm created
TAGS=v0.2.3 bash "$script"
TAGS=v0.3.0 bash "$script"
if DIGEST=$(printf '%064d' 0) TAGS=v0.2.2 bash "$script" >/dev/null 2>&1; then exit 1; fi
if VERSION=bad TAGS=v0.2.2 bash "$script" >/dev/null 2>&1; then exit 1; fi
test ! -e created
ROLLING=17 TAGS=v0.2.3 bash "$script"
test -e channel && test -e uploaded
rm channel uploaded
ROLLING=18 TAGS=$'v0.2.3\nrolling' bash "$script"
test ! -e channel
test -e uploaded
if ROLLING=bad TAGS=v0.2.3 bash "$script"; then exit 1; fi
echo 'Test release: nuova versione, duplicato, downgrade, checksum errato e versione non valida OK.'
