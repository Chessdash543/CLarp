#!/usr/bin/env bash
set -euo pipefail

script_dir="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd -P)"
project_root="$(cd -- "$script_dir/.." && pwd -P)"
release_root="$project_root/artifacts/alpha-9"
output_dir="$(cd -- "$project_root/.." && pwd -P)/outputs"
project="$project_root/src/CLarp.Cli/CLarp.Cli.csproj"
nuget_config="$project_root/NuGet.Config"
expected_version="C Larp Compiler 0.1.0-alpha.9 (linux-x64)"
selection="${1:-all}"
cleanup_paths=()

if [[ "$(uname -s)" != "Linux" || "$(uname -m)" != "x86_64" ]]; then
    printf '%s\n' \
        "Este script de release exige um host Linux x86_64." >&2
    exit 1
fi

case "$selection" in
    all|linux-x64|linux-musl-x64) ;;
    *)
        printf '%s\n' \
            "Uso: $0 [all|linux-x64|linux-musl-x64]" >&2
        exit 2
        ;;
esac

for command_name in dotnet od sha256sum tar find sort chmod \
    cp cut grep tr; do
    if ! command -v "$command_name" >/dev/null 2>&1; then
        printf 'Comando obrigatorio ausente: %s\n' "$command_name" >&2
        exit 1
    fi
done

for required_file in "$project" "$nuget_config"; do
    if [[ ! -f "$required_file" ]]; then
        printf 'Arquivo obrigatorio ausente: %s\n' "$required_file" >&2
        exit 1
    fi
done

mkdir -p -- "$release_root" "$output_dir"
export NUGET_PACKAGES="$project_root/.packages"

