#!/bin/sh
# Builds cdrecord.exe from Joerg Schilling's source (plus the fixes in tools/cdrecord-patches), inside Cygwin, and collects everything a release needs
# to ship it: the program, the Cygwin DLL it runs on, the exact source archives of both, and their licences.
#
# Run from a Cygwin shell that has gcc-core, make, patch, curl, bzip2 and xz (the CI job installs those):
#   sh tools/build-cdrecord.sh <output folder>
# Output:
#   <out>/bin/      cdrecord.exe, cygwin1.dll          (embedded into Platter.exe by tools/build.ps1)
#   <out>/source/   schily-....tar.bz2, cygwin-...-src.tar.xz, this script, licences, BUILD-INFO.txt
#
# Also builds on Linux (useful to check the steps); then only cdrecord is produced and no Cygwin parts.
set -eu

SCHILY_VERSION=2021-09-18
SCHILY_URL="https://sourceforge.net/projects/schilytools/files/schily-$SCHILY_VERSION.tar.bz2/download"
SCHILY_SHA256=7c93f43d22c6e3de0eafe018ceb26ddd5cc6c543dc301f307d1e6ca313248aa4
# Cygwin mirrors, tried in order (one being down must not break a release; the SHA-512 check below makes them interchangeable).
CYGWIN_MIRRORS="https://mirrors.kernel.org/sourceware/cygwin https://mirror.clarkson.edu/cygwin https://mirrors.dotsrc.org/cygwin https://ftp.acc.umu.se/mirror/cygwin"

OUT=$(mkdir -p "${1:?usage: build-cdrecord.sh <output folder>}" && cd "$1" && pwd)
HERE=$(cd "$(dirname "$0")" && pwd)
WORK=$(mktemp -d)
trap 'rm -rf "$WORK"' EXIT
mkdir -p "$OUT/bin" "$OUT/source"

fetch() { # url file sha256
    curl --silent --show-error --location --fail --retry 3 --output "$2" "$1"
    echo "$3  $2" | sha256sum -c - >/dev/null || { echo "Checksum mismatch for $1" >&2; exit 1; }
}

echo "== Fetching schilytools $SCHILY_VERSION"
TARBALL="$OUT/source/schily-$SCHILY_VERSION.tar.bz2"
fetch "$SCHILY_URL" "$TARBALL" "$SCHILY_SHA256"
tar -xjf "$TARBALL" -C "$WORK"
SRC="$WORK/schily-$SCHILY_VERSION"

# Our fixes, each a patch with its reason at the top. They ship in the source folder too.
for p in "$HERE"/cdrecord-patches/*.patch; do
    echo "== Applying $(basename "$p")"
    patch -d "$SRC" -p1 --forward --batch < "$p"
    cp "$p" "$OUT/source/"
done

# The tarball holds about 80 programs. TARGETS lists what the top-level make visits; keep only cdrecord and the
# libraries it links (see LIBS in cdrecord/Makefile). __slot must stay: it tells make to read this folder.
( cd "$SRC/TARGETS" && for f in [0-9][0-9]*; do
    case "$f" in
        15conf|25inc|25include|43libschily|44libdeflt|44libscg|45libcdrdeflt|45libedc|45librscg|45libscgcmd|55cdrecord) ;;
        *) rm -f "$f" ;;
    esac
done )

echo "== Building (this takes a while under Cygwin)"
# GCC 14 turned old C habits into errors (the 2021 source calls eaccess() without Cygwin declaring it, for example).
# Put them back to warnings through a gcc wrapper, which both the bootstrap smake and the real build pick up.
WARN="-Wno-error=implicit-function-declaration -Wno-error=implicit-int -Wno-error=int-conversion -Wno-error=incompatible-pointer-types"
REALGCC=$(command -v gcc)
mkdir "$WORK/cc"
printf '#!/bin/sh\nexec "%s" %s "$@"\n' "$REALGCC" "$WARN" > "$WORK/cc/gcc"
chmod +x "$WORK/cc/gcc"
PATH="$WORK/cc:$PATH"
export PATH
# Without translations: otherwise configure finds Cygwin's libintl and cdrecord would need cygintl-8.dll and
# cygiconv-2.dll too. cdrecord only has English messages anyway. These preset configure's cached answers.
ac_cv_lib_intl_gettext=no
ac_cv_have_gettext=no
export ac_cv_lib_intl_gettext ac_cv_have_gettext
# The bootstrap Makefile builds Schilling's own smake first and then runs it. Not in parallel: smake
# rejects GNU make's jobserver flags.
( cd "$SRC" && make ) > "$WORK/build.log" 2>&1 || { tail -60 "$WORK/build.log"; exit 1; }

EXE=$(find "$SRC/cdrecord/OBJ" -type f \( -name cdrecord.exe -o -name cdrecord \) | head -n 1)
[ -n "$EXE" ] || { tail -60 "$WORK/build.log"; echo "cdrecord was not built" >&2; exit 1; }
strip "$EXE"
"$EXE" -version

for f in CDDL.Schily.txt COPYING GPL-2.0.txt LGPL-2.1.txt Schily.Copyright; do
    cp "$SRC/$f" "$OUT/source/schilytools-$f"
done
cp "$HERE/build-cdrecord.sh" "$OUT/source/"

case "$(uname -s)" in
CYGWIN*)
    cp "$EXE" "$OUT/bin/cdrecord.exe"
    cp /usr/bin/cygwin1.dll "$OUT/bin/"
    # cdrecord must need nothing but cygwin1.dll and Windows' own DLLs, or the embedded copy would not run.
    # (cygcheck also lists Windows' own api-ms-win-* stubs, found wherever; only DLLs from Cygwin itself matter.)
    extra=$(cygcheck "$OUT/bin/cdrecord.exe" | sed 's/^ *//' | grep -i '\\cygwin[^\\]*\\bin\\' | grep -iv 'cygwin1.dll$' || true)
    if [ -n "$extra" ]; then echo "cdrecord.exe needs more DLLs than cygwin1.dll:" >&2; echo "$extra" >&2; exit 1; fi

    # Cygwin is LGPL: ship the source of exactly the DLL we ship. The package version comes from the installed package.
    CYGWIN_VERSION=$(cygcheck -cd cygwin | awk '$1 == "cygwin" { print $2 }')
    [ -n "$CYGWIN_VERSION" ] || { echo "Cannot tell the installed Cygwin version" >&2; exit 1; }
    echo "== Fetching the source of Cygwin $CYGWIN_VERSION"
    # The package index names the source archive of each version, with its SHA-512.
    # cygfetch <path under the mirror> <file>: the first mirror that answers wins.
    cygfetch() {
        for m in $CYGWIN_MIRRORS; do
            curl --silent --show-error --location --fail --retry 2 --connect-timeout 20 --output "$2" "$m/$1" && return 0
            echo "   $m failed, trying the next mirror" >&2
        done
        return 1
    }
    cygfetch x86_64/setup.xz "$WORK/setup.xz" || { echo "No Cygwin mirror answered" >&2; exit 1; }
    xz -d < "$WORK/setup.xz" > "$WORK/setup.ini"
    set -- $(awk -v v="$CYGWIN_VERSION" '
        /^@ / { pkg = $2 }
        pkg == "cygwin" && /^version:/ { ver = $2 }
        pkg == "cygwin" && ver == v && /^source:/ { print $2, $4; exit }' "$WORK/setup.ini")
    [ $# -eq 2 ] || { echo "Cygwin $CYGWIN_VERSION source not found in setup.ini" >&2; exit 1; }
    CYGSRC="$OUT/source/$(basename "$1")"
    cygfetch "$1" "$CYGSRC" || { echo "No Cygwin mirror has $1" >&2; exit 1; }
    echo "$2  $CYGSRC" | sha512sum -c - >/dev/null || { echo "Checksum mismatch for $1" >&2; exit 1; }
    # The licence texts as they are in that source.
    mkdir "$WORK/cyg"
    tar -xf "$CYGSRC" -C "$WORK/cyg"
    inner=$(find "$WORK/cyg" -maxdepth 2 -name '*.tar.*' | head -n 1)
    if [ -n "$inner" ]; then tar -xf "$inner" -C "$WORK/cyg"; fi
    for f in COPYING CYGWIN_LICENSE COPYING.LIB; do
        found=$(find "$WORK/cyg" -path "*/winsup/$f" | head -n 1)
        if [ -n "$found" ]; then cp "$found" "$OUT/source/cygwin-$f"; fi
    done
    [ -f "$OUT/source/cygwin-COPYING" ] || { echo "Cygwin licence not found in its source" >&2; exit 1; }
    ;;
*)
    cp "$EXE" "$OUT/bin/cdrecord"
    CYGWIN_VERSION=none
    CYGSRC=none
    ;;
esac

{
    echo "cdrecord for Platter"
    echo
    echo "cdrecord was built from schilytools $SCHILY_VERSION (Joerg Schilling) by build-cdrecord.sh, with the *.patch"
    echo "files in this folder applied (each says what it changes and why),"
    echo "in Cygwin $CYGWIN_VERSION with $(gcc --version | head -n 1), warnings kept as warnings: $WARN."
    echo "cdrecord and the libraries it uses are under the CDDL 1.0 (schilytools-CDDL.Schily.txt);"
    echo "see schilytools-COPYING for the licence of each part."
    echo "cygwin1.dll is the unmodified DLL of the Cygwin package $CYGWIN_VERSION, under the LGPL 3 (cygwin-COPYING*)."
    echo "Their complete source is in this folder: schily-$SCHILY_VERSION.tar.bz2 and ${CYGSRC##*/}."
    echo
    echo "$("$EXE" -version 2>&1 | head -n 1)"
    echo
    echo "SHA-256:"
    ( cd "$OUT/bin" && sha256sum * )
    ( cd "$OUT/source" && sha256sum *.tar.* )
} > "$OUT/source/BUILD-INFO.txt"
cp "$OUT/source/BUILD-INFO.txt" "$OUT/bin/"
cat "$OUT/source/BUILD-INFO.txt"