cleanup() {
    local path
    for path in "${cleanup_paths[@]}"; do
        case "$path" in
            "$release_root"/*) rm -rf -- "$path" ;;
        esac
    done
}
trap cleanup EXIT

host_has_glibc_loader() {
    [[ -f /lib64/ld-linux-x86-64.so.2 \
        || -f /lib/ld-linux-x86-64.so.2 \
        || -f /usr/lib/ld-linux-x86-64.so.2 \
        || -f /lib/x86_64-linux-gnu/ld-linux-x86-64.so.2 ]]
}

host_has_musl_loader() {
    [[ -f /lib/ld-musl-x86_64.so.1 ]]
}

build_release() {
    local rid="$1"
    local label="$2"
    local publish_dir="$release_root/$rid-self-contained"
    local stage_dir="$release_root/$rid-package-root"
    local release_base="C_LARP_COMPILADOR_0.1.0-alpha.9_${label}"
    local archive_name="${release_base}_PORTATIL.tar.gz"
    local binary_name="$release_base"
    local checksum_name="$release_base.sha256"
    local compiler="$publish_dir/clarp"
    local archive_path="$output_dir/$archive_name"
    local binary_path="$output_dir/$binary_name"
    local checksum_path="$output_dir/$checksum_name"
    local elf_magic
    local elf_class_data
    local elf_machine
    local actual_version
    local -a published_files

    case "$publish_dir" in
        "$release_root"/*) ;;
        *)
            printf 'Diretorio de publish inseguro: %s\n' \
                "$publish_dir" >&2
            return 1
            ;;
    esac
    case "$stage_dir" in
        "$release_root"/*) ;;
        *)
            printf 'Diretorio de stage inseguro: %s\n' \
                "$stage_dir" >&2
            return 1
            ;;
    esac

    cleanup_paths+=("$stage_dir")
    rm -rf -- "$publish_dir" "$stage_dir"

    dotnet restore "$project" \
        --runtime "$rid" \
        --configfile "$nuget_config" \
        --source "https://api.nuget.org/v3/index.json" \
        --nologo
    dotnet publish "$project" \
        -c Release \
        -r "$rid" \
        --self-contained true \
        --no-restore \
        -p:UseAppHost=true \
        -p:PublishSingleFile=true \
        -p:IncludeNativeLibrariesForSelfExtract=true \
        -p:EnableCompressionInSingleFile=true \
        -p:PublishTrimmed=false \
        -p:DebugType=None \
        -p:DebugSymbols=false \
        -o "$publish_dir" \
        --nologo

    if [[ ! -f "$compiler" ]]; then
        printf 'Publish nao produziu: %s\n' "$compiler" >&2
        return 1
    fi

    mapfile -d '' published_files < <(
        find "$publish_dir" -mindepth 1 -maxdepth 1 \
            -type f -print0
    )
    if (( ${#published_files[@]} != 1 )) \
        || [[ "${published_files[0]}" != "$compiler" ]]; then
        printf '%s\n' "Publish nao e single-file exato." >&2
        return 1
    fi
    if find "$publish_dir" -mindepth 1 -maxdepth 1 -type d \
        -print -quit | grep -q .; then
        printf '%s\n' "Publish deixou diretorios inesperados." >&2
        return 1
    fi

    elf_magic="$(
        od -An -t x1 -N4 "$compiler" | tr -d '[:space:]'
    )"
    elf_class_data="$(
        od -An -t x1 -j4 -N2 "$compiler" | tr -d '[:space:]'
    )"
    elf_machine="$(
        od -An -t x1 -j18 -N2 "$compiler" | tr -d '[:space:]'
    )"
    if [[ "$elf_magic" != "7f454c46" \
        || "$elf_class_data" != "0201" \
        || "$elf_machine" != "3e00" ]]; then
        printf '%s\n' "O apphost publicado nao e ELF64 AMD64." >&2
        return 1
    fi

    chmod 755 -- "$compiler"
    if { [[ "$rid" == "linux-x64" ]] && host_has_glibc_loader; } \
        || { [[ "$rid" == "linux-musl-x64" ]] \
            && host_has_musl_loader; }; then
        actual_version="$("$compiler" --version)"
        if [[ "$actual_version" != "$expected_version" ]]; then
            printf 'Versao inesperada: %s\n' "$actual_version" >&2
            return 1
        fi
    else
        printf 'ELF %s validado; execucao cruzada omitida.\n' "$rid"
    fi

    mkdir -p -- "$stage_dir"
    cp -- "$compiler" "$stage_dir/clarp"
    chmod 755 -- "$stage_dir/clarp"
    cp -R -- "$project_root/corpus" "$stage_dir/corpus"
    cp -R -- "$project_root/examples" "$stage_dir/examples"
    cp -R -- "$project_root/docs" "$stage_dir/docs"
    cp -- "$project_root/docs/QUICKSTART_LINUX_X64.md" \
        "$stage_dir/LEIA-ME-LINUX.md"
    cp -- "$project_root/AVISO-ALPHA.md" \
        "$stage_dir/AVISO-ALPHA.md"

    cat >"$stage_dir/RELEASE.json" <<JSON
{
  "schemaVersion": 1,
  "product": "C Larp Compiler",
  "compilerVersion": "0.1.0-alpha.9",
  "languageVersion": "0.1",
  "host": "$rid",
  "nativeTarget": "linux-x64-elf64",
  "distribution": "self-contained-single-file",
  "dotnetRequired": false,
  "experimental": true,
  "terminalEditor": true
}
JSON

    (
        cd -- "$stage_dir"
        while IFS= read -r -d '' file; do
            relative="${file#./}"
            hash="$(sha256sum -- "$file" | cut -d ' ' -f 1)"
            printf '%s *%s\n' "$hash" "$relative"
        done < <(
            find . -type f ! -name MANIFEST-SHA256.txt -print0 \
                | LC_ALL=C sort -z
        )
    ) >"$stage_dir/MANIFEST-SHA256.txt"

    rm -f -- "$archive_path" "$binary_path" "$checksum_path"
    tar -C "$stage_dir" -czf "$archive_path" .
    cp -- "$compiler" "$binary_path"
    chmod 755 -- "$binary_path"
    (
        cd -- "$output_dir"
        sha256sum -- "$archive_name" "$binary_name"
    ) >"$checksum_path"

    printf '\nRelease %s concluida.\n' "$rid"
    printf 'Pacote:     %s\n' "$archive_path"
    printf 'Executavel: %s\n' "$binary_path"
    printf 'SHA-256:    %s\n' "$checksum_path"

    rm -rf -- "$stage_dir"
}

if [[ "$selection" == "all" || "$selection" == "linux-x64" ]]; then
    build_release "linux-x64" "LINUX_X64"
fi
if [[ "$selection" == "all" \
    || "$selection" == "linux-musl-x64" ]]; then
    build_release "linux-musl-x64" "LINUX_MUSL_X64"
fi
